var scene = XEngine.Runtime.Resources.Scene.Current;
if (scene == null) return "scene=null";
var sb = new System.Text.StringBuilder();
var missing = new System.Collections.Generic.List<string>();
var loaded = new System.Collections.Generic.Dictionary<string, int>(System.StringComparer.Ordinal);
int total = 0, idBound = 0, resolved = 0, materialMissing = 0;
System.Func<XEngine.Runtime.GameObject, string> pathOf = delegate(XEngine.Runtime.GameObject go) {
    var parts = new System.Collections.Generic.List<string>();
    var current = go;
    while (current != null) { parts.Add(current.Name); current = current.Transform.Parent == null ? null : current.Transform.Parent.GameObject; }
    parts.Reverse();
    return string.Join("/", parts);
};
foreach (var go in scene.AllObjects)
{
    var renderer = go.GetComponent<XEngine.Runtime.MeshRenderer>();
    if (renderer == null) continue;
    total++;
    var id = renderer.Mesh.AssetID;
    if (id != System.Guid.Empty) idBound++;
    try { renderer.Mesh.EnsureLoaded(); } catch (System.Exception e) { missing.Add(pathOf(go) + "|asset=" + id + "|ensure=" + e.GetType().Name); continue; }
    var mesh = renderer.Mesh.Res;
    if (mesh == null) { missing.Add(pathOf(go) + "|asset=" + id + "|mesh=null"); continue; }
    resolved++;
    var key = mesh.Name + "|" + id;
    loaded[key] = loaded.TryGetValue(key, out var n) ? n + 1 : 1;
    for (int i = 0; i < renderer.Materials.Count; i++)
    {
        var material = renderer.Materials[i];
        material.EnsureLoaded();
        if (material.Res == null) materialMissing++;
    }
}
sb.Append("scene=").Append(scene.Name).Append(" total=").Append(total).Append(" idBound=").Append(idBound).Append(" resolved=").Append(resolved).Append(" meshMissing=").Append(missing.Count).Append(" materialMissing=").Append(materialMissing).Append('\n');
sb.Append("meshKinds=").Append(loaded.Count).Append('\n');
foreach (var pair in loaded) sb.Append("mesh=").Append(pair.Key).Append(" count=").Append(pair.Value).Append('\n');
sb.Append("missingRows=").Append(missing.Count).Append('\n');
for (int i = 0; i < missing.Count; i++) sb.Append(missing[i]).Append('\n');
return sb.ToString();
