// SanGuoXEngine S0.2 true-runtime Unity gold-reference capture for C-ZhuoXian_TaoYuan.
// Instantiates jws2's real BaseCamera.prefab (PostProcessMain + Kino Bloom + ACES + Lut0..5),
// applies Desktop High quality (Beautiful / FourBones / 4-cascade shadows), applies GlobalParamSetter
// preset (default ID=0 "院内", overridable via __NAME_FILTER__ e.g. "0" or "5"), and captures 6
// camera viewpoints (close, mid, panorama, waterfall, village, boss) at 1280x720.
// The scene is opened WITHOUT saving and the editor's previous scenes & quality settings are restored.

int FrameWidth = 1280;
int FrameHeight = 720;
float FrameFov = 50f;
int PresetId = 0;
if (!string.IsNullOrEmpty("__NAME_FILTER__")) {
    int parsedPreset;
    if (int.TryParse("__NAME_FILTER__", out parsedPreset)) PresetId = parsedPreset;
}

string[] FrameNames = new string[] {
    "close", "mid", "panorama", "waterfall", "village", "boss"
};
UnityEngine.Vector3[] FramePositions = new UnityEngine.Vector3[] {
    new UnityEngine.Vector3(38f, 179f, 470f),     // close: courtyard & hero prop cluster
    new UnityEngine.Vector3(95f, 196f, 415f),     // mid: across battle field
    new UnityEngine.Vector3(300f, 280f, 330f),    // panorama: high over TaoYuan
    new UnityEngine.Vector3(78f, 184f, 520f),     // waterfall: river, waterfall & foliage
    new UnityEngine.Vector3(145f, 190f, 560f),    // village: TaoYuan village & flags
    new UnityEngine.Vector3(60f, 182f, 610f),     // boss: arena overlook
};
UnityEngine.Vector3[] FrameTargets = new UnityEngine.Vector3[] {
    new UnityEngine.Vector3(55f, 176f, 545f),
    new UnityEngine.Vector3(70f, 180f, 570f),
    new UnityEngine.Vector3(110f, 160f, 590f),
    new UnityEngine.Vector3(45f, 174f, 580f),
    new UnityEngine.Vector3(95f, 178f, 610f),
    new UnityEngine.Vector3(60f, 176f, 660f),
};

string Q4(UnityEngine.Quaternion q) { return "[" + __F(q.x) + "," + __F(q.y) + "," + __F(q.z) + "," + __F(q.w) + "]"; }
string V3(UnityEngine.Vector3 v) { return "[" + __F(v.x) + "," + __F(v.y) + "," + __F(v.z) + "]"; }

__sb.Append('{');
string scenePath = "Assets/Scenes/GameScenes/C-ZhuoXian_TaoYuan.unity";
string baseCameraPrefabPath = "Assets/Scripts/Graphics/PostEffect/Base/BaseCamera.prefab";

if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) {
    __P("captured", __B(false));
    __P("reason", __S("editor is in play mode"));
    __END();
    return __sb.ToString();
}

int openCount = UnityEditor.SceneManagement.EditorSceneManager.sceneCount;
string[] previous = new string[openCount];
bool anyDirty = false;
for (int i = 0; i < openCount; i++) {
    UnityEngine.SceneManagement.Scene open = UnityEditor.SceneManagement.EditorSceneManager.GetSceneAt(i);
    previous[i] = open.path;
    if (open.isDirty) anyDirty = true;
}
if (anyDirty) {
    __P("captured", __B(false));
    __P("reason", __S("open scene has unsaved changes"));
    __END();
    return __sb.ToString();
}

int prevQuality = UnityEngine.QualitySettings.GetQualityLevel();
int prevCascades = UnityEngine.QualitySettings.shadowCascades;
UnityEngine.SkinWeights prevWeights = UnityEngine.QualitySettings.skinWeights;
float prevLodBias = UnityEngine.QualitySettings.lodBias;

try {
    // Select Desktop High ("Beautiful" or highest available quality level) + FourBones + 4-cascade shadows
    string[] qNames = UnityEngine.QualitySettings.names;
    int targetQuality = qNames.Length - 1;
    for (int i = 0; i < qNames.Length; i++) {
        if (string.Equals(qNames[i], "Beautiful", System.StringComparison.OrdinalIgnoreCase)) {
            targetQuality = i;
            break;
        }
    }
    UnityEngine.QualitySettings.SetQualityLevel(targetQuality, true);
    UnityEngine.QualitySettings.shadowCascades = 4;
    UnityEngine.QualitySettings.skinWeights = UnityEngine.SkinWeights.FourBones;

    UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
        scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);

    // Apply GlobalParamSetter preset via reflection if present in scene
    bool appliedPreset = false;
    string presetNote = "not-found";
    UnityEngine.GameObject[] roots = scene.GetRootGameObjects();
    for (int r = 0; r < roots.Length && !appliedPreset; r++) {
        UnityEngine.MonoBehaviour[] mbs = roots[r].GetComponentsInChildren<UnityEngine.MonoBehaviour>(true);
        for (int i = 0; i < mbs.Length; i++) {
            if (mbs[i] == null) continue;
            System.Type t = mbs[i].GetType();
            if (t.Name == "GlobalParamSetter") {
                System.Reflection.MethodInfo m = t.GetMethod("SetDiffParamByID",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (m != null) {
                    System.Reflection.ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType == typeof(int)) {
                        m.Invoke(mbs[i], new object[] { PresetId });
                        appliedPreset = true;
                        presetNote = "SetDiffParamByID(" + PresetId + ")";
                    } else if (ps.Length == 2 && ps[0].ParameterType == typeof(int) && ps[1].ParameterType == typeof(bool)) {
                        m.Invoke(mbs[i], new object[] { PresetId, true });
                        appliedPreset = true;
                        presetNote = "SetDiffParamByID(" + PresetId + ", true)";
                    }
                }
                break;
            }
        }
    }

    // Instantiate real BaseCamera.prefab (PostProcessMain + BloomCB + Tonemapping) or fall back to HDR camera
    UnityEngine.GameObject camObj = null;
    UnityEngine.Camera cam = null;
    bool usedBaseCamera = false;
    UnityEngine.GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(baseCameraPrefabPath);
    if (prefab != null) {
        camObj = (UnityEngine.GameObject)UnityEngine.Object.Instantiate(prefab);
        cam = camObj.GetComponentInChildren<UnityEngine.Camera>(true);
        if (cam != null) usedBaseCamera = true;
    }
    if (cam == null) {
        camObj = new UnityEngine.GameObject("Sanguo Gold Capture Camera");
        cam = camObj.AddComponent<UnityEngine.Camera>();
        cam.clearFlags = UnityEngine.CameraClearFlags.Skybox;
        cam.allowHDR = true;
    }
    cam.fieldOfView = FrameFov;
    cam.nearClipPlane = 0.3f;
    cam.farClipPlane = 4000f;
    cam.allowHDR = true;

    UnityEngine.RenderTexture target = new UnityEngine.RenderTexture(
        FrameWidth, FrameHeight, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB);
    UnityEngine.Texture2D frame = new UnityEngine.Texture2D(FrameWidth, FrameHeight, UnityEngine.TextureFormat.RGB24, false, false);
    cam.targetTexture = target;

    string outSubDir = System.IO.Path.Combine("__OUT_DIR__", "gold_frames_preset" + PresetId);
    System.IO.Directory.CreateDirectory(outSubDir);

    System.Text.StringBuilder meta = new System.Text.StringBuilder();
    meta.Append("{\"scenePath\":").Append(__S(scenePath))
        .Append(",\"presetId\":").Append(PresetId)
        .Append(",\"appliedPreset\":").Append(__B(appliedPreset))
        .Append(",\"presetNote\":").Append(__S(presetNote))
        .Append(",\"usedBaseCamera\":").Append(__B(usedBaseCamera))
        .Append(",\"qualityLevel\":").Append(__S(UnityEngine.QualitySettings.names[UnityEngine.QualitySettings.GetQualityLevel()]))
        .Append(",\"shadowCascades\":").Append(UnityEngine.QualitySettings.shadowCascades)
        .Append(",\"skinWeights\":").Append(__S(UnityEngine.QualitySettings.skinWeights.ToString()))
        .Append(",\"lodBias\":").Append(__F(UnityEngine.QualitySettings.lodBias))
        .Append(",\"frames\":{");

    for (int i = 0; i < FrameNames.Length; i++) {
        cam.transform.position = FramePositions[i];
        cam.transform.LookAt(FrameTargets[i]);
        cam.Render();
        cam.Render();
        UnityEngine.RenderTexture.active = target;
        frame.ReadPixels(new UnityEngine.Rect(0, 0, FrameWidth, FrameHeight), 0, 0);
        frame.Apply();
        UnityEngine.RenderTexture.active = null;
        string pngName = FrameNames[i] + ".png";
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(outSubDir, pngName), frame.EncodeToPNG());
        if (i > 0) meta.Append(',');
        meta.Append(__S(FrameNames[i])).Append(":{\"file\":").Append(__S(pngName))
            .Append(",\"position\":").Append(V3(cam.transform.position))
            .Append(",\"rotation\":").Append(Q4(cam.transform.rotation))
            .Append(",\"target\":").Append(V3(FrameTargets[i]))
            .Append(",\"fov\":").Append(__F(FrameFov))
            .Append(",\"width\":").Append(FrameWidth)
            .Append(",\"height\":").Append(FrameHeight).Append('}');
    }
    meta.Append("}}");

    string metaFile = "gold_frames_preset" + PresetId + ".json";
    System.IO.File.WriteAllText(System.IO.Path.Combine("__OUT_DIR__", metaFile), meta.ToString());
    if (camObj != null) UnityEngine.Object.DestroyImmediate(camObj);
    UnityEngine.Object.DestroyImmediate(target);
    UnityEngine.Object.DestroyImmediate(frame);

    __P("captured", __B(true));
    __P("file", __S(metaFile));
    __P("presetId", PresetId.ToString());
    __P("usedBaseCamera", __B(usedBaseCamera));
    __P("frameCount", FrameNames.Length.ToString());
} catch (System.Exception e) {
    __EX("capture", e);
    __P("captured", __B(false));
} finally {
    UnityEngine.QualitySettings.SetQualityLevel(prevQuality, true);
    UnityEngine.QualitySettings.shadowCascades = prevCascades;
    UnityEngine.QualitySettings.skinWeights = prevWeights;
    UnityEngine.QualitySettings.lodBias = prevLodBias;
    try {
        bool restored = false;
        for (int i = 0; i < previous.Length; i++) {
            if (string.IsNullOrEmpty(previous[i])) continue;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(previous[i],
                restored ? UnityEditor.SceneManagement.OpenSceneMode.Additive : UnityEditor.SceneManagement.OpenSceneMode.Single);
            restored = true;
        }
        if (!restored)
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.OpenSceneMode.Single);
    } catch (System.Exception e) {
        __EX("restore", e);
    }
}
__END();
return __sb.ToString();
