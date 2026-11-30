# E10c GameView 清晰度根因审计（2026-11-30）

## 结论

当前可见的场景与角色整体发软，首先是编辑器 GameView 的显示链路问题，不是单独某个角色材质的锐度参数：固定 HD `1280x720` RT 在约 `1091x549` 的 dock 面板内 auto-fit 到小于 `1.0x`，而 GameView 使用线性过滤进行缩放。编辑器截图若直接观察面板，会同时看到场景和角色被缩放软化。

`SanguoBattleDriver` 在本分支已有 `RenderScale = 1f`（commit `663b002`），因此没有再用低内部分辨率制造帧率。这个设置只保证相机 RT 的原生像素，不能消除面板 auto-fit 的线性缩放。

## 静态契约证据

代码位于父仓库引擎 core，不能在本子模块分支直接修改：

- `XEngine.Editor/GUI/Panels/GameViewPanel.cs:67-70` 记录了旧的 `1091x549` dock RT 与 `1920x1080` host surface 的差异，并把默认固定分辨率设为 `HD (1280x720)`。
- `GameViewPanel.cs:451` 在显示阶段对 RT 做 `ApplyDisplayTextureSampling(displayTexture, _zoom)`。
- `GameViewPanel.cs:824-825` 明确 `_zoom < 1` 选择 `TextureMin.Linear`/`TextureMag.Linear`；auto-fit 时该条件成立。
- `GameViewPanel.cs:705-732` 的固定分辨率路径返回 `1280x720`，因此面板尺寸不足时必然缩放显示。
- `GameViewPanel.cs:838-850` 的 `TryCapture()` 读取 `RenderTexture.MainTexture` 原始像素，返回的是 RT 尺寸，不含面板显示缩放；它应作为清晰度基准。

## 现有图像尺寸对照

仓库中旧证据同时存在 `1280x720` 原生 PNG 与 `1091x549` 面板 PNG。前者可用于 RT 清晰度判断，后者只能用于面板布局/可见 GameView 判断：

- `e4-characters/real-monster-prefab/editor-gameview-1280x720.png`：`1280x720`。
- `e0-editor-baseline-20261129/gameview-d3d12.png`：`1091x549`。
- `e7-editor-budget4/gameview-d3d12.png`：`1091x549`。

旧图不是同一帧，不能作为本节点的新验收，只用于证明尺寸链路差异。

## 真实编辑器门禁

本分支尝试使用当前源码启动 D3D12 Editor Play，并先通过反射打开 `GameViewPanel`，但 `--serve` headless host 没有可见 native GameView surface：

- `runtime_menu` 返回 `paths=[]`。
- `GameViewPanel.ActiveInstance` 为 `False`。
- `runtime_screenshot` 返回 `No active GameView panel or render target`。
- `runtime_stats` 只包含 editor surface (`surfaceWidth=1920`, `surfaceHeight=1080`)，`drawCalls=0`、`renderablesCollected=0`。

因此本报告没有把 headless 结果冒充真实 GameView 截图验收。需要在可见桌面 Editor 中完成同一机位的三组样本：

1. auto-fit（记录 `_zoom < 1`，预期面板显示软化）；
2. native `1.0x`（RT 1280x720 原样显示，允许裁切/滚动）；
3. integer Point（`1.0x` 或更高，验证纹理边缘不被线性过滤）。

三组样本必须与同一次 `runtime_stats` 一起保存，并记录 GameView surface、RT 尺寸、RenderScale 和后端。

## 需要在 XEngine `main` 完成的最小契约

1. 保留 `RenderScale=1`，不通过降低内部 RT 分辨率换性能。
2. GameView 增加显式 `Native 1.0x`/`Integer Point` 显示模式，或在可见编辑器验收时强制 `_zoom >= 1`；auto-fit 仍可作为布局样本，但不能作为清晰度结论。
3. `runtime_screenshot` 继续读取 RT 原始像素，另外输出面板显示矩形与缩放因子，避免将 RT 清晰度和面板缩放混为一谈。
4. 如果产品要求 auto-fit 也保持锐利，需要按面板尺寸重建 RT（free aspect）或提供高质量重采样；仅切换到 nearest 会产生像素化，不能替代 native RT。

本分支没有修改引擎 core；`Packages/packages-lock.json` 的既有脏改动未纳入本报告提交。
