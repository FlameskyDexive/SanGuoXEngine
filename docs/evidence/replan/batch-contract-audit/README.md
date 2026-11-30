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
