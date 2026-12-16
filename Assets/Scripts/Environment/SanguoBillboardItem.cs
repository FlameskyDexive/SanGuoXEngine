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

    private MaterialPropertyBlock? _mpb;
    private int _lastSliceIndex = -1;
    private Float3 _lastTreePos;
    private bool _hasUploadedPos;
    private readonly List<Camera> _cameraScratch = [];

    public int LastSliceIndex => _lastSliceIndex;

    public override void OnEnable()
    {
        _lastSliceIndex = -1;
        _hasUploadedPos = false;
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
        _hasUploadedPos = false;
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
        MeshRenderer? renderer = GameObject?.GetComponent<MeshRenderer>();
        if (renderer == null)
            return false;

        Float3 treePos = Transform.Position;
        int sliceCount = UvX.Length;
        int slice = SelectAzimuthSlice(cameraPos, treePos, sliceCount);

        if (_hasUploadedPos
            && slice == _lastSliceIndex
            && MathF.Abs(treePos.X - _lastTreePos.X) < 1e-4f
            && MathF.Abs(treePos.Y - _lastTreePos.Y) < 1e-4f
            && MathF.Abs(treePos.Z - _lastTreePos.Z) < 1e-4f)
        {
            return false;
        }

        _mpb ??= new MaterialPropertyBlock();
        float ux = slice < UvX.Length ? UvX[slice] : 0f;
        float uy = slice < UvY.Length ? UvY[slice] : 0f;
        float uw = slice < UvWidth.Length ? UvWidth[slice] : 1f;

        _mpb.SetVector("_TreePosition", new Float4(treePos.X, treePos.Y, treePos.Z, 1f));
        _mpb.SetVector("_UV_Offset", new Float4(ux, uy, uw, 0f));
        _mpb.SetVector("_AddColor", new Float4(
            AddColor.X * AddColorWeight,
            AddColor.Y * AddColorWeight,
            AddColor.Z * AddColorWeight,
            1f));
        renderer.SetPropertyBlock(_mpb);

        _lastSliceIndex = slice;
        _lastTreePos = treePos;
        _hasUploadedPos = true;
        return true;
    }

    private Float3 ResolveCameraPosition()
    {
        Scene? scene = GameObject?.Scene ?? Scene.Current;
        if (scene != null)
        {
            _cameraScratch.Clear();
            scene.CollectEnabledCameras(_cameraScratch);
            if (_cameraScratch.Count > 0)
                return _cameraScratch[0].Transform.Position;
        }
        return Transform.Position + new Float3(0f, 0f, 10f);
    }
}
