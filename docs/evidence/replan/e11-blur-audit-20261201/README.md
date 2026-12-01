# E11 场景/角色模糊与岩体暗矩形审计

日期：2026-12-01  
分支：`sub/sanguo-blur-audit-final`  
范围：编辑器优先的 D3D12 GameView 显示链、战斗相机 RenderScale、角色/场景贴图导入、`t_shanshi04_01` 岩体 Mesh/LOD/材质。

## 结论

当前“场景和角色都糊”由三条链路叠加，不能用一个锐化后处理解决：

1. **GameView 自动适配在缩小显示 RT。** 真实 D3D12 诊断的 RT 是 `1280x720`，但面板自动适配成 `976.23096x549.12994`，显示比例 `0.7626805`，Min/Mag 都是 Linear。接受图在面板里会被再次线性采样；宿主 `surfaceWidth=1920/surfaceHeight=1080` 不能证明 GameView RT 是 1920x1080。
2. **历史战斗路径曾用 RenderScale=0.67。** 同机位 D3D12 对照把 RenderScale 从 `0.67` 提到 `1.0` 后，角色 ROI 灰度梯度 `3.42→4.91`；另一 crop `6.84→10.42`，约提升 52%。当前 `SanguoBattleDriver` 与 `SanguoCaptureStudio` 已固定 `1.0`，这是移植仓库侧已完成的最小修复。
3. **真实源贴图分辨率有限，且 D3D12 没有各向异性过滤。** 角色 109 张贴图中 92 张为 512²、14 张为 256²、3 张为 1024²；场景 227 张中 74 张为 256²、109 张为 512²。普通材质导入已保留 Unity 的 mipmap 与线性过滤，但 D3D12 sampler 尚未提供 anisotropic max level，斜视地面/岩体会比 Unity/Vulkan 更软。

贴图尺寸和 GameView 显示缩放是两个独立门禁：把 RT 修到 1280x720 不会凭空增加 256/512 贴图细节；把贴图放大也不能修复 0.7627 倍的面板线性缩放。

## 真实 D3D12 证据

| 证据 | 结果 |
| --- | --- |
| [E10c auto-fit JSON](../e10c-gameview-diagnostics-20261201/auto-fit.json) | RT `1280x720` → display `976.23096x549.12994`, scale `0.7626805`, Linear/Linear |
| [E10c native 1x JSON](../e10c-gameview-diagnostics-20261201/native-1x.json) | RT/display `1280x720`, scale `1`, Nearest/Nearest |
| [E10c native 1x screenshot](../e10c-gameview-diagnostics-20261201/native-1x.png) | 真实编辑器 D3D12 GameView 图像 |
| [E4 RenderScale 对照](../e4-editor-native-resolution-20261129/runtime-result.json) | `0.67→1.0` 的真实 ROI 清晰度提升；截图见同目录两张 PNG |
| [E8 HD GameView screenshot](../e8-gameview-hd-20261130/gameview-d3d12.png) | 真实 D3D12 GameView `1280x720`，同次统计 `167 drawCalls / 11.217 ms GPU / 40.82 sustained FPS` |
| [P4 场景截图](../p4-scene-fidelity-20261201/fixed-close.png) | 当前整合分支的岩体暗区/矩形边界观察样本 |

本轮从独立 worktree 启动的 `mcp_live.py` 没有创建可见 `GameViewPanel.ActiveInstance`，返回 `No active GameView panel or render target`；因此没有把本轮零帧结果冒充新的截图验收。上表均为已有真实 D3D12 Editor 运行证据。

## 岩体暗矩形排查

### Mesh/LOD 身份

当前整合分支场景的静态校验结果：

- 旧主 Mesh GUID `7bad6c9b-6a32-5878-2b9d-5e750a77e3b3`：`0` 个引用；
- 有效主 Mesh 子资产 GUID `3a1f01c3-403d-7e32-1eb2-8dc8c9a9f2c0`：`166` 个引用（两个场景合计）；
- 有效 LOD1 Mesh GUID `3749926b-1975-3d5d-b05b-9ed9491b5713`：`170` 个引用；
- Frame Debugger 实际绘制的是 `t_shanshi04_01_lod1 (instanced)`，没有 `mesh=null` 的主 Mesh draw。

旧 GUID 导致的 83 个主岩体空 Mesh 已在 `7412426` 修复；不能把当前截图中的暗边再次归因于旧身份错误。

### UV/材质/Alpha

`Tools/sanguo_import/audit_visual_quality.py` 生成的 [asset-audit.json](asset-audit.json) 对 `t_shanshi04_01` 的只读结果：

- `_MainTex` `t_shanshi04_01_d.png`：512²、RGB、alpha 全部 255；
- `_NormalTex` `t_shanshi04_01_n.png`：1024²、NormalMap、alpha 全部 255；
- 派生 `_SurfaceTex`：512²、mipmap + trilinear；
- Base/LOD1 材质都用 Standard、`_Cull=0`，没有 AlphaTest/透明裁剪开关；
- 主色图不是带透明洞的 atlas，暗矩形不是“主图 alpha 变黑”。

截图中这些边界像素也不是纯黑：P4 fixed-close 的 `<8` 黑像素只有 14 个，大部分暗区约为 22–30 灰度。现象更符合侧面欠曝、烘焙光照方向图/阴影遮罩未消费和环境反射不足，不符合空 Mesh 或 AlphaTest 失败。

## 最小修复与后续节点

### 已完成（移植仓库）

- 战斗相机/离线捕获 `RenderScale=1.0`；
- GameView 默认固定 HD（1280x720）的引擎节点已在父仓库整合；
- 场景主岩体 Mesh 子资产 GUID 修正。

### 应落在引擎 `main` 的节点

1. GameView 的清晰度验收使用 `RT=Display=1280x720` 或明确记录 auto-fit 的 `scale/filter`；不要用宿主 surface 尺寸代替 RT 尺寸。
2. D3D12 sampler 增加 anisotropic filtering（采样器创建、filter 映射、max anisotropy 与 Vulkan 路径对齐），再以同机位斜视岩体/地面前后截图和 GPU 统计验收。
3. 完成 lightmap directional/shadowmask 消费与线性 HDR 解码，再复验岩体暗区和场景曝光。不要通过提高环境光或全局锐化掩盖烘焙数据错误。

### 暂不建议

- 不把 256/512² 贴图无损“放大”当成清晰度修复；应回源重新导出更高分辨率贴图，单列资源质量节点；
- 不再重复替换 `t_shanshi04_01` 的主 Mesh GUID；
- 不开启完整后处理链作为编辑器性能基线。E8 post FX 样本 GPU `28.07 ms`、约 `29 FPS`，只可作为画质参考。

## 可复现命令

```powershell
py -3 Tools/sanguo_import/audit_visual_quality.py `
  --project D:/Engine/XEngine/SanGuoXEngine `
  --out docs/evidence/replan/e11-blur-audit-20261201/asset-audit.json
```

脚本只读 `Assets/**` 与 `.meta`，不会触发导入、修改场景或覆盖编辑器缓存。
