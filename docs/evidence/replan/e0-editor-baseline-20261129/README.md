# E0 current editor baseline

- D3D12 editor Play, TaoYuanBattle, Battle Camera, GameView open.
- Scripts compiled before entering Play. The current game assembly was built with `dotnet build SanGuoXEngine.Game.csproj`.
- Warm sample: `drawCalls=130`, `instancedDrawCalls=99`, `staticBatchGroups=178`, `staticBatchInstances=792`, `dynamicBatchGroups=8`, `dynamicBatchInstances=113`, `cpuFrameTimeP95Ms=25.72`, `gpuFrameTimeMs=6.28`, `sustainedFps=48.44`.
- `gameview-d3d12.png` records the pre-E1 camera failure. The environment renders, but the battle actors are behind the gate and do not appear in the frame.
- This evidence is the current baseline for E1 and later batching comparisons. Historical zero-frame or stale-assembly samples are not used.
