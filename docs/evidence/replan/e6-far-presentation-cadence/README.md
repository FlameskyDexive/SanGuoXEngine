# E6 far-enemy presentation cadence

Far enemy presenters now apply their render pose at the same cadence as their animation LOD
interval. The fixed-step battle kernel and all 234 logical enemies continue to update every tick.
Near heroes and enemies keep a one-frame presentation cadence. The default far-enemy tier uses two
frames, reducing render-side pose and state checks without changing gameplay positions or hit
queries.

## Verification

- `py -3 -m pytest Tools -q` — **109 passed** on the source branch.
- The new cadence regression is in `SanguoBattleKernelTests` and is compiled by the editor test
  assembly during the normal project import.
- Existing E10c D3D12 and Vulkan GameView captures remain visual references because this node only
  changes far-enemy presentation cadence.
- A fresh active GameView runtime-stats sample is required after this commit before claiming the
  overall 60 FPS gate.
