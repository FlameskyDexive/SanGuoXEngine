using System;
using System.Collections.Generic;

using SanGuoXEngine.Editor;
using XEngine.Runtime;

using Xunit;

namespace SanGuoXEngine.Tests;

public sealed class SanguoSceneBuilderTests
{
    [Fact]
    public void ResolvePendingLodRenderers_Binds_Child_Renderers_And_Reports_Missing()
    {
        var childGo = new GameObject("Rock_LOD0");
        var childRenderer = childGo.AddComponent<MeshRenderer>();

        var level0 = new LODLevel { ScreenRelativeTransitionHeight = 0.5f };
        var level1 = new LODLevel { ScreenRelativeTransitionHeight = 0.1f };

        var pending = new List<(LODLevel Level, string RendererPath, string GroupPath)>
        {
            (level0, "Root/Rock/Rock_LOD0", "Root/Rock"),
            (level1, "Root/Rock/Rock_LOD1_Missing", "Root/Rock"),
        };

        var rendererByPath = new Dictionary<string, MeshRenderer>(StringComparer.Ordinal)
        {
            ["Root/Rock/Rock_LOD0"] = childRenderer,
        };
        var warnings = new List<string>();

        SanguoSceneBuilder.ResolvePendingLodRenderers(pending, rendererByPath, warnings);

        Assert.Single(level0.Renderers);
        Assert.Same(childRenderer, level0.Renderers[0]);
        Assert.Empty(level1.Renderers);
        Assert.Single(warnings);
        Assert.Contains("Rock_LOD1_Missing", warnings[0], StringComparison.Ordinal);
    }
}
