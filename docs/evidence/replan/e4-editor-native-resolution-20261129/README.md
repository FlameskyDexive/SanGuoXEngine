# E4 编辑器原生分辨率与截图清晰度

日期：2026-11-29  
后端：D3D12  真实 Editor Play/GameView

## 根因

Battle Camera 在编辑器路径固定 RenderScale=0.67。当前编辑器 Dock 为 1920×1080，场景先以约 1286×723 的内部分辨率渲染，再由 GameView 以线性采样放大。CaptureSceneFrame 也会继承这个相机缩放，导致场景和 SkinnedMeshRenderer 角色一起变软。

贴图和 LOD 审计没有发现第二个低分辨率来源。英雄 prefab 没有 LODGroup，角色主贴图的 512×512 源尺寸与导入上限一致，mipmap/bilinear 是正常材质采样。

## 修复

- 编辑器 Battle Camera RenderScale 默认改为 1.0，保持 player path 的 1.0。
- CaptureSceneFrame 临时保存并设置 RenderScale=1.0，完成后恢复原值，诊断捕获不再继承编辑器预览缩放。

## 真实对照

- [RenderScale 0.67](gameview-render-scale-067.png)
- [RenderScale 1.0](gameview-render-scale-1.png)
- [原始 runtime 结果](runtime-result.json)

同机位角色区域灰度梯度 mean 从 3.42 提升到 4.91，p95 从 16 提升到 22。另一组独立 crop 测量得到 mean 6.84→10.42，约提升 52%。视觉上角色轮廓、武器边缘和岩石纹理明显清晰。

RenderScale=1.0 的 warm 样本保持 `drawCalls=178`、`instancedDrawCalls=96`、`staticBatchGroups=168`、`staticBatchInstances=674`、`dynamicBatchGroups=8`、`dynamicBatchInstances=62`，GPU frame 约 6.20 ms。该次样本 CPU P95 35.61 ms，包含编辑器运行尖峰，不能作为 E7 通过结论。

## 后续

原生分辨率修复解决了编辑器双重缩放造成的基础模糊。场景白化、岩体构图和材质保真仍按 v6 的 E4.2–E4.4 继续处理，不能由本节点替代。
