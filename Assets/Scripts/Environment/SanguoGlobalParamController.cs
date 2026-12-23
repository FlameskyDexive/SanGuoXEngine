using System;
using System.Collections.Generic;
using System.IO;

using XEngine.Runtime;
using XEngine.Runtime.Rendering;
using XEngine.Runtime.Resources;
using XEngine.Vector;

namespace SanGuoXEngine.SceneEnv;

/// <summary>
/// Commercial parity controller for jws2's <c>GlobalParamSetter</c> + <c>BaseCamera.prefab</c>
/// <c>PostProcessMain</c> in TaoYuan (Node S2.1).
///
/// Loads all 6 exported TaoYuan presets (<c>ID = 0, 1, 2, 4</c> Dusk; <c>5, 6</c> Night Rain) from
/// <see cref="PresetJsonRelativePath"/> and drives:
/// <list type="bullet">
///   <item><see cref="Scene.HeightFog"/> (exact 2-layer UE exponential height fog + directional inscattering)</item>
///   <item><see cref="Scene.Ambient"/> &amp; <see cref="DirectionalLight"/> (color, intensity, rotation, 4-cascade Desktop High shadows)</item>
///   <item>Global shader uniforms (<c>_GlobalLightMapColor</c>, <c>_ReflectionColor</c>, <c>_RotateSceneCubeMap</c>,
///     <c>TK_LOD2Color</c>, <c>_BillBoardAmbientColor</c>, <c>_CustomEmissionColor</c>, <c>_GlobalRef</c>,
///     <c>_GlobalMetallicRef</c>, <c>_LodFogOpacity</c>, <c>_GlobalCharacterRimColor</c>, <c>_WetnessParams</c>)</item>
///   <item><see cref="Volume"/> post-processing (<see cref="BloomVolumeComponent"/> Kino Bloom,
///     <see cref="TonemapVolumeComponent"/> ACES, <see cref="ColorGradingLutVolumeComponent"/> Lut0..5 crossfade)</item>
///   <item>Preset skybox material, reflection probe Y-rotation, and preset <c>hiddenObjects</c></item>
/// </list>
/// </summary>
[ExecuteAlways]
public sealed class SanguoGlobalParamController : MonoBehaviour
{
    public const string DefaultPresetJsonRelativePath = "Assets/Data/TaoYuan/TaoYuanScenePresets.json";

    public string PresetJsonRelativePath = DefaultPresetJsonRelativePath;
    public int ActivePresetId = 0;
    public float LutBlendDuration = 0.5f;
    /// <summary>When false, skips per-frame courtyard height fog (matches jws2 Editor close/mid/panorama views where Preset 0's Height=190/Density2=0.0154 fogs out cameras below y=190).</summary>
    public bool ApplyHeightFog = true;

    /// <summary>Optional direct references (set by SanguoSceneBuilder or auto-discovered in scene).</summary>
    public DirectionalLight? SunLight;
    public ReflectionProbe? SkyReflectionProbe;
    public Volume? PostProcessVolume;

    /// <summary>
    /// Indexed by preset slot 0..5 matching <c>C-ZhuoXian_TaoYuan_Lut0..5.png</c>
    /// (preset IDs 0->0, 1->1, 2->2, 4->3, 5->4, 6->5).
    /// </summary>
    public AssetRef<Texture2D>[] PresetLuts = [];

    /// <summary>Optional per-slot skybox materials (0=yuannei, 1=yuanwai, 2=night).</summary>
    public AssetRef<Material>[] PresetSkyMaterials = [];

    /// <summary>Optional per-slot reflection cubemaps (0=dusk, 1=night rain).</summary>
    public AssetRef<Cubemap>[] PresetReflectionCubemaps = [];

    private SanguoScenePresetBundle? _bundle;
    private readonly List<GameObject> _hiddenByActivePreset = [];
    private float _lutBlendElapsed;
    private bool _lutBlending;
    private int _appliedPresetId = int.MinValue;
    private SanguoUploadedGlobals _lastUploadedGlobals;

    public SanguoScenePresetBundle? Bundle => _bundle;
    public int AppliedPresetId => _appliedPresetId;
    public SanguoUploadedGlobals LastUploadedGlobals => _lastUploadedGlobals;

    public override void OnEnable()
    {
        EnsureLoaded();
        if (_bundle != null)
            ApplyPreset(ActivePresetId, immediate: true);
    }

    public override void Update()
    {
        if (!_lutBlending)
            return;

        VolumeProfile? profile = ResolveVolumeProfile();
        if (profile == null || !profile.TryGet<ColorGradingLutVolumeComponent>(out ColorGradingLutVolumeComponent? lut))
        {
            _lutBlending = false;
            return;
        }

        _lutBlendElapsed += (float)Time.DeltaTime;
        float duration = MathF.Max(LutBlendDuration, 0.001f);
        float t = Math.Clamp(_lutBlendElapsed / duration, 0f, 1f);
        lut!.Blend = t;
        lut.OverrideBlend = true;
        if (t >= 1f)
        {
            lut.LutA = lut.LutB;
            lut.Blend = 0f;
            _lutBlending = false;
        }
    }

    /// <summary>Loads the preset JSON from disk (or uses an injected bundle for unit tests).</summary>
    public bool EnsureLoaded(SanguoScenePresetBundle? injected = null)
    {
        if (injected != null)
        {
            _bundle = injected;
            return true;
        }
        if (_bundle != null)
            return true;

        string? resolvedPath = ResolvePresetPath(PresetJsonRelativePath);
        if (resolvedPath == null || !File.Exists(resolvedPath))
            return false;

        _bundle = SanguoScenePresetBundle.LoadFromFile(resolvedPath);
        return true;
    }

    /// <summary>
    /// Applies a TaoYuan preset by jws2 preset ID (<c>0, 1, 2, 4, 5, 6</c>).
    /// Returns false if the bundle is unavailable or the ID does not exist.
    /// </summary>
    public bool ApplyPreset(int presetId, bool immediate = false)
    {
        if (!EnsureLoaded() || _bundle == null)
            return false;

        SanguoScenePreset? preset = _bundle.FindPreset(presetId);
        if (preset == null)
            return false;

        Scene? scene = GameObject?.Scene ?? Scene.Current;
        ActivePresetId = presetId;
        _appliedPresetId = presetId;

        _lastUploadedGlobals = ApplyShaderGlobals(_bundle.GlobalParams.Common, preset, ApplyHeightFog);
        if (scene != null)
        {
            ApplySceneEnvironment(scene, preset);
            ApplyDirectionalLight(scene, preset);
            ApplyReflectionProbe(scene, preset);
            ApplyHiddenObjects(scene, preset);
        }
        ApplyPostProcess(_bundle.GlobalParams.PostProcess, preset, immediate);
        return true;
    }

    /// <summary>Maps jws2 TaoYuan preset ID (0, 1, 2, 4, 5, 6) to its LUT slot index (0..5).</summary>
    public static int PresetIdToLutIndex(int presetId) => presetId switch
    {
        0 => 0,
        1 => 1,
        2 => 2,
        4 => 3,
        5 => 4,
        6 => 5,
        _ => 0,
    };

    /// <summary>Uploads all jws2 GlobalParamSetterImpl_BRP shader globals and global keywords.</summary>
    public static SanguoUploadedGlobals ApplyShaderGlobals(SanguoCommonParams common, SanguoScenePreset preset, bool applyHeightFog = true)
    {
        Float4 lmColor = SanguoScenePresetBundle.ToFloat4(preset.GlobalLightMapColor, new Float4(1f, 1f, 1f, 1f));
        float lmIntensity = preset.GlobalLightMapIntensity;
        Float4 lmScaled = new(lmColor.X * lmIntensity, lmColor.Y * lmIntensity, lmColor.Z * lmIntensity, 1f);
        Shader.SetGlobalVector("_GlobalLightMapColor", lmScaled);
        Shader.SetGlobalFloat("_GlobalLightMapIntensity", lmIntensity);

        Float4 reflColor = SanguoScenePresetBundle.ToFloat4(preset.ReflectionColor, new Float4(1f, 1f, 1f, 1f));
        float reflIntensity = preset.ReflectionIntensity;
        Float4 reflScaled = new(reflColor.X * reflIntensity, reflColor.Y * reflIntensity, reflColor.Z * reflIntensity, 1f);
        Shader.SetGlobalVector("_ReflectionColor", reflScaled);

        float rotRad = preset.ReflectionProbeRotate * MathF.PI * 2f;
        Float4 rotVec = new(1f, MathF.Sin(rotRad), MathF.Cos(rotRad), preset.ReflectionProbeRotate);
        Shader.SetGlobalVector("_RotateSceneCubeMap", rotVec);

        Float4 lod2Color = SanguoScenePresetBundle.ToFloat4(preset.Lod2Color, new Float4(1f, 1f, 1f, 1f));
        Float4 bbAmbient = SanguoScenePresetBundle.ToFloat4(preset.BillBoardAmbientColor, new Float4(1f, 1f, 1f, 1f));
        Float4 customEmission = SanguoScenePresetBundle.ToFloat4(preset.CustomEmissionColor, new Float4(1f, 1f, 1f, 1f));
        Shader.SetGlobalVector("TK_LOD2Color", lod2Color);
        Shader.SetGlobalVector("_BillBoardAmbientColor", bbAmbient);
        Shader.SetGlobalVector("_CustomEmissionColor", customEmission);

        Shader.SetGlobalFloat("_GlobalRef", common.GlobalRef);
        Shader.SetGlobalFloat("_GlobalMetallicRef", common.GlobalMetallicRef);
        Shader.SetGlobalFloat("_LodFogOpacity", preset.HeightFog.LodFogOpacity);

        Float4 charRim = SanguoScenePresetBundle.ToFloat4(preset.GlobalCharacterRimColor, new Float4(0f, 0f, 0f, 0f));
        Shader.SetGlobalVector("_GlobalCharacterRimColor", charRim);
        Shader.SetGlobalFloat("_GlobalCharacterRimPower", preset.GlobalCharacterRimPower);

        SanguoRainWetnessData rw = preset.RainWetness;
        Float4 wetness = new(preset.EnableRain ? rw.Transition : 0f, rw.Level, rw.Emissiveness, rw.Const);
        Shader.SetGlobalVector("_WetnessParams", wetness);

        bool enableHf = applyHeightFog && preset.EnableShaderHeightFog;
        if (enableHf)
            Shader.EnableKeyword("ENABLE_HEIGHT_FOG");
        else
            Shader.DisableKeyword("ENABLE_HEIGHT_FOG");

        if (preset.EnableRain)
            Shader.EnableKeyword("ENABLE_RAIN");
        else
            Shader.DisableKeyword("ENABLE_RAIN");

        return new SanguoUploadedGlobals(
            lmScaled,
            lmIntensity,
            reflScaled,
            rotVec,
            lod2Color,
            bbAmbient,
            customEmission,
            common.GlobalRef,
            common.GlobalMetallicRef,
            preset.HeightFog.LodFogOpacity,
            charRim,
            preset.GlobalCharacterRimPower,
            wetness);
    }

    private void ApplySceneEnvironment(Scene scene, SanguoScenePreset preset)
    {
        // Classic Unity distance fog is OFF in TaoYuan; UE 2-layer exponential height fog owns atmosphere.
        scene.Fog.Mode = Scene.FogParams.FogMode.Off;

        SanguoHeightFogData hf = preset.HeightFog;
        Color fogSrgb = SanguoScenePresetBundle.ToColor(hf.Color, new Color(0.7f, 0.79f, 1f, 1f));
        Color inscatterSrgb = SanguoScenePresetBundle.ToColor(
            hf.InscatteringColor, new Color(1f, 0.75f, 0.48f, 1f));
        scene.HeightFog = new Scene.HeightFogParams
        {
            Enabled = ApplyHeightFog && preset.EnableShaderHeightFog,
            FogColor = Color.GammaToLinear(fogSrgb),
            FogDensity = hf.Density,
            FogHeightFalloff = hf.Falloff,
            FogHeight = hf.Height,
            FogDensity2 = hf.DensitySecond,
            FogHeightFalloff2 = hf.FalloffSecond,
            FogHeightOffset2 = hf.HeightSecondOffset,
            StartDistance = hf.StartDistance,
            FogCutoffDistance = hf.CutoffDistance,
            FogMaxOpacity = hf.MaxOpacity,
            DirectionalInscattering = hf.EnableInscattering,
            DirectionalInscatteringColor = Color.GammaToLinear(inscatterSrgb),
            DirectionalInscatteringExponent = hf.InscatteringExponent,
            DirectionalInscatteringStartDistance = hf.InscatteringStart,
            DirectionalInscatteringLuminance = hf.InscatteringLuminance,
        };

        Float4 skyAmb = SanguoScenePresetBundle.ToFloat4(preset.EnvironmentAmbientColor, new Float4(0.56f, 0.71f, 1f, 1f));
        Float4 gndAmb = SanguoScenePresetBundle.ToFloat4(preset.EnvironmentGroundColor, new Float4(0.047f, 0.043f, 0.035f, 1f));
        // Unity RenderSettings.ambientMode == Skybox (environmentSource == 0) keeps ambientGroundColor
        // at the scene's dark earth tone (0.047, 0.043, 0.035) rather than GlobalParamSetter's unused white placeholder.
        if (preset.EnvironmentSource == 0 && gndAmb.X >= 0.99f && gndAmb.Y >= 0.99f && gndAmb.Z >= 0.99f)
            gndAmb = new Float4(0.047f, 0.043f, 0.035f, 1f);
        scene.Ambient.Mode = preset.EnvironmentSource == 3
            ? Scene.AmbientLightParams.AmbientMode.Uniform
            : Scene.AmbientLightParams.AmbientMode.Hemisphere;
        scene.Ambient.Strength = preset.EnvironmentIntensity;
        scene.Ambient.Color = skyAmb;
        scene.Ambient.SkyColor = skyAmb;
        scene.Ambient.GroundColor = gndAmb;

        if (PresetSkyMaterials.Length > 0)
        {
            int skySlot = preset.Id switch
            {
                0 => 0,
                5 or 6 => Math.Min(2, PresetSkyMaterials.Length - 1),
                _ => Math.Min(1, PresetSkyMaterials.Length - 1),
            };
            AssetRef<Material> skyMat = PresetSkyMaterials[skySlot];
            if (skyMat.AssetID != Guid.Empty)
            {
                scene.Skybox.Mode = Scene.SkyboxMode.Material;
                scene.Skybox.CustomMaterial = skyMat;
            }
        }
    }

    private void ApplyDirectionalLight(Scene scene, SanguoScenePreset preset)
    {
        DirectionalLight? light = SunLight ?? FindFirstInScene<DirectionalLight>(scene);
        if (light == null)
            return;
        SunLight = light;

        light.Color = SanguoScenePresetBundle.ToColor(preset.DirectionalLightColor, Color.White);
        light.Intensity = preset.DirectionalLightIntensity;

        if (preset.SunPositionCustomEnabled && preset.LightRotation is { Length: >= 3 })
        {
            Float3 euler = SanguoScenePresetBundle.ToFloat3(preset.LightRotation, Float3.Zero);
            light.Transform.LocalRotation = SanguoScenePresetBundle.UnityLightEulerToEngineRotation(euler);
        }

        // Publish direction toward sun (opposite of light travel direction) for HeightFog inscattering & sky shaders.
        Float3 towardSun = Float3.Normalize(light.Transform.Forward);
        Shader.SetGlobalVector("_SunDirection", new Float4(towardSun.X, towardSun.Y, towardSun.Z, 0f));

        // Locked Desktop High shadow configuration (4 cascades, custom jws2 splits, smooth cascade & distance fade).
        light.ShadowStrength = 1.0f;
        light.Cascades = DirectionalLight.CascadeCount.Four;
        light.SplitMode = DirectionalLight.CascadeSplitMode.Custom;
        light.Cascade4Splits = new Float3(0.06f, 0.20f, 0.46f);
        light.CascadeBlendWidth = 0.10f;
        light.ShadowFadeFraction = 0.15f;
        light.ShadowDistance = 120f;
    }

    private void ApplyReflectionProbe(Scene scene, SanguoScenePreset preset)
    {
        ReflectionProbe? probe = SkyReflectionProbe ?? FindFirstInScene<ReflectionProbe>(scene);
        if (probe == null)
            return;
        SkyReflectionProbe = probe;

        probe.BoxProjection = false;
        probe.RotationY = preset.ReflectionProbeRotate * 360f;
        probe.Intensity = preset.ReflectionIntensity;

        if (PresetReflectionCubemaps.Length > 0)
        {
            int cubemapSlot = preset.Id is 5 or 6 ? Math.Min(1, PresetReflectionCubemaps.Length - 1) : 0;
            AssetRef<Cubemap> cube = PresetReflectionCubemaps[cubemapSlot];
            if (cube.AssetID != Guid.Empty)
                probe.Texture = cube;
        }
    }

    private void ApplyHiddenObjects(Scene scene, SanguoScenePreset preset)
    {
        // Re-enable any objects hidden by the previous preset before hiding the new preset's list.
        for (int i = 0; i < _hiddenByActivePreset.Count; i++)
        {
            GameObject prev = _hiddenByActivePreset[i];
            if (!prev.IsDisposed)
                prev.Enabled = true;
        }
        _hiddenByActivePreset.Clear();

        if (preset.HiddenObjects.Count == 0)
            return;

        for (int i = 0; i < preset.HiddenObjects.Count; i++)
        {
            GameObject? target = FindByScenePath(scene, preset.HiddenObjects[i]);
            if (target != null && !target.IsDisposed && target.Enabled)
            {
                target.Enabled = false;
                _hiddenByActivePreset.Add(target);
            }
        }
    }

    private void ApplyPostProcess(SanguoPostProcessDefaults pp, SanguoScenePreset preset, bool immediate)
    {
        VolumeProfile? profile = ResolveVolumeProfile();
        if (profile == null)
            return;

        // 1. Kino Bloom (jws2 BaseCamera BloomCB + PostEffectFinalPass pow(bloom, 0.8))
        BloomVolumeComponent bloom = profile.GetOrAdd<BloomVolumeComponent>();
        bloom.Active = pp.EnableBloom && pp.Bloom.Enabled;
        bloom.OverrideThreshold = true;
        bloom.Threshold = pp.Bloom.Threshold;
        bloom.OverrideSoftKnee = true;
        bloom.SoftKnee = pp.Bloom.SoftKnee;
        bloom.OverrideDiffusion = true;
        bloom.Diffusion = SanguoScenePresetBundle.ComputeKinoBloomDiffusion(pp.Bloom.Diffusion, useToggleCap: true);
        bloom.OverrideIntensity = true;
        bloom.Intensity = SanguoScenePresetBundle.ComputeKinoBloomIntensity(pp.Bloom.Intensity, useToggleCap: true);
        bloom.OverrideClamp = true;
        bloom.Clamp = 10f;
        bloom.OverrideCompositePower = true;
        bloom.CompositePower = pp.Bloom.CompositePower;

        // 2. Tonemapping (jws2 PostEffectFinalPass comments out TONEMAPPING_ACES, so Preset default is None/clamp)
        TonemapVolumeComponent tonemap = profile.GetOrAdd<TonemapVolumeComponent>();
        tonemap.Active = pp.Tonemapping.Enabled;
        tonemap.OverrideType = true;
        tonemap.Type = (int)ParseTonemapperType(pp.Tonemapping.Mode);
        tonemap.OverrideContrast = true;
        tonemap.Contrast = 1.0f;
        tonemap.OverrideSaturation = true;
        tonemap.Saturation = 1.0f;

        // 3. Strip Color Grading LUT (Lut0..5 with smooth crossfade on preset switch)
        ColorGradingLutVolumeComponent lutComp = profile.GetOrAdd<ColorGradingLutVolumeComponent>();
        int lutSlot = PresetIdToLutIndex(preset.Id);
        bool hasLutAsset = lutSlot >= 0 && lutSlot < PresetLuts.Length && PresetLuts[lutSlot].AssetID != Guid.Empty;
        lutComp.Active = pp.EnableColorGrading && preset.ColorGradingEnabled && hasLutAsset;
        if (hasLutAsset)
        {
            AssetRef<Texture2D> nextLut = PresetLuts[lutSlot];
            lutComp.OverrideLut = true;
            lutComp.OverrideContribution = true;
            lutComp.Contribution = 1.0f;
            if (immediate || lutComp.LutA.AssetID == Guid.Empty || LutBlendDuration <= 0.001f)
            {
                lutComp.LutA = nextLut;
                lutComp.LutB = nextLut;
                lutComp.OverrideBlend = true;
                lutComp.Blend = 0f;
                _lutBlending = false;
            }
            else
            {
                lutComp.LutB = nextLut;
                lutComp.OverrideBlend = true;
                lutComp.Blend = 0f;
                _lutBlendElapsed = 0f;
                _lutBlending = true;
            }
        }
    }

    private static TonemapperType ParseTonemapperType(string? mode) =>
        string.IsNullOrWhiteSpace(mode) ? TonemapperType.None :
        mode.Equals("None", StringComparison.OrdinalIgnoreCase) ? TonemapperType.None :
        mode.Equals("ACES", StringComparison.OrdinalIgnoreCase) || mode.Equals("ACESSimple", StringComparison.OrdinalIgnoreCase) ? TonemapperType.ACESSimple :
        mode.Equals("ACESFitted", StringComparison.OrdinalIgnoreCase) ? TonemapperType.ACES :
        mode.Equals("AgX", StringComparison.OrdinalIgnoreCase) ? TonemapperType.AgX :
        mode.Equals("Melon", StringComparison.OrdinalIgnoreCase) ? TonemapperType.Melon :
        TonemapperType.None;

    private VolumeProfile? ResolveVolumeProfile()
    {
        Scene? scene = GameObject?.Scene ?? Scene.Current;
        if (PostProcessVolume == null && scene != null)
            PostProcessVolume = FindFirstInScene<Volume>(scene);
        if (PostProcessVolume == null)
            return null;

        PostProcessVolume.Profile.EnsureLoaded();
        return PostProcessVolume.Profile.Res;
    }

    private static T? FindFirstInScene<T>(Scene scene) where T : MonoBehaviour
    {
        foreach (GameObject root in scene.RootObjects)
        {
            T? found = FindInSubtree<T>(root);
            if (found != null)
                return found;
        }
        return null;
    }

    private static T? FindInSubtree<T>(GameObject go) where T : MonoBehaviour
    {
        if (go.IsDisposed)
            return null;
        T? comp = go.GetComponent<T>();
        if (comp != null)
            return comp;
        int count = go.Children.Count;
        for (int i = 0; i < count; i++)
        {
            T? childFound = FindInSubtree<T>(go.Children[i]);
            if (childFound != null)
                return childFound;
        }
        return null;
    }

    private static GameObject? FindByScenePath(Scene scene, string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath))
            return null;
        string[] segments = scenePath.Split('/');
        GameObject? current = null;
        foreach (GameObject root in scene.RootObjects)
        {
            if (!root.IsDisposed && string.Equals(root.Name, segments[0], StringComparison.Ordinal))
            {
                current = root;
                break;
            }
        }
        for (int s = 1; s < segments.Length && current != null; s++)
        {
            GameObject? next = null;
            int count = current.Children.Count;
            for (int c = 0; c < count; c++)
            {
                GameObject child = current.Children[c];
                if (!child.IsDisposed && string.Equals(child.Name, segments[s], StringComparison.Ordinal))
                {
                    next = child;
                    break;
                }
            }
            current = next;
        }
        return current;
    }

    public static string? ResolvePresetPath(string relativeOrAbsolute)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbsolute))
            return null;
        if (Path.IsPathRooted(relativeOrAbsolute))
            return File.Exists(relativeOrAbsolute) ? relativeOrAbsolute : null;

        string? asmDir = null;
        try
        {
            string loc = typeof(SanguoGlobalParamController).Assembly.Location;
            if (!string.IsNullOrEmpty(loc))
                asmDir = Path.GetDirectoryName(loc);
        }
        catch { /* dynamic / in-memory assembly */ }

        string?[] roots = [asmDir, Directory.GetCurrentDirectory(), AppContext.BaseDirectory];
        for (int r = 0; r < roots.Length; r++)
        {
            string? dir = roots[r];
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                string direct = Path.Combine(dir, relativeOrAbsolute);
                if (File.Exists(direct))
                    return direct;
                string sub = Path.Combine(dir, "SanGuoXEngine", relativeOrAbsolute);
                if (File.Exists(sub))
                    return sub;
                dir = Directory.GetParent(dir)?.FullName;
            }
        }
        return null;
    }
}

public readonly record struct SanguoUploadedGlobals(
    Float4 GlobalLightMapColor,
    float GlobalLightMapIntensity,
    Float4 ReflectionColor,
    Float4 RotateSceneCubeMap,
    Float4 Lod2Color,
    Float4 BillBoardAmbientColor,
    Float4 CustomEmissionColor,
    float GlobalRef,
    float GlobalMetallicRef,
    float LodFogOpacity,
    Float4 GlobalCharacterRimColor,
    float GlobalCharacterRimPower,
    Float4 WetnessParams);
