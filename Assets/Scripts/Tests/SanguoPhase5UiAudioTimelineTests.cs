using System.Collections.Generic;

using SanGuoXEngine.Audio;
using SanGuoXEngine.Battle;
using SanGuoXEngine.UI;

using XEngine.Runtime;
using XEngine.Runtime.Resources;
using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoPhase5UiAudioTimelineTests
{
    [Fact]
    public void BattleHudController_InitializesCjkLabels_AndUpdatesBossAndHeroState()
    {
        var scene = new Scene();
        var host = new GameObject("HudHost");
        scene.Add(host);
        var hud = host.AddComponent<SanguoBattleHudController>();
        hud.Initialize(scene);
        Assert.True(hud.IsInitialized);

        var hero = new SanguoFieldActor
        {
            ID = 1,
            Name = "GuanYu",
            Camp = SanguoBattleStage.PlayerCamp,
            Health = new SanguoHealth(1200, 120, 20),
        };
        var boss = new SanguoFieldActor
        {
            ID = SanguoBossController.LvBuActorId,
            Name = "LvBu",
            Camp = SanguoBattleStage.EnemyCamp,
            Health = new SanguoHealth(2000, 150, 25),
        };
        var bossCtrl = new SanguoBossController();
        hud.SyncState(hero, [hero], boss, bossCtrl, musouGauge: 75f, comboCount: 12, aliveEnemyCount: 234, deltaTime: 0.016f);

        Assert.Contains("关羽", hud.LastHeroTitle);
        Assert.Contains("234", hud.LastHeroTitle);
        Assert.Contains("吕布", hud.LastBossHeader);

        hud.ShowBanner("温侯 · 吕布", 1.0f);
        Assert.Equal("温侯 · 吕布", hud.ActiveBannerText);
        hud.SyncState(hero, [hero], boss, bossCtrl, musouGauge: 75f, comboCount: 12, aliveEnemyCount: 234, deltaTime: 1.5f);
        Assert.Equal(string.Empty, hud.ActiveBannerText);
        hud.DisposeHud();
    }

    [Fact]
    public void AudioDirector_BuildsMixerWithBgmAndSfx_AndDucksBgmOnMusouAndBossSlam()
    {
        var scene = new Scene();
        var go = new GameObject("AudioHost");
        scene.Add(go);
        var director = go.AddComponent<SanguoAudioDirector>();
        director.OnAddedToScene();

        Assert.NotNull(director.Mixer);
        director.StartBattleLoop();
        Assert.True(director.BattleLoopStarted);

        director.PlayHit();
        director.PlaySkill();
        Assert.Equal(1, director.PlayedHitEvents);
        Assert.Equal(1, director.PlayedSkillEvents);

        director.PlayBossSlam();
        Assert.Equal(1, director.PlayedBossEvents);
        Assert.True(director.IsBgmDucked);

        director.PlayMusou();
        Assert.Equal(1, director.PlayedMusouEvents);
        Assert.True(director.IsBgmDucked);
    }

    [Fact]
    public void CutsceneDirector_PlaysBossIntroAndMusouTimelines_FiringOrderedSignals()
    {
        var scene = new Scene();
        var go = new GameObject("CutsceneHost");
        scene.Add(go);
        var director = go.AddComponent<SanguoCutsceneDirector>();
        director.Initialize(scene);

        var signals = new List<string>();
        director.CutsceneSignal += s => signals.Add(s);

        director.PlayBossIntro();
        Assert.True(director.IsCutscenePlaying);

        director.Step(0.5);
        Assert.Contains("BossBannerShow", signals);
        Assert.DoesNotContain("BossRoar", signals);

        director.Step(1.5); // t = 2.0
        Assert.Contains("BossRoar", signals);

        director.Step(1.5); // t = 3.5 -> finishes
        Assert.Contains("BossIntroEnd", signals);
        Assert.False(director.IsCutscenePlaying);

        signals.Clear();
        director.PlayMusouCutscene();
        director.Step(0.5);
        Assert.Contains("MusouBannerShow", signals);
        Assert.Contains("MusouImpact", signals);
    }
}
