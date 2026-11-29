# E4.3 HDR/EXR 浮点光照图导入验收

- 引擎节点：`443a85ed3`（XEngine `main`）
- 子模块分支：`sub/sanguo-demo-rebuild`
- 场景：`TaoYuanBattle.scene`
- 后端：D3D12
- GameView：原生 `surfaceWidth=1920`、`surfaceHeight=1080`，编辑器显示区域 1091×549

## 导入格式对照

| 探针 | 光照图 0 | 光照图 1 |
|---|---|---|
| 修复前，`hdr-format-probe.json` | `Color4b` | `Color4b` |
| 修复后，`hdr-format-probe-after.json` | `Float4` | `Float4` |

两张光照图的 `sRGB=false` 保持不变。普通 PNG/JPG 仍走 `Color4b` 路径。修复同时把 Magick.NET Q16-HDRI 的 quantum 读取改为 `GetArea`，避免把 16 位 quantum 指针误解释成 float。

## 真实 GameView 结果

`gameview-d3d12-float4.png` 和 `runtime-result.json` 来自同一次 Play。该帧记录 `drawCalls=165`、`instancedDrawCalls=89`、`staticBatchGroups=139`、`staticBatchInstances=582`、`cpuFrameTimeP95=21.0528 ms`、`gpuFrameTime=6.8862 ms`、`sustainedFps=55.97`。

这只证明 HDR/EXR 已经走 Float4 并能在真实编辑器内渲染。Tonemap/Blit/sRGB/FlipY 和最终曝光仍由后续引擎节点继续对照，不能用本节点截图宣称桃园最终保真已通过。
