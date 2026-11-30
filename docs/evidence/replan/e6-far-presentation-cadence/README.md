# E6 far-enemy presentation cadence

Far enemy presenters now apply their render pose at the same cadence as their animation LOD
interval. The fixed-step battle kernel and all 234 logical enemies continue to update every tick.
Near heroes and enemies keep a one-frame presentation cadence. The default far-enemy tier uses two
frames, reducing render-side pose and state checks without changing gameplay positions or hit
queries.

## Verification

- `py -3 -m pytest Tools -q` — **109 passed**.
- The live editor compiled `SanGuoXEngine.Game` and `SanGuoXEngine.Tests` successfully after the
  change. The new cadence regression is in `SanguoBattleKernelTests`.
- Existing D3D12 and Vulkan editor captures remain the visual references because this node changes
  only far-enemy presentation cadence. The default editor budget evidence is in
  `../e7-editor-budget4/`.
- The overall 60 FPS gate remains open. A fresh active GameView screenshot and runtime stats must
  be captured after this commit before the parent branch is accepted.
