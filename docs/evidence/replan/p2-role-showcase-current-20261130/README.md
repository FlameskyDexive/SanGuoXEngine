# P2 角色展示当前源码复验

- 日期：2026-11-30
- 环境：`SANGUO_ROLE_SHOWCASE=1`，D3D12，真实 Editor Play / GameView，HD 1280×720
- 运行时：`ambientReflectionFallback=false`，角色使用实际天空 Cubemap，`skinnedPaletteRows=46`。

当前展示模式将镜头 FOV 收到 38°，保留 20 个敌人展示体。截图中吕布和黄巾兵角色轮廓、头发、武器和服装纹理可辨认，角色没有回到绑定姿态或低分辨率 RT。角色材质的 Unity/XEngine 同帧颜色、头发多遍透明和边缘光仍需继续收敛。

统计：`drawCalls=167`、`instancedDrawCalls=78`、`gpuFrameTimeMs=7.01`、`cpuFrameTimeP95Ms=24.63 ms`、`presentWaitMs=7.05 ms`。

证据：`commands-d3d12.json`、`result-d3d12.json`、`gameview-d3d12.png`。