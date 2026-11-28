# E7 编辑器终验（当前失败样本）

日期：2026-11-29  
后端：D3D12  
入口：默认 `TaoYuanBattle.scene` Play，不启用角色 showcase

## 当前结果

- 默认战斗视图保留完整 234 个逻辑敌人，真实敌人展示预算为 8 个，远距离敌人动画降为隔帧更新。
- 静态注册、GPU Instancing、英雄蒙皮和 HUD 仍然工作。
- 该优化降低了 `skinnedPaletteRows` 和编辑器 UI 提交量，但当前主机上的稳态性能仍未达到 E7 门禁。

## D3D12 原始样本

来源：`xengine/runtime-result.json`

- `sustainedFps=46.65`
- `cpuFrameTimeP50Ms=25.05`
- `cpuFrameTimeP95Ms=29.24`
- `gpuFrameTimeMs=6.15`
- `presentWaitMs=8.23`
- `drawCalls=193`
- `instancedDrawCalls=112`
- `skinnedPaletteRows=34`
- `renderCollectMs=3.43`
- `componentCollectMs=2.73`
- `skinningUpdateMs=1.74`

截图：`xengine/gameview-d3d12-default-budget.png`

## 门禁状态

E7 要求 CPU P95 ≤ 16.6 ms、P99 ≤ 25 ms、稳态 60 FPS、600 帧无 Gen0 GC。当前 P95 和 FPS 均未通过，不能进入 E8 出包。

下一轮继续检查编辑器主循环调度、surface present wait、场景收集缓存命中率和 600 帧分配快照。

