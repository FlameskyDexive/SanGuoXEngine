# E6 animation interval guard

## Scope

SanguoActorPresenter now normalizes and caches Animator.UpdateFrameInterval. A presenter writes the animator interval only when the interval changes. This prevents the per-frame setter path from invalidating animation state and dynamic presentation caches when an enemy remains at the same distance band.

## Verification

- Source tests: `py -3 -m pytest Tools -q` = 118 passed.
- C# tests: `dotnet test SanGuoXEngine.Tests.csproj --nologo -v q` = 52 passed.
- Live editor: D3D12, TaoYuanBattle, GameView opened before Play, 10 seconds warm-up.
- Screenshot: `gameview-d3d12.png`, captured by the same Play session.
- Runtime stats: surface 1920x1080, drawCalls=178, instancedDrawCalls=96, staticBatchGroups=168, staticBatchInstances=674, dynamicBatchGroups=8, dynamicBatchInstances=62, gpuFrameTimeMs=6.484, cpuFrameTimeP95Ms=31.541, sustainedFps=41.003, dynamicCollectionCacheBuilds=0, dynamicCollectionCacheHits=180, skinnedPaletteRows=30.

This node validates the guard and real GameView path. The 60 FPS editor gate remains open because the sample includes editor present wait and the broader collection costs.
