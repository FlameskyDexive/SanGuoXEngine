# t_shanshi04_01 Mesh 子资产身份根因

## 复现

- 资源：`Assets/Scene/Fbx/GameLevels/Raw/Fbx/t_shanshi04_01.FBX`
- FBX `.meta` GUID：`5f3cf56c-965d-42a5-114d-ba0a2c701065`
- SceneBuilder 依据 Unity 导出写入的 Mesh stable name：`t_shanshi04_01`
- 期望的派生 GUID：`7bad6c9b-6a32-5878-2b9d-5e750a77e3b3`

重新导入修复后的 FBX 后，编辑器实时探针仍返回：

```text
status=Imported
Mesh|t_shanshi04_01/slot0|3a1f01c3-403d-7e32-1eb2-8dc8c9a9f2c0
```

这证明场景引用的 `t_shanshi04_01` GUID 与实际 FBX 子资产 `t_shanshi04_01/slot0` 不一致。此前 Geometry 名称还曾被双重序列化成 `S<length>...`, 已在转换器中修复。当前剩余问题是 legacy FBX 的单材质 slot 稳定身份，需要 SceneBuilder 在编辑器资产已导入时按实际 Mesh 子资产身份解析。

## 验证命令

```powershell
py -3 -m pytest Tools/sanguo_import -q
# 结果：108 passed

dotnet build SanGuoXEngine.Editor.csproj --nologo -v:minimal
# 结果：0 errors
```

实时探针结果见 `probe-reimport.json`。该证据来自 D3D12 编辑器、当前源码分支和显式 `ReimportWithResult`。

## 整合分支最终复验

在 `sub/sanguo-demo-rebuild` 整合分支重新生成 TaoYuan 和 TaoYuanBattle 后，实时资源审计得到 `Mesh.Res=3256/3256`、`meshMissing=0`、`materialMissing=0`。岩体 83 个实例使用 `t_shanshi04_01/slot0` 的实际 GUID `3a1f01c3-403d-7e32-1eb2-8dc8c9a9f2c0`。

- Python：109 passed
- C#：52 passed
- GameView：1280×720
- 同次采样：441 draws、375 instanced draws、990 collected、204 culled、786 drawn
- 性能仍未通过 P7，CPU P95 75.668 ms，GPU 56.48625 ms，Present wait 25.3342 ms
- 截图：`gameview-after.png`
- 命令：`gameview-commands.json`
- 结果：`gameview-result.json`

SpeedTree 资产仍有 16 个 manifest 缺失警告，作为独立场景保真节点处理。
