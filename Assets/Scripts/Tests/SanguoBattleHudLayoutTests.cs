using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;

using SanGuoXEngine.UI;

using XEngine.Vector;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoBattleHudLayoutTests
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
    public void VirtualJoystick_AppliesDeadZoneAndClampsToUnitCircle()
    {
        Assert.Equal(Float2.Zero, SanguoVirtualJoystick.ClampStick(new Float2(2f, 2f), maxRadius: 46f, deadZone: 0.10f));

        Float2 mid = SanguoVirtualJoystick.ClampStick(new Float2(0f, 23f), maxRadius: 46f, deadZone: 0.10f);
        Assert.True(MathF.Abs(mid.X) < 1e-4f);
        Assert.True(MathF.Abs(mid.Y - 0.5f) < 1e-3f);

        Float2 far = SanguoVirtualJoystick.ClampStick(new Float2(120f, 160f), maxRadius: 46f, deadZone: 0.10f);
        Assert.True(MathF.Abs(Float2.Length(far) - 1f) < 1e-3f);
        Assert.True(far.X > 0.5f && far.Y > 0.7f);
    }

    [Fact]
    public void BattleUiManifest_ContainsAllCoreJoystickButtonBarPortraitAndSkillSprites()
    {
        string root = FindProjectRoot();
        string manifestPath = Path.Combine(root, "Assets", "Data", "TaoYuan", "SanguoBattleUiManifest.json");
        Assert.True(File.Exists(manifestPath), $"Missing {manifestPath}");

        var map = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(manifestPath));
        Assert.NotNull(map);

        string[] requiredKeys =
        [
            "zd_btn_jnygd", "zd_btn_jnyg", "HomeRockerBg01",
            "zd_bg_05", "zd_bg_05_1", "zd_icon_pg", "zd_icon_sb", "zd_kuang_wsjn", "SkillCDMask", "Battle_Camera_Target",
            "zd_bg_tx04", "zd_bg_tx03", "zd_bg_tx01", "zd_bg_xtdi", "zd_bg_jd11", "zd_bg_jd12", "zd_bg_jd13", "zd_bg_jd03", "zd_msz_zhan",
            "head_guanyu", "head_zhaoyun", "head_liubei", "head_zhangfei", "head_lvbu",
            "SkillIcon_GuanYu_Skill1", "SkillIcon_GuanYu_Skill2", "SkillIcon_GuanYu_Beidong", "SkillIcon_GuanYu_Musou",
            "SkillIcon_ZhaoYun_Skill1", "SkillIcon_ZhaoYun_Skill2", "SkillIcon_ZhaoYun_Beidong", "SkillIcon_ZhaoYun_Musou",
            "SkillIcon_LiuBei_Skill1", "SkillIcon_LiuBei_Skill2", "SkillIcon_LiuBei_Beidong", "SkillIcon_LiuBei_Musou",
            "SkillIcon_ZhangFei_Skill1", "SkillIcon_ZhangFei_Skill2", "SkillIcon_ZhangFei_Beidong", "SkillIcon_ZhangFei_Musou",
        ];
        for (int i = 0; i < requiredKeys.Length; i++)
        {
            Assert.True(map!.TryGetValue(requiredKeys[i], out JsonElement entry), $"Missing UI key: {requiredKeys[i]}");
            string relPath = entry.GetProperty("path").GetString() ?? "";
            Assert.True(File.Exists(Path.Combine(root, relPath)), $"Missing UI PNG on disk: {relPath}");
        }
    }

    [Fact]
    public void BattleHudController_ContainsNoLuaReferences()
    {
        string src = File.ReadAllText(Path.Combine(FindProjectRoot(), "Assets", "Scripts", "UI", "SanguoBattleHudController.cs"));
        Assert.DoesNotContain(".lua", src, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LuaInterface", src, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HudMeshManifest_ContainsAuthenticJws2BarsAnd20CalligraphicHurtGlyphs()
    {
        string root = FindProjectRoot();
        string manifestPath = Path.Combine(root, "Assets", "Data", "TaoYuan", "SanguoHudMeshManifest.json");
        Assert.True(File.Exists(manifestPath), $"Missing {manifestPath}");

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
        JsonElement sprites = doc.RootElement.GetProperty("sprites");
        string[] expectedSprites =
        [
            "Battle_HpBg_General", "Battle_NormalBg_Small",
            "Battle_Strip_Orange_Small", "Battle_Strip_Red_Small",
            "Battle_Strip_Green_Small", "Battle_Strip_Blue_Small",
            "Battle_ArmorFg_General", "Point_Enemy_General", "NewHurtText_0",
        ];
        for (int i = 0; i < expectedSprites.Length; i++)
        {
            Assert.True(sprites.TryGetProperty(expectedSprites[i], out JsonElement item), $"Missing HUDMesh sprite {expectedSprites[i]}");
            string relPath = item.GetProperty("path").GetString() ?? "";
            Assert.True(File.Exists(Path.Combine(root, relPath)), $"Missing HUDMesh PNG on disk: {relPath}");
        }

        string hurtIndex = doc.RootElement.GetProperty("hurtFontIndex").GetString() ?? "";
        var dummyAtlas = new XEngine.Runtime.Resources.Texture2D(512, 512, false, XEngine.Runtime.TextureImageFormat.Color4b);
        var table = new XEngine.Hudmesh.HudSpriteTable();
        int registered = table.RegisterAtlas(dummyAtlas, hurtIndex);
        Assert.Equal(20, registered);
        for (char d = '0'; d <= '9'; d++)
            Assert.NotNull(table.Get("j" + d));
        Assert.NotNull(table.Get("j+"));
        Assert.NotNull(table.Get("j-"));
        Assert.NotNull(table.Get("jws_C"));
    }

    [Fact]
    public void HudMeshBridgeConfig_ProvidesFourJws2DigitAtlasStylesAndGeneralBarProportions()
    {
        XEngine.Hudmesh.HudmeshConfig cfg = SanguoHudMeshBridge.BuildConfig();
        Assert.Equal(new Float2(108f, 16f), cfg.Blood.BarSize);
        Assert.Equal(new Float2(98f, 9f), cfg.Blood.FillSize);
        Assert.Equal(4, cfg.NumberStyles.Count);

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(XEngine.Hudmesh.HudNumberMode.DigitAtlas, cfg.NumberStyles[i].Mode);
            Assert.Equal('j', cfg.NumberStyles[i].Prefix);
            Assert.True(cfg.NumberStyles[i].BottomColor.A > 0f, $"Style {i} should define a vertical gradient BottomColor");
        }
        Assert.Equal("jws_C", cfg.NumberStyles[SanguoHudMeshBridge.StyleCritHit].PrefixGlyph);
        Assert.True(cfg.NumberStyles[SanguoHudMeshBridge.StyleHeroHurt].Sign);
        Assert.True(cfg.NumberStyles[SanguoHudMeshBridge.StyleHeal].Sign);
    }

    [Fact]
    public void HitFlashController_ThrottlesRapidHitsToPreventBossWhiteWashout()
    {
        var go = new XEngine.Runtime.GameObject("LvBuFlashTest");
        var ctrl = go.AddComponent<SanGuoXEngine.Characters.SanguoHitFlashController>();
        Assert.True(ctrl.DefaultIntensity <= 0.25f);
        Assert.True(ctrl.MinFlashCooldown >= 0.25f);

        ctrl.TriggerFlash();
        Assert.True(ctrl.CurrentFlashIntensity > 0.10f);
        ctrl.Step(0.08f);
        Assert.Equal(0f, ctrl.CurrentFlashIntensity, 4);

        // Second rapid hit inside cooldown must NOT re-flash solid white.
        ctrl.TriggerFlash();
        Assert.Equal(0f, ctrl.CurrentFlashIntensity, 4);

        // After cooldown elapses, flash is allowed again.
        ctrl.Step(0.30f);
        ctrl.TriggerFlash();
        Assert.True(ctrl.CurrentFlashIntensity > 0.10f);
        go.Dispose();
    }

    [Fact]
    public void ProjectPaths_ResolvesCoreManifestsAndTerrainGrid_RegardlessOfWorkingDirectory()
    {
        string prevCwd = Directory.GetCurrentDirectory();
        try
        {
            Directory.SetCurrentDirectory(Path.GetTempPath());
            Assert.NotNull(SanGuoXEngine.Data.SanguoProjectPaths.ResolveFile("Assets/Data/TaoYuan/SanguoBattleUiManifest.json"));
            Assert.NotNull(SanGuoXEngine.Data.SanguoProjectPaths.ResolveFile("Assets/Data/TaoYuan/SanguoHudMeshManifest.json"));
            Assert.NotNull(SanGuoXEngine.Data.SanguoProjectPaths.ResolveFile("Assets/Data/TaoYuan/SanguoHeroSkillVfx.json"));
            Assert.NotNull(SanGuoXEngine.Data.SanguoProjectPaths.ResolveFile("Assets/Data/TaoYuan/TaoYuanTerrainGrid.bytes"));

            var grid = SanGuoXEngine.Battle.SanguoTerrainHeightField.TryLoadDefault();
            Assert.NotNull(grid);
            Assert.InRange(grid!.SampleHeight(118f, 734f), 202.0f, 204.0f);
        }
        finally
        {
            Directory.SetCurrentDirectory(prevCwd);
        }
    }
}
