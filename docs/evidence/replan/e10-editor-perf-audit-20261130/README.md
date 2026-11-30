# E10 编辑器性能瓶颈审计

- 分支：`sub/sanguo-editor-perf`
- 日期：2026-11-30
- 项目：`SanGuoXEngine`
- 目标：在保持 1280×720、RenderScale=1、角色和场景真实内容以及 234 个逻辑敌人的条件下，定位编辑器 Play 的低帧率来源。

## 证据边界

本 worktree 的新一轮 live 采样启动了 D3D12 编辑器并等待脚本编译，但该启动方式没有创建可见 GameView。`runtime_stats` 返回 `cameras=0`、`renderablesCollected=0`，截图返回 `No active GameView panel or render target`。原始命令和结果保留在本目录的 `commands-invalid-live.json` 与 `result-invalid-live.json`，不能用于性能结论。

性能结论来自当前分支已有的真实 GameView 采样。它们同时包含截图、runtime_stats、后端和 1920×1080 editor surface，属于有效历史基线，但不替代后续当前源码的重新采样。

## 当前有效基线

来源 `e7-editor-30s-20261130/result-d3d12.json`，预热 30 秒后的 D3D12 Play：

| 指标 | 数值 |
|---|---:|
| sustained FPS | 40.003 |
| CPU frame P50/P95 | 23.211 / 27.283 ms |
| GPU frame | 9.633 ms |
| Present wait | 8.267 ms |
| render collect | 3.303 ms |
| component collect | 2.695 ms |
| LOD update | 0.518 ms |
| skinned collect/update | 1.803 / 1.700 ms |
| particle collect | 0.240 ms |
| renderables collected/culled/drawn | 777 / 539 / 238 |
| static groups/instances | 168 / 674 |
| dynamic groups/instances | 8 / 62 |
| draw / instanced draw | 178 / 96 |
| logical enemies | 234 |
| visible enemy presenters | 4（默认预算） |

`e9-perf-shove-hud-20261130-stable/result-d3d12.json` 在推挤和 HUD 降频后为 35.107 FPS，CPU P95 30.083 ms，render collect 4.269 ms，component collect 3.364 ms，Present wait 6.434 ms。这个结果说明游戏侧两项优化没有把主要瓶颈关闭。

## 结论

1. 当前主瓶颈在引擎渲染收集和编辑器 Present 调度。777 个 renderer 每帧进入收集，539 个随后被裁剪。静态 registry 已生成 168 组和 674 个实例，但收集阶段仍需遍历大量源 Renderer，说明静态实例组尚未完全替代源对象的每帧提交路径。
2. GPU 不是首要瓶颈。D3D12 GPU 约 9.6 ms，CPU P95 约 27.3 ms，Present wait 约 8.3 ms。继续降低 RenderScale、关闭后处理或删减场景内容会损害清晰度和保真，不能作为解决方案。
3. 角色蒙皮目前约 1.7 ms，skinned palette upload 约 0.014 ms。角色更新不是当前第一优先级，应该保持近景材质和蒙皮质量，把引擎收集、静态批次可见性和 Present 路径放在前面。
4. `SanguoBattleStage.Shove` 的 15 Hz 调度、HUD 30 Hz 更新和动态缓存复用已经落地。e9 结果没有达到 60 FPS，不能把这些节点标记为整体性能通过。

## 下一步实现节点

### E10a 引擎 StaticBatchRegistry 提交短路

- 对已注册且兼容的静态 Renderer，按空间块/AABB 先裁剪组，再直接提交实例 draw。
- 源 Renderer 不再进入通用 component/renderable collect，调试模式保留源 ID 反查。
- `renderablesCollected` 应接近动态 Renderer 与可见静态组的数量，`componentCollectMs` 和 `renderCollectMs` 需独立下降。
- 保持深度、阴影、拾取、Lightmap ST、LOD 和透明排序逐 pass 等价。该节点需要在 XEngine `main` 完成，不能在子模块分支伪造统计。

### E10b 静态空间块和 LOD 缓存

- 缓存空间块的可见组和 LOD 选择，只有相机、Transform、LOD 参数或资源版本变化时失效。
- 单个静态物件移动只产生局部 rebuild，其他块保持缓存命中。
- Frame Debugger 记录源 Renderer ID、组、实例数和剔除原因。

### E10c 编辑器 Present/Surface 采样

- 在可见 GameView 真实采样中同时记录 surface、RT、Present wait 和 scheduler 状态。
- 复测 1280×720 HD、RenderScale=1、D3D12/Vulkan。不能使用隐藏启动或零 camera 结果关闭门禁。

### E10d 游戏侧持续零分配验证

- 保留现有 `SANGUO_PERF_PROBE`，对 600 帧分别记录 simulation 与 LateUpdate allocation/Gen0。
- 只有在当前源码可见 GameView 采样完成后，才能把游戏侧优化与引擎侧收集优化拆开比较。

## 复测门禁

- 预热 300 帧，采集 600 帧，重复 3 次。
- 必须保存截图、原始 stats、后端、surface/RT、RenderScale、机位和缓存状态。
- 目标为 CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms、稳态 FPS ≥ 60。未达标时保持节点开放，不降低分辨率或隐藏逻辑对象。

## 资产静态标记审计

对当前 `Assets/Scenes/TaoYuanBattle.scene` 的 Echo 源文本统计得到 `Static=1B` 2374 个、`Static=0B` 1675 个。这个统计包含 LOD 根节点和子节点，不能直接当作 Renderer 数量。它证明场景并非所有节点都被标为静态，因此 E10b 需要先按组件类型、LOD 层级和动态语义生成静态标记审计表，再决定哪些场景物件可安全转入静态 registry。不能把所有 `Static=0B` 节点无条件改成静态。
