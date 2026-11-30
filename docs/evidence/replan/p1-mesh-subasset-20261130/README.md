# P1 Mesh 子资产和模型清晰度

日期：2026-11-30
后端：D3D12
场景：`Assets/Scenes/TaoYuan.scene` 和 `Assets/Scenes/TaoYuanBattle.scene`

## 根因

FBX 文件存在，材质也能解析。部分 FBX 的唯一 Mesh 子资产被模型导入器记录成带二进制前缀的稳定源名，例如 `t_shanshi04_01` 的子资产名为 `S\\x18...Geometry/slot0`。SceneBuilder 原先只根据 manifest 的显示名计算派生 GUID，导致场景引用的 GUID 与真实子资产 GUID 不一致。

## 修复

`SanguoSceneBuilder.ResolveMeshGuid` 现在使用 manifest 的 `fbx` 工程路径查询实际导入条目。它优先匹配派生 GUID、稳定源名和显示名。父 FBX 只有一个 Mesh 子资产且名称无法匹配时，使用该唯一实际 Mesh GUID，并记录警告。SpeedTree `.asset` 没有 manifest 条目的既有开放项仍单独记录。

重新生成 TaoYuan 和 TaoYuanBattle 场景后，所有普通 FBX MeshRenderer 均绑定到真实导入子资产。

## 验收

- `py -3 -m pytest Tools/sanguo_import -q` 通过 109 项。
- `dotnet test SanGuoXEngine.Tests.csproj --nologo -v q` 通过 52 项。
- 真实 Editor 生成两个场景后进入 Play，逐 Renderer 调用 `EnsureLoaded()`。
- 修复前 Mesh.Res 成功 3160/3256，缺失 96 个。
- 修复后 Mesh.Res 成功 3256/3256，缺失 0 个，材质缺失 0 个。
- 修复后同次 GameView 截图为 1280×720，统计为 451 draws、383 instanced draws、967 collected、179 culled、788 drawn。该次采样 CPU P95 90.826 ms、GPU 82.087 ms、Present wait 38.1107 ms，性能门禁仍开放。
- 生成器仍报告 16 个 SpeedTree 缺失 manifest 警告，未把它们伪装成通过。

## 证据

- 生成命令：`p1-mesh-subasset-20261130-generate-commands-v3.json`
- 生成结果：`p1-mesh-subasset-20261130/generate-result-v3.json`
- 运行命令：`p1-mesh-subasset-20261130-commands-gameview-v3.json`
- 运行结果：`p1-mesh-subasset-20261130/result-gameview-after-v3.json`
- 审计脚本：`Tools/xengine_live/evals/audit_scene_mesh_assets.cs`
- 修复前截图：`../p0-plan-baseline-20261130/mesh-audit-before-gameview.png`
- 修复后截图：`mesh-audit-after-gameview.png`

## 结论

P1 的 Mesh 子资产门禁通过。角色和场景的共同模糊根因已经排除一部分，后续继续处理 GameView 显示链、材质/IBL、场景颜色和性能。性能未因该修复自动达标，不能把本节点的截图误作 60 FPS 通过。
