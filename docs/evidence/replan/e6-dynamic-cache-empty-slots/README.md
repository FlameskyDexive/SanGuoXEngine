# E6-A dynamic cache empty-slot regression

## Scope

Dynamic `MeshRenderer` instances with a valid mesh and zero material slots used to rebuild an
empty proxy cache every frame because `_dynamicCacheComplete` required one cached renderable per
mesh submesh. The cache now treats a stable empty material list as complete. The material-count
signature still invalidates the cache when a material is added later.

## Evidence

- Focused engine tests: `StaticBatchingTests` 12/12 passed in Release.
- Real D3D12 editor Play: `dynamicCollectionCacheBuilds=0`, `dynamicCollectionCacheHits=180` in
  the current TaoYuan scene sample. The frame remained behaviorally equivalent with
  `drawCalls=178`, `instancedDrawCalls=96`, `staticBatchGroups=168`, `staticBatchInstances=674`.
- Screenshot and raw stats came from the same Play session:
  `gameview-20261129-163350879.png` and `e6-dynamic-cache-empty-slots-result.json`.

The broader E6 60 FPS gate remains open. This node closes only the repeated empty-cache rebuild
regression and does not claim the full editor performance budget.
