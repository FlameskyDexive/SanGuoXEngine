using System;
using System.Collections.Generic;
using System.IO;

using SanGuoXEngine.Characters;

using XEngine.Runtime;
using XEngine.Runtime.ParticleSystem;
using XEngine.Runtime.ParticleSystem.Modules;
using XEngine.Runtime.Rendering;
using XEngine.Runtime.Resources;
using XEngine.Vector;

namespace SanGuoXEngine.Battle;

/// <summary>
/// Commercial ARPG combat VFX director (Node S4.2): owns hero <see cref="WeaponTrailRenderer"/>s,
/// pooled hit sparks + <see cref="ParticleRenderMode.HorizontalBillboard"/> ground shockwaves,
/// Boss AoE telegraph <see cref="DecalProjector"/>s, fading ground impact crack decals,
/// HitStop <see cref="ParticleSystemComponent.SimulationSpeed"/> freezing, and Musou post-process accents.
/// </summary>
public sealed class SanguoCombatVfxDirector : MonoBehaviour
{
    private sealed class ActiveDecal
    {
        public GameObject Go = null!;
        public DecalProjector Projector = null!;
        public Material Material = null!;
        public float Elapsed;
        public float Duration;
        public bool IsTelegraph;
    }

    private readonly Dictionary<string, WeaponTrailRenderer> _weaponTrails = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ActiveDecal> _activeDecals = new(16);
    private readonly List<ParticleSystemComponent> _managedParticles = new(4);

    private ParticleSystemComponent? _hitSparks;
    private ParticleSystemComponent? _shockwaveRings;
    private ParticleSystemComponent? _musouBurst;
    private Material? _swordTrailBaseMat;
    private Material? _bossAoEDecalBaseMat;
    private Material? _groundCrackBaseMat;

    private float _musouFlashTimer;
    private float _musouFlashDuration;
    private RadialBlurVolumeComponent? _radialBlur;
    private ScreenFadeVolumeComponent? _screenFade;

    public int WeaponTrailCount => _weaponTrails.Count;
    public int ActiveDecalCount => _activeDecals.Count;
    public bool HitStopFrozen { get; private set; }

    public void Initialize(Scene scene, Volume? postVolume = null)
    {
        VolumeProfile? profile = postVolume?.Profile.Res;
        if (profile != null)
        {
            profile.TryGet(out _radialBlur);
            profile.TryGet(out _screenFade);
        }

        _swordTrailBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoSwordTrail.shader");
        _bossAoEDecalBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoBossAoEDecal.shader");
        _groundCrackBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoGroundCrackDecal.shader");

        _hitSparks = CreateParticlePool(scene, "CombatVfx_HitSparks", "Assets/Shaders/SanguoHitSpark.shader",
            ParticleRenderMode.Billboard, maxParticles: 160, startSize: 0.45f, startLifetime: 0.28f, startSpeed: 6.5f);
        _shockwaveRings = CreateParticlePool(scene, "CombatVfx_Shockwaves", "Assets/Shaders/SanguoShockwave.shader",
            ParticleRenderMode.HorizontalBillboard, maxParticles: 48, startSize: 2.8f, startLifetime: 0.42f, startSpeed: 0.01f);
        _musouBurst = CreateParticlePool(scene, "CombatVfx_MusouBurst", "Assets/Shaders/SanguoSkillSlash.shader",
            ParticleRenderMode.VerticalBillboard, maxParticles: 96, startSize: 1.4f, startLifetime: 0.65f, startSpeed: 9.0f);
    }

    public WeaponTrailRenderer? AttachHeroWeaponTrail(GameObject heroRoot, string heroName)
    {
        if (heroRoot == null) return null;
        if (_weaponTrails.TryGetValue(heroName, out WeaponTrailRenderer? existing))
            return existing;

        SanguoHeroRigConfig? rig = heroRoot.GetComponent<SanguoHeroRigConfig>();
        Transform? weaponSocket = rig?.RightWeaponSocket ?? heroRoot.Transform;

        var baseGo = new GameObject($"{heroName}_WeaponTrailBase");
        baseGo.Transform.LocalPosition = new Float3(0f, 0.15f, 0.25f);
        baseGo.SetParent(weaponSocket.GameObject, worldPositionStays: false);

        var tipGo = new GameObject($"{heroName}_WeaponTrailTip");
        tipGo.Transform.LocalPosition = new Float3(0f, 0.15f, 1.85f);
        tipGo.SetParent(weaponSocket.GameObject, worldPositionStays: false);

        var trailGo = new GameObject($"{heroName}_WeaponTrail");
        trailGo.SetParent(heroRoot, worldPositionStays: false);
        var trail = trailGo.AddComponent<WeaponTrailRenderer>();
        trail.BaseSocket = baseGo.Transform;
        trail.TipSocket = tipGo.Transform;
        trail.Duration = 0.22f;
        trail.MinSampleDistance = 0.05f;
        trail.Subdivisions = 4;
        trail.Emitting = false;

        (Color head, Color tail) = HeroTrailColors(heroName);
        trail.StartColor = head;
        trail.EndColor = tail;

        if (_swordTrailBaseMat != null)
        {
            var mat = new Material(_swordTrailBaseMat.Shader);
            mat.SetVector("_TintColor", new Float4(head.R, head.G, head.B, head.A));
            mat.SetVector("_TailColor", new Float4(tail.R, tail.G, tail.B, tail.A));
            mat.SetFloat("_Intensity", 2.6f);
            trail.Material = new AssetRef<Material>(mat);
        }

        _weaponTrails[heroName] = trail;
        return trail;
    }

    public void SetWeaponTrailEmitting(string heroName, bool emitting)
    {
        if (_weaponTrails.TryGetValue(heroName, out WeaponTrailRenderer? trail))
            trail.Emitting = emitting;
    }

    public void SpawnHitSparks(Float3 worldPosition, int count = 10, bool heavy = false)
    {
        if (_hitSparks != null)
        {
            _hitSparks.Transform.Position = worldPosition;
            _hitSparks.Emit(heavy ? count + 8 : count);
        }
        if (heavy && _shockwaveRings != null)
        {
            _shockwaveRings.Transform.Position = new Float3(worldPosition.X, worldPosition.Y - 0.85f, worldPosition.Z);
            _shockwaveRings.Emit(1);
        }
    }

    public void SpawnSkillShockwave(Float3 groundPosition, bool isMusou = false)
    {
        if (_shockwaveRings != null)
        {
            _shockwaveRings.Transform.Position = new Float3(groundPosition.X, groundPosition.Y + 0.08f, groundPosition.Z);
            _shockwaveRings.Emit(isMusou ? 3 : 1);
        }
        if (isMusou && _musouBurst != null)
        {
            _musouBurst.Transform.Position = groundPosition + new Float3(0f, 0.9f, 0f);
            _musouBurst.Emit(24);
            TriggerMusouScreenEffect(0.45f);
        }
    }

    /// <summary>
    /// Spawns a Boss AoE telegraph ring decal on the ground whose inner red fill expands from
    /// 0 to 1 over <paramref name="telegraphDuration"/> seconds before the Boss slam lands.
    /// </summary>
    public DecalProjector? SpawnBossAoETelegraph(Scene scene, Float3 groundPosition, float radius, float telegraphDuration)
    {
        if (scene == null) return null;
        var go = new GameObject("Vfx_BossAoETelegraph");
        go.Transform.Position = new Float3(groundPosition.X, groundPosition.Y + 0.06f, groundPosition.Z);
        go.Transform.LocalEulerAngles = new Float3(90f, 0f, 0f);
        scene.Add(go);

        var projector = go.AddComponent<DecalProjector>();
        projector.Size = new Float3(radius * 2f, radius * 2f, 2.5f);
        projector.DrawOrder = 20;
        projector.NormalFade = 0.45f;
        projector.Opacity = 0.95f;

        Material mat = _bossAoEDecalBaseMat != null
            ? new Material(_bossAoEDecalBaseMat.Shader)
            : new Material(Shader.LoadDefault(DefaultShader.Unlit));
        mat.SetFloat("_Progress", 0f);
        mat.SetFloat("_Fade", 0.95f);
        projector.Material = new AssetRef<Material>(mat);

        _activeDecals.Add(new ActiveDecal
        {
            Go = go,
            Projector = projector,
            Material = mat,
            Elapsed = 0f,
            Duration = MathF.Max(0.15f, telegraphDuration),
            IsTelegraph = true,
        });
        return projector;
    }

    /// <summary>Spawns a glowing impact ground crack decal that fades cleanly over time.</summary>
    public DecalProjector? SpawnGroundCrack(Scene scene, Float3 groundPosition, float radius, float lifetime = 3.5f)
    {
        if (scene == null) return null;
        var go = new GameObject("Vfx_GroundCrack");
        go.Transform.Position = new Float3(groundPosition.X, groundPosition.Y + 0.04f, groundPosition.Z);
        go.Transform.LocalEulerAngles = new Float3(90f, 0f, 0f);
        scene.Add(go);

        var projector = go.AddComponent<DecalProjector>();
        projector.Size = new Float3(radius * 2f, radius * 2f, 2.0f);
        projector.DrawOrder = 10;
        projector.NormalFade = 0.55f;
        projector.Opacity = 1f;

        Material mat = _groundCrackBaseMat != null
            ? new Material(_groundCrackBaseMat.Shader)
            : new Material(Shader.LoadDefault(DefaultShader.Unlit));
        mat.SetFloat("_Fade", 1f);
        mat.SetFloat("_GlowIntensity", 2.4f);
        projector.Material = new AssetRef<Material>(mat);

        _activeDecals.Add(new ActiveDecal
        {
            Go = go,
            Projector = projector,
            Material = mat,
            Elapsed = 0f,
            Duration = MathF.Max(0.5f, lifetime),
            IsTelegraph = false,
        });
        return projector;
    }

    public void TriggerMusouScreenEffect(float duration = 0.45f)
    {
        _musouFlashDuration = MathF.Max(0.1f, duration);
        _musouFlashTimer = _musouFlashDuration;
    }

    /// <summary>Freezes or resumes all combat particle systems in lockstep with HitStop.</summary>
    public void SetHitStopFrozen(bool frozen)
    {
        HitStopFrozen = frozen;
        float speed = frozen ? 0f : 1f;
        for (int i = 0; i < _managedParticles.Count; i++)
            _managedParticles[i].SimulationSpeed = speed;
    }

    public void Tick(float deltaTime)
    {
        float dt = MathF.Max(0f, deltaTime);

        for (int i = _activeDecals.Count - 1; i >= 0; i--)
        {
            ActiveDecal entry = _activeDecals[i];
            entry.Elapsed += dt;
            float t = Math.Clamp(entry.Elapsed / entry.Duration, 0f, 1f);

            if (entry.IsTelegraph)
            {
                entry.Material.SetFloat("_Progress", t);
                entry.Projector.Opacity = 0.95f;
            }
            else
            {
                float fade = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                entry.Projector.Opacity = fade;
                entry.Material.SetFloat("_Fade", fade);
                entry.Material.SetFloat("_GlowIntensity", 2.4f * (1f - t * 0.7f));
            }

            if (entry.Elapsed >= entry.Duration)
            {
                entry.Go.Dispose();
                _activeDecals.RemoveAt(i);
            }
        }

        if (_musouFlashTimer > 0f)
        {
            _musouFlashTimer = MathF.Max(0f, _musouFlashTimer - dt);
            float weight = _musouFlashDuration > 1e-4f ? _musouFlashTimer / _musouFlashDuration : 0f;
            if (_radialBlur != null)
            {
                _radialBlur.Active = weight > 0.01f;
                _radialBlur.OverrideStrength = true;
                _radialBlur.Strength = weight * 0.35f;
            }
            if (_screenFade != null)
            {
                _screenFade.Active = weight > 0.01f;
                _screenFade.OverrideDarkness = true;
                _screenFade.Darkness = weight * 0.28f;
            }
        }
    }

    public void ClearAll()
    {
        for (int i = 0; i < _activeDecals.Count; i++)
            _activeDecals[i].Go.Dispose();
        _activeDecals.Clear();
        _weaponTrails.Clear();
        _managedParticles.Clear();
    }

    private ParticleSystemComponent CreateParticlePool(
        Scene scene, string name, string shaderRelPath,
        ParticleRenderMode renderMode, int maxParticles,
        float startSize, float startLifetime, float startSpeed)
    {
        var go = new GameObject(name);
        scene.Add(go);
        var ps = go.AddComponent<ParticleSystemComponent>();
        ps.PlayOnEnable = true;
        ps.Looping = false;
        ps.MaxParticles = maxParticles;
        ps.SimulationSpace = SimulationSpace.World;
        ps.RenderMode = renderMode;
        ps.SimulationSpeed = 1f;
        ps.Emission.Enabled = true;
        ps.Emission.RateOverTime = new MinMaxCurve(0f);
        ps.Emission.Shape = renderMode == ParticleRenderMode.HorizontalBillboard
            ? EmissionShape.Donut
            : EmissionShape.Hemisphere;
        ps.Emission.Radius = renderMode == ParticleRenderMode.HorizontalBillboard ? 0.25f : 0.4f;
        ps.Initial.StartLifetime = new MinMaxCurve(startLifetime);
        ps.Initial.StartSize = new MinMaxCurve(startSize);
        ps.Initial.StartSpeed = new MinMaxCurve(startSpeed);
        ps.SizeOverLifetime.Enabled = true;

        Material? mat = TryCreateMaterialFromShader(shaderRelPath);
        if (mat != null)
            ps.Material = new AssetRef<Material>(mat);

        _managedParticles.Add(ps);
        return ps;
    }

    private static Material? TryCreateMaterialFromShader(string relPath)
    {
        string? fullPath = ResolveAssetPath(relPath);
        if (fullPath == null || !File.Exists(fullPath))
            return null;
        try
        {
            Shader shader = Shader.LoadFromFile(fullPath);
            return new Material(shader);
        }
        catch
        {
            return null;
        }
    }

    private static string? ResolveAssetPath(string relPath)
    {
        string[] roots = [Directory.GetCurrentDirectory(), AppContext.BaseDirectory];
        for (int r = 0; r < roots.Length; r++)
        {
            string? dir = roots[r];
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                string direct = Path.Combine(dir, relPath);
                if (File.Exists(direct)) return direct;
                string sub = Path.Combine(dir, "SanGuoXEngine", relPath);
                if (File.Exists(sub)) return sub;
                dir = Directory.GetParent(dir)?.FullName;
            }
        }
        return null;
    }

    private static (Color Head, Color Tail) HeroTrailColors(string heroName) => heroName switch
    {
        "GuanYu" => (new Color(0.35f, 1.0f, 0.58f, 1f), new Color(0.95f, 0.75f, 0.15f, 0f)),
        "ZhaoYun" => (new Color(0.75f, 0.95f, 1.0f, 1f), new Color(0.22f, 0.55f, 1.0f, 0f)),
        "LiuBei" => (new Color(1.0f, 0.92f, 0.45f, 1f), new Color(0.95f, 0.52f, 0.08f, 0f)),
        "ZhangFei" => (new Color(1.0f, 0.48f, 0.18f, 1f), new Color(0.75f, 0.08f, 0.05f, 0f)),
        "Hero_LvBu" or "LvBu" => (new Color(1.0f, 0.22f, 0.15f, 1f), new Color(0.45f, 0.02f, 0.08f, 0f)),
        _ => (new Color(1.0f, 0.90f, 0.60f, 1f), new Color(0.90f, 0.35f, 0.10f, 0f)),
    };
}
