# P6/P9 Vulkan GameView 回归（2026-12-03）

本节点重新执行了真实 XEngine Editor Vulkan Play。主结果保存在 `result-vulkan-mainproject.json`，命令为 `commands-vulkan.json`，截图为 `gameview-vulkan.png`。采样使用桃园战斗场景，GameView RenderTarget 为 1280×720。

Vulkan 已成功创建 GameView RenderTarget，并返回真实渲染统计：`backendName=Vulkan (Intel(R) Arc(TM) 140T GPU (32GB))`、`drawCalls=170`、`instancedDrawCalls=90`、`triangles=272698`、`renderablesCollected=784`、`gameViewHasRenderTarget=true`。Frame Debugger 在同一次会话中返回 `leafEventCount=178`、`drawCount=170`，包含 StaticBatch 源 Renderer ID 和 `DrawInstanced` 事件。截图可见桥、房屋、岩体、树木、角色和小兵。

该结果关闭了 Vulkan GameView 初始化阻塞和 Frame Debugger 空事件诊断缺口。当前 Vulkan 性能样本为 sustained FPS 41.05、CPU P95 59.98 ms、GPU 19.46 ms，不能关闭 P7 性能门禁。日志仍有包 `.meta` 警告与 `GraphicsSettings` 管线缺失警告，需要在 P9 做更完整的启动/资源回归。

`result-vulkan.json` 保留了同日较早的失败尝试，主结果作为本节点验收依据。
