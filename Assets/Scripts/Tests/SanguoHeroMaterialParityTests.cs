using System;
using System.IO;
using System.Text.RegularExpressions;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoHeroMaterialParityTests
{
    private const string DeadWeaponShaderGuid = "87bedf66-4e8b-0056-bc2e-4f8c7fc22a5a";
    private const string SanguoHeroShaderGuid = "c6d88269-79f0-4978-b499-fa79b9c48191";
    private const string SanguoHairShaderGuid = "0e03854f-0a3f-45ba-bb24-0d31a85c08f3";
    private const string SanguoSkinShaderGuid = "1abc7082-b53e-41c2-ac77-b0cf450ee867";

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
    public void All30HeroMaterials_HaveValidShaders_AndRequiredMaps()
    {
        string matsDir = Path.Combine(FindProjectRoot(), "Assets", "Heroes", "Materials");
        string[] files = Directory.GetFiles(matsDir, "Hero_*.mat");
        Assert.Equal(30, files.Length);

        for (int i = 0; i < files.Length; i++)
        {
            string name = Path.GetFileName(files[i]);
            string text = File.ReadAllText(files[i]);
            Assert.DoesNotContain(DeadWeaponShaderGuid, text, StringComparison.OrdinalIgnoreCase);

            Match shMatch = Regex.Match(text, "\"_shader\"\\s*:\\s*\\{\\s*\"AssetID\"\\s*:\\s*\"([^\"]+)\"");
            Assert.True(shMatch.Success, $"{name} missing _shader AssetID");
            string shGuid = shMatch.Groups[1].Value;

            bool isKnownHeroShader = shGuid is SanguoHeroShaderGuid or SanguoHairShaderGuid or SanguoSkinShaderGuid;
            Assert.True(isKnownHeroShader, $"{name} uses unexpected shader GUID {shGuid}");

            Assert.Contains("\"_MainTex\"", text, StringComparison.Ordinal);
            Assert.Contains("\"_NormalTex\"", text, StringComparison.Ordinal);
            Assert.Contains("\"_SurfaceTex\"", text, StringComparison.Ordinal);

            if (name.Contains("_Weapon.mat", StringComparison.Ordinal))
            {
                Assert.Equal(SanguoHeroShaderGuid, shGuid);
                Assert.Contains("\"_Unity_SpecCube\"", text, StringComparison.Ordinal);
            }
            else if (shGuid == SanguoSkinShaderGuid)
            {
                Assert.Contains("\"_SSSLUT\"", text, StringComparison.Ordinal);
            }
            else if (name.Contains("_Hair.mat", StringComparison.Ordinal))
            {
                Assert.Equal(SanguoHairShaderGuid, shGuid);
            }
        }
    }

    [Fact]
    public void HeroNormalAndMaskTextures_UseLinearImportSettings()
    {
        string texDir = Path.Combine(FindProjectRoot(), "Assets", "Heroes", "Textures");
        string[] metas = Directory.GetFiles(texDir, "*.meta");
        Assert.True(metas.Length >= 90, $"Expected >=90 hero texture metas, got {metas.Length}");

        int normalCount = 0;
        int sfxCount = 0;
        for (int i = 0; i < metas.Length; i++)
        {
            string name = Path.GetFileName(metas[i]).ToLowerInvariant();
            string text = File.ReadAllText(metas[i]);
            if (name.Contains("_n_nrm.", StringComparison.Ordinal))
            {
                normalCount++;
                Assert.Matches("\"textureType\"\\s*:\\s*1\\b", text);
                Assert.Matches("\"sRGB\"\\s*:\\s*false\\b", text);
            }
            else if (name.Contains("_sfx.", StringComparison.Ordinal) || name.Contains("_m_alpha.", StringComparison.Ordinal))
            {
                sfxCount++;
                Assert.Matches("\"sRGB\"\\s*:\\s*false\\b", text);
            }
        }
        Assert.Equal(30, normalCount);
        Assert.True(sfxCount >= 25);
    }

    [Fact]
    public void SanguoHeroShader_ShadowCaster_SupportsAlphaClipCutout()
    {
        string shaderPath = Path.Combine(FindProjectRoot(), "Assets", "Shaders", "SanguoHero.shader");
        string text = File.ReadAllText(shaderPath);
        int scIdx = text.IndexOf("Pass \"ShadowCaster\"", StringComparison.Ordinal);
        Assert.True(scIdx > 0);
        string shadowPass = text.Substring(scIdx);
        Assert.Contains("_AlphaClip", shadowPass, StringComparison.Ordinal);
        Assert.Contains("_AlphaCutoff", shadowPass, StringComparison.Ordinal);
        Assert.Contains("discard;", shadowPass, StringComparison.Ordinal);
    }
}
