# P0 计划与资源完整性基线

日期：2026-11-30
后端：D3D12
场景：`Assets/Scenes/TaoYuan.scene`

## 采样

- `py -3 -m pytest Tools/sanguo_import -q` 通过 109 项。
- `dotnet test SanGuoXEngine.Tests.csproj --nologo -v q` 通过 52 项。
- 真实 Editor 通过 `Tools/xengine_live/mcp_live.py` 打开场景、打开 GameView 并进入 Play。
- 资源审计在同一次 Editor 运行中对每个 MeshRenderer 调用 `EnsureLoaded()`，再读取 `Mesh.Res` 和材质 `Res`。

## 结果

- 场景对象 4049，MeshRenderer 3256，LODGroup 1378，材质绑定 3140。
- Mesh AssetID 非空 3256/3256，真正解析成功 3160/3256。
- Mesh.Res 缺失 96 个，材质 Res 缺失 0 个。
- 缺失集中在 `t_shanshi04_01` 的 85 个实例，以及少量 `i_zx_xiaodiaodeng01`、`i_ly_muche01_01` 的 LOD1/LOD2。
- 角色和场景材质缺失不是当前 96 个空 Mesh 的直接原因。
- 同次 GameView 截图为 1280×720。统计为 438 draws、371 instanced draws、942 collected、167 culled、775 drawn。该次冷启动采样的 CPU P95 91.386 ms、GPU 66.335 ms、Present wait 23.9926 ms，只用于记录当前冷启动基线。

## 证据

- 命令：`p0-plan-baseline-20261130-commands-gameview.json`
- 结果：`p0-plan-baseline-20261130/result-gameview-before.json`
- 资源审计脚本：`Tools/xengine_live/evals/audit_scene_mesh_assets.cs`
- 截图：`p0-plan-baseline-20261130/mesh-audit-before-gameview.png`

## 结论

P0 通过基础测试和真实 Editor 采样，但资源完整性门禁未通过。下一节点先修复 FBX 子资产和 LOD GUID 链，禁止用隐藏 Renderer、替换低模或关闭 LOD 绕过缺失。
