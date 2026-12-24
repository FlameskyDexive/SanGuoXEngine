using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using SanGuoXEngine.Characters;

using XEngine.Runtime;
using RuntimeAnimationCurve = XEngine.Runtime.AnimationCurve;
using RuntimeGradient = XEngine.Runtime.Gradient;
using RuntimeGradientColorKey = XEngine.Runtime.GradientColorKey;
using RuntimeGradientAlphaKey = XEngine.Runtime.GradientAlphaKey;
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

/// <summary>Compat summary of a jws2 VFX layer (kept populated for v2/v3 contract tests).</summary>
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

/// <summary>Full-fidelity jws2 shader material parameters exported from Unity.</summary>
public sealed class SanguoVfxMaterialSpec
{
    [JsonPropertyName("shaderKind")] public string ShaderKind { get; set; } = "Add";
    [JsonPropertyName("blend")] public string Blend { get; set; } = "Add";
    [JsonPropertyName("cull")] public int Cull { get; set; }
    [JsonPropertyName("mainTexGuid")] public string MainTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("mainST")] public float[] MainST { get; set; } = [1f, 1f, 0f, 0f];
    [JsonPropertyName("detTexGuid")] public string DetTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("detST")] public float[] DetST { get; set; } = [1f, 1f, 0f, 0f];
    [JsonPropertyName("maskTexGuid")] public string MaskTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("maskST")] public float[] MaskST { get; set; } = [1f, 1f, 0f, 0f];
    [JsonPropertyName("noiseTexGuid")] public string NoiseTexGuid { get; set; } = string.Empty;
    [JsonPropertyName("noiseST")] public float[] NoiseST { get; set; } = [1f, 1f, 0f, 0f];
    [JsonPropertyName("color")] public float[] Color { get; set; } = [1f, 1f, 1f, 1f];
    [JsonPropertyName("color2")] public float[] Color2 { get; set; } = [0.5f, 0.5f, 0.5f, 1f];
    [JsonPropertyName("color3")] public float[] Color3 { get; set; } = [1f, 1f, 1f, 1f];
    [JsonPropertyName("edgeColor")] public float[] EdgeColor { get; set; } = [1f, 1f, 1f, 1f];
    [JsonPropertyName("glow")] public float Glow { get; set; } = 1f;
    [JsonPropertyName("alpha")] public float Alpha { get; set; } = 1f;
    [JsonPropertyName("uMain")] public float UMain { get; set; }
    [JsonPropertyName("vMain")] public float VMain { get; set; }
    [JsonPropertyName("rotMain")] public float RotMain { get; set; }
    [JsonPropertyName("uDet")] public float UDet { get; set; }
    [JsonPropertyName("vDet")] public float VDet { get; set; }
    [JsonPropertyName("rotDet")] public float RotDet { get; set; }
    [JsonPropertyName("uNoise")] public float UNoise { get; set; }
    [JsonPropertyName("vNoise")] public float VNoise { get; set; }
    [JsonPropertyName("noiseStrength")] public float NoiseStrength { get; set; }
    [JsonPropertyName("dissolve")] public float Dissolve { get; set; }
    [JsonPropertyName("edgeLight")] public float EdgeLight { get; set; } = 0.05f;
    [JsonPropertyName("rOrA")] public float ROrA { get; set; }
    [JsonPropertyName("isOneColor")] public float IsOneColor { get; set; }
    [JsonPropertyName("customUV")] public float CustomUV { get; set; }
    [JsonPropertyName("customDissolve")] public float CustomDissolve { get; set; }
    [JsonPropertyName("addToggle")] public float AddToggle { get; set; }
    [JsonPropertyName("fresnel")] public float Fresnel { get; set; } = 2f;
    [JsonPropertyName("desaturate")] public float Desaturate { get; set; } = 0.5f;
    [JsonPropertyName("tile")] public float Tile { get; set; } = 1f;
}

/// <summary>Unity Shuriken emission burst entry.</summary>
public sealed class SanguoVfxBurstSpec
{
    [JsonPropertyName("time")] public float Time { get; set; }
    [JsonPropertyName("minCount")] public int MinCount { get; set; } = 1;
    [JsonPropertyName("maxCount")] public int MaxCount { get; set; } = 1;
    [JsonPropertyName("cycles")] public int Cycles { get; set; } = 1;
    [JsonPropertyName("interval")] public float Interval { get; set; }
}

/// <summary>
/// Full-fidelity Unity Shuriken ParticleSystem or SkinnedMesh (3D Dragon) emitter specification
/// exported directly from jws2 <c>PsEffect/Projects/1_Instance/*.prefab</c>.
/// </summary>
public sealed class SanguoVfxEmitter
{
    [JsonPropertyName("src")] public string Src { get; set; } = string.Empty;
    [JsonPropertyName("type")] public string Type { get; set; } = "ParticleSystem";
    [JsonPropertyName("renderMode")] public string RenderMode { get; set; } = "Billboard";
    [JsonPropertyName("alignment")] public string Alignment { get; set; } = "View";
    [JsonPropertyName("lengthScale")] public float LengthScale { get; set; } = 1f;
    [JsonPropertyName("velocityScale")] public float VelocityScale { get; set; }
    [JsonPropertyName("sortingFudge")] public float SortingFudge { get; set; }
    [JsonPropertyName("meshGuid")] public string MeshGuid { get; set; } = string.Empty;
    [JsonPropertyName("meshMaxDim")] public float MeshMaxDim { get; set; } = 1f;
    [JsonPropertyName("material")] public SanguoVfxMaterialSpec Material { get; set; } = new();
    [JsonPropertyName("pos")] public float[] Pos { get; set; } = [0f, 0f, 0f];
    [JsonPropertyName("rot")] public float[] Rot { get; set; } = [0f, 0f, 0f];
    [JsonPropertyName("scl")] public float[] Scl { get; set; } = [1f, 1f, 1f];
    [JsonPropertyName("duration")] public float Duration { get; set; } = 1f;
    [JsonPropertyName("looping")] public bool Looping { get; set; }
    [JsonPropertyName("simSpace")] public string SimSpace { get; set; } = "Local";
    [JsonPropertyName("maxParticles")] public int MaxParticles { get; set; } = 64;
    [JsonPropertyName("startDelay")] public float StartDelay { get; set; }
    [JsonPropertyName("startLifetime")] public float[] StartLifetime { get; set; } = [0.5f, 0.5f];
    [JsonPropertyName("startSpeed")] public float[] StartSpeed { get; set; } = [0f, 0f];
    [JsonPropertyName("startSize3D")] public bool StartSize3D { get; set; }
    [JsonPropertyName("startSizeX")] public float[] StartSizeX { get; set; } = [1f, 1f];
    [JsonPropertyName("startSizeY")] public float[] StartSizeY { get; set; } = [1f, 1f];
    [JsonPropertyName("startSizeZ")] public float[] StartSizeZ { get; set; } = [1f, 1f];
    [JsonPropertyName("startRot3D")] public bool StartRot3D { get; set; }
    [JsonPropertyName("startRotX")] public float[] StartRotX { get; set; } = [0f, 0f];
    [JsonPropertyName("startRotY")] public float[] StartRotY { get; set; } = [0f, 0f];
    [JsonPropertyName("startRotZ")] public float[] StartRotZ { get; set; } = [0f, 0f];
    [JsonPropertyName("startColorMin")] public float[] StartColorMin { get; set; } = [1f, 1f, 1f, 1f];
    [JsonPropertyName("startColorMax")] public float[] StartColorMax { get; set; } = [1f, 1f, 1f, 1f];
    [JsonPropertyName("startColorTwo")] public bool StartColorTwo { get; set; }
    [JsonPropertyName("gravity")] public float Gravity { get; set; }
    [JsonPropertyName("rateOverTime")] public float RateOverTime { get; set; }
    [JsonPropertyName("bursts")] public List<SanguoVfxBurstSpec> Bursts { get; set; } = [];
    [JsonPropertyName("shapeEnabled")] public bool ShapeEnabled { get; set; }
    [JsonPropertyName("shapeType")] public string ShapeType { get; set; } = "Cone";
    [JsonPropertyName("shapeRadius")] public float ShapeRadius { get; set; } = 0.5f;
    [JsonPropertyName("shapeRadiusThickness")] public float ShapeRadiusThickness { get; set; } = 1f;
    [JsonPropertyName("shapeAngle")] public float ShapeAngle { get; set; } = 25f;
    [JsonPropertyName("shapeArc")] public float ShapeArc { get; set; } = 360f;
    [JsonPropertyName("shapeBox")] public float[] ShapeBox { get; set; } = [1f, 1f, 1f];
    [JsonPropertyName("shapePos")] public float[] ShapePos { get; set; } = [0f, 0f, 0f];
    [JsonPropertyName("shapeRot")] public float[] ShapeRot { get; set; } = [0f, 0f, 0f];
    [JsonPropertyName("colEnabled")] public bool ColEnabled { get; set; }
    [JsonPropertyName("colGradient")] public List<float[]> ColGradient { get; set; } = [];
    [JsonPropertyName("solEnabled")] public bool SolEnabled { get; set; }
    [JsonPropertyName("solSeparate")] public bool SolSeparate { get; set; }
    [JsonPropertyName("solX")] public float[] SolX { get; set; } = [];
    [JsonPropertyName("solY")] public float[] SolY { get; set; } = [];
    [JsonPropertyName("solZ")] public float[] SolZ { get; set; } = [];
    [JsonPropertyName("rolEnabled")] public bool RolEnabled { get; set; }
    [JsonPropertyName("rolSeparate")] public bool RolSeparate { get; set; }
    [JsonPropertyName("rolX")] public float[] RolX { get; set; } = [0f, 0f];
    [JsonPropertyName("rolY")] public float[] RolY { get; set; } = [0f, 0f];
    [JsonPropertyName("rolZ")] public float[] RolZ { get; set; } = [0f, 0f];
    [JsonPropertyName("volEnabled")] public bool VolEnabled { get; set; }
    [JsonPropertyName("volSpace")] public string VolSpace { get; set; } = "Local";
    [JsonPropertyName("volX")] public float[] VolX { get; set; } = [0f, 0f];
    [JsonPropertyName("volY")] public float[] VolY { get; set; } = [0f, 0f];
    [JsonPropertyName("volZ")] public float[] VolZ { get; set; } = [0f, 0f];
    [JsonPropertyName("lvolEnabled")] public bool LvolEnabled { get; set; }
    [JsonPropertyName("lvolLimit")] public float LvolLimit { get; set; }
    [JsonPropertyName("lvolDampen")] public float LvolDampen { get; set; }
    [JsonPropertyName("noiseEnabled")] public bool NoiseEnabled { get; set; }
    [JsonPropertyName("noiseStrength")] public float NoiseStrength { get; set; }
    [JsonPropertyName("noiseFreq")] public float NoiseFreq { get; set; } = 0.5f;
    [JsonPropertyName("tsEnabled")] public bool TsEnabled { get; set; }
    [JsonPropertyName("tsX")] public int TsX { get; set; } = 1;
    [JsonPropertyName("tsY")] public int TsY { get; set; } = 1;
    [JsonPropertyName("tsCycles")] public int TsCycles { get; set; } = 1;
    [JsonPropertyName("cdEnabled")] public bool CdEnabled { get; set; }
    [JsonPropertyName("cd1X")] public float[] Cd1X { get; set; } = [];
    [JsonPropertyName("cd1Y")] public float[] Cd1Y { get; set; } = [];
    [JsonPropertyName("cd2X")] public float[] Cd2X { get; set; } = [];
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
    [JsonPropertyName("emitters")] public List<SanguoVfxEmitter> Emitters { get; set; } = [];
}

internal sealed class SanguoHeroSkillVfxManifest
{
    [JsonPropertyName("version")] public int Version { get; set; }
    [JsonPropertyName("recipes")] public List<SanguoHeroSkillVfxRecipe> Recipes { get; set; } = [];
}

/// <summary>
/// Commercial ARPG combat VFX director (v3 Full Unity Shuriken GPU-Instanced Particle Parity):
/// executes authentic multi-emitter jws2 <c>PsEffect</c> recipes using real pooled GPU-instanced
/// <see cref="ParticleSystemComponent"/> emitters (full burst counts, rate over time, 3D shapes,
/// color/size/rotation/velocity/noise/flipbook/custom-data curves) and faithful jws2 shaders
/// (<c>SanguoJwsKnife</c>, <c>SanguoJwsAdd</c>, <c>SanguoJwsDistortAdd</c>, <c>SanguoJwsAlpha</c>,
/// <c>SanguoJwsDragon</c>), plus weapon trails, Boss AoE telegraphs, ground cracks, and HitStop.
/// </summary>
public sealed class SanguoCombatVfxDirector : MonoBehaviour
{
    private sealed class ActiveParticleEmitter
    {
        public GameObject Go = null!;
        public ParticleSystemComponent Ps = null!;
        public float Elapsed;
        public float MaxDuration;
    }

    private sealed class ActiveDragonMesh
    {
        public GameObject Go = null!;
        public MeshRenderer Renderer = null!;
        public Material? Material;
        public MaterialPropertyBlock Mpb = new();
        public Float3 BasePos;
        public Float3 BaseScale;
        public Quaternion BaseRot;
        public Float4 CoilParams;
        public Float4 SpineInfo;
        public float OrbitSpeed;
        public float Elapsed;
        public float Duration;
        public float BaseAlpha;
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
    private readonly Dictionary<string, Material?> _emitterMaterialCache = new(StringComparer.Ordinal);
    private readonly List<ActiveDecal> _activeDecals = new(16);
    private readonly List<ActiveParticleEmitter> _activeParticles = new(96);
    private readonly Stack<ActiveParticleEmitter> _particlePool = new(96);
    private readonly List<ActiveDragonMesh> _activeDragons = new(16);
    private readonly Stack<ActiveDragonMesh> _dragonPool = new(16);
    private readonly List<ParticleSystemComponent> _managedParticles = new(4);

    public int RecipeCount => _recipes.Count;
    public int PooledMeshVfxCount => _particlePool.Count + _dragonPool.Count;
    public int ActiveMeshVfxCount => _activeParticles.Count + _activeDragons.Count;

    /// <summary>Optional camera world position override (used by preview/capture harnesses).</summary>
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
    private Shader? _jwsKnifeShader;
    private Shader? _jwsAddShader;
    private Shader? _jwsDistortAddShader;
    private Shader? _jwsAlphaShader;
    private Shader? _jwsDragonShader;
    private Material? _bossAoEDecalBaseMat;
    private Material? _groundCrackBaseMat;

    private static readonly Guid Jws2ShockwaveTexGuid = new("f5f2c64d-dc11-525b-9be9-48c6b611c2c5");
    private Texture2D? _shockwaveTex;

    private float _musouFlashTimer;
    private float _musouFlashDuration;
    private RadialBlurVolumeComponent? _radialBlur;
    private ScreenFadeVolumeComponent? _screenFade;
    private uint _seedCounter = 1001u;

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
        _jwsKnifeShader = TryLoadShader("Assets/Shaders/SanguoJwsKnife.shader");
        _jwsAddShader = TryLoadShader("Assets/Shaders/SanguoJwsAdd.shader");
        _jwsDistortAddShader = TryLoadShader("Assets/Shaders/SanguoJwsDistortAdd.shader");
        _jwsAlphaShader = TryLoadShader("Assets/Shaders/SanguoJwsAlpha.shader");
        _jwsDragonShader = TryLoadShader("Assets/Shaders/SanguoJwsDragon.shader");
        _bossAoEDecalBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoBossAoEDecal.shader");
        _groundCrackBaseMat = TryCreateMaterialFromShader("Assets/Shaders/SanguoGroundCrackDecal.shader");
        _shockwaveTex = LoadTextureByGuid(Jws2ShockwaveTexGuid);

        _hitSparks = CreateParticlePool(scene, "CombatVfx_HitSparks", "Assets/Shaders/SanguoHitSpark.shader",
            ParticleRenderMode.Billboard, maxParticles: 160, startSize: 0.16f, startLifetime: 0.24f, startSpeed: 10.5f);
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
        float maxEnd = 0.35f;
        if (recipe.Emitters.Count > 0)
        {
            for (int i = 0; i < recipe.Emitters.Count; i++)
            {
                SanguoVfxEmitter e = recipe.Emitters[i];
                float life = e.StartLifetime is { Length: >= 2 } ? e.StartLifetime[1] : 0.6f;
                float end = e.StartDelay + MathF.Min(e.Duration, 1.4f) + MathF.Min(life, 1.5f);
                if (end > maxEnd) maxEnd = end;
            }
            return Math.Clamp(maxEnd, 0.35f, 3.0f);
        }
        for (int i = 0; i < recipe.Layers.Count; i++)
        {
            float end = recipe.Layers[i].Delay + recipe.Layers[i].Life;
            if (end > maxEnd) maxEnd = end;
        }
        return maxEnd;
    }

    /// <summary>Executes all authentic jws2 GPU-instanced ParticleSystem & 3D Dragon emitters for (heroName, skillSlot).</summary>
    public SanguoVfxFeedback PlayHeroSkillRecipe(string heroName, string skillSlot, Float3 origin, Float3 forward, float groundY)
    {
        string rKey = RecipeKey(heroName, skillSlot);
        if (!_recipes.TryGetValue(rKey, out SanguoHeroSkillVfxRecipe? recipe))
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
        Quaternion rootYawRot = Quaternion.FromEuler(0f, baseYawDeg, 0f);
        Float3 rootPos = new(origin.X, groundY, origin.Z);

        if (recipe.Emitters.Count > 0)
        {
            int dragonTotal = 0;
            for (int i = 0; i < recipe.Emitters.Count; i++)
                if (string.Equals(recipe.Emitters[i].Type, "SkinnedMesh", StringComparison.OrdinalIgnoreCase))
                    dragonTotal++;
            int dragonIdx = 0;
            for (int i = 0; i < recipe.Emitters.Count; i++)
            {
                SanguoVfxEmitter em = recipe.Emitters[i];
                string matKey = $"{rKey}#{i}";
                if (string.Equals(em.Type, "SkinnedMesh", StringComparison.OrdinalIgnoreCase))
                    SpawnDragonMesh(em, matKey, rootPos, rootYawRot, dragonIdx++, Math.Max(1, dragonTotal));
                else
                    SpawnParticleEmitter(em, matKey, rootPos, rootYawRot);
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

    private void SpawnParticleEmitter(SanguoVfxEmitter em, string matKey, Float3 rootPos, Quaternion rootYawRot)
    {
        if (_scene == null) return;
        Material? mat = GetOrCreateEmitterMaterial(em.Material, matKey);
        if (mat == null) return;

        ParticleRenderMode renderMode = ParseRenderMode(em.RenderMode);
        Mesh? renderMesh = null;
        float meshUnitFix = 1f;
        if (renderMode == ParticleRenderMode.Mesh)
        {
            renderMesh = GetCachedMesh(em.MeshGuid);
            if (renderMesh == null) return;
            AABB b = renderMesh.bounds;
            float xeMax = MathF.Max(0.005f, MathF.Max(b.Max.X - b.Min.X, MathF.Max(b.Max.Y - b.Min.Y, b.Max.Z - b.Min.Z)));
            if (em.MeshMaxDim > 0.005f)
                meshUnitFix = Math.Clamp(em.MeshMaxDim / xeMax, 0.005f, 200f);
        }

        ActiveParticleEmitter entry;
        if (_particlePool.Count > 0)
        {
            entry = _particlePool.Pop();
        }
        else
        {
            var go = new GameObject("Vfx_JwsParticle");
            _scene.Add(go);
            var psComp = go.AddComponent<ParticleSystemComponent>();
            psComp.PlayOnEnable = false;
            entry = new ActiveParticleEmitter { Go = go, Ps = psComp };
        }

        ParticleSystemComponent ps = entry.Ps;
        ps.Stop();

        // Position, rotation & scale directly match Unity prefab hierarchy under hero root
        Float3 lp = Arr3(em.Pos, 0f);
        Float3 lr = Arr3(em.Rot, 0f);
        Float3 ls = Arr3(em.Scl, 1f);
        Float3 worldPos = rootPos + (rootYawRot * lp);
        worldPos.Y = MathF.Max(rootPos.Y + 0.04f, worldPos.Y);
        entry.Go.Transform.Position = worldPos;
        entry.Go.Transform.LocalRotation = rootYawRot * Quaternion.FromEuler(lr.X, lr.Y, lr.Z);
        entry.Go.Transform.LocalScale = new Float3(
            Math.Clamp(MathF.Abs(ls.X), 0.05f, 12f),
            Math.Clamp(MathF.Abs(ls.Y), 0.05f, 12f),
            Math.Clamp(MathF.Abs(ls.Z), 0.05f, 12f));

        // Core settings (skill effects run one-shot over their authored duration)
        ps.Material = new AssetRef<Material>(mat);
        ps.RenderMode = renderMode;
        ps.RenderAlignment = ParseRenderAlignment(em.Alignment);
        ps.RenderMesh = renderMesh != null ? new AssetRef<Mesh>(renderMesh) : default;
        ps.LengthScale = Math.Clamp(em.LengthScale, -36f, 16f);
        ps.VelocityScale = Math.Clamp(em.VelocityScale, 0f, 4f);
        ps.SortingFudge = em.SortingFudge;
        ps.SimulationSpace = string.Equals(em.SimSpace, "World", StringComparison.OrdinalIgnoreCase)
            ? SimulationSpace.World : SimulationSpace.Local;
        ps.MaxParticles = Math.Clamp(em.MaxParticles, 8, 128);
        ps.Duration = Math.Clamp(em.Duration, 0.15f, 2.2f);
        ps.Looping = false;
        ps.StartDelay = Math.Clamp(em.StartDelay, 0f, 1.2f);
        ps.SimulationSpeed = HitStopFrozen ? 0f : 1f;
        ps.RandomSeed = unchecked(++_seedCounter * 2654435761u);

        // Initial module
        ps.Initial.Enabled = true;
        float lifeMin = em.StartLifetime is { Length: >= 2 } ? Math.Clamp(em.StartLifetime[0], 0.08f, 2.4f) : 0.45f;
        float lifeMax = em.StartLifetime is { Length: >= 2 } ? Math.Clamp(em.StartLifetime[1], lifeMin, 2.5f) : lifeMin;
        ps.Initial.StartLifetime = MakeMinMax(lifeMin, lifeMax);
        ps.Initial.StartSpeed = MakeMinMax(em.StartSpeed, 0f, 1f);
        ps.Initial.SeparateSizeAxes = em.StartSize3D;
        ps.Initial.StartSize = MakeMinMax(em.StartSizeX, 1f, meshUnitFix);
        ps.Initial.StartSizeY = MakeMinMax(em.StartSizeY, 1f, meshUnitFix);
        ps.Initial.StartSizeZ = MakeMinMax(em.StartSizeZ, 1f, meshUnitFix);
        ps.Initial.SeparateRotationAxes = em.StartRot3D;
        ps.Initial.StartRotationX = MakeMinMax(em.StartRotX, 0f, 1f);
        ps.Initial.StartRotationY = MakeMinMax(em.StartRotY, 0f, 1f);
        ps.Initial.StartRotation = MakeMinMax(em.StartRotZ, 0f, 1f);
        ps.Initial.GravityModifier = em.Gravity;

        Color scMin = ArrayToColor(em.StartColorMin, Color.White);
        Color scMax = ArrayToColor(em.StartColorMax, scMin);
        if (em.StartColorTwo)
        {
            ps.Initial.StartColor = new MinMaxGradient
            {
                Mode = MinMaxGradientMode.RandomBetweenTwoColors,
                MinColor = scMin,
                MaxColor = scMax,
            };
        }
        else
        {
            ps.Initial.StartColor = new MinMaxGradient(scMin);
        }

        // Emission + Shape module (exact Unity bursts + rate + +Z shape basis!)
        ps.Emission.Enabled = true;
        ps.Emission.RateOverTime = new MinMaxCurve(MathF.Max(0f, em.RateOverTime));
        ps.Emission.RateOverDistance = new MinMaxCurve(0f);
        ps.Emission.UseUnityBurstScheduling = true;
        ps.Emission.Bursts.Clear();
        for (int b = 0; b < em.Bursts.Count; b++)
        {
            SanguoVfxBurstSpec bs = em.Bursts[b];
            ps.Emission.Bursts.Add(new ParticleBurst
            {
                Time = MathF.Max(0f, bs.Time),
                MinCount = Math.Clamp(bs.MinCount, 1, 64),
                MaxCount = Math.Clamp(bs.MaxCount, Math.Clamp(bs.MinCount, 1, 64), 64),
                CycleCount = Math.Clamp(bs.Cycles, 1, 8),
                RepeatInterval = MathF.Max(0f, bs.Interval),
            });
        }
        ps.Emission.ShapeEnabled = em.ShapeEnabled;
        ps.Emission.ShapeUsesZAxis = true;
        ps.Emission.Shape = ParseShape(em.ShapeType, out bool emitShell);
        ps.Emission.EmitFromShell = emitShell;
        ps.Emission.Radius = MathF.Max(0.001f, em.ShapeRadius);
        ps.Emission.RadiusThickness = Math.Clamp(em.ShapeRadiusThickness, 0f, 1f);
        ps.Emission.ConeAngle = Math.Clamp(em.ShapeAngle, 0f, 89f);
        ps.Emission.Arc = Math.Clamp(em.ShapeArc, 1f, 360f);
        ps.Emission.BoxSize = Arr3(em.ShapeBox, 1f);
        ps.Emission.ShapePosition = Arr3(em.ShapePos, 0f);
        ps.Emission.ShapeRotation = Arr3(em.ShapeRot, 0f);
        ps.Emission.ShapeScale = Float3.One;

        // ColorOverLifetime (full 6-stop RGBA gradient!)
        if (em.ColEnabled && em.ColGradient.Count >= 2)
        {
            ps.ColorOverLifetime.Enabled = true;
            var grad = new RuntimeGradient();
            grad.ColorKeys.Clear();
            grad.AlphaKeys.Clear();
            for (int k = 0; k < em.ColGradient.Count; k++)
            {
                float[] s = em.ColGradient[k];
                if (s.Length < 5) continue;
                float kt = Math.Clamp(s[0], 0f, 1f);
                grad.ColorKeys.Add(new RuntimeGradientColorKey(new Color(s[1], s[2], s[3], 1f), kt));
                grad.AlphaKeys.Add(new RuntimeGradientAlphaKey(Math.Clamp(s[4], 0f, 1f), kt));
            }
            if (grad.ColorKeys.Count >= 2)
                ps.ColorOverLifetime.ColorGradient = grad;
            else
                ps.ColorOverLifetime.Enabled = false;
        }
        else
        {
            ps.ColorOverLifetime.Enabled = false;
        }

        // SizeOverLifetime (full 5-stop curve, optional separate 3D axes)
        if (em.SolEnabled && em.SolX.Length >= 2)
        {
            ps.SizeOverLifetime.Enabled = true;
            ps.SizeOverLifetime.SeparateAxes = em.SolSeparate;
            ps.SizeOverLifetime.SizeCurve = MakeCurve5(em.SolX);
            if (em.SolSeparate)
            {
                ps.SizeOverLifetime.SizeYCurve = em.SolY.Length >= 2 ? MakeCurve5(em.SolY) : MakeCurve5(em.SolX);
                ps.SizeOverLifetime.SizeZCurve = em.SolZ.Length >= 2 ? MakeCurve5(em.SolZ) : MakeCurve5(em.SolX);
            }
        }
        else
        {
            ps.SizeOverLifetime.Enabled = false;
        }

        // RotationOverLifetime
        ps.RotationOverLifetime.Enabled = em.RolEnabled;
        if (em.RolEnabled)
        {
            ps.RotationOverLifetime.SeparateAxes = em.RolSeparate;
            ps.RotationOverLifetime.AngularVelocityX = MakeMinMax(em.RolX, 0f, 1f);
            ps.RotationOverLifetime.AngularVelocityY = MakeMinMax(em.RolY, 0f, 1f);
            ps.RotationOverLifetime.AngularVelocity = MakeMinMax(em.RolZ, 0f, 1f);
        }

        // VelocityOverLifetime
        ps.VelocityOverLifetime.Enabled = em.VolEnabled;
        if (em.VolEnabled)
        {
            ps.VelocityOverLifetime.UseMinMaxCurves = true;
            ps.VelocityOverLifetime.Space = string.Equals(em.VolSpace, "World", StringComparison.OrdinalIgnoreCase)
                ? SimulationSpace.World : SimulationSpace.Local;
            ps.VelocityOverLifetime.LinearX = MakeMinMax(em.VolX, 0f, 1f);
            ps.VelocityOverLifetime.LinearY = MakeMinMax(em.VolY, 0f, 1f);
            ps.VelocityOverLifetime.LinearZ = MakeMinMax(em.VolZ, 0f, 1f);
        }

        // LimitVelocity
        ps.LimitVelocity.Enabled = em.LvolEnabled;
        if (em.LvolEnabled)
        {
            ps.LimitVelocity.SeparateAxes = false;
            ps.LimitVelocity.LimitMagnitude = new MinMaxCurve(MathF.Max(0f, em.LvolLimit));
            ps.LimitVelocity.Dampen = Math.Clamp(em.LvolDampen, 0f, 1f);
        }

        // Noise
        ps.Noise.Enabled = em.NoiseEnabled && em.NoiseStrength > 0.001f;
        if (ps.Noise.Enabled)
        {
            ps.Noise.UseSpatialNoise = false;
            ps.Noise.Strength = Math.Clamp(em.NoiseStrength, 0f, 6f);
            ps.Noise.Frequency = Math.Clamp(em.NoiseFreq, 0.05f, 8f);
        }

        // TextureSheetAnimation (flipbooks)
        ps.UV.Enabled = em.TsEnabled && (em.TsX * em.TsY > 1);
        if (ps.UV.Enabled)
        {
            ps.UV.Mode = UVAnimationMode.GridAnimation;
            ps.UV.UseMinMaxCurves = false;
            ps.UV.TilesX = Math.Max(1, em.TsX);
            ps.UV.TilesY = Math.Max(1, em.TsY);
            ps.UV.CycleCount = Math.Max(1, em.TsCycles);
            ps.UV.FrameOverTime = 1f;
            ps.UV.TopRowFirst = true;
        }

        // CustomData (Custom1.XY UV offset + Custom2.X dissolve for mesh/oriented-quad modes only!)
        ps.CustomData.Enabled = em.CdEnabled;
        if (em.CdEnabled)
        {
            ps.CustomData.Custom1ToUV0ZW = true;
            ps.CustomData.Custom2XToColumn2W = renderMode == ParticleRenderMode.Mesh
                || renderMode == ParticleRenderMode.HorizontalBillboard
                || renderMode == ParticleRenderMode.VerticalBillboard;
            ps.CustomData.Custom1X = em.Cd1X.Length >= 2 ? MakeMinMaxCurve5(em.Cd1X) : new MinMaxCurve(0f);
            ps.CustomData.Custom1Y = em.Cd1Y.Length >= 2 ? MakeMinMaxCurve5(em.Cd1Y) : new MinMaxCurve(0f);
            ps.CustomData.Custom2X = em.Cd2X.Length >= 2 ? MakeMinMaxCurve5(em.Cd2X) : new MinMaxCurve(0f);
        }

        entry.Elapsed = 0f;
        entry.MaxDuration = ps.StartDelay + ps.Duration + lifeMax + 0.1f;
        entry.Go.Enabled = true;
        ps.Play();
        _activeParticles.Add(entry);
    }

    private void SpawnDragonMesh(SanguoVfxEmitter em, string matKey, Float3 rootPos, Quaternion rootYawRot, int dragonIdx, int dragonTotal)
    {
        if (_scene == null) return;
        Mesh? mesh = GetCachedMesh(em.MeshGuid);
        Material? mat = GetOrCreateEmitterMaterial(em.Material, matKey, forceDragon: true);
        if (mesh == null || mat == null) return;

        ActiveDragonMesh entry;
        if (_dragonPool.Count > 0)
        {
            entry = _dragonPool.Pop();
        }
        else
        {
            var go = new GameObject("Vfx_JwsDragon");
            _scene.Add(go);
            var mr = go.AddComponent<MeshRenderer>();
            mr.ShadowCastingMode = ShadowCastingMode.Off;
            mr.ReceiveShadows = false;
            entry = new ActiveDragonMesh { Go = go, Renderer = mr };
        }

        // Auto-detect bind-pose spine axis and normalize cm-vs-meter FBX units so every hero's
        // dragon coils cleanly at ~6m helical scale around the hero without frustum clipping.
        AABB b = mesh.bounds;
        Float3 sz = b.Max - b.Min;
        int spineAxis = 0;
        float spineMin = b.Min.X;
        float spineLen = sz.X;
        if (sz.Y > spineLen) { spineAxis = 1; spineMin = b.Min.Y; spineLen = sz.Y; }
        if (sz.Z > spineLen) { spineAxis = 2; spineMin = b.Min.Z; spineLen = sz.Z; }
        spineLen = MathF.Max(spineLen, 0.005f);

        float unitScale = spineLen < 0.5f ? Math.Clamp(6.2f / spineLen, 1f, 150f) : 1f;
        float worldSpineLen = spineLen * unitScale;
        float crossScaleWorld = Math.Clamp(5.6f / MathF.Max(worldSpineLen, 0.25f), 0.35f, 1.85f);

        float angleOffset = dragonIdx * (MathF.PI * 2f / Math.Max(1, dragonTotal)) + 0.65f;
        float orbitRadiusWorld = 1.85f + (dragonIdx % 2) * 0.55f;
        float riseHeightWorld = 2.35f + (dragonIdx % 2) * 0.45f;
        float coilTurns = 0.88f;

        entry.Renderer.Mesh = new AssetRef<Mesh>(mesh);
        entry.Renderer.Material = new AssetRef<Material>(mat);
        entry.Material = mat;
        entry.BasePos = rootPos + new Float3(0f, 0.35f + (dragonIdx % 2) * 0.22f, 0f);
        entry.BaseRot = rootYawRot;
        entry.BaseScale = new Float3(unitScale, unitScale, unitScale);
        entry.CoilParams = new Float4(orbitRadiusWorld / unitScale, coilTurns, riseHeightWorld / unitScale, angleOffset);
        entry.SpineInfo = new Float4(spineAxis, spineMin, spineLen, crossScaleWorld);
        entry.OrbitSpeed = (dragonIdx % 2 == 0) ? 2.6f : -2.2f;
        entry.Elapsed = 0f;
        entry.Duration = Math.Clamp(em.Duration, 0.65f, 1.5f);
        entry.BaseAlpha = Math.Clamp(em.Material.Alpha > 0.01f ? em.Material.Alpha : 0.85f, 0.45f, 0.94f);

        entry.Mpb.SetVector("_CoilParams", entry.CoilParams);
        entry.Mpb.SetVector("_SpineInfo", entry.SpineInfo);
        entry.Renderer.SetPropertyBlock(entry.Mpb);

        entry.Go.Transform.Position = entry.BasePos;
        entry.Go.Transform.LocalRotation = entry.BaseRot;
        entry.Go.Transform.LocalScale = entry.BaseScale;
        entry.Go.Enabled = true;
        _activeDragons.Add(entry);
    }

    private Material? GetOrCreateEmitterMaterial(SanguoVfxMaterialSpec spec, string matKey, bool forceDragon = false)
    {
        if (_emitterMaterialCache.TryGetValue(matKey, out Material? cached))
            return cached;

        Texture2D? mainTex = GetCachedTexture(spec.MainTexGuid);
        if (mainTex == null)
        {
            _emitterMaterialCache[matKey] = null;
            return null;
        }
        Texture2D? detTex = GetCachedTexture(spec.DetTexGuid);
        Texture2D? maskTex = GetCachedTexture(spec.MaskTexGuid);
        Texture2D? noiseTex = GetCachedTexture(spec.NoiseTexGuid);

        string kind = forceDragon ? "CanYing" : spec.ShaderKind;
        Material? mat = null;

        if (kind == "CanYing")
        {
            if (_jwsDragonShader == null) return null;
            mat = new Material(_jwsDragonShader);
            mat.SetTexture("_MainTex", mainTex);
            if (detTex != null) mat.SetTexture("_DetailTex", detTex);
            if (maskTex != null) mat.SetTexture("_MaskTex", maskTex);
            mat.SetVector("_MainST", Arr4(spec.MainST, 1f, 1f, 0f, 0f));
            mat.SetVector("_DetailST", Arr4(spec.DetST, 1f, 1f, 0f, 0f));
            mat.SetVector("_MaskST", Arr4(spec.MaskST, 1f, 1f, 0f, 0f));
            mat.SetVector("_Color", Arr4(spec.Color, 1f, 1f, 1f, 1f));
            mat.SetVector("_Color2", Arr4(spec.Color2, 0.5f, 0.5f, 0.5f, 1f));
            mat.SetVector("_EdgeColor", Arr4(spec.EdgeColor, 1f, 1f, 1f, 1f));
            mat.SetVector("_DragonParams", new Float4(
                Math.Clamp(spec.Fresnel, 0.5f, 8f),
                Math.Clamp(spec.UMain > 0.05f ? spec.UMain : 1.5f, 0.25f, 6f),
                spec.VMain != 0f ? spec.VMain : 0.5f,
                Math.Clamp(spec.Alpha > 0.05f ? spec.Alpha : 0.92f, 0.4f, 0.98f)));
            mat.SetVector("_Flags", new Float4(detTex != null ? 1f : 0f, maskTex != null ? 1f : 0f, 0f, Math.Clamp(spec.Glow, 0.5f, 3f)));
        }
        else if (kind == "Knife" || kind == "YanShi" || kind == "Dihen" || kind == "Dihen1")
        {
            if (_jwsKnifeShader == null) return null;
            mat = new Material(_jwsKnifeShader);
            mat.SetTexture("_MainTex", mainTex);
            if (detTex != null) mat.SetTexture("_DetailTex", detTex);
            if (maskTex != null) mat.SetTexture("_MaskTex", maskTex);
            if (noiseTex != null) mat.SetTexture("_NoiseTex", noiseTex);
            mat.SetVector("_MainST", Arr4(spec.MainST, 1f, 1f, 0f, 0f));
            mat.SetVector("_DetailST", Arr4(spec.DetST, 1f, 1f, 0f, 0f));
            mat.SetVector("_MaskST", Arr4(spec.MaskST, 1f, 1f, 0f, 0f));
            mat.SetVector("_NoiseST", Arr4(spec.NoiseST, 1f, 1f, 0f, 0f));
            mat.SetVector("_Color", Arr4(spec.Color, 1f, 1f, 1f, 1f));
            mat.SetVector("_EdgeColor", Arr4(spec.EdgeColor, 1f, 0.7f, 0.2f, 1f));
            mat.SetVector("_Color2", Arr4(spec.Color2, 0.5f, 0.5f, 0.5f, 1f));
            mat.SetVector("_Color3", Arr4(spec.Color3, 1f, 1f, 1f, 1f));
            mat.SetVector("_MainScrollRot", new Float4(spec.UMain, spec.VMain, spec.RotMain, detTex != null ? 1f : 0f));
            mat.SetVector("_DetailScrollRot", new Float4(spec.UDet, spec.VDet, spec.RotDet, maskTex != null ? 1f : 0f));
            mat.SetVector("_NoiseParams", new Float4(spec.UNoise, spec.VNoise, spec.NoiseStrength, noiseTex != null ? 1f : 0f));
            mat.SetVector("_DissolveParams", new Float4(spec.Dissolve, spec.EdgeLight, spec.ROrA, spec.CustomDissolve));
            float shMode = kind == "Dihen1" ? 3f : kind == "Dihen" ? 2f : kind == "YanShi" ? 1f : 0f;
            mat.SetVector("_MiscParams", new Float4(Math.Clamp(spec.Alpha, 0.05f, 1f), Math.Clamp(spec.Glow, 0.2f, 6f), shMode, spec.CustomUV));
        }
        else if (kind == "DistortAdd" || kind == "CjFire" || kind == "FlowLight")
        {
            if (_jwsDistortAddShader == null) return null;
            mat = new Material(_jwsDistortAddShader);
            mat.SetTexture("_MainTex", mainTex);
            if (detTex != null) mat.SetTexture("_DetailTex", detTex);
            if (noiseTex != null) mat.SetTexture("_NoiseTex", noiseTex);
            if (maskTex != null) mat.SetTexture("_MaskTex", maskTex);
            mat.SetVector("_MainST", Arr4(spec.MainST, 1f, 1f, 0f, 0f));
            mat.SetVector("_DetailST", Arr4(spec.DetST, 1f, 1f, 0f, 0f));
            mat.SetVector("_NoiseST", Arr4(spec.NoiseST, 1f, 1f, 0f, 0f));
            mat.SetVector("_MaskST", Arr4(spec.MaskST, 1f, 1f, 0f, 0f));
            mat.SetVector("_Color", Arr4(spec.Color, 1f, 1f, 1f, 1f));
            mat.SetVector("_MainScrollRot", new Float4(spec.UMain, spec.VMain, spec.RotMain, detTex != null ? 1f : 0f));
            mat.SetVector("_DetailScrollRot", new Float4(spec.UDet, spec.VDet, spec.RotDet, maskTex != null ? 1f : 0f));
            mat.SetVector("_NoiseParams", new Float4(spec.UNoise, spec.VNoise, spec.NoiseStrength, spec.AddToggle));
            float shMode = kind == "FlowLight" ? 2f : kind == "CjFire" ? 1f : 0f;
            mat.SetVector("_MiscParams", new Float4(Math.Clamp(spec.Glow, 0.2f, 8f), spec.Desaturate, shMode, spec.CustomUV));
        }
        else if (string.Equals(spec.Blend, "Alpha", StringComparison.OrdinalIgnoreCase))
        {
            if (_jwsAlphaShader == null) return null;
            mat = new Material(_jwsAlphaShader);
            mat.SetTexture("_MainTex", mainTex);
            if (detTex != null) mat.SetTexture("_DetailTex", detTex);
            if (noiseTex != null) mat.SetTexture("_NoiseTex", noiseTex);
            if (maskTex != null) mat.SetTexture("_MaskTex", maskTex);
            mat.SetVector("_MainST", Arr4(spec.MainST, 1f, 1f, 0f, 0f));
            mat.SetVector("_DetailST", Arr4(spec.DetST, 1f, 1f, 0f, 0f));
            mat.SetVector("_NoiseST", Arr4(spec.NoiseST, 1f, 1f, 0f, 0f));
            mat.SetVector("_MaskST", Arr4(spec.MaskST, 1f, 1f, 0f, 0f));
            mat.SetVector("_Color", Arr4(spec.Color, 1f, 1f, 1f, 1f));
            mat.SetVector("_ScrollParams", new Float4(spec.UMain, spec.VMain, spec.UDet, spec.VDet));
            mat.SetVector("_NoiseParams", new Float4(spec.UNoise, spec.VNoise, spec.NoiseStrength, noiseTex != null ? 1f : 0f));
            mat.SetVector("_MiscParams", new Float4(Math.Clamp(spec.Glow, 0.2f, 6f), Math.Clamp(spec.Alpha, 0.05f, 1f), spec.ROrA, maskTex != null ? 1f : 0f));
            mat.SetVector("_ModeParams", new Float4(detTex != null ? 1f : 0f, spec.Dissolve, spec.EdgeLight, spec.CustomDissolve));
        }
        else
        {
            if (_jwsAddShader == null) return null;
            mat = new Material(_jwsAddShader);
            mat.SetTexture("_MainTex", mainTex);
            if (maskTex != null) mat.SetTexture("_MaskTex", maskTex);
            mat.SetVector("_MainST", Arr4(spec.MainST, 1f, 1f, 0f, 0f));
            mat.SetVector("_MaskST", Arr4(spec.MaskST, 1f, 1f, 0f, 0f));
            mat.SetVector("_Color", Arr4(spec.Color, 1f, 1f, 1f, 1f));
            mat.SetVector("_EdgeColor", Arr4(spec.EdgeColor, 1f, 0.8f, 0.3f, 1f));
            mat.SetVector("_ScrollRot", new Float4(spec.UMain, spec.VMain, spec.RotMain, maskTex != null ? 1f : 0f));
            bool isUvLiu = kind == "UvLiu";
            mat.SetVector("_Params", new Float4(Math.Clamp(spec.Glow, 0.2f, 8f), Math.Clamp(spec.Alpha, 0.05f, 1f), isUvLiu ? 0f : 1f, isUvLiu ? 1f : 0f));
            mat.SetVector("_DissolveParams", new Float4(spec.Dissolve, spec.EdgeLight, MathF.Max(0.01f, spec.Tile), spec.CustomDissolve));
        }

        _emitterMaterialCache[matKey] = mat;
        return mat;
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
        if (_shockwaveRings != null)
        {
            _shockwaveRings.Transform.Position = groundPosition + new Float3(0f, 0.12f, 0f);
            _shockwaveRings.Emit(isMusou ? 3 : 1);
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
        for (int i = 0; i < _activeParticles.Count; i++)
            _activeParticles[i].Ps.SimulationSpeed = speed;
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
                entry.Material.SetFloat("_GlowIntensity", 1.65f * (1f - t * 0.7f));
            }

            if (entry.Elapsed >= entry.Duration)
            {
                entry.Go.Dispose();
                _activeDecals.RemoveAt(i);
            }
        }

        // In PlayMode, Scene.Update() already calls ParticleSystemComponent.Update() each frame.
        // In EditMode preview/capture harnesses, advance active ParticleSystems explicitly so
        // deterministic previews match PlayMode 1:1.
        bool stepParticlesManually = !Application.IsPlaying;
        for (int i = _activeParticles.Count - 1; i >= 0; i--)
        {
            ActiveParticleEmitter entry = _activeParticles[i];
            entry.Elapsed += dt;
            if (stepParticlesManually && !HitStopFrozen)
                entry.Ps.Simulate(dt);

            if (entry.Elapsed >= entry.MaxDuration || (!entry.Ps.IsPlaying && entry.Ps.ParticleCount == 0 && entry.Elapsed > 0.05f))
            {
                entry.Ps.Stop();
                entry.Go.Enabled = false;
                _particlePool.Push(entry);
                _activeParticles.RemoveAt(i);
            }
        }

        for (int i = _activeDragons.Count - 1; i >= 0; i--)
        {
            ActiveDragonMesh d = _activeDragons[i];
            d.Elapsed += dt;
            float t = Math.Clamp(d.Elapsed / d.Duration, 0f, 1f);
            float scalePulse = t < 0.16f ? (0.82f + (t / 0.16f) * 0.18f) : (1.0f + (t - 0.16f) * 0.06f);
            d.Go.Transform.LocalScale = d.BaseScale * scalePulse;
            Float4 coil = new(d.CoilParams.X, d.CoilParams.Y, d.CoilParams.Z, d.CoilParams.W + d.Elapsed * d.OrbitSpeed);
            d.Mpb.SetVector("_CoilParams", coil);
            d.Renderer.SetPropertyBlock(d.Mpb);
            if (d.Elapsed >= d.Duration)
            {
                d.Go.Enabled = false;
                _dragonPool.Push(d);
                _activeDragons.RemoveAt(i);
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
        for (int i = 0; i < _activeParticles.Count; i++)
        {
            _activeParticles[i].Ps.Stop();
            _activeParticles[i].Go.Dispose();
        }
        _activeParticles.Clear();
        while (_particlePool.Count > 0)
            _particlePool.Pop().Go.Dispose();
        for (int i = 0; i < _activeDragons.Count; i++)
            _activeDragons[i].Go.Dispose();
        _activeDragons.Clear();
        while (_dragonPool.Count > 0)
            _dragonPool.Pop().Go.Dispose();
        foreach (Material? m in _emitterMaterialCache.Values)
            m?.Dispose();
        _emitterMaterialCache.Clear();
        _weaponTrails.Clear();
        _managedParticles.Clear();
        _recipes.Clear();
        _meshCache.Clear();
        _textureCache.Clear();
    }

    private static ParticleRenderMode ParseRenderMode(string? mode) => mode switch
    {
        "Mesh" => ParticleRenderMode.Mesh,
        "Stretch" => ParticleRenderMode.StretchedBillboard,
        "HorizontalBillboard" => ParticleRenderMode.HorizontalBillboard,
        "VerticalBillboard" => ParticleRenderMode.VerticalBillboard,
        "None" => ParticleRenderMode.None,
        _ => ParticleRenderMode.Billboard,
    };

    private static ParticleRenderAlignment ParseRenderAlignment(string? alignment) => alignment switch
    {
        "World" => ParticleRenderAlignment.World,
        "Local" => ParticleRenderAlignment.Local,
        "Facing" => ParticleRenderAlignment.Facing,
        "Velocity" => ParticleRenderAlignment.Velocity,
        _ => ParticleRenderAlignment.View,
    };

    private static EmissionShape ParseShape(string? shapeType, out bool emitFromShell)
    {
        emitFromShell = false;
        return shapeType switch
        {
            "Sphere" => EmissionShape.Sphere,
            "SphereShell" => ReturnShell(EmissionShape.Sphere, out emitFromShell),
            "Hemisphere" => EmissionShape.Hemisphere,
            "HemisphereShell" => ReturnShell(EmissionShape.Hemisphere, out emitFromShell),
            "Box" or "BoxShell" or "BoxEdge" => EmissionShape.Box,
            "Circle" => EmissionShape.Circle,
            "CircleEdge" => ReturnShell(EmissionShape.Circle, out emitFromShell),
            "Donut" => EmissionShape.Donut,
            "SingleSidedEdge" => EmissionShape.LineSegment,
            "Cone" or "ConeVolume" or "ConeShell" or "ConeVolumeShell" => EmissionShape.Cone,
            _ => EmissionShape.Point,
        };
    }

    private static EmissionShape ReturnShell(EmissionShape s, out bool shell)
    {
        shell = true;
        return s;
    }

    private static MinMaxCurve MakeMinMax(float[]? pair, float def, float mul)
    {
        float min = pair is { Length: >= 1 } ? pair[0] * mul : def * mul;
        float max = pair is { Length: >= 2 } ? pair[1] * mul : min;
        return MakeMinMax(min, max);
    }

    private static MinMaxCurve MakeMinMax(float min, float max)
    {
        if (MathF.Abs(max - min) < 1e-4f)
            return new MinMaxCurve(min);
        float lo = MathF.Min(min, max);
        float hi = MathF.Max(min, max);
        return new MinMaxCurve
        {
            Mode = MinMaxCurveMode.Random,
            ConstantValue = 0.5f * (lo + hi),
            MinValue = lo,
            MaxValue = hi,
            MinCurve = new RuntimeAnimationCurve([new KeyFrame(0f, lo), new KeyFrame(1f, lo)]),
            MaxCurve = new RuntimeAnimationCurve([new KeyFrame(0f, hi), new KeyFrame(1f, hi)]),
        };
    }

    private static RuntimeAnimationCurve MakeCurve5(float[] samples)
    {
        int n = samples.Length;
        var keys = new KeyFrame[n];
        for (int i = 0; i < n; i++)
            keys[i] = new KeyFrame(n > 1 ? i / (float)(n - 1) : 0f, samples[i]);
        return new RuntimeAnimationCurve(keys);
    }

    private static MinMaxCurve MakeMinMaxCurve5(float[] samples)
        => new() { Mode = MinMaxCurveMode.Curve, Curve = MakeCurve5(samples) };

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

    private static Float4 Arr4(float[]? arr, float x, float y, float z, float w)
        => arr is { Length: >= 4 } ? new Float4(arr[0], arr[1], arr[2], arr[3]) : new Float4(x, y, z, w);

    private static Color ArrayToColor(float[]? arr, Color fallback)
        => arr is { Length: >= 4 } ? new Color(arr[0], arr[1], arr[2], arr[3]) : fallback;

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

    private static Shader? TryLoadShader(string relPath)
    {
        string? fullPath = ResolveAssetPath(relPath);
        if (fullPath == null || !File.Exists(fullPath)) return null;
        try
        {
            return Shader.LoadFromFile(fullPath);
        }
        catch { return null; }
    }

    private static Material? TryCreateMaterialFromShader(string relPath)
    {
        Shader? shader = TryLoadShader(relPath);
        return shader != null ? new Material(shader) : null;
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
