# P4 桃园场景方向与碰撞体渲染修复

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

同一场景复验还发现 65 个 Unity 原场景中的 `Cube` 仅承担碰撞用途，Unity 的
`MeshRenderer.m_Enabled=0`，而移植场景把这些 Renderer 全部打开。它们使用内置 Cube
网格和岩体材质，造成大块黑色或岩石纹理矩形。`TaoYuan.scene` 与
`TaoYuanBattle.scene` 现在保留 Cube GameObject 和碰撞组件，只关闭对应 MeshRenderer，
与 Unity 的 authored 状态一致。修复后的 [fixed-close.png](fixed-close.png) 已重新显示桥、
道路、树、岩体和角色，黑色矩形消失。

当前仍开放 GameView auto-fit 软化、光照图方向图/ShadowMask、LOD2 和其他材质差异。
这些问题继续归入后续清晰度、材质和几何保真节点。上下方向、 authored camera 镜像以及
误开启碰撞体 Renderer 已关闭。
