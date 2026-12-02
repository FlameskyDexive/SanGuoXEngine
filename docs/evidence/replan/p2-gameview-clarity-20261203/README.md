# P2 GameView clarity audit — 2026-12-03

本节点复验当前 `submodule 400e5b5` 工程源码在真实 XEngine Editor D3D12 Play 中的 GameView 显示链。三组结果都来自 `Tools/xengine_live/mcp_live.py` 启动的桌面 Editor；进入 Play 前等待脚本编译完成，进入 Play 后等待 90 秒让场景资产和 StaticBatchRegistry 稳定。截图与对应 `runtime_stats` 在同一条 commands 流中采集。

## 结果

| 模式 | GameView 面板 | RT / RenderScale | 面板过滤 | 结论 |
| --- | --- | --- | --- | --- |
| auto-fit | zoom/effective `0.7626805`，display rect `976.23096×549.12994` | `1280×720`, camera `RenderScale=1` | `Linear/Linear` | RT 本身仍为原生 1280×720；面板二次缩小造成可见画面软化 |
| native 1.0x | zoom/effective `1`，display rect `1280×720` | `1280×720`, camera `RenderScale=1` | `Nearest/Nearest` | 面板 1:1 显示，清晰度链通过 |
| integer Point 2x | zoom/effective `2`，display rect `2560×1440` | `1280×720`, camera `RenderScale=1` | `Nearest/Nearest` | 整数放大保持像素边界；可见内容按面板裁剪 |

`runtime_stats` 在三次有效采样中均返回 `gameViewHasRenderTarget=true`、`gameViewRenderTargetWidth=1280`、`gameViewRenderTargetHeight=720`。D3D12 统计也证明这不是低分辨率 RT：有效帧约 `170 drawCalls / 90 instancedDrawCalls / 272,698 triangles`，`ambientReflectionFallback=false`。相机一直报告 `RenderScale=1`、`1920×1080` authored pixel rect；清晰度差异来自 GameView 面板缩放和过滤器。

原始证据：

- auto-fit：[`commands-native-1x-long.json`](commands-native-1x-long.json)、[`result-native-1x-long.json`](result-native-1x-long.json)、[`auto-fit-valid.png`](auto-fit-valid.png)
- native 1.0x：[`commands-native-1x-retry.json`](commands-native-1x-retry.json)、[`result-native-1x-retry.json`](result-native-1x-retry.json)、[`native-1x-valid.png`](native-1x-valid.png)
- integer Point 2x：[`commands-point-2x-retry.json`](commands-point-2x-retry.json)、[`result-point-2x-retry.json`](result-point-2x-retry.json)、[`integer-point-2x-valid.png`](integer-point-2x-valid.png)

所有有效 PNG 均为 `1280×720` 原始 GameView RT 回读。PNG 是 RT 像素证据，不能单独代表面板缩放后的视觉锐度；面板尺寸、zoom、effective scale 和过滤器以 diagnostics/runtime_stats 为准。

## 验证命令

```powershell
py -3 Tools/xengine_live/mcp_live.py --graphics d3d12 --cmds docs/evidence/replan/p2-gameview-clarity-20261203/commands-native-1x-long.json --out docs/evidence/replan/p2-gameview-clarity-20261203/result-native-1x-long.json
py -3 Tools/xengine_live/mcp_live.py --graphics d3d12 --cmds docs/evidence/replan/p2-gameview-clarity-20261203/commands-native-1x-retry.json --out docs/evidence/replan/p2-gameview-clarity-20261203/result-native-1x-retry.json
py -3 Tools/xengine_live/mcp_live.py --graphics d3d12 --cmds docs/evidence/replan/p2-gameview-clarity-20261203/commands-point-2x-retry.json --out docs/evidence/replan/p2-gameview-clarity-20261203/result-point-2x-retry.json
```

三次有效命令均以退出码 `0` 完成；`waitCompile` 为 `compiled=True`，Play 期间 `runtime_stats` 有真实相机、渲染对象和 GameView RT。早期 25 秒/未等待编译的零帧尝试保留在工作树外的终端记录中，不计入本节点验收。

## 未关闭项

本节点关闭“把面板二次缩放误判为相机 RenderScale/RT 模糊”的诊断缺口，没有改变引擎源码。默认 auto-fit 仍是约 `0.76268x + Linear`，因此宿主面板上继续可能显得柔和；需要产品决定是否把默认显示改为 1.0x/整数 Point，或继续保留 auto-fit 以适配宿主窗口。场景材质、岩体遮挡/倒置、光照图方向、后处理色彩和 P7 性能门禁仍由对应节点处理。
