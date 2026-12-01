# P4 桃园场景上下方向修复

场景上下倒置由两个独立问题叠加造成。移植侧 `PreparePresentationFrame` 在已经与 Unity 同向的
authored `Scene Camera` 上额外绕 forward 旋转 180°，造成场景构图镜像。引擎侧
`RenderTargetPreview` 对 D3D12/Vulkan 的 raw RT 行序判断反向，导致 GameView 读回再次翻转。

本节点采用移植侧相机姿态修正提交 `a1a3f21`，并依赖 XEngine `main` 的
`0beff18a0` 预览行序修正。当前 D3D12 Editor Play 的 [fixed-close.png](fixed-close.png)
已经显示正向桃园道路、桥墙、岩体、树木和角色。原始同帧统计保存在
[fixed-close.json](fixed-close.json)，RT 为 1280×720，`ambientReflectionFallback=false`。

验证结果如下。

- `dotnet test SanGuoXEngine.Tests.csproj --no-restore --nologo -v q` 53/53。
- `py -3 -m pytest Tools -q` 125 passed。
- `dotnet test XEngine.Editor.Test/XEngine.Editor.Test.csproj --no-build --no-restore --nologo -v q --filter "FullyQualifiedName~RenderTargetPreviewOrientationTests"` 3/3。
- XEngine Editor Debug 构建 0 errors。

当前画面仍有岩体黑色缺失面和部分遮挡，归入后续材质/几何保真节点。上下方向和 authored camera 镜像问题已关闭。
