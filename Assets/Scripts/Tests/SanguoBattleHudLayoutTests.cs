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
}
