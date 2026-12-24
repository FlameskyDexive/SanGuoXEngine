using System.IO;

using SanGuoXEngine.Battle;
using SanGuoXEngine.Characters;

using XEngine.Runtime;
using XEngine.Runtime.Resources;
using XEngine.Vector;
using Xunit;
using BattleFloat2 = SanGuoXEngine.Battle.Float2;

namespace SanGuoXEngine.Tests;

public sealed class SanguoPhase4CombatTests
{
    [Fact]
    public void TerrainHeightField_LoadsAuthoredTaoYuanGrid_AndSamplesRealPlazaGround()
    {
        SanguoTerrainHeightField? grid = SanguoTerrainHeightField.TryLoadDefault();
        Assert.NotNull(grid);
        Assert.Equal(268, grid!.XMax);
        Assert.Equal(354, grid.ZMax);
        Assert.Equal(-134, grid.OffsetX);
        Assert.Equal(443, grid.OffsetZ);
        Assert.Equal(13022, grid.WalkableCellCount);

        // LvBu plaza / bridge region sits near Y ≈ 200m (NOT legacy hardcoded 180m).
        float bossGroundY = grid.SampleHeight(112f, 713f);
        Assert.InRange(bossGroundY, 198f, 206f);
        Assert.True(grid.IsWalkable(112f, 713f));

        // Unwalkable boundary outside the plaza must clamp rather than walking off cliffs.
        (float cx, float cz) = grid.ClampMoveToWalkable(112f, 713f, -130f, 790f);
        Assert.True(grid.IsWalkable(cx, cz));
    }

    [Fact]
    public void SanguoBattleDriver_HasRemovedFakePresentationFrame_AndHardcodedBaseY180()
    {
        string driverPath = Path.Combine(SanguoShaderCompilationTests.FindAssetsDir(), "Scripts", "Battle", "SanguoBattleDriver.cs");
        string source = File.ReadAllText(driverPath);

        Assert.DoesNotContain("UsePresentationFrame", source);
        Assert.DoesNotContain("PresentationDepthScale", source);
        Assert.DoesNotContain("BaseY = 180f", source);
        Assert.Contains("SanguoTerrainHeightField", source);
        Assert.Contains("SanguoCombatVfxDirector", source);
        Assert.Contains("SanguoBossController", source);
        Assert.Contains("CameraRigImpulseSource", source);
        Assert.Contains("CameraRigTargetGroup", source);
    }

    [Fact]
    public void CombatVfxDirector_AttachesWeaponTrails_DrivesDecals_AndFreezesOnHitStop()
    {
        var scene = new Scene();
        var host = new GameObject("VfxHost");
        scene.Add(host);
        var director = host.AddComponent<SanguoCombatVfxDirector>();
        director.Initialize(scene);

        var hero = new GameObject("Hero_GuanYu");
        var hand = new GameObject("node_right_weapon");
        hand.SetParent(hero, worldPositionStays: false);
        scene.Add(hero);
        SanguoHeroRigConfig.ConfigureHeroRig(hero, "GuanYu");

        WeaponTrailRenderer? trail = director.AttachHeroWeaponTrail(hero, "GuanYu");
        Assert.NotNull(trail);
        Assert.NotNull(trail!.BaseSocket);
        Assert.NotNull(trail.TipSocket);
        Assert.Equal(1, director.WeaponTrailCount);

        director.SetWeaponTrailEmitting("GuanYu", true);
        Assert.True(trail.Emitting);
        director.SetWeaponTrailEmitting("GuanYu", false);
        Assert.False(trail.Emitting);

        DecalProjector? aoe = director.SpawnBossAoETelegraph(scene, new Float3(112f, 200f, 713f), 5.5f, 1.0f);
        Assert.NotNull(aoe);
        Assert.Equal(1, director.ActiveDecalCount);

        DecalProjector? crack = director.SpawnGroundCrack(scene, new Float3(112f, 200f, 713f), 4.0f, 3.0f);
        Assert.NotNull(crack);
        Assert.Equal(2, director.ActiveDecalCount);

        director.Tick(0.5f);
        Assert.Equal(2, director.ActiveDecalCount);
        // Telegraph completes at 1.0s and cleans itself up while ground crack remains active.
        director.Tick(0.6f);
        Assert.Equal(1, director.ActiveDecalCount);

        director.SetHitStopFrozen(true);
        Assert.True(director.HitStopFrozen);
        director.SetHitStopFrozen(false);
        Assert.False(director.HitStopFrozen);
    }

    [Fact]
    public void BossController_RunsTelegraphImpact_SuperArmorBreak_AndPhase2Enrage()
    {
        var ctrl = new SanguoBossController();
        var boss = new SanguoFieldActor
        {
            ID = SanguoBossController.LvBuActorId,
            Name = "LvBu",
            Camp = SanguoBattleStage.EnemyCamp,
            Position = new BattleFloat2(115f, 720f),
            Health = new SanguoHealth(1000, 100, 10),
        };
        var hero = new SanguoFieldActor
        {
            ID = 1,
            Name = "GuanYu",
            Camp = SanguoBattleStage.PlayerCamp,
            Position = new BattleFloat2(115f, 715f),
            Health = new SanguoHealth(1200, 120, 20),
        };

        // Advance past initial cooldown -> LvBu begins telegraphed HalberdSlam.
        SanguoBossController.BossStepOutput start = ctrl.Tick(boss, hero, 2.0f);
        Assert.True(start.StartedTelegraph);
        Assert.Equal(LvBuAttackPattern.HalberdSlam, start.Pattern);
        Assert.True(ctrl.IsTelegraphing);

        // Advance through telegraph duration -> slam impact fires.
        SanguoBossController.BossStepOutput impact = ctrl.Tick(boss, hero, 1.5f);
        Assert.True(impact.TriggeredImpact);
        Assert.Equal(LvBuAttackPattern.HalberdSlam, impact.Pattern);
        Assert.True(impact.ImpactRadius >= 4.5f);

        // Break super-armor -> stagger triggers.
        Assert.False(ctrl.ApplyPoiseDamage(100f));
        Assert.True(ctrl.ApplyPoiseDamage(250f));
        Assert.True(ctrl.IsStaggered);

        // Drop below 50% HP -> Phase 2 Enrage triggers!
        boss.Health.ApplyHit(650, 1f);
        SanguoBossController.BossStepOutput enrage = ctrl.Tick(boss, hero, 0.1f);
        Assert.True(enrage.EnteredPhase2);
        Assert.True(ctrl.IsEnraged);
    }

    [Fact]
    public void BossController_WithNavMotor_AdvancesChaseWithoutDirectTeleport()
    {
        SanguoTerrainHeightField? grid = SanguoTerrainHeightField.TryLoadDefault();
        Assert.NotNull(grid);
        var ctrl = new SanguoBossController();
        var nav = new SanguoNavMotor();
        var boss = new SanguoFieldActor
        {
            ID = SanguoBossController.LvBuActorId,
            Name = "LvBu",
            Camp = SanguoBattleStage.EnemyCamp,
            Position = new BattleFloat2(118f, 728f),
            Health = new SanguoHealth(5000, 180, 80),
        };
        boss.Motor.Speed = 6f;
        var hero = new SanguoFieldActor
        {
            ID = 1,
            Name = "GuanYu",
            Camp = SanguoBattleStage.PlayerCamp,
            Position = new BattleFloat2(118f, 712f),
            Health = new SanguoHealth(1200, 120, 20),
        };

        // Farther than 12m attack range -> Boss chases toward hero through SanguoNavMotor.
        float startZ = boss.Position.Y;
        ctrl.Tick(boss, hero, 0.1f, nav, grid);
        Assert.True(boss.Position.Y < startZ, $"Expected LvBu to advance toward hero, got {boss.Position.Y} vs {startZ}");
        Assert.True(grid!.IsWalkable(boss.Position.X, boss.Position.Y));
    }
}
