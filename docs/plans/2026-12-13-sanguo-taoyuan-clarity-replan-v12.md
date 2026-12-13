# 三国桃园编辑器优先清晰度与性能执行计划 v12

- 日期 2026-12-13
- 工程 `D:\Engine\XEngine\SanGuoXEngine`
- Unity 只读参考 `F:\jws2\client`
- 主整合分支 `sub/sanguo-demo-rebuild`
- 当前目标是先把编辑器 GameView 的场景和角色画面对齐，再继续性能收敛
- P9 编辑器终验通过前冻结 PC、手机、HarmonyOS、AssetBundle 和安装器

## 1. 这次要解决的问题

当前画面中场景和角色同时发软。已有采样显示内部相机 RT 为 1280×720、RenderScale 为 1，但 GameView auto-fit 会把 RT 以小于 1 的比例用 Linear 过滤显示。与此同时，部分场景 Mesh 曾经指向错误的 FBX 主子资产，角色还存在 Unity mip bias、材质降级、LOD 和光照输入差异。必须用同一场景、同一机位和同一帧区间把这些原因拆开验证。

清晰度修复不能通过降低 RenderScale、删除逻辑对象、隐藏 Renderer、跳过正确性 Pass 或拉近相机获得。性能修复必须保留 234 个逻辑敌人，并以真实 Editor Play 的 CPU、GPU、Present、分配和批次数为依据。

## 2. 成功标准

一个节点只有在代码或资产、针对性测试、真实可见 Editor GameView 截图、同一次运行的 `runtime_stats`、README 结论和已推送提交都齐全时才能关闭。

清晰度门禁包括以下内容。

1. native 1.0x、整数 Point 和 auto-fit 三种显示样本来自真实可见 GameView。三者都记录 RT 尺寸、面板矩形、zoom、Min/Mag 过滤和后端。
2. native 1.0x 的 RT 和 PNG 均为 1280×720。native 与整数 Point 的角色脸部、头发边缘、武器、岩体边缘、道路和地标 ROI 不得出现额外二次缩放。
3. Mesh、Material、Texture 和 LOD 解析表在刷新后可复现。缺失 Mesh 为零，修复不能替换低模或隐藏源对象。
4. 角色和场景分别完成 Unity/XEngine 同机位 A/B。差异必须归类为显示链、采样、LOD、材质、光照、后处理或明确的引擎缺口。
5. 静态物件进入 Play 后按空间块动态建立可剔除批次。兼容物件优先 GPU Instancing，跨 Mesh 动态合批只在所有相关 Pass 等价时启用。每个批次保留源 Renderer、实例、LOD、Lightmap 和空间块信息。
6. 清晰度节点不能让编辑器性能继续恶化。最终门禁仍为 1280×720 稳态至少 60 FPS、CPU P95 不超过 16.6 ms、GPU 不超过 16.6 ms，另记录 Present wait、GC、managed/private memory 和批次构建时间。

## 3. 并行分支职责

每个 writer 使用自己的子模块 worktree。任何引擎核心缺口都只记录最小复现并另在 XEngine `main` 成节点，不能把引擎文件带进子模块分支。

| 分支 | worktree | 责任 | 不负责 |
| --- | --- | --- | --- |
| `sub/sanguo-blur-rootcause` | `Build/Worktrees/sanguo-blur-rootcause` | Mesh 子资产、GUID、资源刷新、RT 尺寸、相机和 LOD 根因 | GameView 面板策略、引擎核心修改 |
| `sub/sanguo-blur-gameview` | `Build/Worktrees/sanguo-blur-gameview` | GameView surface、最终 Blit、sRGB、FlipY、zoom、Linear/Nearest、可见桌面验收 | 角色材质和场景资产 |
| `sub/sanguo-blur-texture` | `Build/Worktrees/sanguo-blur-texture` | 纹理尺寸、mip、mip bias、过滤、各向异性、法线 RG、导入 meta 和材质采样 | GameView 面板和引擎 core |
| `sub/sanguo-role-scene-clarity` | `Build/Worktrees/sanguo-role-scene-clarity` | 角色 LOD/IBL/头发/皮肤以及场景 LOD/地形/岩体 ROI 对照 | 全局显示链、批处理实现 |
| `sub/sanguo-demo-rebuild` | `SanGuoXEngine` | 窄范围整合、状态和计划、父仓库 gitlink | 未验收分支的批量合并 |

已有 `sub/sanguo-role-normal-rg`、`sub/sanguo-terrain-atlas`、`sub/sanguo-scene-lod-binding` 和批处理分支作为候选依赖。候选分支必须重新基于当前整合分支复验，不能只凭历史截图合入。

## 4. 节点执行顺序

### C0 统一基线

清理残留 Editor，刷新资产并等待编译完成。用 D3D12 的 close、mid、panorama、battle 四机位采集 native 1.0x、整数 Point 和 auto-fit。每次采样预热 300 帧并记录 600 帧，保存 commands、原始结果、PNG、统计和缓存状态。Vulkan 做同机位回归，OpenGL 只做启动烟测。

C0 必须输出当前源码的 Mesh、Material、Texture、LOD 表和显示链诊断。早期 headless 或没有 active GameView 的结果只能标为诊断，不能作为画面验收。

### C1 资源身份与几何清晰度

先处理 FBX 子资产稳定身份和场景中仍指向旧 GUID 的 Renderer。重点覆盖 `t_shanshi04_01` 主 LOD、LOD2、树木和竹子 billboard。验证刷新前后每个 Renderer 的 Mesh、材质、LOD 引用和对象数量。

C1 关闭条件是 Mesh null 为零，岩体近景轮廓恢复，四机位没有因为替换低模或隐藏对象而改变对象统计。

### C2 GameView 显示链

确认 camera RT、最终 Blit、sRGB 转换、行序、PNG 回读和面板显示各自的尺寸。默认 auto-fit 可以继续适配布局，但清晰度验收以 native 1.0x 和整数 Point 为准。若产品要求 auto-fit 也清晰，按面板尺寸重建 RT 或采用经过测量的高质量重采样，不能只把 Linear 改成 Nearest。

### C3 纹理采样与法线

从 Unity 导入记录恢复 authored mipmaps、filter、aniso、wrap、max size 和 mip bias。运行时统计每个清晰度样本真正使用的 sampler。角色身体、头发、武器、岩体、地形各取 ROI。法线贴图验证 RG 解码、切线和法线长度，禁止把 sharpen 或重新压缩当成修复。

如果引擎没有 mip bias 的序列化和消费能力，先提交引擎最小契约及复现，再在 `main` 单独测试、截图、提交和推送。

### C4 角色保真

close 机位固定最高有效 LOD，核对五位英雄和吕布的脸部、头发、服装、武器、阴影、IBL、皮肤高光、边缘光和受击材质。头发需记录 alpha、双面、透明排序和多遍差异。每个角色至少保存一张正面和一张斜侧面 Unity/XEngine A/B。

### C5 场景保真

close、mid、panorama 分别核对道路、桃树、竹林、岩体、城墙、桥和地标。固定曝光、Tonemap、Bloom、LUT、阴影距离、雾和相机裁剪。单独验证 LOD 层级、地形图集、光照图 UV0/UV2、方向图、ShadowMask 和天空显示纹理。远景白化和岩体黑面必须有运行时对照，不能用全屏锐化掩盖。

### C6 Static、Instancing 和动态合批

静态标记表示 Transform 和几何拓扑稳定意图。进入 Play 后建立有空间块的批次，并按视锥和遮挡剔除。兼容键至少包含 Mesh、子网格、顶点布局、材质、Shader Pass、PropertyState、透明/双面、Layer、RenderingLayer、ShadowCaster、Lightmap 页与 ST、GI、LOD 和空间块。

相同 Mesh 和材质的可见实例优先走 GPU Instancing。跨 Mesh 动态合批只有在深度、阴影、透明、Motion、Picking 和材质属性等 Pass 全部等价时才允许。源 Renderer 必须退出提交队列，避免 proxy 与源对象重复绘制。移动一个静态物件只允许局部 rebuild，动态物件移动不能污染静态 registry。

Frame Debugger 和 `runtime_stats` 必须同时记录源 Renderer ID、可见实例数、instanced draw、fallback、剔除、上传字节、批次构建时间和局部/全量 rebuild。

### C7 编辑器性能与终验

在清晰度节点合入后重复 C0 的冷启动、预热、稳定、10 分钟 Play、三次重开和资源卸载重载。把 render collect、component collect、skinning、palette upload、HUD、VFX、Present wait 和资源等待拆开。不得通过降低 RenderScale、减少真实展示以外的逻辑对象或关闭正确性 Pass 达标。

P9 只有在 C1 到 C7 的证据完整，D3D12 三次采样、Vulkan 同机位回归和 OpenGL 烟测均有结果后才允许解冻出包工作。

## 5. 统一证据格式

每个节点目录放在 `docs/evidence/replan/<node>/`，至少包括 `README.md`、commands JSON、原始结果、PNG、`runtime_stats`、Frame Debugger 摘要、资产审计和测试输出。README 要写清楚源码 commit、引擎 commit、后端、GameView surface、RT、RenderScale、zoom、过滤器、机位、质量档、帧区间、冷暖缓存状态和 Unity 对照路径。

截图必须注明是桌面可见 GameView 还是 RT 原始回读。没有 active GameView、空渲染对象、离屏捕获、旧构建或单次 Debug 计时都不能关闭节点。

## 6. 提交和合入纪律

每完成一个节点，先运行针对性 Python/C# 测试，再做真实 Editor GameView 截图和统计，写 README，最后在对应子模块分支使用 `[feat]sanguo <topic> function + 简介` 提交并推送。整合分支按 C1 → C2 → C3 → C4/C5 → C6 → C7 顺序逐节点合入，并在父仓库只更新已推送且已验收的 gitlink。

任何历史证据与当前源码不一致时，以当前源码重新采样为准。未通过的节点保持开放并写明下一次最小实验，不能用“已定位”代替“已修复”。
