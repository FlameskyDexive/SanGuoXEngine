# 批处理契约审计

本节点把“静态物件运行时合批”从计数审计提升为行为契约审计。输入是一份同一
次 XEngine Editor Play 会话的 `mcp_live` 结果，必须同时带有 `baseline`、
`dynamic-after`、`static-after` 和 Frame Debugger 状态。

```powershell
py -3 Tools/sanguo_import/batch_contract.py `
  docs/evidence/replan/p6-batching-verified-20261130/result-d3d12.json `
  --out docs/evidence/replan/batch-contract-audit/report.json
```

审计规则如下。

- 动态物件移动后，draw、instanced draw、静态组/实例和动态组/实例保持不变，
  `staticRegistryFullRebuilds` 与 `staticRegistryPartialRebuilds` 不增加。
- 静态物件移动后，渲染计数保持不变，`staticRegistryFullRebuilds` 不增加，
  `staticRegistryPartialRebuilds` 必须增加，实例上传量必须能反映局部组重建。
- Frame Debugger 必须有 `DrawInstanced` 的 `StaticBatch[...] sources=...` 标签，
  以便从批次回溯源 Renderer。单靠 `runtime_stats` 的 draw 数不能关闭节点。
- 组数和实例数必须满足 `instances >= groups`，每个采样的核心计数不能为负。

当前已知缺口仍保持开放。现有 D3D12 批次证据证明 163 个静态组、748 个静态
实例、8 个动态组、81 个动态实例和 93 个 instanced draw，但尚未提供 Vulkan 同
机位回归，也未证明透明排序、深度、阴影、拾取和运动矢量等全部 Pass 与逐
Renderer 路径像素等价。场景中 `t_shanshi04_01` 及少量 LOD2 的 Mesh 解析为空时，
批处理契约也不能掩盖该资产缺失，必须先完成 FBX 子资产/GUID 修复再做视觉验收。

可用的已有 GameView 采样为
`../e2-gpu-instancing/batch-probe-gameview-d3d12.png`。它只作为批处理探针截图，
不能替代桃园真实机位的 Unity/XEngine 并排验收。


## 跨后端校验

同一套契约可以一次读取 D3D12 和 Vulkan 的 mcp_live 结果。工具要求每个报告的
runtime_stats.backendName 单一且不同，surface 尺寸相同，三组标签和计数完整，
并且 Frame Debugger 能从两个后端解析出相同的 StaticBatch 源 Renderer ID 集合。
后端之间允许 draw 数不同，统计字段的语义和源追踪集合不能缺失。

    py -3 Tools/sanguo_import/batch_contract.py docs/evidence/replan/p6-batching-verified-20261130/result-d3d12.json docs/evidence/replan/p6-batching-verified-20261130/result-vulkan.json --out docs/evidence/replan/batch-contract-audit/cross-backend.json

当前仓库还没有同一机位、同一批次探针的 Vulkan 原始结果，因此跨后端报告保持未完成，
不能用 D3D12 单后端结果关闭 V6 门禁。


Vulkan 采集诊断：2026-12-01 的真实 Editor 尝试已保存为 commands-vulkan2.json 和 result-vulkan2.json。启动成功但 runtime_menu 没有创建 GameView panel，故 drawCalls=0、cameras=0、Frame Debugger events 为空。这是初始化阻塞记录，不是 Vulkan 通过结果。


补充诊断：EnsurePanelOpenForCapture 可以找到 GameViewPanel 实例，但 Vulkan 会话仍没有创建
render target。该结果保存在 commands-panel-vulkan.json 和 result-panel-vulkan.json，问题位于
真实窗口/场景相机初始化链路，不能由批次统计工具绕过。

2026-12-02 回归执行 `py -3 -m pytest Tools/sanguo_import/tests/test_batch_contract.py
Tools/sanguo_import/tests/test_batch_evidence.py -q`，结果为 9 passed。该回归只验证
证据解析器和契约规则，不能替代 D3D12/Vulkan 同机位 GameView 截图或逐 Pass 像素验收。
\r\n