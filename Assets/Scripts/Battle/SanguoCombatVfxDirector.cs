using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using SanGuoXEngine.Characters;

using XEngine.Runtime;
using XEngine.Runtime.ParticleSystem;
using XEngine.Runtime.ParticleSystem.Modules;
using XEngine.Runtime.Rendering;
using XEngine.Runtime.Resources;
using XEngine.Vector;

namespace SanGuoXEngine.Battle;

/// <summary>Camera & hitstop feedback emitted by a multi-track hero skill VFX recipe.</summary>
public struct SanguoVfxFeedback
{
    [JsonPropertyName("fovPunchDeg")] public float FovPunchDeg { get; set; }
    [JsonPropertyName("fovPunchDuration")] public float FovPunchDuration { get; set; }
    [JsonPropertyName("shakeAmp")] public float ShakeAmp { get; set; }
    [JsonPropertyName("shakeDuration")] public float ShakeDuration { get; set; }
    [JsonPropertyName("hitStopSeconds")] public float HitStopSeconds { get; set; }
}

/// <summary>One 3D slash/shockwave/projectile mesh track inside a hero skill VFX recipe.</summary>
public sealed class SanguoVfxMeshTrack
{
    [JsonPropertyName("meshGuid")] public string MeshGuid { get; set; } = string.Empty;
    [JsonPropertyName("texGuid")] public string TexGuid { get; set; } = string.Empty;
    [JsonPropertyName("startScale")] public float StartScale { get; set; } = 1.2f;
    [JsonPropertyName("endScale")] public float EndScale { get; set; } = 2.6f;
    [JsonPropertyName("yOffset")] public float YOffset { get; set; } = 1.0f;
    [JsonPropertyName("yawDeg")] public float YawDeg { get; set; }
    [JsonPropertyName("yawSpeedDeg")] public float YawSpeedDeg { get; set; } = 280f;
    [JsonPropertyName("pitchDeg")] public float PitchDeg { get; set; }
    [JsonPropertyName("rollDeg")] public float RollDeg { get; set; }
    [JsonPropertyName("duration")] public float Duration { get; set; } = 0.35f;
    [JsonPropertyName("delay")] public float Delay { get; set; }
    [JsonPropertyName("isSlash")] public bool IsSlash { get; set; } = true;
    [JsonPropertyName("isProjectile")] public bool IsProjectile { get; set; }
    [JsonPropertyName("projectileSpeed")] public float ProjectileSpeed { get; set; }
}

/// <summary>Data-driven multi-track VFX recipe for one (heroName, skillSlot) pair.</summary>
public sealed class SanguoHeroSkillVfxRecipe
{
    [JsonPropertyName("heroName")] public string HeroName { get; set; } = string.Empty;
    [JsonPropertyName("skillSlot")] public string SkillSlot { get; set; } = string.Empty;
    [JsonPropertyName("skillId")] public int SkillId { get; set; }
    [JsonPropertyName("animName")] public string AnimName { get; set; } = string.Empty;
    [JsonPropertyName("headColor")] public float[] HeadColor { get; set; } = [1f, 0.85f, 0.35f, 1f];
    [JsonPropertyName("tailColor")] public float[] TailColor { get; set; } = [0.9f, 0.35f, 0.1f, 0f];
    [JsonPropertyName("weaponTrailDuration")] public float WeaponTrailDuration { get; set; } = 0.28f;
    [JsonPropertyName("spawnGroundCrack")] public bool SpawnGroundCrack { get; set; }
    [JsonPropertyName("groundCrackRadius")] public float GroundCrackRadius { get; set; } = 2.6f;
    [JsonPropertyName("groundCrackLifetime")] public float GroundCrackLifetime { get; set; } = 2.4f;
    [JsonPropertyName("particleBurstCount")] public int ParticleBurstCount { get; set; } = 10;
    [JsonPropertyName("feedback")] public SanguoVfxFeedback Feedback { get; set; }
    [JsonPropertyName("meshTracks")] public List<SanguoVfxMeshTrack> MeshTracks { get; set; } = [];
}

internal sealed class SanguoHeroSkillVfxManifest
{
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("recipes")] public List<SanguoHeroSkillVfxRecipe> Recipes { get; set; } = [];
}

/// <summary>
/// Commercial ARPG combat VFX director (Node S4.2 + S9): owns hero <see cref="WeaponTrailRenderer"/>s,
/// data-driven <c>SanguoHeroSkillVfx.json</c> multi-track recipes with pooled 3D slash/shockwave/
/// projectile meshes (zero steady-state GC), Boss AoE telegraph <see cref="DecalProjector"/>s,
/// fading ground impact crack decals, HitStop freezing, and Musou post-process accents.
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

    private sealed class ActiveMeshVfx
    {
        public GameObject Go = null!;
        public MeshRenderer Renderer = null!;
        public Material SlashMaterial = null!;
        public Material ShockwaveMaterial = null!;
        public float Elapsed;
        public float Delay;
        public float Duration;
        public float StartScale;
        public float EndScale;
        public float YawDeg;
        public float YawSpeedDeg;
        public float PitchDeg;
        public float RollDeg;
        public Float3 Velocity;
        public bool IsSlash;
    }

    private readonly Dictionary<string, WeaponTrailRenderer> _weaponTrails = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SanguoHeroSkillVfxRecipe> _recipes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Mesh?> _meshCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _textureCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ActiveDecal> _activeDecals = new(16);
    private readonly List<ActiveMeshVfx> _activeMeshVfx = new(32);
    private readonly Stack<ActiveMeshVfx> _meshVfxPool = new(32);
    private readonly List<ParticleSystemComponent> _managedParticles = new(4);

    public int RecipeCount => _recipes.Count;
    public int PooledMeshVfxCount => _meshVfxPool.Count;
    public int ActiveMeshVfxCount => _activeMeshVfx.Count;

    public static string RecipeKey(string heroName, string skillSlot)
    {
        string h = heroName.StartsWith("Hero_", StringComparison.OrdinalIgnoreCase)
            ? heroName.Substring(5)
            : heroName;
        return $"{h}:{skillSlot}";
    }

    public static Dictionary<string, SanguoHeroSkillVfxRecipe> LoadRecipeCatalogFromFile(string fullPath)
    {
        var result = new Dictionary<string, SanguoHeroSkillVfxRecipe>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(fullPath)) return result;
        string json = File.ReadAllText(fullPath);
        SanguoHeroSkillVfxManifest? manifest = JsonSerializer.Deserialize<SanguoHeroSkillVfxManifest>(json);
        if (manifest?.Recipes == null) return result;
        for (int i = 0; i < manifest.Recipes.Count; i++)
        {
            SanguoHeroSkillVfxRecipe r = manifest.Recipes[i];
            if (!string.IsNullOrEmpty(r.HeroName) && !string.IsNullOrEmpty(r.SkillSlot))
                result[RecipeKey(r.HeroName, r.SkillSlot)] = r;
        }
        return result;
    }

    private Scene? _scene;
    private ParticleSystemComponent? _hitSparks;
    private ParticleSystemComponent? _shockwaveRings;
    private ParticleSystemComponent? _musouBurst;
    private Material? _swordTrailBaseMat;
    private Material? _skillSlashBaseMat;
    private Material? _shockwaveBaseMat;
    private Material? _bossAoEDecalBaseMat;
    private Material? _groundCrackBaseMat;
    private static readonly Guid Jws2SlashPrimaryTexGuid = new("21dbb4d7-45d4-5bf8-9efd-cc882391ca7a"); // E_Tex_10_daoguang800.png
    private static readonly Guid Jws2SlashSecondaryTexGuid = new("b2299c4f-99ef-54e7-8195-62942d4a4493"); // E_Tex_daoguang201.png
    private static readonly Guid Jws2NoiseTexGuid = new("26bef89f-69ac-5ef6-a549-f51f4a131851"); // E_Tex_50039.png
    private static readonly Guid Jws2ShockwaveTexGuid = new("f5f2c64d-dc11-525b-9be9-48c6b611c2c5"); // E_Tex_10_water_blueShockwave.png
    // Authentic jws2 3D VFX FBX meshes imported under Assets/Effects/Meshes/
    private static readonly Guid Jws2SlashArcMeshGuid = new("e8be9b96-587c-51a2-bec2-9f11011abaaf"); // E_Mesh_daoguang_04b.FBX
    private static readonly Guid Jws2SlashWideMeshGuid = new("7379a6bb-9481-5f76-b06d-03887696fb48"); // E_Mesh_daoguang_bigx.FBX
    private static readonly Guid Jws2SlashWideAltMeshGuid = new("0c9a56ea-4a2a-55a3-837f-91b980022fc3"); // E_Mesh_daoguang_bigx02.FBX
    private static readonly Guid Jws2ShockwaveMeshGuid = new("51eaf97c-0164-5627-8679-ace1d20a3245"); // E_Mesh_ringqilang.FBX

    private Texture2D? _slashPrimaryTex;
    private Texture2D? _slashSecondaryTex;
    private Texture2D? _noiseTex;
    private Texture2D? _shockwaveTex;
    private Mesh? _crescentSlashMesh;
    private Mesh? _wideSlashMesh;
    private Mesh? _wideSlashAltMesh;
    private Mesh? _shockwaveRingMesh;

    private float _musouFlashTimer;
    private float _musouFlashDuration;
    private RadialBlurVolumeComponent? _radialBlur;
    private ScreenFadeVolumeComponent? _screenFade;

    public int WeaponTrailCount => _weaponTrails.Count;
    public int ActiveDecalCount => _activeDecals.Count;
    public bool HitStopFrozen { get; private set; }

    public void Initialize(Scene scene, Volume? postVolume = null)
    {
        _scene = scene;
        VolumeProfile? profile = postVolume?.Profile.Res;
        if (profile != null)
        {
            profile.TryGet(out _radialBlur);
            profile.TryGet(out _screenFade);
        }

        _swordTrailBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoSwordTrail.shader");
        _skillSlashBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoSkillSlash.shader");
        _shockwaveBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoShockwave.shader");
        _bossAoEDecalBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoBossAoEDecal.shader");
        _groundCrackBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoGroundCrackDecal.shader");
        _crescentSlashMesh = LoadFirstMeshFromModelGuid(Jws2SlashArcMeshGuid) ?? CreateCrescentSlashMesh();
        _wideSlashMesh = LoadFirstMeshFromModelGuid(Jws2SlashWideMeshGuid) ?? _crescentSlashMesh;
        _wideSlashAltMesh = LoadFirstMeshFromModelGuid(Jws2SlashWideAltMeshGuid) ?? _wideSlashMesh;
        _shockwaveRingMesh = LoadFirstMeshFromModelGuid(Jws2ShockwaveMeshGuid) ?? CreateHorizontalQuadMesh();
        _slashPrimaryTex = LoadTextureByGuid(Jws2SlashPrimaryTexGuid);
        _slashSecondaryTex = LoadTextureByGuid(Jws2SlashSecondaryTexGuid);
        _noiseTex = LoadTextureByGuid(Jws2NoiseTexGuid);
        _shockwaveTex = LoadTextureByGuid(Jws2ShockwaveTexGuid);

        _hitSparks = CreateParticlePool(scene, "CombatVfx_HitSparks", "Assets/Shaders/SanguoHitSpark.shader",
            ParticleRenderMode.Billboard, maxParticles: 160, startSize: 0.14f, startLifetime: 0.24f, startSpeed: 10.5f);
        _shockwaveRings = CreateParticlePool(scene, "CombatVfx_Shockwaves", "Assets/Shaders/SanguoShockwave.shader",
            ParticleRenderMode.HorizontalBillboard, maxParticles: 48, startSize: 3.2f, startLifetime: 0.36f, startSpeed: 0.01f);
        _musouBurst = CreateParticlePool(scene, "CombatVfx_MusouBurst", "Assets/Shaders/SanguoSkillSlash.shader",
            ParticleRenderMode.HorizontalBillboard, maxParticles: 48, startSize: 2.5f, startLifetime: 0.38f, startSpeed: 1.8f);

        _recipes.Clear();
        string? recipePath = ResolveAssetPath("Assets/Data/TaoYuan/SanguoHeroSkillVfx.json");
        if (recipePath != null)
        {
            Dictionary<string, SanguoHeroSkillVfxRecipe> loaded = LoadRecipeCatalogFromFile(recipePath);
            foreach (KeyValuePair<string, SanguoHeroSkillVfxRecipe> kv in loaded)
                _recipes[kv.Key] = kv.Value;
        }
    }

    public float GetRecipeDuration(string heroName, string skillSlot)
    {
        if (!_recipes.TryGetValue(RecipeKey(heroName, skillSlot), out SanguoHeroSkillVfxRecipe? recipe))
            return 0.5f;
        float maxEnd = 0.25f;
        for (int i = 0; i < recipe.MeshTracks.Count; i++)
        {
            float end = recipe.MeshTracks[i].Delay + recipe.MeshTracks[i].Duration;
            if (end > maxEnd) maxEnd = end;
        }
        return maxEnd;
    }

    /// <summary>
    /// Executes all VFX tracks for a specific hero skill recipe from <c>SanguoHeroSkillVfx.json</c>
    /// using pooled mesh instances (zero steady-state GC allocation).
    /// </summary>
    public SanguoVfxFeedback PlayHeroSkillRecipe(string heroName, string skillSlot, Float3 origin, Float3 forward, float groundY)
    {
        if (!_recipes.TryGetValue(RecipeKey(heroName, skillSlot), out SanguoHeroSkillVfxRecipe? recipe))
        {
            SpawnSkillShockwave(new Float3(origin.X, groundY + 0.08f, origin.Z),
                isMusou: string.Equals(skillSlot, "Musou", StringComparison.OrdinalIgnoreCase), heroName: heroName);
            return default;
        }

        Color head = ArrayToColor(recipe.HeadColor, new Color(1f, 0.85f, 0.35f, 1f));
        Color tail = ArrayToColor(recipe.TailColor, new Color(0.9f, 0.35f, 0.1f, 0f));
        float fwdLenSq = forward.X * forward.X + forward.Z * forward.Z;
        Float3 fwdUnit = fwdLenSq > 1e-6f
            ? new Float3(forward.X / MathF.Sqrt(fwdLenSq), 0f, forward.Z / MathF.Sqrt(fwdLenSq))
            : new Float3(0f, 0f, -1f);
        float baseYaw = MathF.Atan2(fwdUnit.X, fwdUnit.Z) * (180f / MathF.PI);

        for (int i = 0; i < recipe.MeshTracks.Count; i++)
        {
            SanguoVfxMeshTrack tr = recipe.MeshTracks[i];
            Mesh? mesh = GetCachedMesh(tr.MeshGuid) ?? (tr.IsSlash ? _crescentSlashMesh : _shockwaveRingMesh);
            Texture2D? tex = GetCachedTexture(tr.TexGuid) ?? (tr.IsSlash ? _slashPrimaryTex : _shockwaveTex);
            if (mesh == null) continue;

            Float3 pos = new(origin.X, groundY + tr.YOffset, origin.Z);
            Float3 vel = tr.IsProjectile ? fwdUnit * tr.ProjectileSpeed : Float3.Zero;
            SpawnPooledMeshVfx(
                mesh, tex, pos, head, tail,
                tr.StartScale, tr.EndScale, tr.Duration, tr.Delay,
                baseYaw + tr.YawDeg, tr.YawSpeedDeg, tr.PitchDeg, tr.RollDeg,
                vel, tr.IsSlash);
        }

        if (recipe.SpawnGroundCrack && _scene != null)
            SpawnGroundCrack(_scene, new Float3(origin.X, groundY + 0.04f, origin.Z), recipe.GroundCrackRadius, recipe.GroundCrackLifetime);

        if (recipe.ParticleBurstCount > 0 && _hitSparks != null)
        {
            _hitSparks.Transform.Position = new Float3(origin.X, groundY + 1.1f, origin.Z);
            _hitSparks.Emit(recipe.ParticleBurstCount);
        }

        if (string.Equals(skillSlot, "Musou", StringComparison.OrdinalIgnoreCase))
            TriggerMusouScreenEffect(0.38f);

        return recipe.Feedback;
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

    public void SpawnSkillShockwave(Float3 groundPosition, bool isMusou = false, string? heroName = null)
    {
        (Color head, Color tail) = HeroTrailColors(heroName ?? string.Empty);

        // Spawn authentic jws2 3D blade slash meshes (E_Mesh_daoguang_04b / E_Mesh_daoguang_bigx)
        // + organic 3D ground shockwave (E_Mesh_ringqilang) + GuanYu dragon burst on musou.
        if (_scene != null && _crescentSlashMesh != null && _skillSlashBaseMat != null)
        {
            int slashCount = isMusou ? 3 : 2;
            for (int i = 0; i < slashCount; i++)
            {
                float yaw = i * 115f - 30f;
                float pitch = i == 0 ? 10f : (i == 1 ? -16f : 18f);
                float roll = i == 0 ? 6f : -14f;
                Mesh slashMesh = (isMusou && i == 2 && _wideSlashMesh != null) ? _wideSlashMesh : _crescentSlashMesh;
                SpawnAnimatedMeshVfx(
                    $"Vfx_SlashArc_{heroName}_{i}",
                    slashMesh,
                    _skillSlashBaseMat,
                    groundPosition + new Float3(0f, 1.05f + i * 0.24f, 0f),
                    head, tail,
                    startScale: isMusou ? 1.85f : 1.45f,
                    endScale: isMusou ? 3.25f + i * 0.45f : 2.55f,
                    duration: isMusou ? 0.40f : 0.30f,
                    yawDeg: yaw,
                    yawSpeedDeg: isMusou ? 380f : 280f,
                    pitchDeg: pitch,
                    rollDeg: roll,
                    isSlash: true,
                    useSecondarySlashTex: (i % 2) == 1);
            }
            if (isMusou && _wideSlashAltMesh != null)
            {
                SpawnAnimatedMeshVfx(
                    $"Vfx_MusouWideArc_{heroName}",
                    _wideSlashAltMesh,
                    _skillSlashBaseMat,
                    groundPosition + new Float3(0f, 1.45f, 0f),
                    head, tail,
                    startScale: 2.0f,
                    endScale: 3.8f,
                    duration: 0.46f,
                    yawDeg: 45f,
                    yawSpeedDeg: 420f,
                    pitchDeg: -22f,
                    rollDeg: 18f,
                    isSlash: true,
                    useSecondarySlashTex: true);
            }
        }
        if (_scene != null && _shockwaveRingMesh != null && _shockwaveBaseMat != null)
        {
            SpawnAnimatedMeshVfx(
                $"Vfx_ShockwaveRing_{heroName}_0",
                _shockwaveRingMesh,
                _shockwaveBaseMat,
                groundPosition + new Float3(0f, 0.12f, 0f),
                head, tail,
                startScale: 1.1f,
                endScale: isMusou ? 4.2f : 2.8f,
                duration: isMusou ? 0.38f : 0.28f,
                yawDeg: 0f,
                yawSpeedDeg: 45f,
                pitchDeg: 0f,
                rollDeg: 0f,
                isSlash: false,
                useSecondarySlashTex: false);
        }
        if (isMusou)
        {
            TriggerMusouScreenEffect(0.32f);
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

        for (int i = _activeMeshVfx.Count - 1; i >= 0; i--)
        {
            ActiveMeshVfx fx = _activeMeshVfx[i];
            fx.Elapsed += dt;
            if (fx.Elapsed < fx.Delay)
            {
                fx.Go.Enabled = false;
                continue;
            }
            fx.Go.Enabled = true;

            float localElapsed = fx.Elapsed - fx.Delay;
            float t = Math.Clamp(localElapsed / fx.Duration, 0f, 1f);
            float easeOut = 1f - (1f - t) * (1f - t);
            float scale = fx.StartScale + (fx.EndScale - fx.StartScale) * easeOut;
            fx.YawDeg += fx.YawSpeedDeg * dt;
            if (Float3.LengthSquared(fx.Velocity) > 1e-6f)
                fx.Go.Transform.Position += fx.Velocity * dt;
            fx.Go.Transform.LocalScale = new Float3(scale, fx.IsSlash ? scale : 1f, scale);
            fx.Go.Transform.LocalEulerAngles = new Float3(fx.PitchDeg, fx.YawDeg, fx.RollDeg);

            float fade = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
            if (fx.IsSlash)
            {
                fx.SlashMaterial.SetFloat("_DissolveAmount", t * 0.75f);
                fx.SlashMaterial.SetFloat("_Intensity", 0.95f * fade);
            }
            else
            {
                fx.ShockwaveMaterial.SetFloat("_Intensity", 0.85f * fade);
            }

            if (localElapsed >= fx.Duration)
            {
                fx.Go.Enabled = false;
                _meshVfxPool.Push(fx);
                _activeMeshVfx.RemoveAt(i);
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
                _radialBlur.Strength = weight * 0.06f;
            }
            if (_screenFade != null)
            {
                _screenFade.Active = weight > 0.01f;
                _screenFade.OverrideDarkness = true;
                _screenFade.Darkness = weight * 0.10f;
            }
        }
    }

    public void ClearAll()
    {
        for (int i = 0; i < _activeDecals.Count; i++)
            _activeDecals[i].Go.Dispose();
        _activeDecals.Clear();
        for (int i = 0; i < _activeMeshVfx.Count; i++)
        {
            _activeMeshVfx[i].Go.Dispose();
            _activeMeshVfx[i].SlashMaterial.Dispose();
            _activeMeshVfx[i].ShockwaveMaterial.Dispose();
        }
        _activeMeshVfx.Clear();
        while (_meshVfxPool.Count > 0)
        {
            ActiveMeshVfx pooled = _meshVfxPool.Pop();
            pooled.Go.Dispose();
            pooled.SlashMaterial.Dispose();
            pooled.ShockwaveMaterial.Dispose();
        }
        _weaponTrails.Clear();
        _managedParticles.Clear();
        _recipes.Clear();
        _meshCache.Clear();
        _textureCache.Clear();
    }

    private void SpawnPooledMeshVfx(
        Mesh mesh, Texture2D? mainTex, Float3 worldPos,
        Color head, Color tail, float startScale, float endScale, float duration, float delay,
        float yawDeg, float yawSpeedDeg, float pitchDeg, float rollDeg, Float3 velocity, bool isSlash)
    {
        if (_scene == null || _skillSlashBaseMat == null || _shockwaveBaseMat == null) return;

        ActiveMeshVfx fx;
        if (_meshVfxPool.Count > 0)
        {
            fx = _meshVfxPool.Pop();
        }
        else
        {
            var go = new GameObject("Vfx_PooledMesh");
            _scene.Add(go);
            var mr = go.AddComponent<MeshRenderer>();
            fx = new ActiveMeshVfx
            {
                Go = go,
                Renderer = mr,
                SlashMaterial = new Material(_skillSlashBaseMat.Shader),
                ShockwaveMaterial = new Material(_shockwaveBaseMat.Shader),
            };
        }

        fx.Renderer.Mesh = new AssetRef<Mesh>(mesh);
        Material activeMat = isSlash ? fx.SlashMaterial : fx.ShockwaveMaterial;
        activeMat.SetVector("_TintColor", new Float4(head.R, head.G, head.B, 0.95f));
        if (isSlash)
        {
            if (mainTex != null) activeMat.SetTexture("_MainTex", mainTex);
            if (_noiseTex != null) activeMat.SetTexture("_DissolveTex", _noiseTex);
            activeMat.SetVector("_EdgeColor", new Float4(tail.R, tail.G, tail.B, 1.0f));
            activeMat.SetFloat("_Intensity", 1.25f);
            activeMat.SetFloat("_DissolveAmount", 0f);
        }
        else
        {
            if (mainTex != null) activeMat.SetTexture("_MainTex", mainTex);
            activeMat.SetFloat("_Intensity", 1.15f);
            activeMat.SetFloat("_RingRadius", 0.84f);
            activeMat.SetFloat("_RingThickness", 0.07f);
        }
        fx.Renderer.Material = new AssetRef<Material>(activeMat);

        fx.Go.Transform.Position = worldPos;
        fx.Go.Transform.LocalScale = new Float3(startScale, isSlash ? startScale : 1f, startScale);
        fx.Go.Transform.LocalEulerAngles = new Float3(pitchDeg, yawDeg, rollDeg);
        fx.Go.Enabled = delay <= 0f;

        fx.Elapsed = 0f;
        fx.Delay = MathF.Max(0f, delay);
        fx.Duration = MathF.Max(0.12f, duration);
        fx.StartScale = startScale;
        fx.EndScale = endScale;
        fx.YawDeg = yawDeg;
        fx.YawSpeedDeg = yawSpeedDeg;
        fx.PitchDeg = pitchDeg;
        fx.RollDeg = rollDeg;
        fx.Velocity = velocity;
        fx.IsSlash = isSlash;
        _activeMeshVfx.Add(fx);
    }

    private void SpawnAnimatedMeshVfx(
        string name, Mesh mesh, Material baseMat, Float3 worldPos,
        Color head, Color tail, float startScale, float endScale, float duration,
        float yawDeg, float yawSpeedDeg, float pitchDeg, float rollDeg, bool isSlash, bool useSecondarySlashTex)
    {
        _ = name; _ = baseMat;
        Texture2D? tex = isSlash
            ? (useSecondarySlashTex ? (_slashSecondaryTex ?? _slashPrimaryTex) : (_slashPrimaryTex ?? _slashSecondaryTex))
            : _shockwaveTex;
        SpawnPooledMeshVfx(mesh, tex, worldPos, head, tail, startScale, endScale, duration, 0f,
            yawDeg, yawSpeedDeg, pitchDeg, rollDeg, Float3.Zero, isSlash);
    }

    private Mesh? GetCachedMesh(string guidStr)
    {
        if (string.IsNullOrEmpty(guidStr)) return null;
        if (_meshCache.TryGetValue(guidStr, out Mesh? cached)) return cached;
        Mesh? loaded = Guid.TryParse(guidStr, out Guid g) ? LoadFirstMeshFromModelGuid(g) : null;
        _meshCache[guidStr] = loaded;
        return loaded;
    }

    private Texture2D? GetCachedTexture(string guidStr)
    {
        if (string.IsNullOrEmpty(guidStr)) return null;
        if (_textureCache.TryGetValue(guidStr, out Texture2D? cached)) return cached;
        Texture2D? loaded = Guid.TryParse(guidStr, out Guid g) ? LoadTextureByGuid(g) : null;
        _textureCache[guidStr] = loaded;
        return loaded;
    }

    private static Color ArrayToColor(float[]? arr, Color fallback)
        => arr is { Length: >= 4 } ? new Color(arr[0], arr[1], arr[2], arr[3]) : fallback;

    private static Mesh CreateCrescentSlashMesh()
    {
        const int segments = 28;
        const float innerR = 0.85f;
        const float outerR = 1.95f;
        const float arcRad = 220f * (MathF.PI / 180f);
        var verts = new Float3[(segments + 1) * 2];
        var uvs = new XEngine.Vector.Float2[(segments + 1) * 2];
        var norms = new Float3[(segments + 1) * 2];
        var indices = new uint[segments * 6];

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float angle = (u - 0.5f) * arcRad;
            float ca = MathF.Cos(angle);
            float sa = MathF.Sin(angle);
            float lift = MathF.Sin(u * MathF.PI) * 0.25f;

            verts[i * 2] = new Float3(ca * innerR, lift * 0.4f, sa * innerR);
            verts[i * 2 + 1] = new Float3(ca * outerR, lift, sa * outerR);
            uvs[i * 2] = new XEngine.Vector.Float2(u, 0f);
            uvs[i * 2 + 1] = new XEngine.Vector.Float2(u, 1f);
            norms[i * 2] = Float3.UnitY;
            norms[i * 2 + 1] = Float3.UnitY;
        }

        int idx = 0;
        for (int i = 0; i < segments; i++)
        {
            uint a = (uint)(i * 2);
            uint b = a + 1;
            uint c = a + 2;
            uint d = a + 3;
            indices[idx++] = a; indices[idx++] = c; indices[idx++] = b;
            indices[idx++] = b; indices[idx++] = c; indices[idx++] = d;
        }

        return new Mesh { Name = "SanguoCrescentSlashMesh", Vertices = verts, UV = uvs, Normals = norms, Indices = indices };
    }

    private static Mesh CreateHorizontalQuadMesh()
    {
        return new Mesh
        {
            Name = "SanguoShockwaveQuadMesh",
            Vertices =
            [
                new Float3(-1f, 0f, -1f),
                new Float3(1f, 0f, -1f),
                new Float3(1f, 0f, 1f),
                new Float3(-1f, 0f, 1f),
            ],
            UV =
            [
                new XEngine.Vector.Float2(0f, 0f),
                new XEngine.Vector.Float2(1f, 0f),
                new XEngine.Vector.Float2(1f, 1f),
                new XEngine.Vector.Float2(0f, 1f),
            ],
            Normals = [Float3.UnitY, Float3.UnitY, Float3.UnitY, Float3.UnitY],
            Indices = [0, 2, 1, 0, 3, 2],
        };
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

    private static Mesh? LoadFirstMeshFromModelGuid(Guid guid)
    {
        try
        {
            var meshRef = new AssetRef<Mesh>(guid);
            meshRef.EnsureLoaded();
            if (meshRef.Res != null)
                return meshRef.Res;
        }
        catch { }
        try
        {
            var prefabRef = new AssetRef<PrefabAsset>(guid);
            prefabRef.EnsureLoaded();
            if (prefabRef.Res != null)
            {
                using GameObject? temp = prefabRef.Res.Instantiate();
                if (temp != null)
                {
                    MeshRenderer? mr = temp.GetComponentInChildren<MeshRenderer>(includeInactive: true);
                    if (mr != null)
                    {
                        if (mr.Mesh.AssetID != Guid.Empty) mr.Mesh.EnsureLoaded();
                        if (mr.Mesh.Res != null)
                            return mr.Mesh.Res;
                    }
                    SkinnedMeshRenderer? smr = temp.GetComponentInChildren<SkinnedMeshRenderer>(includeInactive: true);
                    if (smr != null)
                    {
                        if (smr.SharedMesh.AssetID != Guid.Empty) smr.SharedMesh.EnsureLoaded();
                        if (smr.SharedMesh.Res != null)
                            return smr.SharedMesh.Res;
                    }
                }
            }
        }
        catch { }
        return null;
    }

    private static Texture2D? LoadTextureByGuid(Guid guid)
    {
        try
        {
            var r = new AssetRef<Texture2D>(guid);
            r.EnsureLoaded();
            return r.Res;
        }
        catch
        {
            return null;
        }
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
        "GuanYu" => (new Color(0.12f, 0.92f, 0.36f, 1f), new Color(0.92f, 0.74f, 0.14f, 0f)),
        "ZhaoYun" => (new Color(0.18f, 0.72f, 1.0f, 1f), new Color(0.12f, 0.38f, 0.95f, 0f)),
        "LiuBei" => (new Color(1.0f, 0.78f, 0.14f, 1f), new Color(0.95f, 0.45f, 0.05f, 0f)),
        "ZhangFei" => (new Color(1.0f, 0.28f, 0.08f, 1f), new Color(0.75f, 0.06f, 0.03f, 0f)),
        "Hero_LvBu" or "LvBu" => (new Color(0.95f, 0.14f, 0.20f, 1f), new Color(0.45f, 0.02f, 0.12f, 0f)),
        _ => (new Color(1.0f, 0.82f, 0.35f, 1f), new Color(0.90f, 0.35f, 0.10f, 0f)),
    };
}
