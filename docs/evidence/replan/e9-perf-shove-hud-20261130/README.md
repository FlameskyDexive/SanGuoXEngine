# P7 shove and HUD cadence optimization

- Branch: `sub/sanguo-editor-perf`
- Code changes:
  - `SanguoBattleStage.Shove` rejects non-overlapping pairs with squared distance before taking a square root.
  - `SanguoBattleDriver` updates the existing Hudmesh entries at 30 Hz, matching `HudManager.RenderFrameInterval=2`, while the 60 Hz battle simulation remains unchanged.
- Tests: `py -3 -m pytest Tools -q` passed 119. `dotnet test SanGuoXEngine.Tests.csproj --nologo -v q` passed 52.

## Live evidence status

The attempted D3D12 run is **invalid and does not close this node**. The worktree was still importing the RPG VFX package and TaoYuan scenes during Play startup. `runtime_stats` reported zero cameras and zero renderables, and `runtime_screenshot` returned `No active GameView panel or render target`. The raw result is retained only as a reproduction log. The editor process was terminated after the attempt so it cannot block the integration worktree.

A valid 600-frame GameView sample must be captured after the stable integration project has finished its import window. The 60 FPS gate remains open.
