using System;

using SanGuoXEngine.Battle;

using XEngine.Runtime.Navigation;
using XEngine.Vector;
using Float2 = SanGuoXEngine.Battle.Float2;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoNavMotorTests : IDisposable
{
    public void Dispose()
    {
        NavMesh.RemoveAllNavMeshData();
    }

    private static NavMeshData BuildArenaWithAirWall()
    {
        var geom = new NavMeshInputGeometry();
        Float3[] floorVerts =
        [
            new(-12f, 0f, -12f),
            new(12f, 0f, -12f),
            new(12f, 0f, 12f),
            new(-12f, 0f, 12f),
        ];
        // RH CCW +Y upward winding matching XEngine meshes and DotRecast.
        uint[] floorIndices = [0, 2, 1, 0, 3, 2];
        geom.AddMesh(floorVerts, floorIndices, Float4x4.Identity);

        // Air wall across X=0 from Z=-12 to Z=+4, leaving a doorway open at Z > +4.
        Float4x4 wallWorld = Float4x4.CreateTranslation(new Float3(0f, 1.5f, -4f));
        geom.AddBox(Float3.Zero, new Float3(1.2f, 3f, 16f), wallWorld, NavMeshAreas.NotWalkable);

        var settings = new NavMeshBuildSettings
        {
            TileSize = 0,
            CellSize = 0.25f,
            CellHeight = 0.2f,
            AgentRadius = 0.4f,
            AgentHeight = 2f,
            AgentMaxClimb = 0.4f,
            AgentMaxSlope = 45f,
        };
        return NavMeshBuilder.Build(geom, settings);
    }

    [Fact]
    public void MoveByDirection_SlidesAlongAirWallAndStaysInsideBounds()
    {
        NavMesh.AddNavMeshData(BuildArenaWithAirWall());

        var actor = new SanguoFieldActor { Position = new Float2(-1.5f, -4f) };
        var motor = new SanguoNavMotor { AgentRadius = 0.4f };
        motor.ResetState(0f);

        for (int i = 0; i < 60; i++)
            motor.MoveByDirection(actor, new Float3(1f, 0f, 0.4f), speed: 6f, deltaTime: 1f / 60f);

        Assert.True(motor.UsedNavMesh);
        Assert.True(actor.Position.X < -0.5f, $"Expected air wall at X=0 to block crossing, got X={actor.Position.X:F2}");
        Assert.True(actor.Position.Y > -3.0f, $"Expected tangential slide along +Z, got Z={actor.Position.Y:F2}");
    }

    [Fact]
    public void SetNavDestination_DetoursAroundAirWall()
    {
        NavMesh.AddNavMeshData(BuildArenaWithAirWall());

        var actor = new SanguoFieldActor { Position = new Float2(-5f, -6f) };
        var motor = new SanguoNavMotor { AgentRadius = 0.4f, CornerArriveRadius = 0.4f };
        motor.ResetState(0f);

        bool found = motor.SetNavDestination(actor, new Float3(5f, 0f, -6f), sampleRadius: 2f);
        Assert.True(found);
        Assert.True(motor.CornerCount >= 3, $"Expected detour corners around air wall, got {motor.CornerCount}");

        float maxZ = float.MinValue;
        for (int i = 0; i < motor.CornerCount; i++)
            maxZ = MathF.Max(maxZ, motor.CurrentCorners[i].Z);
        Assert.True(maxZ > 3.5f, $"Expected detour north past wall end Z=+4, got maxZ={maxZ:F2}");

        for (int i = 0; i < 360 && motor.HasPath; i++)
            motor.AdvancePath(actor, speed: 8f, deltaTime: 1f / 60f);

        Assert.InRange(actor.Position.X, 4.0f, 6.0f);
        Assert.InRange(actor.Position.Y, -7.0f, -5.0f);
    }

    [Fact]
    public void ApplyRootDisplacement_ClampsDodgeInsideNavMesh()
    {
        NavMesh.AddNavMeshData(BuildArenaWithAirWall());

        var actor = new SanguoFieldActor { Position = new Float2(-10f, 0f) };
        var motor = new SanguoNavMotor { AgentRadius = 0.4f };
        motor.ResetState(0f);

        motor.ApplyRootDisplacement(actor, new Float3(-15f, 0f, 0f));
        Assert.True(actor.Position.X >= -12.1f, $"Expected dodge clamped inside -12m edge, got X={actor.Position.X:F2}");
    }
}
