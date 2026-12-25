using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

using SanGuoXEngine.SceneEnv;
using XEngine.Echo;
using XEngine.Editor;
using XEngine.Editor.GUI.SceneView;
using XEngine.Editor.Projects;
using XEngine.Runtime;
using XEngine.Runtime.ParticleSystem;
using XEngine.Runtime.ParticleSystem.Modules;
using XEngine.Runtime.Rendering;
using XEngine.Runtime.Resources;
using XEngine.Vector;

namespace SanGuoXEngine.Editor;

/// <summary>
/// Assembles the native 桃园 scene (<c>Assets/Scenes/TaoYuan.scene</c>) from the offline export
/// (<c>Export/scene/scene.json</c>) and the import manifest (<c>Export/import/scene-assets.json</c>):
/// the full node hierarchy with transforms and static flags, MeshRenderers bound to FBX sub-asset
/// meshes and generated materials by GUID, a LODGroup per LOD node, the two baked lightmap atlas
/// pages with every renderer's atlas transform, the directional light, the panorama sky material,
/// and a scene camera posed at the close reference frame.
///
/// Recorded approximations (see docs/PORT-STATUS.md): effect materials land in M5 so their
/// renderers draw nothing; per-renderer shadow flags do not exist in the engine (shadow casting
/// follows GameObject.IsStatic, set from the static-batching flag); the ReflectionProbe needs a
/// native cubemap asset path and the post Volume (ACES/LUT/Bloom) is acceptance tuning, both M3-4+.
/// </summary>
public static class SanguoSceneBuilder
{
    public const string SceneDocumentRelativePath = "Export/scene/scene.json";
    public const string OutputSceneRelativePath = "Scenes/TaoYuan.scene";
    public const string SkyShaderRelativePath = "Environment/SkyCubemap.shader";
    public const string SkyMaterialRelativePath = "Environment/SkyYuanNei.mat";
    public const string SkyYuanWaiMaterialRelativePath = "Environment/SkyYuanWai.mat";
    public const string SkyNightMaterialRelativePath = "Environment/SkyNight.mat";
    private static readonly Guid BattleVolumeProfileGuid = new("1b0f55a2-34b6-4e3c-9a74-934b238314c1");

    private const string BuiltinQuad = "Environment/Builtin/Quad.mesh";
    private const string BuiltinCube = "Environment/Builtin/Cube.mesh";
    private const string BuiltinSphere = "Environment/Builtin/Sphere.mesh";
    // Native E1.2 TextureImporter Cube GUIDs staged in Assets/Scene/Sky/ (exact jws2 cubemaps).
    private static readonly Guid SkyCubeYuanNeiGuid = StableGuid("sky", "cube", "yuannei");
    private static readonly Guid SkyCubeYuanWaiGuid = StableGuid("sky", "cube", "yuanwai");
    private static readonly Guid SkyCubeNightGuid = StableGuid("sky", "cube", "night");
    private static readonly Guid ReflectionCubeDuskGuid = new("10227a27-b48d-1d83-b543-d1291bb4855b");
    private static readonly Guid ReflectionCubeNightRainGuid = StableGuid("sky", "ibl", "night_rain");

    [MenuItem("Sanguo/Import/5 Generate Scene")]
    private static void MenuScene() => Debug.Log("[Sanguo] " + GenerateScene());

    /// <summary>The battle variant: the same scene plus the battle driver GameObject.</summary>
    public const string OutputBattleSceneRelativePath = "Scenes/TaoYuanBattle.scene";

    [MenuItem("Sanguo/Import/5b Generate Battle Scene")]
    private static void MenuBattleScene() => Debug.Log("[Sanguo] " + GenerateBattleScene());

    /// <summary>Writes TaoYuanBattle.scene — the full scene with a SanguoBattleDriver node.</summary>
    public static string GenerateBattleScene()
    {
        string rootPath = Project.Current?.RootPath ?? throw new InvalidOperationException("No project is open.");
        string assetsPath = Project.Current!.AssetsPath;

        using JsonDocument sceneDocument = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(rootPath, SceneDocumentRelativePath)));
        using JsonDocument manifestDocument = JsonDocument.Parse(
            File.ReadAllText(SanguoSceneGenerator.FullManifestPath()));
        JsonElement scene = sceneDocument.RootElement;
        JsonElement manifest = manifestDocument.RootElement;

        List<string> warnings = new();
        Guid[] skyMaterialGuids = WriteSkyMaterials(assetsPath);
        Guid skyMaterialGuid = skyMaterialGuids[0];
        Guid skyCubemapGuid = ReflectionCubeDuskGuid;
        Dictionary<string, Guid> builtinMeshes = EnsureBuiltinMeshes(assetsPath, warnings);
        Scene nativeScene = BuildScene(scene, manifest, skyMaterialGuids, skyCubemapGuid, builtinMeshes, warnings);

        // the driver lives in the game assembly, which the editor project does not reference —
        // add it by type name (the game scripts always load before the generator runs)
        Type? driverType = Type.GetType("SanGuoXEngine.Battle.SanguoBattleDriver, SanGuoXEngine.Game")
            ?? AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("SanGuoXEngine.Battle.SanguoBattleDriver"))
                .FirstOrDefault(t => t != null);
        if (driverType == null) throw new InvalidOperationException("SanguoBattleDriver type not found (game assembly not loaded).");
        GameObject driverGo = new("Battle Driver");
        nativeScene.Add(driverGo);
        driverGo.AddComponent(driverType);

        Guid sceneGuid = StableGuid("scene", "taoyuan-battle");
        SanguoHeroGenerator.WriteNative(nativeScene, OutputBattleSceneRelativePath, sceneGuid, "SceneImporter");
        int roots = 0;
        foreach (GameObject _ in nativeScene.RootObjects) roots++;
        return $"TaoYuanBattle.scene: {roots} root object(s), {warnings.Count} warning(s)";
    }

    /// <summary>Writes the sky material and the scene document. Returns a summary line.</summary>
    public static string GenerateScene()
    {
        string rootPath = Project.Current?.RootPath ?? throw new InvalidOperationException("No project is open.");
        string assetsPath = Project.Current!.AssetsPath;

        using JsonDocument sceneDocument = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(rootPath, SceneDocumentRelativePath)));
        using JsonDocument manifestDocument = JsonDocument.Parse(
            File.ReadAllText(SanguoSceneGenerator.FullManifestPath()));
        JsonElement scene = sceneDocument.RootElement;
        JsonElement manifest = manifestDocument.RootElement;

        List<string> warnings = new();
        Guid[] skyMaterialGuids = WriteSkyMaterials(assetsPath);
        Guid skyCubemapGuid = ReflectionCubeDuskGuid;

        // Builtin Quad/Cube/Sphere meshes for the renderers whose Unity mesh lives in the engine's
        // default resources; the engine has no builtin mesh library, so the builder writes them.
        Dictionary<string, Guid> builtinMeshes = EnsureBuiltinMeshes(assetsPath, warnings);

        Scene nativeScene = BuildScene(scene, manifest, skyMaterialGuids, skyCubemapGuid, builtinMeshes, warnings);

        Guid sceneGuid = StableGuid("scene", "taoyuan");
        SanguoHeroGenerator.WriteNative(nativeScene, OutputSceneRelativePath, sceneGuid, "SceneImporter");
        int roots = 0;
        foreach (GameObject _ in nativeScene.RootObjects) roots++;
        string summary = $"TaoYuan.scene: {roots} root object(s), "
            + $"{warnings.Count} warning(s)";
        foreach (string warning in warnings) summary += "\n  ! " + warning;
        return summary;
    }

    /// <summary>
    /// Surgically repairs an existing TaoYuan scene in-place while preserving all post-generation
    /// scene wiring (NavMeshSurface, NavMeshModifiers, BoxColliders, MeshColliders, PostFX effects,
    /// static flags, ForcedLevel overrides, and disabled proxy/LOD nodes):
    /// 1) Rebinds every LODGroup's L0/L1/L2 renderers strictly within its own subtree using scene.json.
    /// 2) Fixes double-scaled LODGroup.Size via ComputeUnscaledLodSize.
    /// 3) Strips MeshRenderer from Layer-31 Root/wall/ collision proxy cubes (keeping BoxCollider/NavMeshModifier).
    /// 4) Strips empty-material MeshRenderers (e.g. Root/sky) so StaticBatchRegistry stays complete.
    /// </summary>
    public static string RepairExistingScene(string sceneRelativePath)
    {
        string rootPath = Project.Current?.RootPath ?? throw new InvalidOperationException("No project is open.");
        string assetsPath = Project.Current!.AssetsPath;
        List<string> warnings = new();
        EnsureBuiltinMeshes(assetsPath, warnings);

        if (!EditorSceneManager.OpenScene(sceneRelativePath))
            throw new InvalidOperationException($"Failed to open scene '{sceneRelativePath}'.");

        Scene scene = Scene.Current ?? throw new InvalidOperationException("No active scene after OpenScene.");

        using JsonDocument sceneDocument = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(rootPath, SceneDocumentRelativePath)));
        JsonElement nodes = sceneDocument.RootElement.GetProperty("nodes");

        // Index scene.json LOD metadata by (fullPath, occurrenceIndex) to disambiguate the 49 duplicate paths.
        Dictionary<string, int> jsonCounts = new(StringComparer.Ordinal);
        Dictionary<(string Path, int Occ), (float LodWorldSize, List<List<string>> LevelRenderers)> lodSpecByKey = new();
        for (int i = 0; i < nodes.GetArrayLength(); i++)
        {
            JsonElement node = nodes[i];
            string path = node.GetProperty("path").GetString()!;
            jsonCounts.TryGetValue(path, out int occ);
            jsonCounts[path] = occ + 1;

            if (!node.TryGetProperty("lods", out JsonElement lods))
                continue;
            float lodWorldSize = node.GetProperty("lodWorldSize").GetSingle();
            List<List<string>> levels = new(lods.GetArrayLength());
            for (int lv = 0; lv < lods.GetArrayLength(); lv++)
            {
                JsonElement renderersEl = lods[lv].GetProperty("renderers");
                List<string> refs = new(renderersEl.GetArrayLength());
                for (int r = 0; r < renderersEl.GetArrayLength(); r++)
                {
                    if (renderersEl[r].GetString() is string rp && rp.Length > 0)
                        refs.Add(rp);
                }
                levels.Add(refs);
            }
            lodSpecByKey[(path, occ)] = (lodWorldSize, levels);
        }

        Dictionary<string, int> sceneCounts = new(StringComparer.Ordinal);
        Dictionary<string, MeshRenderer> rendererByPath = new(StringComparer.Ordinal);
        List<(GameObject Go, string FullPath, int Occ, LODGroup Group)> lodGroups = new();
        int removedWallMrs = 0;
        int removedEmptyMrs = 0;

        void Walk(GameObject go, string parentPath)
        {
            string fullPath = parentPath.Length == 0 ? go.Name : parentPath + "/" + go.Name;
            sceneCounts.TryGetValue(fullPath, out int occ);
            sceneCounts[fullPath] = occ + 1;

            MeshRenderer? mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (go.LayerIndex == 31 && fullPath.StartsWith("Root/wall/", StringComparison.Ordinal))
                {
                    go.RemoveComponent(mr);
                    removedWallMrs++;
                    mr = null;
                }
                else if (mr.Materials.Count == 0)
                {
                    go.RemoveComponent(mr);
                    removedEmptyMrs++;
                    mr = null;
                }
                else
                {
                    rendererByPath[fullPath] = mr;
                }
            }

            if (go.GetComponent<LODGroup>() is LODGroup group)
                lodGroups.Add((go, fullPath, occ, group));

            List<GameObject> children = go.Children;
            for (int i = 0; i < children.Count; i++)
                Walk(children[i], fullPath);
        }

        foreach (GameObject root in scene.RootObjects)
            Walk(root, string.Empty);

        int repairedGroups = 0;
        int fixedSizes = 0;
        int boundRenderers = 0;
        foreach ((GameObject go, string fullPath, int occ, LODGroup group) in lodGroups)
        {
            if (!lodSpecByKey.TryGetValue((fullPath, occ), out var spec))
                continue;

            float unscaled = ComputeUnscaledLodSize(spec.LodWorldSize, go.Transform.LossyScale);
            if (MathF.Abs(group.Size - unscaled) > 1e-4f)
            {
                group.Size = unscaled;
                fixedSizes++;
            }

            int levelCount = Math.Min(group.Levels.Count, spec.LevelRenderers.Count);
            for (int lv = 0; lv < levelCount; lv++)
            {
                LODLevel level = group.Levels[lv];
                level.Renderers.Clear();
                List<string> refs = spec.LevelRenderers[lv];
                for (int r = 0; r < refs.Count; r++)
                {
                    string rendererPath = refs[r];
                    MeshRenderer? found = ResolveLodRendererInSubtree(go, fullPath, rendererPath);
                    if (found == null)
                        rendererByPath.TryGetValue(rendererPath, out found);
                    if (found != null && !level.Renderers.Contains(found))
                    {
                        level.Renderers.Add(found);
                        boundRenderers++;
                    }
                }
            }
            repairedGroups++;
        }

        if (!EditorSceneManager.Save())
            throw new InvalidOperationException($"Failed to save repaired scene '{sceneRelativePath}'.");

        return $"{sceneRelativePath}: repairedGroups={repairedGroups}, fixedSizes={fixedSizes}, "
            + $"boundRenderers={boundRenderers}, removedWallMrs={removedWallMrs}, removedEmptyMrs={removedEmptyMrs}";
    }

    // ------------------------------------------------------------ scene assembly

    private static Scene BuildScene(JsonElement scene, JsonElement manifest, Guid[] skyMaterialGuids,
        Guid skyCubemapGuid,
        Dictionary<string, Guid> builtinMeshes, List<string> warnings)
    {
        Scene nativeScene = new() { Name = "TaoYuan" };
        Guid skyMaterialGuid = skyMaterialGuids[0];

        // Sky: the dusk panorama drawn by the custom sky material, and Unity's Skybox three-colour
        // ambient approximated with the engine's two-colour hemisphere (equator = sky/ground lerp).
        nativeScene.Skybox.Mode = Scene.SkyboxMode.Material;
        nativeScene.Skybox.CustomMaterial = new AssetRef<Material>(skyMaterialGuid);
        JsonElement ambient = scene.GetProperty("renderSettings").GetProperty("ambientSky");
        JsonElement ground = scene.GetProperty("renderSettings").GetProperty("ambientGround");
        nativeScene.Ambient.Mode = Scene.AmbientLightParams.AmbientMode.Hemisphere;
        nativeScene.Ambient.Strength = scene.GetProperty("renderSettings")
            .GetProperty("ambientIntensity").GetSingle();
        nativeScene.Ambient.SkyColor = ReadColor(ambient);
        nativeScene.Ambient.GroundColor = ReadColor(ground);

        // Unity's exported桃园 scene explicitly disables fog. XEngine's Scene default is
        // ExponentialSquared, so leaving this field untouched makes the first 100 metres of
        // the battle view wash out the rocks, bridge and skinned actors even though the source
        // scene has no fog component enabled.
        nativeScene.Fog.Mode = Scene.FogParams.FogMode.Off;

        // A real panorama-derived cubemap lets Standard consume the same dusk environment as
        // the sky instead of falling back to a flat ambient gradient for metallic characters.
        ReflectionProbe? skyProbe = null;
        if (skyCubemapGuid != Guid.Empty)
        {
            GameObject probeObject = new("TaoYuan Sky Reflection Probe");
            nativeScene.Add(probeObject);
            probeObject.Transform.Position = new Float3(0f, 180f, 0f);
            skyProbe = probeObject.AddComponent<ReflectionProbe>();
            skyProbe.Size = new Float3(4000f, 4000f, 4000f);
            skyProbe.BlendDistance = 0f;
            skyProbe.Resolution = 32;
            skyProbe.Texture = new AssetRef<Cubemap>(skyCubemapGuid);
        }

        // Baked lightmap atlas pages: color + directional lightmap + shadowmask (E1.6).
        JsonElement lightmaps = manifest.GetProperty("lightmaps");
        bool hasAnyShadowMask = false;
        for (int i = 0; i < lightmaps.GetArrayLength(); i++)
        {
            JsonElement lmEntry = lightmaps[i];
            JsonElement color = lmEntry.GetProperty("color");
            nativeScene.BakedLighting.Lightmaps.Add(new AssetRef<Texture2D>(
                Guid.Parse(color.GetProperty("guid").GetString()!)));

            if (lmEntry.TryGetProperty("dir", out JsonElement dirEl)
                && dirEl.ValueKind == JsonValueKind.Object
                && dirEl.TryGetProperty("guid", out JsonElement dirGuidEl)
                && Guid.TryParse(dirGuidEl.GetString(), out Guid dirGuid))
            {
                nativeScene.BakedLighting.DirectionalLightmaps.Add(new AssetRef<Texture2D>(dirGuid));
            }
            if (lmEntry.TryGetProperty("shadowMask", out JsonElement smEl)
                && smEl.ValueKind == JsonValueKind.Object
                && smEl.TryGetProperty("guid", out JsonElement smGuidEl)
                && Guid.TryParse(smGuidEl.GetString(), out Guid smGuid))
            {
                nativeScene.BakedLighting.ShadowMasks.Add(new AssetRef<Texture2D>(smGuid));
                hasAnyShadowMask = true;
            }
        }
        if (hasAnyShadowMask)
            nativeScene.BakedLighting.MixedLightingMode = Scene.MixedLightingMode.DistanceShadowmask;

        // Hierarchy first: every node in scene order (parents always precede children).
        Dictionary<string, GameObject> nodeByPath = new(StringComparer.Ordinal);
        Dictionary<string, MeshRenderer> rendererByPath = new(StringComparer.Ordinal);
        List<(LODLevel Level, string RendererPath, string GroupPath, GameObject GroupObject)> pendingLodRenderers = new();
        JsonElement nodes = scene.GetProperty("nodes");
        for (int i = 0; i < nodes.GetArrayLength(); i++)
            CreateNode(nodes[i], nativeScene, nodeByPath, rendererByPath, manifest, builtinMeshes,
                pendingLodRenderers, warnings);

        ResolvePendingLodRenderers(pendingLodRenderers, rendererByPath, warnings);

        // The directional light: engine lights shine along the node's -Z where Unity's shine along
        // +Z, so the node takes Unity's rotation composed with a half turn about X.
        DirectionalLight? sunLight = null;
        JsonElement lights = scene.GetProperty("lights");
        for (int i = 0; i < lights.GetArrayLength(); i++)
            sunLight ??= CreateLight(lights[i], nodeByPath);

        // The scene camera sits at the close reference frame; M3-4's capture drives it per frame.
        GameObject volumeObject = new("Sanguo Post FX");
        nativeScene.Add(volumeObject);
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.IsGlobal = true;
        volume.Priority = 100;
        volume.Profile = new AssetRef<VolumeProfile>(BattleVolumeProfileGuid);

        // Wire jws2 GlobalParamSetter parity controller (S2.1) with Lut0..5 & Preset 0 ("院内") defaults.
        GameObject globalParamGo = new("Sanguo Global Params");
        nativeScene.Add(globalParamGo);
        SanguoGlobalParamController paramCtrl = globalParamGo.AddComponent<SanguoGlobalParamController>();
        paramCtrl.ActivePresetId = 0;
        paramCtrl.SunLight = sunLight;
        paramCtrl.SkyReflectionProbe = skyProbe;
        paramCtrl.PostProcessVolume = volume;
        paramCtrl.PresetLuts = ResolveLutAssetRefs();
        paramCtrl.PresetSkyMaterials =
        [
            new AssetRef<Material>(skyMaterialGuids[0]),
            new AssetRef<Material>(skyMaterialGuids[1]),
            new AssetRef<Material>(skyMaterialGuids[2]),
        ];
        paramCtrl.PresetReflectionCubemaps =
        [
            new AssetRef<Cubemap>(ReflectionCubeDuskGuid),
            new AssetRef<Cubemap>(ReflectionCubeNightRainGuid),
        ];
        string? rootPath = Project.Current?.RootPath;
        if (!string.IsNullOrEmpty(rootPath))
        {
            string presetFullPath = Path.Combine(rootPath, SanguoGlobalParamController.DefaultPresetJsonRelativePath);
            if (File.Exists(presetFullPath))
            {
                SanguoScenePresetBundle bundle = SanguoScenePresetBundle.LoadFromFile(presetFullPath);
                paramCtrl.EnsureLoaded(bundle);
                paramCtrl.ApplyPreset(0, immediate: true);
                AttachMeshPainters(bundle, nodeByPath);
                AttachBillboards(scene, bundle, nodeByPath);
                GameObject detailGo = new("Sanguo Scene Detail Manager");
                nativeScene.Add(detailGo);
                SanguoSceneDetailManager detailMgr = detailGo.AddComponent<SanguoSceneDetailManager>();
                detailMgr.ConfigureFrom(bundle.SceneDetail);
            }
            string extrasFullPath = Path.Combine(rootPath, "Export/scene/scene-v2-extras.json");
            if (File.Exists(extrasFullPath))
            {
                using JsonDocument extrasDoc = JsonDocument.Parse(File.ReadAllText(extrasFullPath));
                AttachSceneParticles(extrasDoc.RootElement, nodeByPath, manifest);
            }
        }

        JsonElement close = scene.GetProperty("frames").GetProperty("close");
        CreateCamera(close, nativeScene);

        return nativeScene;
    }

    // Unity exports a parent LODGroup before the child renderer nodes. Resolve references after
    // the complete hierarchy exists so a valid LOD does not silently become an empty level.
    public static void ResolvePendingLodRenderers(
        List<(LODLevel Level, string RendererPath, string GroupPath)> pendingLodRenderers,
        Dictionary<string, MeshRenderer> rendererByPath,
        List<string> warnings)
    {
        foreach ((LODLevel level, string rendererPath, string groupPath) in pendingLodRenderers)
        {
            if (rendererByPath.TryGetValue(rendererPath, out MeshRenderer? renderer))
                level.Renderers.Add(renderer);
            else
                warnings.Add($"LOD renderer '{rendererPath}' was not found for group '{groupPath}'");
        }
    }

    /// <summary>
    /// Subtree-scoped LOD renderer resolution. Resolves self/descendant/sibling renderers relative to
    /// <c>GroupObject</c> first so duplicate hierarchy paths (e.g. two identically named props under
    /// the same parent) never cross-wire each other's LOD0/LOD1/LOD2 meshes.
    /// </summary>
    public static void ResolvePendingLodRenderers(
        List<(LODLevel Level, string RendererPath, string GroupPath, GameObject GroupObject)> pendingLodRenderers,
        Dictionary<string, MeshRenderer> rendererByPath,
        List<string> warnings)
    {
        foreach ((LODLevel level, string rendererPath, string groupPath, GameObject groupGo) in pendingLodRenderers)
        {
            MeshRenderer? renderer = ResolveLodRendererInSubtree(groupGo, groupPath, rendererPath);
            if (renderer == null)
                rendererByPath.TryGetValue(rendererPath, out renderer);

            if (renderer != null)
            {
                if (!level.Renderers.Contains(renderer))
                    level.Renderers.Add(renderer);
            }
            else
            {
                warnings.Add($"LOD renderer '{rendererPath}' was not found for group '{groupPath}'");
            }
        }
    }

    private static MeshRenderer? ResolveLodRendererInSubtree(GameObject groupGo, string groupPath, string rendererPath)
    {
        if (string.Equals(rendererPath, groupPath, StringComparison.Ordinal))
            return groupGo.GetComponent<MeshRenderer>();

        if (rendererPath.Length > groupPath.Length
            && rendererPath.StartsWith(groupPath, StringComparison.Ordinal)
            && rendererPath[groupPath.Length] == '/')
        {
            string relative = rendererPath[(groupPath.Length + 1)..];
            return FindDescendantRenderer(groupGo, relative);
        }

        // Handle sibling LOD references (e.g. Replaced_0 referencing sibling Replaced_1 / Replaced_2).
        int lastSlash = groupPath.LastIndexOf('/');
        if (lastSlash > 0 && groupGo.Parent != null)
        {
            string parentPrefix = groupPath[..lastSlash];
            if (rendererPath.Length > parentPrefix.Length
                && rendererPath.StartsWith(parentPrefix, StringComparison.Ordinal)
                && rendererPath[parentPrefix.Length] == '/')
            {
                string siblingRelative = rendererPath[(parentPrefix.Length + 1)..];
                return FindDescendantRenderer(groupGo.Parent, siblingRelative);
            }
        }

        return null;
    }

    private static MeshRenderer? FindDescendantRenderer(GameObject root, string relativePath)
    {
        string[] segments = relativePath.Split('/');
        return FindDescendantRendererRecursive(root, segments, 0);
    }

    private static MeshRenderer? FindDescendantRendererRecursive(GameObject current, string[] segments, int depth)
    {
        if (depth >= segments.Length)
            return current.GetComponent<MeshRenderer>();

        string targetName = segments[depth];
        List<GameObject> children = current.Children;
        for (int i = 0; i < children.Count; i++)
        {
            GameObject child = children[i];
            if (!string.Equals(child.Name, targetName, StringComparison.Ordinal))
                continue;
            MeshRenderer? found = FindDescendantRendererRecursive(child, segments, depth + 1);
            if (found != null)
                return found;
        }
        return null;
    }

    /// <summary>
    /// Unity's exported <c>lodWorldSize</c> already includes <c>lossyScale</c>; XEngine's
    /// <see cref="LODGroup.UpdateWorldValues"/> multiplies <see cref="LODGroup.Size"/> by
    /// <c>max(|lossyScale|)</c>, so divide once here to prevent double-scaling.
    /// </summary>
    public static float ComputeUnscaledLodSize(float lodWorldSize, Float3 lossyScale)
    {
        float maxScale = MathF.Max(MathF.Abs(lossyScale.X), MathF.Max(MathF.Abs(lossyScale.Y), MathF.Abs(lossyScale.Z)));
        return maxScale > 1e-4f ? lodWorldSize / maxScale : lodWorldSize;
    }

    private static void CreateNode(JsonElement node, Scene scene,
        Dictionary<string, GameObject> nodeByPath, Dictionary<string, MeshRenderer> rendererByPath,
        JsonElement manifest, Dictionary<string, Guid> builtinMeshes,
        List<(LODLevel Level, string RendererPath, string GroupPath, GameObject GroupObject)> pendingLodRenderers,
        List<string> warnings)
    {
        string path = node.GetProperty("path").GetString()!;
        int nameStart = path.LastIndexOf('/') + 1;
        GameObject go = new(path[nameStart..]) { LayerIndex = node.GetProperty("layer").GetInt32() };
        go.Enabled = node.GetProperty("active").GetBoolean();
        go.IsStatic = node.GetProperty("staticBatching").GetBoolean();

        Transform transform = go.Transform;
        transform.LocalPosition = ReadFloat3(node.GetProperty("localPosition"));
        transform.LocalRotation = ReadQuaternion(node.GetProperty("localRotation"));
        transform.LocalScale = ReadFloat3(node.GetProperty("localScale"));

        scene.Add(go);
        int parentEnd = path.LastIndexOf('/');
        if (parentEnd > 0 && nodeByPath.TryGetValue(path[..parentEnd], out GameObject? parent))
            go.SetParent(parent, worldPositionStays: false);
        nodeByPath[path] = go;

        if (node.TryGetProperty("mesh", out JsonElement mesh))
            CreateRenderer(node, go, path, rendererByPath, manifest, builtinMeshes, warnings);

        if (node.TryGetProperty("lods", out JsonElement lods))
        {
            LODGroup group = go.AddComponent<LODGroup>();
            group.Size = ComputeUnscaledLodSize(node.GetProperty("lodWorldSize").GetSingle(), go.Transform.LossyScale);
            group.LocalReferencePoint = ReadFloat3(node.GetProperty("lodReference"));
            for (int i = 0; i < lods.GetArrayLength(); i++)
            {
                JsonElement level = lods[i];
                LODLevel lodLevel = new()
                {
                    ScreenRelativeTransitionHeight = level.GetProperty("height").GetSingle(),
                    FadeTransitionWidth = level.GetProperty("fade").GetSingle(),
                };
                foreach (JsonElement rendererPath in level.GetProperty("renderers").EnumerateArray())
                {
                    string? rendererRef = rendererPath.GetString();
                    if (rendererRef != null)
                        pendingLodRenderers.Add((lodLevel, rendererRef, path, go));
                }
                group.Levels.Add(lodLevel);
            }
        }
    }

    private static void CreateRenderer(JsonElement node, GameObject go, string path,
        Dictionary<string, MeshRenderer> rendererByPath, JsonElement manifest,
        Dictionary<string, Guid> builtinMeshes, List<string> warnings)
    {
        // jws2 stores 65 solid collision-proxy cubes under Root/wall/ on Layer 31. Game Camera
        // excludes Layer 31, while SceneView renders all layers and Z-fights against real walls/rocks.
        if (go.LayerIndex == 31 && path.StartsWith("Root/wall/", StringComparison.Ordinal))
            return;

        JsonElement mesh = node.GetProperty("mesh");
        string meshPath = mesh.GetProperty("path").GetString()!;
        string meshName = mesh.GetProperty("name").GetString()!;
        Guid meshGuid;
        if (meshPath.Contains("unity default resources", StringComparison.OrdinalIgnoreCase))
        {
            if (!builtinMeshes.TryGetValue(meshName, out meshGuid))
            {
                warnings.Add($"builtin mesh '{meshName}' is not generated: {path}");
                return;
            }
        }
        else
        {
            string key = meshPath + "|" + meshName;
            if (!manifest.GetProperty("meshes").TryGetProperty(key, out JsonElement entry)
                || !entry.TryGetProperty("fbxGuid", out JsonElement fbxGuidElement)
                || fbxGuidElement.GetString() is not string fbxGuid)
            {
                warnings.Add($"mesh '{key}' has no manifest entry (SpeedTree .asset?) — renderer skipped: {path}");
                return;
            }
            meshGuid = ResolveMeshGuid(entry.GetProperty("fbx").GetString()!, entry.GetProperty("meshName").GetString()!,
                Guid.Parse(fbxGuid), path, warnings);
        }

        List<AssetRef<Material>> resolvedMaterials = new();
        bool isLod2Material = false;
        if (node.TryGetProperty("materials", out JsonElement materialsElement))
        {
            foreach (JsonElement material in materialsElement.EnumerateArray())
            {
                string materialPath = material.GetProperty("path").GetString()!;
                if (material.TryGetProperty("shader", out JsonElement shEl)
                    && string.Equals(shEl.GetString(), "Standards/S_Standard_Scene_Lod2", StringComparison.Ordinal))
                {
                    isLod2Material = true;
                }
                if (manifest.GetProperty("materials").TryGetProperty(materialPath, out JsonElement materialEntry)
                    && materialEntry.GetProperty("guid").GetString() is string materialGuid)
                {
                    resolvedMaterials.Add(new AssetRef<Material>(Guid.Parse(materialGuid)));
                }
            }
        }

        // Never attach an empty-material MeshRenderer (e.g. Root/sky whose skybox renders via Scene.Skybox):
        // empty materials draw nothing and can prevent Scene.IsStaticBatchingComplete from completing.
        if (resolvedMaterials.Count == 0)
            return;

        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.Mesh = new AssetRef<Mesh>(meshGuid);
        for (int i = 0; i < resolvedMaterials.Count; i++)
            renderer.Materials.Add(resolvedMaterials[i]);
        bool disableShadows = isLod2Material
            || path.StartsWith("Root/DynamicObject/Effect/", StringComparison.Ordinal)
            || path.StartsWith("Root/StaticObject/ReceiveShadow/", StringComparison.Ordinal)
            || path.StartsWith("Root/StaticObject/t_zxty_Terrain", StringComparison.Ordinal)
            || path.StartsWith("Root/Hid_lod0/", StringComparison.Ordinal)
            || path.StartsWith("Root/Hid_lod1/", StringComparison.Ordinal)
            || path.StartsWith("Root/wall/", StringComparison.Ordinal)
            || path.StartsWith("Root/HeightPlane", StringComparison.Ordinal)
            || string.Equals(path, "Root/sky", StringComparison.Ordinal)
            || string.Equals(path, "Root/t_zx_water01", StringComparison.Ordinal);
        if (disableShadows)
        {
            renderer.ShadowCastingMode = ShadowCastingMode.Off;
        }
        else if (node.TryGetProperty("castShadows", out JsonElement castEl) && castEl.GetString() is string castStr)
        {
            renderer.ShadowCastingMode = castStr switch
            {
                "Off" => ShadowCastingMode.Off,
                "TwoSided" => ShadowCastingMode.TwoSided,
                "ShadowsOnly" => ShadowCastingMode.ShadowsOnly,
                _ => ShadowCastingMode.On,
            };
        }
        if (node.TryGetProperty("receiveShadows", out JsonElement recvEl) && recvEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
            renderer.ReceiveShadows = recvEl.GetBoolean();
        if (node.TryGetProperty("lightmapIndex", out JsonElement lightmapIndex))
        {
            renderer.LightmapIndex = lightmapIndex.GetInt32();
            if (node.TryGetProperty("lightmapScaleOffset", out JsonElement scaleOffset))
                renderer.LightmapScaleOffset = new Float4(
                    scaleOffset[0].GetSingle(), scaleOffset[1].GetSingle(),
                    scaleOffset[2].GetSingle(), scaleOffset[3].GetSingle());
        }
        rendererByPath[path] = renderer;
    }

    private static Guid ResolveMeshGuid(string meshPath, string meshName, Guid fbxGuid,
        string rendererPath, List<string> warnings)
    {
        Guid derivedGuid = AssetEntry.DeriveSubAssetGuid(fbxGuid, meshName);
        EditorAssetBackend? backend = EditorAssetBackend.Instance;
        string projectRelativePath = meshPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
            ? meshPath["Assets/".Length..]
            : meshPath;
        AssetEntry? model = backend?.GetEntry(projectRelativePath);
        if (model == null)
            return derivedGuid;

        List<SubAssetEntry> meshSubAssets = new();
        foreach (SubAssetEntry sub in backend!.GetSubAssets(model.Guid))
        {
            if (sub.Type != typeof(Mesh))
                continue;
            if (sub.Guid == derivedGuid
                || string.Equals(sub.StableSourceId, meshName, StringComparison.Ordinal)
                || string.Equals(sub.Name, meshName, StringComparison.Ordinal)
                || sub.StableSourceId.StartsWith(meshName + "/", StringComparison.Ordinal))
                return sub.Guid;
            meshSubAssets.Add(sub);
        }

        // Older FBX imports can expose a single mesh with a binary-prefixed source id such as
        // "S\x18...Geometry/slot0". There is no ambiguity when the parent contains one mesh, so
        // use that actual imported GUID instead of leaving every scene renderer unresolved.
        if (meshSubAssets.Count == 1)
        {
            SubAssetEntry sub = meshSubAssets[0];
            warnings.Add($"mesh '{meshName}' resolved to sole imported sub-asset '{sub.Name}' for {rendererPath}");
            return sub.Guid;
        }

        if (meshSubAssets.Count > 1)
            warnings.Add($"mesh '{meshName}' has {meshSubAssets.Count} imported mesh sub-assets but no stable-name match: {rendererPath}");
        return derivedGuid;
    }

    private static DirectionalLight? CreateLight(JsonElement light, Dictionary<string, GameObject> nodeByPath)
    {
        if (light.GetProperty("type").GetString() != "Directional") return null;
        string path = light.GetProperty("path").GetString()!;
        if (!nodeByPath.TryGetValue(path, out GameObject? go)) return null;

        DirectionalLight component = go.AddComponent<DirectionalLight>();
        JsonElement color = light.GetProperty("color");
        component.Color = new Color(color[0].GetSingle(), color[1].GetSingle(),
            color[2].GetSingle(), color[3].GetSingle());
        component.Intensity = light.GetProperty("intensity").GetSingle();
        component.CastShadows = light.GetProperty("shadows").GetString() != "None";
        component.BakeMode = light.GetProperty("bakeType").GetString() == "Baked"
            ? LightBakeMode.Baked : LightBakeMode.Mixed;
        component.Cascades = DirectionalLight.CascadeCount.Four;
        component.SplitMode = DirectionalLight.CascadeSplitMode.Custom;
        component.Cascade4Splits = new Float3(0.06f, 0.20f, 0.46f);
        component.CascadeBlendWidth = 0.10f;
        component.ShadowFadeFraction = 0.15f;
        component.ShadowDistance = 85f;
        // The node record carries Unity's rotation; re-derive it from the light's own world
        // forward so the engine's -Z convention points the same way.
        JsonElement forward = light.GetProperty("forward");
        Float3 direction = -new Float3(forward[0].GetSingle(), forward[1].GetSingle(), forward[2].GetSingle());
        go.Transform.LocalRotation = Quaternion.LookRotation(direction, Float3.UnitY);
        return component;
    }

    private static void AttachMeshPainters(SanguoScenePresetBundle bundle, Dictionary<string, GameObject> nodeByPath)
    {
        List<SanguoMeshPainterData> painters = bundle.MeshPainters;
        for (int i = 0; i < painters.Count; i++)
        {
            SanguoMeshPainterData mp = painters[i];
            for (int p = 0; p < mp.ScenePaths.Count; p++)
            {
                if (!nodeByPath.TryGetValue(mp.ScenePaths[p], out GameObject? terrainGo))
                    continue;
                SanguoMeshPainter comp = terrainGo.GetComponent<SanguoMeshPainter>() ?? terrainGo.AddComponent<SanguoMeshPainter>();
                comp.ConfigureFrom(mp);
            }
        }
    }

    private static void AttachBillboards(JsonElement scene, SanguoScenePresetBundle bundle,
        Dictionary<string, GameObject> nodeByPath)
    {
        if (bundle.BillboardTemplates.Count == 0)
            return;
        JsonElement nodes = scene.GetProperty("nodes");
        for (int i = 0; i < nodes.GetArrayLength(); i++)
        {
            JsonElement node = nodes[i];
            if (!node.TryGetProperty("scripts", out JsonElement scriptsEl))
                continue;
            bool isBillboard = false;
            for (int s = 0; s < scriptsEl.GetArrayLength(); s++)
            {
                if (string.Equals(scriptsEl[s].GetString(), "RuntimeBillBoardItem", StringComparison.Ordinal))
                {
                    isBillboard = true;
                    break;
                }
            }
            if (!isBillboard)
                continue;

            string path = node.GetProperty("path").GetString()!;
            if (!nodeByPath.TryGetValue(path, out GameObject? go))
                continue;

            SanguoBillboardTemplate? template = null;
            if (node.TryGetProperty("materials", out JsonElement matsEl) && matsEl.GetArrayLength() > 0)
            {
                JsonElement firstMat = matsEl[0];
                if (firstMat.ValueKind == JsonValueKind.Object
                    && firstMat.TryGetProperty("path", out JsonElement matPathEl)
                    && matPathEl.GetString() is string matPath)
                {
                    bundle.BillboardTemplates.TryGetValue(matPath, out template);
                }
            }

            SanguoBillboardItem item = go.GetComponent<SanguoBillboardItem>() ?? go.AddComponent<SanguoBillboardItem>();
            if (template != null)
                item.ConfigureFrom(template);
        }
    }

    /// <summary>
    /// Attaches real <see cref="ParticleSystemComponent"/>s to all 125 TaoYuan scene particle nodes
    /// from the offline S0.2 extras document (Node S2.7).
    /// </summary>
    public static int AttachSceneParticles(JsonElement extrasRoot, Dictionary<string, GameObject> nodeByPath,
        JsonElement manifest)
    {
        if (!extrasRoot.TryGetProperty("particles", out JsonElement pRoot)
            || !pRoot.TryGetProperty("particles", out JsonElement pList))
            return 0;

        JsonElement manifestMaterials = manifest.TryGetProperty("materials", out JsonElement mats)
            ? mats : default;
        int attached = 0;

        for (int i = 0; i < pList.GetArrayLength(); i++)
        {
            JsonElement item = pList[i];
            string? path = item.GetProperty("path").GetString();
            if (string.IsNullOrEmpty(path) || !nodeByPath.TryGetValue(path, out GameObject? go))
                continue;
            if (!item.TryGetProperty("module", out JsonElement mod) || mod.ValueKind != JsonValueKind.Object)
                continue;

            ParticleSystemComponent ps = go.GetComponent<ParticleSystemComponent>()
                ?? go.AddComponent<ParticleSystemComponent>();
            ps.Duration = mod.TryGetProperty("duration", out JsonElement dur) ? dur.GetSingle() : 5f;
            ps.Looping = !mod.TryGetProperty("looping", out JsonElement lp) || lp.GetBoolean();
            ps.Prewarm = mod.TryGetProperty("prewarm", out JsonElement pw) && pw.GetBoolean();
            ps.PlayOnEnable = !mod.TryGetProperty("playOnAwake", out JsonElement pa) || pa.GetBoolean();
            ps.MaxParticles = Math.Clamp(
                mod.TryGetProperty("maxParticles", out JsonElement mp) ? mp.GetInt32() : 100, 1, 1000);
            ps.SimulationSpace = mod.TryGetProperty("simulationSpace", out JsonElement ss) && ss.GetInt32() == 1
                ? SimulationSpace.World : SimulationSpace.Local;

            ps.Initial.Enabled = true;
            ps.Initial.StartLifetime = ReadMinMaxCurve(mod, "startLifetime", 1f);
            ps.Initial.StartSpeed = ReadMinMaxCurve(mod, "startSpeed", 0f);
            ps.Initial.StartSize = ReadMinMaxCurve(mod, "startSize", 1f);
            ps.Initial.StartRotation = ReadMinMaxCurve(mod, "startRotation", 0f);
            if (mod.TryGetProperty("startColorMax", out JsonElement cMax) && cMax.GetArrayLength() >= 4)
            {
                Color maxCol = new(cMax[0].GetSingle(), cMax[1].GetSingle(), cMax[2].GetSingle(), cMax[3].GetSingle());
                ps.Initial.StartColor = new MinMaxGradient(maxCol);
            }

            ps.Emission.Enabled = !mod.TryGetProperty("emissionEnabled", out JsonElement ee) || ee.GetBoolean();
            ps.Emission.RateOverTime = ReadMinMaxCurve(mod, "rateOverTime", 5f);
            ps.Emission.ShapeEnabled = mod.TryGetProperty("shapeEnabled", out JsonElement se) && se.GetBoolean();
            int shapeType = mod.TryGetProperty("shapeType", out JsonElement st) ? st.GetInt32() : 4;
            ps.Emission.Shape = shapeType switch
            {
                0 or 1 or 2 => EmissionShape.Sphere,
                5 => EmissionShape.Box,
                10 => EmissionShape.Circle,
                _ => EmissionShape.Cone,
            };
            ps.Emission.Radius = mod.TryGetProperty("shapeRadius", out JsonElement sr) ? sr.GetSingle() : 1f;
            ps.Emission.ConeAngle = mod.TryGetProperty("shapeAngle", out JsonElement sa) ? sa.GetSingle() : 25f;
            if (mod.TryGetProperty("shapeScale", out JsonElement sc) && sc.GetArrayLength() >= 3)
                ps.Emission.ShapeScale = new Float3(sc[0].GetSingle(), sc[1].GetSingle(), sc[2].GetSingle());

            if (mod.TryGetProperty("bursts", out JsonElement bursts) && bursts.ValueKind == JsonValueKind.Array)
            {
                ps.Emission.Bursts.Clear();
                for (int b = 0; b < bursts.GetArrayLength(); b++)
                {
                    JsonElement burst = bursts[b];
                    float time = burst.TryGetProperty("time", out JsonElement bt) ? bt.GetSingle() : 0f;
                    int minC = 1, maxC = 1;
                    if (burst.TryGetProperty("count", out JsonElement bc) && bc.GetArrayLength() >= 2)
                    {
                        minC = Math.Max(0, (int)MathF.Round(bc[0].GetSingle()));
                        maxC = Math.Max(minC, (int)MathF.Round(bc[1].GetSingle()));
                    }
                    int cycles = burst.TryGetProperty("cycles", out JsonElement cyc) ? Math.Max(1, cyc.GetInt32()) : 1;
                    float interval = burst.TryGetProperty("interval", out JsonElement iv) ? iv.GetSingle() : 0.01f;
                    ps.Emission.Bursts.Add(new ParticleBurst
                    {
                        Time = time,
                        MinCount = minC,
                        MaxCount = maxC,
                        CycleCount = cycles,
                        RepeatInterval = interval,
                    });
                }
            }

            if (mod.TryGetProperty("textureSheetEnabled", out JsonElement uvEn) && uvEn.GetBoolean())
            {
                ps.UV.Enabled = true;
                ps.UV.TilesX = Math.Max(1, mod.TryGetProperty("tilesX", out JsonElement tx) ? tx.GetInt32() : 1);
                ps.UV.TilesY = Math.Max(1, mod.TryGetProperty("tilesY", out JsonElement ty) ? ty.GetInt32() : 1);
            }

            if (mod.TryGetProperty("renderer", out JsonElement ren) && ren.ValueKind == JsonValueKind.Object)
            {
                int rm = ren.TryGetProperty("renderMode", out JsonElement rme) ? rme.GetInt32() : 0;
                ps.RenderMode = rm == 1 ? ParticleRenderMode.StretchedBillboard : ParticleRenderMode.Billboard;
                ps.LengthScale = ren.TryGetProperty("lengthScale", out JsonElement ls) ? ls.GetSingle() : 2f;
                ps.VelocityScale = ren.TryGetProperty("velocityScale", out JsonElement vs) ? vs.GetSingle() : 0f;
            }

            // Bind the first mapped material from manifest if available.
            if (manifestMaterials.ValueKind == JsonValueKind.Object
                && item.TryGetProperty("materials", out JsonElement itemMats)
                && itemMats.GetArrayLength() > 0)
            {
                string? matPath = itemMats[0].GetString();
                if (!string.IsNullOrEmpty(matPath)
                    && manifestMaterials.TryGetProperty(matPath, out JsonElement matEntry)
                    && matEntry.TryGetProperty("guid", out JsonElement matGuidEl)
                    && Guid.TryParse(matGuidEl.GetString(), out Guid matGuid))
                {
                    ps.Material = new AssetRef<Material>(matGuid);
                }
            }

            attached++;
        }
        return attached;
    }

    private static MinMaxCurve ReadMinMaxCurve(JsonElement obj, string propName, float fallback)
    {
        if (!obj.TryGetProperty(propName, out JsonElement el) || el.ValueKind != JsonValueKind.Array || el.GetArrayLength() < 2)
            return new MinMaxCurve(fallback);
        float minV = el[0].GetSingle();
        float maxV = el[1].GetSingle();
        return MathF.Abs(maxV - minV) < 1e-5f
            ? new MinMaxCurve(maxV)
            : new MinMaxCurve { Mode = MinMaxCurveMode.Random, MinValue = minV, MaxValue = maxV };
    }

    private static AssetRef<Texture2D>[] ResolveLutAssetRefs()
    {
        EditorAssetBackend? backend = EditorAssetBackend.Instance;
        var refs = new AssetRef<Texture2D>[6];
        for (int i = 0; i < 6; i++)
        {
            AssetEntry? entry = backend?.GetEntry($"Scene/Textures/Luts/C-ZhuoXian_TaoYuan_Lut{i}.png");
            refs[i] = entry != null ? new AssetRef<Texture2D>(entry.Guid) : default;
        }
        return refs;
    }

    private static void CreateCamera(JsonElement frame, Scene scene)
    {
        GameObject go = new("Scene Camera");
        scene.Add(go);
        go.Transform.LocalPosition = ReadFloat3(frame.GetProperty("position"));
        go.Transform.LocalRotation = ReadQuaternion(frame.GetProperty("rotation"));
        Camera camera = go.AddComponent<Camera>();
        camera.FieldOfView = frame.GetProperty("fov").GetSingle();
        camera.ClearFlags = CameraClearFlags.Skybox;
        camera.HDR = true;
        // The engine default far plane is 100 m; the Unity capture used 4000 m and the scene
        // spans ~500 m, so without this every mid/panorama view far-clips its subject.
        camera.FarClipPlane = 4000f;
        // jws2 keeps its collision proxies (65 Unity-Cube meshes) on layer 31, which the game
        // camera's culling mask excludes; without the exclusion they render as solid cubes.
        LayerMask culling = camera.CullingMask;
        culling.RemoveLayer(31);
        camera.CullingMask = culling;
    }

    // ------------------------------------------------------------ sky materials (S2.2)

    private static Guid[] WriteSkyMaterials(string assetsPath)
    {
        // Preserve already-authored sky materials on disk (e.g. tuned SkyYuanNei.mat + SkyDusk.mat)
        // so scene regeneration never clobbers hand-tuned skybox properties or breaks tracked GUIDs.
        Guid? existingYuanNei = TryReadExistingAssetGuid(assetsPath, SkyMaterialRelativePath);
        Guid? existingYuanWai = TryReadExistingAssetGuid(assetsPath, SkyYuanWaiMaterialRelativePath);
        Guid? existingNight = TryReadExistingAssetGuid(assetsPath, SkyNightMaterialRelativePath);
        Guid? existingDusk = TryReadExistingAssetGuid(assetsPath, "Environment/SkyDusk.mat");

        if (existingYuanNei.HasValue)
        {
            Guid fallback = existingDusk ?? existingYuanNei.Value;
            return
            [
                existingYuanNei.Value,
                existingYuanWai ?? fallback,
                existingNight ?? fallback,
            ];
        }

        Shader? shader = null;
        AssetEntry? shaderEntry = EditorAssetBackend.Instance?.GetEntry(SkyShaderRelativePath);
        if (shaderEntry != null)
        {
            AssetRef<Shader> shaderRef = new(shaderEntry.Guid);
            shaderRef.EnsureLoaded();
            shader = shaderRef.Res;
        }
        if (shader == null)
        {
            string shaderPath = Path.Combine(assetsPath, SkyShaderRelativePath);
            shader = File.Exists(shaderPath)
                ? Shader.LoadFromFile(shaderPath)
                : throw new InvalidOperationException($"the sky shader is missing: {SkyShaderRelativePath}");
        }

        Guid yuanNei = WriteOneSkyMaterial(shader, "SkyYuanNei", SkyMaterialRelativePath,
            SkyCubeYuanNeiGuid, new Color(0.5660378f, 0.5660378f, 0.5660378f, 0.5f), 1.0f, 99f, "yuannei");
        Guid yuanWai = WriteOneSkyMaterial(shader, "SkyYuanWai", SkyYuanWaiMaterialRelativePath,
            SkyCubeYuanWaiGuid, new Color(0.5754717f, 0.5754717f, 0.5754717f, 0.5f), 1.13f, 123f, "yuanwai");
        Guid night = WriteOneSkyMaterial(shader, "SkyNight", SkyNightMaterialRelativePath,
            SkyCubeNightGuid, new Color(0.49056602f, 0.49056602f, 0.49056602f, 0.6156863f), 0.73f, 308f, "night");
        return [yuanNei, yuanWai, night];
    }

    private static Guid? TryReadExistingAssetGuid(string assetsPath, string relativePath)
    {
        string absolute = Path.Combine(assetsPath, relativePath);
        return File.Exists(absolute) ? ReadGuid(absolute + ".meta") : null;
    }

    private static Guid WriteOneSkyMaterial(Shader shader, string name, string relativePath,
        Guid cubemapGuid, Color tint, float exposure, float rotationDegrees, string guidTag)
    {
        Material material = new(shader) { Name = name };
        material.SetTextureCube("_Tex", new AssetRef<Cubemap>(cubemapGuid));
        material.SetColor("_Tint", tint);
        material.SetFloat("_Exposure", exposure);
        material.SetFloat("_Rotation", rotationDegrees);
        material.SetFloat("_SkyFogDistance", 2000f);

        Guid guid = StableGuid("material", "sky", guidTag);
        SanguoHeroGenerator.WriteNative(material, relativePath, guid, "MaterialImporter");
        return guid;
    }

    // ------------------------------------------------------------ builtin meshes

    private static Dictionary<string, Guid> EnsureBuiltinMeshes(string assetsPath, List<string> warnings)
    {
        Dictionary<string, Guid> guids = new(StringComparer.Ordinal)
        {
            // Force-rebuild Quad so its symmetric [-0.5, 0.5]^3 bounding box prevents billboard frustum popping.
            ["Quad"] = EnsureBuiltinMesh(assetsPath, "Quad", BuiltinQuad, BuildQuad, forceRebuild: true),
            ["Cube"] = EnsureBuiltinMesh(assetsPath, "Cube", BuiltinCube, BuildCube),
            ["Sphere"] = EnsureBuiltinMesh(assetsPath, "Sphere", BuiltinSphere, BuildSphere),
        };
        return guids;
    }

    private static Guid EnsureBuiltinMesh(string assetsPath, string name, string enginePath, Func<Mesh> build, bool forceRebuild = false)
    {
        string absolute = Path.Combine(assetsPath, enginePath);
        Guid guid = StableGuid("builtin", "mesh", name.ToLowerInvariant());
        if (!forceRebuild && File.Exists(absolute) && ReadGuid(absolute + ".meta") == guid)
            return guid;            // already on disk: keep the file and its guid

        Mesh mesh = build();
        mesh.Name = name;
        SanguoHeroGenerator.WriteNative(mesh, enginePath, guid, "MeshImporter");
        return guid;
    }

    private static Mesh BuildQuad()
    {
        // Vertices 4..5 are unindexed bounding vertices expanding the local AABB to [-0.5, 0.5]^3
        // so Y-billboarded trees and camera-facing VFX quads never frustum-cull pop at grazing angles.
        Mesh mesh = new()
        {
            Vertices = [new(-0.5f, -0.5f, 0f), new(0.5f, -0.5f, 0f), new(-0.5f, 0.5f, 0f), new(0.5f, 0.5f, 0f),
                new(0f, 0f, -0.5f), new(0f, 0f, 0.5f)],
            Normals = [new(0f, 0f, -1f), new(0f, 0f, -1f), new(0f, 0f, -1f), new(0f, 0f, -1f),
                new(0f, 0f, -1f), new(0f, 0f, -1f)],
            UV = [new(0f, 0f), new(1f, 0f), new(0f, 1f), new(1f, 1f),
                new(0.5f, 0.5f), new(0.5f, 0.5f)],
            Indices = [0u, 2u, 1u, 1u, 2u, 3u],
        };
        mesh.RecalculateBounds();
        mesh.Upload();
        return mesh;
    }

    private static Mesh BuildCube()
    {
        // 24 corner/face vertices like Unity's cube: 4 per face, outward normals, CCW windings.
        Float3[] faceNormals = [new(0, 0, 1), new(0, 0, -1), new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0)];
        List<Float3> vertices = [];
        List<Float3> normals = [];
        List<Float2> uvs = [];
        List<uint> indices = [];
        foreach (Float3 normal in faceNormals)
        {
            // Two in-face axes for this normal, in a winding that faces outward.
            Float3 a = MathF.Abs(normal.Z) > 0.5f ? new Float3(1, 0, 0) :
                MathF.Abs(normal.X) > 0.5f ? new Float3(0, 1, 0) : new Float3(1, 0, 0);
            Float3 b = MathF.Abs(normal.Z) > 0.5f ? new Float3(0, 1, 0) :
                MathF.Abs(normal.X) > 0.5f ? new Float3(0, 0, 1) : new Float3(0, 0, 1);
            int start = vertices.Count;
            Float3[] corners =
            [
                -a - b, a - b, a + b, -a + b,      // face corners around the centre
            ];
            foreach (Float3 corner in corners)
            {
                vertices.Add((normal + corner) * 0.5f);
                normals.Add(normal);
            }
            uvs.Add(new(0, 0)); uvs.Add(new(1, 0)); uvs.Add(new(1, 1)); uvs.Add(new(0, 1));
            indices.AddRange([(uint)start, (uint)start + 1, (uint)start + 2,
                (uint)start, (uint)start + 2, (uint)start + 3]);
        }
        Mesh mesh = new() { Vertices = [.. vertices], Normals = [.. normals], UV = [.. uvs], Indices = [.. indices] };
        mesh.RecalculateBounds();
        mesh.Upload();
        return mesh;
    }

    private static Mesh BuildSphere()
    {
        const int segments = 24, rings = 12;
        List<Float3> vertices = [];
        List<Float3> normals = [];
        List<Float2> uvs = [];
        List<uint> indices = [];
        for (int ring = 0; ring <= rings; ring++)
        {
            float phi = MathF.PI * ring / rings;
            float sinPhi = MathF.Sin(phi), cosPhi = MathF.Cos(phi);
            for (int segment = 0; segment <= segments; segment++)
            {
                float theta = 2f * MathF.PI * segment / segments;
                Float3 normal = new(sinPhi * MathF.Cos(theta), cosPhi, sinPhi * MathF.Sin(theta));
                vertices.Add(normal * 0.5f);
                normals.Add(normal);
                uvs.Add(new(segment / (float)segments, 1f - ring / (float)rings));
            }
        }
        for (int ring = 0; ring < rings; ring++)
        {
            for (int segment = 0; segment < segments; segment++)
            {
                int current = ring * (segments + 1) + segment;
                int next = current + segments + 1;
                indices.AddRange([(uint)current, (uint)next, (uint)current + 1, (uint)current + 1, (uint)next, (uint)next + 1]);
            }
        }
        Mesh mesh = new() { Vertices = [.. vertices], Normals = [.. normals], UV = [.. uvs], Indices = [.. indices] };
        mesh.RecalculateBounds();
        mesh.Upload();
        return mesh;
    }

    // ------------------------------------------------------------ small helpers

    private static Float3 ReadFloat3(JsonElement array) => new(
        array[0].GetSingle(), array[1].GetSingle(), array[2].GetSingle());

    private static Float4 ReadColor(JsonElement array) => new(
        array[0].GetSingle(), array[1].GetSingle(), array[2].GetSingle(), array[3].GetSingle());

    private static Quaternion ReadQuaternion(JsonElement array) => new(
        array[0].GetSingle(), array[1].GetSingle(), array[2].GetSingle(), array[3].GetSingle());

    /// <summary>The same deterministic scheme the offline import uses (engine_meta.stable_guid).</summary>
    private static Guid StableGuid(params string[] parts)
    {
        using MD5 md5 = MD5.Create();
        byte[] digest = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes("xengine:sanguo:" + string.Join(":", parts)));
        return new Guid(digest);
    }

    private static Guid? ReadGuid(string metaPath)
    {
        if (!File.Exists(metaPath)) return null;
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(metaPath));
        return Guid.TryParse(document.RootElement.GetProperty("guid").GetString(), out Guid guid) ? guid : null;
    }
}
