using System;
using System.Collections.Generic;

using SanGuoXEngine.Battle;
using SanGuoXEngine.Animation;
using SanGuoXEngine.Characters;
using SanGuoXEngine.Data;
using SanGuoXEngine.Audio;
using SanGuoXEngine.UI;

using XEngine.Animation;
using XEngine.CameraRig;
using XEngine.Hudmesh;
using XEngine.BoneCloth;
using XEngine.Runtime;
using XEngine.Runtime.ParticleSystem;
using XEngine.Runtime.ParticleSystem.Modules;
using XEngine.Runtime.Rendering;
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
    /// <summary>Authoritative TaoYuan heightfield sampled for fallback ground placement.</summary>
    public SanguoTerrainHeightField? HeightField;
    /// <summary>Optional DotRecast NavMesh motor supplying exact polygon Y height.</summary>
    public SanguoNavMotor? NavMotor;
    /// <summary>Fallback ground Y when no TaoYuan terrain grid is loaded (e.g. isolated unit tests).</summary>
    public float FallbackGroundY = SanguoTerrainHeightField.DefaultFallbackY;

    public SanguoFieldActor Kernel = new();
    /// <summary>When true, the battle driver applies poses in one contiguous loop.</summary>
    public bool ExternalUpdate;
    /// <summary>Resolved MonsterData.ModelID for diagnostics and visual variant binding.</summary>
    public int ModelID;
    /// <summary>Base animation playback speed multiplier (1.0 = exact Unity 30fps timing).</summary>
    public float BaseAnimSpeed = 1.0f;

    private SanguoAnimator? _animator;
    private Animator? _nativeAnimator;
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
        _nativeAnimator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
        SetAnimatorSpeed(1f);
        PlayState(SanguoActorState.Idle, 0f);
    }

    public override void LateUpdate()
    {
        if (ExternalUpdate) return;
        ApplyKernelPose();
    }

    /// <summary>Sets real-time Animator speed (0f for HitStop freeze, 1f normal playback scaled by <see cref="BaseAnimSpeed"/>).</summary>
    public void SetAnimatorSpeed(float speed)
    {
        float effective = speed <= 0f ? 0f : speed * MathF.Max(0.1f, BaseAnimSpeed);
        if (_animator != null && !_animatorBroken)
        {
            try
            {
                _animator.Speed = effective;
                return;
            }
            catch (Exception) { }
        }
        _nativeAnimator ??= GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
        if (_nativeAnimator != null)
            _nativeAnimator.Speed = effective;
    }

    public void ApplyKernelPose()
    {
        if (Kernel == null) return;
        float groundY = NavMotor is { UsedNavMesh: true, HasLastGroundY: true }
            ? NavMotor.LastGroundY
            : HeightField != null
                ? HeightField.SampleHeight(Kernel.Position.X, Kernel.Position.Y, FallbackGroundY)
                : FallbackGroundY;
        Float3 position = new(Kernel.Position.X, groundY, Kernel.Position.Y);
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

    /// <summary>Plays the skill's animation by name (resolving jws2 short aliases to full hero
    /// controller states), returns its authored clip duration, and marks <c>_lastPlayed</c> so the
    /// same-frame <see cref="ApplyKernelPose"/> does not overwrite it with <c>NormalAttack_1</c>.</summary>
    public bool PlaySkillClip(string animName) => PlaySkillClip(animName, out _);

    public bool PlaySkillClip(string animName, out float clipDuration)
    {
        clipDuration = 0f;
        if (_animator == null || _animatorBroken || string.IsNullOrEmpty(animName)) return false;
        try
        {
            if (TryPlayStateAndMeasure(animName, 0.06f, out clipDuration))
                return true;

            // Map jws2 battle-table short AnimName entries (n1..n4, s1..s4, sa_1/sa_2) to the
            // actual imported Hero_*.controller state names.
            string[] candidates = ResolveSkillStateCandidates(animName);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (TryPlayStateAndMeasure(candidates[i], 0.06f, out clipDuration))
                    return true;
            }
            return false;
        }
        catch (Exception error)
        {
            Debug.LogError("[SanguoBattle] animation play failed: " + error.Message);
            _animatorBroken = true;                             // no controller bound: stay silent
            return false;
        }
    }

    private bool TryPlayStateAndMeasure(string stateName, float fade, out float clipDuration)
    {
        clipDuration = 0f;
        if (_animator == null || !_animator.Play(stateName, fade))
            return false;
        // Prevent same-frame LateUpdate ApplyKernelPose() from overwriting a skill/Musou/combo clip
        // with NormalAttack_1 when StateMachine just transitioned Idle/Run -> Attack!
        if (Kernel != null)
            _lastPlayed = Kernel.StateMachine.State;
        float rawDuration = _animator.GetClipDuration(stateName);
        clipDuration = rawDuration > 0f ? rawDuration / MathF.Max(0.1f, BaseAnimSpeed) : 0f;
        return true;
    }

    public static string[] ResolveSkillStateCandidates(string animName) => animName.ToLowerInvariant() switch
    {
        "n1" or "attack" => ["NormalAttack_1", "NormalAttack_1_1"],
        "n1_1" => ["NormalAttack_1_1", "NormalAttack_1"],
        "n2" => ["NormalAttack_2", "NormalAttack_1"],
        "n3" => ["NormalAttack_3", "NormalAttack_2"],
        "n4" => ["NormalAttack_4", "NormalAttack_3"],
        "s1" or "s1_1" or "skill1" or "skillattack_1" => ["SkillAttack_1", "SkillAttack_1_1"],
        "s1_2" => ["SkillAttack_1_2", "SkillAttack_1"],
        "s1_3" => ["SkillAttack_1_3", "SkillAttack_2"],
        "s2" or "skill2" or "skillattack_2" => ["SkillAttack_2", "SkillAttack_1_2", "SkillAttack_1"],
        "s3" or "skill3" or "skillattack_3" => ["SkillAttack_3", "SkillAttack_1_3", "SkillAttack_2"],
        "s4" or "skill4" or "skillattack_4" => ["SkillAttack_4", "SA_2", "SA_1"],
        "sa" or "sa_1" or "musou" => ["SA_1", "SA_2", "SkillAttack_2"],
        "sa_2" => ["SA_2", "SA_1"],
        "dodge" => ["dodge"],
        "idle" => ["idle_loop"],
        "run" => ["run_loop"],
        _ => Array.Empty<string>(),
    };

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
            SanguoActorState.Dodge => "dodge",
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

    private static readonly Dictionary<string, (Guid RightFbx, Guid LeftFbx, Guid Material)> HeroWeaponAssets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["GuanYu"] = (new("e1000001-5496-4a01-8001-000000000001"), Guid.Empty, new("e1200001-5496-4a01-8201-000000000001")),
        ["ZhaoYun"] = (new("e1000002-5496-4a01-8001-000000000002"), Guid.Empty, new("6979ef8c-0b75-50df-c3f4-47c6e2814ba8")),
        ["LiuBei"] = (new("e1000003-5496-4a01-8001-000000000003"), new("e1000004-5496-4a01-8001-000000000004"), new("e1200003-5496-4a01-8203-000000000001")),
        ["ZhangFei"] = (new("e1000005-5496-4a01-8001-000000000005"), Guid.Empty, new("e1200005-5496-4a01-8205-000000000001")),
        ["LvBu"] = (new("e1000006-5496-4a01-8001-000000000006"), Guid.Empty, new("e1200006-5496-4a01-8206-000000000001")),
        ["Hero_LvBu"] = (new("e1000006-5496-4a01-8001-000000000006"), Guid.Empty, new("e1200006-5496-4a01-8206-000000000001")),
    };

    private readonly Dictionary<int, SanguoSkill> _skills = new();
    private readonly Dictionary<int, SanguoCallBullet> _callBullets = new();
    private readonly Dictionary<int, SanguoMissile> _missiles = new();
    private readonly Dictionary<SanguoFieldActor, SanguoCastState> _casts = new();
    private readonly Dictionary<SanguoFieldActor, SanguoActorPresenter> _presenters = new();
    private readonly List<SanguoActorPresenter> _presenterList = new(40);
    private readonly Dictionary<SanguoFieldActor, SanguoNavMotor> _navMotors = new();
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
    private SanguoHudMeshBridge? _hudMeshBridge;
    private ParticleSystemComponent? _hitParticles;
    private ParticleSystemComponent? _skillParticles;
    private SanguoAudioDirector? _audioDirector;
    private SanguoEnemyCrowdRenderer? _enemyCrowdRenderer;
    private SanguoTerrainHeightField? _heightField;
    private SanguoCombatVfxDirector? _vfxDirector;
    private SanguoBattleHudController? _battleHud;
    private SanguoCutsceneDirector? _cutsceneDirector;
    private readonly SanguoBossController _bossController = new();
    private CameraRigBrain? _cameraRigBrain;
    private CameraRigImpulseSource? _impulseSource;
    private CameraRigTargetGroup? _bossTargetGroup;
    private CameraRigCollider? _cameraCollider;
    private readonly SanguoRpgCameraController _rpgCamera = new();
    private readonly float[] _skillCooldowns = new float[3];
    private GameObject? _moveTargetRing;
    private float _moveTargetRingTimer;
    private float _hitStopRemaining;
    private float _musouGauge = 50f;
    private float _musouCooldown;
    private int _comboCount;
    private float _comboResetTimer;
    private int _navStaggerCounter;
    private float _dodgeRemaining;
    private Float3 _dodgeDirection;
    private const float DodgeSpeed = 8.5f;
    private const float DodgeDuration = 0.55f;
    /// <summary>Keep all 4 playable heroes and Boss LvBu invincible (full HP lock while preserving
    /// damage numbers, hit flash, combo, Musou gain, and poise break) for skill testing.</summary>
    public bool InvincibleHeroesAndBoss = true;
    /// <summary>Global hero animation playback speed multiplier (1.0 = exact Unity 30fps speed).</summary>
    public float HeroAnimSpeed = 1.0f;
    private readonly List<GameObject> _runtimeRoots = new();
    private readonly List<Transform> _weaponMeshTransforms = new(8);
    private GameObject? _outcomeCanvas;
    private Text? _outcomeText;
    private long _nextHudId;
    private int _enemyViewCount;

    private SanguoBattleStage? _stage;
    private Camera? _battleCamera;
    private SanguoFieldActor? _leader;
    private int _leaderIndex;
    private bool _roleShowcase;
    private RoleFixtureMode _roleFixture;
    public float MusouGauge => _musouGauge;
    public int ComboCount => _comboCount;
    public SanguoBossController BossController => _bossController;
    public SanguoTerrainHeightField? HeightField => _heightField;
    public SanguoRpgCameraController RpgCamera => _rpgCamera;
    public ReadOnlySpan<float> SkillCooldowns => _skillCooldowns;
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
            && string.Equals(System.Environment.GetEnvironmentVariable("SANGUO_ROLE_SHOWCASE"), "1", StringComparison.Ordinal);
        _roleFixture = Application.IsEditor
            ? ParseRoleFixture(System.Environment.GetEnvironmentVariable("SANGUO_ROLE_FIXTURE"))
            : RoleFixtureMode.None;
        if (_roleFixture != RoleFixtureMode.None) _roleShowcase = true;
        _performanceProbe = Application.IsEditor
            && string.Equals(System.Environment.GetEnvironmentVariable("SANGUO_PERF_PROBE"), "1", StringComparison.Ordinal);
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

        _heightField = SanguoTerrainHeightField.TryLoadDefault();
        // Ensure any baked NavMeshSurface in the active scene is loaded and registered before
        // spawning heroes/boss (OnEnable ordering across GameObjects is not guaranteed).
        if (!XEngine.Runtime.Navigation.NavMesh.HasNavMesh && Scene.Current != null)
        {
            foreach (GameObject sceneObj in Scene.Current.AllObjects)
            {
                if (sceneObj.GetComponent<XEngine.AI.Navigation.NavMeshSurface>() is XEngine.AI.Navigation.NavMeshSurface surface)
                {
                    if (surface.NavMeshData.AssetID != Guid.Empty)
                        surface.NavMeshData.EnsureLoaded();
                    if (surface.BakedData != null)
                        XEngine.Runtime.Navigation.NavMesh.AddNavMeshData(surface.BakedData);
                }
            }
        }
        _bossController.Reset();
        _stage = new SanguoBattleStage(layout, monsters, values);
        _stage.ActorSpawned += SpawnActorView;
        _hudMeshBridge = new SanguoHudMeshBridge();
        _hudManager = _hudMeshBridge.InitializeHudManager();
        if (_hudManager.GameObject.Scene == null)
            Scene.Current!.Add(_hudManager.GameObject);
        TrackRuntimeRoot(_hudManager.GameObject);
        CreateHitParticles();
        CreateSkillParticles();

        // Configure pure realtime Surface Cache GI (SCGI) + warm jws2 TaoYuan dusk sunset lighting
        // (no baked lightmaps; eliminates dark/misaligned lightmap patches on stairs & plaza).
        ConfigureSceneLighting(Scene.Current!);

        Volume? postVolume = null;
        foreach (GameObject sceneObj in Scene.Current!.AllObjects)
        {
            postVolume = sceneObj.GetComponent<Volume>();
            if (postVolume != null) break;
        }
        GameObject vfxHost = new("Sanguo Combat VFX");
        Scene.Current!.Add(vfxHost);
        TrackRuntimeRoot(vfxHost);
        _vfxDirector = vfxHost.AddComponent<SanguoCombatVfxDirector>();
        _vfxDirector.Initialize(Scene.Current!, postVolume);

        GameObject audioObject = new("Sanguo Audio");
        Scene.Current!.Add(audioObject);
        TrackRuntimeRoot(audioObject);
        _audioDirector = audioObject.AddComponent<SanguoAudioDirector>();
        _audioDirector.StartBattleLoop();

        GameObject hudHost = new("Sanguo Battle HUD Host");
        Scene.Current!.Add(hudHost);
        TrackRuntimeRoot(hudHost);
        _battleHud = hudHost.AddComponent<SanguoBattleHudController>();
        _battleHud.Initialize(Scene.Current!);
        _battleHud.AttackClicked += () =>
        {
            if (_leader == null) return;
            GetOrCreateNavMotor(_leader, 0.45f).ClearPath();
            StartLeaderAttack();
        };
        _battleHud.SkillSlotClicked += slot =>
        {
            if (_leader == null) return;
            GetOrCreateNavMotor(_leader, 0.45f).ClearPath();
            StartLeaderSkillSlot(slot);
        };
        _battleHud.DodgeClicked += () => TriggerLeaderDodge(XEngine.Vector.Float2.Zero);
        _battleHud.MusouClicked += () =>
        {
            if (_leader == null) return;
            GetOrCreateNavMotor(_leader, 0.45f).ClearPath();
            TriggerLeaderMusou();
        };
        _battleHud.SwitchHeroClicked += idx => SwitchLeader(idx);
        _battleHud.ToggleCameraClicked += () => _rpgCamera.ToggleMode();

        GameObject cutsceneHost = new("Sanguo Cutscene Director");
        Scene.Current!.Add(cutsceneHost);
        TrackRuntimeRoot(cutsceneHost);
        _cutsceneDirector = cutsceneHost.AddComponent<SanguoCutsceneDirector>();
        _cutsceneDirector.Initialize(Scene.Current!);
        _cutsceneDirector.CutsceneSignal += OnCutsceneSignal;

        CreateOutcomeUi();

        // the four playable heroes enter at the authored spawn marker on real TaoYuan ground
        List<SanguoMonsterValue> heroValues = [];
        foreach ((string name, _) in HeroPrefabs)
            heroValues.Add(new SanguoMonsterValue { GroupID = 0, Difficulty = 1, Hp = 1200, Atk = 120, Def = 25 });
        List<SanguoFieldActor> heroes = _stage.SpawnHeroes(
            new[] { HeroFirstSkillId("GuanYu"), HeroFirstSkillId("ZhaoYun"), HeroFirstSkillId("LiuBei"), HeroFirstSkillId("ZhangFei") },
            new[] { "GuanYu", "ZhaoYun", "LiuBei", "ZhangFei" }, heroValues);
        for (int i = 0; i < heroes.Count; i++)
        {
            heroes[i].Health.Invincible = InvincibleHeroesAndBoss;
            heroes[i].StateMachine.DodgeLock = 0.72f;
        }

        // Position the 4-hero squad on the open TaoYuan plaza facing LvBu & the Yellow Turban vanguard,
        // snapped cleanly onto the baked DotRecast NavMesh when available.
        Float2 plazaSpawn = new(118f, 734f);
        Float2 plazaForward = new(0f, -1f);
        for (int i = 0; i < heroes.Count; i++)
        {
            Float2 targetXZ = plazaSpawn + new Float2((i - 1.5f) * 2.1f, (i % 2) * 0.8f);
            SanguoNavMotor heroMotor = GetOrCreateNavMotor(heroes[i], 0.45f);
            float hintY = _heightField?.SampleHeight(targetXZ.X, targetXZ.Y, SanguoTerrainHeightField.DefaultFallbackY)
                ?? SanguoTerrainHeightField.DefaultFallbackY;
            if (heroMotor.TrySnapToGround(targetXZ, hintY, 6f, out Float3 snapped, _heightField))
                targetXZ = new Float2(snapped.X, snapped.Z);
            heroes[i].Position = targetXZ;
            heroes[i].Motor.FaceTowards(heroes[i].Position + plazaForward * 10f);
        }

        // bind the hero prefabs + commercial cloth/sockets + weapon trails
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
            instance.Transform.Position = ResolveWorldPosition(heroes[i].Position);
            SanguoHeroRigConfig.ConfigureHeroRig(instance, HeroPrefabs[i].Name);
            AttachHeroWeapons(instance, HeroPrefabs[i].Name);
            _vfxDirector.AttachHeroWeaponTrail(instance, HeroPrefabs[i].Name);
            BindPresenter(heroes[i], instance);
        }
        _leader = heroes.Count > 0 ? heroes[0] : null;
        _leaderIndex = 0;
        RefreshHeroNameplates();

        // TaoYuanBattle contains the authoring camera used by the scene capture workflow. Keep
        // that camera available in edit mode, but do not render it alongside the battle camera
        // during Play or every frame pays for a second full scene pipeline.
        foreach (GameObject sceneObject in Scene.Current!.AllObjects)
        {
            if (sceneObject.Name == "Scene Camera"
                && sceneObject.GetComponent<Camera>() is Camera authoringCamera)
                authoringCamera.Enabled = false;
        }

        // Commercial Desktop-High battle camera on real TaoYuan terrain with CameraRig Impulse,
        // TargetGroup (Hero + LvBu Boss), SphereCast obstacle pullback, HDR + 4-cascade shadows.
        GameObject cameraGo = new("Battle Camera");
        Scene.Current!.Add(cameraGo);
        TrackRuntimeRoot(cameraGo);
        Float3 initialTarget = _leader != null
            ? ResolveWorldPosition(_leader.Position, _rpgCamera.TargetHeightOffset)
            : new Float3(111f, 204f, 777f);
        _rpgCamera.BaseFieldOfView = _roleShowcase ? 38f : SanguoRpgCameraController.DefaultFieldOfView;
        _rpgCamera.Reset(initialTarget);
        cameraGo.Transform.Position = _rpgCamera.CurrentPosition;
        cameraGo.Transform.LookAt(initialTarget, Float3.UnitY);

        _battleCamera = cameraGo.AddComponent<Camera>();
        _battleCamera.FieldOfView = _rpgCamera.CurrentFieldOfView;
        _battleCamera.ClearFlags = CameraClearFlags.Skybox;
        _battleCamera.HDR = true;
        _battleCamera.RenderScale = 1f;
        _battleCamera.NearClipPlane = 0.25f;
        _battleCamera.FarClipPlane = 4000f;

        StandardAdditionalCameraData cameraData = cameraGo.AddComponent<StandardAdditionalCameraData>();
        cameraData.RenderShadows = true;
        cameraData.RenderPostProcessing = true;

        _cameraRigBrain = cameraGo.AddComponent<CameraRigBrain>();
        _cameraRigBrain.DefaultBlend = BlendDefinition.EaseInOut(0.45f);
        var listener = cameraGo.AddComponent<CameraRigImpulseListener>();
        listener.Gain = 1f;
        listener.RotationGain = 2.2f;
        _impulseSource = cameraGo.AddComponent<CameraRigImpulseSource>();
        _impulseSource.ImpulseDuration = 0.24f;
        _impulseSource.Frequency = 18f;
        _cameraCollider = cameraGo.AddComponent<CameraRigCollider>();
        _cameraCollider.CameraRadius = 0.35f;
        _cameraCollider.MinimumDistanceFromTarget = 1.5f;

        GameObject targetGroupGo = new("Boss Target Group");
        Scene.Current!.Add(targetGroupGo);
        TrackRuntimeRoot(targetGroupGo);
        _bossTargetGroup = targetGroupGo.AddComponent<CameraRigTargetGroup>();
        if (_leader != null && _presenters.TryGetValue(_leader, out SanguoActorPresenter? leaderPres) && leaderPres.GameObject != null)
            _bossTargetGroup.AddMember(leaderPres.GameObject, weight: 3.0f, radius: 1.2f);

        if (string.Equals(System.Environment.GetEnvironmentVariable("SANGUO_BATCH_PROBE"), "1", StringComparison.Ordinal))
            CreateBatchProbe();

        // Put the boss into the same kernel before the wave so it participates in targeting,
        // health and the win condition while keeping the editor view visually grounded.
        Float2 bossXZ = new(120f, 724f);
        if (XEngine.Runtime.Navigation.NavMesh.HasNavMesh
            && XEngine.Runtime.Navigation.NavMesh.SamplePosition(new Float3(bossXZ.X, 204f, bossXZ.Y), out XEngine.Runtime.Navigation.NavMeshHit bossHit, 6f))
            bossXZ = new Float2(bossHit.Position.X, bossHit.Position.Z);
        SanguoFieldActor boss = _stage.SpawnBoss(bossXZ, new Float2(0f, -1f));
        boss.Health.Invincible = InvincibleHeroesAndBoss;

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
        Float3 probeOrigin = ResolveWorldPosition(new Float2(100f, 700f), 1.5f);
        const int side = 8;
        const float spacing = 5f;
        for (int i = 0; i < side * side; i++)
        {
            int x = i % side;
            int z = i / side;
            GameObject staticObject = new($"BatchProbe.Static.{i}") { IsStatic = true };
            scene.Add(staticObject);
            TrackRuntimeRoot(staticObject);
            staticObject.Transform.Position = probeOrigin + new Float3(x * spacing, 0f, z * spacing);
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
            dynamicObject.Transform.Position = probeOrigin + new Float3(40f + x * spacing, 0f, z * spacing);
            dynamicObject.Transform.LocalScale = new Float3(2.5f, 2.5f, 2.5f);
            MeshRenderer renderer = dynamicObject.AddComponent<MeshRenderer>();
            renderer.Mesh = mesh;
            renderer.Material = material;
        }

        Debug.Log("[SanguoBatchProbe] spawned 64 static + 64 dynamic instances");
    }

    private int HeroFirstSkillId(string hero)
        => HeroSkillIdBySlot(hero, keyPosition: 1);

    private int HeroSkillIdBySlot(string hero, int keyPosition)
    {
        string folder = $"Hero_{hero}/";
        foreach (SanguoSkill skill in _skills.Values)
            if (skill.KeyPosition == keyPosition && skill.SkillResource.Contains(folder, StringComparison.Ordinal))
                return skill.ID;
        // Fallback: pick nth distinct active combat skill for this hero (never dodge/getin/getout/win).
        if (keyPosition > 1)
        {
            int seen = 1;
            foreach (SanguoSkill skill in _skills.Values)
            {
                if (!skill.SkillResource.Contains(folder, StringComparison.Ordinal)) continue;
                if (skill.KeyPosition == 1) continue;
                if (skill.AnimName is "dodge" or "getin" or "getout" or "win" or "idle" or "run") continue;
                seen++;
                if (seen == keyPosition) return skill.ID;
            }
        }
        return 0;
    }

    private SanguoNavMotor GetOrCreateNavMotor(SanguoFieldActor actor, float radius = 0.45f)
    {
        if (_navMotors.TryGetValue(actor, out SanguoNavMotor? existing))
            return existing;
        var motor = new SanguoNavMotor
        {
            AgentRadius = radius,
            CornerArriveRadius = radius * 0.85f,
            RepathInterval = 0.28f + ((_navStaggerCounter++ & 7) * 0.025f),
        };
        float hintY = _heightField?.SampleHeight(actor.Position.X, actor.Position.Y, SanguoTerrainHeightField.DefaultFallbackY)
            ?? SanguoTerrainHeightField.DefaultFallbackY;
        motor.TrySnapToGround(actor.Position, hintY, 8f, out _, _heightField);
        motor.StaggerRepath((_navStaggerCounter & 7) * 0.04f);
        _navMotors[actor] = motor;
        return motor;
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
            var enemyClips = LoadEnemyCrowdAnimationClips();
            if (crowd.InitializeFromPrefab(templateRig, enemyClips))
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

    private static readonly Guid[] EnemyCrowdClipGuids =
    [
        new("0ba633df-ddc0-fb3b-e912-cf2ba854cbf8"), // idle_loop
        new("92f5e7d4-d35b-1f66-8902-480a123ec10f"), // run_loop
        new("1d57754d-574d-a40c-d3a5-2d850fe1841f"), // NormalAttack_1
        new("34319f6c-5672-fded-8d27-62368868ebca"), // hurt
        new("79479692-9bc9-2790-4417-a83691dac31d"), // die
    ];

    private static List<AnimationClip> LoadEnemyCrowdAnimationClips()
    {
        var clips = new List<AnimationClip>(EnemyCrowdClipGuids.Length);
        for (int i = 0; i < EnemyCrowdClipGuids.Length; i++)
        {
            var clipRef = new AssetRef<AnimationClip>(EnemyCrowdClipGuids[i]);
            clipRef.EnsureLoaded();
            if (clipRef.Res != null)
                clips.Add(clipRef.Res);
        }
        return clips;
    }

    private Float3 ResolveWorldPosition(Float2 kernelXZ, float yOffset = 0f)
    {
        if (_heightField != null)
            return _heightField.ResolveWorldPosition(kernelXZ.X, kernelXZ.Y, yOffset);
        if (XEngine.Runtime.Navigation.NavMesh.HasNavMesh
            && XEngine.Runtime.Navigation.NavMesh.SamplePosition(
                new Float3(kernelXZ.X, SanguoTerrainHeightField.DefaultFallbackY + 2f, kernelXZ.Y),
                out XEngine.Runtime.Navigation.NavMeshHit hit,
                10f))
        {
            return new Float3(kernelXZ.X, hit.Position.Y + yOffset, kernelXZ.Y);
        }
        return new Float3(kernelXZ.X, SanguoTerrainHeightField.DefaultFallbackY + yOffset, kernelXZ.Y);
    }

    private Float3 ResolveActorWorldPosition(SanguoFieldActor actor)
    {
        if (_navMotors.TryGetValue(actor, out SanguoNavMotor? motor)
            && motor is { UsedNavMesh: true, HasLastGroundY: true })
        {
            return new Float3(actor.Position.X, motor.LastGroundY, actor.Position.Y);
        }
        return ResolveWorldPosition(actor.Position);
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
            enemyInstance.Transform.Position = ResolveWorldPosition(position);
            if (actor.ID == SanguoBossController.LvBuActorId)
            {
                SanguoHeroRigConfig.ConfigureHeroRig(enemyInstance, "Hero_LvBu");
                AttachHeroWeapons(enemyInstance, "Hero_LvBu");
                _vfxDirector?.AttachHeroWeaponTrail(enemyInstance, "Hero_LvBu");
                _bossTargetGroup?.AddMember(enemyInstance, weight: 1.2f, radius: 1.8f);
            }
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
        go.Transform.Position = ResolveWorldPosition(position, 1.1f);
        go.Transform.LocalScale = new Float3(1.2f, 2.2f, 1.2f);
        BindPresenter(actor, go);
    }

    private void AttachHeroWeapons(GameObject heroRoot, string heroName)
    {
        if (!HeroWeaponAssets.TryGetValue(heroName, out var spec))
            return;
        SanguoHeroRigConfig? rig = heroRoot.GetComponent<SanguoHeroRigConfig>();
        if (rig == null)
            return;

        Material? weaponMat = null;
        if (spec.Material != Guid.Empty)
        {
            var matRef = new AssetRef<Material>(spec.Material);
            matRef.EnsureLoaded();
            weaponMat = matRef.Res;
        }

        if (spec.RightFbx != Guid.Empty && rig.RightWeaponSocket != null)
            AttachWeaponToSocket(spec.RightFbx, weaponMat, rig.RightWeaponSocket, $"{heroName}_Weapon_R");
        if (spec.LeftFbx != Guid.Empty && rig.LeftWeaponSocket != null)
            AttachWeaponToSocket(spec.LeftFbx, weaponMat, rig.LeftWeaponSocket, $"{heroName}_Weapon_L");
    }

    private void AttachWeaponToSocket(Guid fbxGuid, Material? weaponMat, Transform socket, string label)
    {
        try
        {
            var prefabRef = new AssetRef<PrefabAsset>(fbxGuid);
            prefabRef.EnsureLoaded();
            if (prefabRef.Res?.Instantiate() is not GameObject weaponGo)
                return;

            weaponGo.Name = label;
            weaponGo.SetParent(socket.GameObject, worldPositionStays: false);
            weaponGo.Transform.LocalPosition = Float3.Zero;
            weaponGo.Transform.LocalRotation = Quaternion.Identity;
            weaponGo.Transform.LocalScale = Float3.One;

            var matAsset = weaponMat != null ? new AssetRef<Material>(weaponMat) : default;
            foreach (MeshRenderer mr in weaponGo.GetComponentsInChildren<MeshRenderer>(includeInactive: true))
            {
                if (weaponMat != null)
                {
                    mr.Materials.Clear();
                    mr.Materials.Add(matAsset);
                }
                // Dynamic MeshRenderer caches against Transform.Version (local-only); track child weapon
                // mesh transforms so LateUpdate invalidates their world-matrix cache as the hero moves.
                _weaponMeshTransforms.Add(mr.Transform);
            }
            if (weaponMat != null)
            {
                foreach (SkinnedMeshRenderer smr in weaponGo.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true))
                {
                    smr.Materials.Clear();
                    smr.Materials.Add(matAsset);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[SanguoBattle] weapon attach skipped for {label}: {ex.Message}");
        }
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
        presenter.BaseAnimSpeed = actor.Camp == SanguoBattleStage.PlayerCamp ? HeroAnimSpeed : 1.0f;
        presenter.HeightField = _heightField;
        presenter.NavMotor = GetOrCreateNavMotor(actor, actor.ShoveRadius > 0f ? actor.ShoveRadius : 0.45f);
        presenter.ExternalUpdate = true;
        presenter.SetAnimatorSpeed(1f);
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

    private float ResolveDamageHeight(SanguoFieldActor actor)
    {
        if (actor.ID == SanguoBossController.LvBuActorId)
            return 3.15f;
        if (actor.Camp == SanguoBattleStage.PlayerCamp)
            return 2.45f;
        if (_monsterDamageHeights.TryGetValue(actor.ID, out float authoredHeight) && authoredHeight > 0.5f)
            return Math.Clamp(authoredHeight, 1.9f, 3.4f);
        if (_monsterModelsById.TryGetValue(actor.ModelID, out SanguoMonsterModel? model) && model.DmgNumHeight > 0.5f)
            return Math.Clamp(model.DmgNumHeight, 1.9f, 3.4f);
        return 2.25f;
    }

    private void EnsureHud(SanguoFieldActor actor, Transform target)
    {
        if (_hudManager == null || _huds.ContainsKey(actor)) return;
        float damageHeight = ResolveDamageHeight(actor);
        Hud hud = _hudManager.CreateHud(++_nextHudId)
            .Init(target, new Float3(0f, damageHeight, 0f));
        SanguoHudMeshBridge.ConfigureActorNameplate(hud, actor, ReferenceEquals(actor, _leader));
        _huds[actor] = hud;
        UpdateHud(actor, hud);
    }

    private void RefreshHeroNameplates()
    {
        if (_stage == null) return;
        for (int i = 0; i < _stage.Heroes.Count; i++)
        {
            SanguoFieldActor hero = _stage.Heroes[i];
            if (_huds.TryGetValue(hero, out Hud? hud))
            {
                SanguoHudMeshBridge.ConfigureActorNameplate(hud, hero, ReferenceEquals(hero, _leader));
                _hudBloodPercents.Remove(hero);
                UpdateHud(hero, hud);
            }
        }
    }

    private Texture2D? _softParticleTexture;

    private Texture2D GetOrCreateSoftParticleTexture()
    {
        if (_softParticleTexture != null) return _softParticleTexture;
        const int size = 64;
        var tex = new Texture2D((uint)size, (uint)size, generateMipmaps: false, imageFormat: TextureImageFormat.Color4b) { Name = "SanguoSoftGlow64" };
        byte[] pixels = new byte[size * size * 4];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float r = MathF.Sqrt(dx * dx + dy * dy);
            float a = Math.Clamp(1f - r, 0f, 1f);
            a = a * a * (3f - 2f * a); // smooth radial glow falloff
            int idx = (y * size + x) * 4;
            pixels[idx + 0] = 255;
            pixels[idx + 1] = 255;
            pixels[idx + 2] = 255;
            pixels[idx + 3] = (byte)(a * 255f);
        }
        tex.SetData<byte>(pixels);
        _softParticleTexture = tex;
        return tex;
    }

    /// <summary>Option A dual-mode lighting: false (default) preserves jws2 Baked Directional
    /// Lightmaps + ShadowMask + HeightFog; true switches to Realtime SCGI.</summary>
    public bool UseRealtimeScgi = false;

    private void ConfigureSceneLighting(Scene scene)
    {
        if (UseRealtimeScgi)
        {
            ConfigureRealtimeScgiLighting(scene);
            return;
        }

        // Preserve jws2 baked lightmaps, directional lightmaps, shadowmasks, and HeightFog.
        scene.Gi.Enable = false;
        foreach (GameObject go in scene.AllObjects)
        {
            if (go.GetComponent<DirectionalLight>() is DirectionalLight sun)
            {
                sun.BakeMode = LightBakeMode.Mixed;
                sun.Cascades = DirectionalLight.CascadeCount.Four;
                sun.SplitMode = DirectionalLight.CascadeSplitMode.Custom;
                sun.Cascade4Splits = new Float3(0.06f, 0.20f, 0.46f);
                sun.CascadeBlendWidth = 0.10f;
                sun.ShadowFadeFraction = 0.15f;
                sun.ShadowDistance = 120f;
                sun.CastShadows = true;
            }
        }
    }

    private static void ConfigureRealtimeScgiLighting(Scene scene)
    {
        // Disable baked lightmaps so every static mesh consumes realtime DirectionalLight + SCGI
        // instead of stale/dark baked lightmap patches.
        // Keep the scene's exported DirectionalLight orientation (already converted to XEngine -Forward
        // from jws2's (39.85, 12.66, 0)) and use a single shadow-casting sun so all 4 shadow cascades stay active.
        scene.BakedLighting.Lightmaps.Clear();
        foreach (GameObject go in scene.AllObjects)
        {
            if (go.GetComponent<MeshRenderer>() is MeshRenderer mr && mr.LightmapIndex >= 0)
                mr.LightmapIndex = -1;
            if (go.GetComponent<DirectionalLight>() is DirectionalLight sun)
            {
                sun.BakeMode = LightBakeMode.Realtime;
                sun.Color = new Color(1.0f, 0.891f, 0.825f, 1.0f);
                sun.Intensity = 1.65f;
                sun.Cascades = (DirectionalLight.CascadeCount)4;
                sun.ShadowDistance = 85f;
                sun.ShadowStrength = 0.72f;
                sun.CastShadows = true;
            }
        }

        // Enable Surface Cache GI (SCGI) with multi-bounce + exact jws2 sky-blue hemisphere ambient.
        scene.Gi.Enable = true;
        scene.Gi.Method = GiMethod.SurfaceCache;
        scene.Gi.TraceMode = GiTraceMode.Auto;
        scene.Gi.Quality = GiQuality.High;
        scene.Gi.Intensity = 1.05f;
        scene.Gi.CacheSize = 200f;
        scene.Gi.CascadeCount = 4;
        scene.Gi.CacheUpdatesPerFrame = 256;
        scene.Gi.MultiBounce = true;

        scene.Ambient.Strength = 0.85f;
        scene.Ambient.SkyColor = new Float4(0.561f, 0.713f, 1.0f, 1.0f);
        scene.Ambient.GroundColor = new Float4(0.40f, 0.34f, 0.29f, 1.0f);

        // Keep close/mid battlefield crystal clear (matching jws2 TaoYuan plaza visibility);
        // only apply subtle distant sunset haze beyond 90m.
        scene.Fog.Mode = Scene.FogParams.FogMode.Off;
        scene.HeightFog.Enabled = false;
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
        Material hitMat = new(Shader.LoadDefault(DefaultShader.Particle));
        hitMat.SetTexture("_MainTex", GetOrCreateSoftParticleTexture());
        particles.Material = new AssetRef<Material>(hitMat);
        particles.Initial.StartLifetime = new MinMaxCurve(0.35f);
        particles.Initial.StartSpeed = new MinMaxCurve(3.2f);
        particles.Initial.StartSize = new MinMaxCurve(0.24f);
        particles.Initial.StartColor = new MinMaxGradient(new Color(1f, 0.78f, 0.22f, 1f));
        particles.Emission.Shape = EmissionShape.Sphere;
        particles.Emission.Radius = 0.25f;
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
        particles.Duration = 0.32f;
        particles.MaxParticles = 384;
        particles.SimulationSpace = SimulationSpace.World;
        Material skillMat = new(Shader.LoadDefault(DefaultShader.Particle));
        skillMat.SetTexture("_MainTex", GetOrCreateSoftParticleTexture());
        particles.Material = new AssetRef<Material>(skillMat);
        particles.Initial.StartLifetime = new MinMaxCurve(0.32f);
        particles.Initial.StartSpeed = new MinMaxCurve(5.2f);
        particles.Initial.StartSize = new MinMaxCurve(0.35f);
        particles.Initial.StartColor = new MinMaxGradient(new Color(0.35f, 0.75f, 1f, 1f));
        particles.Emission.Shape = EmissionShape.Sphere;
        particles.Emission.Radius = 0.35f;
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
        text.TextValue = string.Empty;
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
        _weaponMeshTransforms.Clear();

        foreach (Material variant in _enemyVariantMaterials.Values)
            if (!variant.IsDisposed) variant.Dispose();
        _enemyVariantMaterials.Clear();
        _skills.Clear();
        _callBullets.Clear();
        _missiles.Clear();
        _casts.Clear();
        _presenters.Clear();
        _presenterList.Clear();
        _navMotors.Clear();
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
        _battleHud?.DisposeHud();
        _battleHud = null;
        _cutsceneDirector = null;
        _vfxDirector?.ClearAll();
        _vfxDirector = null;
        _cameraRigBrain = null;
        _impulseSource = null;
        _bossTargetGroup = null;
        _cameraCollider = null;
        _bossController.Reset();
        _hitStopRemaining = 0f;
        _musouGauge = 50f;
        _musouCooldown = 0f;
        _skillCooldowns[0] = 0f;
        _skillCooldowns[1] = 0f;
        _skillCooldowns[2] = 0f;
        _dodgeRemaining = 0f;
        _moveTargetRing = null;
        _moveTargetRingTimer = 0f;
        _comboCount = 0;
        _comboResetTimer = 0f;
        _enemyCrowdRenderer?.ReleaseResources();
        _enemyCrowdRenderer = null;
        _hudMeshBridge?.Reset();
        _hudMeshBridge = null;
        _hudManager = null;
        _hitParticles = null;
        _skillParticles = null;
        _outcomeCanvas = null;
        _outcomeText = null;
        _nextHudId = 0;
        _enemyViewCount = 0;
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

    private void EmitHitParticles(SanguoFieldActor actor, bool heavy = false)
    {
        Float3 worldPos = ResolveWorldPosition(actor.Position, 1.25f);
        _vfxDirector?.SpawnHitSparks(worldPos, count: heavy ? 16 : 8, heavy: heavy);
        if (_hitParticles != null)
        {
            _hitParticles.Transform.Position = worldPos;
            _hitParticles.Emit(heavy ? 10 : 6);
        }
    }

    private void EmitSkillParticles(SanguoFieldActor actor, bool isMusou = false)
    {
        Float3 groundPos = ResolveWorldPosition(actor.Position, 0.08f);
        _vfxDirector?.SpawnSkillShockwave(groundPos, isMusou: isMusou, heroName: actor.Name);
        if (isMusou && Scene.Current != null)
            _vfxDirector?.SpawnGroundCrack(Scene.Current, groundPos, radius: 2.8f, lifetime: 2.6f);
        if (_skillParticles != null)
        {
            Color heroTint = actor.Name switch
            {
                "GuanYu" => new Color(0.22f, 1.0f, 0.45f, 1f),
                "ZhaoYun" => new Color(0.32f, 0.82f, 1.0f, 1f),
                "LiuBei" => new Color(1.0f, 0.84f, 0.24f, 1f),
                "ZhangFei" => new Color(1.0f, 0.30f, 0.12f, 1f),
                _ => new Color(1.0f, 0.22f, 0.18f, 1f),
            };
            _skillParticles.Initial.StartColor = new MinMaxGradient(heroTint);
            _skillParticles.Initial.StartSize = new MinMaxCurve(isMusou ? 0.13f : 0.08f);
            _skillParticles.Initial.StartSpeed = new MinMaxCurve(isMusou ? 11.5f : 8.2f);
            _skillParticles.Transform.Position = groundPos + new Float3(0f, 1.15f, 0f);
            _skillParticles.Emit(isMusou ? 16 : 8);
        }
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
        {
            hud.SetSlotVisible(HudSlot.Blood, false);
            hud.SetSlotVisible(HudSlot.Name, false);
            hud.SetSlotVisible(HudSlot.GuildIcon, false);
        }
    }

    private void PopHudNumber(SanguoFieldActor actor, int damage, bool isCrit = false)
    {
        if (damage <= 0) return;
        _audioDirector?.PlayHit();
        if (_presenters.TryGetValue(actor, out SanguoActorPresenter? presenter))
            presenter.GameObject?.GetComponent<SanguoHitFlashController>()?.TriggerFlash();
        else
            _enemyCrowdRenderer?.TriggerEnemyHitFeedback(actor.ID);

        if (_hudMeshBridge != null)
        {
            Float3 worldAnchor = ResolveWorldPosition(actor.Position, ResolveDamageHeight(actor) * 0.86f);
            _hudMeshBridge.PopDamageNumber(actor, worldAnchor, damage, isCrit);
        }
        else if (_huds.TryGetValue(actor, out Hud? fallbackHud))
        {
            fallbackHud.PopNumber(0, damage, new Float3(0f, 0.5f, 0f));
        }

        EmitHitParticles(actor, heavy: isCrit);
        if (_huds.TryGetValue(actor, out Hud? hud))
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
        if (Scene.Current != null && Scene.Current.HeightFog.Enabled)
            Scene.Current.HeightFog.Enabled = false;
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
        for (int i = 0; i < _weaponMeshTransforms.Count; i++)
        {
            Transform weaponTransform = _weaponMeshTransforms[i];
            if (weaponTransform.GameObject != null && !weaponTransform.GameObject.IsDisposed)
                weaponTransform.Version++;
        }
        FinishPerformanceProbeFrame();
    }

    private void SimulateFixedStep(float deltaTime)
    {
        _battleTimeMs += deltaTime * 1000f;
        _vfxDirector?.Tick(deltaTime);
        _cutsceneDirector?.Step(deltaTime);

        if (_musouCooldown > 0f)
            _musouCooldown = MathF.Max(0f, _musouCooldown - deltaTime);
        for (int i = 0; i < _skillCooldowns.Length; i++)
        {
            if (_skillCooldowns[i] > 0f)
                _skillCooldowns[i] = MathF.Max(0f, _skillCooldowns[i] - deltaTime);
        }
        if (_moveTargetRingTimer > 0f && _moveTargetRing != null && !_moveTargetRing.IsDisposed)
        {
            _moveTargetRingTimer = MathF.Max(0f, _moveTargetRingTimer - deltaTime);
            float pulse = 1f + MathF.Sin(_battleTimeMs * 0.012f) * 0.14f;
            float fade = Math.Clamp(_moveTargetRingTimer * 2f, 0f, 1f);
            _moveTargetRing.Transform.LocalScale = new Float3(pulse * fade, 0.04f, pulse * fade);
            if (_moveTargetRingTimer <= 0f)
                _moveTargetRing.Enabled = false;
        }
        if (_comboResetTimer > 0f)
        {
            _comboResetTimer -= deltaTime;
            if (_comboResetTimer <= 0f) _comboCount = 0;
        }

        // Commercial ARPG HitStop: freeze combat simulation, hero/boss Animator.Speed, crowd, and VFX.
        if (_hitStopRemaining > 0f)
        {
            _hitStopRemaining = MathF.Max(0f, _hitStopRemaining - deltaTime);
            bool stillFrozen = _hitStopRemaining > 0f;
            SetCombatHitStop(stillFrozen);
            // Sync commercial CJK Battle HUD (Node S5.1)
        if (_battleHud != null)
        {
            SanguoFieldActor? bossActor = null;
            int aliveEnemies = 0;
            for (int i = 0; i < _stage.Enemies.Count; i++)
            {
                SanguoFieldActor e = _stage.Enemies[i];
                if (!e.Dead) aliveEnemies++;
                if (e.ID == SanguoBossController.LvBuActorId) bossActor = e;
            }
            _battleHud.SyncState(_leader, _stage.Heroes, bossActor, _bossController,
                _musouGauge, _comboCount, aliveEnemies, deltaTime,
                _rpgCamera.Mode == SanguoCameraMode.Free ? "自由" : "锁定", _skillCooldowns);
        }

        FollowCamera(deltaTime);
            return;
        }

        _spatialHash.Rebuild(_stage!.Heroes, _stage.Enemies);
        HandleInput(deltaTime);
        CompanionHeroBrains(deltaTime);
        MonsterBrains(deltaTime);
        TickCasts(deltaTime);
        _stage!.Tick(deltaTime);

        // Toggle hero weapon trails dynamically during attack states.
        for (int i = 0; i < _stage.Heroes.Count; i++)
        {
            SanguoFieldActor h = _stage.Heroes[i];
            _vfxDirector?.SetWeaponTrailEmitting(h.Name, !h.Dead && h.StateMachine.State == SanguoActorState.Attack);
        }

        _enemyCrowdRenderer?.SyncEnemies(_stage.Enemies, ResolveActorWorldPosition, ResolveActorScale, deltaTime);
        // Hudmesh already presents at 30 Hz. Keep the simulation at 60 Hz while matching the
        // update cadence so 234 logical actors do not force a dictionary walk every fixed step.
        if ((++_hudUpdateStep & 1) == 0)
        {
            foreach (KeyValuePair<SanguoFieldActor, Hud> pair in _huds)
                UpdateHud(pair.Key, pair.Value);
            _hudMeshBridge?.SyncCrowdBloodBars(_stage.Enemies, _leader, ResolveActorWorldPosition, ResolveDamageHeight);
        }
        // Sync commercial CJK Battle HUD (Node S5.1)
        if (_battleHud != null)
        {
            SanguoFieldActor? bossActor = null;
            int aliveEnemies = 0;
            for (int i = 0; i < _stage.Enemies.Count; i++)
            {
                SanguoFieldActor e = _stage.Enemies[i];
                if (!e.Dead) aliveEnemies++;
                if (e.ID == SanguoBossController.LvBuActorId) bossActor = e;
            }
            _battleHud.SyncState(_leader, _stage.Heroes, bossActor, _bossController,
                _musouGauge, _comboCount, aliveEnemies, deltaTime,
                _rpgCamera.Mode == SanguoCameraMode.Free ? "自由" : "锁定", _skillCooldowns);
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
        IInputHandler input = Input.Current;

        // 1–4 switch the controlled hero with cloth teleport reset + TargetGroup rebinding
        for (int i = 0; i < HeroPrefabs.Length; i++)
        {
            if (input.GetKeyDown(KeyCode.Number1 + i) && i < _stage!.Heroes.Count)
                SwitchLeader(i);
        }

        // RPG camera controls: V toggles Free/Limit, middle-click or C recenters, scroll zooms,
        // right-drag orbits while a quick right-click triggers DotRecast click-to-move.
        if (input.GetKeyDown(KeyCode.V))
            _rpgCamera.ToggleMode();
        if (input.GetKeyDown(KeyCode.C) || input.GetMouseButtonDown(2))
            _rpgCamera.RequestRecenter();
        _rpgCamera.ApplyZoomDelta(input.MouseWheelDelta);
        bool rightClickMove = _rpgCamera.ProcessRightMouseState(
            input.GetMouseButtonDown(1),
            input.GetMouseButton(1),
            input.GetMouseButtonUp(1),
            new Float2(input.MouseDelta.X, input.MouseDelta.Y),
            deltaTime);

        SanguoFieldActor leader = _leader;
        SanguoNavMotor leaderMotor = GetOrCreateNavMotor(leader, 0.45f);

        // Active dodge roll displacement clamped cleanly onto the NavMesh surface.
        if (_dodgeRemaining > 0f)
        {
            _dodgeRemaining = MathF.Max(0f, _dodgeRemaining - deltaTime);
            Float3 step = new(_dodgeDirection.X * DodgeSpeed * deltaTime, 0f, _dodgeDirection.Z * DodgeSpeed * deltaTime);
            leaderMotor.ApplyRootDisplacement(leader, step, _heightField);
            return;
        }

        // Camera-relative WASD + on-screen Virtual Joystick sliding on DotRecast NavMesh.
        float moveX = 0f, moveY = 0f;
        if (input.GetKey(KeyCode.W)) moveY += 1f;
        if (input.GetKey(KeyCode.S)) moveY -= 1f;
        if (input.GetKey(KeyCode.A)) moveX -= 1f;
        if (input.GetKey(KeyCode.D)) moveX += 1f;
        var keyMove = new Float2(moveX, moveY);
        XEngine.Vector.Float2 joyMove = _battleHud?.VirtualMoveInput ?? XEngine.Vector.Float2.Zero;
        Float2 move = XEngine.Vector.Float2.LengthSquared(joyMove) > 0.0001f ? new Float2(joyMove.X, joyMove.Y) : keyMove;
        _battleHud?.SetJoystickVisual(new XEngine.Vector.Float2(keyMove.X, keyMove.Y));
        if (Float2.LengthSquared(move) > 0.0001f && leader.StateMachine.CanMove)
        {
            Float3 worldDir = _rpgCamera.ProjectMoveInput(move);
            leaderMotor.ClearPath();
            leader.Motor.Stop();
            leaderMotor.MoveByDirection(leader, worldDir, leader.Motor.Speed, deltaTime, _heightField);
            leader.StateMachine.TryRun();
            _casts.Remove(leader);
        }
        else if (rightClickMove && leader.StateMachine.CanMove)
        {
            if (TryRaycastGroundToNavMesh(input.MousePosition, out Float3 hitPos)
                && leaderMotor.SetNavDestination(leader, hitPos, 4f, _heightField))
            {
                ShowMoveTargetRing(leaderMotor.Destination);
                leader.StateMachine.TryRun();
                _casts.Remove(leader);
            }
        }
        else if (leaderMotor.HasPath && leader.StateMachine.CanMove)
        {
            leader.Motor.Stop();
            if (leaderMotor.AdvancePath(leader, leader.Motor.Speed, deltaTime, _heightField))
                leader.StateMachine.TryRun();
            else if (leader.StateMachine.State == SanguoActorState.Run)
                leader.StateMachine.Reset();
        }
        else
        {
            leader.Motor.Stop();
            if (leader.StateMachine.State == SanguoActorState.Run) leader.StateMachine.Reset();
        }

        bool leftAttackClick = input.GetMouseButtonDown(0) && EventSystem.Current?.Hovered == null;
        if (input.GetKeyDown(KeyCode.J) || leftAttackClick)
        {
            leaderMotor.ClearPath();
            StartLeaderAttack();
        }
        if (input.GetKeyDown(KeyCode.Q)) { leaderMotor.ClearPath(); StartLeaderSkillSlot(0); }
        if (input.GetKeyDown(KeyCode.E)) { leaderMotor.ClearPath(); StartLeaderSkillSlot(1); }
        if (input.GetKeyDown(KeyCode.R)) { leaderMotor.ClearPath(); StartLeaderSkillSlot(2); }
        if (input.GetKeyDown(KeyCode.K) || input.GetKeyDown(KeyCode.Space))
            TriggerLeaderDodge(new XEngine.Vector.Float2(move.X, move.Y));
        if (input.GetKeyDown(KeyCode.U) || input.GetKeyDown(KeyCode.F) || input.GetKeyDown(KeyCode.L))
        {
            leaderMotor.ClearPath();
            TriggerLeaderMusou();
        }
    }

    private bool TryRaycastGroundToNavMesh(Int2 mousePos, out Float3 worldPoint)
    {
        worldPoint = default;
        if (_battleCamera == null || _leader == null) return false;

        float sw = MathF.Max(1f, Window.Size.X);
        float sh = MathF.Max(1f, Window.Size.Y);
        Ray ray = _battleCamera.ScreenPointToRay(new XEngine.Vector.Float2(mousePos.X, mousePos.Y), new XEngine.Vector.Float2(sw, sh));
        if (MathF.Abs(ray.Direction.Y) < 1e-4f) return false;

        SanguoNavMotor leaderMotor = GetOrCreateNavMotor(_leader, 0.45f);
        float planeY = leaderMotor.HasLastGroundY ? leaderMotor.LastGroundY : SanguoTerrainHeightField.DefaultFallbackY;
        float t = (planeY - ray.Origin.Y) / ray.Direction.Y;
        if (t <= 0f || t > 200f) return false;

        Float3 roughHit = ray.Origin + ray.Direction * t;
        if (XEngine.Runtime.Navigation.NavMesh.HasNavMesh
            && XEngine.Runtime.Navigation.NavMesh.SamplePosition(roughHit, out XEngine.Runtime.Navigation.NavMeshHit navHit, 6f))
        {
            worldPoint = navHit.Position;
            return true;
        }
        worldPoint = roughHit;
        return true;
    }

    private void ShowMoveTargetRing(Float3 worldPos)
    {
        if (Scene.Current == null) return;
        if (_moveTargetRing == null || _moveTargetRing.IsDisposed)
        {
            _moveTargetRing = new GameObject("MoveTargetRing");
            Scene.Current.Add(_moveTargetRing);
            TrackRuntimeRoot(_moveTargetRing);
            var mr = _moveTargetRing.AddComponent<MeshRenderer>();
            var meshRef = new AssetRef<Mesh>(BuiltinCubeMeshGuid);
            meshRef.EnsureLoaded();
            mr.Mesh = meshRef;
            var mat = new Material(Shader.LoadDefault(DefaultShader.Unlit));
            mat.SetColor("_MainColor", new Color(0.25f, 0.92f, 1f, 0.85f));
            mr.Material = new AssetRef<Material>(mat);
        }
        _moveTargetRing.Enabled = true;
        _moveTargetRing.Transform.Position = worldPos + new Float3(0f, 0.08f, 0f);
        _moveTargetRing.Transform.LocalScale = new Float3(0.95f, 0.04f, 0.95f);
        _moveTargetRingTimer = 0.75f;
    }

    public bool TriggerLeaderDodge(XEngine.Vector.Float2 move)
    {
        if (_leader == null || _leader.Dead || !_leader.StateMachine.TryDodge())
            return false;
        SanguoFieldActor leader = _leader;
        GetOrCreateNavMotor(leader, 0.45f).ClearPath();
        _casts.Remove(leader);
        Float3 dashDir = XEngine.Vector.Float2.LengthSquared(move) > 0.0001f
            ? _rpgCamera.ProjectMoveInput(new Float2(move.X, move.Y))
            : new Float3(leader.Facing.X, 0f, leader.Facing.Y);
        float len = MathF.Sqrt(dashDir.X * dashDir.X + dashDir.Z * dashDir.Z);
        _dodgeDirection = len > 1e-4f ? new Float3(dashDir.X / len, 0f, dashDir.Z / len) : new Float3(0f, 0f, -1f);
        _dodgeRemaining = DodgeDuration;
        return true;
    }

    public bool StartLeaderSkillSlot(int slotIndex)
    {
        if (_leader == null || _leader.Dead || slotIndex < 0 || slotIndex >= _skillCooldowns.Length)
            return false;
        if (_skillCooldowns[slotIndex] > 0f || !_leader.StateMachine.CanAttack)
            return false;

        int skillId = HeroSkillIdBySlot(_leader.Name, keyPosition: slotIndex + 2);
        if (skillId == 0 || !_skills.TryGetValue(skillId, out SanguoSkill? skill))
            skillId = HeroFirstSkillId(_leader.Name);
        if (skillId == 0 || !_skills.TryGetValue(skillId, out skill))
            return false;

        SanguoFieldActor leader = _leader;
        SanguoFieldActor? target = FindNearestEnemy(leader);
        if (target != null)
            leader.Motor.FaceTowards(target.Position);
        leader.Motor.Stop();

        float lockSec = MathF.Max(1.0f, skill.SwitchAllTime / 1000f);
        var presenter = _presenters.GetValueOrDefault(leader);
        string fallbackSlotClip = slotIndex switch
        {
            0 => "SkillAttack_1",
            1 => "SkillAttack_2",
            _ => "SkillAttack_3",
        };
        if (!leader.StateMachine.TryStartAttack(lockSec)) return false;

        float clipDuration = 0f;
        if (presenter != null)
        {
            if (!presenter.PlaySkillClip(skill.AnimName, out clipDuration))
                presenter.PlaySkillClip(fallbackSlotClip, out clipDuration);
        }
        if (clipDuration > lockSec)
            leader.StateMachine.ForceStartAttack(clipDuration);

        _skillCooldowns[slotIndex] = skill.SkillCD > 0 ? Math.Clamp(skill.SkillCD / 1000f, 2f, 18f) : 4f + slotIndex * 2f;
        _casts[leader] = new SanguoCastState(skill);
        _audioDirector?.PlaySkill();
        Float3 skillGround = ResolveWorldPosition(leader.Position);
        if (_vfxDirector != null)
        {
            SanguoVfxFeedback fb = _vfxDirector.PlayHeroSkillRecipe(
                leader.Name, $"Skill{slotIndex + 1}",
                skillGround, new Float3(leader.Facing.X, 0f, leader.Facing.Y), skillGround.Y);
            if (fb.ShakeAmp > 0f) TriggerCameraShake(fb.ShakeAmp, MathF.Max(0.12f, fb.ShakeDuration));
            if (MathF.Abs(fb.FovPunchDeg) > 0.1f) _rpgCamera.TriggerFovPunch(fb.FovPunchDeg, MathF.Max(0.15f, fb.FovPunchDuration));
        }
        else
        {
            TriggerCameraShake(0.24f + slotIndex * 0.05f, 0.16f);
            _rpgCamera.TriggerFovPunch(-4f - slotIndex * 1.5f, 0.30f);
            EmitSkillParticles(leader);
        }
        return true;
    }

    public bool SwitchLeader(int index)
    {
        if (_stage == null || index < 0 || index >= _stage.Heroes.Count) return false;
        SanguoFieldActor next = _stage.Heroes[index];
        if (next.Dead) return false;

        if (_leader != null && _presenters.TryGetValue(_leader, out SanguoActorPresenter? prevPres) && prevPres.GameObject != null)
            _bossTargetGroup?.RemoveMember(prevPres.GameObject);

        _leaderIndex = index;
        _leader = next;
        RefreshHeroNameplates();

        if (_presenters.TryGetValue(next, out SanguoActorPresenter? nextPres) && nextPres.GameObject != null)
        {
            _bossTargetGroup?.AddMember(nextPres.GameObject, weight: 3.0f, radius: 1.2f);
            // Reset cloth particles on rapid hero swap so capes never stretch across the plaza.
            foreach (BoneClothComponent cloth in nextPres.GameObject.GetComponentsInChildren<BoneClothComponent>(includeInactive: true))
                cloth.ResetCloth();
        }

        Debug.Log("[SanguoBattle] leader -> " + _leader.Name);
        return true;
    }

    public bool TriggerLeaderMusou()
    {
        if (_leader == null || _leader.Dead || _stage == null || _musouCooldown > 0f || _musouGauge < 50f)
            return false;

        _musouGauge = MathF.Max(0f, _musouGauge - 50f);
        _musouCooldown = 6f;
        SanguoFieldActor leader = _leader;
        leader.StateMachine.ForceStartAttack(2.5f);
        var presenter = _presenters.GetValueOrDefault(leader);
        if (presenter != null && presenter.PlaySkillClip("SA_1", out float musouDur) && musouDur > 0.5f)
            leader.StateMachine.ForceStartAttack(musouDur);
        else if (presenter != null && presenter.PlaySkillClip("SA_2", out float musouDur2) && musouDur2 > 0.5f)
            leader.StateMachine.ForceStartAttack(musouDur2);
        _audioDirector?.PlayMusou();
        _cutsceneDirector?.PlayMusouCutscene();
        _battleHud?.ShowBanner($"无双乱舞 · {SanguoBattleHudController.LocalizedHeroName(leader.Name)}!", 1.4f);
        Float3 musouGround = ResolveWorldPosition(leader.Position);
        if (_vfxDirector != null)
        {
            SanguoVfxFeedback fb = _vfxDirector.PlayHeroSkillRecipe(
                leader.Name, "Musou", musouGround,
                new Float3(leader.Facing.X, 0f, leader.Facing.Y), musouGround.Y);
            _rpgCamera.TriggerFovPunch(fb.FovPunchDeg != 0f ? fb.FovPunchDeg : -8f, fb.FovPunchDuration > 0f ? fb.FovPunchDuration : 0.55f);
            TriggerCameraShake(fb.ShakeAmp > 0f ? fb.ShakeAmp : 0.45f, fb.ShakeDuration > 0f ? fb.ShakeDuration : 0.30f);
        }
        else
        {
            _rpgCamera.TriggerFovPunch(-8f, 0.55f);
            EmitSkillParticles(leader, isMusou: true);
            TriggerCameraShake(0.45f, 0.30f);
        }

        if (Scene.Current != null)
            _vfxDirector?.SpawnGroundCrack(Scene.Current, ResolveWorldPosition(leader.Position), 6.5f, 4.0f);

        _spatialHash.CollectNearby(leader.Position, 8.5f, SanguoBattleStage.EnemyCamp, _nearbyScratch);
        bool landedAny = false;
        for (int i = 0; i < _nearbyScratch.Count; i++)
        {
            SanguoFieldActor enemy = _nearbyScratch[i];
            if (enemy.Dead) continue;
            int dmg = enemy.Health.ApplyHit(340, 1.5f);
            _hitEvents++;
            _comboCount++;
            _comboResetTimer = 4.0f;
            landedAny = true;
            if (enemy.ID == SanguoBossController.LvBuActorId)
                _bossController.ApplyPoiseDamage(120f);
            PopHudNumber(enemy, dmg, isCrit: true);
        }

        if (landedAny)
            TriggerHitStop(0.085f);

        return true;
    }

    /// <summary>Drives the 3 inactive playable heroes so the whole 4-hero squad fights together
    /// in formation around the active leader (Node S4.3).</summary>
    private void CompanionHeroBrains(float deltaTime)
    {
        if (_stage == null || _leader == null) return;
        for (int i = 0; i < _stage.Heroes.Count; i++)
        {
            SanguoFieldActor ally = _stage.Heroes[i];
            if (ReferenceEquals(ally, _leader) || ally.Dead) continue;

            ally.AiCooldown = MathF.Max(0f, ally.AiCooldown - deltaTime);
            if (ally.StateMachine.Busy) continue;

            SanguoNavMotor allyMotor = GetOrCreateNavMotor(ally, 0.45f);
            SanguoFieldActor? target = _spatialHash.FindNearest(ally, SanguoBattleStage.EnemyCamp, 16f);
            if (target != null && !target.Dead)
            {
                float dist = Float2.Length(target.Position - ally.Position);
                if (dist > 3.0f)
                {
                    Float3 targetWorld = ResolveWorldPosition(target.Position);
                    ally.Motor.Stop();
                    allyMotor.TickAiChase(ally, target.Position, targetWorld.Y, ally.Motor.Speed * 1.15f, 2.6f, deltaTime, _heightField);
                    ally.StateMachine.TryRun();
                }
                else if (ally.AiCooldown <= 0f)
                {
                    allyMotor.ClearPath();
                    ally.Motor.FaceTowards(target.Position);
                    ally.Motor.Stop();
                    var allyPres = _presenters.GetValueOrDefault(ally);
                    float allyDur = 1.4f;
                    ally.StateMachine.TryStartAttack(allyDur);
                    if (allyPres != null && allyPres.PlaySkillClip("NormalAttack_1", out float clipDur) && clipDur > 0.5f)
                        ally.StateMachine.ForceStartAttack(clipDur);
                    ally.AiCooldown = 1.65f;
                    int dmg = target.Health.ApplyHit(95, 1f);
                    _hitEvents++;
                    if (target.ID == SanguoBossController.LvBuActorId)
                        _bossController.ApplyPoiseDamage(28f);
                    PopHudNumber(target, dmg);
                }
                else
                {
                    allyMotor.ClearPath();
                    ally.Motor.Stop();
                    ally.StateMachine.Reset();
                }
            }
            else
            {
                // Hold loose vanguard formation around the active leader via DotRecast pathing.
                float angle = (i + 1) * 1.6f;
                Float2 slot = _leader.Position + new Float2(MathF.Cos(angle) * 3.2f, MathF.Sin(angle) * 3.2f);
                if (Float2.Length(slot - ally.Position) > 2.2f)
                {
                    Float3 slotWorld = ResolveWorldPosition(slot);
                    ally.Motor.Stop();
                    allyMotor.TickAiChase(ally, slot, slotWorld.Y, ally.Motor.Speed * 1.15f, 1.4f, deltaTime, _heightField);
                    ally.StateMachine.TryRun();
                }
                else
                {
                    allyMotor.ClearPath();
                    ally.Motor.Stop();
                    if (ally.StateMachine.State == SanguoActorState.Run) ally.StateMachine.Reset();
                }
            }
        }
    }

    public void TriggerHitStop(float seconds)
    {
        if (seconds <= 0f) return;
        _hitStopRemaining = MathF.Max(_hitStopRemaining, seconds);
        SetCombatHitStop(true);
    }

    private void SetCombatHitStop(bool frozen)
    {
        float speed = frozen ? 0f : 1f;
        for (int i = 0; i < _presenterList.Count; i++)
            _presenterList[i].SetAnimatorSpeed(speed);
        _vfxDirector?.SetHitStopFrozen(frozen);
        if (frozen && _stage != null)
        {
            for (int i = 0; i < _stage.Enemies.Count; i++)
                _enemyCrowdRenderer?.TriggerEnemyHitFeedback(_stage.Enemies[i].ID, flashDuration: 0f, hitStopDuration: _hitStopRemaining);
        }
    }

    /// <summary>Starts the leader's next combo skill: the currently-keyed chain successor, else the
    /// KeyPosition-1 opener of the hero's own set.</summary>
    private void StartLeaderAttack()
    {
        SanguoFieldActor leader = _leader!;
        if (leader.Dead) return;

        int skillId;
        bool chaining = false;
        if (_casts.TryGetValue(leader, out SanguoCastState? open))
        {
            skillId = SanguoSkillRules.ChainNext(open.Skill, SanguoSkillRules.AttackChainKey, open.ElapsedMs);
            if (skillId != 0)
            {
                chaining = true;
            }
            else if (!leader.StateMachine.CanAttack)
            {
                return;   // swing still playing and not inside a combo cancel window
            }
        }
        else
        {
            if (!leader.StateMachine.CanAttack) return;
            skillId = 0;
        }
        if (skillId == 0) skillId = HeroFirstSkillId(leader.Name);
        if (skillId == 0 || !_skills.TryGetValue(skillId, out SanguoSkill? skill)) return;

        // snap onto the nearest enemy and face it
        SanguoFieldActor? target = FindNearestEnemy(leader);
        if (target != null)
        {
            leader.Motor.FaceTowards(target.Position);
            if (!chaining && Float2.Length(target.Position - leader.Position) > 4.5f)
            {
                leader.Motor.MoveTo(target.Position);
                leader.StateMachine.TryRun();
                return;                                     // walk into range first
            }
            leader.Motor.Stop();
        }
        float minLockSec = MathF.Max(0.6f, skill.SwitchAllTime / 1000f);
        bool entered = chaining
            ? leader.StateMachine.ForceStartAttack(minLockSec)
            : leader.StateMachine.TryStartAttack(minLockSec);
        if (!entered) return;

        var presenter = _presenters.GetValueOrDefault(leader);
        if (presenter != null && presenter.PlaySkillClip(skill.AnimName, out float clipDur) && clipDur > minLockSec)
            leader.StateMachine.ForceStartAttack(clipDur);

        _casts[leader] = new SanguoCastState(skill);
        _audioDirector?.PlaySkill();
        Float3 atkGround = ResolveWorldPosition(leader.Position);
        if (_vfxDirector != null)
        {
            SanguoVfxFeedback fb = _vfxDirector.PlayHeroSkillRecipe(
                leader.Name, "NormalAttack", atkGround,
                new Float3(leader.Facing.X, 0f, leader.Facing.Y), atkGround.Y);
            TriggerCameraShake(fb.ShakeAmp > 0f ? fb.ShakeAmp : 0.14f, fb.ShakeDuration > 0f ? fb.ShakeDuration : 0.10f);
        }
        else
        {
            TriggerCameraShake(0.18f, 0.12f);
            EmitSkillParticles(leader);
        }
    }

    // ------------------------------------------------------------ AI

    private void MonsterBrains(float deltaTime)
    {
        foreach (SanguoFieldActor enemy in _stage!.Enemies)
        {
            if (enemy.Dead) continue;

            // Boss LvBu runs dedicated multi-phase telegraphed AoE AI (Node S4.3).
            if (enemy.ID == SanguoBossController.LvBuActorId)
            {
                TickBossLvBu(enemy, deltaTime);
                continue;
            }

            float cooldown = enemy.AiCooldown;
            enemy.AiCooldown = MathF.Max(0f, cooldown - deltaTime);
            if (enemy.StateMachine.Busy) continue;

            SanguoFieldActor? target = FindNearestHero(enemy);
            if (target == null) continue;
            SanguoNavMotor enemyMotor = GetOrCreateNavMotor(enemy, enemy.ShoveRadius > 0f ? enemy.ShoveRadius : 0.45f);
            float distance = Float2.Length(target.Position - enemy.Position);
            if (distance > 2.2f)
            {
                Float2 softSep = new(0f, 0f);
                _spatialHash.CollectNearby(enemy.Position, 1.8f, SanguoBattleStage.EnemyCamp, _nearbyScratch);
                for (int s = 0; s < _nearbyScratch.Count; s++)
                {
                    SanguoFieldActor other = _nearbyScratch[s];
                    if (ReferenceEquals(other, enemy) || other.Dead) continue;
                    Float2 diff = enemy.Position - other.Position;
                    float dSq = Float2.LengthSquared(diff);
                    if (dSq > 1e-5f && dSq < 2.25f)
                        softSep += diff * (0.8f / MathF.Sqrt(dSq));
                }
                Float3 targetWorld = ResolveWorldPosition(target.Position);
                enemy.Motor.Stop();
                enemyMotor.TickAiChase(enemy, target.Position, targetWorld.Y, enemy.Motor.Speed, 2.0f, deltaTime, _heightField, softSep);
                enemy.StateMachine.TryRun();
            }
            else if (cooldown <= 0f)
            {
                enemyMotor.ClearPath();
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

    private void TickBossLvBu(SanguoFieldActor boss, float deltaTime)
    {
        SanguoFieldActor? target = FindNearestHero(boss);
        SanguoNavMotor bossMotor = GetOrCreateNavMotor(boss, boss.ShoveRadius > 0f ? boss.ShoveRadius : 0.85f);
        SanguoBossController.BossStepOutput step = _bossController.Tick(boss, target, deltaTime, bossMotor, _heightField);
        if (step.StartedTelegraph || _bossController.IsStaggered)
            bossMotor.ClearPath();
        _vfxDirector?.SetWeaponTrailEmitting("Hero_LvBu", _bossController.IsTelegraphing || step.TriggeredImpact);

        if (step.EnteredPhase2)
        {
            Debug.Log("[SanguoBoss] LvBu entered Phase 2 Enrage!");
            _battleHud?.ShowBanner("温侯吕布 · 魔神降世!", 2.5f);
            _audioDirector?.PlayBossSlam();
            EmitSkillParticles(boss, isMusou: true);
            TriggerCameraShake(0.4f, 0.35f);
        }

        if (step.StartedTelegraph && Scene.Current != null)
        {
            Float3 ground = ResolveWorldPosition(step.ImpactCenter);
            _vfxDirector?.SpawnBossAoETelegraph(Scene.Current, ground, step.ImpactRadius, _bossController.TelegraphDuration);
            var bossPres = _presenters.GetValueOrDefault(boss);
            _ = bossPres != null && (bossPres.PlaySkillClip("SkillAttack_1") || bossPres.PlaySkillClip("NormalAttack_2"));
        }

        if (step.TriggeredImpact)
        {
            Float3 ground = ResolveWorldPosition(step.ImpactCenter);
            if (Scene.Current != null)
                _vfxDirector?.SpawnGroundCrack(Scene.Current, ground, step.ImpactRadius, 3.8f);
            _vfxDirector?.SpawnSkillShockwave(ground, isMusou: step.Pattern == LvBuAttackPattern.HalberdSlam);
            TriggerCameraShake(step.Pattern == LvBuAttackPattern.HalberdSlam ? 0.5f : 0.3f, 0.25f);
            _audioDirector?.PlayBossSlam();

            int bossAtk = MonsterAttackOf(boss);
            for (int i = 0; i < _stage!.Heroes.Count; i++)
            {
                SanguoFieldActor hero = _stage.Heroes[i];
                if (hero.Dead) continue;
                if (Float2.Length(hero.Position - step.ImpactCenter) <= step.ImpactRadius)
                {
                    int dmg = hero.Health.ApplyHit(bossAtk, step.DamageMultiplier);
                    OnHeroHit(hero, dmg);
                }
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
            if ((missile.TotalTime > 0 && elapsed > missile.TotalTime)
                || (missile.TotalTime <= 0 && missile.DamageEndFrame <= 0 && elapsed > 4000f))
            {
                ReleaseHitSet(entry.hit);
                _liveBullets.RemoveAt(i);
                continue;
            }
            SanguoFieldActor owner = entry.owner;
            if (owner.Dead || _stage == null)
            {
                ReleaseHitSet(entry.hit);
                _liveBullets.RemoveAt(i);
                continue;
            }
            if (!SanguoSkillRules.MissileLandsThisFrame(missile, frame))
            {
                entry.elapsedMs = elapsed;
                _liveBullets[i] = entry;
                continue;
            }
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
                _comboCount++;
                _comboResetTimer = 4.0f;
                _musouGauge = MathF.Min(100f, _musouGauge + 6f);
                if (candidate.ID == SanguoBossController.LvBuActorId)
                {
                    if (_bossController.ApplyPoiseDamage(45f))
                        Debug.Log("[SanguoBoss] LvBu super-armor broken! Staggered for 2.5s.");
                }
                var targetPresenter = _presenters.GetValueOrDefault(candidate);
                targetPresenter?.PlayHurt();
                bool isCritHit = (_comboCount % 3 == 0) || candidate.ID == SanguoBossController.LvBuActorId;
                PopHudNumber(candidate, damage, isCrit: isCritHit);
                if (isCritHit)
                    TriggerHitStop(0.055f);
            }
            if (missile.DamageEndFrame > 0 && frame >= missile.DamageEndFrame)
            {
                ReleaseHitSet(entry.hit);
                _liveBullets.RemoveAt(i);
            }
            else
            {
                entry.elapsedMs = elapsed;
                _liveBullets[i] = entry;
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

    private void FollowCamera(float deltaTime)
    {
        if (_battleCamera == null || _leader == null) return;

        CameraRigImpulseManager.Advance(deltaTime);
        _bossTargetGroup?.DoUpdate();

        Float3 heroWorld = ResolveWorldPosition(_leader.Position, _rpgCamera.TargetHeightOffset);
        bool hasGroup = _bossTargetGroup != null && !_bossTargetGroup.IsEmpty && _bossTargetGroup.Targets.Count > 1;
        Float3 groupCenter = hasGroup
            ? _bossTargetGroup!.Transform.Position + new Float3(0f, _rpgCamera.TargetHeightOffset, 0f)
            : heroWorld;
        float groupRadius = hasGroup ? _bossTargetGroup!.SphereRadius : 0f;

        bool useFixture = _roleFixture != RoleFixtureMode.None;
        Float3 fixtureOffset = useFixture
            ? new Float3(0f, _roleFixture == RoleFixtureMode.Close ? 0.35f : 0.9f, RoleFixtureDistance(_roleFixture))
            : Float3.Zero;

        CameraState camState = _rpgCamera.Step(
            heroWorld,
            deltaTime,
            hasTargetGroup: hasGroup,
            groupCenter: groupCenter,
            groupRadius: groupRadius,
            collider: _cameraCollider,
            overrideRoleFixture: useFixture,
            roleFixtureOffset: fixtureOffset);

        // Apply CameraRigImpulse shake offset & micro-rotation.
        _battleCamera.GameObject?.GetComponent<CameraRigImpulseListener>()?.Apply(ref camState);

        _battleCamera.Transform.Position = camState.Position;
        _battleCamera.Transform.Rotation = camState.Rotation;
        _battleCamera.FieldOfView = camState.FieldOfView;
        if (_vfxDirector != null)
            _vfxDirector.BillboardCameraOverride = camState.Position;
    }

    private void OnCutsceneSignal(string signalName)
    {
        switch (signalName)
        {
            case "BossBannerShow":
                _battleHud?.ShowBanner("温侯 · 吕布  率军杀到!", 2.6f);
                break;
            case "BossRoar":
                _audioDirector?.PlayBossSlam();
                TriggerCameraShake(0.35f, 0.28f);
                break;
            case "MusouBannerShow":
                if (_leader != null)
                    _battleHud?.ShowBanner($"无双乱舞 · {SanguoBattleHudController.LocalizedHeroName(_leader.Name)}!", 1.2f);
                break;
        }
    }

    private void OnHeroHit(SanguoFieldActor hero, int damage)
    {
        // the kernel already applied the damage (ResolveHits); this only drives the feedback
        _hitEvents++;
        TriggerCameraShake(hero.Health.Invincible ? 0.12f : 0.28f, 0.12f);
        PopHudNumber(hero, damage);
        if (hero.Health.Dead) return;
        var presenter = _presenters.GetValueOrDefault(hero);
        // When invincible (skill-testing mode) or mid-attack super-armor, never interrupt the
        // player's skill/Musou animation with TakeHurt(); apply only additive recoil when idle/running.
        if (hero.Health.Invincible || hero.StateMachine.State == SanguoActorState.Attack)
        {
            if (hero.StateMachine.State != SanguoActorState.Attack)
                presenter?.PlayHurt();
            return;
        }
        hero.StateMachine.TakeHurt();
    }

    private void TriggerCameraShake(float amplitude, float duration)
    {
        if (amplitude <= 0f || duration <= 0f) return;
        _shakeAmplitude = MathF.Max(_shakeAmplitude, amplitude);
        _shakeDuration = MathF.Max(_shakeDuration, duration);
        _shakeRemaining = MathF.Max(_shakeRemaining, duration);
        if (_impulseSource != null)
        {
            _impulseSource.ImpulseDuration = MathF.Max(0.12f, duration);
            _impulseSource.GenerateImpulse(new Float3(amplitude * 0.35f, -amplitude, amplitude * 0.2f));
        }
    }
}
