using System;

using XEngine.Runtime;
using XEngine.Runtime.Rendering;
using XEngine.Vector;

namespace SanGuoXEngine.SceneEnv;

/// <summary>
/// Parity component for jws2's <c>MeshPainter</c> on <c>t_zxty_Terrain01/02</c> (Node S2.3).
/// Packs the 4x16 per-cell terrain atlas arrays into four <see cref="Float4"/> groups each and
/// pushes them onto the owning <see cref="MeshRenderer"/> via <see cref="MaterialPropertyBlock"/>
/// so both chunks share the shader while preserving chunk-specific scales without std140 stride drift.
/// </summary>
[ExecuteAlways]
public sealed class SanguoMeshPainter : MonoBehaviour
{
    public float[] BlockScale = [25f, 12f, 18f, 20f, 22f, 22f, 20f, 18f, 22f, 22f, 12f, 22f, 22f, 1f, 1f, 1f];
    public float[] SmoothnessScale = [1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f];
    public float[] MetallicScale = [0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f];
    public float[] SpecularScale = [1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f];

    private MaterialPropertyBlock? _propertyBlock;

    public override void OnEnable()
    {
        Apply();
    }

    /// <summary>Copies array values from exported <see cref="SanguoMeshPainterData"/> and applies immediately.</summary>
    public void ConfigureFrom(SanguoMeshPainterData data)
    {
        BlockScale = Normalize16(data.BlockScale, 1f);
        SmoothnessScale = Normalize16(data.SmoothnessScale, 1f);
        MetallicScale = Normalize16(data.MetallicScale, 0f);
        SpecularScale = Normalize16(data.SpecularScale, 1f);
        Apply();
    }

    /// <summary>Uploads packed 4x4 vectors to the attached <see cref="MeshRenderer"/>.</summary>
    public bool Apply()
    {
        MeshRenderer? renderer = GameObject?.GetComponent<MeshRenderer>();
        if (renderer == null)
            return false;

        _propertyBlock ??= new MaterialPropertyBlock();
        WritePacked16(_propertyBlock, "_BlockScale", BlockScale, 1f);
        WritePacked16(_propertyBlock, "_SmoothnessScale", SmoothnessScale, 1f);
        WritePacked16(_propertyBlock, "_MetallicScale", MetallicScale, 0f);
        WritePacked16(_propertyBlock, "_SpecularScale", SpecularScale, 1f);
        renderer.SetPropertyBlock(_propertyBlock);
        return true;
    }

    public static Float4 PackGroup(float[]? values, int groupIndex, float fallback)
    {
        int b = groupIndex * 4;
        float x = values != null && b + 0 < values.Length ? values[b + 0] : fallback;
        float y = values != null && b + 1 < values.Length ? values[b + 1] : fallback;
        float z = values != null && b + 2 < values.Length ? values[b + 2] : fallback;
        float w = values != null && b + 3 < values.Length ? values[b + 3] : fallback;
        return new Float4(x, y, z, w);
    }

    private static void WritePacked16(MaterialPropertyBlock mpb, string prefix, float[]? values, float fallback)
    {
        mpb.SetVector(prefix + "0", PackGroup(values, 0, fallback));
        mpb.SetVector(prefix + "1", PackGroup(values, 1, fallback));
        mpb.SetVector(prefix + "2", PackGroup(values, 2, fallback));
        mpb.SetVector(prefix + "3", PackGroup(values, 3, fallback));
    }

    private static float[] Normalize16(float[]? src, float fallback)
    {
        var dst = new float[16];
        for (int i = 0; i < 16; i++)
            dst[i] = src != null && i < src.Length ? src[i] : fallback;
        return dst;
    }
}
