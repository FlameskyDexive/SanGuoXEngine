# 远景展示更新间隔

`SanguoActorPresenter.ShouldApplyPresentation(interval)` 只降低远景展示姿态与动画采样频率。
固定步战斗内核继续每个 tick 更新，近景展示保持每帧更新。新增回归测试覆盖 interval=1 和
interval=2 的交替行为。

## 验证

- `dotnet build SanGuoXEngine.Game.csproj --no-restore` 成功，0 errors。
- `dotnet test SanGuoXEngine.Tests.csproj --no-restore --nologo -v q` 通过 53/53。
- `py -3 -m pytest Tools -q` 通过 125 项。
- [d3d12.png](d3d12.png) 和 [runtime.json](runtime.json) 来自同一次当前源码 D3D12 Editor Play。
  采样为 1280×720 RT，`staticBatchInstances=638`、`dynamicBatchInstances=57`、
  `skinnedPaletteRows=30`、CPU P95 21.55ms、GPU 6.19ms、稳态约 48.91 FPS。

该节点没有关闭 P7 的 60 FPS 门禁。当前主成本仍在 `renderCollectMs=3.27ms`、
`componentCollectMs=2.65ms`、`skinnedCollectMs=1.71ms` 和 `presentWaitMs=7.70ms`，需要继续做引擎侧收集与 Present 优化。
