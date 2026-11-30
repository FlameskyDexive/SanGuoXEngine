XEngine.Editor.EditorRegistries.Initialize();
var backend = XEngine.Editor.EditorAssetBackend.Instance;
var sb = new System.Text.StringBuilder();
string[] paths = {
    "Scene/Fbx/GameLevels/Raw/Fbx/t_shanshi04_01.FBX",
    "Scene/Fbx/GameLevels/Raw/Fbx/t_shanshi04_01_lod1.FBX",
    "Scene/Fbx/GameLevels/Raw/Fbx/i_zx_xiaodiaodeng01.FBX",
    "Scene/Fbx/GameLevels/Raw/Fbx/i_zx_xiaodiaodeng01_lod1.FBX",
    "Scene/Fbx/GameLevels/Raw/Fbx/i_zx_xiaodiaodeng01_lod2.FBX",
    "Scene/Fbx/GameLevels/Raw/Fbx/i_ly_muche01_01.FBX",
    "Scene/Fbx/GameLevels/Raw/Fbx/i_ly_muche01_01_lod1.FBX",
    "Scene/Fbx/GameLevels/Raw/Fbx/i_ly_muche01_01_lod2.FBX"
};
foreach (var path in paths)
{
    var entry = backend.GetEntry(path);
    sb.Append("## ").Append(path).Append(" entry=").Append(entry != null).Append(entry == null ? "" : " guid=" + entry.Guid).Append('\n');
    if (entry == null) continue;
    foreach (var sub in backend.GetSubAssets(entry.Guid))
    {
        var asset = XEngine.Runtime.AssetDatabase.Get(sub.Guid);
        var mesh = asset as XEngine.Runtime.Resources.Mesh;
        sb.Append("sub=").Append(sub.Name).Append(" type=").Append(sub.Type == null ? "?" : sub.Type.Name).Append(" guid=").Append(sub.Guid);
        if (mesh != null) sb.Append(" verts=").Append(mesh.VertexCount).Append(" indices=").Append(mesh.IndexCount).Append(" subMeshes=").Append(mesh.SubMeshCount);
        sb.Append('\n');
    }
}
return sb.ToString();
