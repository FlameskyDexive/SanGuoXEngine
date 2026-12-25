using System;
using System.Collections.Generic;

using XEngine.Runtime;
using XEngine.Runtime.Rendering;
using XEngine.Runtime.Resources;
using XEngine.Vector;

namespace SanGuoXEngine.SceneEnv;

/// <summary>
/// Parity component for jws2's <c>RuntimeBillBoardItem</c> (109 TaoYuan billboard trees/bamboos, Node S2.5).
/// Computes the discrete azimuth slice (0..7) from the active camera to this tree and uploads
/// <c>_TreePosition</c>, <c>_UV_Offset</c>, and <c>_AddColor</c> via a reused <see cref="MaterialPropertyBlock"/>
/// with zero per-frame heap allocations.
/// </summary>
[ExecuteAlways]
public sealed class SanguoBillboardItem : MonoBehaviour
{
    public float[] UvX = [0f];
    public float[] UvY = [0f];
    public float[] UvWidth = [1f];
    public Float4 AddColor = new(1f, 1f, 1f, 1f);
    public float AddColorWeight = 1f;

    private MeshRenderer? _cachedRenderer;
    private int _lastSliceIndex = -1;
    private bool _hasUploaded;

    private static long s_cachedCameraFrame = -1;
    private static Float3 s_cachedCameraPos;
    private static readonly List<Camera> s_cameraScratch = [];

    private readonly record struct SharedBlockKey(int Ux, int Uy, int Uw, int R, int G, int B);
    private static readonly Dictionary<SharedBlockKey, MaterialPropertyBlock> s_sharedBlocks = new(32);

    public int LastSliceIndex => _lastSliceIndex;

    public override void OnEnable()
    {
        _cachedRenderer = GameObject?.GetComponent<MeshRenderer>();
        _lastSliceIndex = -1;
        _hasUploaded = false;
        UpdateForCameraPosition(ResolveCameraPosition());
    }

    public override void LateUpdate()
    {
        UpdateForCameraPosition(ResolveCameraPosition());
    }

    public void ConfigureFrom(SanguoBillboardTemplate template)
    {
        int n = Math.Max(1, template.UvOffsets.Count);
        UvX = new float[n];
        UvY = new float[n];
        UvWidth = new float[n];
        for (int i = 0; i < template.UvOffsets.Count; i++)
        {
            UvX[i] = template.UvOffsets[i].UvX;
            UvY[i] = template.UvOffsets[i].UvY;
            UvWidth[i] = template.UvOffsets[i].UvWidth;
        }
        AddColor = SanguoScenePresetBundle.ToFloat4(template.AddColor, new Float4(1f, 1f, 1f, 1f));
        AddColorWeight = template.AddColorWeight;
        _lastSliceIndex = -1;
        _hasUploaded = false;
    }

    /// <summary>Computes the 0..(sliceCount-1) azimuth index for a camera viewing this tree on the XZ plane.</summary>
    public static int SelectAzimuthSlice(Float3 cameraPos, Float3 treePos, int sliceCount)
    {
        if (sliceCount <= 1)
            return 0;
        float dx = cameraPos.X - treePos.X;
        float dz = cameraPos.Z - treePos.Z;
        float angle = MathF.Atan2(dx, dz); // [-PI, PI]
        if (angle < 0f)
            angle += MathF.PI * 2f;
        float norm = angle / (MathF.PI * 2f);
        int idx = (int)MathF.Floor(norm * sliceCount + 0.5f) % sliceCount;
        return idx < 0 ? idx + sliceCount : idx;
    }

    public bool UpdateForCameraPosition(Float3 cameraPos)
    {
        MeshRenderer? renderer = _cachedRenderer ??= GameObject?.GetComponent<MeshRenderer>();
        if (renderer == null)
            return false;

        Float3 treePos = Transform.Position;
        int sliceCount = UvX.Length;
        int slice = SelectAzimuthSlice(cameraPos, treePos, sliceCount);

        if (_hasUploaded && slice == _lastSliceIndex)
            return false;

        float ux = slice < UvX.Length ? UvX[slice] : 0f;
        float uy = slice < UvY.Length ? UvY[slice] : 0f;
        float uw = slice < UvWidth.Length ? UvWidth[slice] : 1f;
        float r = AddColor.X * AddColorWeight;
        float g = AddColor.Y * AddColorWeight;
        float b = AddColor.Z * AddColorWeight;

        // Share one pooled MPB per (azimuth UV slice + tint) and omit per-tree _TreePosition:
        // Sanguo/BillBoard falls back to modelMat[3].xyz when _TreePosition.w <= 0.5, letting
        // all 109 billboard trees GPU-instance into <= 8..16 batches instead of 109 draws.
        SharedBlockKey key = new(
            (int)MathF.Round(ux * 10000f),
            (int)MathF.Round(uy * 10000f),
            (int)MathF.Round(uw * 10000f),
            (int)MathF.Round(r * 1000f),
            (int)MathF.Round(g * 1000f),
            (int)MathF.Round(b * 1000f));
        if (!s_sharedBlocks.TryGetValue(key, out MaterialPropertyBlock? mpb))
        {
            mpb = new MaterialPropertyBlock();
            mpb.SetVector("_UV_Offset", new Float4(ux, uy, uw, 0f));
            mpb.SetVector("_AddColor", new Float4(r, g, b, 1f));
            s_sharedBlocks[key] = mpb;
        }
        renderer.SetPropertyBlock(mpb);

        _lastSliceIndex = slice;
        _hasUploaded = true;
        return true;
    }

    private Float3 ResolveCameraPosition()
    {
        long frame = Time.FrameCount;
        if (frame > 0 && frame == s_cachedCameraFrame)
            return s_cachedCameraPos;

        Scene? scene = GameObject?.Scene ?? Scene.Current;
        if (scene != null)
        {
            s_cameraScratch.Clear();
            scene.CollectEnabledCameras(s_cameraScratch);
            if (s_cameraScratch.Count > 0)
            {
                s_cachedCameraPos = s_cameraScratch[0].Transform.Position;
                s_cachedCameraFrame = frame;
                return s_cachedCameraPos;
            }
        }
        return Transform.Position + new Float3(0f, 0f, 10f);
    }
}
