# P2 角色近景清晰度 fixture

## 目的

`SANGUO_ROLE_SHOWCASE=1` 只收窄了 FOV，仍把角色放在 authored `Scene Camera` 的远景构图里，
不能单独判断角色纹理、材质过滤或 IBL 是否清晰。本节点增加了编辑器专用的可复现机位：

- `SANGUO_ROLE_FIXTURE=close`：距离首个英雄约 5.5 m，角色占据大部分原生 GameView。
- `SANGUO_ROLE_FIXTURE=mid`：距离首个英雄约 11 m，同时保留完整轮廓和附近场景/IBL。
- 两档都强制使用 `_battleCamera.RenderScale = 1.0`，默认战斗机位、运行时内核坐标和 PC/手机包路径不变。
- 运行时脚本 `Tools/xengine_live/evals/role_fixture_state.cs` 记录相机、角色根节点距离、SkinnedMeshRenderer 数量、绘制统计。

## 运行方式

在启动 Editor Play 前设置环境变量，然后执行 `capture_battle_play.cs` 和
`role_fixture_state.cs`。必须在资源导入完成后再保存 PNG 和统计；导入风暴期间的截图只能作为
诊断，不能关闭清晰度门禁。

## 当前状态

源码和项目构建已验证；真实 GameView close/mid 截图、同帧 Unity 对照和角色纹理/过滤结论仍待
运行时验收。现有 `SANGUO_ROLE_SHOWCASE=1` 的远景截图不能替代这个 fixture。
