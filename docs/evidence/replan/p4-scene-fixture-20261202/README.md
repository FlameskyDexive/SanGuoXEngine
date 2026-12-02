# P4 场景清晰度审计（独立分支）

日期：2026-12-02  
分支：`sub/sanguo-scene-fixture`  
场景：`Assets/Scenes/TaoYuanBattle.scene`  
后端：D3D12

## 当前结论

场景源文件包含 3,256 个 MeshRenderer 引用、1,378 个 LODGroup、313 个 `lod2` 名称命中和 3,256 个光照图索引字段。源数据没有 `Mesh: null`，所以场景视觉模糊不能通过隐藏缺失几何来关闭。

历史根因仍然成立，公共输出链中曾存在 `RenderScale=0.67`，并且默认 GameView 面板使用约 `0.76268x + Linear` 的 auto-fit 显示。场景侧仍有独立的 LOD2、远景白化、光照图方向图/阴影遮罩消费和材质采样差异需要逐项对照。

## 当前分支真实运行审计

`result3.json` 来自本分支启动的 XEngine Editor D3D12 运行。运行时场景枚举得到 `mesh=3256`、`lodGroups=1378`、`lightmapped=2067`，但在当前资产刷新周期内 `missing=2976`，仅解析出 Cube/Quad/Sphere 三类网格。该结果说明工作树的 Editor 资产缓存尚未完成可用导入，不能作为场景几何或清晰度通过证据。

同一运行中 `GameViewPanel.ActiveInstance` 没有建立，`runtime_screenshot` 返回无活动 GameView render target，`runtime_stats` 的 `gameViewHasRenderTarget=false`。因此本节点没有伪造一张“验收截图”，P4 场景清晰度门禁保持未通过。

## 证据和复现

- `source-audit.json`：源场景结构计数。
- `commands2.json`、`result3.json`：D3D12 运行时审计命令和原始结果。
- `125 passed`：`py -3 -m pytest Tools -q`。

下一步需在完成 Editor 资产强制刷新和可见 GameView 建立后，重新采样 `close`、`mid`、`panorama`、`battle` 四机位，并把同一次采样的 PNG、RT/面板缩放、LOD、光照图、远景 ROI 和 `runtime_stats` 放入 P4 证据目录。此审计节点不宣称场景保真或性能通过。
