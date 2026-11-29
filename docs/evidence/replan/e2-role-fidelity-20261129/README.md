# E2 角色清晰度与材质保真复验

本节点复用 Unity `Export/unity-refs/heroes/shots.json` 的五角色、512×768、中性光照台机位，使用当前源码启动 D3D12 编辑器并调用 `SanguoCaptureStudio.CaptureHeroes`。角色资源、贴图绑定、mip/过滤和蒙皮数据沿用 M1 已验证结果，重新确认当前引擎输出没有被 E3b 的后处理行序改坏。

## 验收结果

- 五个角色全部成功捕获。Unity 参考图在 `unity/`，XEngine 当前图在 `xengine/`。
- 当前源码编辑器脚本编译通过，D3D12 离屏捕获真实运行通过，D3D12 读回行序已在捕获路径单独修正。
- `pixel-metrics.json` 记录同尺寸逐像素 MAE/RMSE。当前 XEngine 画面整体亮度比 Unity 参考低约 3%–15%，主要差异集中在金属反射、皮肤边缘光和头发多遍透明叠加。
- 模型节点、蒙皮矩阵、贴图尺寸和材质槽没有发现新的错误。角色近景的材质模型差异保留到后续 IBL/角色专用 shader 节点处理，不能用缩放截图掩盖。

## 运行记录

- 命令：[commands-d3d12.json](commands-d3d12.json)
- 原始结果：[runtime-capture-d3d12-final2.json](runtime-capture-d3d12-final2.json)
- 对比指标：[pixel-metrics.json](pixel-metrics.json)

当前 E2 关闭了行序回归和资源错误。金属件 IBL、角色专用边缘光/假皮肤、头发三遍透明叠加仍是材质保真差异，需在后续角色材质节点继续收口。
