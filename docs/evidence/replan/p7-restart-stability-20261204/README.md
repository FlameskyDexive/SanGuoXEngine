# P7 重复重开稳定性采样（2026-12-04）

本节点在当前整合分支使用真实 XEngine Editor D3D12 Play 连续执行三次 `RestartBattle`，命令和原始输出分别保存在 `commands-d3d12.json` 与 `result-d3d12.json`，最终 GameView 截图为 `gameview-d3d12.png`。

四次有效运行时采样都保持 GameView RenderTarget 1280×720。首次稳定采样为 59.80 FPS、CPU P95 17.94 ms、GPU 5.00 ms。第一次重开后为 60.64 FPS、CPU P95 19.01 ms、GPU 7.13 ms。第二次重开后为 59.48 FPS、CPU P95 19.34 ms、GPU 7.24 ms。第三次重开后为 60.44 FPS、CPU P95 19.24 ms、GPU 6.94 ms。

managed memory 从 816 MB 增长到 873 MB，随后稳定在约 880 MB，private memory 从 2.13 GB 增长到 2.70 GB。每次重开都会增加一次静态注册表全量重建，未出现持续的 dynamicCollectionCacheBuilds，GameView、角色和批次仍然有效。

该节点关闭了三次连续重开仍能恢复画面的稳定性证据。P7 CPU P95 16.6 ms 门禁仍开放，内存增长还需要更长时间和重复进入/退出 Play 的回归。
