# 三国桃园 XEngine 编辑器优先移植 Demo 执行计划（v11）

- 日期：2026-11-30
- 适用工程：`D:\Engine\XEngine\SanGuoXEngine`
- Unity 参考工程：`F:\jws2\client`，只读
- 当前整合分支：`sub/sanguo-demo-rebuild`
- 当前执行入口：XEngine Editor 的真实 Play 和 GameView
- 出包策略：P9 编辑器终验通过以前不制作 PC、手机、HarmonyOS、AssetBundle 或安装器包
- 历史资料：`2026-11-26-sanguo-taoyuan-port-plan.md`、`2026-11-27-m4-handoff-codex.md`、`2026-11-30-sanguo-taoyuan-editor-first-port-plan-v10.md`

## 1. 结果目标

在 XEngine Editor 内完成可重复运行的桃园吕布战 Demo。角色模型、材质、动画、场景、战斗反馈和编辑器性能先达到可以继续验证和打磨的基线，再考虑任何运行包。

必须保留桃园场景的对象层级、四位英雄、吕布、黄巾小兵、234 个逻辑敌人、LOD、静态标记、光照图引用、战斗相机和输入入口。性能优化可以减少远景动画更新和无效提交，但不能删除逻辑对象、隐藏整类物件、降低纹理或 RenderScale 来制造帧率。

## 2. 当前事实和未关闭问题

### 2.1 已有证据

- GameView 已迁移到 HD 1280×720，当前源码的 RenderScale 为 1.0，PNG 和 RT 尺寸一致。
- D3D12 已有静态组、动态组和 GPU Instancing 统计，也已验证动态物件移动不会重建静态结构，静态物件移动会触发局部失效。
- 桃园雾设置、天空显示纹理与 Cubemap/IBL 已有首轮修复，五位英雄和吕布已有展示入口。
- 战斗循环、命中、血条、伤害数字、音频桥接、粒子反馈、胜负提示和 R 重开已有首轮代码。
- 当前编辑器性能仍未达到目标。最新证据中的 CPU P95 和稳态 FPS 仍明显高于 16.6 ms 和低于 60 FPS。

### 2.2 第一优先级根因

当前场景中有约 96 个 MeshRenderer 的 Mesh 解析为 null，集中在岩体 `t_shanshi04_01` 和少量 LOD2。材质文件大多存在，因此继续调光照、锐化或后处理不能代替模型子资产修复。

每次复验先强制 Editor 资产刷新，再统计 Mesh、Material、Texture 和 LOD 解析结果。刷新后仍为 null 时，沿 SceneBuilder、FBX 子资产索引、GUID 链和 LOD 引用逐层修复，并保留缺失对象列表。所有截图都必须记录刷新完成时间和资源缓存状态。

### 2.3 其他开放问题

- 默认 GameView auto-fit 会产生面板显示缩放。必须同时保存 native 1.0x、整数 Point 和 auto-fit 样本，区分相机 RT 清晰度与面板缩放造成的软化。
- 角色的有效 IBL 已接入，但 Unity/XEngine 同帧材质、头发多遍透明、边缘光、假皮肤、受击闪白和金属高光仍未逐项对齐。
- 场景光照图方向图和阴影遮罩尚未完全消费，远景白化、岩体法线、地形和 LOD2 缺失仍需按 ROI 复验。
- Static、GPU Instancing 和动态合批已经有首轮统计，但跨后端、阴影/深度/透明/拾取等 Pass 等价性以及源 Renderer 追踪仍需完成。
- 编辑器 CPU、动态渲染收集、蒙皮调色板、Present wait 和内存增长仍需按阶段收敛。
- 完整 42 个效果材质、Wwise bank 转码、胜负真实 GameView 证据和重新开始闭环仍未关闭。

## 3. 完成定义

一个节点只有同时满足以下条件才算完成。

1. 代码、资产、测试和证据只修改该节点允许的路径。
2. 针对性的 Python、C# 或引擎测试通过，并保存原始输出。
3. 使用当前源码启动真实 XEngine Editor，进入 Play，在 GameView 保存截图。
4. 截图和 `runtime_stats` 来自同一次采样，记录后端、分辨率、RenderScale、机位、质量档、帧区间和缓存状态。
5. Unity 对照图或明确的可接受差异写入节点 README。
6. 子模块节点在自己的分支完成 `git commit` 和 `git push`，提交标题使用 `[feat]sanguo xxx function + 简介`。
7. `docs/PORT-STATUS.md`、计划状态和证据目录一致。
8. 父仓库只在子模块提交已推送并验收后更新 `SanGuoXEngine` gitlink，不带入其他脏改动。

静态扫描、离屏渲染、旧截图和单次 Debug 计时只能作为辅助证据，不能关闭真实编辑器门禁。

## 4. 固定验收配置

- 主后端使用 D3D12，Vulkan 做同机位回归，OpenGL 做启动和最小画面烟测。
- 默认 GameView 使用 HD 1280×720，RenderScale 固定 1.0。1920×1080 只作清晰度参考，不作 60 FPS 门禁。
- 场景使用 `Assets/Scenes/TaoYuanBattle.scene`。固定 `close`、`mid`、`panorama`、`battle` 四个机位。
- 固定曝光、Tonemap、Bloom、LUT、阴影距离、各向异性、纹理 mip、相机 near/far 和质量档。清晰度采样必须包含 auto-fit、1.0x 和整数 Point 显示。
- 每次采样先冷启动一次，再预热 300 帧，采集 600 帧并重复 3 次。另做 10 分钟连续 Play 和重复进入/退出 Play。
- 保留 234 个逻辑敌人。真实展示体上限、远景动画更新间隔和 HUD 更新频率单独记录，不能默默改变逻辑数量。
- 每个结果至少保存 PNG 尺寸、GameView surface、内部 RT、RenderScale、机位 JSON、原始 `runtime_stats`、Frame Debugger 摘要、CPU P50/P95/P99、GPU、Present wait、GC、managed/private memory、批次构建次数、实例上传字节和资源缓存状态。

## 5. 分支和工作树

每个 writer 使用独立的 SanGuoXEngine worktree。引擎 core 代码不能混入子模块分支，若发现引擎缺口，记录复现和最小契约后在 XEngine `main` 单独开节点。

| 分支 | worktree | 范围 |
|---|---|---|
| `sub/sanguo-demo-rebuild` | `D:\Engine\XEngine\SanGuoXEngine` | 计划、状态、已验收节点整合 |
| `sub/sanguo-blur-rootcause` | `D:\Engine\XEngine\Build\Worktrees\sanguo-blur-rootcause` | Mesh 子资产、GUID、RT 和模糊根因 |
| `sub/sanguo-blur-gameview` | `D:\Engine\XEngine\Build\Worktrees\sanguo-blur-gameview` | GameView surface、RT、Blit 和可见显示链 |
| `sub/sanguo-blur-texture` | `D:\Engine\XEngine\Build\Worktrees\sanguo-blur-texture` | 纹理尺寸、mip、过滤、法线和材质采样 |
| `sub/sanguo-role-ibl` | `D:\Engine\XEngine\Build\Worktrees\sanguo-role-ibl` | 角色材质、IBL、头发和 LOD |
| `sub/sanguo-scene-fixture` | `D:\Engine\XEngine\Build\Worktrees\sanguo-scene-fixture` | 桃园地标、机位、遮挡和 Unity 对照 |
| `sub/sanguo-batch-evidence` | `D:\Engine\XEngine\Build\Worktrees\sanguo-batch-evidence` | Static、Instancing、动态合批和 Frame Debugger 证据 |
| `sub/sanguo-battle-perf` | `D:\Engine\XEngine\Build\Worktrees\sanguo-battle-perf` | 战斗 CPU、展示体、动画、HUD 和内存 |
| `sub/sanguo-vfx-feedback` | `D:\Engine\XEngine\Build\Worktrees\sanguo-vfx-feedback` | 命中特效、技能反馈和后处理 |
| `sub/sanguo-audio-impl` | `D:\Engine\XEngine\Build\Worktrees\sanguo-audio-impl` | 音频桥接、Wwise 报告和事件闭环 |

并行分支只能写自己的 worktree。整合分支按依赖逐节点合入，不能把一批未验收改动直接合并。

## 6. 节点顺序和可验收产物

### P0 计划、基线和资源完整性

实现内容包括冻结配置、四机位、统一证据 schema、Mesh/Material/Texture/LOD 解析表、资产刷新探针和冷启动/缓存状态记录。

门禁是能在同一次运行中得到资源完整性表、真实 GameView PNG 和 `runtime_stats`。96 个 Mesh null 对象必须有明确列表和修复前后计数。

产物放在 `docs/evidence/replan/p0-plan-baseline-20261130/`，包含 `README.md`、命令 JSON、资源审计 JSON、截图和运行统计。

### P1 Mesh 子资产和模型清晰度

强制刷新 Editor 资产数据库，重建 FBX 子资产索引，修正 `t_shanshi04_01` 与 LOD2 的 Mesh GUID 链。任何缺失对象都要回溯到 SceneBuilder 或导入器的最小修复点。

门禁是 Mesh null 数量为 0，岩体近景和四个机位都能显示正确几何，逐 Renderer 路径和修复后路径的对象数一致。不得用隐藏 Renderer、替换低模或降低 LOD 跳过问题。

产物放在 `docs/evidence/replan/p1-mesh-subasset-20261130/`，包含修复列表、刷新日志、Unity/XEngine 对照图和真实 GameView 截图。

### P2 GameView 输出和清晰度链

验证 RT、最终 Blit、sRGB、FlipY、PNG 回读和面板缩放。分别保存 native 1.0x、整数 Point、auto-fit 三张图。审计动态分辨率、重复缩放、错误 mip bias、各向异性和近景 LOD。

门禁是三种显示样本能区分 RT 清晰度和面板缩放，RT/PNG 都是 1280×720，角色和场景 ROI 与 native-resolution 基线一致。修复必须来自对应链路，不能用锐化或拉近相机掩盖损失。

产物放在 `docs/evidence/replan/p2-gameview-clarity-20261130/`。

### P3 角色模型、材质和 IBL

建立五位英雄与吕布的 Mesh、材质实例、贴图尺寸、mip、过滤、法线、金属度、AO、光滑度、发光图和 Cubemap 清单。近景固定最高 LOD，核对蒙皮、切线、阴影、头发双面、透明排序和受击材质。

门禁是六个角色在 close 机位四向截图中能核对脸部、头发、武器和服装纹理。运行时显示有效 Cubemap，稳态无持续分配。差异必须标记为已修复或明确引擎缺口。

产物放在 `docs/evidence/replan/p3-role-material-20261130/`。

### P4 桃园场景和颜色保真

先修复 authored Scene Camera 的重复 forward 半转和 GameView raw RT 的后端行序判断，再核对光照图 Float4、线性采样、方向图和阴影遮罩消费边界，以及天空、SpeedTree、地面、岩体、桥面、粒子、雾和后处理。固定四机位记录地标屏幕坐标、深度、遮挡比例和远景 ROI。

门禁是近景、中景和全景都能与 Unity 对照，画面上下方向正确，远景白化有可复现根因。关闭某个后处理或光照输入只能作为诊断样本，不能作为最终画质方案。

产物放在 `docs/evidence/replan/p4-scene-fidelity-20261130/`。

### P5 Static 运行时动态合批

静态标记只表示 Transform 和几何拓扑的设计意图。进入 Play 后按空间块建立可剔除的批次，不能把整场永久焊成一个不可剔除 Mesh。

兼容键至少包含 Mesh、子网格、顶点布局、材质和 Shader Pass、PropertyState、透明/双面、Layer、RenderingLayer、ShadowCaster、Lightmap 页与 ST、GI、LOD 和空间块。每个实例保留源 GameObject ID、Renderer ID、AABB、Transform、资源版本和 LOD 状态。

每帧先剔除空间块和实例，再上传实例数据。单例走 proxy，兼容实例达到两个时走 instanced draw。源 Renderer 退出提交队列，避免 proxy 和源对象重复绘制。Transform、材质、Lightmap、LOD、Layer 或资源卸载变化只使受影响组失效。

门禁是静态路径与逐 Renderer 路径像素一致，静态物件可剔除，Frame Debugger 可追溯源 Renderer 和实例数。移动或修改一个静态物件只增加局部 rebuild，`staticRegistryPartialRebuilds` 增长而 `staticRegistryFullRebuilds` 不增长。阴影、深度、透明排序和拾取也要有相同源追踪。

产物放在 `docs/evidence/replan/p5-static-batching-20261130/`。

### P6 GPU Instancing 和动态合批

树、石块、围栏、旗帜、火把、公告板、重复 VFX 和相同敌人 Mesh 优先 GPU Instancing。实例数据携带 Model、颜色或受击参数、LOD、Lightmap ST、GI 和源调试 ID，`UpdateBuffer` 与 `DrawIndexedInstanced` 必须在同一有序命令流。

跨 Mesh CPU 动态合批只在几何、材质、Lightmap、透明排序、Depth、Motion、Picking 和 ShadowCaster Pass 全部兼容时启用，否则回退逐 Renderer。动态对象使用独立缓存，移动对象不能污染静态 registry。

门禁是 `InstanceCount` 等于可见对象数，颜色、UV、深度、阴影和透明排序与未批处理路径一致。Frame Debugger 同时记录 static/dynamic group、instance、instanced draw、fallback、剔除、上传字节、批次构建时间和源 GUID 列表。长时间 Play 无实例池、材质代理或资源引用增长。

产物放在 `docs/evidence/replan/p6-instancing-20261130/`。

### P7 编辑器高帧率、战斗 CPU 和内存

把静态收集、动态缓存、SkinnedPaletteAtlas、HUD、粒子、后处理、Present 和资源等待拆成独立阶段。近景角色保持高质量蒙皮，中远景只降低动画更新频率。Transform 只有发生变化时写入，HUD 只在变化或固定 30 Hz 更新。

使用复用 scratch、空间哈希和有上限的实例池。移除每命中日志、每帧批次重建、未归还数组租借和重复材质代理。10 分钟 Play 以及重复进入/退出 Play 都要采样 managed、private、GC、资源实例、缓存命中率和 Present wait。

门禁是默认 1280×720 编辑器 Play 的稳态 FPS 至少 60，CPU P95 不超过 16.6 ms，GPU 不超过 16.6 ms。任何一项未达标都按阶段贡献继续修复，不能改低 RenderScale、删对象或关闭正确性 Pass。

产物放在 `docs/evidence/replan/p7-editor-performance-20261130/`。

### P8 战斗反馈、特效、音频和交互

接入黄巾兵、吕布基础 Boss、血条、伤害数字、受击、死亡、胜负和重开。完成不透明、透明、加法、折射、溶解和拖尾材质分类，以及共享命中特效和技能特效。补齐固定战斗音乐、五人 SFX、受击、脚步和怪物音频，记录 Wwise 事件报告和转码状态。

门禁是普攻、技能、受击、死亡、胜负和重开都能在 GameView 复现，音频有触发日志，VFX 和音频不会触发全场批次重建或持续 GC。

产物放在 `docs/evidence/replan/p8-feedback-20261130/`。

### P9 编辑器终验

D3D12 进行三次重复采样，Vulkan 做同机位回归，OpenGL 做启动烟测。验证冷启动、批次首建、预热稳态、长时间 Play、重复进入/退出 Play、资源卸载重载和异常恢复。

只有 P1–P8 的证据齐全，编辑器稳定运行，清晰度根因关闭，性能门禁通过或每个未通过项都有继续执行的明确节点，才能进入 P9。P9 未通过时保持出包冻结。

产物放在 `docs/evidence/replan/p9-editor-final-20261130/`。

### P10 出包解冻

P9 通过后另立 PC、Android、iOS、HarmonyOS 包体计划，分别定义启动、内存、FPS、资源收集和回退策略。任何平台差异影响编辑器实现时重新触发对应 P1–P9 门禁。

## 6.1 已执行引擎节点（2026-11-30）

- **E10a StaticBatchRegistry LOD 局部失效：已完成并推送。** XEngine `main` 提交 `e59863ddd`，13 项 `StaticBatchingTests` 与 Debug Editor 构建通过；真实 D3D12 `TaoYuanBattle` GameView 证据在 `docs/evidence/replan/e10a-static-lod-20261130/`。同一 Play 会话中静态 registry 首次全量重建为 1，LOD 0→1 切换累计局部重建为 2，累计全量重建保持 1。该节点只关闭 LOD 变化导致的全量失效，不关闭 P7 60 FPS 门禁。
- **E10b 静态注册异步空结果缓存：已完成并推送。** XEngine `main` 的 `MeshRenderer` 现在按 Mesh 资源身份和材质可用性签名缓存未解析结果；14 项 `StaticBatchingTests` 与 Debug Editor 构建通过。真实可见 D3D12 GameView 证据在 `docs/evidence/replan/e10b-static-registry-probe-20261130/`：2167 个静态 Renderer、1831 个 Mesh 已加载、1707 个进入 registry；CPU P95 25.38 ms、GPU 9.60 ms、稳态 27.62 FPS。该节点关闭异步空缓存重复构建，不关闭 P7 60 FPS 门禁。
- **E10c 编辑器 Present/Surface 采样：诊断节点完成并推送。** XEngine `main` 提交 `49f9f2d15` 增加 GameView RT、面板显示矩形、缩放和过滤器诊断；5 项 `GameViewDisplayTextureFilterTests` 与 Editor Debug 构建通过。真实 D3D12 GameView 三组样本在 `docs/evidence/replan/e10c-gameview-diagnostics-20261201/`，确认 1280×720 RT 在 auto-fit 0.76268x 线性缩放时产生面板软化，native/整数 Point 1.0x 使用 Nearest。该节点关闭显示链诊断缺口，不关闭 P2/P4 几何保真和 P7 60 FPS 门禁。
- **P2 角色近景 fixture：首轮真实 GameView 验收完成并推送。** 子模块提交 `2faf2d5` 保存 close 5.5m 与 mid 11m 的 D3D12 PNG、runtime_stats 和 fixture 状态，GameView RT 1280×720、`RenderScale=1`、`skinnedPaletteRows=46`、`ambientReflectionFallback=false`。场景岩体倒置和遮挡异常仍由 P4 处理，Unity 同帧材质对照仍开放。
- **P4 场景上下方向与相机镜像：真实 D3D12 GameView 验收完成。** 子模块提交 `a1a3f21` 移除 authored Scene Camera 上的重复 forward 半转，XEngine `main` 提交 `0beff18a0` 修正 D3D12 GameView raw RT 的 Y 翻转判断；真实 1280×720 PNG 在 `docs/evidence/replan/p4-scene-fidelity-20261201/` 已正向显示桥、岩体、树木和角色。岩体黑面、遮挡和材质差异仍开放。
- **下一执行节点：** P4 场景几何/材质保真；P5/P6 批次跨后端与源追踪、P7 编辑器高帧率继续并行保持开放。
## 7. 当前执行队列

1. v11 计划、P0/P1 与 E10a 已提交并推送；继续让 `PORT-STATUS.md` 与证据目录保持一致。
2. 先完成 E10b/E10c 与 P2 当前源码清晰度复验，再推进 P3/P4。
3. 并行审计 P2、P3、P4、P5、P6 和 P7；每个分支完成一个节点后先测试、截图、写 README，再 commit 和 push。
4. 按 P1 → P2 → P3/P4 → P5/P6 → P7 → P8 → P9 的依赖顺序合入整合分支。引擎缺口另在 XEngine `main` 完成。
5. 每合入一个节点都重新执行整合分支的 Python、C# 和真实编辑器验收，并更新 `PORT-STATUS.md`。
6. P9 通过前不制作任何出包产物。

## 8. 证据和命令

子模块基础测试。

```powershell
Set-Location D:\Engine\XEngine\SanGuoXEngine
py -3 -m pytest Tools -q
dotnet test SanGuoXEngine.Tests.csproj --nologo -v q
```

引擎能力测试只能在 XEngine `main` 执行。

```powershell
Set-Location D:\Engine\XEngine
dotnet build XEngine.Runtime\XEngine.Runtime.csproj -c Release
dotnet test XEngine.Runtime.Test\XEngine.Runtime.csproj -c Release --filter "FullyQualifiedName~Rhi|ShaderCompiler|HeadlessGraphics|StaticBatch"
```

真实编辑器统一使用 `SanGuoXEngine/Tools/xengine_live/mcp_live.py`。启动前清理残留 Editor 进程和 `Temp/EditorProject.lock`。进入 Play、等待资产刷新、采样统计、截图和退出写在同一个 commands JSON 中。证据目录必须保存命令、原始结果、截图、配置和结论。

## 9. 关闭条件

- 当前执行计划指向 v11，v10 只作历史记录。
- Mesh null 为 0，且岩体和 LOD2 的 Unity/XEngine 画面有对照证据。
- GameView RT、PNG 和显示链清晰度均有 native、整数 Point、auto-fit 样本。
- 角色、场景、批次和战斗反馈的开放差异逐项关闭或记录为独立引擎节点。
- 编辑器性能数据真实、可复现、没有靠降低画质或删对象通过。
- 每个已关闭节点都有测试、真实截图、统计、提交和远程分支记录。
- P9 完成以前，所有 PC、手机、HarmonyOS 和安装器工作保持冻结。


## 10. 2026-12-05 接续顺序

1. 采样节点已完成。编辑器冷导入先完成资产刷新并确认项目打开阶段结束，再进入 Play。D3D12 在原生 1280×720 下分别采集旧采样和 Unity 采样配置。证据见 [P3 纹理采样](../evidence/replan/p3-sampler-assets-20261205/README.md)。
2. 角色 close/mid 机位及五张头发贴图的 Unity 源 Alpha 已验收。引擎按着色器能力选择蒙皮调色板，支持实例的 Standard 走图集，StandardAnisotropic 使用独立行。继续核对 Windows 后端头发 PBR 和 Unity 透明多遍。见 [机位](../evidence/replan/p2-role-fixture-orientation-20261205/README.md) 和 [发片](../evidence/replan/p3-hair-alpha-20261205/README.md)。
3. 不透明剔除节点已验收 84 个材质。D3D12 四机位 GameView 与 Vulkan 逐 Draw 记录见 [场景剔除](../evidence/replan/p4-opaque-scene-culling/README.md)。继续验收 `sub/sanguo-terrain-atlas` 的地形 Index、Blend、局部 XZ 平铺、近远 LOD 与原有 Standard pass。
4. 引擎 `main` 统一检查线性 EXR 光照图的 UV 模式解码、每实例 ST 和岩体缺失的烘焙 UV 数据。用区分 UV0、UV2 的色块和不同 ST 的两个实例，分别验证 Forward、GBuffer 与批处理行为。方向图和 ShadowMask 仍按 P4 的场景证据逐项处理。
5. 保持 P5/P6 跨 Pass 验收、P7 帧时间与内存预算、P8 效果/音频完整性及 P9 终验。P10 仍以 P9 通过为前置条件。
