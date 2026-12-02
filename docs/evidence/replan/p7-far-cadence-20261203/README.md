# P7 远景展示更新间隔复验（2026-12-03）

本节点复验 `SanguoActorPresenter.ShouldApplyPresentation` 与 `SanguoBattleDriver` 的远景展示节拍。固定步进战斗内核仍按每帧运行，远景 presenter 按动画 LOD 间隔更新渲染姿态，近景保持每帧更新。当前默认远景间隔为 2 帧。

## 证据

- `gameview-d3d12.png` 与 `result-d3d12.json` 来自真实 XEngine Editor D3D12 Play，会话保留 234 个逻辑敌人和 4 个默认远景展示体。
- `commands-d3d12.json` 是该次采样的命令流。截图与 runtime_stats 同一采样。
- 运行统计为 `drawCalls=178`、`instancedDrawCalls=96`、`staticBatchGroups=168`、`staticBatchInstances=674`、`dynamicBatchGroups=8`、`dynamicBatchInstances=62`、`skinnedPaletteRows=30`、`cpuFrameTimeP95Ms=22.8728`、`gpuFrameTimeMs=6.2339`、`sustainedFps=54.78`。

## 回归

- `py -3 -m pytest Tools -q`：109 passed。
- `dotnet test SanGuoXEngine.Tests.csproj --no-restore --nologo -v q`：通过，包含 `Presenter_ReducesFarPresentationCadence_WithoutChangingKernel`。
- 单元测试验证 interval=2 时按帧交替更新，恢复 interval=1 后每帧更新。

该节点降低远景渲染姿态和动画采样的 CPU 工作量，当前 P7 的 CPU P95 16.6 ms 与稳态 60 FPS 门禁仍未通过，继续处理组件收集、蒙皮和长时间稳定性。
