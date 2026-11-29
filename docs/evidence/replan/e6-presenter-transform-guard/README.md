# E6-A presenter transform guard

## Change

`SanguoActorPresenter.ApplyKernelPose` now caches the last presented position and yaw. It writes the
root Transform only when either value changes. This prevents the unconditional `LocalEulerAngles`
setter from incrementing `Transform.Version` and invalidating all child skinned-renderer caches.

## Verification

- Full submodule test suite: 52/52 passed.
- Focused regression: `Presenter_SkipsStableYawTransformWrites` confirms two identical poses leave
  `Transform.Version` unchanged with a non-zero facing vector.
- Real D3D12 Editor Play with `SANGUO_PERF_PROBE=1`, 120 warmup frames and 600 probe frames.
  The same run reported `dynamicCollectionCacheBuilds=0`, `dynamicCollectionCacheHits=180`,
  `staticBatchGroups=168`, `staticBatchInstances=674`, `drawCalls=178`, and
  `instancedDrawCalls=96`.
- The 600-frame probe reported `simulationAllocatedBytes=1847552`, `simulationGen0=1`,
  `lateAllocatedBytes=318560`, `lateGen0=0`. The full E6 60 FPS gate remains open because the
  default scene is still CPU/present-bound. This node validates transform-cache invalidation and
  does not claim the whole performance budget.

The screenshot and raw command result came from the same Play session in
`e6-presenter-transform-guard-600-result.json`.
