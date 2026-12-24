using System;
using System.IO;
using System.Reflection;

using XEngine.Runtime;

namespace SanGuoXEngine.Data;

/// <summary>
/// Resolves project-relative files under <c>Assets/</c> reliably whether running inside:
/// <list type="bullet">
///   <item>An installed standalone <c>XEngine.Editor</c> launched from any drive/working directory
///         (queries <c>Project.Current.RootPath</c> dynamically when <see cref="Application.IsEditor"/>),</item>
///   <item>A standalone player build (<see cref="Application.DataPath"/>), or</item>
///   <item>Headless CLI tools and unit tests (<c>Assembly.Location</c>, <c>CurrentDirectory</c>, <c>BaseDirectory</c>).</item>
/// </list>
/// </summary>
public static class SanguoProjectPaths
{
    private static bool _editorLookupAttempted;
    private static PropertyInfo? _editorProjectCurrentProp;
    private static PropertyInfo? _editorProjectRootPathProp;

    /// <summary>Returns the active XEngine editor project root path when available, else null.</summary>
    public static string? TryGetEditorProjectRoot()
    {
        try
        {
            if (!_editorLookupAttempted)
            {
                _editorLookupAttempted = true;
                Type? projectType = Type.GetType("XEngine.Editor.Projects.Project, XEngine.Editor", throwOnError: false);
                if (projectType != null)
                {
                    _editorProjectCurrentProp = projectType.GetProperty("Current", BindingFlags.Static | BindingFlags.Public);
                    _editorProjectRootPathProp = projectType.GetProperty("RootPath", BindingFlags.Instance | BindingFlags.Public);
                }
            }

            if (_editorProjectCurrentProp != null && _editorProjectRootPathProp != null)
            {
                object? current = _editorProjectCurrentProp.GetValue(null);
                if (current != null && _editorProjectRootPathProp.GetValue(current) is string root && root.Length > 0)
                    return root;
            }
        }
        catch
        {
            // Player builds or sandboxed test hosts without XEngine.Editor simply fall through.
        }
        return null;
    }

    /// <summary>
    /// Resolves <paramref name="relativePath"/> (e.g. <c>"Assets/Data/TaoYuan/TaoYuanTerrainGrid.bytes"</c>)
    /// to an existing absolute file path, or null when not found.
    /// </summary>
    public static string? ResolveFile(string relativePath)
    {
        if (string.IsNullOrEmpty(relativePath))
            return null;
        if (Path.IsPathRooted(relativePath))
            return File.Exists(relativePath) ? relativePath : null;

        string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);

        string? asmDir = null;
        try
        {
            string loc = typeof(SanguoProjectPaths).Assembly.Location;
            if (!string.IsNullOrEmpty(loc))
                asmDir = Path.GetDirectoryName(loc);
        }
        catch
        {
            // In-memory / collectible assembly load context.
        }

        string?[] roots =
        [
            TryGetEditorProjectRoot(),
            Application.DataPath,
            asmDir,
            Directory.GetCurrentDirectory(),
            AppContext.BaseDirectory,
        ];

        for (int r = 0; r < roots.Length; r++)
        {
            string? dir = roots[r];
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
            {
                string direct = Path.Combine(dir, normalized);
                if (File.Exists(direct))
                    return direct;
                string sub = Path.Combine(dir, "SanGuoXEngine", normalized);
                if (File.Exists(sub))
                    return sub;
                dir = Directory.GetParent(dir)?.FullName;
            }
        }
        return null;
    }

    /// <summary>Returns the project root directory containing <c>Assets/</c>, or null.</summary>
    public static string? TryGetProjectRoot()
    {
        string? editorRoot = TryGetEditorProjectRoot();
        if (!string.IsNullOrEmpty(editorRoot) && Directory.Exists(Path.Combine(editorRoot, "Assets")))
            return editorRoot;

        string? grid = ResolveFile("Assets/Data/TaoYuan/TaoYuanTerrainGrid.bytes");
        if (grid != null)
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(grid)!, "..", "..", ".."));

        string? manifest = ResolveFile("Assets/Data/TaoYuan/SanguoBattleUiManifest.json");
        if (manifest != null)
            return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifest)!, "..", "..", ".."));

        return null;
    }
}
