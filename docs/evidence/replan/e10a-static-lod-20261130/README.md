# E10a 静态 Registry LOD 局部重建验收

## 范围

XEngine `main` 的静态批处理 registry 在 LOD 选择变化时只标记该 LODGroup 的 MeshRenderer，避免每次相机/LOD 切换丢弃整场静态批次。变更文件仅为 `Scene.MarkStaticLodChanged`、`LODGroup`、`StaticBatchRegistry` 以及对应引擎测试。

## 测试与构建

- `dotnet test XEngine.Runtime.Test\XEngine.Runtime.Test.csproj -c Release --nologo --filter "FullyQualifiedName~StaticBatchingTests"`：13 passed，0 failed。
- `dotnet build XEngine.Editor\XEngine.Editor.csproj -c Debug --no-restore --nologo`：0 errors（依赖包漏洞警告保持原样）。

## 真实编辑器证据

- 编辑器：当前构建 `XEngine.Editor 1.1.0.0`，D3D12。
- 场景：`Scenes/TaoYuanBattle.scene`，GameView 先打开后进入 Play；GameView PNG 1280×720，Editor surface 1920×1080。
- 采样脚本：`commands2.json`；原始输出：`result2.json`。
- 截图：`gameview-d3d12.png`，来自同一 Play 会话的 `runtime_screenshot`。
- 首次稳定帧：`staticRegistryFullRebuilds=1`、`staticRegistryPartialRebuilds=0`、`staticBatchGroups=161`、`staticBatchInstances=638`、`renderablesCollected=795`、`renderablesDrawn=225`。
- 强制第 0 个 LOD：累计 `staticRegistryFullRebuilds=1`、`staticRegistryPartialRebuilds=1`。
- 强制第 1 个 LOD并截图：累计 `staticRegistryFullRebuilds=1`、`staticRegistryPartialRebuilds=2`；未发生全量重建。D3D12 GPU 约 6.90 ms，CPU P95 29.49 ms，稳态 FPS 44.17；P7 的 60 FPS 门禁仍保持开放。

## 结论

E10a 的局部失效契约已由单元测试和真实 GameView 同会话统计验证：LOD 变化只增加局部 rebuild，`staticRegistryFullRebuilds` 不增长。编辑器总体性能仍未达到 60 FPS，进入后续 E10b/E10c/P7 节点。
