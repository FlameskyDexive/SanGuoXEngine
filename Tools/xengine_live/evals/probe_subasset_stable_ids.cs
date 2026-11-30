XEngine.Editor.EditorRegistries.Initialize();
var backend = XEngine.Editor.EditorAssetBackend.Instance;
var sb = new System.Text.StringBuilder();
foreach (var path in new[]{"Scene/Fbx/GameLevels/Raw/Fbx/t_shanshi04_01.FBX","Scene/Fbx/GameLevels/Raw/Fbx/i_zx_xiaodiaodeng01_lod1.FBX","Scene/Fbx/GameLevels/Raw/Fbx/i_zx_xiaodiaodeng01_lod2.FBX","Scene/Fbx/GameLevels/Raw/Fbx/i_ly_muche01_01_lod2.FBX"})
{
 var entry=backend.GetEntry(path); sb.Append("## ").Append(path).Append('\n'); if(entry==null) continue;
 foreach(var sub in backend.GetSubAssets(entry.Guid)) sb.Append("name=").Append(sub.Name).Append(" stable=").Append(sub.StableSourceId).Append(" type=").Append(sub.Type==null?"?":sub.Type.Name).Append(" guid=").Append(sub.Guid).Append('\n');
}
return sb.ToString();
