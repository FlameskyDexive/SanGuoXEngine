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
