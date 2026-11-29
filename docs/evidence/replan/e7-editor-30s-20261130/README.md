# V7 editor 30-second performance sample

- Backend: D3D12. Scene: TaoYuanBattle. GameView opened before Play.
- Warm-up: 30 seconds in the current source editor. Screenshot and stats came from the same Play session.
- Surface: 1920x1080. DrawCalls=178, InstancedDrawCalls=96, StaticBatchGroups=168, StaticBatchInstances=674, DynamicBatchGroups=8, DynamicBatchInstances=62.
- CPU frame P95=27.283 ms, GPU frame=9.633 ms, present wait=8.267 ms, sustained FPS=40.003.
- Component collect=2.695 ms, render collect=3.303 ms, skinning update=1.700 ms, particle collect=0.240 ms. Managed live=728 MB, private=3007 MB.
- The 60 FPS editor gate remains open. The sample is retained as the long-run baseline for the next performance node. It does not justify lowering RenderScale or removing logical enemies.
