using System;
using System.Collections.Generic;
using System.IO;

using SanGuoXEngine.Battle;
using SanGuoXEngine.Data;

using Xunit;
using BattleFloat2 = SanGuoXEngine.Battle.Float2;

namespace SanGuoXEngine.Tests;

/// <summary>
/// Phase 6 Commercial Acceptance & Packaging Tests (Nodes S6.1-S6.3):
/// verifies AssetBundles.yaml collector coverage, Build.yaml / Desktop.buildprofile scene wiring,
/// 5x RestartBattle soak stability (234 enemies + 4 heroes + LvBu Boss), and repo size / single-file red lines.
/// </summary>
public sealed class SanguoPhase6AcceptanceTests
{
    private static string FindProjectRoot()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
        {
            if (File.Exists(Path.Combine(dir, "ProjectSettings", "AssetBundles.yaml")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName ?? "";
        }
        return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
    }

    [Fact]
    public void AssetBundlesAndBuildProfiles_CoverAllCommercialTreesAndTaoYuanBattle()
    {
        string root = FindProjectRoot();
        string assetBundlesYaml = File.ReadAllText(Path.Combine(root, "ProjectSettings", "AssetBundles.yaml"));
        string buildYaml = File.ReadAllText(Path.Combine(root, "ProjectSettings", "Build.yaml"));
        string desktopProfile = File.ReadAllText(Path.Combine(root, "Assets", "Settings", "BuildProfiles", "Desktop.buildprofile"));

        string[] expectedCollectors =
        [
            "Scenes/TaoYuanBattle.scene",
            "Scenes/TaoYuan.scene",
            "Shaders",
            "Data",
            "Heroes",
            "Actor",
            "Environment",
            "Scene",
            "Settings",
        ];

        foreach (string collector in expectedCollectors)
        {
            Assert.Contains($"CollectPath: \"{collector}\"", assetBundlesYaml, StringComparison.Ordinal);
            string fullPath = Path.Combine(root, "Assets", collector.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(fullPath) || Directory.Exists(fullPath),
                $"AssetBundle collector target missing on disk: {fullPath}");
        }

        Assert.Contains("Scenes/TaoYuanBattle.scene", buildYaml, StringComparison.Ordinal);
        Assert.Contains("85a273a9-22d3-86eb-64ba-a599ad07e003", buildYaml, StringComparison.Ordinal);
        Assert.Contains("PackagingMode: 2", buildYaml, StringComparison.Ordinal);
        Assert.Contains("Scenes/TaoYuanBattle.scene", desktopProfile, StringComparison.Ordinal);
        Assert.Contains("\"PackagingMode\": 2L", desktopProfile, StringComparison.Ordinal);
        Assert.Contains("\"WindowWidth\": 1920", desktopProfile, StringComparison.Ordinal);
        Assert.Contains("\"WindowHeight\": 1080", desktopProfile, StringComparison.Ordinal);
    }

    [Fact]
    public void BattleStage_FiveConsecutiveRestarts_MaintainsFull234ArmyAndStableMemory()
    {
        // Build a full TaoYuan 234-enemy battle layout (matches commercial wave budget) + 4 playable heroes + LvBu Boss.
        SanguoLevelLayout layout = new() { LevelID = 1011, Items = [] };
        layout.Items.Add(new SanguoLevelItem { LevelItemID = 1, LevelItemType = 1, PosX = 0, PosZ = 0, DirX = 0, DirZ = 1 });
        for (int group = 0; group < 13; group++)
        {
            layout.Items.Add(new SanguoLevelItem
            {
                LevelItemID = 100 + group,
                LevelItemType = 2,
                PosX = 10f + (group % 4) * 12f,
                PosZ = 12f + (group / 4) * 14f,
                DirX = 0f,
                DirZ = -1f,
                Count = 18, // 13 * 18 = 234 Yellow Turban soldiers
                Row = 3,
                Col = 6,
                Gap = 2f,
                MonsterIDs = [101103],
            });
        }

        SanguoMonsterTable monsters = new()
        {
            Monsters = [new SanguoMonster { ID = 101103, MonsterType = 2, Camp = 1 }]
        };
        SanguoMonsterValueTable values = new()
        {
            Values = [new SanguoMonsterValue { GroupID = 101103, Difficulty = 1, Hp = 500, Atk = 25, Def = 5 }]
        };

        int[] heroIds = [100001, 100002, 100003, 100004];
        string[] heroNames = ["GuanYu", "ZhaoYun", "LiuBei", "ZhangFei"];
        SanguoMonsterValue[] heroStats =
        [
            new() { GroupID = 100001, Difficulty = 1, Hp = 3000, Atk = 140, Def = 20 },
            new() { GroupID = 100002, Difficulty = 1, Hp = 2800, Atk = 135, Def = 18 },
            new() { GroupID = 100003, Difficulty = 1, Hp = 3200, Atk = 120, Def = 25 },
            new() { GroupID = 100004, Difficulty = 1, Hp = 3400, Atk = 150, Def = 22 },
        ];

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long baselineBytes = GC.GetTotalMemory(forceFullCollection: true);

        SanguoSpatialHash spatialHash = new();
        List<SanguoFieldActor> nearbyScratch = new(64);

        for (int restart = 0; restart < 5; restart++)
        {
            SanguoBattleStage stage = new(layout, monsters, values);
            stage.SpawnHeroes(heroIds, heroNames, heroStats);
            while (stage.SpawnNextGroup() != null) { }
            SanguoFieldActor boss = stage.SpawnBoss(new BattleFloat2(40f, 40f), new BattleFloat2(0f, -1f));

            Assert.Equal(4, stage.Heroes.Count);
            Assert.Equal(235, stage.Enemies.Count); // 234 soldiers + LvBu Boss
            Assert.False(stage.Won);
            Assert.False(stage.Lost);

            // Simulate 60 intensive combat ticks per restart cycle (300 total ticks).
            for (int tick = 0; tick < 60; tick++)
            {
                spatialHash.Rebuild(stage.Heroes, stage.Enemies);

                SanguoFieldActor activeHero = stage.Heroes[tick % stage.Heroes.Count];
                spatialHash.CollectNearby(activeHero.Position, 16f, 1, nearbyScratch);

                if (tick % 10 == 0)
                {
                    for (int j = 0; j < nearbyScratch.Count && j < 8; j++)
                        nearbyScratch[j].Health.ApplyHit(140);
                    boss.Health.ApplyHit(15);
                }
            }
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long afterBytes = GC.GetTotalMemory(forceFullCollection: true);
        long growthBytes = afterBytes - baselineBytes;

        // 5 full 234-enemy + 4-hero + LvBu battle restarts must remain strictly bounded (< 8 MB delta).
        Assert.True(growthBytes < 8L * 1024L * 1024L,
            $"Unexpected managed heap growth across 5 restarts: {growthBytes / 1024.0:F1} KiB");
    }

    [Fact]
    public void SubmoduleAssets_RespectSingleFileSizeRedLine()
    {
        string root = FindProjectRoot();
        string assetsDir = Path.Combine(root, "Assets");
        const long maxSingleFileBytes = 100L * 1024L * 1024L;

        foreach (string file in Directory.EnumerateFiles(assetsDir, "*", SearchOption.AllDirectories))
        {
            long len = new FileInfo(file).Length;
            Assert.True(len < maxSingleFileBytes,
                $"Tracked asset exceeds 100 MB red line ({len / (1024.0 * 1024.0):F1} MB): {file}");
        }
    }
}
