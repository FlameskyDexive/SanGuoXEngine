# P1 GameView 可见显示链复验

日期：2026-11-30
后端：D3D12
场景：`Scenes/TaoYuanBattle.scene`

## 默认编辑器显示

- Battle Camera `RenderScale=1`
- Camera 内部更新尺寸 `1920×1080`
- GameView 内部 RT `1280×720`
- GameView 默认显示比例 `0.7626805x`
- 可见显示矩形约 `976.23×549.13`
- 显示过滤 `Linear / Linear`
- `imageEffects=0`、`postFxSubmissions=0`
- `drawCalls=168`、`instancedDrawCalls=88`
- `renderablesCollected=770`、`renderablesCulled=548`、`renderablesDrawn=222`
- 采样帧时间 `20.289 ms`，GPU wait `6.678 ms`

截图 `default-fit-linear.png` 来自同一轮 Play。raw PNG 为 1280×720，面板显示会继续缩小到约 0.76268x，不能只用 raw PNG 判断肉眼清晰度。

## 原生 1x 显示

通过 live runtime 将 GameView `_zoom` 固定为 `1.0` 并关闭默认缩放跟随后，运行时状态为：

- 可见显示矩形约 `1280×720`
- 显示过滤 `Nearest / Nearest`
- raw RT 仍为 `1280×720`

证据为 `native-1x-nearest.png`、`native-1x-result.json` 和 `commands-native-1x.json`。

## 后处理 A/B

`SANGUO_EDITOR_POST=1` 后，当前源码报告 `HDR=true`、`imageEffects=2`、`postFxSubmissions=2`、`blitOperations=2`、`transientRenderTargetBytes=20880000`。稳态帧时间约 31–35 ms，明显高于默认编辑器路径。后处理改善曝光和色彩层次，但不能作为当前 60 FPS 默认配置。

## 场景缺口诊断

关闭光照图、关闭岩体法线和调整岩体 AlphaClip 的运行时对照都保留在目录中。黑色区域仍存在。当前证据指向场景几何/材质内容差异，需要继续按具体 LOD2 城墙材质和岩体几何核对。`b_qy_chengqiang01_c.png` 本身包含黑色门洞区域，不能把所有黑色区域直接判定为引擎丢绘。

## 角色近景

`role-showcase.png` 为 `SANGUO_ROLE_SHOWCASE=1` 的当前源码 D3D12 采样。该采样仍保留真实场景背景，角色近景、头发、脸部、武器和服装可继续做 Unity 同帧 ROI 对照。

## 结论

P1 的 RT、RenderScale 和显示过滤状态已经可追溯。默认面板自动适配会产生一次 Linear 缩小，原生 1x 路径可以复现并使用 Nearest。默认后处理仍关闭，P2/P3 的材质、光照和场景保真门禁继续开放。
