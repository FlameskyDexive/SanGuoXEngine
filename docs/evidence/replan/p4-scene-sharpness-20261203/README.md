# P4 场景清晰度与几何复验（2026-12-03）

本节点在独立分支 `sub/sanguo-scene-sharpness` 使用真实 XEngine Editor D3D12 Play 复验桃园场景。主命令为 `commands-d3d12.json`，结果为 `result-d3d12.json`，LOD 辅助命令为 `commands-lod.json`，结果为 `result-lod.json`。截图 `battle-d3d12.png` 与同一会话的资源审计和运行统计一起保存。

## 已确认

- 场景 `TaoYuan` 有 4049 个对象、3256 个 Renderer、1378 个 LODGroup、2 页 Float4 光照图。
- 运行时资源审计显示 `resolved=3256`、`missing=0`，主岩体 `t_shanshi04_01` 的 168 个实例和 LOD1 子资产均能解析。
- 岩体主 LOD 使用 `uv2=False`，LOD1 使用 `uv2=True`。两张光照图的方向图和 ShadowMask 文件均存在，但本次采样只确认资源存在，尚未证明渲染管线消费它们。
- LOD 辅助探针成功找到 1378 个 LODGroup。首个岩体组有两级，近景/中景/全景的相对高度分别为 `0.18400393`、`0.102808`、`0.04528357`，按当前 `LodBias=0.4` 均选择 LOD1。结果见 `result-lod.json`。

## 画面结论

`battle-d3d12.png` 是有效的 1920×1080 真实 GameView 截图，能够看到桥、房屋、树木、岩体和道路。岩体近景仍出现黑面、草片穿插和远景颜色偏白，说明当前差异属于法线/材质、LOD 几何、方向光照图与 ShadowMask 消费以及后处理颜色链，不能归因于 Mesh 缺失或单纯的 RT 分辨率。

## 未关闭项

- 光照图方向图和 ShadowMask 的采样与阴影结果仍需引擎侧契约和同机位 A/B。
- `t_shanshi04_01` 的主 LOD 缺少 UV2，LOD1 与主 LOD 的材质/光照表现需继续对照 Unity。
- 黑面、草片穿插、远景白化和地标 ROI 尚未达到 Unity 同帧保真门禁。
- `result-d3d12.json` 中第一次在错误的 `Export/scene/scene.json` 路径执行的旧 LOD 探针失败，随后独立 `commands-lod.json` 已成功，失败记录保留以便追溯。

本节点是诊断和证据节点，没有用隐藏 Renderer、替换低模或降低 RenderScale 绕过差异。
