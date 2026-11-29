# 三国桃园 XEngine 编辑器优先移植 Demo 计划（v8）

- 日期：2026-11-30
- 状态：执行中
- 子模块：SanGuoXEngine/
- Unity 源工程：F:\jws2\client（Unity 2022.3.62f3，只读）
- 主验收面：XEngine Editor Play / GameView
- 关联资料：docs/plans/2026-11-26-sanguo-taoyuan-port-plan.md、docs/plans/2026-11-27-m4-handoff-codex.md、docs/plans/2026-11-29-sanguo-taoyuan-editor-first-port-plan-v7.md

## 1. 目标和非目标

### 1.1 目标

1. 在 XEngine 编辑器中打开 Assets/Scenes/TaoYuanBattle.scene，进入 Play 后保持可辨认的桃园场景、五位英雄、吕布和首波敌人。
2. 角色脸部、头发、武器、服装纹理和场景岩体、桥面、树叶、地面纹理在 100% GameView 像素下清晰，Unity 与 XEngine 使用同一机位、同一时间点和同一质量配置进行对照。
3. GameObject.IsStatic 在运行时直接参与场景级动态批处理。静态对象按材质状态、Mesh、LOD、Lightmap ST、渲染 Pass 和空间块组成可剔除的批次，不把整场焊成不可剔除的大 Mesh。
4. 相同 Mesh、材质状态和 Pass 的移动对象优先走 GPU Instancing。跨 Mesh CPU 动态合批只在顶点布局、索引、Lightmap、透明排序、深度、阴影和资源生命周期都兼容时启用。
5. 编辑器 D3D12 主配置达到 60 FPS 目标。无法一次达到时，必须留下按阶段拆解的 CPU、GPU、Present、GC 证据，继续按瓶颈节点推进，不能用降低分辨率、删逻辑敌人或关闭正确性 Pass 伪造达标。
6. 每个功能模块按“实现、测试、真实编辑器截图和 runtime_stats、子模块 commit/push、父仓库 gitlink”收口，未通过截图门禁的代码保持开放状态。

### 1.2 非目标

- E9 编辑器终验前不做 PC、Android、iOS、HarmonyOS 包、AssetBundle、安装器和平台发布。
- 不把 Unity 商业源工程复制进仓库，不把 Lua 表或运行时 Lua 解释器带入 Demo。
- 不用整类隐藏场景物件、改近裁剪面、拉远相机、锐化或降低材质精度掩盖遮挡、模糊和性能问题。
- 角色蒙皮不进入静态批次。近景角色保持姿态、法线、切线和阴影正确。

## 2. 固定验收配置

- 后端：D3D12 为主，Vulkan 做同机位回归，OpenGL 做启动和最小画面烟测。
- 渲染目标：1920×1080，RenderScale=1.0。
- GameView：1280×720 显示区域，禁止二次低分辨率 RT 放大。
- 场景：Assets/Scenes/TaoYuanBattle.scene。
- 相机：Battle Camera 和 close、mid、panorama 三个固定 fixture。
- 质量：固定质量档、曝光、Tonemap、Bloom、LUT、阴影距离、各向异性和纹理 mip 设置。
- 采样：冷启动一次，批次首帧尖峰单独记录，预热 300 帧后采集 600 帧，重复 3 次。
- 每次结果必须同时保存截图、截图尺寸、RenderScale、机位 JSON、原始 runtime_stats、Frame Debugger 摘要、managed/private memory、GC、CPU P50/P95/P99、GPU frame、present wait 和批次重建次数。

## 3. 当前已知事实和开放问题

### 3.1 已验证事实

- 旧版本 RenderScale=0.67 同时造成角色和场景变软。E1 已恢复到原生分辨率，必须在 v8 E1 回归中锁定。
- 桃园 HDR/EXR 光照图曾被导入成 8 位 Color4b，造成高光量化、白化和低对比。引擎 main 已有 Float4 导入节点，但仍需在 v8 重新确认资产格式、采样和后处理边界。
- Tonemap、Blit、sRGB 和 FlipY 契约已在引擎节点中修复并有 D3D12/Vulkan 证据。后续任何材质或场景修改都必须回归这一契约。
- 当前角色材质仍有 26 个 _Unity_SpecCube 反射引用等待有效 IBL。头发多遍透明、假皮肤和边缘光也仍是材质差异。
- 当前静态注册和同 Mesh Instancing 已有首个探针版本。静态变更仍可能触发全 registry 重建，Frame Debugger 还缺少多实例的源对象 ID 和上传字节摘要。
- 当前 D3D12 budget4 约为 CPU P95 22.87 ms、GPU 6.23 ms、sustained 54.78 FPS。主要成本集中在组件收集、渲染收集、蒙皮、展示体调度和 present wait。
- SanguoActorPresenter.ApplyKernelPose 曾在位置和朝向未变化时重复写 Transform，导致版本递增和缓存失效。已有守门节点，但必须在 v8 的性能节点中重新用真实编辑器验证。
- 战斗逻辑必须保留完整 234 个敌人。展示体数量、远景动画频率、HUD 刷新频率和 VFX 预算可以单独控制。

### 3.2 开放问题

- 天空全景或有效 Cubemap 尚未稳定进入角色 IBL，空 ReflectionProbe 不能作为修复。
- 场景方向光照图和阴影遮罩尚未消费。
- 角色边缘光、假皮肤、头发双遍透明和各向异性仍缺少与 Unity 的材质级对照。
- 静态批次的局部失效、源 Renderer 关联、空间块剔除和实例上传统计未形成完整门禁。
- 编辑器稳态 CPU P95 仍高于 16.6 ms，60 FPS 还未通过。
- M5 完整特效材质、M6 音频和 M7 胜负流程尚未完成。

## 4. 分支、工作树和提交纪律

| 分支 | 范围 | 允许修改 | 验收和落地 |
|---|---|---|---|
| main | XEngine 引擎能力 | HDR/EXR 浮点导入、Tonemap/Blit/sRGB/FlipY、批次统计、局部 registry 失效、RHI | 引擎测试与真实证据后直接 main commit/push |
| sub/sanguo-demo-rebuild | 子模块整合和计划 | SanGuoXEngine/Assets、Tools、子模块 docs | 每个节点独立 commit/push，父仓库只更新已验收 gitlink |
| sub/sanguo-role-clarity | 角色纹理、mip、材质、LOD、IBL | 角色导出器、Prefab 生成器、角色配置和测试 | 五角色加吕布四向近景截图后合入 |
| sub/sanguo-scene-fixture | 桃园机位、遮挡和 Unity/XEngine 对照 | fixture 配置、相机、对照工具 | 保留遮挡对象清单和屏幕坐标证据 |
| sub/sanguo-battle-perf | 编辑器性能和展示体 | 战斗驱动器、展示预算、动画更新和性能探针 | 234 逻辑敌人不变，D3D12 600 帧证据 |
| sub/sanguo-batch-evidence | 子模块批次采集和回归 | 采集脚本、Frame Debugger 摘要、文档 | 只负责证据，不复制引擎批处理实现 |

规则如下：

- 每个 writer 使用独立 worktree，不共享脏工作树。
- 子模块 commit 标题必须是 [feat]sanguo port function + 简介。
- 引擎节点必须在 XEngine main，标题使用 [feat]xxx function + 简介。
- 只暂存本节点路径。父仓库已有无关脏文件不得 stash、reset 或回滚。
- 子模块先推送自己的 commit，再在父仓库暂存 gitlink 并单独提交。
- 网络推送失败等待后重试，不强推任何分支。

## 5. 节点总览和依赖

| 节点 | 名称 | 依赖 | 状态 |
|---|---|---|---|
| V0 | 编辑器基线、证据协议和资产清单 | 无 | 重新固化 |
| V1 | 原生分辨率和输出链路 | V0 | 已有修复，重新验收 |
| V2 | 角色清晰度、材质和 IBL | V1 | 开放 |
| V3 | 场景 HDR、天空、光照图和后处理 | V1 | 部分完成，开放 |
| V4 | 桃园机位、遮挡和场景保真 | V1、V3 | 首个版本已有，需回归 |
| V5 | Static 标记运行时动态批处理 | V3、V4 | 首个版本已有，需升级 |
| V6 | GPU Instancing、动态合批和批次可观测性 | V5 | 首个版本已有，需补局部失效 |
| V7 | 编辑器 CPU、蒙皮、展示体、HUD 和内存 | V5、V6 | 60 FPS 未通过 |
| V8 | 战斗反馈、VFX、音频、交互 | V2、V3、V7 | 进行中 |
| V9 | 编辑器终验 | V2–V8 | 未开始 |
| V10 | 出包解冻和平台计划 | V9 | 冻结 |

## 6. 逐节点执行计划

### V0 编辑器基线和证据协议

- 创建固定机位 JSON 和战斗时刻 JSON，统一 close、mid、panorama、battle 四个 fixture。
- 检查 Unity 参考图来源、XEngine GameView 截图来源和运行时统计是否来自同一次 Play。
- 建立清晰度指标：PNG 尺寸、边缘梯度、角色脸部和武器 ROI、地面和岩体 ROI、Unity/XEngine MAE。
- 建立性能指标：draw、instanced draw、static/dynamic groups、实例数、源 Renderer 回退数、registry rebuild、实例上传字节、CPU/GPU、present wait、GC、内存。
- 建立结果 JSON schema，缺少任一字段的采样不能进入“通过”。

门禁：同一采样同时有截图和 stats，100% 像素检查通过，冷启动、批次首建和稳态分开报告。

### V1 原生分辨率和输出链路

- Battle driver 和 Capture Studio 固定 RenderScale=1.0。
- 验证相机 RT、GameView surface、最终 Blit、截图回读和 PNG 编码的尺寸链。
- D3D12、Vulkan 分别验证 sRGB、行序和最终输出尺寸。

门禁：surfaceWidth/surfaceHeight、RT、PNG 尺寸按预期对应，角色脸部、武器轮廓、岩体纹理和地面纹理梯度不低于 native-resolution 基线，不使用锐化、近裁剪面或材质曝光掩盖低分辨率。

### V2 角色清晰度、材质和 IBL

- 对五位英雄和吕布逐个列出 Mesh、材质实例、贴图尺寸、mip 数、过滤、各向异性、压缩、法线、金属度、AO、光滑度和发光贴图。
- 修复 Cubemap 导出不丢失问题，记录 textureKind=Cubemap、GUID、清单和显式降级原因。
- 优先实现有效天空 IBL 或可验证的 Panorama→Cubemap 资产链。禁止把空 ReflectionProbe 当作 IBL。
- 近景固定最高 LOD，中远景记录实际 LOD。头发双面、alpha clip、法线和阴影单独截图。
- 中性光照台和桃园光照各采集一次，避免用环境光差异掩盖贴图错误。

门禁：五角色和吕布四向近景在 Unity/XEngine 并排图上可以核对脸部、头发、武器和服装纹理，JSON 中记录纹理和 mip 选择，节点不得引入每帧持续分配，IBL 统计显示有效 Cubemap/天空采样。

### V3 场景 HDR、天空、光照图和后处理

- EXR/HDR 保留 Float4 或受控线性浮点格式，普通 PNG/JPG 继续使用 8 位路径。
- 明确光照图线性采样、曝光、RGBM/EXR 解码、mip、方向图和阴影遮罩边界。
- Tonemap、Bloom、LUT 和无后处理四种模式分别截图。
- 处理全景天空、SpeedTree、环境材质和远景白化。任何偏色、上下翻转和白化都独立记录。

门禁：HDR 单测证明大于 1.0 的值未被量化，地面、岩体、桥面、树叶和天空近/中/远机位对照通过，D3D12 与 Vulkan 色彩方向一致，OpenGL 至少启动和画面不翻转。

### V4 桃园机位、遮挡和场景保真

- 保留 Unity close/mid/panorama 的位置、目标点、FOV、裁剪面和 CullingMask。
- 标注前景岩体的路径、包围盒、深度和遮挡比例。
- 通过可逆 fixture 修正展示机位。不得隐藏整类岩体和修改源场景结构。
- 记录英雄、吕布、首波敌人、桥面、地平线和关键地标的屏幕坐标。

门禁：固定机位同帧看到四英雄、吕布/首波敌人和关键地标，对照报告列出每个遮挡对象及其在 Unity/XEngine 中的深度关系，取景调整不改变场景物件数量和静态标记。

### V5 Static 标记运行时动态批处理

- Play 首帧收集 IsStatic=true 的 MeshRenderer，建立 StaticBatchRegistry。
- 兼容键包含 Mesh、子网格、顶点布局、材质/Shader Pass、PropertyState、透明/双面、Layer、RenderingLayer、ShadowCaster、Lightmap 页和 ST、GI、LOD、64 m 空间块。
- 以空间块执行视锥剔除和实例数据上传。单例也走 proxy，兼容组达到两个实例时发实例化 draw。
- 保存源 GameObject ID、Renderer ID、AABB、实例 Transform、资源版本和 LOD 状态。
- Transform、材质、Lightmap、LOD 或资源卸载变化只使受影响组失效。静态对象移动不得让整场 registry 重建。
- 原始 Renderer 不得与 proxy 重复提交。

门禁：静态对象 draw 不重复，静态批次画面与逐 Renderer 路径像素一致，Frame Debugger 可追溯 instanced draw 的源对象和有效实例数，静态局部修改只增加局部 rebuild 次数，D3D12/Vulkan 统计语义一致。

### V6 GPU Instancing、动态合批和可观测性

- 树、石块、围栏、旗帜、火把、公告板、重复 VFX 和相同敌人 Mesh 优先 GPU Instancing。
- 动态对象使用独立缓存。移动对象只标记对应动态组，不能污染静态 registry。
- 跨 Mesh CPU 动态合批只有在所有几何、材质、Lightmap、透明排序、Depth/Motion/Picking/ShadowCaster Pass 和资源生命周期等价时启用。
- 实例数据携带 Model、颜色/受击参数、LOD、Lightmap ST/GI 和源调试 ID。
- UpdateBuffer 和 DrawIndexedInstanced 使用同一有序命令流。池化容量不能代替有效 InstanceCount。
- runtime_stats 和 Frame Debugger 同时记录 static/dynamic group、instance、instanced draw、fallback、剔除、上传和批次构建时间。

门禁：动态物件移动不重建静态组，InstanceCount 与可见对象数一致，颜色、UV、深度、阴影和透明排序与未批处理路径一致，长时间 Play 不出现实例池或资源引用增长。

### V7 编辑器 CPU、蒙皮、展示体、HUD 和内存

- 将静态 MeshRenderer 收集、动态缓存、SkinnedPaletteAtlas、HUD、粒子和 Present 拆成可观测阶段。
- 保留 234 个逻辑敌人。展示体预算独立控制，近景角色保持高质量蒙皮，中远景降低动画更新频率。
- Transform 只在位置、朝向或缩放变化时写入。
- HUD 百分比和伤害数字只在值变化或固定刷新频率到达时写入。
- 消除每命中日志、每帧批次重建、数组租借未归还和重复材质代理。
- 记录 10 分钟连续 Play、重复进入/退出 Play 的 managed live、private、GC、资源实例和 cache 命中率。

门禁：首选 CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms、sustained FPS ≥ 60。未达到时必须报告组件收集、渲染收集、蒙皮、Present、GPU、HUD 和展示体的分段贡献并继续修复最大项，不能以删逻辑敌人、关闭阴影/后处理、降低 RenderScale 或隐藏场景物件作为性能修复。

### V8 战斗反馈、VFX、音频和交互

- 接入黄巾兵、吕布基础 Boss、血条、伤害数字、受击、死亡、胜负、重新开始。
- 完成不透明、透明、加法、折射、溶解和拖尾材质分类。
- 接入共享 GPU 命中特效、技能特效和固定战斗音频。
- 验证震屏、顿帧和反馈不会破坏批次或输出链路。

门禁：普攻、技能、受击、死亡、胜负和重新开始都能在 GameView 复现，VFX 不造成持续 GC 峰值，不让静态/角色批次回退到逐 Renderer。

### V9 编辑器终验

- D3D12 三次重复采样，Vulkan 同机位回归，OpenGL 烟测。
- 10 分钟连续 Play，重复进入/退出 Play，资源卸载和重新加载。
- 汇总所有节点截图、stats、测试日志、Unity/XEngine 对照和已知降级。

门禁：V1–V8 证据齐全，所有开放差异有明确列表、影响范围和可接受降级，编辑器中稳定运行后才进入 V10。

### V10 出包解冻

- 根据编辑器终验结果制定 PC、Android、iOS、HarmonyOS 的平台专属预算。
- 复用编辑器已验收资产和渲染配置，分别做包体、启动、内存和 FPS 验收。
- 输出包只作为编辑器验收后的最后节点，不反向改变编辑器基线。

门禁：V9 已通过，平台预算和发布证据独立保存。任一平台回退不能修改已验收的编辑器实现而不重新跑 V9。

## 7. 证据目录和命令

每个节点使用 docs/evidence/replan/<节点>/，至少包含 README.md、commands-*.json、result-*.json、真实编辑器 gameview-*.png、frame-debugger-*.json 以及 unity/ 和 xengine/ 对照截图。

子模块测试：

    Set-Location D:\Engine\XEngine\SanGuoXEngine
    py -3 -m pytest Tools -q
    dotnet test SanGuoXEngine.Tests.csproj --nologo -v q

引擎渲染和批处理测试：

    Set-Location D:\Engine\XEngine
    dotnet build XEngine.Runtime\XEngine.Runtime.csproj -c Release
    dotnet test XEngine.Runtime.Test\XEngine.Runtime.csproj -c Release --filter "FullyQualifiedName~Rhi|ShaderCompiler|HeadlessGraphics|StaticBatch"

真实编辑器统一使用 SanGuoXEngine/Tools/xengine_live/mcp_live.py。离屏测试、旧截图和静态代码扫描只能作为辅助，不得替代真实 GameView 验收。

## 8. 执行顺序

1. 保存并推送本 v8 计划。
2. V0/V1 重新固化编辑器基线和原生分辨率证据。
3. 并行推进 V2 角色材质、V4 场景 fixture、V7 战斗性能三个子模块分支。
4. 引擎 main 依次收口 HDR/IBL、批次源 ID/局部失效和通用统计。每个引擎节点单独测试、截图、commit、push。
5. 每个子模块分支验收后合入 sub/sanguo-demo-rebuild，更新 PORT-STATUS.md 和父仓库 gitlink。
6. 按依赖顺序推进 V5、V6、V8、V9。
7. V9 通过前不构建 PC/手机包。V10 只在编辑器功能和性能全部收口后开始。

## 9. 每节点完成定义

节点只有同时满足以下条件才算完成：

- 代码和资产变更范围符合分支矩阵。
- Python/C# 或引擎针对性测试通过。
- 当前源码启动的真实 XEngine Editor Play 截图已保存。
- 截图与 runtime_stats 来自同一次采样，截图尺寸和配置可追溯。
- Unity 对照或明确的可接受降级已写入 README。
- 子模块 commit 已推送，或引擎 main commit 已推送。
- 父仓库只更新已验收的 SanGuoXEngine gitlink。
- PORT-STATUS.md 与本计划的节点状态一致。

