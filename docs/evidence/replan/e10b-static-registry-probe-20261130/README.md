# E10b 静态注册空结果缓存与可见 GameView 复验（2026-11-30）

## 目的

修复异步 Mesh/Material 尚未解析时，静态 MeshRenderer 每帧重复构建空结果的问题。缓存现在同时记录 Mesh 资源身份和材质可用性签名；资源从未解析到已解析只触发一次重建。

## 代码与测试

- 引擎：`XEngine.Runtime/Components/MeshRenderer.cs`
- 回归测试：`XEngine.Runtime.Test/Rendering/StaticBatchingTests.cs`
- `dotnet test XEngine.Runtime.Test/XEngine.Runtime.Test.csproj -c Release --no-restore --filter FullyQualifiedName~StaticBatchingTests`
- 结果：14/14 通过
- 编辑器 Debug build：0 error（仓库既有 analyzer/依赖告警仍存在）

## 真实编辑器证据

- 后端：Direct3D 12
- 场景：`Assets/Scenes/TaoYuanBattle.scene`
- 可见 GameView：HD 1280×720，RenderScale=1；截图由同一次 Play 会话保存
- 资源探针：`regComplete=True staticMeshRenderers=2167 meshLoaded=1831 batched=1707`
- PNG：[`gameview-visible-d3d12.png`](gameview-visible-d3d12.png)，1280×720
- 原始结果：[`result-visible-d3d12.json`](result-visible-d3d12.json)

## 运行时统计（同一次采样）

- staticBatchGroups=161，staticBatchInstances=638
- dynamicBatchGroups=7，dynamicBatchInstances=57，instancedDrawCalls=91
- staticRegistryFullRebuilds=1，staticRegistryPartialRebuilds=0
- staticInstanceUploadBytes=129216
- renderablesCollected=795，culled=570，drawn=225
- CPU frame P50=22.90 ms，P95=25.38 ms；GPU=9.60 ms；present wait=7.82 ms；sustained FPS=27.62
- ambientReflectionFallback=false

## 验收结论

E10b 的缓存行为、资源注册完整性和真实 GameView 门禁通过；全局编辑器高帧率门禁仍未通过（CPU P95 > 16.6 ms，稳态 FPS < 60）。截图显示岩体几何/材质仍有明显失真，不能将 E10b 误报为 P2/P4 视觉对齐完成。下一步继续处理 Mesh 子资产身份、GameView 显示采样和场景/角色保真。
