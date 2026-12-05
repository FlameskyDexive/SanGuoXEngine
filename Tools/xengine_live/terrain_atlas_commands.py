"""Build matching terrain screenshot commands for any isolated SanGuo editor project."""

import argparse
import json
from pathlib import Path
import shutil


FIXTURES = Path(__file__).with_name("fixtures") / "taoyuan-camera-fixtures.json"

OPEN_SCENE = """
var manager = System.Type.GetType("XEngine.Editor.GUI.SceneView.EditorSceneManager, XEngine.Editor", true);
var open = manager.GetMethod("OpenScene", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
if (!(bool)open.Invoke(null, new object[] { %s })) throw new System.Exception("Could not open scene");
return XEngine.Runtime.Resources.Scene.Current.Name;
"""

PROJECT_READY = """
var app = XEngine.Editor.Core.EditorApplication.Instance;
var progress = app.GetType().Assembly.GetType("XEngine.Editor.GUI.ProjectOpenProgress");
var fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
bool opening = (bool)progress.GetProperty("IsActive").GetValue(null);
bool intro = (bool)app.GetType().GetField("_introClosing", fields).GetValue(app);
return !opening && !intro && XEngine.Editor.Projects.Project.Current != null ? "project-ready" : "project-opening";
"""

ENTER_PLAY = """
var app = XEngine.Editor.Core.EditorApplication.Instance;
app.OpenPanel(typeof(XEngine.Editor.GUI.Panels.GameViewPanel));
app.EnterPlayMode();
return "entered Play";
"""

NATIVE_GAME_VIEW = """
var panel = XEngine.Editor.GUI.Panels.GameViewPanel.ActiveInstance ?? throw new System.Exception("GameView is not open");
var type = panel.GetType();
var fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
type.GetField("_resolutionIndex", fields).SetValue(panel, 9);
type.GetField("_zoom", fields).SetValue(panel, 1f);
type.GetField("_scaleFollowsDefault", fields).SetValue(panel, false);
type.GetField("_scaleRangeInitialized", fields).SetValue(panel, true);
panel.RequestRender();
return "GameView HD 1280x720, scale 1.0";
"""

SET_POSE = """
if (!XEngine.Runtime.Application.IsPlaying) throw new System.Exception("Play mode is not active");
var scene = XEngine.Runtime.Resources.Scene.Current;
XEngine.Runtime.Camera camera = null;
foreach (var go in scene.AllObjects)
    if (go.Name == "Scene Camera")
        foreach (var component in go.GetComponents())
            if (component is XEngine.Runtime.Camera match) camera = match;
if (camera == null) throw new System.Exception("Authored camera is missing");
camera.Transform.Position = new XEngine.Vector.Float3(%s);
camera.Transform.Rotation = new XEngine.Vector.Quaternion(%s);
camera.NearClipPlane = 0.3f;
camera.FarClipPlane = 4000f;
camera.FieldOfView = %s;
camera.RenderScale = 1f;
XEngine.Runtime.Rendering.QualitySettings.LodBias = 0.4f;
XEngine.Editor.GUI.Panels.GameViewPanel.ActiveInstance.RequestRender();
return new { position = camera.Transform.Position.ToString(), rotation = camera.Transform.Rotation.ToString(),
    camera.FieldOfView, camera.NearClipPlane, camera.FarClipPlane, camera.RenderScale, lodBias = 0.4f };
"""

DISPLAY = """
var d = XEngine.Editor.GUI.Panels.GameViewPanel.ActiveInstance.GetDisplayDiagnostics();
if (!XEngine.Runtime.Application.IsPlaying || !d.HasRenderTarget || d.RenderTargetWidth != 1280 ||
    d.RenderTargetHeight != 720 || System.Math.Abs(d.Scale - 1f) > 0.0001f)
    throw new System.Exception("Expected live native 1280x720 GameView. Got " + d.ToString());
return System.Text.Json.JsonSerializer.Serialize(d);
"""

AUDIT = """
var scene = XEngine.Runtime.Resources.Scene.Current;
var result = new System.Collections.Generic.List<object>();
foreach (var go in scene.AllObjects)
{
    if (go.Name != "t_zxty_Terrain01" && go.Name != "t_zxty_Terrain02") continue;
    foreach (var component in go.GetComponents())
    {
        if (component is not XEngine.Runtime.MeshRenderer r) continue;
        var mesh = r.Mesh;
        mesh.EnsureLoaded();
        var materialRef = r.Materials[0];
        materialRef.EnsureLoaded();
        var material = materialRef.Res;
        if (mesh.Res == null || material == null) throw new System.Exception("Terrain renderer unresolved: " + go.Name);
        var shaderRef = material.ShaderRef;
        shaderRef.EnsureLoaded();
        if (shaderRef.Res == null) throw new System.Exception("Terrain shader unresolved: " + go.Name);
        var bindings = new System.Collections.Generic.List<object>();
        foreach (var slot in new[] {"_MainTex", "_NormalTex", "_IndexTex", "_BlendTex"})
        {
            var binding = material._properties.GetTextureRef(slot);
            binding.EnsureLoaded();
            var texture = binding.Res;
            bindings.Add(new { slot, guid = binding.AssetID, width = texture?.Width, height = texture?.Height,
                min = texture?.MinFilter.ToString(), mag = texture?.MagFilter.ToString(), srgb = texture?.Srgb,
                format = texture?.ImageFormat.ToString(), mipBias = texture?.MipBias, aniso = texture?.AnisoLevel });
        }
        result.Add(new { name = go.Name, mesh = mesh.Res.Name, mesh.Res.HasUV2, r.LightmapIndex,
            lightmapScaleOffset = r.LightmapScaleOffset.ToString(), material = material.Name,
            shader = shaderRef.Res.Name, shaderId = shaderRef.AssetID, bindings });
    }
}
if (result.Count != 2) throw new System.Exception("Expected two terrain renderers, found " + result.Count);
return System.Text.Json.JsonSerializer.Serialize(result);
"""

SET_SURFACE = """
var atlas = %s;
var shader = new XEngine.Runtime.AssetRef<XEngine.Runtime.Resources.Shader>(new System.Guid("52e7d27c-cf8e-e9e5-7a63-8d58ec849b45"));
if (atlas) shader.EnsureLoaded();
var chosen = atlas ? shader.Res : XEngine.Runtime.Resources.Shader.LoadDefault(XEngine.Runtime.Resources.DefaultShader.Standard);
if (chosen == null) throw new System.Exception("Comparison shader was not loaded");
var scene = XEngine.Runtime.Resources.Scene.Current;
int changed = 0;
foreach (var go in scene.AllObjects)
{
    if (go.Name != "t_zxty_Terrain01" && go.Name != "t_zxty_Terrain02") continue;
    foreach (var component in go.GetComponents())
    {
        if (component is not XEngine.Runtime.MeshRenderer mr) continue;
        var reference = mr.Materials[0];
        reference.EnsureLoaded();
        var material = reference.Res;
        if (material == null) throw new System.Exception("Terrain material was not loaded");
        var diffuse = material._properties.GetTextureRef("_MainTex");
        var normal = material._properties.GetTextureRef("_NormalTex");
        material.Shader = chosen;
        material.SetTexture("_MainTex", diffuse);
        material.SetTexture("_NormalTex", normal);
        material.SetFloat("_Cull", 0f);
        material.SetFloat("_AlphaClip", 0f);
        if (atlas)
        {
            material.SetTexture("_IndexTex", new XEngine.Runtime.AssetRef<XEngine.Runtime.Resources.Texture2D>(new System.Guid("fccf6fa5-bfd4-479d-8f72-01cd84cc4a7a")));
            material.SetTexture("_BlendTex", new XEngine.Runtime.AssetRef<XEngine.Runtime.Resources.Texture2D>(new System.Guid("5fae1ce3-7500-e20e-9fe8-9f73e42c3dd4")));
        }
        changed++;
    }
}
if (changed != 2) throw new System.Exception("Expected two materials, changed " + changed);
XEngine.Editor.GUI.Panels.GameViewPanel.ActiveInstance.RequestRender();
return new { atlas, changed, shader = chosen.Name };
"""

FRAME_AUDIT = """
var capture = XEngine.Runtime.Rendering.FrameDebugger.LastCapture;
if (capture == null) throw new System.Exception("Terrain frame capture missing");
var result = new System.Collections.Generic.List<object>();
foreach (var leaf in capture.LeafEvents)
{
    var draw = leaf.Annotation;
    if (draw == null || (!draw.MeshName.Contains("t_zxty_Terrain") && !draw.MaterialName.Contains("taoyuan01_terrain") &&
        !draw.MaterialName.Contains("taoyuan01_01_terrain"))) continue;
    var state = XEngine.Runtime.Rendering.GpuStateRebuilder.Rebuild(capture, leaf.Index);
    var materialTextures = new System.Collections.Generic.Dictionary<string, System.Guid>();
    foreach (var slot in new[] {"_MainTex", "_NormalTex", "_IndexTex", "_BlendTex"})
        if (state.MaterialProperties?.HasTexture(slot) == true)
            materialTextures[slot] = state.MaterialProperties.GetTextureRef(slot).AssetID;
    result.Add(new { leaf.Index, draw.MeshName, draw.MaterialName, draw.ShaderName, draw.PassName, draw.ObjectName,
        state.IndexCount, state.InstanceCount, state.UniformTextures, state.UniformInts, state.UniformVec4,
        materialTextures, giMode = state.InstanceProperties?.GetInt("_GIMode"),
        lightmapScaleOffset = state.InstanceProperties?.GetVector4("_LightmapScaleOffset").ToString() });
}
return System.Text.Json.JsonSerializer.Serialize(result);
"""

GPU_SAMPLE = """
var timer = XEngine.Runtime.Graphics.LastGpuTimestampFrame;
var frame = XEngine.Runtime.Rendering.RenderStats.Last;
if (!XEngine.Runtime.Application.IsPaused || timer == null)
    throw new System.Exception("Expected an active GPU timestamp at the paused fixed pose");
return System.Text.Json.JsonSerializer.Serialize(new { timer.Value.FrameId, gpuMs = timer.Value.DurationMs,
    frame.FrameTimeMs, frame.DrawCalls, frame.InstancedDrawCalls, frame.ShadowDrawCalls, frame.ShadowPasses });
"""


def eval_command(tag, code):
    return {"tool": "runtime_eval", "tag": tag, "args": {"code": code}}


def float_list(values):
    return ", ".join(f"{value}f" for value in values)


def gameview_commands(compare_standard, frame_debugger, perf_panorama):
    fixtures = json.loads(FIXTURES.read_text(encoding="utf-8"))["fixtures"]
    commands = [{"waitCompile": 300}, {
        "tag": "project-ready", "timeout": 900,
        "until": {"tool": "runtime_eval", "args": {"code": PROJECT_READY}, "contains": "project-ready", "every": 5},
    }]

    def open_play(scene):
        commands.extend([
            eval_command("open-" + scene, OPEN_SCENE % json.dumps(f"Scenes/{scene}.scene")),
            eval_command("enter-" + scene, ENTER_PLAY),
            {"delay": 15},
            eval_command("native-gameview", NATIVE_GAME_VIEW),
            eval_command("terrain-bindings-" + scene, AUDIT),
            {"tool": "runtime_state", "tag": "live-state-" + scene},
        ])

    def screenshot(label):
        commands.extend([
            eval_command(label + "-display", DISPLAY),
            {"tool": "runtime_stats", "tag": label + "-stats"},
            {"tool": "runtime_screenshot", "tag": label + "-png"},
        ])

    def scene_pose(label):
        fixture = next(item for item in fixtures if item["name"] == label + "-authored")
        return SET_POSE % (float_list(fixture["position"]), float_list(fixture["rotation"]), f'{fixture["fov"]}f')

    def variants():
        if not compare_standard:
            yield ""
            return
        for label, value in (("standard-", "false"), ("atlas-", "true")):
            commands.append(eval_command(label + "set-surface", SET_SURFACE % value))
            commands.append({"delay": 4})
            commands.append(eval_command(label + "verify-bindings", AUDIT))
            yield label

    def terrain_frame():
        commands.extend([
            {"tool": "runtime_frame_debug", "tag": "enable-frame-debugger", "args": {"action": "enable"}},
            {"delay": 4},
            {"tool": "runtime_frame_debug", "tag": "frame-tree", "args": {"action": "status"}},
            eval_command("terrain-draws", FRAME_AUDIT),
            {"tool": "runtime_frame_debug", "tag": "disable-frame-debugger", "args": {"action": "disable"}},
            eval_command("resume-scene", "XEngine.Runtime.Application.IsPaused = false; return true;"),
        ])

    open_play("TaoYuan")
    if perf_panorama:
        commands.extend([
            eval_command("panorama-pose", scene_pose("panorama")),
            eval_command("freeze-panorama", "XEngine.Runtime.Application.IsPaused = true; return true;"),
            {"delay": 20},
            eval_command("warm-standard", SET_SURFACE % "false"),
            {"delay": 20},
        ])
        for pair in range(1, 4):
            for name, value in (("standard", "false"), ("atlas", "true")):
                label = f"pano-{pair}-{name}"
                commands.extend([eval_command(label + "-set-surface", SET_SURFACE % value), {"delay": 12}])
                for sample in range(1, 13):
                    commands.extend([{"delay": 0.75}, eval_command(f"{label}-gpu-{sample}", GPU_SAMPLE)])
                commands.append({"tool": "runtime_stats", "tag": label + "-stats"})
                if pair == 3:
                    screenshot(label)
        commands.extend([
            eval_command("resume", "XEngine.Runtime.Application.IsPaused = false; return true;"),
            {"tool": "runtime_logs", "tag": "warnings", "args": {"minimumSeverity": "Warning"}},
            {"tool": "runtime_playmode", "tag": "exit-taoyuan", "args": {"action": "exit"}},
        ])
        return commands

    for variant in variants():
        for label in ("close", "mid", "panorama"):
            commands.extend([eval_command(variant + label + "-pose", scene_pose(label)), {"delay": 4}])
            screenshot(variant + label)
            if frame_debugger and variant in ("", "atlas-") and label == "close":
                terrain_frame()
    commands.append({"tool": "runtime_playmode", "tag": "exit-taoyuan", "args": {"action": "exit"}})

    open_play("TaoYuanBattle")
    if compare_standard:
        commands.append(eval_command("freeze-battle-pose", "XEngine.Runtime.Application.IsPaused = true; return true;"))
    for variant in variants():
        screenshot(variant + "battle")
    commands.extend([
        eval_command("resume", "XEngine.Runtime.Application.IsPaused = false; return true;"),
        {"tool": "runtime_logs", "tag": "warnings", "args": {"minimumSeverity": "Warning"}},
        {"tool": "runtime_playmode", "tag": "exit-battle", "args": {"action": "exit"}},
    ])
    return commands


def collect_screenshots(results, output, suffix):
    for entry in json.loads(results.read_text(encoding="utf-8")):
        if not entry["tag"].endswith("-png"):
            continue
        data = json.loads(entry.get("text", "{}"))
        if not data.get("path") or (data.get("width"), data.get("height")) != (1280, 720):
            raise ValueError(f"{entry['tag']}: expected a live HD screenshot, got {data}")
        target = output / f"{entry['tag'].removesuffix('-png')}-{suffix}.png"
        shutil.copyfile(data["path"], target)
        print(target)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("suffix", help="label for the capture such as baseline-d3d12")
    parser.add_argument("--compare-standard", action="store_true", help="capture a reversible Standard vs terrain atlas comparison in one play session")
    parser.add_argument("--frame-debugger", action="store_true", help="also capture GPU draws and resource bindings")
    parser.add_argument("--perf-panorama", action="store_true", help="alternate three warm Standard/Atlas pairs at the paused panorama pose")
    parser.add_argument("--collect", type=Path, help="copy captures from an existing MCP results file")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    if args.collect:
        collect_screenshots(args.collect, output, args.suffix)
        return
    commands = output / f"commands-{args.suffix}.json"
    commands.write_text(json.dumps(gameview_commands(args.compare_standard, args.frame_debugger, args.perf_panorama),
                                    indent=2) + "\n", encoding="utf-8")
    print(commands)


if __name__ == "__main__":
    main()
