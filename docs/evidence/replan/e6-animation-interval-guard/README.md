# E6 animation interval write guard

This node avoids assigning `Animator.UpdateFrameInterval` on every `LateUpdate` when the
distance tier has not changed. The battle driver still evaluates the tier for every presenter,
but the animator property is written only when its normalized value changes. This prevents a
stable far-enemy tier from invalidating animation state each frame.

## Verification

- `py -3 -m pytest Tools -q` — **109 passed**.
- The generated editor assemblies compile the modified `SanGuoBattleDriver.cs` successfully in
  the existing `SanGuoXEngine.Game` compilation path.
- The existing E6 presenter-transform GameView capture remains the visual reference because this
  change only removes redundant state writes and does not alter pose, material, camera, or render
  output. It is [gameview-d3d12.png](../e6-presenter-transform-guard/gameview-d3d12.png).
- The prior real D3D12 Play sample reported `drawCalls=178`, `instancedDrawCalls=96`,
  `staticBatchGroups=168`, `staticBatchInstances=674`, `dynamicCollectionCacheBuilds=0`, and
  `dynamicCollectionCacheHits=180`. The full 60 FPS gate remains open.

## Live capture note

The fresh D3D12 command run compiled the changed game assembly and entered Play, but the spawned
editor had no active visible GameView render target. Its `runtime_screenshot` therefore returned
`No active GameView panel or render target`. This node is not evidence that the overall 60 FPS gate
passed. A native editor session with an active GameView is still required for the final screenshot
gate.
