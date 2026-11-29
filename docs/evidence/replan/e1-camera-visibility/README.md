# E1 camera and actor visibility

- Build: `SanGuoXEngine.Game.csproj` succeeded. The build emitted the repository's existing nullable warnings and no errors.
- Tests: C# `51/51`, Python `108/108`.
- Runtime: D3D12 editor Play, `TaoYuanBattle`, GameView open, same command file in this directory.
- The driver derives a render-only presentation frame from the authored `Scene Camera`. Kernel coordinates remain unchanged for AI, movement, targeting and hit distances. Presenters map kernel deltas into the bridge view, while the Battle Camera follows the mapped leader and keeps the corrected screen roll.
- The editor Battle Camera uses a 100 m far plane for this local encounter fixture. The player path remains at 4000 m until a package-specific camera is authored.
- Screenshot acceptance: `gameview-clean-d3d12.png` shows the four hero presenters, Lu Bu and the first enemy views in one live editor frame. `capture-scene-frame-d3d12.png` is the same camera captured through `SanguoCaptureStudio` before the final clean run.
- Clean warm sample from `clean-result.json`: `drawCalls=183`, `instancedDrawCalls=98`, `staticBatchGroups=171`, `staticBatchInstances=686`, `dynamicBatchGroups=7`, `dynamicBatchInstances=59`, `cpuFrameTimeP95Ms=27.78`, `gpuFrameTimeMs=6.98`, `sustainedFps=43.45`.
- This sample is a visibility-node result and does not pass the E7 performance gate. The baseline before the presentation frame was `drawCalls=130`, `cpuFrameTimeP95Ms=25.72`, `sustainedFps=48.44`; E2/E3 must recover the remaining collection cost while keeping the actors visible.
- Known visual gaps remain open for E3/E5. The bridge import still contains a large rock occluder, actors float above the authored ground in this fixture, and the scene/character material match is not yet accepted.
- Default editor Play now uses the same close presentation fixture as the role showcase. The D3D12 rerun used a delayed GameView reopen to avoid the startup race, and `gameview-default-near-d3d12.png` shows all four heroes, Lu Bu and the first enemy views in the live editor frame.
- Fresh warm sample from `default-near-result.json`: `drawCalls=170`, `instancedDrawCalls=90`, `staticBatchGroups=141`, `staticBatchInstances=582`, `dynamicBatchGroups=8`, `dynamicBatchInstances=62`, `cpuFrameTimeP95Ms=22.4681`, `gpuFrameTimeMs=6.3988`, `sustainedFps=55.42`. This is below the E7 60 FPS gate and remains a tuning target.
