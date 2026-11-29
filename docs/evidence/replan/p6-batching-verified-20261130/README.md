# P6 静态运行时动态合批与 GPU Instancing 复验

- 日期：2026-11-30
- 后端：D3D12
- 场景：`Scenes/TaoYuanBattle.scene`
- 进程环境：`SANGUO_BATCH_PROBE=1`，真实 Editor Play / GameView，HD 1280×720

## 结果

基线、动态移动后、静态移动后三次 `runtime_stats` 均保持：

- `staticBatchGroups=163`
- `staticBatchInstances=748`
- `dynamicBatchGroups=8`
- `dynamicBatchInstances=81`
- `instancedDrawCalls=93`
- `drawCalls=172`

动态探针 `BatchProbe.Dynamic.0` 移动后 `Scene.StructureVersion` 保持 `6485`，静态 registry 没有重建。静态探针 `BatchProbe.Static.0` 移动后版本从 `6485` 变为 `6486`，同一采样报告 `staticRegistryFullRebuilds=1`、`staticRegistryPartialRebuilds=1`，静态实例上传从 128256 增到 131520 字节。该变化证明静态对象只触发受影响组的局部失效，动态对象不会污染静态 registry。

Frame Debugger 同一 Play 会话返回：

- `leafEventCount=179`
- `drawCount=172`
- `captureScope=GameRendering`
- `_CameraColorTexture 1280x720 Short4`
- 事件中同时出现角色/敌人 `DrawInstanced`、静态批次 `[StaticBatch[n] sources=<Renderer GUIDs>]` 和未兼容对象的逐 Renderer `Draw`。

这证明批次结果实际进入有序 GPU 命令流，并且 Frame Debugger 能追溯静态组的源 Renderer，而不是只修改统计计数。

## 性能观察

三次统计的 CPU P95 为 28.19、26.58、25.52 ms，GPU 为 9.16、10.35、9.03 ms，稳态 FPS 为 43.84、46.20、44.82。P7 的 60 FPS 门禁仍开放，下一步继续处理编辑器收集、蒙皮和 Present 瓶颈。

## 证据

- `commands-d3d12.json`
- `result-d3d12.json`
- `normalized.json`
- `gameview-d3d12.png`