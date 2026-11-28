# E2 StaticBatchRegistry and GPU-instancing probe

- Build: `SanGuoXEngine.Game.csproj` succeeded. Existing nullable warnings remain, with no errors.
- Tests: C# `51/51`, Python `108/108`.
- Runtime: D3D12 editor Play with `SANGUO_BATCH_PROBE=1`, TaoYuanBattle, GameView open.
- Probe object query: `staticObjects=64`, `dynamicObjects=64`.
- Runtime stats: `staticBatchGroups=179`, `staticBatchInstances=814`, `dynamicBatchGroups=8`, `dynamicBatchInstances=88`, `instancedDrawCalls=103`, `drawCalls=188`, `staticCollectionCacheHits=0`, `staticCollectionCacheBuilds=0`, `dynamicCollectionCacheHits=90`, `dynamicCollectionCacheBuilds=114`.
- The static rows use `GameObject.IsStatic=true` and are collected by the scene registry. The dynamic rows use the same readable Mesh and a cloned material state, so they exercise the runtime compatible grouping path. The stats prove both groups are present in the current editor camera.
- `gameview-d3d12.png` is the live editor acceptance frame. The probe rows are partly behind the bridge occluder, so the screenshot is not used to claim a visual cube count. The draw/instance counters and object query are the acceptance evidence for this probe.
- This node validates batching behavior and counters. The E7 frame-time gate remains open.
