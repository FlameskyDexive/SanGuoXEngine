using System;

using XEngine.CameraRig;
using XEngine.Vector;

namespace SanGuoXEngine.Battle;

/// <summary>Camera control mode matching jws2 CameraSym_Pattern.</summary>
public enum SanguoCameraMode
{
    Free = 0,
    Limit = 1,
}

/// <summary>
/// Pure RPG third-person follow camera controller aligned to jws2 LevelCamera_101101.prefab:
/// FollowOffset = (0, 5.84, -6.95), FieldOfView = 50°, Free/Limit modes, right-drag orbit
/// (Yaw 360°, Pitch 18°–55°), scroll zoom (5.5–13.0m), recenter, movement look-ahead,
/// Boss TargetGroup framing blend, obstacle pullback hook, and skill FOV punch.
/// Zero LINQ and zero per-frame allocations.
/// </summary>
public sealed class SanguoRpgCameraController
{
    /// <summary>Authored jws2 LevelCamera_101101.prefab follow offset.</summary>
    public static readonly Float3 Jws2FollowOffset = new(0f, 5.84f, -6.95f);

    public const float DefaultFieldOfView = 50f;
    public const float DefaultDistance = 9.078552f; // sqrt(5.84^2 + 6.95^2)
    public const float DefaultPitchDegrees = 40.0414f; // atan2(5.84, 6.95) * 180 / PI
    public const float DefaultYawDegrees = 0f; // camera sits at +Z looking down -Z (TaoYuan opening lane)

    public const float MinPitchDegrees = 18f;
    public const float MaxPitchDegrees = 55f;
    public const float MinDistance = 5.5f;
    public const float MaxDistance = 13.0f;

    public const float RightDragThresholdPixels = 8f;
    public const float RightClickMaxDurationSeconds = 0.28f;

    public SanguoCameraMode Mode = SanguoCameraMode.Free;

    public float YawDegrees = DefaultYawDegrees;
    public float PitchDegrees = DefaultPitchDegrees;
    public float Distance = DefaultDistance;

    public float TargetYawDegrees = DefaultYawDegrees;
    public float TargetPitchDegrees = DefaultPitchDegrees;
    public float TargetDistance = DefaultDistance;

    public float OrbitSensitivity = 0.28f;
    public float ZoomSensitivity = 0.9f;
    public float FollowDampingXZ = 9.5f;
    public float FollowDampingY = 5.5f;
    public float OrbitDamping = 14f;
    public float LookAheadMaxDistance = 1.05f;
    public float LookAheadDamping = 4.5f;
    public float TargetHeightOffset = 1.35f;

    public float BaseFieldOfView = DefaultFieldOfView;
    public float CurrentFieldOfView { get; private set; } = DefaultFieldOfView;

    private Float3 _smoothedFocus;
    private Float3 _smoothedPosition;
    private Float3 _lookAheadOffset;
    private Float3 _lastLeaderWorld;
    private bool _initialized;
    private bool _recentering;

    private float _fovPunchAmount;
    private float _fovPunchRemaining;
    private float _fovPunchDuration;

    private bool _rightButtonHeld;
    private float _rightHeldTime;
    private float _rightDragAccumPixels;

    public Float3 CurrentPosition => _smoothedPosition;
    public Float3 CurrentFocus => _smoothedFocus;

    /// <summary>Unit horizontal camera forward vector projected onto XZ (used for WASD forward).</summary>
    public Float3 CameraForwardXZ
    {
        get
        {
            float yawRad = YawDegrees * (MathF.PI / 180f);
            // At yaw = 0 camera sits at +Z looking toward -Z.
            return new Float3(-MathF.Sin(yawRad), 0f, -MathF.Cos(yawRad));
        }
    }

    /// <summary>Unit horizontal camera right vector projected onto XZ (used for WASD strafing).</summary>
    public Float3 CameraRightXZ
    {
        get
        {
            Float3 fwd = CameraForwardXZ;
            // forward x up = (fz, 0, -fx)? Wait: (0,0,-1) x (0,1,0) = (1, 0, 0).
            return new Float3(-fwd.Z, 0f, fwd.X);
        }
    }

    /// <summary>Current uncollided camera offset vector relative to focus point.</summary>
    public Float3 DesiredOffset
    {
        get
        {
            float yawRad = YawDegrees * (MathF.PI / 180f);
            float pitchRad = PitchDegrees * (MathF.PI / 180f);
            float cosPitch = MathF.Cos(pitchRad);
            return new Float3(
                MathF.Sin(yawRad) * cosPitch * Distance,
                MathF.Sin(pitchRad) * Distance,
                MathF.Cos(yawRad) * cosPitch * Distance);
        }
    }

    public void Reset(Float3 focusWorld)
    {
        YawDegrees = DefaultYawDegrees;
        PitchDegrees = DefaultPitchDegrees;
        Distance = DefaultDistance;
        TargetYawDegrees = DefaultYawDegrees;
        TargetPitchDegrees = DefaultPitchDegrees;
        TargetDistance = DefaultDistance;
        CurrentFieldOfView = BaseFieldOfView;
        _fovPunchAmount = 0f;
        _fovPunchRemaining = 0f;
        _fovPunchDuration = 0f;
        _recentering = false;
        _lookAheadOffset = Float3.Zero;
        _lastLeaderWorld = focusWorld;
        _smoothedFocus = focusWorld;
        _smoothedPosition = focusWorld + DesiredOffset;
        _initialized = true;
    }

    public SanguoCameraMode ToggleMode()
    {
        Mode = Mode == SanguoCameraMode.Free ? SanguoCameraMode.Limit : SanguoCameraMode.Free;
        if (Mode == SanguoCameraMode.Limit)
            RequestRecenter();
        return Mode;
    }

    public void RequestRecenter()
    {
        TargetYawDegrees = DefaultYawDegrees;
        TargetPitchDegrees = DefaultPitchDegrees;
        TargetDistance = DefaultDistance;
        _recentering = true;
    }

    public void ApplyOrbitDelta(float deltaX, float deltaY)
    {
        if (Mode != SanguoCameraMode.Free) return;
        _recentering = false;
        TargetYawDegrees = WrapAngle(TargetYawDegrees + deltaX * OrbitSensitivity);
        TargetPitchDegrees = Math.Clamp(TargetPitchDegrees + deltaY * OrbitSensitivity, MinPitchDegrees, MaxPitchDegrees);
    }

    public void ApplyZoomDelta(float scrollDelta)
    {
        if (MathF.Abs(scrollDelta) < 1e-4f) return;
        TargetDistance = Math.Clamp(TargetDistance - scrollDelta * ZoomSensitivity, MinDistance, MaxDistance);
    }

    public void TriggerFovPunch(float deltaDegrees = -7f, float durationSeconds = 0.35f)
    {
        _fovPunchAmount = deltaDegrees;
        _fovPunchDuration = MathF.Max(0.05f, durationSeconds);
        _fovPunchRemaining = _fovPunchDuration;
    }

    /// <summary>
    /// Tracks right-mouse press/drag/release so a short right click issues click-to-move while
    /// holding and dragging right mouse orbits the camera without triggering movement.
    /// Returns true on the frame a clean right-click completes.
    /// </summary>
    public bool ProcessRightMouseState(bool isDown, bool isHeld, bool isUp, Float2 mouseDelta, float deltaTime)
    {
        if (isDown)
        {
            _rightButtonHeld = true;
            _rightHeldTime = 0f;
            _rightDragAccumPixels = 0f;
        }

        if (_rightButtonHeld && isHeld)
        {
            _rightHeldTime += deltaTime;
            float drag = MathF.Sqrt(mouseDelta.X * mouseDelta.X + mouseDelta.Y * mouseDelta.Y);
            _rightDragAccumPixels += drag;
            if (_rightDragAccumPixels >= RightDragThresholdPixels && Mode == SanguoCameraMode.Free)
                ApplyOrbitDelta(mouseDelta.X, mouseDelta.Y);
        }

        bool cleanClick = false;
        if (isUp)
        {
            if (_rightButtonHeld
                && _rightDragAccumPixels < RightDragThresholdPixels
                && _rightHeldTime <= RightClickMaxDurationSeconds)
                cleanClick = true;
            _rightButtonHeld = false;
            _rightHeldTime = 0f;
            _rightDragAccumPixels = 0f;
        }

        return cleanClick;
    }

    /// <summary>Projects WASD input (X=right/left, Y=forward/back) onto the camera's XZ basis.</summary>
    public Float3 ProjectMoveInput(Float2 inputXY)
    {
        Float3 fwd = CameraForwardXZ;
        Float3 right = CameraRightXZ;
        Float3 result = new(
            fwd.X * inputXY.Y + right.X * inputXY.X,
            0f,
            fwd.Z * inputXY.Y + right.Z * inputXY.X);
        float lenSq = result.X * result.X + result.Z * result.Z;
        if (lenSq > 1e-6f)
        {
            float inv = 1f / MathF.Sqrt(lenSq);
            result = new Float3(result.X * inv, 0f, result.Z * inv);
        }
        return result;
    }

    /// <summary>
    /// Computes the next smoothed camera state from the hero world position, optional boss
    /// TargetGroup center/radius, and optional obstacle collider.
    /// </summary>
    public CameraState Step(
        Float3 heroWorldCenter,
        float deltaTime,
        bool hasTargetGroup = false,
        Float3 groupCenter = default,
        float groupRadius = 0f,
        CameraRigCollider? collider = null,
        bool overrideRoleFixture = false,
        Float3 roleFixtureOffset = default)
    {
        if (!_initialized)
            Reset(heroWorldCenter);

        float dt = Math.Clamp(deltaTime, 0f, 0.1f);

        // Smooth orbit angles & zoom distance
        float orbitAlpha = 1f - MathF.Exp(-OrbitDamping * dt);
        float yawDiff = MathF.IEEERemainder(TargetYawDegrees - YawDegrees, 360f);
        YawDegrees = WrapAngle(YawDegrees + yawDiff * orbitAlpha);
        PitchDegrees += (TargetPitchDegrees - PitchDegrees) * orbitAlpha;
        Distance += (TargetDistance - Distance) * orbitAlpha;

        if (_recentering
            && MathF.Abs(yawDiff) < 0.2f
            && MathF.Abs(TargetPitchDegrees - PitchDegrees) < 0.2f
            && MathF.Abs(TargetDistance - Distance) < 0.05f)
        {
            YawDegrees = DefaultYawDegrees;
            PitchDegrees = DefaultPitchDegrees;
            Distance = DefaultDistance;
            _recentering = false;
        }

        // Gentle movement look-ahead
        if (dt > 1e-4f)
        {
            Float3 velXZ = new((heroWorldCenter.X - _lastLeaderWorld.X) / dt, 0f, (heroWorldCenter.Z - _lastLeaderWorld.Z) / dt);
            float speed = MathF.Sqrt(velXZ.X * velXZ.X + velXZ.Z * velXZ.Z);
            Float3 targetAhead = Float3.Zero;
            if (speed > 0.4f && !overrideRoleFixture)
            {
                float mag = MathF.Min(LookAheadMaxDistance, speed * 0.16f);
                targetAhead = new Float3(velXZ.X / speed * mag, 0f, velXZ.Z / speed * mag);
            }
            float aheadAlpha = 1f - MathF.Exp(-LookAheadDamping * dt);
            _lookAheadOffset += (targetAhead - _lookAheadOffset) * aheadAlpha;
        }
        _lastLeaderWorld = heroWorldCenter;

        // Target focus (with optional Boss TargetGroup framing blend)
        Float3 desiredFocus = heroWorldCenter + _lookAheadOffset;
        float extraZoom = 0f;
        if (hasTargetGroup && !overrideRoleFixture)
        {
            float separation = Float3.Distance(heroWorldCenter, groupCenter);
            if (separation < 18f)
            {
                desiredFocus = heroWorldCenter + (groupCenter - heroWorldCenter) * 0.30f + _lookAheadOffset * 0.5f;
                extraZoom = Math.Clamp((groupRadius - 4f) * 0.25f, 0f, 2.2f);
            }
        }

        // Separate XZ and Y damping so stairs/slopes never shake the horizon vertically.
        float alphaXZ = 1f - MathF.Exp(-(overrideRoleFixture ? 14f : FollowDampingXZ) * dt);
        float alphaY = 1f - MathF.Exp(-(overrideRoleFixture ? 14f : FollowDampingY) * dt);
        _smoothedFocus = new Float3(
            _smoothedFocus.X + (desiredFocus.X - _smoothedFocus.X) * alphaXZ,
            _smoothedFocus.Y + (desiredFocus.Y - _smoothedFocus.Y) * alphaY,
            _smoothedFocus.Z + (desiredFocus.Z - _smoothedFocus.Z) * alphaXZ);

        Float3 desiredPos;
        if (overrideRoleFixture)
        {
            desiredPos = _smoothedFocus + roleFixtureOffset;
        }
        else
        {
            Float3 baseOffset = DesiredOffset;
            float scale = Distance > 1e-4f ? (Distance + extraZoom) / Distance : 1f;
            desiredPos = _smoothedFocus + baseOffset * scale;
        }

        if (collider != null)
            desiredPos = collider.Correct(_smoothedFocus, desiredPos, dt);

        _smoothedPosition = new Float3(
            _smoothedPosition.X + (desiredPos.X - _smoothedPosition.X) * alphaXZ,
            _smoothedPosition.Y + (desiredPos.Y - _smoothedPosition.Y) * alphaY,
            _smoothedPosition.Z + (desiredPos.Z - _smoothedPosition.Z) * alphaXZ);

        // Smooth skill/musou FOV punch curve
        if (_fovPunchRemaining > 0f)
        {
            _fovPunchRemaining = MathF.Max(0f, _fovPunchRemaining - dt);
            float t = 1f - _fovPunchRemaining / MathF.Max(1e-4f, _fovPunchDuration);
            float envelope = MathF.Sin(t * MathF.PI); // 0 -> 1 -> 0 smooth pulse
            CurrentFieldOfView = BaseFieldOfView + _fovPunchAmount * envelope;
        }
        else
        {
            CurrentFieldOfView = BaseFieldOfView;
        }

        Float3 lookDir = _smoothedFocus - _smoothedPosition;
        Quaternion rot = Float3.LengthSquared(lookDir) > 1e-6f
            ? Quaternion.LookRotation(lookDir, Float3.UnitY)
            : Quaternion.Identity;

        return new CameraState
        {
            Position = _smoothedPosition,
            Rotation = rot,
            FieldOfView = CurrentFieldOfView,
        };
    }

    private static float WrapAngle(float degrees)
    {
        float r = MathF.IEEERemainder(degrees, 360f);
        return r < 0f ? r + 360f : r;
    }
}
