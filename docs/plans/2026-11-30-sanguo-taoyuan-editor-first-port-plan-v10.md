# 三国桃园 XEngine 编辑器优先移植 Demo 执行计划（v10）

- 日期：2026-11-30
- 状态：当前执行基线
- 子模块：`SanGuoXEngine/`
- Unity 源工程：`F:\jws2\client`（Unity 2022.3.62f3，只读）
- 第一验收面：XEngine Editor 的真实 Play / GameView
- 最后验收面：PC、手机和安装器包
- 前置资料：
  - `docs/plans/2026-11-26-sanguo-taoyuan-port-plan.md`
  - `docs/plans/2026-11-27-m4-handoff-codex.md`
  - `docs/plans/2026-11-30-sanguo-taoyuan-editor-first-port-plan-v9.md`

## 1. 目标

在 XEngine 编辑器中完成一个可反复运行的桃园吕布战 Demo，保证角色、场景、战斗反馈和编辑器性能都达到可继续打磨的基线。编辑器验收结束以前不制作任何 PC、手机、HarmonyOS、AssetBundle 或安装器包。

必须保留的内容包括桃园场景、四位英雄、吕布、黄巾小兵、234 个逻辑敌人、Unity 场景对象层级、LOD、光照图引用、静态标记、战斗相机和输入入口。为了性能可以限制远景展示体或降低远景动画更新频率，但不能删除逻辑对象、隐藏整类场景物件或降低质量设置来制造帧率。

## 2. 当前问题基线

### 2.1 清晰度

- GameView 默认 Free Aspect 会按面板逻辑尺寸建立约 1091×549 的渲染目标，再缩放到宿主窗口。`surfaceWidth=1920` 只代表宿主 surface，不能证明实际相机 RT 是 1920×1080。
- 历史 `RenderScale=0.67` 会同时让角色和场景发糊。修复必须验证渲染目标、最终 Blit、sRGB、FlipY 和 PNG 回读尺寸一致，不能用锐化或拉近相机掩盖问题。
- 首次导入期间部分材质的 `Res=null` 会短暂产生灰白或低细节画面。截图必须等待导入缓存稳定，并记录等待时间。
- 桃园光照图曾经过 8 位 Color4b 量化，导致高光和远景白化。Float4 导入、Tonemap、Blit 和颜色传输契约要在实时 GameView 中重新复核。

### 2.2 性能

- 当前 D3D12 长时间基线约 40 FPS，CPU P95 约 27 ms，编辑器 Play 仍未达到 60 FPS。
- 目标是编辑器稳态 CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms、Present wait 不成为长期主项、稳态 FPS ≥ 60。每项不达标都要按阶段计时继续收敛，不能降低 RenderScale、关闭正确性 Pass、删敌人或隐藏场景对象。
- 静态场景物件勾选 `IsStatic` 后，运行时直接进入场景级动态批处理。批处理必须可剔除、可局部失效并可追溯源 Renderer。
- 相同 Mesh、材质状态和 Pass 的移动物件优先 GPU Instancing。跨 Mesh 的 CPU 动态合批只在几何、材质、深度、透明排序、阴影、拾取和生命周期全部兼容时启用。

## 3. 完成定义

一个节点只有同时满足以下条件才算完成：

1. 代码、资产和证据只修改该节点允许的路径。
2. 针对性的 Python、C# 或引擎测试通过。
3. 使用当前源码构建的 XEngine Editor 真实进入 Play，在 GameView 保存截图。
4. 截图和 `runtime_stats` 来自同一次采样，记录后端、分辨率、RenderScale、机位、质量档、帧区间和缓存状态。
5. Unity 对照图或明确的可接受差异写入该节点 README。
6. 子模块节点完成 `git commit` 和 `git push`，引擎缺口在 XEngine `main` 单独提交和推送。
7. `PORT-STATUS.md`、证据目录和计划状态一致。
8. 父仓库只记录已经测试和接受的 `SanGuoXEngine` gitlink，不带入其他脏改动。

单元测试、离屏渲染、静态扫描和旧截图都是辅助证据，不能单独关闭节点。

## 4. 固定验收配置

- D3D12 是主后端，Vulkan 做相同机位回归，OpenGL 做启动和最小画面烟测。
- 编辑器默认 GameView 为 **HD 1280×720**，内部 RT 与可见 GameView 使用同一尺寸，`RenderScale=1.0`，禁止低分辨率 RT 再放大。
- GameView 可见显示链单独记录面板逻辑尺寸、DPI/backing scale、content display rect、effective zoom 和纹理采样过滤。`runtime_screenshot` 的原始 1280×720 PNG 不能替代可见面板验收；清晰度采样必须包含 auto-fit、1.0x 和整数 Point 过滤对照。
- 1920×1080 只作为独立清晰度参考采样，不作为编辑器 60 FPS 门禁。
- 场景为 `Assets/Scenes/TaoYuanBattle.scene`，固定 `close`、`mid`、`panorama`、`battle` 四个机位。
- 固定曝光、Tonemap、Bloom、LUT、阴影距离、各向异性、纹理 mip 和相机 near/far。桃园场景使用能覆盖约 500 m 的远裁剪面。
- 采样先冷启动一次，批次首次构建单独记录，预热 300 帧后采集 600 帧，重复 3 次。另做 10 分钟连续 Play 和重复进入/退出 Play。
- 保留 234 个逻辑敌人。展示体预算、远景动画更新频率和 HUD 更新频率单独记录。

每个结果至少保存截图尺寸、GameView surface、内部 RT、RenderScale、机位 JSON、原始 `runtime_stats`、Frame Debugger 摘要、CPU P50/P95/P99、GPU、Present wait、GC、managed/private memory、批次构建次数、实例上传字节和资源缓存状态。

## 5. 分支和工作树

每个 writer 使用独立 worktree。子模块分支只修改 `SanGuoXEngine` 内的非引擎路径。引擎能力不能混入子模块分支。

| 分支 | 工作范围 | 当前用途 |
|---|---|---|
| `sub/sanguo-demo-rebuild` | 计划、状态、已验收节点整合 | 当前整合分支 |
| `sub/sanguo-blur-gameview` | GameView surface、RT、Blit、截图链 | 已有根因修复，等待当前源码复验 |
| `sub/sanguo-blur-rootcause` | 模糊根因与长期基线审计 | 已完成根因证据，保留审计结果 |
| `sub/sanguo-blur-texture` | 纹理导入、mip、过滤、材质采样 | 角色和场景近景复验 |
| `sub/sanguo-role-ibl` | 角色 Cubemap、IBL、头发和材质 | 已完成首轮元数据，等待有效 IBL 和视觉门禁 |
| `sub/sanguo-scene-fixture` | 桃园机位、遮挡、地标和 Unity 对照 | 固定机位回归 |
| `sub/sanguo-batch-evidence` | Static/Instancing/Frame Debugger 证据工具 | 统计字段和源 ID 追踪 |
| `sub/sanguo-battle-perf` | 展示体、动画间隔、HUD、战斗 CPU | 60 FPS 收敛 |
| `sub/sanguo-vfx-feedback` | 命中特效、技能反馈、后处理 | Play 反馈闭环 |
| `sub/sanguo-audio` | Wwise 事件报告、音频桥接和交互 | 编辑器音频闭环 |

子模块分支完成一个节点后，先在分支内测试、截图、提交、推送，再由整合分支按节点合入。引擎能力节点在 XEngine `main` 测试、截图、提交、推送，不能把引擎源码偷偷放进子模块。

## 6. 节点拆解

### P0 基线和证据协议

**实现**

- 固定四个机位、战斗时刻、Unity 参考质量配置和 XEngine 配置。
- 建立 `docs/evidence/replan/p0-baseline/` 的统一结果 schema，保存 command、result、截图、统计和环境信息。
- 角色 ROI 固定脸部、头发、武器和服装，场景 ROI 固定地面、岩体、桥面、树叶和天空地平线。
- 把冷启动、缓存无效、批次首建、预热稳态、重复 Play 和长时间 Play 分开记录。

**门禁**

同一次采样必须同时有图像和统计，所有关键配置都可追溯。缺失尺寸、后端、RenderScale 或缓存状态的结果不能进入通过目录。

### P1 公共输出链路和清晰度

**实现**

- GameView 默认从 Free Aspect 迁移到 HD 1280×720，确保 surface、相机 RT、最终 Blit 和截图尺寸一致。
- 审计动态分辨率、RT 重建、sRGB 编码、FlipY、PNG 回读和窗口缩放，避免重复降采样。
- 审计 GameView 面板 auto-fit 的二次缩放。固定一组 1.0x 或整数 Point 过滤样本，单独记录可见显示比例与 Linear/Nearest 过滤，避免把面板缩放造成的软化误判成相机或贴图问题。
- 验证角色和场景的真实导入尺寸、mip 数、mip bias、过滤、各向异性、法线格式和压缩。
- 近景验证 LOD 和包围盒不会错误选择低级资源。
- 固定后处理开关，比较无后处理、ACES、Bloom、LUT 四种输出，定位运动模糊或 TAA 类路径。

**门禁**

D3D12 和 Vulkan 的 PNG 都是 1280×720，角色和场景 ROI 的边缘梯度达到 native-resolution 基线。可见 GameView 还必须记录 auto-fit 与 1.0x/整数 Point 对照，确认面板二次缩放不会把合格的 RT 再次显示成软图。模糊原因能够重复复现并由对应链路修复。保留真实 GameView 前后截图。

### P2 角色清晰度、材质和有效 IBL

**实现**

- 为五位英雄和吕布建立 Mesh、材质实例、贴图尺寸、mip、过滤、法线、金属度、AO、光滑度和发光图清单。
- 完成天空或角色 Cubemap 的真实内容链路，记录 GUID、尺寸、mip、采样方向和降级原因。
- 近景固定最高 LOD，验证蒙皮、法线、切线、阴影、头发双面和透明排序。
- 头发透明、边缘光、假皮肤、受击闪白单独列为材质差异，不能用空 ReflectionProbe 代替有效 IBL。

**门禁**

五位英雄和吕布在同一机位四向近景能核对脸部、头发、武器和服装纹理。运行时统计显示实际采样有效天空或 Cubemap，稳态不产生持续分配。

### P3 场景 HDR、天空、光照图和后处理

**实现**

- EXR/HDR 光照图保持 Float4 或受控线性浮点格式，PNG/JPG 继续走 8 位路径。
- 明确光照图线性采样、RGBM/EXR 解码、mip、方向图和阴影遮罩的消费边界。
- 验证天空、SpeedTree、地面、岩体、桥面和粒子在近景、中景、全景的固定 ROI。
- 比较 ACES、Bloom、LUT 对远景白化、地平线和高光的影响。

**门禁**

HDR 单测证明大于 1.0 的值未被量化，D3D12/Vulkan 颜色和行序一致，OpenGL 启动不翻转。方向图和阴影遮罩未消费时必须明确记录为引擎开放缺口。

### P4 桃园机位、遮挡和场景保真

**实现**

- 保留 Unity 的位置、目标点、FOV、裁剪面、CullingMask 和固定战斗时刻。
- 记录前景岩体、道路、桥面、门楼和地平线的屏幕坐标、深度和遮挡比例。
- 解决战斗 FollowCamera 收敛和朝向问题，确保英雄、吕布和首波敌人都能入画。

**门禁**

固定机位能看到四英雄、吕布、首波敌人、道路、桥面、门楼和地平线。修正取景不能改变对象数量、静态标记或逻辑敌人数量。

### P5 Static 运行时动态批处理

**实现**

`IsStatic=true` 的 MeshRenderer 在 Play 首帧进入 `StaticBatchRegistry`。这里的“静态”表示 Transform 和几何拓扑的设计意图，不表示把整场场景永久焊成一个不可剔除的大 Mesh。

- 兼容键至少包含 Mesh、子网格、顶点布局、材质和 Shader Pass、PropertyState、透明/双面、Layer、RenderingLayer、ShadowCaster、Lightmap 页与 ST、GI、LOD 和空间块。
- 每个实例保留源 GameObject ID、Renderer ID、AABB、Transform、资源版本和 LOD 状态。
- 以 64 m 空间块或等价可验证分块建立批次。每帧先对块和实例做视锥剔除，再上传实例数据。
- 单例走 proxy，兼容实例达到两个时转为 instanced draw。源 Renderer 退出提交队列，避免 proxy 和源对象重复绘制。
- Transform、材质、Lightmap、LOD、Layer 或资源卸载变化只使受影响组失效。局部重建不能触发全场 rebuild。
- 需要保留阴影、深度、透明排序、拾取和调试源 ID。角色蒙皮、带独立骨骼调色板的 Renderer 不进入静态批次。

**门禁**

静态路径与逐 Renderer 路径像素一致。静态物件可被剔除，Frame Debugger 能追溯源对象和实例数。移动或修改一个静态物件只产生局部 rebuild，并且 `staticRegistryPartialRebuilds` 增长而 `staticRegistryFullRebuilds` 不增长。

### P6 GPU Instancing、动态合批和批次可观测性

**实现**

- 树、石块、围栏、旗帜、火把、公告板、重复 VFX 和相同敌人 Mesh 优先 GPU Instancing。
- 动态对象使用独立缓存。移动对象只标记对应动态组，不污染静态 registry。
- 跨 Mesh CPU 动态合批只在几何、材质、Lightmap、透明排序、Depth、Motion、Picking 和 ShadowCaster Pass 全部兼容时启用，否则回退逐 Renderer。
- 实例数据携带 Model、颜色或受击参数、LOD、Lightmap ST、GI 和源调试 ID。`UpdateBuffer` 与 `DrawIndexedInstanced` 必须处于同一有序命令流。
- `runtime_stats` 和 Frame Debugger 同时记录 static/dynamic group、instance、instanced draw、fallback、剔除、上传字节、批次构建时间和源 GUID 列表。
- 增加池容量、实例计数和资源引用的上限检查，不能用扩大池子掩盖每帧泄漏。

**门禁**

动态物件移动不重建静态组，`InstanceCount` 等于可见对象数，颜色、UV、深度、阴影和透明排序与未批处理路径一致。长时间 Play 无实例池、材质代理或资源引用增长。

### P7 编辑器高帧率、战斗 CPU 和内存

**实现**

- 将静态收集、动态缓存、SkinnedPaletteAtlas、HUD、粒子、后处理和 Present 分成可观测阶段。
- 近景角色保持高质量蒙皮。中远景只降低动画更新频率，不降低清晰度参考图所需的材质和纹理质量。
- Transform 仅在位置、朝向或缩放变化时写入。HUD 百分比和伤害数字只在变化或固定 30 Hz 节流时写入。
- 移除每命中日志、每帧批次重建、未归还数组租借和重复材质代理。战斗空间查询使用复用的 scratch 和空间哈希。
- 记录 10 分钟连续 Play、重复进入和退出 Play 的 managed、private、GC、资源实例、缓存命中率和 Present wait。

**门禁**

默认 1280×720 编辑器 Play 达到 CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms、稳态 FPS ≥ 60。若任一项未达标，继续按阶段贡献收敛，并保留未通过证据，不能以“降低质量”关闭节点。

### P8 战斗反馈、特效、音频和交互

**实现**

- 接入黄巾兵、吕布基础 Boss、血条、伤害数字、受击、死亡、胜负和重新开始。
- 接入不透明、透明、加法、折射、溶解和拖尾材质分类，完成共享命中特效和技能特效。
- 接入固定战斗音乐、五人 SFX、受击、脚步和怪物音频。Wwise 事件报告和转码状态分开记录。
- 验证震屏、顿帧和反馈不会触发全场批次重建或持续 GC。

**门禁**

普攻、技能、受击、死亡、胜负和重新开始都能在 GameView 复现，音频事件有触发日志，VFX 和音频不破坏批次统计。

### P9 编辑器终验

- D3D12 三次重复采样，Vulkan 同机位回归，OpenGL 烟测。
- 冷启动、批次首建、预热稳态、长时间 Play、重复进入/退出 Play 和资源卸载重载全部通过。
- 汇总所有节点的 Unity/XEngine 对照、截图、统计、测试、开放差异和影响范围。

只有 P1–P8 证据齐全，编辑器稳定运行，清晰度根因关闭，性能数据达到目标或有明确待修复节点时，才能关闭 P9。P10 之前禁止出包。

### P10 出包解冻

P9 通过后，单独制定 PC、Android、iOS、HarmonyOS 的包体、启动、内存、FPS 和资源收集预算。平台回退不能反向改变已经验收的编辑器实现，若改变必须重新触发对应 P1–P9 门禁。

## 7. 引擎能力节点

移植暴露出的引擎缺口必须在 XEngine `main` 单独处理，每个节点遵循“测试 → 真实编辑器截图 → `[feat]xxx function + 简介` 提交 → push”。

1. GameView surface、RT、Tonemap、Blit、sRGB、FlipY 和 HDR 浮点导入回归。
2. StaticBatchRegistry 的源 Renderer、空间块剔除、局部失效和 Frame Debugger 追踪。
3. GPU Instancing 的跨后端实例计数、Lightmap ST、阴影 Pass、资源生命周期和池上限。
4. SkinnedPalette、Present、编辑器收集阶段的 CPU/GPU/分配统计。

## 8. 证据和命令

节点证据统一放在 `docs/evidence/replan/<节点>/`，至少包含 `README.md`、`commands-*.json`、`result-*.json`、真实 GameView PNG、Frame Debugger 摘要、`unity/` 和 `xengine/` 对照图。

```powershell
Set-Location D:\Engine\XEngine\SanGuoXEngine
py -3 -m pytest Tools -q
dotnet test SanGuoXEngine.Tests.csproj --nologo -v q

Set-Location D:\Engine\XEngine
dotnet build XEngine.Runtime\XEngine.Runtime.csproj -c Release
dotnet test XEngine.Runtime.Test\XEngine.Runtime.csproj -c Release --filter "FullyQualifiedName~Rhi|ShaderCompiler|HeadlessGraphics|StaticBatch"
```

真实编辑器统一使用 `SanGuoXEngine/Tools/xengine_live/mcp_live.py`。启动前清理残留 Editor 进程和 `Temp/EditorProject.lock`。进入 Play、等待导入、采样统计、截图和退出必须写在同一份 commands 文件中。离屏结果不能替代 GameView 结果。

## 9. 当前执行顺序

1. 提交并推送本 v10 计划，更新 `PORT-STATUS.md` 的计划指针。
2. 先关闭 P0 和 P1，重新证明 GameView 清晰度根因已经修复。
3. 并行完成 P2 角色材质/IBL、P4 场景 fixture、P6 批次证据、P7 编辑器性能和 P8 特效音频。每个分支一个节点完成后测试、截图、commit、push，再进入该分支下一个节点。
4. 将已验收分支按依赖合入 `sub/sanguo-demo-rebuild`，更新 `PORT-STATUS.md`，再更新父仓库 gitlink。
5. 依次关闭 P3、P5、P6、P7、P8、P9。任何性能或视觉门禁未通过都保持开放并继续修复，不以计划文字代替验收。
6. P9 通过后才进入 P10 出包。

## 10. 当前开放门禁

- GameView HD 1280×720 的当前源码截图和真实 runtime 统计需重新采样，不能沿用旧 Free Aspect 结果。
- 角色 Cubemap 的真实内容、头发多遍透明、假皮肤、边缘光和 Unity 同帧材质对照仍开放。
- 场景方向光照图和阴影遮罩尚未完全消费，远景白化仍需后处理和光照链复验。
- Static 局部失效、源 Renderer 追踪、GPU Instancing 跨后端兼容性和完整 Frame Debugger 证据仍开放。
- 编辑器 CPU/Present 瓶颈尚未达到 60 FPS，必须继续按阶段优化。
- 完整 42 个效果材质、Wwise 转码、吕布胜负流程和重新开始交互仍开放。

