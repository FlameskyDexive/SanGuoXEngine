# GameView 模糊根因审计

## 当前结论

- `XEngine.Editor/GUI/Panels/GameViewPanel.cs` 的 `_resolutionIndex` 默认值为 `0`，对应 `Free Aspect`。
- `ResolveGameRenderSize` 在 Free Aspect 下使用面板逻辑尺寸创建 GameView RenderTexture。已有真实 D3D12 采样返回的 GameView PNG 尺寸为 `1091x549`，而 `runtime_stats.surfaceWidth/surfaceHeight` 为宿主窗口 `1920x1080`。这两个尺寸不是同一个目标，不能用 surface 字段证明 GameView RT 是原生分辨率。
- `SanguoBattleDriver` 和 `SanguoCaptureStudio` 已把 `RenderScale` 固定为 `1.0`。E4 真实对照显示从 `0.67` 改为 `1.0` 后角色 ROI 梯度约提升 52%，这是已经修复的第一层软化来源。
- 当前普通 Play 入口仍依赖用户保存的 GameView 分辨率状态。未把 GameView 固定到计划要求的 `HD (1280x720)` 或 `Full HD (1920x1080)` 前，场景与角色会按面板尺寸渲染，无法关闭分辨率链路门禁。

## 入口修复

`Tools/xengine_live/evals/configure_gameview_native.cs` 在已经可见的 GameView 上把私有 `_resolutionIndex` 设为 `7`，即 `Full HD (1920x1080)`，并请求重绘。它用于验证和重拍，不修改场景材质、不添加锐化。

## 现有证据

- `../e4-editor-native-resolution-20261129/` 是 `RenderScale=0.67` 与 `1.0` 的真实 D3D12 对照。
- `../e7-editor-30s-20261130/result-d3d12.json` 与 `gameview-d3d12.png` 是当前代码的真实截图基线，但截图尺寸仍为 `1091x549`，因此只能作为历史基线，不能关闭固定 GameView RT 门禁。

## 本轮限制

本轮从独立 worktree 启动的 `mcp_live.py` 能进入 Play，但未建立可见 `GameViewPanel.ActiveInstance`，`runtime_screenshot` 返回 `No active GameView panel or render target`。没有把这次零帧/无截图结果当作通过。需要在有可见 GameView 的编辑器窗口中运行 `enter_battle_play.cs`，等待面板激活后运行 `configure_gameview_native.cs`，再保存新的截图、`runtime_stats` 和尺寸链结果。
