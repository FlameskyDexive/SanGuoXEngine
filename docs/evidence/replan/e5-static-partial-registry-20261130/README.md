# V5 static registry partial rebuild

## Scope

Static MeshRenderers continue to enter a scene-owned runtime registry from GameObject.IsStatic. A static transform mutation marks only the affected renderer dirty. The registry removes that renderer from its old spatial/material group, re-forms affected groups, and keeps unrelated groups intact. Multi-instance batches carry source GameObject identifiers in the Frame Debugger annotation summary.

## Verification

- Engine tests: `dotnet test XEngine.Runtime.Test/XEngine.Runtime.Test.csproj -c Release --no-restore --filter FullyQualifiedName~StaticBatchingTests` = 12 passed.
- Editor build: `dotnet build XEngine.Editor/XEngine.Editor.csproj -c Debug --no-restore` = 0 errors.
- Live editor: D3D12, TaoYuanBattle, GameView opened before Play, 8 seconds warm-up.
- Baseline stats: 178 draw calls, 96 instanced draws, 168 static groups, 674 static instances, 1 full registry rebuild total, 0 partial rebuilds in the baseline sample.
- Mutation: `i_zx_menbu01 (3)` moved by 0.25 m while Play was running. The same Play session captured `gameview-d3d12.png` and `result-d3d12.json`.
- Mutation stats: 178 draw calls, 96 instanced draws, 168 static groups, 674 static instances, `staticRegistryFullRebuilds=1`, `staticRegistryPartialRebuilds=1`, `staticInstanceUploadBytes=122112`, CPU P95 44.564 ms, GPU 8.433 ms, sustained FPS 40.072.
- The batch evidence is paired with `commands-d3d12.json`. `debug-result-v3.json` records the private registry probe used to confirm the scene and registry versions remained aligned after mutation.

This closes the first real editor partial-rebuild gate. The broader 60 FPS editor gate and full Frame Debugger UI source list remain open.
