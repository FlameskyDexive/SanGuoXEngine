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

/// <summary>One legacy 3D slash/shockwave/projectile mesh track inside a hero skill VFX recipe.</summary>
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

/// <summary>
/// Authentic jws2 multi-layer VFX element exported directly from Unity <c>PsEffect/Projects/1_Instance/PT_*.prefab</c>.
/// Supports AlphaBlend (<c>SanguoVfxKnifeAlpha</c>) and Additive (<c>SanguoVfxAddScroll</c>), flipbooks,
/// UV scrolling, noise distortion, size/alpha curves, and Mesh/SkinnedMesh/Billboard/HorizontalBillboard/Stretch modes.
/// </summary>
public sealed class SanguoVfxLayer
{
    [JsonPropertyName("src")] public string Src { get; set; } = string.Empty;
    [JsonPropertyName("kind")] public string Kind { get; set; } = "Billboard";
    [JsonPropertyName("blend")] public string Blend { get; set; } = "Add";
    [JsonPropertyName("meshGuid")] public string MeshGuid { get; set; } = string.Empty;
    [JsonPropertyName("mainTexGuid")] public string MainTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("maskTexGuid")] public string MaskTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("noiseTexGuid")] public string NoiseTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("detailTexGuid")] public string DetailTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("tiling")] public float[] Tiling { get; set; } = [1f, 1f];
    [JsonPropertyName("offset")] public float[] Offset { get; set; } = [0f, 0f];
    [JsonPropertyName("color")] public float[] Color { get; set; } = [1f, 1f, 1f, 1f];
    [JsonPropertyName("intensity")] public float Intensity { get; set; } = 1.0f;
    [JsonPropertyName("uSpeed")] public float USpeed { get; set; }
    [JsonPropertyName("vSpeed")] public float VSpeed { get; set; }
    [JsonPropertyName("sheetX")] public int SheetX { get; set; } = 1;
    [JsonPropertyName("sheetY")] public int SheetY { get; set; } = 1;
    [JsonPropertyName("delay")] public float Delay { get; set; }
    [JsonPropertyName("life")] public float Life { get; set; } = 0.5f;
    [JsonPropertyName("speed")] public float Speed { get; set; }
    [JsonPropertyName("burst")] public int Burst { get; set; } = 1;
    [JsonPropertyName("size3")] public float[] Size3 { get; set; } = [1f, 1f, 1f];
    [JsonPropertyName("rot3")] public float[] Rot3 { get; set; } = [0f, 0f, 0f];
    [JsonPropertyName("pos")] public float[] Pos { get; set; } = [0f, 0f, 0f];
    [JsonPropertyName("rot")] public float[] Rot { get; set; } = [0f, 0f, 0f];
    [JsonPropertyName("scl")] public float[] Scl { get; set; } = [1f, 1f, 1f];
    [JsonPropertyName("sizeCurve")] public float[] SizeCurve { get; set; } = [1f, 1f, 1f];
    [JsonPropertyName("alphaCurve")] public float[] AlphaCurve { get; set; } = [1f, 1f, 0f];
    [JsonPropertyName("useLumaAlpha")] public bool UseLumaAlpha { get; set; }
}

/// <summary>Data-driven multi-layer VFX recipe for one (heroName, skillSlot) pair.</summary>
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
    [JsonPropertyName("layers")] public List<SanguoVfxLayer> Layers { get; set; } = [];
}

internal sealed class SanguoHeroSkillVfxManifest
{
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("recipes")] public List<SanguoHeroSkillVfxRecipe> Recipes { get; set; } = [];
}

/// <summary>
/// Commercial ARPG combat VFX director (Node S4.2 + S9 + jws2 Multi-Layer VFX Parity):
/// executes authentic multi-layer jws2 <c>PsEffect</c> recipes (AlphaBlend dark cores/smoke/cracks +
/// saturated Additive arcs/lightning/dragons + flipbook sprite sheets + UV scroll + noise distortion)
/// using pooled mesh/quad instances (zero steady-state GC allocation), hero weapon trails, Boss AoE
/// telegraph decals, fading ground cracks, HitStop freezing, and Musou post-process accents.
/// </summary>
public sealed class SanguoCombatVfxDirector : MonoBehaviour
{
    private sealed class ActiveLayerVfx
    {
        public GameObject Go = null!;
        public MeshRenderer Renderer = null!;
        public Material AddMaterial = null!;
        public Material AlphaMaterial = null!;
        public float Elapsed;
        public float Delay;
        public float Duration;
        public Float3 BasePos;
        public Float3 Velocity;
        public Float3 BaseScale;
        public Float3 BaseEuler;
        public float SizeC0;
        public float SizeCMid;
        public float SizeC1;
        public float AlphaC0;
        public float AlphaCMid;
        public float AlphaC1;
        public float BaseAlpha;
        public float BaseIntensity;
        public int SheetX;
        public int SheetY;
        public bool IsAlpha;
        public bool IsBillboard;
        public bool IsVerticalBillboard;
        public bool IsHorizontal;
        public bool IsStretch;
        public float StretchSpinDeg;
    }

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
    private readonly Dictionary<string, SanguoHeroSkillVfxRecipe> _recipes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Mesh?> _meshCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _textureCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ActiveDecal> _activeDecals = new(16);
    private readonly List<ActiveLayerVfx> _activeLayers = new(96);
    private readonly Stack<ActiveLayerVfx> _layerPool = new(96);
    private readonly List<ParticleSystemComponent> _managedParticles = new(4);

    public int RecipeCount => _recipes.Count;
    public int PooledMeshVfxCount => _layerPool.Count;
    public int ActiveMeshVfxCount => _activeLayers.Count;

    /// <summary>Optional camera world position for accurate billboarding during preview/captures.</summary>
    public Float3? BillboardCameraOverride;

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
    private Material? _vfxAddBaseMat;
    private Material? _vfxAlphaBaseMat;
    private Material? _skillSlashBaseMat;
    private Material? _shockwaveBaseMat;
    private Material? _bossAoEDecalBaseMat;
    private Material? _groundCrackBaseMat;

    private static readonly Guid Jws2SlashPrimaryTexGuid = new("21dbb4d7-45d4-5bf8-9efd-cc882391ca7a");
    private static readonly Guid Jws2SlashSecondaryTexGuid = new("b2299c4f-99ef-54e7-8195-62942d4a4493");
    private static readonly Guid Jws2NoiseTexGuid = new("26bef89f-69ac-5ef6-a549-f51f4a131851");
    private static readonly Guid Jws2ShockwaveTexGuid = new("f5f2c64d-dc11-525b-9be9-48c6b611c2c5");
    private static readonly Guid Jws2SlashArcMeshGuid = new("e8be9b96-587c-51a2-bec2-9f11011abaaf");
    private static readonly Guid Jws2ShockwaveMeshGuid = new("51eaf97c-0164-5627-8679-ace1d20a3245");

    private Texture2D? _slashPrimaryTex;
    private Texture2D? _slashSecondaryTex;
    private Texture2D? _noiseTex;
    private Texture2D? _shockwaveTex;
    private Mesh? _crescentSlashMesh;
    private Mesh? _shockwaveRingMesh;
    private Mesh? _verticalQuadMesh;
    private Mesh? _horizontalQuadMesh;
    private Mesh? _stretchQuadMesh;

    private float _musouFlashTimer;
    private float _musouFlashDuration;
    private RadialBlurVolumeComponent? _radialBlur;
    private ScreenFadeVolumeComponent? _screenFade;
    private uint _rngState = 0x9E3779B9u;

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
        _vfxAddBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoVfxAddScroll.shader");
        _vfxAlphaBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoVfxKnifeAlpha.shader");
        _skillSlashBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoSkillSlash.shader");
        _shockwaveBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoShockwave.shader");
        _bossAoEDecalBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoBossAoEDecal.shader");
        _groundCrackBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoGroundCrackDecal.shader");

        _crescentSlashMesh = LoadFirstMeshFromModelGuid(Jws2SlashArcMeshGuid) ?? CreateCrescentSlashMesh();
        _shockwaveRingMesh = LoadFirstMeshFromModelGuid(Jws2ShockwaveMeshGuid) ?? CreateHorizontalQuadMesh();
        _verticalQuadMesh = CreateVerticalQuadMesh();
        _horizontalQuadMesh = CreateHorizontalQuadMesh();
        _stretchQuadMesh = CreateStretchQuadMesh();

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
        if (recipe.Layers.Count > 0)
        {
            for (int i = 0; i < recipe.Layers.Count; i++)
            {
                float end = recipe.Layers[i].Delay + recipe.Layers[i].Life;
                if (end > maxEnd) maxEnd = end;
            }
            return maxEnd;
        }
        for (int i = 0; i < recipe.MeshTracks.Count; i++)
        {
            float end = recipe.MeshTracks[i].Delay + recipe.MeshTracks[i].Duration;
            if (end > maxEnd) maxEnd = end;
        }
        return maxEnd;
    }

    /// <summary>Executes all authentic jws2 multi-layer VFX elements for (heroName, skillSlot).</summary>
    public SanguoVfxFeedback PlayHeroSkillRecipe(string heroName, string skillSlot, Float3 origin, Float3 forward, float groundY)
    {
        if (!_recipes.TryGetValue(RecipeKey(heroName, skillSlot), out SanguoHeroSkillVfxRecipe? recipe))
        {
            SpawnSkillShockwave(new Float3(origin.X, groundY + 0.08f, origin.Z),
                isMusou: string.Equals(skillSlot, "Musou", StringComparison.OrdinalIgnoreCase), heroName: heroName);
            return default;
        }

        float fwdLenSq = forward.X * forward.X + forward.Z * forward.Z;
        Float3 fwdUnit = fwdLenSq > 1e-6f
            ? new Float3(forward.X / MathF.Sqrt(fwdLenSq), 0f, forward.Z / MathF.Sqrt(fwdLenSq))
            : new Float3(0f, 0f, -1f);
        float baseYawRad = MathF.Atan2(fwdUnit.X, fwdUnit.Z);
        float baseYawDeg = baseYawRad * (180f / MathF.PI);

        if (recipe.Layers.Count > 0)
        {
            Color heroHead = ArrayToColor(recipe.HeadColor, new Color(1f, 0.85f, 0.35f, 1f));
            for (int i = 0; i < recipe.Layers.Count; i++)
                SpawnRecipeLayer(recipe.Layers[i], heroHead, origin, groundY, baseYawDeg, baseYawRad);
        }
        else
        {
            Color head = ArrayToColor(recipe.HeadColor, new Color(1f, 0.85f, 0.35f, 1f));
            for (int i = 0; i < recipe.MeshTracks.Count; i++)
            {
                SanguoVfxMeshTrack tr = recipe.MeshTracks[i];
                Mesh? mesh = GetCachedMesh(tr.MeshGuid) ?? (tr.IsSlash ? _crescentSlashMesh : _shockwaveRingMesh);
                Texture2D? tex = GetCachedTexture(tr.TexGuid) ?? (tr.IsSlash ? _slashPrimaryTex : _shockwaveTex);
                if (mesh == null || tex == null) continue;
                SpawnPooledLayer(
                    mesh, tex, null, null, null,
                    isAlpha: false, useLumaAlpha: false,
                    tilingOffset: new Float4(1f, 1f, 0f, 0f),
                    tint: new Float4(head.R, head.G, head.B, 0.9f),
                    intensity: 1.05f, uSpeed: 0.4f, vSpeed: 0f,
                    sheetX: 1, sheetY: 1,
                    worldPos: new Float3(origin.X, groundY + tr.YOffset, origin.Z),
                    velocity: tr.IsProjectile ? fwdUnit * tr.ProjectileSpeed : Float3.Zero,
                    baseScale: new Float3(tr.StartScale, tr.StartScale, tr.StartScale),
                    baseEuler: new Float3(tr.PitchDeg, baseYawDeg + tr.YawDeg, tr.RollDeg),
                    delay: tr.Delay, duration: tr.Duration,
                    sizeCurve: (1f, (tr.EndScale / MathF.Max(0.1f, tr.StartScale)) * 0.7f, tr.EndScale / MathF.Max(0.1f, tr.StartScale)),
                    alphaCurve: (1f, 0.9f, 0f),
                    isBillboard: false, isVerticalBillboard: false, isHorizontal: !tr.IsSlash, isStretch: false);
            }
        }

        if (recipe.SpawnGroundCrack && _scene != null)
            SpawnGroundCrack(_scene, new Float3(origin.X, groundY + 0.04f, origin.Z), recipe.GroundCrackRadius, recipe.GroundCrackLifetime);

        if (recipe.ParticleBurstCount > 0 && _hitSparks != null)
        {
            _hitSparks.Transform.Position = new Float3(origin.X, groundY + 1.0f, origin.Z);
            _hitSparks.Emit(recipe.ParticleBurstCount);
        }

        if (string.Equals(skillSlot, "Musou", StringComparison.OrdinalIgnoreCase))
            TriggerMusouScreenEffect(0.32f);

        return recipe.Feedback;
    }

    private void SpawnRecipeLayer(SanguoVfxLayer layer, Color heroHead, Float3 origin, float groundY, float baseYawDeg, float baseYawRad)
    {
        Texture2D? mainTex = GetCachedTexture(layer.MainTexGuid);
        if (mainTex == null) return;
        Texture2D? maskTex = GetCachedTexture(layer.MaskTexGuid);
        Texture2D? noiseTex = GetCachedTexture(layer.NoiseTexGuid);
        Texture2D? detailTex = GetCachedTexture(layer.DetailTexGuid);

        bool isMesh = string.Equals(layer.Kind, "Mesh", StringComparison.OrdinalIgnoreCase)
            || string.Equals(layer.Kind, "SkinnedMesh", StringComparison.OrdinalIgnoreCase);
        bool isSkinned = string.Equals(layer.Kind, "SkinnedMesh", StringComparison.OrdinalIgnoreCase);
        bool isHorizontal = string.Equals(layer.Kind, "HorizontalBillboard", StringComparison.OrdinalIgnoreCase);
        bool isStretch = string.Equals(layer.Kind, "Stretch", StringComparison.OrdinalIgnoreCase);
        bool isVerticalBillboard = string.Equals(layer.Kind, "VerticalBillboard", StringComparison.OrdinalIgnoreCase);
        bool isBillboard = string.Equals(layer.Kind, "Billboard", StringComparison.OrdinalIgnoreCase);
        bool isAlpha = string.Equals(layer.Blend, "Alpha", StringComparison.OrdinalIgnoreCase);

        Mesh? mesh = isMesh
            ? GetCachedMesh(layer.MeshGuid)
            : isHorizontal ? _horizontalQuadMesh
            : isStretch ? _stretchQuadMesh
            : _verticalQuadMesh;
        if (mesh == null) return;

        Float3 lp = Arr3(layer.Pos, 0f);
        // Keep SkinnedMesh dragons spiraling tightly around the hero (some Unity rigs author offsets along root bone path)
        float maxOffset = isSkinned ? 1.4f : 2.8f;
        float offsetMag = MathF.Sqrt(lp.X * lp.X + lp.Z * lp.Z);
        if (offsetMag > maxOffset)
        {
            float k = maxOffset / offsetMag;
            lp = new Float3(lp.X * k, Math.Clamp(lp.Y, -0.2f, 2.2f), lp.Z * k);
        }
        float cy = MathF.Cos(baseYawRad);
        float sy = MathF.Sin(baseYawRad);
        Float3 rotatedOffset = new(lp.X * cy + lp.Z * sy, lp.Y, -lp.X * sy + lp.Z * cy);
        float baseY = MathF.Max(groundY + 0.06f, groundY + 0.55f + lp.Y);
        if (isHorizontal) baseY = groundY + 0.08f + Math.Clamp(lp.Y * 0.25f, 0f, 0.45f);
        Float3 worldPos = new(origin.X + rotatedOffset.X, baseY, origin.Z + rotatedOffset.Z);

        Float3 sz = Arr3(layer.Size3, 1f);
        Float3 sc = Arr3(layer.Scl, 1f);
        Float3 baseScale;
        if (isSkinned)
        {
            // Dragon/Beast meshes: keep crisp ~1.0x authored hero scale
            baseScale = new Float3(
                Math.Clamp(sc.X, 0.4f, 1.8f),
                Math.Clamp(sc.Y, 0.4f, 1.8f),
                Math.Clamp(sc.Z, 0.4f, 1.8f));
        }
        else if (isMesh)
        {
            // Normalize ParticleSystem startSize3D against mesh bounding box so cm/m FBXs never explode
            AABB b = mesh.bounds;
            float maxDim = MathF.Max(0.1f, MathF.Max(b.Max.X - b.Min.X, MathF.Max(b.Max.Y - b.Min.Y, b.Max.Z - b.Min.Z)));
            float rawTarget = MathF.Max(sz.X, MathF.Max(sz.Y, sz.Z)) * MathF.Max(sc.X, MathF.Max(sc.Y, sc.Z));
            // Keep hero skill slash/ring footprints readable in TaoYuan (1.5m–8.5m diameter)
            float desiredSpan = Math.Clamp(rawTarget * 0.58f, 1.4f, 8.2f);
            float uniform = desiredSpan / maxDim;
            baseScale = new Float3(uniform, uniform, uniform);
        }
        else if (isHorizontal)
        {
            float sx = Math.Clamp(sz.X * sc.X * 0.42f, 1.2f, 9.0f);
            float sz2 = Math.Clamp(sz.Y * sc.Y * 0.42f, 1.2f, 9.0f);
            baseScale = new Float3(sx, 1f, sz2);
        }
        else if (isStretch)
        {
            float w = Math.Clamp(sz.X * sc.X * 0.28f, 0.12f, 1.8f);
            float h = Math.Clamp(MathF.Max(sz.Y, sz.Z) * sc.Y * 0.52f, 0.45f, 4.2f);
            baseScale = new Float3(w, h, w);
        }
        else
        {
            float d = Math.Clamp(MathF.Max(sz.X, sz.Y) * MathF.Max(sc.X, sc.Y) * 0.34f, 0.45f, 5.2f);
            baseScale = new Float3(d, d, d);
        }

        Float3 lr = Arr3(layer.Rot, 0f);
        Float3 r3 = Arr3(layer.Rot3, 0f);
        Float3 euler = new(lr.X + r3.X, baseYawDeg + lr.Y + r3.Y, lr.Z + r3.Z);

        Float4 color = layer.Color is { Length: >= 4 }
            ? new Float4(layer.Color[0], layer.Color[1], layer.Color[2], layer.Color[3])
            : new Float4(1f, 1f, 1f, 1f);
        // Many jws2 Knife/Distort shaders store tint in secondary properties (_Color1/_TexKnifeColor)
        // which fall back to neutral white/gray. Harmonize neutral Additive layers toward the hero's
        // authentic element palette (jade/sapphire/gold/fire-orange/crimson) so slashes & vortices pop!
        float cMax = MathF.Max(color.X, MathF.Max(color.Y, color.Z));
        float cMin = MathF.Min(color.X, MathF.Min(color.Y, color.Z));
        bool isNeutral = (cMax - cMin) < 0.22f;
        if (!isAlpha && isNeutral)
        {
            color = new Float4(
                color.X * 0.25f + heroHead.R * 0.75f,
                color.Y * 0.25f + heroHead.G * 0.75f,
                color.Z * 0.25f + heroHead.B * 0.75f,
                color.W);
        }
        // Keep dark Alpha rock/ember meshes (e.g. LvBu shitou lava stones) glowing volcanic ember-charcoal instead of #000.
        bool isRockMesh = isAlpha && layer.Src.Contains("shitou", StringComparison.OrdinalIgnoreCase);
        if (isRockMesh)
        {
            color = new Float4(
                MathF.Max(color.X, 0.72f),
                MathF.Max(color.Y, 0.24f),
                MathF.Max(color.Z, 0.14f),
                MathF.Max(color.W, 0.92f));
        }
        else if (isAlpha && cMax < 0.28f)
        {
            color = new Float4(
                MathF.Max(color.X, heroHead.R * 0.45f),
                MathF.Max(color.Y, heroHead.G * 0.45f),
                MathF.Max(color.Z, heroHead.B * 0.45f),
                color.W);
        }
        // Boost low-alpha mesh/dragon layers while preventing white blowout on center flash billboards (shan/glow).
        bool isCenterFlash = !isMesh && !isHorizontal && !isStretch
            && (layer.Src.Contains("shan", StringComparison.OrdinalIgnoreCase)
                || layer.Src.Contains("glow", StringComparison.OrdinalIgnoreCase));
        float alphaBoost = isCenterFlash ? 0.55f : (isSkinned ? 1.85f : (isAlpha ? 1.15f : 1.35f));
        color = new Float4(color.X, color.Y, color.Z, Math.Clamp(color.W * alphaBoost, 0.18f, 0.96f));
        float effIntensity = isAlpha
            ? Math.Clamp(layer.Intensity * (isRockMesh ? 1.45f : 1.15f), 0.55f, 1.65f)
            : isCenterFlash
                ? Math.Clamp(layer.Intensity * 0.65f, 0.35f, 0.95f)
                : Math.Clamp(layer.Intensity * (isSkinned ? 1.95f : 1.65f), 1.05f, 2.25f);

        Float4 tilingOffset = new(
            layer.Tiling is { Length: >= 2 } && MathF.Abs(layer.Tiling[0]) > 1e-3f ? layer.Tiling[0] : 1f,
            layer.Tiling is { Length: >= 2 } && MathF.Abs(layer.Tiling[1]) > 1e-3f ? layer.Tiling[1] : 1f,
            layer.Offset is { Length: >= 2 } ? layer.Offset[0] : 0f,
            layer.Offset is { Length: >= 2 } ? layer.Offset[1] : 0f);

        float s0 = layer.SizeCurve is { Length: >= 3 } ? Math.Clamp(layer.SizeCurve[0], 0.05f, 2.5f) : 1f;
        float sMid = layer.SizeCurve is { Length: >= 3 } ? Math.Clamp(layer.SizeCurve[1], 0.1f, 2.5f) : 1f;
        float s1 = layer.SizeCurve is { Length: >= 3 } ? Math.Clamp(layer.SizeCurve[2], 0.05f, 2.5f) : 1f;
        float a0 = layer.AlphaCurve is { Length: >= 3 } ? Math.Clamp(layer.AlphaCurve[0], 0f, 1f) : 1f;
        float aMid = layer.AlphaCurve is { Length: >= 3 } ? Math.Clamp(layer.AlphaCurve[1], 0f, 1f) : 1f;
        float a1 = layer.AlphaCurve is { Length: >= 3 } ? Math.Clamp(layer.AlphaCurve[2], 0f, 1f) : 0f;

        // Avoid spawning excessive identical particle quads; up to 3 radial burst copies per emitter
        int copies = isMesh ? 1 : isHorizontal ? 1 : Math.Clamp(layer.Burst, 1, 3);
        for (int c = 0; c < copies; c++)
        {
            Float3 vel = Float3.Zero;
            Float3 spawnPos = worldPos;
            Float3 spawnEuler = euler;
            if (copies > 1 || layer.Speed > 0.25f)
            {
                float angle = (c / (float)copies) * MathF.PI * 2f + NextRand01() * 1.1f;
                float spd = Math.Clamp(layer.Speed * 0.42f, 0.8f, 6.5f);
                vel = new Float3(MathF.Cos(angle) * spd, isStretch ? 1.2f + NextRand01() * 2.2f : 0.35f + NextRand01() * 0.9f, MathF.Sin(angle) * spd);
                spawnPos = worldPos + new Float3(MathF.Cos(angle) * 0.35f, 0f, MathF.Sin(angle) * 0.35f);
                if (isStretch)
                    spawnEuler = new Float3(0f, angle * (180f / MathF.PI), (NextRand01() - 0.5f) * 35f);
            }

            SpawnPooledLayer(
                mesh, mainTex, maskTex, noiseTex, detailTex,
                isAlpha, layer.UseLumaAlpha, tilingOffset, color, effIntensity,
                layer.USpeed, layer.VSpeed, layer.SheetX, layer.SheetY,
                spawnPos, vel, baseScale, spawnEuler,
                layer.Delay, layer.Life,
                (s0, sMid, s1), (a0, aMid, a1),
                isBillboard, isVerticalBillboard, isHorizontal, isStretch);
        }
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
            mat.SetFloat("_Intensity", 1.85f);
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
        if (!string.IsNullOrEmpty(heroName))
        {
            string slot = isMusou ? "Musou" : "Skill1";
            if (_recipes.ContainsKey(RecipeKey(heroName, slot)))
            {
                PlayHeroSkillRecipe(heroName, slot, groundPosition, new Float3(0f, 0f, -1f), groundPosition.Y);
                return;
            }
        }
        (Color head, _) = HeroTrailColors(heroName ?? string.Empty);
        if (_shockwaveRingMesh != null && _shockwaveTex != null)
        {
            SpawnPooledLayer(
                _shockwaveRingMesh, _shockwaveTex, null, null, null,
                isAlpha: false, useLumaAlpha: false,
                tilingOffset: new Float4(1f, 1f, 0f, 0f),
                tint: new Float4(head.R, head.G, head.B, 0.85f),
                intensity: 0.9f, uSpeed: 0f, vSpeed: 0f, sheetX: 1, sheetY: 1,
                worldPos: groundPosition + new Float3(0f, 0.12f, 0f),
                velocity: Float3.Zero,
                baseScale: new Float3(isMusou ? 3.8f : 2.2f, 1f, isMusou ? 3.8f : 2.2f),
                baseEuler: Float3.Zero,
                delay: 0f, duration: isMusou ? 0.42f : 0.30f,
                sizeCurve: (0.45f, 0.95f, 1.35f), alphaCurve: (0.9f, 0.65f, 0f),
                isBillboard: false, isVerticalBillboard: false, isHorizontal: true, isStretch: false);
        }
        if (isMusou)
            TriggerMusouScreenEffect(0.32f);
    }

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
            Go = go, Projector = projector, Material = mat,
            Elapsed = 0f, Duration = MathF.Max(0.15f, telegraphDuration), IsTelegraph = true,
        });
        return projector;
    }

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
        mat.SetFloat("_GlowIntensity", 1.65f);
        projector.Material = new AssetRef<Material>(mat);

        _activeDecals.Add(new ActiveDecal
        {
            Go = go, Projector = projector, Material = mat,
            Elapsed = 0f, Duration = MathF.Max(0.5f, lifetime), IsTelegraph = false,
        });
        return projector;
    }

    public void TriggerMusouScreenEffect(float duration = 0.45f)
    {
        _musouFlashDuration = MathF.Max(0.1f, duration);
        _musouFlashTimer = _musouFlashDuration;
    }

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
        Float3? camPos = BillboardCameraOverride;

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
                entry.Material.SetFloat("_GlowIntensity", 1.65f * (1f - t * 0.7f));
            }

            if (entry.Elapsed >= entry.Duration)
            {
                entry.Go.Dispose();
                _activeDecals.RemoveAt(i);
            }
        }

        for (int i = _activeLayers.Count - 1; i >= 0; i--)
        {
            ActiveLayerVfx fx = _activeLayers[i];
            fx.Elapsed += dt;
            if (fx.Elapsed < fx.Delay)
            {
                fx.Go.Enabled = false;
                continue;
            }
            fx.Go.Enabled = true;

            float localElapsed = fx.Elapsed - fx.Delay;
            float t = Math.Clamp(localElapsed / fx.Duration, 0f, 1f);

            // Sample 3-point curve cleanly (0 -> 0.45 -> 1.0)
            float sizeMul = EvalCurve3(fx.SizeC0, fx.SizeCMid, fx.SizeC1, t);
            float alphaMul = EvalCurve3(fx.AlphaC0, fx.AlphaCMid, fx.AlphaC1, t);

            Float3 pos = fx.BasePos + fx.Velocity * localElapsed;
            fx.Go.Transform.Position = pos;
            fx.Go.Transform.LocalScale = new Float3(
                fx.BaseScale.X * sizeMul,
                fx.IsHorizontal ? 1f : fx.BaseScale.Y * sizeMul,
                fx.BaseScale.Z * sizeMul);

            if (fx.IsBillboard && camPos.HasValue)
            {
                Float3 toCam = camPos.Value - pos;
                if (Float3.LengthSquared(toCam) > 1e-4f)
                    fx.Go.Transform.LookAt(pos - toCam, Float3.UnitY);
            }
            else if (fx.IsVerticalBillboard && camPos.HasValue)
            {
                Float3 toCam = camPos.Value - pos;
                toCam.Y = 0f;
                if (Float3.LengthSquared(toCam) > 1e-4f)
                    fx.Go.Transform.LookAt(pos - toCam, Float3.UnitY);
            }
            else if (fx.IsHorizontal)
            {
                fx.Go.Transform.LocalEulerAngles = new Float3(0f, fx.BaseEuler.Y + fx.StretchSpinDeg * localElapsed, 0f);
            }
            else
            {
                fx.Go.Transform.LocalEulerAngles = fx.BaseEuler;
            }

            Material mat = fx.IsAlpha ? fx.AlphaMaterial : fx.AddMaterial;
            mat.SetFloat("_Alpha", fx.BaseAlpha * alphaMul);
            mat.SetFloat("_Intensity", fx.BaseIntensity * (fx.IsAlpha ? 1f : Math.Clamp(alphaMul + 0.15f, 0f, 1f)));
            int totalFrames = fx.SheetX * fx.SheetY;
            if (totalFrames > 1)
            {
                int frame = Math.Min(totalFrames - 1, (int)(t * totalFrames));
                mat.SetVector("_SheetParams", new Float4(fx.SheetX, fx.SheetY, frame, 1f));
            }

            if (localElapsed >= fx.Duration)
            {
                fx.Go.Enabled = false;
                _layerPool.Push(fx);
                _activeLayers.RemoveAt(i);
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
                _radialBlur.Strength = weight * 0.04f;
            }
            if (_screenFade != null)
            {
                _screenFade.Active = weight > 0.01f;
                _screenFade.OverrideDarkness = true;
                _screenFade.Darkness = weight * 0.06f;
            }
        }
    }

    public void ClearAll()
    {
        for (int i = 0; i < _activeDecals.Count; i++)
            _activeDecals[i].Go.Dispose();
        _activeDecals.Clear();
        for (int i = 0; i < _activeLayers.Count; i++)
        {
            _activeLayers[i].Go.Dispose();
            _activeLayers[i].AddMaterial.Dispose();
            _activeLayers[i].AlphaMaterial.Dispose();
        }
        _activeLayers.Clear();
        while (_layerPool.Count > 0)
        {
            ActiveLayerVfx pooled = _layerPool.Pop();
            pooled.Go.Dispose();
            pooled.AddMaterial.Dispose();
            pooled.AlphaMaterial.Dispose();
        }
        _weaponTrails.Clear();
        _managedParticles.Clear();
        _recipes.Clear();
        _meshCache.Clear();
        _textureCache.Clear();
    }

    private void SpawnPooledLayer(
        Mesh mesh, Texture2D mainTex, Texture2D? maskTex, Texture2D? noiseTex, Texture2D? detailTex,
        bool isAlpha, bool useLumaAlpha, Float4 tilingOffset, Float4 tint, float intensity,
        float uSpeed, float vSpeed, int sheetX, int sheetY,
        Float3 worldPos, Float3 velocity, Float3 baseScale, Float3 baseEuler,
        float delay, float duration,
        (float c0, float cMid, float c1) sizeCurve,
        (float c0, float cMid, float c1) alphaCurve,
        bool isBillboard, bool isVerticalBillboard, bool isHorizontal, bool isStretch)
    {
        if (_scene == null || _vfxAddBaseMat == null || _vfxAlphaBaseMat == null) return;

        ActiveLayerVfx fx;
        if (_layerPool.Count > 0)
        {
            fx = _layerPool.Pop();
        }
        else
        {
            var go = new GameObject("Vfx_Layer");
            _scene.Add(go);
            var mr = go.AddComponent<MeshRenderer>();
            mr.ShadowCastingMode = ShadowCastingMode.Off;
            mr.ReceiveShadows = false;
            fx = new ActiveLayerVfx
            {
                Go = go,
                Renderer = mr,
                AddMaterial = new Material(_vfxAddBaseMat.Shader),
                AlphaMaterial = new Material(_vfxAlphaBaseMat.Shader),
            };
        }

        fx.Renderer.Mesh = new AssetRef<Mesh>(mesh);
        Material activeMat = isAlpha ? fx.AlphaMaterial : fx.AddMaterial;
        activeMat.SetTexture("_MainTex", mainTex);
        if (maskTex != null)
        {
            activeMat.SetTexture("_MaskTex", maskTex);
            activeMat.SetFloat("_UseMask", 1f);
        }
        else
        {
            activeMat.SetFloat("_UseMask", 0f);
        }
        if (noiseTex != null)
        {
            activeMat.SetTexture("_NoiseTex", noiseTex);
            activeMat.SetFloat("_DistortStrength", 0.08f);
        }
        else
        {
            activeMat.SetFloat("_DistortStrength", 0f);
        }
        if (detailTex != null)
        {
            activeMat.SetTexture("_DetailTex", detailTex);
            activeMat.SetFloat("_UseDetail", 1f);
        }
        else
        {
            activeMat.SetFloat("_UseDetail", 0f);
        }
        activeMat.SetVector("_TintColor", new Float4(tint.X, tint.Y, tint.Z, 1f));
        activeMat.SetVector("_TilingOffset", tilingOffset);
        activeMat.SetFloat("_Intensity", intensity);
        activeMat.SetFloat("_Alpha", tint.W * alphaCurve.c0);
        activeMat.SetFloat("_U_Speed", uSpeed);
        activeMat.SetFloat("_V_Speed", vSpeed);
        int sx = Math.Max(1, sheetX);
        int sy = Math.Max(1, sheetY);
        activeMat.SetVector("_SheetParams", new Float4(sx, sy, 0f, sx * sy > 1 ? 1f : 0f));
        if (isAlpha)
            activeMat.SetFloat("_UseLumaAlpha", useLumaAlpha ? 1f : 0f);
        fx.Renderer.Material = new AssetRef<Material>(activeMat);

        fx.BasePos = worldPos;
        fx.Velocity = velocity;
        fx.BaseScale = baseScale;
        fx.BaseEuler = baseEuler;
        fx.SizeC0 = sizeCurve.c0;
        fx.SizeCMid = sizeCurve.cMid;
        fx.SizeC1 = sizeCurve.c1;
        fx.AlphaC0 = alphaCurve.c0;
        fx.AlphaCMid = alphaCurve.cMid;
        fx.AlphaC1 = alphaCurve.c1;
        fx.BaseAlpha = Math.Clamp(tint.W, 0.05f, 1f);
        fx.BaseIntensity = intensity;
        fx.SheetX = sx;
        fx.SheetY = sy;
        fx.IsAlpha = isAlpha;
        fx.IsBillboard = isBillboard;
        fx.IsVerticalBillboard = isVerticalBillboard;
        fx.IsHorizontal = isHorizontal;
        fx.IsStretch = isStretch;
        fx.StretchSpinDeg = isHorizontal ? 35f : 0f;
        fx.Delay = MathF.Max(0f, delay);
        fx.Duration = MathF.Max(0.12f, duration);
        fx.Elapsed = 0f;

        fx.Go.Transform.Position = worldPos;
        fx.Go.Transform.LocalScale = new Float3(baseScale.X * sizeCurve.c0, isHorizontal ? 1f : baseScale.Y * sizeCurve.c0, baseScale.Z * sizeCurve.c0);
        fx.Go.Transform.LocalEulerAngles = baseEuler;
        fx.Go.Enabled = fx.Delay <= 0f;
        _activeLayers.Add(fx);
    }

    private static float EvalCurve3(float c0, float cMid, float c1, float t)
    {
        if (t <= 0.45f)
        {
            float u = t / 0.45f;
            return c0 + (cMid - c0) * u;
        }
        float v = (t - 0.45f) / 0.55f;
        return cMid + (c1 - cMid) * v;
    }

    private float NextRand01()
    {
        _rngState ^= _rngState << 13;
        _rngState ^= _rngState >> 17;
        _rngState ^= _rngState << 5;
        return (_rngState & 0xFFFFFFu) / (float)0x1000000u;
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

    private static Float3 Arr3(float[]? arr, float def)
        => arr is { Length: >= 3 } ? new Float3(arr[0], arr[1], arr[2]) : new Float3(def, def, def);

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
            indices[idx++] = a; indices[idx++] = a + 2; indices[idx++] = a + 1;
            indices[idx++] = a + 1; indices[idx++] = a + 2; indices[idx++] = a + 3;
        }
        var m = new Mesh { Name = "SanguoCrescentSlashMesh", Vertices = verts, UV = uvs, Normals = norms, Indices = indices };
        m.RecalculateBounds();
        return m;
    }

    private static Mesh CreateHorizontalQuadMesh()
    {
        var m = new Mesh
        {
            Name = "SanguoHorizontalQuad",
            Vertices = [new(-1f, 0f, -1f), new(1f, 0f, -1f), new(1f, 0f, 1f), new(-1f, 0f, 1f)],
            UV = [new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f)],
            Normals = [Float3.UnitY, Float3.UnitY, Float3.UnitY, Float3.UnitY],
            Indices = [0, 2, 1, 0, 3, 2],
        };
        m.RecalculateBounds();
        return m;
    }

    private static Mesh CreateVerticalQuadMesh()
    {
        var m = new Mesh
        {
            Name = "SanguoVerticalQuad",
            Vertices = [new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(0.5f, 0.5f, 0f), new(-0.5f, 0.5f, 0f)],
            UV = [new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f)],
            Normals = [Float3.UnitZ, Float3.UnitZ, Float3.UnitZ, Float3.UnitZ],
            Indices = [0, 2, 1, 0, 3, 2],
        };
        m.RecalculateBounds();
        return m;
    }

    private static Mesh CreateStretchQuadMesh()
    {
        var m = new Mesh
        {
            Name = "SanguoStretchQuad",
            Vertices = [new(-0.5f, 0f, 0f), new(0.5f, 0f, 0f), new(0.5f, 1f, 0f), new(-0.5f, 1f, 0f)],
            UV = [new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f)],
            Normals = [Float3.UnitZ, Float3.UnitZ, Float3.UnitZ, Float3.UnitZ],
            Indices = [0, 2, 1, 0, 3, 2],
        };
        m.RecalculateBounds();
        return m;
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
            if (meshRef.Res != null) return meshRef.Res;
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
                        if (mr.Mesh.Res != null) return mr.Mesh.Res;
                    }
                    SkinnedMeshRenderer? smr = temp.GetComponentInChildren<SkinnedMeshRenderer>(includeInactive: true);
                    if (smr != null)
                    {
                        if (smr.SharedMesh.AssetID != Guid.Empty) smr.SharedMesh.EnsureLoaded();
                        if (smr.SharedMesh.Res != null) return smr.SharedMesh.Res;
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
        catch { return null; }
    }

    private static Material? TryCreateMaterialFromShader(string relPath)
    {
        string? fullPath = ResolveAssetPath(relPath);
        if (fullPath == null || !File.Exists(fullPath)) return null;
        try
        {
            Shader shader = Shader.LoadFromFile(fullPath);
            return new Material(shader);
        }
        catch { return null; }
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
        "GuanYu" => (new Color(0.14f, 0.92f, 0.44f, 1f), new Color(0.05f, 0.42f, 0.25f, 0f)),
        "ZhaoYun" => (new Color(0.22f, 0.56f, 1.0f, 1f), new Color(0.08f, 0.20f, 0.85f, 0f)),
        "LiuBei" => (new Color(1.0f, 0.78f, 0.22f, 1f), new Color(0.65f, 0.32f, 0.05f, 0f)),
        "ZhangFei" => (new Color(1.0f, 0.34f, 0.08f, 1f), new Color(0.38f, 0.04f, 0.02f, 0f)),
        "Hero_LvBu" or "LvBu" => (new Color(0.92f, 0.16f, 0.12f, 1f), new Color(0.18f, 0.02f, 0.02f, 0f)),
        _ => (new Color(1.0f, 0.82f, 0.35f, 1f), new Color(0.90f, 0.35f, 0.10f, 0f)),
    };
}
