using System;
using System.Buffers.Binary;
using System.IO;

using XEngine.Vector;

namespace SanGuoXEngine.Battle;

/// <summary>
/// Runtime TaoYuan ground heightfield and walkability grid loaded directly from the
/// authored Unity <c>TerrainInfo/C-ZhuoXian_TaoYuan.bytes</c> staged at
/// <c>Assets/Data/TaoYuan/TaoYuanTerrainGrid.bytes</c> (Node S4.1).
/// Replaces legacy hardcoded <c>BaseY = 180f</c> and <c>PresentationDepthScale = 0.15f</c>.
/// </summary>
public sealed class SanguoTerrainHeightField
{
    public const int HeaderBytes = 16;
    public const int CellBytes = 7;
    public const float HeightScale = 0.001f;
    public const float DefaultFallbackY = 200f;

    private readonly byte[] _states;
    private readonly float[] _heights;

    public int XMax { get; }
    public int ZMax { get; }
    public int OffsetX { get; }
    public int OffsetZ { get; }
    public int WalkableCellCount { get; }
    public float MinWalkableHeight { get; }
    public float MaxWalkableHeight { get; }

    private SanguoTerrainHeightField(
        int xMax, int zMax, int offsetX, int offsetZ,
        byte[] states, float[] heights, int walkableCount, float minH, float maxH)
    {
        XMax = xMax;
        ZMax = zMax;
        OffsetX = offsetX;
        OffsetZ = offsetZ;
        _states = states;
        _heights = heights;
        WalkableCellCount = walkableCount;
        MinWalkableHeight = minH;
        MaxWalkableHeight = maxH;
    }

    public static SanguoTerrainHeightField LoadFromBytes(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderBytes)
            throw new InvalidDataException($"TaoYuanTerrainGrid header truncated ({data.Length} bytes).");

        int xMax = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(0, 4));
        int zMax = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4, 4));
        int offsetX = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(8, 4));
        int offsetZ = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(12, 4));

        int cellCount = xMax * zMax;
        int expected = HeaderBytes + cellCount * CellBytes;
        if (xMax <= 0 || zMax <= 0 || data.Length != expected)
            throw new InvalidDataException($"Unexpected TaoYuanTerrainGrid size {data.Length}, expected {expected} for {xMax}x{zMax}.");

        var states = new byte[cellCount];
        var heights = new float[cellCount];
        int walkable = 0;
        float minH = float.MaxValue;
        float maxH = float.MinValue;

        int off = HeaderBytes;
        for (int i = 0; i < cellCount; i++)
        {
            byte st = data[off];
            int hRaw = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(off + 3, 4));
            off += CellBytes;

            states[i] = st;
            float h = hRaw * HeightScale;
            heights[i] = h;

            if (st != 0 && hRaw > 0)
            {
                walkable++;
                if (h < minH) minH = h;
                if (h > maxH) maxH = h;
            }
        }

        if (walkable == 0)
        {
            minH = 0f;
            maxH = 0f;
        }

        return new SanguoTerrainHeightField(xMax, zMax, offsetX, offsetZ, states, heights, walkable, minH, maxH);
    }

    public static SanguoTerrainHeightField LoadFromFile(string path)
        => LoadFromBytes(File.ReadAllBytes(path));

    public static SanguoTerrainHeightField? TryLoadDefault()
    {
        string? path = FindDefaultGridPath();
        if (path == null || !File.Exists(path))
            return null;
        return LoadFromFile(path);
    }

    public static string? FindDefaultGridPath()
    {
        string[] roots = [Directory.GetCurrentDirectory(), AppContext.BaseDirectory];
        for (int r = 0; r < roots.Length; r++)
        {
            string? dir = roots[r];
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                string direct = Path.Combine(dir, "Assets", "Data", "TaoYuan", "TaoYuanTerrainGrid.bytes");
                if (File.Exists(direct)) return direct;
                string sub = Path.Combine(dir, "SanGuoXEngine", "Assets", "Data", "TaoYuan", "TaoYuanTerrainGrid.bytes");
                if (File.Exists(sub)) return sub;
                dir = Directory.GetParent(dir)?.FullName;
            }
        }
        return null;
    }

    /// <summary>Grid index uses verified X-outer, Z-inner layout (<c>x * ZMax + z</c>).</summary>
    private int CellIndex(int gx, int gz) => gx * ZMax + gz;

    private bool InBounds(int gx, int gz) => (uint)gx < (uint)XMax && (uint)gz < (uint)ZMax;

    private bool IsCellWalkable(int gx, int gz)
    {
        if (!InBounds(gx, gz)) return false;
        int idx = CellIndex(gx, gz);
        return _states[idx] != 0 && _heights[idx] > 0f;
    }

    public bool IsWalkable(float worldX, float worldZ)
    {
        int gx = (int)MathF.Floor(worldX) - OffsetX;
        int gz = (int)MathF.Floor(worldZ) - OffsetZ;
        return IsCellWalkable(gx, gz);
    }

    /// <summary>
    /// Samples smooth bilinear ground height at <c>(worldX, worldZ)</c>. Falls back to the
    /// nearest walkable neighbor within a small search radius before using <paramref name="fallbackY"/>.
    /// </summary>
    public float SampleHeight(float worldX, float worldZ, float fallbackY = DefaultFallbackY)
    {
        float fx = worldX - OffsetX;
        float fz = worldZ - OffsetZ;
        int x0 = (int)MathF.Floor(fx);
        int z0 = (int)MathF.Floor(fz);
        float tx = fx - x0;
        float tz = fz - z0;

        float sum = 0f;
        float weightSum = 0f;

        Accumulate(x0, z0, (1f - tx) * (1f - tz), ref sum, ref weightSum);
        Accumulate(x0 + 1, z0, tx * (1f - tz), ref sum, ref weightSum);
        Accumulate(x0, z0 + 1, (1f - tx) * tz, ref sum, ref weightSum);
        Accumulate(x0 + 1, z0 + 1, tx * tz, ref sum, ref weightSum);

        if (weightSum > 1e-5f)
            return sum / weightSum;

        // Nearest walkable ring search (up to 6m) for actors standing just on a curb/bridge edge.
        int cx = (int)MathF.Round(fx);
        int cz = (int)MathF.Round(fz);
        for (int radius = 1; radius <= 6; radius++)
        {
            float bestDistSq = float.MaxValue;
            float bestH = fallbackY;
            bool found = false;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    if (Math.Abs(dx) != radius && Math.Abs(dz) != radius) continue;
                    int nx = cx + dx;
                    int nz = cz + dz;
                    if (!IsCellWalkable(nx, nz)) continue;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        bestH = _heights[CellIndex(nx, nz)];
                        found = true;
                    }
                }
            }
            if (found) return bestH;
        }

        return fallbackY;
    }

    private void Accumulate(int gx, int gz, float weight, ref float sum, ref float weightSum)
    {
        if (weight <= 0f || !IsCellWalkable(gx, gz)) return;
        sum += _heights[CellIndex(gx, gz)] * weight;
        weightSum += weight;
    }

    public Float3 ResolveWorldPosition(float worldX, float worldZ, float yOffset = 0f, float fallbackY = DefaultFallbackY)
        => new(worldX, SampleHeight(worldX, worldZ, fallbackY) + yOffset, worldZ);

    /// <summary>
    /// Constrains a movement step onto walkable TaoYuan terrain cells, sliding cleanly along
    /// cliff/wall edges instead of abruptly freezing or clipping off the map.
    /// </summary>
    public (float X, float Z) ClampMoveToWalkable(float fromX, float fromZ, float desiredX, float desiredZ)
    {
        if (IsWalkable(desiredX, desiredZ))
            return (desiredX, desiredZ);

        // Axis-aligned wall slide: try keeping X or Z component independently.
        bool xOk = IsWalkable(desiredX, fromZ);
        bool zOk = IsWalkable(fromX, desiredZ);
        if (xOk && !zOk) return (desiredX, fromZ);
        if (zOk && !xOk) return (fromX, desiredZ);
        if (xOk && zOk)
        {
            return MathF.Abs(desiredX - fromX) >= MathF.Abs(desiredZ - fromZ)
                ? (desiredX, fromZ)
                : (fromX, desiredZ);
        }

        // If `from` itself was outside the grid (e.g. scripted spawn), allow moving toward walkable space.
        if (!IsWalkable(fromX, fromZ))
            return (desiredX, desiredZ);

        return (fromX, fromZ);
    }

    /// <summary>Finds the nearest walkable cell center within <paramref name="maxRadius"/> meters.</summary>
    public bool TryFindNearestWalkable(float worldX, float worldZ, int maxRadius, out float outX, out float outZ)
    {
        if (IsWalkable(worldX, worldZ))
        {
            outX = worldX;
            outZ = worldZ;
            return true;
        }

        int cx = (int)MathF.Round(worldX - OffsetX);
        int cz = (int)MathF.Round(worldZ - OffsetZ);
        for (int r = 1; r <= maxRadius; r++)
        {
            float bestDistSq = float.MaxValue;
            int bestX = 0, bestZ = 0;
            bool found = false;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dz) != r) continue;
                    int nx = cx + dx;
                    int nz = cz + dz;
                    if (!IsCellWalkable(nx, nz)) continue;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        bestX = nx;
                        bestZ = nz;
                        found = true;
                    }
                }
            }
            if (found)
            {
                outX = bestX + OffsetX + 0.5f;
                outZ = bestZ + OffsetZ + 0.5f;
                return true;
            }
        }

        outX = worldX;
        outZ = worldZ;
        return false;
    }
}
