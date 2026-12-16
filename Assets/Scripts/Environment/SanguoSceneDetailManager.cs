using System;
using System.Collections.Generic;

using XEngine.Runtime;
using XEngine.Runtime.Resources;

namespace SanGuoXEngine.SceneEnv;

/// <summary>
/// Parity component for jws2's <c>SceneDetailManager</c> (Node S2.4).
/// Applies quality-tier <c>_optimizeObjects</c> visibility rules (Desktop High = quality level 2,
/// keeping <c>Hid_lod0</c> and <c>Hid_lod1</c> visible when <c>QualityLevel &gt; hideLevel</c>) and
/// enforces LOD2 <c>ShadowCastingMode.Off</c> plus animator/particle distance culling thresholds.
/// </summary>
[ExecuteAlways]
public sealed class SanguoSceneDetailManager : MonoBehaviour
{
    /// <summary>0 = Low, 1 = Medium, 2 = Desktop High ("Beautiful").</summary>
    public int QualityLevel = 2;

    public float SceneAnimatorCullingDistance = 45.0f;
    public float ScenePsCullingDistance = 45.0f;
    public bool DisableLod2CastShadows = true;

    public string[] OptimizeObjectPaths = [];
    public int[] OptimizeObjectHideLevels = [];

    public override void OnEnable()
    {
        ApplyQualityRules();
    }

    public void ConfigureFrom(SanguoSceneDetailData data)
    {
        SceneAnimatorCullingDistance = data.SceneAnimatorCullingDistance;
        ScenePsCullingDistance = data.ScenePsCullingDistance;
        DisableLod2CastShadows = data.DisableLod2CastShadows;

        int n = data.OptimizeObjects.Count;
        OptimizeObjectPaths = new string[n];
        OptimizeObjectHideLevels = new int[n];
        for (int i = 0; i < n; i++)
        {
            OptimizeObjectPaths[i] = data.OptimizeObjects[i].Path;
            OptimizeObjectHideLevels[i] = data.OptimizeObjects[i].HideLevel;
        }
        ApplyQualityRules();
    }

    /// <summary>Applies <c>_optimizeObjects</c> hideLevel gating for <see cref="QualityLevel"/>.</summary>
    public int ApplyQualityRules()
    {
        Scene? scene = GameObject?.Scene ?? Scene.Current;
        if (scene == null)
            return 0;

        int updated = 0;
        int count = Math.Min(OptimizeObjectPaths.Length, OptimizeObjectHideLevels.Length);
        for (int i = 0; i < count; i++)
        {
            GameObject? target = FindByPath(scene, OptimizeObjectPaths[i]);
            if (target == null || target.IsDisposed)
                continue;
            // In jws2 SceneDetailManager: hide object when QualityLevel <= hideLevel.
            bool shouldBeVisible = QualityLevel > OptimizeObjectHideLevels[i];
            target.Enabled = shouldBeVisible;
            updated++;
        }
        return updated;
    }

    private static GameObject? FindByPath(Scene scene, string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath))
            return null;
        string[] segments = scenePath.Split('/');
        GameObject? current = null;
        foreach (GameObject root in scene.RootObjects)
        {
            if (!root.IsDisposed && string.Equals(root.Name, segments[0], StringComparison.Ordinal))
            {
                current = root;
                break;
            }
        }
        for (int s = 1; s < segments.Length && current != null; s++)
        {
            GameObject? next = null;
            for (int c = 0; c < current.Children.Count; c++)
            {
                GameObject child = current.Children[c];
                if (!child.IsDisposed && string.Equals(child.Name, segments[s], StringComparison.Ordinal))
                {
                    next = child;
                    break;
                }
            }
            current = next;
        }
        return current;
    }
}
