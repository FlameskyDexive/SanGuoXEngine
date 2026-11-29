# P1 / GameView native HD output acceptance

- 日期：2026-11-30
- 后端：D3D12
- 编辑器提交：`6b1212cd8`（GameView 默认 HD 输出与旧 Free Aspect 状态迁移）
- 子模块源码：`sub/sanguo-demo-rebuild`，基于当前整合分支

## 结论

旧的 Free Aspect 状态会按面板逻辑尺寸创建 1091×549 的 GameView RT。宿主 surface 的 1920×1080 统计不能代表 GameView RT 尺寸。引擎现在对新 GameView 默认使用 HD 1280×720，并把旧版未带 `resolutionStateVersion` 的 Free Aspect 状态迁移到 HD。用户之后显式选择 Free Aspect 时，版本化状态会保留该选择。

## 真实 GameView 证据

- `gameview-d3d12.png` 来自当前源码构建的编辑器、D3D12、TaoYuanBattle Play。
- `result-d3d12-v2.json` 与截图来自同一次 commands 采样。
- PNG 尺寸为 1280×720。
- `runtime_stats.surfaceWidth/surfaceHeight` 仍为 1920×1080，这是宿主 surface。GameView PNG 尺寸是本节点的 RT 证据。
- 采样统计为 167 drawCalls、88 instancedDrawCalls、11.217 ms GPU、40.82 sustained FPS。60 FPS 性能门禁仍开放，不能由本节点关闭。

## 未关闭门禁

场景远景白化、角色近景材质和有效 IBL、编辑器 CPU/Present 瓶颈仍按 v9 P2、P3、P7 继续处理。本节点只关闭 GameView 的默认低尺寸输出问题。

## Post-processing visual sample

With `SANGUO_EDITOR_POST=1`, the same GameView fixture uses the HDR/Volume path. The PNG remains 1280×720 and the sample reports two image-effect passes, 28.07 ms GPU and 29.18 sustained FPS. This mode improves exposure separation but is a visual reference, not the editor performance baseline. The default editor path keeps post FX off until the CPU and Present budget closes.
