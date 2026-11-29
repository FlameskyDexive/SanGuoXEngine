# P1 GameView 原生 HD 输出复验

- 日期：2026-11-30
- 源码：XEngine `main` GameView 默认 HD 提交 `6b1212cd8`，子模块 `sub/sanguo-demo-rebuild` 计划提交 `4c87f02`
- 场景：`Scenes/TaoYuanBattle.scene`
- 采样：真实 XEngine Editor Play / GameView，D3D12 与 Vulkan 各一次

## 结果

| 后端 | `_resolutionIndex` | GameView PNG | sustained FPS | CPU P95 | GPU | Present wait | 角色 IBL fallback |
|---|---:|---:|---:|---:|---:|---:|---|
| D3D12 | 9（HD 1280×720） | 1280×720 | 30.81 | 26.52 ms | 9.43 ms | 6.79 ms | false |
| Vulkan | 9（HD 1280×720） | 1280×720 | 26.05 | 30.64 ms | 33.53 ms | 11.11 ms | false |

两次采样都返回 `active=True index=9`，截图与 `runtime_stats` 来自同一份 commands 流。宿主 surface 仍报告 1920×1080，这是宿主窗口尺寸，不是 GameView RT 尺寸。

## 证据

- `commands-d3d12-verified.json` / `result-d3d12-verified.json` / `gameview-d3d12-verified.png`
- `commands-vulkan-verified.json` / `result-vulkan-verified.json` / `gameview-vulkan-verified.png`
- `commands-resolution-check.json` / `result-resolution-check.json` 保留首次 index 复核

## 门禁状态

P1 的默认 Free Aspect 低分辨率输出问题已关闭。D3D12 和 Vulkan 的截图尺寸正确，`RenderScale=1.0` 路径生效。P7 的 60 FPS 性能门禁仍开放，Vulkan GPU 33.53 ms 需要单独继续优化。材质同帧像素保真属于 P2/P3，不能由本节点关闭。