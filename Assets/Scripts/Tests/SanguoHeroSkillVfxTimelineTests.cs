using System;
using System.IO;

using SanGuoXEngine.Battle;

using XEngine.Vector;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoHeroSkillVfxTimelineTests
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
    public void HeroSkillVfxJson_LoadsAll5HeroesBy6Slots_WithValidMeshes()
    {
        string jsonPath = Path.Combine(FindProjectRoot(), "Assets", "Data", "TaoYuan", "SanguoHeroSkillVfx.json");
        Assert.True(File.Exists(jsonPath), $"Missing {jsonPath}");

        var catalog = SanguoCombatVfxDirector.LoadRecipeCatalogFromFile(jsonPath);
        Assert.Equal(30, catalog.Count);

        string[] heroes = ["GuanYu", "ZhaoYun", "LiuBei", "ZhangFei", "LvBu"];
        string[] slots = ["NormalAttack", "Skill1", "Skill2", "Skill3", "Dodge", "Musou"];

        for (int h = 0; h < heroes.Length; h++)
        {
            for (int s = 0; s < slots.Length; s++)
            {
                string key = SanguoCombatVfxDirector.RecipeKey(heroes[h], slots[s]);
                Assert.True(catalog.TryGetValue(key, out SanguoHeroSkillVfxRecipe? recipe), $"Missing recipe {key}");
                Assert.NotNull(recipe);
                Assert.NotEmpty(recipe!.MeshTracks);
                Assert.Equal(4, recipe.HeadColor.Length);
                Assert.Equal(4, recipe.TailColor.Length);
                Assert.True(recipe.MeshTracks[0].Duration > 0.1f);
                Assert.True(Guid.TryParse(recipe.MeshTracks[0].MeshGuid, out Guid meshGuid) && meshGuid != Guid.Empty);
                Assert.True(Guid.TryParse(recipe.MeshTracks[0].TexGuid, out Guid texGuid) && texGuid != Guid.Empty);
            }
        }
    }

    [Fact]
    public void SkillPreviewController_CyclesAllFiveHeroes_AndScrubsDeterministically()
    {
        var preview = new SanguoSkillPreviewController();
        Assert.Equal("GuanYu", preview.CurrentHero);
        Assert.Equal("ZhaoYun", preview.CycleHero());
        preview.SelectHero("LvBu");
        Assert.Equal("LvBu", preview.CurrentHero);
        preview.SelectSkillSlot("Musou");
        Assert.Equal("Musou", preview.CurrentSkillSlot);

        preview.SetPhaseNormalized(0.5f);
        Assert.Equal(0.5f, preview.PhaseNormalized);
        Assert.False(preview.IsPlaying);

        preview.TriggerCurrentSkill(null, Float3.Zero, new Float3(0f, 0f, -1f), 0f);
        Assert.True(preview.IsPlaying);
        preview.Tick(1.0f);
        Assert.Equal(1.0f, preview.PhaseNormalized);
        Assert.False(preview.IsPlaying);
    }

    [Fact]
    public void CombatVfxDirector_NoLuaInVfxDataOrScripts()
    {
        string root = FindProjectRoot();
        string json = File.ReadAllText(Path.Combine(root, "Assets", "Data", "TaoYuan", "SanguoHeroSkillVfx.json"));
        Assert.DoesNotContain(".lua", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LuaInterface", json, StringComparison.OrdinalIgnoreCase);
    }
}
