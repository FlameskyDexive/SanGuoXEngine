using System;
using System.Collections.Generic;

using SanGuoXEngine.Battle;
using SanGuoXEngine.Animation;
using SanGuoXEngine.Characters;
using SanGuoXEngine.Data;
using SanGuoXEngine.Audio;

using XEngine.Animation;
using XEngine.Hudmesh;
using XEngine.Runtime;
using XEngine.Runtime.ParticleSystem;
using XEngine.Runtime.ParticleSystem.Modules;
using XEngine.Runtime.Resources;
using XEngine.Runtime.UI;
using XEngine.Scribe;
using XEngine.Vector;

namespace SanGuoXEngine.Battle;

/// <summary>
/// Scene-side binding of a <see cref="SanguoFieldActor"/>: writes the kernel's motor result into
/// the Transform, plays the state animations (heroes and the imported Yellow Army carry real
/// Animator controllers), and applies the hit flash.
/// The kernel stays pure — this component is the only one that touches scene objects.
/// </summary>
public sealed class SanguoActorPresenter : MonoBehaviour
{
    /// <summary>The ground height the battle acts on (the 桃园 plaza sits at y≈180).</summary>
    public float BaseY = 180f;

    public SanguoFieldActor Kernel = new();
    /// <summary>When true, the battle driver applies poses in one contiguous loop.</summary>
    public bool ExternalUpdate;
    /// <summary>Resolved MonsterData.ModelID for diagnostics and visual variant binding.</summary>
    public int ModelID;

    // The battle kernel keeps the authored level coordinates.  The editor demo may use a
    // different presentation frame when the authored marker is behind a large scene prop.  This
    // mapping is render-only and leaves targeting, movement and hit distances in kernel space.
    public bool UsePresentationFrame;
    public Float2 PresentationKernelOrigin;
    public Float3 PresentationOrigin;
    public Float3 PresentationForward = Float3.UnitZ;
    public Float3 PresentationRight = Float3.UnitX;
    public float PresentationDepthScale = 0.15f;

    private SanguoAnimator? _animator;
    private bool _animatorBroken;
    private SanguoActorState _lastPlayed = SanguoActorState.Idle;
    private bool _hasAppliedPosition;
    private Float3 _lastAppliedPosition;
    private bool _hasAppliedYaw;
    private float _lastAppliedYawDegrees;
    private int _lastAnimationFrameInterval;
    private int _presentationFrame;

    public override void OnAddedToScene()
    {
        _animator = GetComponent<SanguoAnimator>();
        PlayState(SanguoActorState.Idle, 0f);
    }

    public override void LateUpdate()
    {
        if (ExternalUpdate) return;
        ApplyKernelPose();
    }

    public void ApplyKernelPose()
    {
        if (Kernel == null) return;
        Float3 position;
        if (UsePresentationFrame)
        {
            Float2 delta = Kernel.Position - PresentationKernelOrigin;
            position = PresentationOrigin
                + PresentationRight * delta.X
                + PresentationForward * (delta.Y * PresentationDepthScale);
        }
        else
        {
            position = new Float3(Kernel.Position.X, BaseY, Kernel.Position.Y);
        }
        if (!_hasAppliedPosition || !_lastAppliedPosition.Equals(position))
        {
            Transform.Position = position;
            _lastAppliedPosition = position;
            _hasAppliedPosition = true;
        }
        // the model's forward: the battle kernel's +Y maps to the scene's -Z facing? no — the
        // kernel's facing IS the scene's XZ direction; the model faces -Z at identity, so the
        // node yaw turns -Z onto the kernel's facing.
        Float2 facing = Kernel.Facing;
        if (Float2.Length(facing) > 1e-4f)
        {
            float yaw = MathF.Atan2(facing.X, facing.Y);        // kernel facing angle from +Z…
            float yawDegrees = yaw * 180f / MathF.PI;
            // Transform.LocalEulerAngles currently marks the hierarchy dirty on every setter,
            // even when the value is unchanged. Presenters run every LateUpdate, so skip the
            // setter when the kernel-facing yaw is stable and keep dynamic render caches valid.
            if (!_hasAppliedYaw || MathF.Abs(MathF.IEEERemainder(yawDegrees - _lastAppliedYawDegrees, 360f)) > 0.01f)
            {
                Transform.LocalEulerAngles = new Float3(0f, yawDegrees, 0f);
                _lastAppliedYawDegrees = yawDegrees;
                _hasAppliedYaw = true;
            }
        }
        if (Kernel.StateMachine.State != _lastPlayed) PlayState(Kernel.StateMachine.State, 0.1f);
    }

    /// <summary>Sets the render-side animation cadence for distance LOD without changing the
    /// kernel's fixed-step simulation or this actor's root transform updates.</summary>
    public void SetAnimationFrameInterval(int interval)
    {
        if (_animator == null || _animatorBroken) return;
        int normalized = Math.Max(1, interval);
        _lastAnimationFrameInterval = normalized;
    }

    /// <summary>Returns whether this presenter should apply its render pose this frame.</summary>
    /// <remarks>The fixed-step kernel keeps running every frame. Only the render-side pose and
    /// animation sampling are cadence-reduced for far enemies, which avoids stale gameplay state.</remarks>
    public bool ShouldApplyPresentation(int interval)
    {
        int normalized = Math.Max(1, interval);
        if (normalized == 1)
        {
            _presentationFrame = 0;
            return true;
        }

        bool apply = _presentationFrame == 0;
        _presentationFrame++;
        if (_presentationFrame >= normalized) _presentationFrame = 0;
        return apply;
    }

    /// <summary>Plays the skill's animation by name (the controller's states are the skills'
    /// AnimName entries); returns false when the animator lacks it.</summary>
    public bool PlaySkillClip(string animName)
    {
        if (_animator == null || _animatorBroken) return false;
        try
        {
            if (_animator.Play(animName, 0.05f)) return true;
            // The battle tables use compact n1/attack names while the imported Yellow Army
            // controller keeps Unity's clip names.  Keep the authored name as the first lookup,
            // then resolve only the small aliases shared by the demo actors.
            string alias = animName switch
            {
                "n1" or "attack" => "NormalAttack_1",
                "idle" => "idle_loop",
                "run" => "run_loop",
                _ => "",
            };
            return alias.Length > 0 && _animator.Play(alias, 0.05f);
        }
        catch (Exception error)
        {
            Debug.LogError("[SanguoBattle] animation play failed: " + error.Message);
            _animatorBroken = true;                             // no controller bound: stay silent
            return false;
        }
    }

    public void PlayHurt()
    {
        if (_animator == null || _animatorBroken) return;
        try
        {
            _animator.InsertHurt("hurt");
        }
        catch (Exception)
        {
            _animatorBroken = true;
        }
    }

    private void PlayState(SanguoActorState state, float fade)
    {
        _lastPlayed = state;
        if (_animator == null || _animatorBroken) return;
        string clip = state switch
        {
            SanguoActorState.Idle => "idle_loop",
            SanguoActorState.Run => "run_loop",
            SanguoActorState.Attack => "NormalAttack_1",
            SanguoActorState.Hurt => "hurt",
            SanguoActorState.Dead => "die",
            _ => "",
        };
        if (clip.Length == 0) return;
        try
        {
            // A runtime prefab may finish controller resolution one frame after it is
            // bound. A missing state is therefore retryable; only an exception marks
            // the bridge broken permanently.
            _ = _animator.Play(clip, fade);
        }
        catch (Exception)
        {
            _animatorBroken = true;
        }
    }
}

/// <summary>
/// Drives the 桃园 battle from the live frame loop: loads the data assets, fields the stage, moves
/// the player's leader with WASD (camera-relative), chains attacks with J, dodges with K, switches
/// heroes with 1–4, runs the monster AI (seek nearest hero, melee in range) and follows with the
/// battle camera. Also owns the offline stats window.
/// </summary>
public sealed class SanguoBattleDriver : MonoBehaviour
{
    private static readonly Guid SkillsGuid = new("9f40488a-6bd5-1dc6-81e4-387a8c75f7bd");
    private static readonly Guid CallBulletsGuid = new("3817ef63-b281-d226-a06d-1f6271583246");
    private static readonly Guid MissilesGuid = new("b9be78e2-fbb1-dc87-838d-39b29f9b94e9");
    private static readonly Guid MonstersGuid = new("858a3555-7815-74a1-f1f2-34a229e1b974");
    private static readonly Guid ModelsGuid = new("a0438efe-498e-e824-ea17-116c3ec8950a");
    private static readonly Guid ValuesGuid = new("c02e2542-06fc-9769-7bc9-547feca0eb7b");
    private static readonly Guid LayoutGuid = new("d435194f-f8cb-3612-f43e-56855330d375");
    private static readonly Guid SkyReflectionCubemapGuid = new("3b39d3d2-fdf4-25a3-c67c-1fd6f451fdc8");
    private static readonly Guid BossViewPrefabGuid = new("2c30308a-0bae-3fc3-7d56-74cbebc23598");
    // The source package does not contain the original YellowArmy prefab yet. The imported
    // xiaobingyuanjing FBX is the closest real Yellow Turban soldier asset in this port and keeps
    // Native GPU-monster prefab generated from the source Monster_YellowArmy FBX. The old
    // xiaobingyuanjing scene quad remains an import diagnostic only and is no longer used for
    // battle presentation.
    private static readonly Guid EnemyViewPrefabGuid = new("6f864fb6-05e4-58fd-92ba-a3e291b018d6");
    private static readonly Guid BuiltinCubeMeshGuid = new("3baf3103-ea03-e2d9-7e45-ca749920713c");

    private static readonly (string Name, Guid Prefab)[] HeroPrefabs =
    [
        ("GuanYu", new Guid("5353fc0f-8c49-ea97-c3b7-7e7658450133")),
        ("ZhaoYun", new Guid("d55f045b-fcc9-bb0d-6416-8ae50ba362bb")),
        ("LiuBei", new Guid("bed0629d-fe30-90df-bed2-d85bc376fb97")),
        ("ZhangFei", new Guid("56834c41-4392-85c8-1d22-dd1a868ee794")),
    ];

    private readonly Dictionary<int, SanguoSkill> _skills = new();
    private readonly Dictionary<int, SanguoCallBullet> _callBullets = new();
    private readonly Dictionary<int, SanguoMissile> _missiles = new();
    private readonly Dictionary<SanguoFieldActor, SanguoCastState> _casts = new();
    private readonly Dictionary<SanguoFieldActor, SanguoActorPresenter> _presenters = new();
    private readonly List<SanguoActorPresenter> _presenterList = new(40);
    private readonly Dictionary<SanguoFieldActor, Hud> _huds = new();
    private readonly Dictionary<SanguoFieldActor, float> _hudBloodPercents = new();
    private readonly Dictionary<int, SanguoMonsterModel> _monsterModelsById = new();
    private readonly Dictionary<(int modelId, Material source), Material> _enemyVariantMaterials = new();
    private readonly Dictionary<int, float> _monsterModelScales = new();
    private readonly Dictionary<int, float> _monsterDamageHeights = new();
    private readonly Dictionary<SanguoFieldActor, HashSet<int>> _hitByBullet = new();
    private readonly List<(SanguoCallBullet bullet, SanguoMissile missile, SanguoFieldActor owner, float elapsedMs, HashSet<int> hit)> _liveBullets = [];
    private readonly List<SanguoFieldActor> _finishedCasts = new(32);
    private readonly List<SanguoHit> _hitScratch = new(32);
    private readonly List<SanguoFieldActor> _nearbyScratch = new(64);
    private readonly Stack<HashSet<int>> _hitSetPool = new();
    private readonly SanguoSpatialHash _spatialHash = new();
    private readonly SanguoMissile _meleeSwing = new()
    {
        ShapeType = 1,
        ShapeParam1 = 2.2f,
        DamageStartFrame = 1,
        DamageEndFrame = 1,
        DamageIntervalFrame = 1,
    };
    private PrefabAsset? _enemyViewPrefab;
    private PrefabAsset? _bossViewPrefab;
    private HudManager? _hudManager;
    private ParticleSystemComponent? _hitParticles;
    private ParticleSystemComponent? _skillParticles;
    private SanguoAudioDirector? _audioDirector;
    private SanguoEnemyCrowdRenderer? _enemyCrowdRenderer;
    private readonly List<GameObject> _runtimeRoots = new();
    private GameObject? _outcomeCanvas;
    private Text? _outcomeText;
    private long _nextHudId;
    private int _enemyViewCount;

    private SanguoBattleStage? _stage;
    private Camera? _battleCamera;
    private SanguoFieldActor? _leader;
    private int _leaderIndex;
    private bool _hasPresentationFrame;
    private Float2 _presentationKernelOrigin;
    private Float3 _presentationOrigin;
    private Float3 _presentationForward = Float3.UnitZ;
    private Float3 _presentationRight = Float3.UnitX;
    private Float3 _presentationCameraPosition;
    private Quaternion _presentationCameraRotation = Quaternion.Identity;
    private bool _roleShowcase;
    // Editor-only role inspection fixture.  The normal battle camera remains authored and is
    // selected when this is empty; close/mid are deterministic camera distances around the first
    // hero so texture sharpness and material lighting can be judged independently of the wide
    // scene composition.
    private RoleFixtureMode _roleFixture;
    private float EnemyAnimationNearDistance => _roleShowcase ? 45f : 28f;
    private float _battleTimeMs;
    private float _fixedAccumulator;
    private float _shakeRemaining;
    private float _shakeDuration;
    private float _shakeAmplitude;
    private bool _performanceProbe;
    private bool _performanceProbeReported;
    private int _performanceProbeWarmupFrames;
    private int _performanceProbeFrames;
    private long _performanceProbeStartAllocated;
    private int _performanceProbeStartGen0;
    private long _performanceProbeSimulationAllocated;
    private int _performanceProbeSimulationGen0;
    private long _performanceProbeLateAllocated;
    private int _performanceProbeLateGen0;
    private long _performanceProbeFrameStartAllocated;
    private int _performanceProbeFrameStartGen0;
    private long _performanceProbeLateStartAllocated;
    private int _performanceProbeLateStartGen0;
    private bool _performanceProbeFrameActive;
    private const float FixedStep = 1f / 60f;
    private bool _started;
    private bool _over;
    private bool _outcomeLogged;

    private void TrackRuntimeRoot(GameObject root)
    {
        if (!_runtimeRoots.Contains(root)) _runtimeRoots.Add(root);
    }

    private enum RoleFixtureMode
    {
        None,
        Close,
        Mid,
    }

    public override void OnEnable()
    {
        if (_started) return;
        _started = true;
        StartBattle();
    }

    private void StartBattle()
    {
        _roleShowcase = Application.IsEditor
            && string.Equals(Environment.GetEnvironmentVariable("SANGUO_ROLE_SHOWCASE"), "1", StringComparison.Ordinal);
        _roleFixture = Application.IsEditor
            ? ParseRoleFixture(Environment.GetEnvironmentVariable("SANGUO_ROLE_FIXTURE"))
            : RoleFixtureMode.None;
        if (_roleFixture != RoleFixtureMode.None) _roleShowcase = true;
        _performanceProbe = Application.IsEditor
            && string.Equals(Environment.GetEnvironmentVariable("SANGUO_PERF_PROBE"), "1", StringComparison.Ordinal);
        SanguoSkillTable skills = Load<SanguoSkillTable>(SkillsGuid);
        foreach (SanguoSkill skill in skills.Skills) _skills[skill.ID] = skill;
        SanguoCallBulletTable bullets = Load<SanguoCallBulletTable>(CallBulletsGuid);
        foreach (SanguoCallBullet bullet in bullets.CallBullets) _callBullets[bullet.ID] = bullet;
        SanguoMissileTable missiles = Load<SanguoMissileTable>(MissilesGuid);
        foreach (SanguoMissile missile in missiles.Missiles) _missiles[missile.ID] = missile;
        SanguoMonsterTable monsters = Load<SanguoMonsterTable>(MonstersGuid);
        SanguoMonsterModelTable models = Load<SanguoMonsterModelTable>(ModelsGuid);
        SanguoMonsterValueTable values = Load<SanguoMonsterValueTable>(ValuesGuid);
        SanguoLevelLayout layout = Load<SanguoLevelLayout>(LayoutGuid);

        // Scene import can resolve the probe before the generated Cubemap asset has entered the
        // dependency graph. Bind the already-imported panorama-derived cubemap at runtime so
        // metallic roles use a real environment on the first Play frame.
        var skyReflection = new AssetRef<Cubemap>(SkyReflectionCubemapGuid);
        skyReflection.EnsureLoaded();
        if (skyReflection.Res != null)
        {
            foreach (GameObject sceneObject in Scene.Current!.AllObjects)
            foreach (ReflectionProbe probe in sceneObject.GetComponentsInChildren<ReflectionProbe>(includeInactive: true))
            {
                probe.Texture = skyReflection;
                break;
            }
        }

        Dictionary<int, SanguoMonsterModel> modelById = new();
        foreach (SanguoMonsterModel model in models.Models)
        {
            modelById[model.ID] = model;
            _monsterModelsById[model.ID] = model;
        }
        foreach (SanguoMonster monster in monsters.Monsters)
        {
            if (!modelById.TryGetValue(monster.ModelID, out SanguoMonsterModel? model)) continue;
            if (model.ModelScale > 0f) _monsterModelScales[monster.ID] = model.ModelScale;
            if (model.DmgNumHeight > 0f) _monsterDamageHeights[monster.ID] = model.DmgNumHeight;
        }

        var enemyViewReference = new AssetRef<PrefabAsset>(EnemyViewPrefabGuid);
        enemyViewReference.EnsureLoaded();
        _enemyViewPrefab = enemyViewReference.Res;
        var bossViewReference = new AssetRef<PrefabAsset>(BossViewPrefabGuid);
        bossViewReference.EnsureLoaded();
        _bossViewPrefab = bossViewReference.Res;

        _stage = new SanguoBattleStage(layout, monsters, values);
        _stage.ActorSpawned += SpawnActorView;
        _hudManager = HudManager.Init(HudSpriteTable.CreateBundled());
        _hudManager.RenderFrameInterval = 2;
        HudmeshConfig hudConfig = HudmeshConfig.CreateDefault();
        hudConfig.Blood.BarSize = new XEngine.Vector.Float2(120f, 24f);
        hudConfig.Blood.FillSize = new XEngine.Vector.Float2(108f, 11f);
        hudConfig.Blood.FillOffset = new XEngine.Vector.Float2(6f, 7f);
        hudConfig.SpriteLineGap = 6f;
        _hudManager.ChangeConfig(hudConfig);
        if (_hudManager.GameObject.Scene == null)
            Scene.Current!.Add(_hudManager.GameObject);
        TrackRuntimeRoot(_hudManager.GameObject);
        CreateHitParticles();
        CreateSkillParticles();
        GameObject audioObject = new("Sanguo Audio");
        Scene.Current!.Add(audioObject);
        TrackRuntimeRoot(audioObject);
        _audioDirector = audioObject.AddComponent<SanguoAudioDirector>();
        _audioDirector.StartBattleLoop();
        CreateOutcomeUi();

        // the four playable heroes enter at the spawn marker
        List<SanguoMonsterValue> heroValues = [];
        foreach ((string name, _) in HeroPrefabs)
            heroValues.Add(new SanguoMonsterValue { GroupID = 0, Difficulty = 1, Hp = 1200, Atk = 120, Def = 25 });
        List<SanguoFieldActor> heroes = _stage.SpawnHeroes(
            new[] { HeroFirstSkillId("GuanYu"), HeroFirstSkillId("ZhaoYun"), HeroFirstSkillId("LiuBei"), HeroFirstSkillId("ZhangFei") },
            new[] { "GuanYu", "ZhaoYun", "LiuBei", "ZhangFei" }, heroValues);
        if (heroes.Count > 0) PreparePresentationFrame(heroes[0]);

        // bind the hero prefabs
        for (int i = 0; i < heroes.Count && i < HeroPrefabs.Length; i++)
        {
            var reference = new AssetRef<PrefabAsset>(HeroPrefabs[i].Prefab);
            reference.EnsureLoaded();
            if (reference.Res?.Instantiate() is not GameObject instance)
            {
                Debug.LogWarning($"[SanguoBattle] hero {HeroPrefabs[i].Name} could not be instantiated.");
                continue;
            }
            Scene.Current!.Add(instance);
            TrackRuntimeRoot(instance);
            instance.Transform.Position = new Float3(heroes[i].Position.X, 180f, heroes[i].Position.Y);
            SanguoHeroRigConfig.ConfigureHeroRig(instance, HeroPrefabs[i].Name);
            BindPresenter(heroes[i], instance);
        }
        _leader = heroes.Count > 0 ? heroes[0] : null;
        _leaderIndex = 0;

        // TaoYuanBattle contains the authoring camera used by the scene capture workflow. Keep
        // that camera available in edit mode, but do not render it alongside the battle camera
        // during Play or every frame pays for a second full scene pipeline.
        foreach (GameObject sceneObject in Scene.Current!.AllObjects)
        {
            if (sceneObject.Name == "Scene Camera"
                && sceneObject.GetComponent<Camera>() is Camera authoringCamera)
                authoringCamera.Enabled = false;
        }

        // a battle camera above the spawn marker. FollowCamera supplies the exact aim vector and
        // keeps the display upright for the engine's +Z battle-forward convention.
        GameObject cameraGo = new("Battle Camera");
        Scene.Current!.Add(cameraGo);
        TrackRuntimeRoot(cameraGo);
        cameraGo.Transform.Position = _hasPresentationFrame
            ? _presentationCameraPosition
            : new Float3(100f, 204f, 642f);
        if (_hasPresentationFrame)
            cameraGo.Transform.Rotation = _presentationCameraRotation;
        else
            cameraGo.Transform.LocalEulerAngles = new Float3(26f, 0f, 180f);
        _battleCamera = cameraGo.AddComponent<Camera>();
        _battleCamera.FieldOfView = _roleShowcase ? 38f : 50f;
        _battleCamera.ClearFlags = CameraClearFlags.Skybox;
        // Keep the editor Play path responsive while leaving the player path at the authored
        // HDR/post-processing quality.  The editor GameView is the first acceptance target and
        // can use the linear presentation path without spending a full-resolution Bloom chain.
        bool editorPreview = Application.IsEditor;
        bool editorPost = !editorPreview
            || string.Equals(Environment.GetEnvironmentVariable("SANGUO_EDITOR_POST"), "1", StringComparison.Ordinal);
        _battleCamera.HDR = editorPost;
        // The editor surface is commonly a 1920x1080 dock even when GameView is set to
        // 1280x720. Render at the GameView target scale in Play so GPU cost follows the
        // acceptance resolution; player builds keep native scale until B7 passes.
        // Keep the editor GameView at native resolution.  RenderScale=0.67 renders the 1920x1080
        // dock at roughly 1286x723 and then upscales it to the panel, which makes both the scene
        // geometry and the skinned actors visibly soft.  The editor acceptance target is now
        // sharpness-first.  GPU cost is measured separately by E7 instead of hiding blur behind
        // a lower internal resolution.
        _battleCamera.RenderScale = 1f;
        // The editor battle fixture is intentionally local to the bridge staging area.  The
        // authored scene spans hundreds of metres, so retaining the player far plane here would
        // submit distant environment clusters that cannot affect the editor encounter.  The
        // player path keeps the full scene range until the package-specific camera is authored.
        _battleCamera.FarClipPlane = editorPreview ? 100f : 4000f;
        // Editor Play prioritizes a responsive battle view. The full桃园 scene already carries
        // baked/static shadow data, while rendering every dynamic caster into the cascades costs
        // more than the editor budget allows. Platform quality profiles can re-enable this later.
        UniversalAdditionalCameraData cameraData = cameraGo.AddComponent<UniversalAdditionalCameraData>();
        cameraData.RenderShadows = false;
        cameraData.RenderPostProcessing = editorPost;

        if (string.Equals(Environment.GetEnvironmentVariable("SANGUO_BATCH_PROBE"), "1", StringComparison.Ordinal))
            CreateBatchProbe();

        // Put the boss into the same kernel before the wave so it participates in targeting,
        // health and the win condition while keeping the editor view visually grounded.
        _stage.SpawnBoss(new Float2(120f, 724f), new Float2(0f, -1f));

        // spawn every wave now: the stage queues them and the AI engages as they walk in
        int spawned = 0;
        while (_stage.SpawnNextGroup() != null) spawned++;
        Debug.Log("[SanguoBattle] stage ready: heroes " + heroes.Count + ", spawn groups " + spawned
            + ", enemies " + _stage.Enemies.Count);
        if (_roleFixture != RoleFixtureMode.None)
        {
            Debug.Log("[SanguoRoleFixture] mode=" + RoleFixtureName(_roleFixture)
                + " target=hero0 distance=" + RoleFixtureDistance(_roleFixture)
                + " renderScale=" + _battleCamera?.RenderScale);
        }
    }

    private static RoleFixtureMode ParseRoleFixture(string? value)
        => value?.Trim().ToLowerInvariant() switch
        {
            "close" => RoleFixtureMode.Close,
            "mid" => RoleFixtureMode.Mid,
            _ => RoleFixtureMode.None,
        };

    private static string RoleFixtureName(RoleFixtureMode mode)
        => mode == RoleFixtureMode.Close ? "close" : mode == RoleFixtureMode.Mid ? "mid" : "none";

    private static float RoleFixtureDistance(RoleFixtureMode mode)
        => mode == RoleFixtureMode.Close ? 5.5f : 11f;

    /// <summary>
    /// Optional editor-only batching fixture. It deliberately uses one readable mesh and one
    /// material in the battle camera frustum: static rows exercise the scene registry while the
    /// dynamic rows exercise the per-pass runtime promotion. The fixture is opt-in so normal
    /// TaoYuan captures retain the authored scene and budget.
    /// </summary>
    private void CreateBatchProbe()
    {
        Scene scene = Scene.Current!;
        var meshRef = new AssetRef<Mesh>(BuiltinCubeMeshGuid);
        meshRef.EnsureLoaded();
        Mesh? mesh = meshRef.Res;
        if (mesh == null)
        {
            Debug.LogWarning("[SanguoBatchProbe] builtin probe mesh unavailable");
            return;
        }

        Material material = new(Shader.LoadDefault(DefaultShader.Unlit));
        material.SetColor("_MainColor", new Color(0.18f, 0.42f, 0.72f, 1f));
        Float3 probeOrigin = _hasPresentationFrame
            ? _presentationOrigin - _presentationRight * 12f + _presentationForward * 8f
            : new Float3(60f, 186f, 760f);
        const int side = 8;
        const float spacing = 5f;
        for (int i = 0; i < side * side; i++)
        {
            int x = i % side;
            int z = i / side;
            GameObject staticObject = new($"BatchProbe.Static.{i}") { IsStatic = true };
            scene.Add(staticObject);
            TrackRuntimeRoot(staticObject);
            staticObject.Transform.Position = probeOrigin
                + _presentationRight * (x * spacing)
                + _presentationForward * (z * spacing);
            staticObject.Transform.LocalScale = new Float3(2.5f, 2.5f, 2.5f);
            MeshRenderer renderer = staticObject.AddComponent<MeshRenderer>();
            renderer.Mesh = mesh;
            renderer.Material = material;
        }

        material = material.Clone();
        material.SetColor("_MainColor", new Color(0.72f, 0.28f, 0.16f, 1f));
        for (int i = 0; i < side * side; i++)
        {
            int x = i % side;
            int z = i / side;
            GameObject dynamicObject = new($"BatchProbe.Dynamic.{i}");
            scene.Add(dynamicObject);
            TrackRuntimeRoot(dynamicObject);
            dynamicObject.Transform.Position = probeOrigin + _presentationRight * (40f + x * spacing)
                + _presentationForward * (z * spacing);
            dynamicObject.Transform.LocalScale = new Float3(2.5f, 2.5f, 2.5f);
            MeshRenderer renderer = dynamicObject.AddComponent<MeshRenderer>();
            renderer.Mesh = mesh;
            renderer.Material = material;
        }

        Debug.Log("[SanguoBatchProbe] spawned 64 static + 64 dynamic instances");
    }

    private int HeroFirstSkillId(string hero)
    {
        foreach (SanguoSkill skill in _skills.Values)
            if (skill.KeyPosition == 1 && skill.SkillResource.Contains($"Hero_{hero}/", StringComparison.Ordinal))
                return skill.ID;
        return 0;
    }

    private static T Load<T>(Guid guid) where T : EngineObject
    {
        var reference = new AssetRef<T>(guid);
        reference.EnsureLoaded();
        return reference.Res ?? throw new InvalidOperationException($"data asset {guid} ({typeof(T).Name}) failed to load.");
    }

    private void EnsureEnemyCrowdRenderer()
    {
        if (_enemyCrowdRenderer != null || _enemyViewPrefab == null || Scene.Current == null)
            return;

        if (_enemyViewPrefab.Instantiate() is not GameObject templateRig)
            return;
        try
        {
            var crowdHost = new GameObject("YellowTurbanGpuCrowd");
            Scene.Current.Add(crowdHost);
            TrackRuntimeRoot(crowdHost);
            var crowd = crowdHost.AddComponent<SanguoEnemyCrowdRenderer>();
            if (crowd.InitializeFromPrefab(templateRig, null))
                _enemyCrowdRenderer = crowd;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SanguoBattle] GPU bone-skinning crowd init fallback: " + ex.Message);
        }
        finally
        {
            templateRig.Dispose();
        }
    }

    private Float3 ResolveActorWorldPosition(SanguoFieldActor actor)
    {
        if (_hasPresentationFrame)
        {
            Float2 delta = actor.Position - _presentationKernelOrigin;
            return _presentationOrigin
                + _presentationRight * delta.X
                + _presentationForward * (delta.Y * 0.15f);
        }
        return new Float3(actor.Position.X, 180f, actor.Position.Y);
    }

    private float ResolveActorScale(SanguoFieldActor actor)
        => _monsterModelScales.TryGetValue(actor.ID, out float authoredScale)
            ? authoredScale
            : _monsterModelsById.TryGetValue(actor.ModelID, out SanguoMonsterModel? model)
                ? model.ModelScale
                : 1.05f;

    /// <summary>Spawns the scene view of a kernel actor. Regular enemies render through the
    /// full 234-unit GPU bone-skinning crowd (Node S3.3) while Boss LvBu uses a full skeletal hero rig.</summary>
    private void SpawnActorView(SanguoFieldActor actor, Float2 position, Float2 forward)
    {
        if (actor.Camp == SanguoBattleStage.PlayerCamp)
            return;                                     // hero views bind through SpawnHeroes instead

        // Regular Yellow Turban army renders in full (all 234+ units) through the GPU bone-skinning crowd.
        if (actor.ID != 900001)
        {
            EnsureEnemyCrowdRenderer();
            if (_enemyCrowdRenderer != null && _enemyCrowdRenderer.IsGpuSkinningReady)
            {
                _enemyViewCount++;
                return;
            }
        }

        PrefabAsset? viewPrefab = actor.ID == 900001 ? _bossViewPrefab : _enemyViewPrefab;
        if (viewPrefab?.Instantiate() is GameObject enemyInstance)
        {
            Scene.Current!.Add(enemyInstance);
            TrackRuntimeRoot(enemyInstance);
            enemyInstance.Name = actor.Name;
            enemyInstance.Transform.Position = new Float3(position.X, 180f, position.Y);
            if (actor.ID == 900001)
                SanguoHeroRigConfig.ConfigureHeroRig(enemyInstance, "Hero_LvBu");
            else
                ApplyEnemyModelVariant(enemyInstance, actor.ModelID);
            float modelScale = ResolveActorScale(actor);
            if (actor.ID != 900001)
            {
                float importedExtent = MaxPresentationMeshExtent(enemyInstance);
                if (importedExtent > 8f)
                    modelScale *= MathF.Min(1f, 2.2f / importedExtent);
            }
            enemyInstance.Transform.LocalScale = new Float3(modelScale, modelScale, modelScale);
            BindPresenter(actor, enemyInstance);
            _enemyViewCount++;
            return;
        }

        GameObject go = new GameObject(actor.Name);
        Scene.Current!.Add(go);
        TrackRuntimeRoot(go);
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        var placeholder = new AssetRef<Mesh>(BuiltinCubeMeshGuid);
        placeholder.EnsureLoaded();
        renderer.Mesh = placeholder;
        Material material = new(Shader.LoadDefault(DefaultShader.Unlit));
        material.SetColor("_MainColor", actor.MonsterType == 51 ? new Color(0.9f, 0.75f, 0.2f, 1f) : new Color(0.8f, 0.2f, 0.15f, 1f));
        renderer.Material = new AssetRef<Material>(material);
        go.Transform.Position = new Float3(position.X, 181.1f, position.Y);
        go.Transform.LocalScale = new Float3(1.2f, 2.2f, 1.2f);
        BindPresenter(actor, go);
    }

    private static float MaxPresentationMeshExtent(GameObject instance)
    {
        float extent = 0f;
        foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(includeInactive: true))
        {
            Mesh? mesh = renderer.Mesh.Res;
            if (mesh == null) continue;
            AABB bounds = mesh.bounds;
            extent = MathF.Max(extent, MathF.Max(bounds.Max.X - bounds.Min.X,
                MathF.Max(bounds.Max.Y - bounds.Min.Y, bounds.Max.Z - bounds.Min.Z)));
        }
        return extent;
    }

    /// <summary>
    /// The source drop currently contains the xiaobingyuanjing mesh but not every original
    /// MonsterModel prefab. Keep the authoritative ModelID binding in place and give the
    /// available fallback mesh a stable per-model material variant. The cache is shared by all
    /// actors of the same model, so GPU skinning/instancing still sees one material per variant.
    /// </summary>
    private void ApplyEnemyModelVariant(GameObject instance, int modelId)
    {
        Color tint = EnemyModelTint(modelId);
        foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(includeInactive: true))
            ApplyEnemyMaterialVariant(renderer.Materials, modelId, tint);
        foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true))
            ApplyEnemyMaterialVariant(renderer.Materials, modelId, tint);
    }

    private void ApplyEnemyMaterialVariant(List<AssetRef<Material>> materials, int modelId, Color tint)
    {
        for (int i = 0; i < materials.Count; i++)
        {
            Material? source = materials[i].Res;
            if (source == null) continue;
            var key = (modelId, source);
            if (!_enemyVariantMaterials.TryGetValue(key, out Material? variant))
            {
                variant = source.Clone();
                variant.SetColor("_MainColor", tint);
                _enemyVariantMaterials[key] = variant;
            }
            materials[i] = new AssetRef<Material>(variant);
        }
    }

    private static Color EnemyModelTint(int modelId) => modelId switch
    {
        20467 => new Color(0.55f, 0.72f, 1f, 1f),   // EliteMageArmy
        22082 => new Color(1f, 0.55f, 0.45f, 1f),    // YellowArmy_Lightred
        22079 => new Color(0.62f, 0.42f, 0.24f, 1f), // YellowArmy_Brown
        22502 => new Color(0.72f, 0.58f, 0.32f, 1f), // HorseShoulder
        22056 or 22035 => new Color(1f, 0.9f, 0.45f, 1f),
        _ => Color.White,
    };

    private void BindPresenter(SanguoFieldActor actor, GameObject instance)
    {
        // Imported hero/enemy prefabs carry the native Animator but do not all carry the
        // scene-side SanguoAnimator binding. Add the lightweight bridge at bind time so
        // Boss-only clips (SkillAttack_1/2, NormalAttack_2..4) use the same controller
        // lookup as the normal state machine instead of silently returning false.
        _ = instance.GetComponent<SanguoAnimator>() ?? instance.AddComponent<SanguoAnimator>();
        SanguoActorPresenter presenter = instance.GetComponent<SanguoActorPresenter>()
            ?? instance.AddComponent<SanguoActorPresenter>();
        presenter.Kernel = actor;
        presenter.ModelID = actor.ModelID;
        presenter.UsePresentationFrame = _hasPresentationFrame;
        presenter.PresentationKernelOrigin = _presentationKernelOrigin;
        presenter.PresentationOrigin = _presentationOrigin;
        presenter.PresentationForward = _presentationForward;
        presenter.PresentationRight = _presentationRight;
        presenter.PresentationDepthScale = 0.15f;
        presenter.ExternalUpdate = true;
        _presenters[actor] = presenter;
        if (!_presenterList.Contains(presenter)) _presenterList.Add(presenter);
        EnsureHud(actor, instance.Transform);
        actor.Health.Died += () =>
        {
            var presenter2 = _presenters.GetValueOrDefault(actor);
            _ = presenter2 != null && presenter2.PlaySkillClip("die");
            Debug.Log("[SanguoBattle] died: " + actor.Name);
        };
    }

    private void EnsureHud(SanguoFieldActor actor, Transform target)
    {
        if (_hudManager == null || _huds.ContainsKey(actor)) return;
        float damageHeight = _monsterDamageHeights.TryGetValue(actor.ID, out float authoredHeight)
            ? authoredHeight
            : _monsterModelsById.TryGetValue(actor.ModelID, out SanguoMonsterModel? model)
                ? model.DmgNumHeight
                : 2.8f;
        Hud hud = _hudManager.CreateHud(++_nextHudId)
            .Init(target, new Float3(0f, damageHeight, 0f));
        HudRelation relation = actor.Camp == SanguoBattleStage.PlayerCamp
            ? HudRelation.Team
            : HudRelation.Enemy;
        hud.SetBloodVisible(true, relation);
        _huds[actor] = hud;
        UpdateHud(actor, hud);
    }

    private void CreateHitParticles()
    {
        GameObject vfxObject = new("Battle Hit Particles");
        Scene.Current!.Add(vfxObject);
        TrackRuntimeRoot(vfxObject);
        ParticleSystemComponent particles = vfxObject.AddComponent<ParticleSystemComponent>();
        particles.PlayOnEnable = false;
        particles.Looping = false;
        particles.Duration = 0.35f;
        particles.MaxParticles = 256;
        particles.SimulationSpace = SimulationSpace.World;
        particles.Material = new AssetRef<Material>(new Material(Shader.LoadDefault(DefaultShader.Particle)));
        particles.Initial.StartLifetime = new MinMaxCurve(0.35f);
        particles.Initial.StartSpeed = new MinMaxCurve(2.5f);
        particles.Initial.StartSize = new MinMaxCurve(0.18f);
        particles.Initial.StartColor = new MinMaxGradient(new Color(1f, 0.75f, 0.15f, 1f));
        particles.Emission.Shape = EmissionShape.Sphere;
        particles.Emission.Radius = 0.2f;
        particles.Play();
        _hitParticles = particles;
    }

    private void CreateSkillParticles()
    {
        GameObject vfxObject = new("Battle Skill Particles");
        Scene.Current!.Add(vfxObject);
        TrackRuntimeRoot(vfxObject);
        ParticleSystemComponent particles = vfxObject.AddComponent<ParticleSystemComponent>();
        particles.PlayOnEnable = false;
        particles.Looping = false;
        particles.Duration = 0.28f;
        particles.MaxParticles = 384;
        particles.SimulationSpace = SimulationSpace.World;
        particles.Material = new AssetRef<Material>(new Material(Shader.LoadDefault(DefaultShader.Particle)));
        particles.Initial.StartLifetime = new MinMaxCurve(0.28f);
        particles.Initial.StartSpeed = new MinMaxCurve(4.5f);
        particles.Initial.StartSize = new MinMaxCurve(0.12f);
        particles.Initial.StartColor = new MinMaxGradient(new Color(0.35f, 0.65f, 1f, 1f));
        particles.Emission.Shape = EmissionShape.Sphere;
        particles.Emission.Radius = 0.12f;
        particles.Play();
        _skillParticles = particles;
    }

    private void CreateOutcomeUi()
    {
        GameObject canvasObject = new("Sanguo Outcome Canvas");
        GameCanvas canvas = canvasObject.AddComponent<GameCanvas>();
        canvas.UIScaleMode = ScaleMode.ScaleWithScreenSize;
        canvas.ReferenceResolution = new XEngine.Vector.Float2(1280f, 720f);
        canvas.MatchWidthOrHeight = 1f;

        GameObject textObject = new("Sanguo Outcome Text");
        textObject.SetParent(canvasObject, worldPositionStays: false);
        RectTransform rect = textObject.EnsureRectTransform();
        rect.AnchorMin = new XEngine.Vector.Float2(0.12f, 0.76f);
        rect.AnchorMax = new XEngine.Vector.Float2(0.88f, 0.96f);
        rect.SizeDelta = new XEngine.Vector.Float2(0f, 0f);
        rect.AnchoredPosition = new XEngine.Vector.Float2(0f, 0f);
        Text text = textObject.AddComponent<Text>();
        text.TextValue = "战斗进行中  ·  J 攻击  K 闪避  R 重新开始";
        text.TextColor = Color.White;
        text.Quality = FontQuality.High;

        Scene.Current!.Add(canvasObject);
        TrackRuntimeRoot(canvasObject);
        _outcomeCanvas = canvasObject;
        _outcomeText = text;
    }

    private void ShowOutcome()
    {
        if (_outcomeText == null || _stage == null) return;
        _outcomeText.TextValue = _stage.Won
            ? "胜利  ·  按 R 重新开始"
            : "战败  ·  按 R 重新开始";
        _outcomeText.TextColor = _stage.Won
            ? new Color(1f, 0.85f, 0.24f, 1f)
            : new Color(1f, 0.35f, 0.3f, 1f);
    }

    private void RestartBattle()
    {
        Debug.Log("[SanguoBattle] restart requested");
        Scene? scene = Scene.Current;
        for (int i = _runtimeRoots.Count - 1; i >= 0; i--)
        {
            GameObject root = _runtimeRoots[i];
            if (root.IsDisposed) continue;
            if (root.Scene == scene) scene?.Remove(root);
            root.Dispose();
        }
        _runtimeRoots.Clear();

        foreach (Material variant in _enemyVariantMaterials.Values)
            if (!variant.IsDisposed) variant.Dispose();
        _enemyVariantMaterials.Clear();
        _skills.Clear();
        _callBullets.Clear();
        _missiles.Clear();
        _casts.Clear();
        _presenters.Clear();
        _presenterList.Clear();
        _huds.Clear();
        _hudBloodPercents.Clear();
        _monsterModelsById.Clear();
        _monsterModelScales.Clear();
        _monsterDamageHeights.Clear();
        _hitByBullet.Clear();
        _liveBullets.Clear();
        _finishedCasts.Clear();
        _hitSetPool.Clear();

        _stage = null;
        _battleCamera = null;
        _leader = null;
        _audioDirector = null;
        _enemyCrowdRenderer?.ReleaseResources();
        _enemyCrowdRenderer = null;
        _hudManager = null;
        _hitParticles = null;
        _skillParticles = null;
        _outcomeCanvas = null;
        _outcomeText = null;
        _nextHudId = 0;
        _enemyViewCount = 0;
        _hasPresentationFrame = false;
        _battleTimeMs = 0f;
        _fixedAccumulator = 0f;
        _shakeRemaining = 0f;
        _shakeDuration = 0f;
        _shakeAmplitude = 0f;
        _over = false;
        _outcomeLogged = false;
        _performanceProbeReported = false;
        _performanceProbeWarmupFrames = 0;
        _performanceProbeFrames = 0;
        _performanceProbeFrameActive = false;
        _hudUpdateStep = 0;
        StartBattle();
    }

    private void EmitHitParticles(SanguoFieldActor actor)
    {
        if (_hitParticles == null) return;
        _hitParticles.Transform.Position = new Float3(actor.Position.X, 181.5f, actor.Position.Y);
        _hitParticles.Emit(6);
    }

    private void EmitSkillParticles(SanguoFieldActor actor)
    {
        if (_skillParticles == null) return;
        _skillParticles.Transform.Position = new Float3(actor.Position.X, 181.7f, actor.Position.Y);
        _skillParticles.Emit(10);
    }

    private void UpdateHud(SanguoFieldActor actor, Hud hud)
    {
        float percent = actor.Health.Hp / (float)Math.Max(1, actor.Health.MaxHp);
        if (!_hudBloodPercents.TryGetValue(actor, out float previous)
            || MathF.Abs(previous - percent) > 0.0001f)
        {
            _hudBloodPercents[actor] = percent;
            hud.SetBloodPercent(percent);
        }
        if (actor.Health.Dead)
            hud.SetSlotVisible(HudSlot.Blood, false);
    }

    private void PopHudNumber(SanguoFieldActor actor, int damage)
    {
        if (damage <= 0) return;
        _audioDirector?.PlayHit();
        if (_presenters.TryGetValue(actor, out SanguoActorPresenter? presenter))
            presenter.GameObject?.GetComponent<SanguoHitFlashController>()?.TriggerFlash();
        else
            _enemyCrowdRenderer?.TriggerEnemyHitFeedback(actor.ID);
        if (!_huds.TryGetValue(actor, out Hud? hud)) return;
        hud.PopNumber(0, damage, new Float3(0f, 0.5f, 0f));
        EmitHitParticles(actor);
        UpdateHud(actor, hud);
    }

    private bool _updateLogged;
    private float _updateCount;
    private float _lastHeartbeatMs;
    private int _hitEvents;
    private int _heartbeatHitEvents;
    private int _hudUpdateStep;

    public override void Update()
    {
        if (!_updateLogged)
        {
            _updateLogged = true;
            Debug.Log("[SanguoBattle] first Update tick, playing=" + Application.IsPlaying
                + ", stage=" + (_stage != null) + ", enemies=" + (_stage?.Enemies.Count ?? -1)
                + ", heroes=" + (_stage?.Heroes.Count ?? -1));
        }
        _updateCount += 1;
        if (_over && Input.Current.GetKeyDown(KeyCode.R))
        {
            RestartBattle();
            return;
        }
        if (_stage == null || _over) return;
        bool probeFrame = BeginPerformanceProbeFrame();
        if (probeFrame)
        {
            _performanceProbeFrameStartAllocated = GC.GetAllocatedBytesForCurrentThread();
            _performanceProbeFrameStartGen0 = GC.CollectionCount(0);
        }
        _fixedAccumulator += Math.Clamp(Time.DeltaTime, 0f, 0.25f);
        int steps = 0;
        while (_fixedAccumulator >= FixedStep && steps++ < 4)
        {
            SimulateFixedStep(FixedStep);
            _fixedAccumulator -= FixedStep;
        }
        if (probeFrame)
        {
            _performanceProbeSimulationAllocated += GC.GetAllocatedBytesForCurrentThread()
                - _performanceProbeFrameStartAllocated;
            _performanceProbeSimulationGen0 += GC.CollectionCount(0) - _performanceProbeFrameStartGen0;
            _performanceProbeLateStartAllocated = GC.GetAllocatedBytesForCurrentThread();
            _performanceProbeLateStartGen0 = GC.CollectionCount(0);
        }
    }

    private bool BeginPerformanceProbeFrame()
    {
        if (!_performanceProbe || _performanceProbeReported || _performanceProbeFrameActive)
            return false;
        if (_performanceProbeWarmupFrames < 120)
        {
            _performanceProbeWarmupFrames++;
            return false;
        }
        if (_performanceProbeFrames >= 600)
            return false;
        if (_performanceProbeFrames == 0)
        {
            _performanceProbeStartAllocated = GC.GetAllocatedBytesForCurrentThread();
            _performanceProbeStartGen0 = GC.CollectionCount(0);
        }
        _performanceProbeFrameActive = true;
        return true;
    }

    private void FinishPerformanceProbeFrame()
    {
        if (!_performanceProbeFrameActive) return;
        _performanceProbeLateAllocated += GC.GetAllocatedBytesForCurrentThread()
            - _performanceProbeLateStartAllocated;
        _performanceProbeLateGen0 += GC.CollectionCount(0) - _performanceProbeLateStartGen0;
        _performanceProbeFrameActive = false;
        _performanceProbeFrames++;
        if (_performanceProbeFrames < 600) return;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - _performanceProbeStartAllocated;
        int gen0 = GC.CollectionCount(0) - _performanceProbeStartGen0;
        Debug.Log("[SanguoPerf] 600-frame probe allocatedBytes=" + allocated + " gen0=" + gen0
            + " simulationAllocatedBytes=" + _performanceProbeSimulationAllocated
            + " simulationGen0=" + _performanceProbeSimulationGen0
            + " lateAllocatedBytes=" + _performanceProbeLateAllocated
            + " lateGen0=" + _performanceProbeLateGen0);
        _performanceProbeReported = true;
    }

    public override void LateUpdate()
    {
        Float2 leaderPosition = _leader?.Position ?? new Float2(0f, 0f);
        for (int i = 0; i < _presenterList.Count; i++)
        {
            SanguoActorPresenter presenter = _presenterList[i];
            int interval = 1;
            if (presenter.Kernel.Camp == SanguoBattleStage.EnemyCamp)
            {
                Float2 delta = presenter.Kernel.Position - leaderPosition;
                interval = delta.X * delta.X + delta.Y * delta.Y
                    > EnemyAnimationNearDistance * EnemyAnimationNearDistance ? 2 : 1;
            }
            presenter.SetAnimationFrameInterval(interval);
            if (!presenter.ShouldApplyPresentation(interval)) continue;
            presenter.ApplyKernelPose();
        }
        FinishPerformanceProbeFrame();
    }

    private void SimulateFixedStep(float deltaTime)
    {
        _battleTimeMs += deltaTime * 1000f;
        _spatialHash.Rebuild(_stage!.Heroes, _stage.Enemies);
        HandleInput(deltaTime);
        MonsterBrains(deltaTime);
        TickCasts(deltaTime);
        _stage!.Tick(deltaTime);
        _enemyCrowdRenderer?.SyncEnemies(_stage.Enemies, ResolveActorWorldPosition, ResolveActorScale, deltaTime);
        // Hudmesh already presents at 30 Hz. Keep the simulation at 60 Hz while matching the
        // update cadence so 234 logical actors do not force a dictionary walk every fixed step.
        if ((++_hudUpdateStep & 1) == 0)
        {
            foreach (KeyValuePair<SanguoFieldActor, Hud> pair in _huds)
                UpdateHud(pair.Key, pair.Value);
        }
        FollowCamera(deltaTime);
        if (_shakeRemaining > 0f)
            _shakeRemaining = MathF.Max(0f, _shakeRemaining - deltaTime);

        if (_stage.Won || _stage.Lost)
        {
            if (!_performanceProbe)
                _over = true;
            if (!_outcomeLogged)
            {
                _outcomeLogged = true;
                Debug.Log("[SanguoBattle] " + (_stage.Won ? "WIN" : "LOSE") + " at " + (_battleTimeMs / 1000f) + "s");
                ShowOutcome();
            }
            return;
        }

        if (_battleTimeMs - _lastHeartbeatMs < 2000f) return;
        _lastHeartbeatMs = _battleTimeMs;
        SanguoFieldActor? probeEnemy = _stage.Enemies.Count > 0 ? _stage.Enemies[0] : null;
        SanguoFieldActor? probeHero = _stage.Heroes.Count > 0 ? _stage.Heroes[0] : null;
        int chasing = 0, attacking = 0;
        for (int i = 0; i < _stage.Enemies.Count; i++)
        {
            SanguoFieldActor enemy = _stage.Enemies[i];
            if (enemy.StateMachine.State == SanguoActorState.Run) chasing++;
            if (enemy.StateMachine.State == SanguoActorState.Attack) attacking++;
        }
        Debug.Log("[SanguoBattle] t=" + (_battleTimeMs / 1000f) + "s enemy0="
            + (probeEnemy != null ? probeEnemy.Position.X + "," + probeEnemy.Position.Y + " state=" + probeEnemy.StateMachine.State : "none")
            + " hero0=" + (probeHero != null ? probeHero.Position.X + "," + probeHero.Position.Y + " hp=" + probeHero.Health.Hp : "none")
            + " chasing=" + chasing + " attacking=" + attacking
            + " hits=" + (_hitEvents - _heartbeatHitEvents) + " totalHits=" + _hitEvents);
        _heartbeatHitEvents = _hitEvents;
    }

    // ------------------------------------------------------------ input + control

    private void HandleInput(float deltaTime)
    {
        if (_leader == null) return;
        // 1–4 switch the controlled hero
        for (int i = 0; i < HeroPrefabs.Length; i++)
        {
            if (Input.Current.GetKeyDown(KeyCode.Number1 + i) && i < _stage.Heroes.Count)
            {
                _leaderIndex = i;
                _leader = _stage.Heroes[i];
                Debug.Log("[SanguoBattle] leader -> " + _leader.Name);
            }
        }
        SanguoFieldActor leader = _leader;

        // camera-relative WASD: the battle camera looks -Z by default, so screen-up is +Z here
        float moveX = 0f, moveY = 0f;
        if (Input.Current.GetKey(KeyCode.W)) moveY += 1f;
        if (Input.Current.GetKey(KeyCode.S)) moveY -= 1f;
        if (Input.Current.GetKey(KeyCode.A)) moveX -= 1f;
        if (Input.Current.GetKey(KeyCode.D)) moveX += 1f;
        var move = new Float2(moveX, moveY);
        if (Float2.Length(move) > 0.01f && leader.StateMachine.CanMove)
        {
            Float2 direction = Float2.Normalize(move);
            leader.Motor.MoveTo(leader.Position + direction * 3f);
            leader.StateMachine.TryRun();
            _casts.Remove(leader);                          // moving cancels a cast window
        }
        else
        {
            leader.Motor.Stop();
            if (leader.StateMachine.State == SanguoActorState.Run) leader.StateMachine.Reset();
        }

        if (Input.Current.GetKeyDown(KeyCode.J)) StartLeaderAttack();
        if (Input.Current.GetKeyDown(KeyCode.K)) leader.StateMachine.TryDodge();
    }

    /// <summary>Starts the leader's next combo skill: the currently-keyed chain successor, else the
    /// KeyPosition-1 opener of the hero's own set.</summary>
    private void StartLeaderAttack()
    {
        SanguoFieldActor leader = _leader!;
        if (!leader.StateMachine.CanAttack) return;

        int skillId;
        if (_casts.TryGetValue(leader, out SanguoCastState? open))
        {
            skillId = SanguoSkillRules.ChainNext(open.Skill, SanguoSkillRules.AttackChainKey, open.ElapsedMs);
            if (skillId == 0 && open.ElapsedMs < open.DurationMs) return;   // swing still busy, no window
        }
        else
        {
            skillId = 0;
        }
        if (skillId == 0) skillId = HeroFirstSkillId(leader.Name);
        if (skillId == 0 || !_skills.TryGetValue(skillId, out SanguoSkill? skill)) return;

        // snap onto the nearest enemy and face it
        SanguoFieldActor? target = FindNearestEnemy(leader);
        if (target != null)
        {
            leader.Motor.FaceTowards(target.Position);
            if (Float2.Length(target.Position - leader.Position) > 4.5f)
            {
                leader.Motor.MoveTo(target.Position);
                leader.StateMachine.TryRun();
                return;                                     // walk into range first
            }
            leader.Motor.Stop();
        }
        if (!leader.StateMachine.TryStartAttack(MathF.Max(0.3f, skill.SwitchAllTime / 1000f))) return;
        _casts[leader] = new SanguoCastState(skill);
        _audioDirector?.PlaySkill();
        TriggerCameraShake(0.18f, 0.12f);
        EmitSkillParticles(leader);
        var presenter = _presenters.GetValueOrDefault(leader);
        _ = presenter != null && presenter.PlaySkillClip(skill.AnimName);
    }

    // ------------------------------------------------------------ AI

    private void MonsterBrains(float deltaTime)
    {
        foreach (SanguoFieldActor enemy in _stage.Enemies)
        {
            if (enemy.Dead) continue;
            float cooldown = enemy.AiCooldown;
            enemy.AiCooldown = MathF.Max(0f, cooldown - deltaTime);
            if (enemy.StateMachine.Busy) continue;

            SanguoFieldActor? target = FindNearestHero(enemy);
            if (target == null) continue;
            float distance = Float2.Length(target.Position - enemy.Position);
            if (distance > 2.2f)
            {
                enemy.Motor.MoveTo(target.Position);
                enemy.StateMachine.TryRun();
            }
            else if (cooldown <= 0f)
            {
                enemy.Motor.FaceTowards(target.Position);
                enemy.Motor.Stop();
                enemy.StateMachine.TryStartAttack(0.6f);
                enemy.AiCooldown = 1.5f;
                // a plain melee hit: circle 2.2 m in front
                int attackerAtk = MonsterAttackOf(enemy);
                SanguoSkillRules.ResolveHits(_meleeSwing, enemy.Position, enemy.Facing,
                    _stage.Heroes, SanguoBattleStage.EnemyCamp, attackerAtk, 1f, _hitScratch);
                for (int hitIndex = 0; hitIndex < _hitScratch.Count; hitIndex++)
                {
                    SanguoHit hit = _hitScratch[hitIndex];
                    OnHeroHit(hit.Target, hit.Damage);
                }
            }
            else
            {
                enemy.Motor.Stop();
                enemy.StateMachine.Reset();
            }
        }
    }

    private int MonsterAttackOf(SanguoFieldActor enemy)
        => _stage?.AttackOf(enemy.ID) ?? 20;

    private SanguoFieldActor? FindNearestHero(SanguoFieldActor from)
        // The authored first wave starts roughly 54 m from the hero marker. Keep the
        // acquisition radius wide enough for that opening formation to enter the camera and
        // combat instead of leaving every real enemy prefab permanently Idle off-screen.
        => _spatialHash.FindNearest(from, SanguoBattleStage.PlayerCamp, 80f);

    private SanguoFieldActor? FindNearestEnemy(SanguoFieldActor from)
        => _spatialHash.FindNearest(from, SanguoBattleStage.EnemyCamp, 80f);

    // ------------------------------------------------------------ casts + bullets

    private void TickCasts(float deltaTime)
    {
        float deltaMs = deltaTime * 1000f;
        _finishedCasts.Clear();
        foreach ((SanguoFieldActor actor, SanguoCastState cast) in _casts)
        {
            if (actor.Dead)
            {
                _finishedCasts.Add(actor);
                continue;
            }
            foreach (SanguoSkillEvent ev in cast.Advance(deltaMs))
                FireEvent(actor, cast, ev);
            if (cast.Finished) _finishedCasts.Add(actor);
        }
        for (int i = 0; i < _finishedCasts.Count; i++) _casts.Remove(_finishedCasts[i]);

        // live bullets fly for their missile's total time and damage on their landing frames
        for (int i = _liveBullets.Count - 1; i >= 0; i--)
        {
            var entry = _liveBullets[i];
            float elapsed = entry.elapsedMs + deltaMs;
            int frame = (int)(elapsed / 1000f * 30f);
            SanguoMissile missile = entry.missile;
            if (missile.TotalTime > 0 && elapsed > missile.TotalTime)
            {
                ReleaseHitSet(entry.hit);
                _liveBullets.RemoveAt(i);
                continue;
            }
            if (!SanguoSkillRules.MissileLandsThisFrame(missile, frame)) continue;
            SanguoFieldActor owner = entry.owner;
            if (owner.Dead || _stage == null) continue;
            var alreadyHit = entry.hit;
            _spatialHash.CollectNearby(owner.Position, 5f, SanguoBattleStage.EnemyCamp, _nearbyScratch);
            for (int candidateIndex = 0; candidateIndex < _nearbyScratch.Count; candidateIndex++)
            {
                SanguoFieldActor candidate = _nearbyScratch[candidateIndex];
                if (candidate.Dead || alreadyHit.Contains(candidate.ID)) continue;
                if (Float2.Length(candidate.Position - owner.Position) > 5f) continue;   // reach
                var hitSet = alreadyHit;
                SanguoMissile shape = missile;
                bool inShape = shape.ShapeType switch
                {
                    2 => SanguoHitShapes.InCone(owner.Position, owner.Facing, candidate.Position,
                        shape.ShapeParam1, shape.ShapeParam2 * MathF.PI / 180f),
                    3 => SanguoHitShapes.InBox(owner.Position, owner.Facing, candidate.Position,
                        shape.ShapeParam1, shape.ShapeParam2),
                    _ => SanguoHitShapes.InCircle(owner.Position, candidate.Position,
                        shape.ShapeParam1 > 0f ? shape.ShapeParam1 : 3f),
                };
                if (!inShape) continue;
                hitSet.Add(candidate.ID);
                int damage = candidate.Health.ApplyHit(120, 1f);
                _hitEvents++;
                var targetPresenter = _presenters.GetValueOrDefault(candidate);
                targetPresenter?.PlayHurt();
                PopHudNumber(candidate, damage);
            }
            if (missile.DamageEndFrame > 0 && frame >= missile.DamageEndFrame)
            {
                ReleaseHitSet(entry.hit);
                _liveBullets.RemoveAt(i);
            }
        }
    }

    private void FireEvent(SanguoFieldActor actor, SanguoCastState cast, SanguoSkillEvent ev)
    {
        if (ev.EventType != 1) return;                      // 5 = sound (M6), others later
        if (!_callBullets.TryGetValue(ev.EventIntParam, out SanguoCallBullet bullet)) return;
        int missileId = bullet.BulletID;
        if (missileId == 0 || !_missiles.TryGetValue(missileId, out SanguoMissile missile)) return;
        HashSet<int> hitSet = _hitSetPool.Count > 0 ? _hitSetPool.Pop() : new HashSet<int>(8);
        hitSet.Clear();
        EmitSkillParticles(actor);
        TriggerCameraShake(0.12f, 0.09f);
        _liveBullets.Add((bullet, missile, actor, 0f, hitSet));
    }

    private void ReleaseHitSet(HashSet<int> hitSet)
    {
        hitSet.Clear();
        _hitSetPool.Push(hitSet);
    }

    // ------------------------------------------------------------ camera + hits

    private void PreparePresentationFrame(SanguoFieldActor kernelOrigin)
    {
        Scene? scene = Scene.Current;
        if (scene == null) return;
        foreach (GameObject sceneObject in scene.AllObjects)
        {
            if (sceneObject.Name != "Scene Camera" || sceneObject.GetComponent<Camera>() == null) continue;
            Transform reference = sceneObject.Transform;
            _presentationKernelOrigin = kernelOrigin.Position;
            _presentationForward = reference.Forward;
            _presentationRight = reference.Right;
            // Keep the authored Unity close camera unchanged.  The old presentation bridge
            // shifted the camera laterally and placed actors only 20 m in front of it, which
            // put the battle on the near side of the bridge rock instead of on the open plaza.
            // Map the kernel origin onto the authored close-frame target depth so the editor
            // camera sees the same bridge, water and distant gate composition as the scene.
            bool editorCloseFrame = Application.IsEditor;
            _presentationCameraPosition = reference.Position
                + _presentationRight * (editorCloseFrame ? 6f : 0f)
                - _presentationForward * (editorCloseFrame ? 8f : 0f);
            _presentationOrigin = _presentationCameraPosition
                - _presentationRight * (editorCloseFrame ? 2f : 9f)
                + _presentationForward * (editorCloseFrame ? 18f : 30f)
                - new Float3(0f, editorCloseFrame ? 2.5f : 4.5f, 0f);
            // Keep the authored Unity camera roll.  The scene fixture already uses the same
            // +Z-forward frame as XEngine; adding a half-turn around forward mirrors the whole
            // composition in GameView (rocks and trees swap sides) while leaving the mapped
            // actors in the opposite visual frame.  The earlier roll only compensated for the
            // old offscreen readback row order, which is handled by CaptureSceneFrame now.
            _presentationCameraRotation = reference.Rotation;
            _hasPresentationFrame = true;
            return;
        }
    }

    private Float3 PresentationPosition(Float2 position)
    {
        if (!_hasPresentationFrame)
            return new Float3(position.X, 181f, position.Y);
        Float2 delta = position - _presentationKernelOrigin;
        return _presentationOrigin
            + _presentationRight * delta.X
            + _presentationForward * (delta.Y * 0.15f);
    }

    private void FollowCamera(float deltaTime)
    {
        if (_battleCamera == null || _leader == null) return;
        float shakeEnvelope = _shakeRemaining > 0f && _shakeDuration > 0f
            ? _shakeRemaining / _shakeDuration
            : 0f;
        Float3 shakeOffset = shakeEnvelope > 0f
            ? _presentationRight * (MathF.Sin(_battleTimeMs * 0.19f) * _shakeAmplitude * shakeEnvelope)
                + Float3.UnitY * (MathF.Cos(_battleTimeMs * 0.23f) * _shakeAmplitude * 0.55f * shakeEnvelope)
            : Float3.Zero;
        if (_roleFixture != RoleFixtureMode.None && _hasPresentationFrame)
        {
            // Keep the fixture centered on the first hero in presentation space. The kernel still
            // simulates the complete battle, but this opt-in camera removes the authored 75 m
            // scene framing from role texture/material inspection. A close fixture puts a roughly
            // two-metre role across most of a 720 px GameView; mid keeps the full silhouette and
            // nearby lighting landmarks. Both paths use native render scale and place the actor
            // inside the near LOD range; no global quality setting is changed by this fixture.
            Float3 target = PresentationPosition(_leader.Position) + new Float3(0f, 1.05f, 0f);
            float distance = RoleFixtureDistance(_roleFixture);
            Float3 desiredPosition = target - _presentationForward * distance
                + new Float3(0f, _roleFixture == RoleFixtureMode.Close ? 0.25f : 0.7f, 0f)
                + shakeOffset;
            Float3 position = _battleCamera.Transform.Position;
            float blend = Math.Clamp(deltaTime * 12f, 0f, 1f);
            _battleCamera.Transform.Position = position + (desiredPosition - position) * blend;
            _battleCamera.Transform.LookAt(target, Float3.UnitY);
            return;
        }
        if (_hasPresentationFrame)
        {
            Float3 target = PresentationPosition(_leader.Position);
            // The authored close camera already sits 75 m from the presentation origin.  Moving
            // it toward the target each frame put the camera inside the bridge rock.  Keep the
            // camera fixture fixed and let the presentation mapping carry actor motion instead.
            Float3 desiredPosition = _presentationCameraPosition + shakeOffset;
            Float3 position = _battleCamera.Transform.Position;
            float blend = Math.Clamp(deltaTime * 8f, 0f, 1f);
            _battleCamera.Transform.Position = position + (desiredPosition - position) * blend;
            _battleCamera.Transform.Rotation = _presentationCameraRotation;
            return;
        }
        // Keep a stable third-person offset. Using the look target itself as the position target
        // collapses the camera to roughly 12 m from the actor and leaves only a tiny hero strip
        // at the bottom of the GameView.
        Float3 fallbackTarget = new(_leader.Position.X, 181f, _leader.Position.Y);
        // Match the authored Unity framing: keep enough distance to show the plaza and
        // the approaching wave instead of letting the nearest rock fill the GameView.
        Float3 fallbackDesiredPosition = fallbackTarget + new Float3(0f, 24f, -65f) + shakeOffset;
        Float3 fallbackPosition = _battleCamera.Transform.Position;
        float fallbackBlend = Math.Clamp(deltaTime * 6f, 0f, 1f);
        _battleCamera.Transform.Position = fallbackPosition
            + (fallbackDesiredPosition - fallbackPosition) * fallbackBlend;
        // Resolve the view from the target and a world-up vector instead of relying on
        // Euler-axis conventions. This keeps the camera upright while the follow target
        // moves across the imported plaza.
        _battleCamera.Transform.LookAt(fallbackTarget, Float3.UnitY);
        // XEngine camera clip-space has the image origin inverted relative to the scene
        // authoring convention; compensate with a pure roll after LookAt so the plaza is
        // upright while preserving the target direction.
        _battleCamera.Transform.LocalRotation =
            Quaternion.FromEuler(0f, 0f, 180f) * _battleCamera.Transform.LocalRotation;
    }

    private void OnHeroHit(SanguoFieldActor hero, int damage)
    {
        // the kernel already applied the damage (ResolveHits); this only drives the feedback
        _hitEvents++;
        TriggerCameraShake(0.28f, 0.16f);
        PopHudNumber(hero, damage);
        if (hero.Health.Dead) return;
        hero.StateMachine.TakeHurt();
        var presenter = _presenters.GetValueOrDefault(hero);
        presenter?.PlayHurt();
    }

    private void TriggerCameraShake(float amplitude, float duration)
    {
        if (amplitude <= 0f || duration <= 0f) return;
        _shakeAmplitude = MathF.Max(_shakeAmplitude, amplitude);
        _shakeDuration = MathF.Max(_shakeDuration, duration);
        _shakeRemaining = MathF.Max(_shakeRemaining, duration);
    }
}
