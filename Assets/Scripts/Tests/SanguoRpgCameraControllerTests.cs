using System;

using SanGuoXEngine.Battle;

using XEngine.CameraRig;
using XEngine.Vector;
using Float2 = SanGuoXEngine.Battle.Float2;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoRpgCameraControllerTests
{
    [Fact]
    public void Defaults_MatchJws2LevelCamera101101()
    {
        var cam = new SanguoRpgCameraController();
        Assert.Equal(50f, cam.BaseFieldOfView);
        Assert.InRange(cam.Distance, 9.07f, 9.09f);
        Assert.InRange(cam.PitchDegrees, 39.9f, 40.2f);
        Assert.Equal(new Float3(0f, 5.84f, -6.95f), SanguoRpgCameraController.Jws2FollowOffset);

        Float3 offset = cam.DesiredOffset;
        Assert.InRange(offset.X, -0.01f, 0.01f);
        Assert.InRange(offset.Y, 5.83f, 5.85f);
        Assert.InRange(offset.Z, 6.94f, 6.96f);
    }

    [Fact]
    public void ProjectMoveInput_TracksCameraYaw()
    {
        var cam = new SanguoRpgCameraController();
        Float3 fwd0 = cam.ProjectMoveInput(new Float2(0f, 1f));
        Float3 right0 = cam.ProjectMoveInput(new Float2(1f, 0f));
        Assert.InRange(fwd0.Z, -1.01f, -0.99f);
        Assert.InRange(right0.X, 0.99f, 1.01f);

        cam.YawDegrees = 90f;
        Float3 fwd90 = cam.ProjectMoveInput(new Float2(0f, 1f));
        Float3 right90 = cam.ProjectMoveInput(new Float2(1f, 0f));
        Assert.InRange(fwd90.X, -1.01f, -0.99f);
        Assert.InRange(right90.Z, -1.01f, -0.99f);
    }

    [Fact]
    public void OrbitAndZoom_ClampWithinCommercialBounds_AndRecenterWorks()
    {
        var cam = new SanguoRpgCameraController();
        cam.Reset(Float3.Zero);

        cam.ApplyOrbitDelta(200f, 500f);
        Assert.Equal(SanguoRpgCameraController.MaxPitchDegrees, cam.TargetPitchDegrees);
        cam.ApplyOrbitDelta(0f, -2000f);
        Assert.Equal(SanguoRpgCameraController.MinPitchDegrees, cam.TargetPitchDegrees);

        cam.ApplyZoomDelta(100f);
        Assert.Equal(SanguoRpgCameraController.MinDistance, cam.TargetDistance);
        cam.ApplyZoomDelta(-100f);
        Assert.Equal(SanguoRpgCameraController.MaxDistance, cam.TargetDistance);

        cam.RequestRecenter();
        for (int i = 0; i < 120; i++)
            _ = cam.Step(Float3.Zero, 1f / 60f);

        Assert.InRange(cam.Distance, SanguoRpgCameraController.DefaultDistance - 0.1f, SanguoRpgCameraController.DefaultDistance + 0.1f);
        Assert.InRange(cam.PitchDegrees, SanguoRpgCameraController.DefaultPitchDegrees - 0.5f, SanguoRpgCameraController.DefaultPitchDegrees + 0.5f);
    }

    [Fact]
    public void RightMouseDrag_DistinguishesClickFromOrbit()
    {
        var cam = new SanguoRpgCameraController();
        cam.Reset(Float3.Zero);

        // Quick right-click triggers click-to-move and does not orbit.
        Assert.False(cam.ProcessRightMouseState(isDown: true, isHeld: true, isUp: false, new Float2(0f, 0f), 1f / 60f));
        Assert.True(cam.ProcessRightMouseState(isDown: false, isHeld: false, isUp: true, new Float2(2f, 1f), 1f / 60f));
        Assert.Equal(SanguoRpgCameraController.DefaultYawDegrees, cam.TargetYawDegrees);

        // Dragging orbits and suppresses click-to-move on release.
        Assert.False(cam.ProcessRightMouseState(isDown: true, isHeld: true, isUp: false, new Float2(0f, 0f), 1f / 60f));
        Assert.False(cam.ProcessRightMouseState(isDown: false, isHeld: true, isUp: false, new Float2(40f, 12f), 0.1f));
        Assert.False(cam.ProcessRightMouseState(isDown: false, isHeld: false, isUp: true, new Float2(0f, 0f), 1f / 60f));
        Assert.NotEqual(SanguoRpgCameraController.DefaultYawDegrees, cam.TargetYawDegrees);
    }

    [Fact]
    public void FovPunch_PulsesAndReturnsToBase()
    {
        var cam = new SanguoRpgCameraController();
        cam.Reset(Float3.Zero);
        cam.TriggerFovPunch(-7f, 0.30f);

        CameraState mid = default;
        for (int i = 0; i < 9; i++) // 0.15s @ 60Hz (midpoint of 0.30s punch)
            mid = cam.Step(Float3.Zero, 1f / 60f);
        Assert.True(mid.FieldOfView < 45f, $"Expected FOV punch down near 43°, got {mid.FieldOfView:F2}");

        CameraState end = default;
        for (int i = 0; i < 15; i++) // +0.25s @ 60Hz (past end of punch)
            end = cam.Step(Float3.Zero, 1f / 60f);
        Assert.InRange(end.FieldOfView, 49.9f, 50.1f);
    }
}
