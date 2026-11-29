# P7 shove and HUD cadence optimization

- Branch: `sub/sanguo-editor-perf`
- Code changes:
  - `SanguoBattleStage.Shove` rejects non-overlapping pairs with squared distance before taking a square root.
  - `SanguoBattleDriver` updates the existing Hudmesh entries at 30 Hz, matching `HudManager.RenderFrameInterval=2`, while the 60 Hz battle simulation remains unchanged.
- Tests: `py -3 -m pytest Tools -q` passed 119. `dotnet test SanGuoXEngine.Tests.csproj --nologo -v q` passed 52.

## Live evidence status

The attempted D3D12 run is **invalid and does not close this node**. The worktree was still importing the RPG VFX package and TaoYuan scenes during Play startup. `runtime_stats` reported zero cameras and zero renderables, and `runtime_screenshot` returned `No active GameView panel or render target`. The raw result is retained only as a reproduction log. The editor process was terminated after the attempt so it cannot block the integration worktree.

A valid 600-frame GameView sample must be captured after the stable integration project has finished its import window. The 60 FPS gate remains open.

## Integration rerun

The first branch worktree sample is invalid because its GameView had no active render target during the import storm. A current integration rerun after the code was cherry-picked produced a real 1280×720 D3D12 GameView and stats. The sample recorded 167 draw calls, 88 instanced draws, 6.64 ms GPU, 37.73 sustained FPS and CPU P95 80.55 ms. The 60 FPS gate remains open. Asset import and skinned presentation spikes are still visible in the recent-frame list, so this result is a diagnosis and regression record, not a pass claim.
