using System;
using System.Collections.Generic;
using System.IO;

using SanGuoXEngine.Battle;
using SanGuoXEngine.Characters;

using XEngine.MagicaCloth2;
using XEngine.Runtime;
using XEngine.Runtime.Resources;
using XEngine.Vector;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoHeroRigAndCrowdTests
{
    private static GameObject BuildSyntheticHeroRig(string heroName, string clothRootName, int chainLength = 4)
    {
        var root = new GameObject(heroName);
        var bip = new GameObject("Bip001");
        bip.SetParent(root, false);
        var pelvis = new GameObject("Bip001 Pelvis");
        pelvis.SetParent(bip, false);
        pelvis.Transform.LocalPosition = new Float3(0f, 1.0f, 0f);

        var lThigh = new GameObject("Bip001 L Thigh");
        lThigh.SetParent(pelvis, false);
        var rThigh = new GameObject("Bip001 R Thigh");
        rThigh.SetParent(pelvis, false);
        var spine1 = new GameObject("Bip001 Spine1");
        spine1.SetParent(pelvis, false);
        var head = new GameObject("Bip001 Head");
        head.SetParent(spine1, false);
        var rHand = new GameObject("Bip001 R Hand");
        rHand.SetParent(spine1, false);
        var rWeapon = new GameObject("node_right_weapon");
        rWeapon.SetParent(rHand, false);

        // Facial bone that MUST NOT be captured by cloth discovery
        var jaw = new GameObject("Bone136_xiaba");
        jaw.SetParent(head, false);
        var jawTip = new GameObject("Bone136_xiaba_end");
        jawTip.SetParent(jaw, false);

        // Two authentic cloth chains (e.g. LvBu plumes or ZhaoYun cape panels)
        for (int c = 0; c < 2; c++)
        {
            Transform parent = head.Transform;
            for (int i = 0; i < chainLength; i++)
            {
                var node = new GameObject(i == 0 ? $"{clothRootName}_{c}" : $"{clothRootName}_{c}_{i}");
                node.SetParent(parent.GameObject, false);
                node.Transform.LocalPosition = new Float3(c * 0.2f, -0.25f, 0f);
                parent = node.Transform;
            }
        }

        return root;
    }

    private static (GameObject Rig, Mesh Mesh) BuildSyntheticYellowTurbanRig()
    {
        var root = new GameObject("Monster_YellowArmy");
        var spine = new GameObject("Bip001 Spine");
        spine.SetParent(root, false);
        var hand = new GameObject("Bip001 R Hand");
        hand.SetParent(spine, false);

        var mesh = new Mesh { Name = "YellowArmyMesh" };
        mesh.Vertices =
        [
            new Float3(-0.3f, 0f, 0f), new Float3(0.3f, 0f, 0f),
            new Float3(-0.3f, 1.7f, 0f), new Float3(0.3f, 1.7f, 0f),
        ];
        mesh.Normals = [Float3.UnitZ, Float3.UnitZ, Float3.UnitZ, Float3.UnitZ];
        mesh.UV = [new XEngine.Vector.Float2(0, 0), new XEngine.Vector.Float2(1, 0), new XEngine.Vector.Float2(0, 1), new XEngine.Vector.Float2(1, 1)];
        mesh.Indices = [0, 1, 2, 2, 1, 3];
        mesh.BoneIndices = [new Float4(1, 0, 0, 0), new Float4(1, 0, 0, 0), new Float4(2, 0, 0, 0), new Float4(2, 0, 0, 0)];
        mesh.BoneWeights = [new Float4(1, 0, 0, 0), new Float4(1, 0, 0, 0), new Float4(1, 0, 0, 0), new Float4(1, 0, 0, 0)];
        mesh.BindPoses = [Float4x4.Identity, Float4x4.Identity];

        var smr = root.AddComponent<SkinnedMeshRenderer>();
        smr.SharedMesh = new AssetRef<Mesh>(mesh);
        smr.SetBones([spine.Transform, hand.Transform], root.Transform);
        return (root, mesh);
    }

    [Theory]
    [InlineData("Hero_LiuBei", "Bone330_T")]
    [InlineData("Hero_GuanYu", "Bone36_Huzi")]
    [InlineData("Hero_ZhangFei", "Bone040_toudai01")]
    [InlineData("Hero_ZhaoYun", "Bone056_T_H_1")]
    [InlineData("Hero_LvBu", "Bone02")]
    public void HeroRigConfig_Attaches_MagicaCloth2_Capsules_Sockets_And_HitFlash(string heroName, string clothRoot)
    {
        GameObject hero = BuildSyntheticHeroRig(heroName, clothRoot, chainLength: 4);
        SanguoHeroRigConfig cfg = SanguoHeroRigConfig.ConfigureHeroRig(hero, heroName);

        Assert.NotNull(cfg.RightWeaponSocket);
        Assert.Equal("node_right_weapon", cfg.RightWeaponSocket!.GameObject.Name);
        Assert.NotNull(cfg.HeadSocket);
        Assert.Equal(2, cfg.ConfiguredClothRootCount);
        Assert.NotNull(cfg.ClothComponent);
        Assert.Equal(3, cfg.ClothComponent!.CapsuleColliders.Count); // L Thigh, R Thigh, Spine1 torso
        Assert.Single(cfg.ClothComponent.PlaneColliders);
        Assert.True(cfg.ClothComponent.LateralLinks.Count > 0);
        Assert.NotNull(cfg.HitFlash);

        // Simulate cloth & hit flash
        cfg.ClothComponent.Simulate(1f / 60f, 0.25f);
        cfg.HitFlash!.TriggerFlash(0.12f, 1.5f);
        Assert.Equal(1.5f, cfg.HitFlash.CurrentFlashIntensity, 2);
        cfg.HitFlash.Step(0.06f);
        Assert.Equal(0.75f, cfg.HitFlash.CurrentFlashIntensity, 2);
        cfg.HitFlash.Step(0.10f);
        Assert.Equal(0f, cfg.HitFlash.CurrentFlashIntensity, 4);

        hero.Dispose();
    }

    [Fact]
    public void EnemyCrowdRenderer_Renders_All_234_MultiVariant_YellowTurban_Enemies_Without_4Enemy_Cap()
    {
        var (rig, mesh) = BuildSyntheticYellowTurbanRig();
        var host = new GameObject("YellowTurbanCrowdHost");
        var crowd = host.AddComponent<SanguoEnemyCrowdRenderer>();

        string shaderPath = Path.Combine(SanguoShaderCompilationTests.FindAssetsDir(), "Shaders", "SanguoMonsterGpuSkinning.shader");
        Assert.True(crowd.InitializeFromPrefab(rig, null, shaderPath));
        Assert.True(crowd.IsGpuSkinningReady);

        // Build all 234 Yellow Turban soldiers spanning all 5 variants (Yellow/Red/Blue/BrownRogue/EliteCaptain)
        int[] modelIds = [22056, 22082, 20467, 22079, 22035];
        var enemies = new List<SanguoFieldActor>(234);
        for (int i = 0; i < 234; i++)
        {
            bool isCaptain = (i % 45) == 0;
            var actor = new SanguoFieldActor
            {
                ID = 1000 + i,
                Camp = SanguoBattleStage.EnemyCamp,
                Name = $"YellowArmy_{i}",
                ModelID = modelIds[i % modelIds.Length],
                MonsterType = isCaptain ? 51 : 1,
                Health = new SanguoHealth(isCaptain ? 800 : 200, 30, 10),
                Position = new SanGuoXEngine.Battle.Float2((i % 18) * 2.2f, (i / 18) * 2.2f),
            };
            if (i % 3 == 0) actor.StateMachine.TryStartAttack(0.5f);
            else actor.StateMachine.TryRun();
            enemies.Add(actor);
        }

        // Trigger hit feedback (flash + HitStop) on several soldiers
        crowd.TriggerEnemyHitFeedback(1000, flashDuration: 0.14f, hitStopDuration: 0.08f);
        crowd.SyncEnemies(enemies, a => new Float3(a.Position.X, 180f, a.Position.Y), _ => 1.05f, 1f / 60f);

        Assert.Equal(234, crowd.ActiveVisibleEnemyCount);
        Assert.Equal(5, crowd.ActiveVariantBuckets);

        crowd.ReleaseResources();
        host.Dispose();
        rig.Dispose();
        mesh.Dispose();
    }

    [Fact]
    public void SanguoBattleDriver_Has_Deleted_Legacy_4Enemy_View_Cap()
    {
        string driverPath = Path.Combine(SanguoShaderCompilationTests.FindAssetsDir(), "Scripts", "Battle", "SanguoBattleDriver.cs");
        string src = File.ReadAllText(driverPath);
        Assert.DoesNotContain("DefaultMaxEnemyViewCount", src, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowcaseMaxEnemyViewCount", src, StringComparison.Ordinal);
        Assert.Contains("SanguoEnemyCrowdRenderer", src, StringComparison.Ordinal);
        Assert.Contains("SanguoHeroRigConfig", src, StringComparison.Ordinal);
    }
}
