# E4.1 天空 HDR 曝光与低成本显示变换

日期：2026-11-29  
后端：D3D12  1280×720 GameView（编辑器 Play）  
入口：`TaoYuanBattle.scene` → Battle Camera

## 实现

- `SkyPanorama.shader` 增加 `_Tint` 和 `_Exposure` 材质属性。
- 天空采样先按 `2^Exposure` 缩放，再做逐通道 Reinhard 映射，编辑器默认后处理关闭时仍保留 HDR 全景的层次。
- `SanguoSceneBuilder.WriteSkyMaterial` 固定写入 `_Tint=white`、`_Exposure=-1.25`，避免运行时每帧调整和额外后处理 pass。

## 验收证据

- [GameView 截图](gameview-d3d12.png)
- [CaptureSceneFrame 截图](capture-scene-frame-d3d12.png)
- [原始 mcp 结果](runtime-result.json)

同机位基线截图的平均 RGB 约为 `[208,197,194]`，本节点约为 `[145,139,137]`。天空高光由大片裁白恢复为可见的云层和黄昏渐变，D3D12 批次统计保持不变。

本节点的实际 `runtime_stats`：`drawCalls=178`、`instancedDrawCalls=96`、`staticBatchGroups=168`、`staticBatchInstances=674`、`dynamicBatchGroups=8`、`dynamicBatchInstances=62`、`gpuFrameTimeMs=6.46`。`cpuFrameTimeP95Ms` 受一次 613 ms 编辑器尖峰污染，因此不用于 E7 性能门禁结论。

## 未关闭的场景差异

岩体遮挡、静态物件材质白化、方向光照图/阴影遮罩和完整后处理仍属于 E4 后续节点。
