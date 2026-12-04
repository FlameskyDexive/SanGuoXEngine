# 桃园场景模糊审计（2026-12-04）

本审计只覆盖项目/子模块路径，不修改 XEngine engine-core。目标是把“场景本身模糊”和“GameView 面板缩放软化”分开，并为后续修复提供可重复门禁。

## 已确认的显示链根因

同一份 D3D12 真实 GameView 采样中，内部渲染目标始终是 1280×720、`RenderScale=1`。差异来自最终显示链：

| 模式 | RT | 面板显示 | 缩放 | 过滤 | 结论 |
|---|---:|---:|---:|---|---|
| native-1x | 1280×720 | 1280×720 | 1.0 | Nearest/Nearest | RT/PNG 本身清晰基线 |
| integer-point | 1280×720 | 1280×720 | 1.0 | Nearest/Nearest | 与 native 一致 |
| auto-fit | 1280×720 | 976.23×549.13 | 0.7626805 | Linear/Linear | 面板二次缩放，必然软化场景边缘 |

证据来源：`e10c-gameview-diagnostics-20261201/{native-1x,integer-point,auto-fit}.json`。这说明不能用 auto-fit 截图判断相机或材质清晰度；验收必须同时保存三种显示模式。

## 场景链审计

- `Assets/Scenes/TaoYuanBattle.scene` 的 authored `Scene Camera` 为透视投影，FOV 50°，near 0.1，far 4000，`RenderScale=1`，aspect 1.7777778；因此当前“远景发糊”不是默认 100 m far clip 或低 RT 造成的。
- 场景拥有全局 Volume（权重 1、优先级 100），相机 `Effects` 为空；需继续核对 Volume Profile 中是否有 Tonemap/Bloom/颜色调整。任何启用的全屏后处理必须在 native 与 auto-fit 两套样本中分别记录，不能用锐化掩盖源材质问题。
- 场景根 `Fog.Mode=0`，但仍应在运行时记录最终有效雾状态；历史已知“远景白化”与光照贴图颜色链/方向图消费相关，不能仅归因于雾。
- 真实场景审计已确认 4049 个对象、3256 个 Renderer、1378 个 LODGroup、2 页 Float4 光照图，运行时 `resolved=3256/missing=0`。因此当前场景模糊不是 Mesh 全部缺失。
- 岩体 `t_shanshi04_01` 的主 LOD 使用 `uv2=False`，LOD1 使用 `uv2=True`；方向图和 ShadowMask 文件存在，但是否被活跃渲染管线消费仍未证明。黑面、远景白化和 LOD 颜色跳变需做同机位 Unity/XEngine A/B。
- 当前旧 LOD 采样显示首个岩体组在 close/mid/panorama 相对高度 0.1840/0.1028/0.0453，且在 `LodBias=0.4` 下均选择 LOD1。近景若仍软，应优先排查 LOD 资产本身、法线/切线和光照贴图 UV，而不是继续降低 LOD。

## 根因排序与修复门禁

1. **先锁定显示链**：Editor GameView 默认使用 auto-fit 时，必须切到 native 1.0x 或整数 Point 再判断画质；记录面板缩放和过滤器。
2. **再锁定材质/光照**：对岩体、道路、树木各取 close/mid/panorama ROI，核对 UV2、法线/切线、方向图与 ShadowMask 采样；同机位对比 Unity。
3. **最后处理后处理/雾**：固定曝光、Tonemap、Bloom、LUT、雾和阴影距离，再评估远景白化。禁止用全屏锐化或降低 RenderScale 制造“看起来清楚/看起来更快”。
4. **真实性能门禁**：D3D12、Vulkan、OpenGL 分别保存 RT/PNG 尺寸、显示链诊断、runtime_stats 和 Frame Debugger 摘要；场景画质修复不能让编辑器帧率回退。

本节点为可追溯审计，不声称已修复岩体黑面、远景白化或方向图/ShadowMask 消费缺口。
