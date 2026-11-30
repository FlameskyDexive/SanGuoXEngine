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

## 运行时证据

当前源码在 D3D12 Editor Play 中完成了 close 和 mid 两次独立采样。两次采样均来自
`TaoYuanBattle.scene` 的活动 GameView，内部 RT 为 1280×720，`RenderScale=1`，角色 Cubemap
有效，`skinnedPaletteRows=46`。原始结果和 PNG 保存在本目录。

- [close.png](close.png) 与 [close.json](close.json) 记录 5.5m 机位。首个英雄进入近景，角色贴图和金属高光可辨认。
- [mid.png](mid.png) 与 [mid.json](mid.json) 记录 11m 机位。首个英雄保持完整轮廓并包含附近环境光照。

这两个样本仍显示桃园场景的岩体面片、黑色背面和遮挡错误。该问题属于 P4 场景几何/材质保真门禁，角色 fixture 本身已经可重复运行。Unity 同帧材质像素对照、头发多遍透明和边缘光仍待后续材质节点。
