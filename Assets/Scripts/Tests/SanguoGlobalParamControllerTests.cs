using System;
using System.IO;

using SanGuoXEngine.SceneEnv;
using XEngine.Runtime;
using XEngine.Runtime.Rendering;
using XEngine.Runtime.Resources;
using XEngine.Vector;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoGlobalParamControllerTests
{
    private static string FindRepoPresetsJson()
    {
        string? dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
        {
            string direct = Path.Combine(dir, "Assets", "Data", "TaoYuan", "TaoYuanScenePresets.json");
            if (File.Exists(direct))
                return direct;
            string sub = Path.Combine(dir, "SanGuoXEngine", "Assets", "Data", "TaoYuan", "TaoYuanScenePresets.json");
            if (File.Exists(sub))
                return sub;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new FileNotFoundException("Could not locate Assets/Data/TaoYuan/TaoYuanScenePresets.json");
    }

    [Fact]
    public void PresetBundle_Loads_All_Six_TaoYuan_Presets_With_Exact_Jws2_Values()
    {
        SanguoScenePresetBundle bundle = SanguoScenePresetBundle.LoadFromFile(FindRepoPresetsJson());
        Assert.Equal(2, bundle.SchemaVersion);
        Assert.Equal(6, bundle.GlobalParams.Presets.Count);

        SanguoScenePreset? p0 = bundle.FindPreset(0);
        Assert.NotNull(p0);
        Assert.Equal(1.5f, p0!.GlobalLightMapIntensity, 4);
        Assert.Equal(0.0135f, p0.HeightFog.Density, 5);
        Assert.Equal(190f, p0.HeightFog.Height, 3);
        Assert.True(p0.HeightFog.EnableInscattering);
        Assert.Equal(5f, p0.HeightFog.InscatteringLuminance, 3);

        // Kino Bloom intensity & diffusion match BloomCB.cs (bloomToggle = true)
        float expectedKino = MathF.Pow(2f, 0.3f) - 1f;
        Assert.Equal(expectedKino, SanguoScenePresetBundle.ComputeKinoBloomIntensity(4.0f, true), 5);
        Assert.Equal(1.93f, SanguoScenePresetBundle.ComputeKinoBloomDiffusion(7.0f, true), 4);
        Assert.Equal(7.0f, SanguoScenePresetBundle.ComputeKinoBloomDiffusion(7.0f, false), 4);
    }

    [Fact]
    public void ApplyPreset_Drives_Scene_HeightFog_Light_Globals_Volume_And_HiddenObjects()
    {
        SanguoScenePresetBundle bundle = SanguoScenePresetBundle.LoadFromFile(FindRepoPresetsJson());

        using var scene = new Scene { Name = "TaoYuanTest" };
        var root = new GameObject("Root");
        var dyn = new GameObject("DynamicObject");
        var fx = new GameObject("Effect");
        var smoke9 = new GameObject("PT_Cj_langyan_tongyong (9)");
        var ptLight11 = new GameObject("E_Mesh_Cj_PointLight_01 (11)");
        scene.Add(root);
        scene.Add(dyn);
        scene.Add(fx);
        scene.Add(smoke9);
        scene.Add(ptLight11);
        dyn.SetParent(root, false);
        fx.SetParent(dyn, false);
        smoke9.SetParent(fx, false);
        ptLight11.SetParent(fx, false);

        var lightGo = new GameObject("Sun");
        scene.Add(lightGo);
        var sun = lightGo.AddComponent<DirectionalLight>();

        var probeGo = new GameObject("SkyProbe");
        scene.Add(probeGo);
        var probe = probeGo.AddComponent<ReflectionProbe>();

        var profile = new VolumeProfile { Name = "TestProfile" };
        var volGo = new GameObject("PostFX");
        scene.Add(volGo);
        var volume = volGo.AddComponent<Volume>();
        volume.IsGlobal = true;
        volume.Profile = new AssetRef<VolumeProfile>(profile);

        var ctrlGo = new GameObject("GlobalParams");
        scene.Add(ctrlGo);
        var ctrl = ctrlGo.AddComponent<SanguoGlobalParamController>();
        ctrl.SunLight = sun;
        ctrl.SkyReflectionProbe = probe;
        ctrl.PostProcessVolume = volume;
        ctrl.EnsureLoaded(bundle);

        Shader.ClearGlobals();
        Shader.ClearGlobalKeywords();

        // Apply Preset 0 ("院内")
        Assert.True(ctrl.ApplyPreset(0, immediate: true));
        Assert.Equal(0, ctrl.AppliedPresetId);

        Assert.Equal(Scene.FogParams.FogMode.Off, scene.Fog.Mode);
        Assert.True(scene.HeightFog.Enabled);
        Assert.Equal(0.0135f, scene.HeightFog.FogDensity, 5);
        Assert.Equal(190f, scene.HeightFog.FogHeight, 3);
        Assert.Equal(0.0154f, scene.HeightFog.FogDensity2, 5);
        Assert.True(scene.HeightFog.DirectionalInscattering);

        Assert.Equal(1.6f, sun.Intensity, 3);
        Assert.Equal(DirectionalLight.CascadeCount.Four, sun.Cascades);
        Assert.Equal(DirectionalLight.CascadeSplitMode.Custom, sun.SplitMode);
        Assert.Equal(0.06f, sun.Cascade4Splits.X, 4);
        Assert.False(probe.BoxProjection);
        Assert.Equal(0.3f * 360f, probe.RotationY, 3);
        Assert.Equal(0.047f, scene.Ambient.GroundColor.X, 3);
        Assert.Equal(0.043f, scene.Ambient.GroundColor.Y, 3);
        Assert.Equal(0.035f, scene.Ambient.GroundColor.Z, 3);

        // ResolvePresetPath works even when CWD is outside SanGuoXEngine (e.g. parent XEngine root).
        string? resolved = SanguoGlobalParamController.ResolvePresetPath(SanguoGlobalParamController.DefaultPresetJsonRelativePath);
        Assert.NotNull(resolved);
        Assert.True(File.Exists(resolved));

        Assert.Equal(1.5f, ctrl.LastUploadedGlobals.GlobalLightMapColor.X, 4);
        Assert.Equal(1f, ctrl.LastUploadedGlobals.RotateSceneCubeMap.X, 4);
        Assert.Equal(MathF.Sin(0.3f * MathF.PI * 2f), ctrl.LastUploadedGlobals.RotateSceneCubeMap.Y, 4);
        Assert.Equal(MathF.Cos(0.3f * MathF.PI * 2f), ctrl.LastUploadedGlobals.RotateSceneCubeMap.Z, 4);
        Assert.True(Shader.IsKeywordEnabled("ENABLE_HEIGHT_FOG"));
        Assert.False(Shader.IsKeywordEnabled("ENABLE_RAIN"));

        Assert.True(profile.TryGet<BloomVolumeComponent>(out BloomVolumeComponent? bloom));
        Assert.True(bloom!.Active);
        Assert.Equal(0.8f, bloom.CompositePower, 4);
        Assert.Equal(1.93f, bloom.Diffusion, 4);
        Assert.True(profile.TryGet<TonemapVolumeComponent>(out TonemapVolumeComponent? tonemap));
        Assert.Equal((int)TonemapperType.None, tonemap!.Type);

        // Preset 0 hides smoke9 and ptLight11
        Assert.False(smoke9.Enabled);
        Assert.False(ptLight11.Enabled);

        // Switch to Preset 5 ("村庄", Night Rain): smoke9 & ptLight11 re-enable, rain keyword turns on
        Assert.True(ctrl.ApplyPreset(5, immediate: true));
        Assert.True(smoke9.Enabled);
        Assert.True(ptLight11.Enabled);
        Assert.True(Shader.IsKeywordEnabled("ENABLE_RAIN"));
        Assert.Equal(0.047f, scene.HeightFog.FogDensity, 4);

        Shader.ClearGlobals();
        Shader.ClearGlobalKeywords();
    }

    [Fact]
    public void SanguoMeshPainter_Packs_Terrain_16Cell_Arrays_Into_MaterialPropertyBlock()
    {
        SanguoScenePresetBundle bundle = SanguoScenePresetBundle.LoadFromFile(FindRepoPresetsJson());
        Assert.Equal(2, bundle.MeshPainters.Count);

        using var scene = new Scene { Name = "TerrainTest" };
        var go = new GameObject("t_zxty_Terrain01");
        scene.Add(go);
        var mr = go.AddComponent<MeshRenderer>();
        var painter = go.AddComponent<SanguoMeshPainter>();
        painter.ConfigureFrom(bundle.MeshPainters[0]);

        Assert.True(mr.HasPropertyBlock());
        Float4 g0 = SanguoMeshPainter.PackGroup(painter.BlockScale, 0, 1f);
        Assert.Equal(25f, g0.X, 3);
        Assert.Equal(12f, g0.Y, 3);
        Assert.Equal(18f, g0.Z, 3);
        Assert.Equal(20f, g0.W, 3);
    }

    [Fact]
    public void SanguoSceneDetailManager_Applies_HideLevel_Rules_For_Desktop_High_And_Low()
    {
        SanguoScenePresetBundle bundle = SanguoScenePresetBundle.LoadFromFile(FindRepoPresetsJson());
        Assert.Equal(2, bundle.SceneDetail.OptimizeObjects.Count);

        using var scene = new Scene { Name = "DetailTest" };
        var root = new GameObject("Root");
        var hid0 = new GameObject("Hid_lod0");
        var hid1 = new GameObject("Hid_lod1");
        scene.Add(root);
        scene.Add(hid0);
        scene.Add(hid1);
        hid0.SetParent(root, false);
        hid1.SetParent(root, false);

        var mgrGo = new GameObject("DetailMgr");
        scene.Add(mgrGo);
        var mgr = mgrGo.AddComponent<SanguoSceneDetailManager>();
        mgr.QualityLevel = 2; // Desktop High
        mgr.ConfigureFrom(bundle.SceneDetail);

        Assert.True(hid0.Enabled);
        Assert.True(hid1.Enabled);

        mgr.QualityLevel = 1; // Medium hides hideLevel==1
        mgr.ApplyQualityRules();
        Assert.True(hid0.Enabled);
        Assert.False(hid1.Enabled);

        mgr.QualityLevel = 0; // Low hides hideLevel 0 & 1
        mgr.ApplyQualityRules();
        Assert.False(hid0.Enabled);
        Assert.False(hid1.Enabled);
    }

    [Fact]
    public void SanguoBillboardItem_Selects_8_Angle_Azimuth_Slices_And_Updates_MPB()
    {
        SanguoScenePresetBundle bundle = SanguoScenePresetBundle.LoadFromFile(FindRepoPresetsJson());
        Assert.Equal(4, bundle.BillboardTemplates.Count);

        using var scene = new Scene { Name = "BillboardTest" };
        var go = new GameObject("TreeBB");
        scene.Add(go);
        go.Transform.Position = new Float3(10f, 180f, 20f);
        var mr = go.AddComponent<MeshRenderer>();
        var bb = go.AddComponent<SanguoBillboardItem>();
        foreach (SanguoBillboardTemplate tpl in bundle.BillboardTemplates.Values)
        {
            bb.ConfigureFrom(tpl);
            break;
        }

        Assert.Equal(0, SanguoBillboardItem.SelectAzimuthSlice(new Float3(10f, 180f, 30f), new Float3(10f, 180f, 20f), 8));
        Assert.Equal(2, SanguoBillboardItem.SelectAzimuthSlice(new Float3(20f, 180f, 20f), new Float3(10f, 180f, 20f), 8));
        Assert.Equal(4, SanguoBillboardItem.SelectAzimuthSlice(new Float3(10f, 180f, 10f), new Float3(10f, 180f, 20f), 8));
        Assert.Equal(6, SanguoBillboardItem.SelectAzimuthSlice(new Float3(0f, 180f, 20f), new Float3(10f, 180f, 20f), 8));

        Assert.True(bb.UpdateForCameraPosition(new Float3(20f, 180f, 20f)));
        Assert.Equal(2, bb.LastSliceIndex);
        Assert.True(mr.HasPropertyBlock());
        // Calling again from the same azimuth slice is a zero-upload no-op!
        Assert.False(bb.UpdateForCameraPosition(new Float3(25f, 180f, 20f)));
    }
}
