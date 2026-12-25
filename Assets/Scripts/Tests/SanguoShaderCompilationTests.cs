using System;
using System.IO;

using XEngine.Runtime.Rendering;
using XEngine.Runtime.Rendering.Shaders;
using XEngine.Runtime.RHI;
using XEngine.Runtime.RHI.Shaders;
using XEngine.Runtime.Resources;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoShaderCompilationTests
{
    private static readonly RuntimeSlangShaderCompiler s_compiler;

    static SanguoShaderCompilationTests()
    {
        // Ensure native slang-compiler.dll / dxcompiler.dll in XEngine's Build/Editor output are discoverable.
        string? dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
        {
            string engineBin = Path.Combine(dir, "Build", "Editor", "Debug", "net10.0");
            if (File.Exists(Path.Combine(engineBin, "slang-compiler.dll")))
            {
                string winNative = Path.Combine(engineBin, "runtimes", "win-x64", "native");
                string currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                if (!currentPath.Contains(engineBin, StringComparison.OrdinalIgnoreCase))
                    currentPath = engineBin + Path.PathSeparator + currentPath;
                if (Directory.Exists(winNative) && !currentPath.Contains(winNative, StringComparison.OrdinalIgnoreCase))
                    currentPath = winNative + Path.PathSeparator + currentPath;
                Environment.SetEnvironmentVariable("PATH", currentPath);
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        s_compiler = new RuntimeSlangShaderCompiler();
    }

    public static string FindAssetsDir()
    {
        string? dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
        {
            string direct = Path.Combine(dir, "Assets");
            if (Directory.Exists(direct) && File.Exists(Path.Combine(direct, "Environment", "SkyCubemap.shader")))
                return direct;
            string sub = Path.Combine(dir, "SanGuoXEngine", "Assets");
            if (Directory.Exists(sub) && File.Exists(Path.Combine(sub, "Environment", "SkyCubemap.shader")))
                return sub;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new DirectoryNotFoundException("Could not locate SanGuoXEngine/Assets.");
    }

    [Theory]
    [InlineData("Environment/SkyCubemap.shader", "Sanguo/SkyCubemap")]
    [InlineData("Shaders/SanguoTerrainAtlas.shader", "Sanguo/TerrainAtlas")]
    [InlineData("Shaders/SanguoScene.shader", "Sanguo/Scene")]
    [InlineData("Shaders/SanguoScenePlant.shader", "Sanguo/ScenePlant")]
    [InlineData("Shaders/SanguoBillBoard.shader", "Sanguo/BillBoard")]
    [InlineData("Shaders/SanguoTKWater.shader", "Sanguo/TKWater")]
    [InlineData("Shaders/SanguoWaterFall2.shader", "Sanguo/WaterFall2")]
    [InlineData("Shaders/SanguoSequence.shader", "Sanguo/Sequence")]
    [InlineData("Shaders/SanguoCjFire01.shader", "Sanguo/CjFire01")]
    [InlineData("Shaders/SanguoSmoke01.shader", "Sanguo/Smoke01")]
    [InlineData("Shaders/SanguoEffectAdd.shader", "Sanguo/EffectAdd")]
    [InlineData("Shaders/SanguoEffectAlpha.shader", "Sanguo/EffectAlpha")]
    [InlineData("Shaders/SanguoPoint01.shader", "Sanguo/Point01")]
    [InlineData("Shaders/SanguoDistortAdd.shader", "Sanguo/DistortAdd")]
    [InlineData("Shaders/SanguoHero.shader", "Sanguo/Hero")]
    [InlineData("Shaders/SanguoSkin.shader", "Sanguo/Skin")]
    [InlineData("Shaders/SanguoHair.shader", "Sanguo/Hair")]
    [InlineData("Shaders/SanguoMonster.shader", "Sanguo/Monster")]
    [InlineData("Shaders/SanguoMonsterGpuSkinning.shader", "Sanguo/MonsterGpuSkinning")]
    [InlineData("Shaders/SanguoSwordTrail.shader", "Sanguo/SwordTrail")]
    [InlineData("Shaders/SanguoSkillSlash.shader", "Sanguo/SkillSlash")]
    [InlineData("Shaders/SanguoGroundCrackDecal.shader", "Sanguo/GroundCrackDecal")]
    [InlineData("Shaders/SanguoBossAoEDecal.shader", "Sanguo/BossAoEDecal")]
    [InlineData("Shaders/SanguoHitSpark.shader", "Sanguo/HitSpark")]
    [InlineData("Shaders/SanguoShockwave.shader", "Sanguo/Shockwave")]
    [InlineData("Shaders/SanguoMusouAura.shader", "Sanguo/MusouAura")]
    [InlineData("Shaders/SanguoJwsKnife.shader", "Sanguo/JwsKnife")]
    [InlineData("Shaders/SanguoJwsAdd.shader", "Sanguo/JwsAdd")]
    [InlineData("Shaders/SanguoJwsDistortAdd.shader", "Sanguo/JwsDistortAdd")]
    [InlineData("Shaders/SanguoJwsAlpha.shader", "Sanguo/JwsAlpha")]
    [InlineData("Shaders/SanguoJwsDragon.shader", "Sanguo/JwsDragon")]
    public void Sanguo_Shader_Parses_And_Compiles_To_D3D12_And_Vulkan(string relPath, string expectedName)
    {
        string fullPath = Path.Combine(FindAssetsDir(), relPath);
        Assert.True(File.Exists(fullPath), $"Missing shader: {fullPath}");

        using Shader shader = Shader.LoadFromFile(fullPath);
        Assert.NotNull(shader);
        Assert.Equal(expectedName, shader.Name);

        int passCount = 0;
        foreach (ShaderPass pass in shader.Passes)
        {
            passCount++;
            Assert.True(pass.HasGlsl, $"{expectedName}/{pass.Name} must declare GLSLPROGRAM");
            Assert.True(pass.HasSlang, $"{expectedName}/{pass.Name} must declare SLANGPROGRAM");

            foreach (GraphicsBackend backend in new[] { GraphicsBackend.Direct3D12, GraphicsBackend.Vulkan })
            {
                var request = new ShaderCompileRequest
                {
                    TargetBackend = backend,
                    Language = ShaderLanguage.Hlsl,
                    ShaderName = expectedName,
                    PassName = pass.Name,
                    VertexSource = pass.HlslVertexSource,
                    FragmentSource = pass.HlslFragmentSource,
                    ExtraDefines = ["ENABLE_HEIGHT_FOG"],
                };
                ShaderCompileResult result = s_compiler.Compile(request);
                Assert.True(result.Success,
                    $"Slang compile failed for {expectedName}/{pass.Name} ({backend}): {result.ErrorMessage}\n{result.Diagnostics}");
                Assert.NotNull(result.VertexBytecode);
                Assert.True(result.VertexBytecode.Length > 0);
                Assert.NotNull(result.FragmentBytecode);
                Assert.True(result.FragmentBytecode.Length > 0);
            }
        }
        Assert.True(passCount > 0, $"Shader {expectedName} must have at least one pass.");
    }

    [Theory]
    [InlineData("Shaders/SanguoHero.shader", "Sanguo/Hero", true)]
    [InlineData("Shaders/SanguoSkin.shader", "Sanguo/Skin", true)]
    [InlineData("Shaders/SanguoHair.shader", "Sanguo/Hair", true)]
    [InlineData("Shaders/SanguoMonster.shader", "Sanguo/Monster", true)]
    [InlineData("Shaders/SanguoMonsterGpuSkinning.shader", "Sanguo/MonsterGpuSkinning", false)]
    public void Sanguo_Character_Shaders_Compile_Skinned_Instanced_Variants(string relPath, string expectedName, bool paletteSkinned)
    {
        string fullPath = Path.Combine(FindAssetsDir(), relPath);
        using Shader shader = Shader.LoadFromFile(fullPath);
        Assert.Equal(expectedName, shader.Name);

        string[] defines = paletteSkinned
            ? ["ENABLE_HEIGHT_FOG", "GPU_INSTANCING", "SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS"]
            : ["ENABLE_HEIGHT_FOG", "GPU_INSTANCING", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS"];

        foreach (ShaderPass pass in shader.Passes)
        {
            foreach (GraphicsBackend backend in new[] { GraphicsBackend.Direct3D12, GraphicsBackend.Vulkan })
            {
                ShaderCompileResult result = s_compiler.Compile(new ShaderCompileRequest
                {
                    TargetBackend = backend,
                    Language = ShaderLanguage.Hlsl,
                    ShaderName = expectedName,
                    PassName = pass.Name,
                    VertexSource = pass.HlslVertexSource,
                    FragmentSource = pass.HlslFragmentSource,
                    ExtraDefines = defines,
                });
                Assert.True(result.Success,
                    $"Skinned/Instanced compile failed for {expectedName}/{pass.Name} ({backend}): {result.ErrorMessage}\n{result.Diagnostics}");
            }
        }
    }

    [Theory]
    [InlineData("Shaders/SanguoBillBoard.shader", "Sanguo/BillBoard")]
    [InlineData("Shaders/SanguoCjFire01.shader", "Sanguo/CjFire01")]
    [InlineData("Shaders/SanguoSequence.shader", "Sanguo/Sequence")]
    [InlineData("Shaders/SanguoScene.shader", "Sanguo/Scene")]
    [InlineData("Shaders/SanguoScenePlant.shader", "Sanguo/ScenePlant")]
    public void Sanguo_Environment_Shaders_Compile_GpuInstancing_Variants(string relPath, string expectedName)
    {
        string fullPath = Path.Combine(FindAssetsDir(), relPath);
        using Shader shader = Shader.LoadFromFile(fullPath);
        Assert.Equal(expectedName, shader.Name);

        string[] defines = ["ENABLE_HEIGHT_FOG", "DIRECTIONAL_ONLY", "GPU_INSTANCING", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS", "HAS_COLORS"];
        foreach (ShaderPass pass in shader.Passes)
        {
            foreach (GraphicsBackend backend in new[] { GraphicsBackend.Direct3D12, GraphicsBackend.Vulkan })
            {
                ShaderCompileResult result = s_compiler.Compile(new ShaderCompileRequest
                {
                    TargetBackend = backend,
                    Language = ShaderLanguage.Hlsl,
                    ShaderName = expectedName,
                    PassName = pass.Name,
                    VertexSource = pass.HlslVertexSource,
                    FragmentSource = pass.HlslFragmentSource,
                    ExtraDefines = defines,
                });
                Assert.True(result.Success,
                    $"GPU_INSTANCING compile failed for {expectedName}/{pass.Name} ({backend}): {result.ErrorMessage}\n{result.Diagnostics}");
            }
        }
    }

    [Theory]
    [InlineData("Shaders/SanguoScene.shader", "Sanguo/Scene")]
    [InlineData("Shaders/SanguoTerrainAtlas.shader", "Sanguo/TerrainAtlas")]
    public void Sanguo_Scene_Shaders_Compile_DirectionalOnly_And_AlphaTest_Variants(string relPath, string expectedName)
    {
        string fullPath = Path.Combine(FindAssetsDir(), relPath);
        using Shader shader = Shader.LoadFromFile(fullPath);
        Assert.Equal(expectedName, shader.Name);

        string[][] defineSets =
        [
            ["ENABLE_HEIGHT_FOG", "DIRECTIONAL_ONLY", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS"],
            ["ENABLE_HEIGHT_FOG", "DIRECTIONAL_ONLY", "_ALPHATEST_ON", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS"],
        ];
        foreach (ShaderPass pass in shader.Passes)
        foreach (string[] defines in defineSets)
        foreach (GraphicsBackend backend in new[] { GraphicsBackend.Direct3D12, GraphicsBackend.Vulkan })
        {
            ShaderCompileResult result = s_compiler.Compile(new ShaderCompileRequest
            {
                TargetBackend = backend,
                Language = ShaderLanguage.Hlsl,
                ShaderName = expectedName,
                PassName = pass.Name,
                VertexSource = pass.HlslVertexSource,
                FragmentSource = pass.HlslFragmentSource,
                ExtraDefines = defines,
            });
            Assert.True(result.Success,
                $"Variant compile failed for {expectedName}/{pass.Name} ({backend}, {string.Join(',', defines)}): {result.ErrorMessage}\n{result.Diagnostics}");
        }
    }

    [Theory]
    [InlineData("Shaders/SanguoJwsKnife.shader", "Sanguo/JwsKnife")]
    [InlineData("Shaders/SanguoJwsAdd.shader", "Sanguo/JwsAdd")]
    [InlineData("Shaders/SanguoJwsDistortAdd.shader", "Sanguo/JwsDistortAdd")]
    [InlineData("Shaders/SanguoJwsAlpha.shader", "Sanguo/JwsAlpha")]
    [InlineData("Shaders/SanguoJwsDragon.shader", "Sanguo/JwsDragon")]
    public void Sanguo_JwsVfx_Shaders_Compile_Instanced_And_ParticleMesh_Variants(string relPath, string expectedName)
    {
        string fullPath = Path.Combine(FindAssetsDir(), relPath);
        using Shader shader = Shader.LoadFromFile(fullPath);
        Assert.Equal(expectedName, shader.Name);

        string[][] defineSets =
        [
            ["GPU_INSTANCING"],
            ["GPU_INSTANCING", "PARTICLE_MESH"],
        ];
        foreach (ShaderPass pass in shader.Passes)
        foreach (string[] defines in defineSets)
        foreach (GraphicsBackend backend in new[] { GraphicsBackend.Direct3D12, GraphicsBackend.Vulkan })
        {
            ShaderCompileResult result = s_compiler.Compile(new ShaderCompileRequest
            {
                TargetBackend = backend,
                Language = ShaderLanguage.Hlsl,
                ShaderName = expectedName,
                PassName = pass.Name,
                VertexSource = pass.HlslVertexSource,
                FragmentSource = pass.HlslFragmentSource,
                ExtraDefines = defines,
            });
            Assert.True(result.Success,
                $"JwsVfx compile failed for {expectedName}/{pass.Name} ({backend}, {string.Join(',', defines)}): {result.ErrorMessage}\n{result.Diagnostics}");
        }
    }
}
