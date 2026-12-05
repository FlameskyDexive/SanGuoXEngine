# P2 角色近景机位方向验收

父节点 `672515e` 的默认战斗机位方向正确。角色 close/mid 使用 `LookAt(target, UnitY)` 后又应用 180° 滚转，D3D12 真实 GameView 和桌面都能复现角色及场景倒置。删除角色检查机位的额外滚转，保持战斗默认构图、目标、FOV 和角色距离。同步修正过期的近景探针字段。角色相机向上的世界 Y 分量、蒙皮加载数和渲染统计分开采集。

| 机位 | 后端 | 关羽距离 | Camera Up.Y | 蒙皮网格 | PNG |
| --- | --- | ---: | ---: | ---: | --- |
| close | D3D12 | 5.70 m | 0.99645 | 5/5 | [近景](close-d3d12.png) |
| mid | D3D12 | 11.21 m | 0.99477 | 5/5 | [中景](mid-d3d12.png) |
| mid | Vulkan | 11.21 m | 0.99477 | 5/5 | [中景回归](mid-vulkan.png) |

[修复前](close-before.png)采自同一工程的近景角色机位，姿态时间不同。三个修复后样本均来自编辑器 Play 的 GameView，RT 和 PNG 1280×720，RenderScale 1，预览 1.0x Nearest。Python 130 项与 C# 53 项通过。原始 MCP 回执包含相机、截图和帧计数。Vulkan 样本里的 HUD 行序、两种后端的提示文字与桃园材质差异仍需继续对齐。

D3D12 第一次 mid 启动重复打开已经恢复的 `TaoYuanBattle` 时，`Mesh.Upload → Graphics.Submit` 抛出 `CommandBuffer has already been submitted (it's in the pool).`。复跑使用当前已加载场景，保持默认渲染设置并完成取证。此异常归入 P7 编辑器稳定性复现。
