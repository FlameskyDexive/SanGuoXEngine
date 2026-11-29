# E7 editor Play budget4

- Change: default editor Play retains all 234 kernel enemies but instantiates at most four real enemy presenters. The role showcase environment variable keeps its larger showcase budget.
- Validation: D3D12 GameView with delayed panel reopen, 1280x720 target surface, C# 51/51, Python 108/108, game build succeeded.
- Warm sample: `drawCalls=178`, `instancedDrawCalls=96`, `staticBatchGroups=168`, `staticBatchInstances=674`, `dynamicBatchGroups=8`, `dynamicBatchInstances=62`, `skinnedPaletteRows=30`, `cpuFrameTimeP95Ms=22.8728`, `gpuFrameTimeMs=6.2339`, `sustainedFps=54.78`.
- This node reduces presenter and HUD work while preserving the full simulation. The E7 60 FPS and p95 16.6 ms gates remain open.
- The screenshot confirms the live editor camera still contains Lu Bu and enemy presentation. Scene and material matching remain open in E4/E5.
- Vulkan regression: `drawCalls=178`, `instancedDrawCalls=96`, `staticBatchGroups=168`, `staticBatchInstances=674`, `dynamicBatchGroups=8`, `dynamicBatchInstances=62`, `skinnedPaletteRows=30`, `cpuFrameTimeP95Ms=22.5819`, `gpuFrameTimeMs=22.4139`, `sustainedFps=46.13`. The backend kept the same static/dynamic batch counts and rendered the live GameView frame.
