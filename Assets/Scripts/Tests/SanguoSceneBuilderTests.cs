using System;
using System.Collections.Generic;

using SanGuoXEngine.Editor;
using XEngine.Runtime;
using XEngine.Vector;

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

    [Fact]
    public void ResolvePendingLodRenderers_DuplicatePaths_BindStrictlyToOwnSubtree()
    {
        var root = new GameObject("Root");

        var propA = new GameObject("Prop (1)");
        propA.SetParent(root, false);
        var lod0A = propA.AddComponent<MeshRenderer>();
        var childA = new GameObject("Prop_lod1");
        childA.SetParent(propA, false);
        var lod1A = childA.AddComponent<MeshRenderer>();

        var propB = new GameObject("Prop (1)");
        propB.SetParent(root, false);
        var lod0B = propB.AddComponent<MeshRenderer>();
        var childB = new GameObject("Prop_lod1");
        childB.SetParent(propB, false);
        var lod1B = childB.AddComponent<MeshRenderer>();

        var lvlA0 = new LODLevel { ScreenRelativeTransitionHeight = 0.3f };
        var lvlA1 = new LODLevel { ScreenRelativeTransitionHeight = 0.05f };
        var lvlB0 = new LODLevel { ScreenRelativeTransitionHeight = 0.3f };
        var lvlB1 = new LODLevel { ScreenRelativeTransitionHeight = 0.05f };

        // Simulate flat dictionary where propB overwrote propA's entries.
        var flatMap = new Dictionary<string, MeshRenderer>(StringComparer.Ordinal)
        {
            ["Root/Prop (1)"] = lod0B,
            ["Root/Prop (1)/Prop_lod1"] = lod1B,
        };
        var pending = new List<(LODLevel Level, string RendererPath, string GroupPath, GameObject GroupObject)>
        {
            (lvlA0, "Root/Prop (1)", "Root/Prop (1)", propA),
            (lvlA1, "Root/Prop (1)/Prop_lod1", "Root/Prop (1)", propA),
            (lvlB0, "Root/Prop (1)", "Root/Prop (1)", propB),
            (lvlB1, "Root/Prop (1)/Prop_lod1", "Root/Prop (1)", propB),
        };
        var warnings = new List<string>();

        SanguoSceneBuilder.ResolvePendingLodRenderers(pending, flatMap, warnings);

        Assert.Empty(warnings);
        Assert.Same(lod0A, Assert.Single(lvlA0.Renderers));
        Assert.Same(lod1A, Assert.Single(lvlA1.Renderers));
        Assert.Same(lod0B, Assert.Single(lvlB0.Renderers));
        Assert.Same(lod1B, Assert.Single(lvlB1.Renderers));
    }

    [Fact]
    public void ComputeUnscaledLodSize_DividesByMaxAbsLossyScale()
    {
        float unscaled = SanguoSceneBuilder.ComputeUnscaledLodSize(1.7614f, new Float3(3.824f, 3.824f, 3.824f));
        Assert.InRange(unscaled, 0.460f, 0.461f);
        Assert.Equal(5.0f, SanguoSceneBuilder.ComputeUnscaledLodSize(5.0f, Float3.One));
        Assert.Equal(5.0f, SanguoSceneBuilder.ComputeUnscaledLodSize(5.0f, Float3.Zero));
    }
}
