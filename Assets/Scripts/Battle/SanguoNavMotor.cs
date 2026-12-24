using System;

using XEngine.Runtime.Navigation;
using XEngine.Vector;

namespace SanGuoXEngine.Battle;

/// <summary>
/// DotRecast-backed ARPG movement kernel for heroes, companions, enemies, and Boss LvBu.
/// Uses preallocated corner storage and <see cref="NavMesh.SlideMove"/> so WASD sliding,
/// click-to-move pathfinding, AI detouring, and dodge/skill displacements stay clamped to
/// the baked TaoYuan walkable surface with zero per-frame heap allocation.
/// </summary>
public sealed class SanguoNavMotor
{
    public const int MaxCorners = 64;

    private readonly Float3[] _corners = new Float3[MaxCorners];
    private readonly NavMeshPath _pathScratch = new();

    private int _cornerCount;
    private int _cornerIndex;
    private Float3 _destination;
    private float _repathTimer;
    private bool _hasLastGroundY;
    private float _lastGroundY;

    public float AgentRadius = 0.45f;
    public float CornerArriveRadius = 0.35f;
    public float RepathInterval = 0.32f;

    public bool HasPath => _cornerCount > _cornerIndex;
    public int CornerCount => _cornerCount;
    public int CurrentCornerIndex => _cornerIndex;
    public ReadOnlySpan<Float3> CurrentCorners => _corners.AsSpan(0, _cornerCount);
    public Float3 Destination => _destination;
    public bool HasLastGroundY => _hasLastGroundY;
    public float LastGroundY => _lastGroundY;
    public bool UsedNavMesh { get; private set; }

    public void ResetState(float initialGroundY = SanguoTerrainHeightField.DefaultFallbackY)
    {
        ClearPath();
        _repathTimer = 0f;
        _lastGroundY = initialGroundY;
        _hasLastGroundY = true;
        UsedNavMesh = false;
    }

    public void StaggerRepath(float initialDelaySeconds)
    {
        _repathTimer = MathF.Max(0f, initialDelaySeconds);
    }

    public void ClearPath()
    {
        _cornerCount = 0;
        _cornerIndex = 0;
    }

    /// <summary>
    /// Samples the closest walkable surface height near <paramref name="xz"/> using DotRecast
    /// first and falling back to <see cref="SanguoTerrainHeightField"/> when no NavMesh is loaded.
    /// </summary>
    public bool TrySnapToGround(
        Float2 xz,
        float hintY,
        float maxDistance,
        out Float3 snapped,
        SanguoTerrainHeightField? fallbackHeight = null)
    {
        if (NavMesh.HasNavMesh)
        {
            Float3 probe = new(xz.X, hintY, xz.Y);
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, maxDistance))
            {
                snapped = hit.Position;
                _lastGroundY = hit.Position.Y;
                _hasLastGroundY = true;
                UsedNavMesh = true;
                return true;
            }
        }

        if (fallbackHeight != null)
        {
            float y = fallbackHeight.SampleHeight(xz.X, xz.Y, hintY);
            snapped = new Float3(xz.X, y, xz.Y);
            _lastGroundY = y;
            _hasLastGroundY = true;
            UsedNavMesh = false;
            return true;
        }

        snapped = new Float3(xz.X, hintY, xz.Y);
        UsedNavMesh = false;
        return false;
    }

    /// <summary>
    /// Direct camera-relative movement along <paramref name="worldDirection"/> constrained to
    /// the NavMesh polygon surface via <see cref="NavMesh.SlideMove"/> (tangential wall slide).
    /// </summary>
    public bool MoveByDirection(
        SanguoFieldActor actor,
        Float3 worldDirection,
        float speed,
        float deltaTime,
        SanguoTerrainHeightField? fallbackHeight = null)
    {
        float lenSq = worldDirection.X * worldDirection.X + worldDirection.Z * worldDirection.Z;
        if (lenSq < 1e-6f || speed <= 0f || deltaTime <= 0f)
            return false;

        float invLen = 1f / MathF.Sqrt(lenSq);
        float dx = worldDirection.X * invLen;
        float dz = worldDirection.Z * invLen;
        float step = speed * deltaTime;
        Float3 delta = new(dx * step, 0f, dz * step);

        bool moved = ApplyRootDisplacement(actor, delta, fallbackHeight);
        TurnFacing(actor, new Float2(dx, dz), deltaTime);
        return moved;
    }

    /// <summary>
    /// Applies a raw displacement (dash, dodge roll, skill lunge, knockback) clamped onto the
    /// walkable NavMesh so characters never tunnel through air walls or walk off cliffs.
    /// </summary>
    public bool ApplyRootDisplacement(
        SanguoFieldActor actor,
        Float3 worldDelta,
        SanguoTerrainHeightField? fallbackHeight = null)
    {
        Float2 curXZ = actor.Position;
        float curY = _hasLastGroundY
            ? _lastGroundY
            : fallbackHeight?.SampleHeight(curXZ.X, curXZ.Y, SanguoTerrainHeightField.DefaultFallbackY)
                ?? SanguoTerrainHeightField.DefaultFallbackY;

        if (NavMesh.HasNavMesh)
        {
            Float3 from = new(curXZ.X, curY, curXZ.Y);
            if (NavMesh.SlideMove(from, worldDelta, AgentRadius, out Float3 resolved))
            {
                actor.Position = new Float2(resolved.X, resolved.Z);
                _lastGroundY = resolved.Y;
                _hasLastGroundY = true;
                UsedNavMesh = true;
                return Float2.LengthSquared(actor.Position - curXZ) > 1e-8f;
            }
        }

        float targetX = curXZ.X + worldDelta.X;
        float targetZ = curXZ.Y + worldDelta.Z;
        if (fallbackHeight != null)
        {
            (targetX, targetZ) = fallbackHeight.ClampMoveToWalkable(curXZ.X, curXZ.Y, targetX, targetZ);
            _lastGroundY = fallbackHeight.SampleHeight(targetX, targetZ, curY);
            _hasLastGroundY = true;
        }

        actor.Position = new Float2(targetX, targetZ);
        UsedNavMesh = false;
        return Float2.LengthSquared(actor.Position - curXZ) > 1e-8f;
    }

    /// <summary>
    /// Computes a DotRecast path to <paramref name="worldTarget"/> into the preallocated corner
    /// buffer. Returns true when at least one navigable waypoint is produced.
    /// </summary>
    public bool SetNavDestination(
        SanguoFieldActor actor,
        Float3 worldTarget,
        float sampleRadius = 4f,
        SanguoTerrainHeightField? fallbackHeight = null)
    {
        ClearPath();

        float startY = _hasLastGroundY
            ? _lastGroundY
            : fallbackHeight?.SampleHeight(actor.Position.X, actor.Position.Y, worldTarget.Y)
                ?? worldTarget.Y;
        Float3 startWorld = new(actor.Position.X, startY, actor.Position.Y);

        if (!NavMesh.HasNavMesh)
        {
            _corners[0] = startWorld;
            _corners[1] = worldTarget;
            _cornerCount = 2;
            _cornerIndex = 1;
            _destination = worldTarget;
            UsedNavMesh = false;
            return true;
        }

        Float3 targetPos = worldTarget;
        if (NavMesh.SamplePosition(worldTarget, out NavMeshHit endHit, sampleRadius))
            targetPos = endHit.Position;
        else
            return false;

        if (!NavMesh.CalculatePath(startWorld, targetPos, _pathScratch) || _pathScratch.CornerCount <= 0)
            return false;

        int count = Math.Min(_pathScratch.CornerCount, MaxCorners);
        for (int i = 0; i < count; i++)
            _corners[i] = _pathScratch[i];

        _cornerCount = count;
        _destination = _corners[count - 1];
        _cornerIndex = 0;
        UsedNavMesh = true;

        float arriveSq = CornerArriveRadius * CornerArriveRadius;
        while (_cornerIndex < _cornerCount - 1)
        {
            Float3 c = _corners[_cornerIndex];
            float dx = c.X - actor.Position.X;
            float dz = c.Z - actor.Position.Y;
            if (dx * dx + dz * dz <= arriveSq)
                _cornerIndex++;
            else
                break;
        }

        return HasPath;
    }

    /// <summary>
    /// Advances along the currently stored NavMesh path corners using surface-clamped sliding.
    /// Returns true while still moving toward the destination.
    /// </summary>
    public bool AdvancePath(
        SanguoFieldActor actor,
        float speed,
        float deltaTime,
        SanguoTerrainHeightField? fallbackHeight = null)
    {
        if (!HasPath || speed <= 0f || deltaTime <= 0f)
            return false;

        float arriveSq = CornerArriveRadius * CornerArriveRadius;
        while (_cornerIndex < _cornerCount)
        {
            Float3 corner = _corners[_cornerIndex];
            float dx = corner.X - actor.Position.X;
            float dz = corner.Z - actor.Position.Y;
            float distSq = dx * dx + dz * dz;
            if (distSq <= arriveSq)
            {
                _cornerIndex++;
                continue;
            }

            float dist = MathF.Sqrt(distSq);
            float step = MathF.Min(speed * deltaTime, dist);
            Float3 delta = new(dx / dist * step, 0f, dz / dist * step);
            ApplyRootDisplacement(actor, delta, fallbackHeight);
            TurnFacing(actor, new Float2(dx / dist, dz / dist), deltaTime);
            return HasPath;
        }

        ClearPath();
        return false;
    }

    /// <summary>
    /// Throttled AI chase helper: recomputes a DotRecast path every <see cref="RepathInterval"/>
    /// seconds and smoothly steers around air walls and obstacles while stopping at
    /// <paramref name="stopDistance"/> from the target.
    /// </summary>
    public bool TickAiChase(
        SanguoFieldActor actor,
        Float2 targetXZ,
        float targetY,
        float speed,
        float stopDistance,
        float deltaTime,
        SanguoTerrainHeightField? fallbackHeight = null,
        Float2 softSeparationXZ = default)
    {
        Float2 toTarget = targetXZ - actor.Position;
        float distSq = Float2.LengthSquared(toTarget);
        if (distSq <= stopDistance * stopDistance)
        {
            ClearPath();
            actor.Motor.Stop();
            return false;
        }

        _repathTimer -= deltaTime;
        if (_repathTimer <= 0f || !HasPath)
        {
            _repathTimer = MathF.Max(0.15f, RepathInterval);
            Float3 targetWorld = new(targetXZ.X, targetY, targetXZ.Y);
            _ = SetNavDestination(actor, targetWorld, sampleRadius: 4f, fallbackHeight);
        }

        if (HasPath)
        {
            bool moving = AdvancePath(actor, speed, deltaTime, fallbackHeight);
            if (Float2.LengthSquared(softSeparationXZ) > 1e-6f)
            {
                Float3 sepDelta = new(softSeparationXZ.X * deltaTime, 0f, softSeparationXZ.Y * deltaTime);
                ApplyRootDisplacement(actor, sepDelta, fallbackHeight);
            }
            return moving;
        }

        // Direct fallback slide if target was outside sampled radius.
        float invLen = 1f / MathF.Sqrt(MathF.Max(1e-6f, distSq));
        Float3 dir = new(toTarget.X * invLen + softSeparationXZ.X * 0.25f, 0f, toTarget.Y * invLen + softSeparationXZ.Y * 0.25f);
        return MoveByDirection(actor, dir, speed, deltaTime, fallbackHeight);
    }

    private static void TurnFacing(SanguoFieldActor actor, Float2 direction, float deltaTime)
    {
        float targetLenSq = Float2.LengthSquared(direction);
        if (targetLenSq < 1e-6f) return;

        Float2 target = direction / MathF.Sqrt(targetLenSq);
        Float2 current = actor.Facing;
        float curLenSq = Float2.LengthSquared(current);
        if (curLenSq < 1e-6f)
        {
            actor.Motor.Facing = target;
            return;
        }

        current /= MathF.Sqrt(curLenSq);
        float cross = current.X * target.Y - current.Y * target.X;
        float dot = Math.Clamp(Float2.Dot(current, target), -1f, 1f);
        float angle = MathF.Atan2(MathF.Abs(cross), dot);
        if (angle < 1e-3f)
        {
            actor.Motor.Facing = target;
            return;
        }

        float step = MathF.Min(actor.Motor.TurnSpeedRadians * deltaTime, angle);
        float sign = cross >= 0f ? 1f : -1f;
        float cos = MathF.Cos(step);
        float sin = MathF.Sin(step) * sign;
        actor.Motor.Facing = new Float2(current.X * cos - current.Y * sin, current.X * sin + current.Y * cos);
    }
}
