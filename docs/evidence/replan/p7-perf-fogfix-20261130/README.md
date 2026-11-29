# P7 去雾后的编辑器 30 秒性能基线

- 日期：2026-11-30
- 后端：D3D12
- GameView：HD 1280×720，RenderScale 1.0，默认后处理关闭
- 逻辑规模：234 个敌人，默认展示体预算

## 真实采样

- `sustainedFps=49.51`
- `cpuFrameTimeP50Ms=19.44`
- `cpuFrameTimeP95Ms=21.42`
- `gpuFrameTimeMs=6.97`
- `presentWaitMs=7.52`
- `renderCollectMs=3.10`
- `componentCollectMs=2.57`
- `skinnedCollectMs=1.75`
- `skinningUpdateMs=1.64`
- `staticRegistryMs=0.028`
- `drawCalls=167`
- `instancedDrawCalls=88`
- `staticBatchGroups=155`
- `staticBatchInstances=620`
- `dynamicBatchGroups=7`
- `dynamicBatchInstances=57`
- `skinnedPaletteRows=30`

最近帧时间主要落在 17–22 ms，GPU 低于预算，当前最大项是编辑器 CPU 帧和 Present wait。该结果比有雾或启动尖峰样本稳定，但仍未达到 v10 的 CPU P95 ≤ 16.6 ms、稳态 FPS ≥ 60 门禁。

## 开放项

继续拆解编辑器收集、蒙皮和 Present 路径。不能通过降低 GameView 分辨率、减少 234 个逻辑敌人、关闭正确性 Pass 或隐藏场景对象来关闭本门禁。

## 证据

- `commands-d3d12.json`
- `result-d3d12.json`
- `gameview-d3d12.png`