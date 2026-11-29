# E2 Cubemap audit and export accounting

## Change

The Unity hero exporter now preserves `TextureKind` for `Texture2D` and `Cubemap` TexEnv values,
collects Cubemap GUIDs in a separate `cubemaps` document section, and records the Cubemap kind in
the material property. The mapper emits an explicit degradation note when `_Unity_SpecCube` carries
a Cubemap GUID. Runtime binding is still deferred to the engine IBL node.

## Verification

- Material mapping tests: 12/12 passed.
- Source audit covers 26/26 imported hero base materials with `_Unity_SpecCube` references. The
  previous exporter cast every TexEnv to `Texture2D`, which silently dropped those references.
- Real D3D12 TaoYuan Play screenshot and stats were captured after the metadata change. The scene
  remains behaviorally unchanged with `drawCalls=178`, `instancedDrawCalls=96`,
  `staticBatchGroups=168`, `dynamicBatchGroups=8`, and `dynamicCollectionCacheBuilds=0`.
- This node closes silent export loss accounting. It does not claim that reflection, fake skin,
  rim light, or hair multi-pass shading is visually reproduced. The engine IBL node still needs a
  valid Cubemap or panorama-to-cubemap path.

Files from the same live run are `e2-cubemap-audit-20261130-result.json` and
`gameview-d3d12.png`.

## V2 IBL fallback real editor acceptance (2026-11-30)

- Backend: Direct3D 12. Project source editor started with `XEngine.Editor.exe --serve`.
- Scene: `Scenes/TaoYuanBattle.scene`, GameView opened before Play, 10 seconds warm-up.
- Runtime probe: `ReflectionProbeManager.UsingAmbientFallback=true`, `PreparedCount=1`.
- Surface: 1920x1080, screenshot captured by the same Play session. The copied file is `gameview-ibl-fallback-d3d12.png`.
- Runtime stats: drawCalls=178, instancedDrawCalls=96, staticBatchGroups=168, staticBatchInstances=674, dynamicBatchGroups=8, dynamicBatchInstances=62, gpuFrameTimeMs=8.697, cpuFrameTimeP95Ms=31.671, sustainedFps=36.136, reflectionProbeCount=1, ambientReflectionFallback=true.
- This closes the engine fallback availability gate. It does not close the Unity material parity gate for the 26 authored Cubemap materials, hair multi-pass transparency, fake skin or rim lighting.
