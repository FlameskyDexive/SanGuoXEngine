using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

using XEngine.Vector;

namespace SanGuoXEngine.SceneEnv;

/// <summary>
/// Runtime preset bundle exported offline from jws2 <c>C-ZhuoXian_TaoYuan.unity</c>
/// (<c>GlobalParamSetter</c>, <c>BaseCamera.prefab</c>, <c>MeshPainter</c>, <c>RuntimeBillBoardItem</c>,
/// <c>SceneDetailManager</c>, <c>TerrainInfo</c>). Zero Lua, 100% C#.
/// </summary>
public sealed class SanguoScenePresetBundle
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }

    [JsonPropertyName("globalParams")]
    public SanguoGlobalParams GlobalParams { get; set; } = new();

    [JsonPropertyName("meshPainters")]
    public List<SanguoMeshPainterData> MeshPainters { get; set; } = [];

    [JsonPropertyName("billboardTemplates")]
    public Dictionary<string, SanguoBillboardTemplate> BillboardTemplates { get; set; } = new(StringComparer.Ordinal);

    [JsonPropertyName("sceneDetail")]
    public SanguoSceneDetailData SceneDetail { get; set; } = new();

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static SanguoScenePresetBundle LoadFromFile(string fullPath)
    {
        string json = File.ReadAllText(fullPath);
        return ParseJson(json);
    }

    public static SanguoScenePresetBundle ParseJson(string json)
    {
        return JsonSerializer.Deserialize<SanguoScenePresetBundle>(json, s_jsonOptions)
            ?? throw new InvalidDataException("Failed to deserialize SanguoScenePresetBundle.");
    }

    public SanguoScenePreset? FindPreset(int presetId)
    {
        List<SanguoScenePreset> presets = GlobalParams.Presets;
        for (int i = 0; i < presets.Count; i++)
        {
            if (presets[i].Id == presetId)
                return presets[i];
        }
        return null;
    }

    /// <summary>
    /// Exact jws2 <c>BloomCB.cs</c> intensity mapping:
    /// <c>Exp2((bloomToggle ? 3 : intensity) / 10f) - 1f</c>.
    /// </summary>
    public static float ComputeKinoBloomIntensity(float jws2Intensity, bool useToggleCap = true)
    {
        float raw = useToggleCap ? 3f : MathF.Max(jws2Intensity, 0f);
        return MathF.Pow(2f, raw * 0.1f) - 1f;
    }

    /// <summary>
    /// Exact jws2 <c>BloomCB.cs</c> diffusion mapping:
    /// <c>Mathf.Min(bloomToggle ? 1.93f : diffusion, 10f)</c>.
    /// </summary>
    public static float ComputeKinoBloomDiffusion(float jws2Diffusion, bool useToggleCap = true)
    {
        float raw = useToggleCap ? 1.93f : jws2Diffusion;
        return Math.Clamp(raw, 1f, 10f);
    }

    /// <summary>
    /// Converts Unity directional light Euler angles (degrees, +Z light forward, ZXY intrinsic order)
    /// into XEngine's directional light rotation (where light shines along -Z).
    /// </summary>
    public static Quaternion UnityLightEulerToEngineRotation(Float3 unityEulerDegrees)
    {
        const float halfDeg2Rad = MathF.PI / 360f;
        float hx = unityEulerDegrees.X * halfDeg2Rad;
        float hy = unityEulerDegrees.Y * halfDeg2Rad;
        float hz = unityEulerDegrees.Z * halfDeg2Rad;

        var qx = new Quaternion(MathF.Sin(hx), 0f, 0f, MathF.Cos(hx));
        var qy = new Quaternion(0f, MathF.Sin(hy), 0f, MathF.Cos(hy));
        var qz = new Quaternion(0f, 0f, MathF.Sin(hz), MathF.Cos(hz));

        // Unity Euler order is Ry * Rx * Rz on column vectors.
        Quaternion q = Quaternion.Normalize(qy * qx * qz);
        // Rotate Unity +Z forward vector by q:
        Float3 unityForward = Float3.Normalize(new Float3(
            2f * (q.X * q.Z + q.W * q.Y),
            2f * (q.Y * q.Z - q.W * q.X),
            1f - 2f * (q.X * q.X + q.Y * q.Y)));
        // XEngine DirectionalLight shines along -Transform.Forward; LookRotation aligns +Z with direction.
        return Quaternion.LookRotation(-unityForward, Float3.UnitY);
    }

    public static Color ToColor(float[]? rgba, Color fallback)
    {
        if (rgba == null || rgba.Length < 3)
            return fallback;
        float a = rgba.Length >= 4 ? rgba[3] : 1f;
        return new Color(rgba[0], rgba[1], rgba[2], a);
    }

    public static Float4 ToFloat4(float[]? rgba, Float4 fallback)
    {
        if (rgba == null || rgba.Length < 3)
            return fallback;
        float a = rgba.Length >= 4 ? rgba[3] : 1f;
        return new Float4(rgba[0], rgba[1], rgba[2], a);
    }

    public static Float3 ToFloat3(float[]? xyz, Float3 fallback)
    {
        if (xyz == null || xyz.Length < 3)
            return fallback;
        return new Float3(xyz[0], xyz[1], xyz[2]);
    }
}

public sealed class SanguoGlobalParams
{
    [JsonPropertyName("common")]
    public SanguoCommonParams Common { get; set; } = new();

    [JsonPropertyName("postProcess")]
    public SanguoPostProcessDefaults PostProcess { get; set; } = new();

    [JsonPropertyName("presets")]
    public List<SanguoScenePreset> Presets { get; set; } = [];
}

public sealed class SanguoCommonParams
{
    [JsonPropertyName("globalRef")] public float GlobalRef { get; set; } = 0.3f;
    [JsonPropertyName("globalMetallicRef")] public float GlobalMetallicRef { get; set; } = 0.5f;
    [JsonPropertyName("skyEffectToggle")] public bool SkyEffectToggle { get; set; } = true;
    [JsonPropertyName("skyMaterialMode")] public int SkyMaterialMode { get; set; } = 1;
    [JsonPropertyName("skyMeshMode")] public int SkyMeshMode { get; set; } = 1;
}

public sealed class SanguoPostProcessDefaults
{
    [JsonPropertyName("renderScale")] public float RenderScale { get; set; } = 1.0f;
    [JsonPropertyName("hdrToggle")] public bool HdrToggle { get; set; } = true;
    [JsonPropertyName("enableBloom")] public bool EnableBloom { get; set; } = true;
    [JsonPropertyName("enableColorGrading")] public bool EnableColorGrading { get; set; } = true;
    [JsonPropertyName("bloom")] public SanguoBloomDefaults Bloom { get; set; } = new();
    [JsonPropertyName("tonemapping")] public SanguoTonemappingDefaults Tonemapping { get; set; } = new();
}

public sealed class SanguoBloomDefaults
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("threshold")] public float Threshold { get; set; } = 1.0f;
    [JsonPropertyName("softKnee")] public float SoftKnee { get; set; } = 0.5f;
    [JsonPropertyName("diffusion")] public float Diffusion { get; set; } = 7.0f;
    [JsonPropertyName("divisor")] public float Divisor { get; set; } = 5.0f;
    [JsonPropertyName("intensity")] public float Intensity { get; set; } = 4.0f;
    [JsonPropertyName("compositePower")] public float CompositePower { get; set; } = 0.8f;
}

public sealed class SanguoTonemappingDefaults
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("mode")] public string Mode { get; set; } = "ACES";
    [JsonPropertyName("exposure")] public float Exposure { get; set; } = 1.0f;
}

public sealed class SanguoScenePreset
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("comment")] public string Comment { get; set; } = "";
    [JsonPropertyName("lod2Color")] public float[]? Lod2Color { get; set; }
    [JsonPropertyName("billBoardAmbientColor")] public float[]? BillBoardAmbientColor { get; set; }
    [JsonPropertyName("customEmissionColor")] public float[]? CustomEmissionColor { get; set; }
    [JsonPropertyName("reflectionColor")] public float[]? ReflectionColor { get; set; }
    [JsonPropertyName("reflectionIntensity")] public float ReflectionIntensity { get; set; } = 1.0f;
    [JsonPropertyName("globalLightMapColor")] public float[]? GlobalLightMapColor { get; set; }
    [JsonPropertyName("globalLightMapIntensity")] public float GlobalLightMapIntensity { get; set; } = 1.0f;
    [JsonPropertyName("reflectionProbePath")] public string ReflectionProbePath { get; set; } = "";
    [JsonPropertyName("reflectionProbeRotate")] public float ReflectionProbeRotate { get; set; }
    [JsonPropertyName("staticSkyMatPath")] public string StaticSkyMatPath { get; set; } = "";
    [JsonPropertyName("lut2DPath")] public string Lut2DPath { get; set; } = "";
    [JsonPropertyName("colorGradingEnabled")] public bool ColorGradingEnabled { get; set; } = true;
    [JsonPropertyName("sunPositionCustomEnabled")] public bool SunPositionCustomEnabled { get; set; } = true;
    [JsonPropertyName("lightRotation")] public float[]? LightRotation { get; set; }
    [JsonPropertyName("directionalLightColor")] public float[]? DirectionalLightColor { get; set; }
    [JsonPropertyName("directionalLightIntensity")] public float DirectionalLightIntensity { get; set; } = 1.6f;
    [JsonPropertyName("environmentSource")] public int EnvironmentSource { get; set; }
    [JsonPropertyName("environmentIntensity")] public float EnvironmentIntensity { get; set; } = 1.0f;
    [JsonPropertyName("environmentAmbientColor")] public float[]? EnvironmentAmbientColor { get; set; }
    [JsonPropertyName("environmentEquatorColor")] public float[]? EnvironmentEquatorColor { get; set; }
    [JsonPropertyName("environmentGroundColor")] public float[]? EnvironmentGroundColor { get; set; }
    [JsonPropertyName("enableShaderHeightFog")] public bool EnableShaderHeightFog { get; set; } = true;
    [JsonPropertyName("heightFog")] public SanguoHeightFogData HeightFog { get; set; } = new();
    [JsonPropertyName("enableLightShaft")] public bool EnableLightShaft { get; set; }
    [JsonPropertyName("enableRain")] public bool EnableRain { get; set; }
    [JsonPropertyName("rainWetness")] public SanguoRainWetnessData RainWetness { get; set; } = new();
    [JsonPropertyName("globalCharacterRimColor")] public float[]? GlobalCharacterRimColor { get; set; }
    [JsonPropertyName("globalCharacterRimPower")] public float GlobalCharacterRimPower { get; set; }
    [JsonPropertyName("soundEvent")] public string SoundEvent { get; set; } = "";
    [JsonPropertyName("hiddenObjects")] public List<string> HiddenObjects { get; set; } = [];
}

public sealed class SanguoHeightFogData
{
    [JsonPropertyName("density")] public float Density { get; set; }
    [JsonPropertyName("falloff")] public float Falloff { get; set; } = 0.2f;
    [JsonPropertyName("height")] public float Height { get; set; }
    [JsonPropertyName("densitySecond")] public float DensitySecond { get; set; }
    [JsonPropertyName("falloffSecond")] public float FalloffSecond { get; set; } = 0.2f;
    [JsonPropertyName("heightSecondOffset")] public float HeightSecondOffset { get; set; }
    [JsonPropertyName("color")] public float[]? Color { get; set; }
    [JsonPropertyName("maxOpacity")] public float MaxOpacity { get; set; } = 1.0f;
    [JsonPropertyName("cutoffDistance")] public float CutoffDistance { get; set; }
    [JsonPropertyName("startDistance")] public float StartDistance { get; set; }
    [JsonPropertyName("endDistance")] public float EndDistance { get; set; } = 200.0f;
    [JsonPropertyName("lodFogOpacity")] public float LodFogOpacity { get; set; } = 0.8f;
    [JsonPropertyName("enableInscattering")] public bool EnableInscattering { get; set; }
    [JsonPropertyName("inscatteringExponent")] public float InscatteringExponent { get; set; } = 4.0f;
    [JsonPropertyName("inscatteringStart")] public float InscatteringStart { get; set; }
    [JsonPropertyName("inscatteringColor")] public float[]? InscatteringColor { get; set; }
    [JsonPropertyName("inscatteringLuminance")] public float InscatteringLuminance { get; set; } = 1.0f;
}

public sealed class SanguoRainWetnessData
{
    [JsonPropertyName("transition")] public float Transition { get; set; }
    [JsonPropertyName("level")] public float Level { get; set; }
    [JsonPropertyName("emissiveness")] public float Emissiveness { get; set; }
    [JsonPropertyName("const")] public float Const { get; set; }
}

public sealed class SanguoMeshPainterData
{
    [JsonPropertyName("nodeName")] public string NodeName { get; set; } = "";
    [JsonPropertyName("scenePaths")] public List<string> ScenePaths { get; set; } = [];
    [JsonPropertyName("blockScale")] public float[] BlockScale { get; set; } = [];
    [JsonPropertyName("specularScale")] public float[] SpecularScale { get; set; } = [];
    [JsonPropertyName("metallicScale")] public float[] MetallicScale { get; set; } = [];
    [JsonPropertyName("smoothnessScale")] public float[] SmoothnessScale { get; set; } = [];
}

public sealed class SanguoBillboardTemplate
{
    [JsonPropertyName("materialPath")] public string MaterialPath { get; set; } = "";
    [JsonPropertyName("uvOffsets")] public List<SanguoBillboardUvOffset> UvOffsets { get; set; } = [];
    [JsonPropertyName("addColor")] public float[]? AddColor { get; set; }
    [JsonPropertyName("addColorWeight")] public float AddColorWeight { get; set; } = 1.0f;
}

public sealed class SanguoBillboardUvOffset
{
    [JsonPropertyName("uvX")] public float UvX { get; set; }
    [JsonPropertyName("uvY")] public float UvY { get; set; }
    [JsonPropertyName("uvWidth")] public float UvWidth { get; set; } = 1.0f;
}

public sealed class SanguoSceneDetailData
{
    [JsonPropertyName("optimizeObjects")] public List<SanguoOptimizeObject> OptimizeObjects { get; set; } = [];
    [JsonPropertyName("sceneAnimatorCullingDistance")] public float SceneAnimatorCullingDistance { get; set; } = 45.0f;
    [JsonPropertyName("scenePsCullingDistance")] public float ScenePsCullingDistance { get; set; } = 45.0f;
    [JsonPropertyName("disableLod2CastShadows")] public bool DisableLod2CastShadows { get; set; } = true;
}

public sealed class SanguoOptimizeObject
{
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("hideLevel")] public int HideLevel { get; set; }
}
