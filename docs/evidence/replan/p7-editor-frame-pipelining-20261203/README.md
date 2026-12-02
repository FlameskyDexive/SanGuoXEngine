# P7 编辑器帧管线默认策略

日期：2026-12-03  
场景：`TaoYuanBattle.scene`  
后端：D3D12  
GameView：1280×720 RT/PNG，RenderScale=1，面板 auto-fit 0.7626805，Linear

## 根因

`Graphics.ResolveMaxQueuedFrames()` 在编辑器默认返回 0。编辑器主线程因此等待当前提交完成，`presentWaitMs` 直接占用下一帧预算。`FrameDebugger` 仍强制使用 0，命令行 `--frame-pipelining=off` 和环境变量 `XENGINE_FRAME_PIPELINING=off` 仍可关闭管线。

## 对照采样

两个环境变量对照来自同一份源码和同一 D3D12 场景，截图与 `runtime_stats` 保存在 `gameview-pipeline-off.png`、`gameview-pipeline-on.png` 及对应 JSON 中。

| 配置 | presentWaitMs | CPU P50 | CPU P95 | GPU | draw/instanced | sustainedFps |
|---|---:|---:|---:|---:|---:|---:|
| `XENGINE_FRAME_PIPELINING=off` | 0.8443 | 21.6347 | 24.1019 | 8.8999 | 170 / 90 | 23.34 |
| `XENGINE_FRAME_PIPELINING=on` | 0.0001 | 16.7113 | 19.1543 | 8.8666 | 170 / 90 | 28.36 |

## 默认策略复验

修改 `XEngine.Runtime/Graphics/Graphics.cs` 后不设置覆盖变量，编辑器默认进入一帧管线。资产缓存预热后真实 GameView 采样见 `frame-pipeline-default-after-warm.json` 和 `gameview-default-after-warm.png`。

- `presentWaitMs=0.0002`
- `cpuFrameTimeP50Ms=16.6658`
- `cpuFrameTimeP95Ms=18.8805`
- `gpuFrameTimeMs=8.5722`
- `drawCalls=170`、`instancedDrawCalls=90`
- `staticBatchGroups=161`、`staticBatchInstances=638`
- `sustainedFps=28.38`，该值受本次编辑器采样窗口和桌面调度影响，不能作为 P7 60 FPS 门禁通过

## 验证

- `dotnet test XEngine.Runtime.Test/XEngine.Runtime.Test.csproj --no-restore --nologo -v q --filter "FullyQualifiedName~RenderThreadGraphicsDeviceTests"`：23 passed
- `dotnet build XEngine.Runtime/XEngine.Runtime.csproj --no-restore --nologo -v:q`：0 errors
- `dotnet build XEngine.Editor/XEngine.Editor.csproj --no-restore --nologo -v:q`：0 errors

