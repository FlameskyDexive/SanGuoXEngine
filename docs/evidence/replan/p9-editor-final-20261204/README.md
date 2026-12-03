# P9 三后端编辑器终验首轮（2026-12-04）

本目录保存 OpenGL 启动烟测。真实 XEngine Editor 使用 OpenGL 4.1 打开 `TaoYuanBattle.scene`、进入 Play、采集 runtime_stats 和 1280×720 GameView 截图后退出，原始命令与结果见 `commands-opengl.json` 和 `result-opengl.json`，截图见 `gameview-opengl.png`。

OpenGL 结果为 170 draw calls、90 instanced draws、272698 triangles、75.00 FPS sustained、GPU 1.85 ms、CPU P95 17.90 ms。GameView RenderTarget 为 1280×720，静态批次 161 组/638 实例，动态批次 6 组/50 实例，说明编辑器启动和合批路径可用。

P9 仍在进行中。D3D12、Vulkan、OpenGL 已各有真实画面证据，Vulkan 和 P7 CPU/GPU 性能门禁、长时间 Play、资源卸载、重复进入/退出 Play 和完整 Unity 同帧画质仍需继续验证。
