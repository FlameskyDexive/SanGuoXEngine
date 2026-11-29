# 三国桃园 XEngine 编辑器优先移植 Demo 规划（v7）

- 日期：2026-11-29
- 状态：执行中
- 子模块：`SanGuoXEngine/`
- Unity 源工程：`F:\jws2\client`（Unity 2022.3.62f3，只读）
- 主验收面：XEngine Editor Play / GameView
- 关联文档：`2026-11-26-sanguo-taoyuan-port-plan.md`、`2026-11-27-m4-handoff-codex.md`、`2026-11-29-sanguo-taoyuan-editor-first-port-plan-v6.md`

## 1. 交付顺序和停止条件

第一目标是让桃园 Demo 在 XEngine 编辑器内达到可辨认、可对照、可交互和可持续运行的状态。GameView 是唯一主验收面。PC 包、Android、iOS、HarmonyOS、AssetBundle 和安装器都冻结，直到 E0–E8 编辑器节点全部通过。

主配置固定为 D3D12、1920×1080 原生渲染目标、1280×720 GameView 显示区域、`TaoYuanBattle.scene`、Battle Camera、固定质量档和固定战斗时间窗口。Vulkan 使用相同机位和时间做回归，OpenGL 只做启动、导入和最小画面烟测。每次采集先预热 300 帧，再记录 600 帧，重复 3 次，冷启动、批次构建尖峰和稳态样本分别保存。

任何节点出现以下结果都必须停止并回退到前一个可接受节点：角色或场景变软、白化、UV 错位、上下翻转、阴影 pass 不一致、静态对象源 Renderer 重复提交、动态对象移动触发整场静态重建、资源卸载后批次引用失效、GameView 截图与 `runtime_stats` 无法对应、D3D12 或 Vulkan 黑屏。

每个节点按以下顺序收口：实现 → Python/C# 测试 → 当前源码启动真实编辑器 → GameView 截图 → 原始 `runtime_stats` → Unity/XEngine 对照说明 → 仅暂存本节点文件 → 子模块 commit/push 或引擎 `main` commit/push → 更新父仓库 gitlink。未通过截图验收的代码不能作为完成状态。

## 2. 当前实测基线和问题分层

### 2.1 已确认的清晰度根因

1. **编辑器输出曾以 RenderScale 0.67 渲染**。`Battle` 驱动器和 `SanguoCaptureStudio` 都曾把渲染目标缩小后再放入 GameView。恢复到原生 `RenderScale=1.0` 后，真实 D3D12 GameView 的角色区域梯度约提升 52%，说明这是场景和角色同时变糊的第一直接原因。相关修复已在子模块的原生分辨率节点落盘，但必须保留在 v7 的 E1 回归中。
2. **EXR/HDR 光照图走 Q8/`Color4b` 导入**。桃园光照图在导入时被量化为 8 位，随后按线性 HDR 采样，高亮信息和暗部层次丢失，画面表现为白化、低对比和细节消失。正确修复属于 XEngine `main`，必须让 EXR/HDR 保留 `Float4` 或受控的线性浮点格式。普通 PNG/JPG 继续使用 8 位颜色路径。
3. **后处理输出契约不一致**。Tonemapper 中间 RT、sRGB 标记、shader 内 gamma 编码、最终 Blit 和 D3D12/Vulkan 行序处理没有统一边界。已观察到 Tonemapper 关闭时仍有偏色，关闭 Bloom 后出现上下翻转。这个问题会放大“糊、灰、偏色”的观感，必须单独作为引擎节点修复，不能在场景资产中调曝光掩盖。
4. **角色贴图与 LOD 链路仍需逐项实测**。角色模型已经通过骨骼剪影和姿态导入验证，但近景清晰度还需要确认贴图尺寸、mip 选择、过滤方式、材质实例、LOD 级别、蒙皮路径以及 GameView 的最终采样是否一致。没有实测前不把角色模糊归因于模型或动画。
5. **相机前方静态岩体是可见性问题，不是模糊问题**。close fixture 的近景岩体真实挡住了角色。横移相机会让角色出画，隐藏岩体会挖空桥面。这个问题进入 E2 的取景修正对照，禁止用隐藏整类场景物件代替 Unity 机位。

### 2.2 已确认的性能基线

- E7 默认 D3D12 budget4：`drawCalls=178`、`instancedDrawCalls=96`、`staticBatchGroups=168`、`staticBatchInstances=674`、`dynamicBatchGroups=8`、`dynamicBatchInstances=62`、`cpuFrameTimeP95≈22.87 ms`、`gpuFrameTime≈6.23 ms`、`sustainedFps≈54.78`。
- E4 真实桃园 D3D12 采样：`drawCalls=205`、`instancedDrawCalls=112`、`staticBatchGroups=193`、`staticBatchInstances=770`、`cpuFrameTimeP95≈30.07 ms`、`gpuFrameTime≈7.51 ms`、`sustainedFps≈36.73`。
- 当前主要瓶颈是编辑器 CPU 收集、蒙皮更新、动态缓存构建和 UI/展示体开销，不能只靠减少逻辑敌人数解决。性能优化必须保留完整 234 个逻辑敌人，并单独控制真实展示体、HUD 和远景动画频率。

## 3. 渲染和合批硬契约

### 3.1 Static 标记直接进入运行时批处理

`GameObject.IsStatic=true` 表示当前场景生命周期内 Transform、Mesh、材质状态、光照状态和渲染通道稳定。编辑器 Play 首帧建立场景级 `StaticBatchRegistry`，不要求导入期把桃园焊成一个不可剔除的大 Mesh。

静态注册键至少包含 Mesh、子网格、顶点布局、Material、Shader Pass、PropertyState、透明/双面、Layer、RenderingLayer、ShadowCaster 状态、Lightmap 页、每 Renderer Lightmap ST、GI 模式、当前 LOD 和 64 m 空间块。注册后保存 AABB、实例 Transform、源对象映射和资源版本。

普通帧只做空间块视锥剔除、有效实例数据上传和 `DrawIndexedInstanced`。单例也由静态 proxy 接管，避免每帧组件遍历和材质状态重建，但只有兼容组有两个或更多实例时才发实例化 draw。静态 Transform、材质、Lightmap 或 LOD 变化只使受影响组失效并在下一帧重建。

### 3.2 动态对象和 GPU Instancing

未勾选 Static 的小型 MeshRenderer 使用独立动态缓存。相同 Mesh、相同材质状态、相同 Shader Pass、相同子网格和相同 Lightmap ST 的移动对象优先使用 GPU Instancing。移动只标记对应动态组，不能污染静态组。

树、石块、围栏、旗帜、火把、公告板、重复 VFX 和相同敌人模型是第一批实例化对象。实例数据至少携带 Model、颜色/受击参数、LOD、Lightmap ST/GI 数据和调试源 ID。`UpdateBuffer` 与 `DrawIndexedInstanced` 必须在同一有序命令流，池化数组必须携带有效 `InstanceCount`，不能把租用容量当绘制数量。

跨 Mesh CPU 动态合批只在顶点布局、索引宽度、Lightmap UV/ST、材质属性、透明排序、Depth/Motion/Picking/ShadowCaster pass 和资源生命周期全部等价时启用。任何颜色、UV、深度、阴影或透明排序差异都回退到同 Mesh Instancing 或逐 Renderer。draw 数下降不能作为画面正确性的替代证据。

角色蒙皮不进入静态批次。近景英雄和 Boss 使用高质量 GPU 蒙皮，中景相同 Mesh/材质/动画状态使用骨骼调色板实例，远景降低动画更新频率并切换低 LOD。不同姿态、阴影和受击参数必须在同一批次策略下验证。

### 3.3 必须观测的统计

`runtime_stats` 和 Frame Debugger 必须同时记录 `staticBatchGroups`、`staticBatchInstances`、`dynamicBatchGroups`、`dynamicBatchInstances`、`instancedDrawCalls`、源 Renderer 回退数量、registry rebuild 次数、实例上传字节、空间块剔除数量、批次构建耗时、CPU P50/P95/P99、GPU frame、GC、managed/private memory 和长期增量。

## 4. 分支和节点矩阵

| 分支 | 范围 | 允许修改 | 收口方式 |
|---|---|---|---|
| `main` | XEngine 引擎能力 | HDR/EXR 浮点导入、Tonemap/Blit/sRGB/FlipY、通用 RenderStats 和渲染后端 | 引擎测试 + D3D12/Vulkan 证据后直接 `main` commit/push |
| `sub/sanguo-demo-rebuild` | 桃园场景、角色、战斗和编辑器验收脚本 | `SanGuoXEngine/Assets`、`Tools`、子模块 `docs` | 子模块节点 commit/push，父仓库最后更新 gitlink |
| `sub/sanguo-blur-gameview` | GameView 原生分辨率链路 | `Assets/Scripts/Battle/SanguoBattleDriver.cs` | 单节点截图和 stats，通过后合入子模块主线 |
| `sub/sanguo-blur-texture` | 捕获路径原始分辨率 | `Assets/Editor/Sanguo/SanguoCaptureStudio.cs` | 单节点截图和 PNG 尺寸/梯度证据，通过后合入子模块主线 |
| `sub/sanguo-role-clarity` | 角色贴图、mip、过滤、LOD、材质实例和近景质量 | 角色导入器、Prefab 生成器、角色配置和测试 | 不触碰引擎源码，角色四向截图通过后合入 |
| `sub/sanguo-scene-fixture` | 桃园机位、遮挡和 Unity/XEngine 取景对齐 | 场景 fixture、相机、对照工具 | 不隐藏整类物件，必须保留同机位遮挡证据 |
| `sub/sanguo-battle-perf` | 展示体预算、CPU 收集、HUD 和动画更新频率 | 战斗驱动器、展示预算、性能探针 | 保留 234 逻辑敌人，编辑器稳态证据后合入 |

每个分支只能修改自己的范围。引擎能力不能通过子模块 workaround 永久绕开，子模块不能把未验收的引擎改动复制一份伪装成资产修复。

## 5. 详细节点计划

### E0 编辑器基线和证据协议

**工作**

- 固定 D3D12、原生 1920×1080 target、1280×720 GameView、质量档、Battle Camera 和战斗时间。
- 记录 RenderScale、RT 尺寸、最终 PNG 尺寸、截图梯度、`runtime_stats`、Frame Debugger 摘要、managed/private memory。
- 建立近景角色、桃园中景、桃园全景、战斗默认四套 fixture，并保存 Unity 参考截图和机位 JSON。

**门禁**

- 截图与 stats 来自同一次真实 Play。
- 角色五官、武器边缘、岩体纹理和地面纹理可以在 100% 像素查看，不接受只看缩略图。
- 报告冷启动、批次首次构建和稳态三组数据。

### E1 GameView 原生分辨率和输出链路

**工作**

- 固定编辑器 Play 和 `SanguoCaptureStudio` 的 RenderScale=1.0，禁止二次缩小后放大。
- 检查 GameView panel、相机 RT、最终 Blit、截图回读和 PNG 编码的尺寸链路。
- D3D12、Vulkan 分别验证行序、sRGB 标记和最终输出尺寸。

**门禁**

- 角色近景和场景近景的梯度不低于 native-resolution 基线。
- 输出尺寸、RT 尺寸和 `surfaceWidth/surfaceHeight` 一致，不能用后处理或锐化掩盖低分辨率。

### E2 角色清晰度和材质保真

**工作**

- 对五位英雄和吕布逐个检查原始贴图尺寸、mip 数、过滤模式、各向异性、纹理压缩、材质实例和 `_MainTex/_NormalTex/_SurfaceTex/_EmissionTex` 绑定。
- 近景固定强制最高角色 LOD，中景和远景分别记录实际 LOD。确认角色不会误用低 LOD、低分辨率派生图或错误的 mip bias。
- 角色材质先用中性光照台验证纹理和法线，再进入桃园光照。头发双面、alpha 测试、法线、金属度、AO、光滑度和武器反射分别截图。
- 对蒙皮网格使用不同姿态验证位置、法线、切线、运动矢量和阴影，不得只用绑定姿态。

**门禁**

- 五位英雄和吕布的近景脸部、头发、武器、服装纹理在 Unity/XEngine 并排图上逐项可核对。
- 角色纹理尺寸和 mip 选择写入 JSON，发现错误回退到资产/导入器修复，不通过相机拉近掩饰。
- 角色清晰度回归不得增加每帧持续分配。

**E2 当前状态（2026-11-29）**

- 已完成五角色 D3D12 真实编辑器离屏近景复验，资源绑定、模型节点、蒙皮与 mip/过滤审计无新错误。证据在 `docs/evidence/replan/e2-role-fidelity-20261129/`。
- 当前逐像素 MAE 为 0.023–0.045，XEngine 亮度比 Unity 低约 3%–15%。差异集中在 IBL、角色边缘光/假皮肤和头发多遍透明叠加，继续由后续角色材质节点处理。

**E2-A 当前状态（2026-11-30）**

- 已修复 Unity hero exporter 对 TexEnv 的 Cubemap 静默丢失。导出 JSON 记录 `textureKind=Cubemap`、Cubemap GUID 和独立 `cubemaps` 清单，mapper 对 `_Unity_SpecCube` 输出显式降级说明。Tools 测试 109/109、材质映射测试 12/12 通过。
- 26/26 基础角色材质仍待引擎侧 IBL 绑定。当前 TaoYuanBattle 真实 D3D12 Play 没有 ReflectionProbe/Cubemap，角色反射、假皮肤、边缘光和头发多遍透明仍开放。证据在 `docs/evidence/replan/e2-cubemap-audit-20261130/`。

### E3 场景清晰度、光照图和环境材质

**工作**

- 在 XEngine `main` 上把 EXR/HDR 导入从 Q8/`Color4b` 改为保留线性浮点的 `Float4` 或等价格式。普通 PNG/JPG 继续走 8 位颜色路径。
- 明确 lightmap 采样处的线性空间、曝光、RGBM/EXR 解码和 mip 行为。保留 Unity 的 `lightmapIndex`、`lightmapScaleOffset` 和第二 UV。
- 逐后端修复 Tonemapper 中间 RT、shader gamma、RT sRGB、最终 Blit 和 FlipY 的单一编码边界。Tonemapper、Bloom、LUT 和无后处理四种模式都要有截图。
- 继续处理方向光照图、阴影遮罩、天空全景、SpeedTree 和环境材质。远景白化、绿偏、上下翻转必须有独立复现和关闭项。

**E3b 当前状态（2026-11-29）**

- 已完成并推送引擎节点 `807b9f3d4`。Tonemapper 使用硬件 sRGB LDR 中间目标，最终普通 UNORM GameView 目标由 Blit 显式编码一次，D3D12 HDR 行序和 Vulkan 回归已通过。
- 真实证据：`docs/evidence/replan/e3b-tonemap-contract-20261129/`。D3D12/Vulkan 均为 `imageEffects=2`、`postFxSubmissions=2`，颜色传输、Paper、GameView capture 和行序测试全部通过。

**门禁**

- HDR/EXR 浮点数据单元测试验证高于 1.0 的值不被量化，普通颜色图仍保持旧格式和像素值。
- Unity/XEngine 的地面、岩体、桥面、树叶和天空在近/中/远三机位逐项对照。
- D3D12 与 Vulkan 的色彩方向一致，OpenGL 至少无崩溃和上下翻转。

### E4 桃园机位和遮挡对齐

**工作**

- 保留 Unity close/mid/panorama fixture 的相机位置、目标点、FOV、裁剪面和 CullingMask。
- 对 close fixture 标注前景岩体的空间关系和遮挡深度。用可逆的相机 fixture 修正展示机位，不隐藏整类岩体，不修改源场景结构。
- 记录角色可见性、地面接触、天空地平线和关键地标的屏幕坐标。

**门禁**

- 四英雄、吕布/首波敌人和关键桃园地标在固定机位同帧可见。
- 任何相机修正都要提供 Unity/XEngine 对照和遮挡对象清单。

### E5 静态批处理、动态合批和 GPU Instancing

**工作**

- 让静态场景对象在编辑器 Play 首帧进入 `StaticBatchRegistry`，按兼容状态、空间块和 LOD 组批。
- 让重复树、岩体、栏杆、旗帜、公告板、VFX 和相同敌人进入 GPU Instancing。动态同 Mesh 对象进入动态缓存。
- 补齐 Transform、材质、Lightmap、LOD、对象定位、SceneView 过滤、资源卸载和不可读 Mesh 回退测试。
- Frame Debugger 标记每个 instanced draw 的源对象和有效实例数。

**门禁**

- 静态对象不重复提交，动态对象移动不重建整场静态组。
- 同机位画面、UV、深度、阴影和透明排序与未批处理路径一致。
- D3D12 稳态不低于 E0，Vulkan 批次和实例语义一致，长期运行无实例池增长。

### E6 编辑器 CPU、蒙皮和内存性能

**工作**

- 将场景静态 MeshRenderer 收集、动态缓存、SkinnedPaletteAtlas、HUD 更新和粒子更新拆成可观测阶段。
- 保留 234 个逻辑敌人，默认展示体预算独立控制。远景敌人降低动画频率和更新频率，中近景角色保持姿态正确。
- 去除每命中日志、每帧 HUD 重写、每帧批次重建和数组租借未归还。测量 managed live、private、GC 和长期 Play。

**门禁**

- 编辑器 D3D12 主门槛：稳态 CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms、sustained FPS ≥ 60。无法达到时必须保留完整分段证据，不能用降低分辨率、隐藏逻辑敌人或关闭正确性 pass 冒充通过。
- 默认战斗展示保留完整模拟，角色、阴影、HUD 和 VFX 的降级必须按距离和预算可解释。
- 重复进入/退出 Play 后 private、managed live 和资源实例数不持续增长。

**E6-A 当前状态（2026-11-30）**

- 已收口动态 `MeshRenderer` 空材质缓存回归。场景中无材质槽的动态 MeshRenderer 不再每帧重复构建空代理，材质数量变化仍会通过签名使缓存失效。
- Release `StaticBatchingTests` 12/12 通过。真实 D3D12 Play 样本中 `dynamicCollectionCacheBuilds=0`、`dynamicCollectionCacheHits=180`，静态批次和画面统计保持一致。证据在 `docs/evidence/replan/e6-dynamic-cache-empty-slots/`。
- E6 的 60 FPS 门禁仍开放。下一项处理仅 Transform 变化时的动态代理更新和展示体/presenter 调度，不能把本节点的缓存收敛当作完整性能门禁通过。
- 已完成 presenter 姿态写入守门。位置和 yaw 不变时不再写根 Transform，600 帧 D3D12 探针记录 `dynamicCollectionCacheBuilds=0`、`dynamicCollectionCacheHits=180`，并保存了 `SanguoPerf` 分配与 Gen0 数据。证据在 `docs/evidence/replan/e6-presenter-transform-guard/`。本节点仍不关闭 60 FPS 门禁。

### E7 战斗反馈、特效、音频和交互

**工作**

- 接入真实黄巾兵、吕布基础 Boss、血条、伤害数字、受击、顿帧、震屏、命中特效和技能音频。
- 完整特效材质按不透明、透明、加法、折射、溶解和拖尾分类；每类绑定正确的颜色空间和深度状态。
- 角色、环境和 VFX 的清晰度回归必须在同一后处理配置下进行。

**门禁**

- 普攻、技能、受击、死亡、胜负和重新开始均可在 GameView 内复现。
- 特效不会让静态批次、角色批次或输出链路重新变糊，且没有持续 GC 峰值。

### E8 编辑器终验和出包解冻

**工作**

- 通过 D3D12 3 次重复、Vulkan 回归、OpenGL 烟测、10 分钟连续 Play、重复进入/退出 Play 和完整证据审查。
- 冻结编辑器资源和运行配置，生成 PC/手机包计划和平台专属性能预算。

**门禁**

- E0–E7 证据完整，所有开放差异有明确列表和用户可接受的降级。
- 只有此节点通过后才允许构建和验收 PC 包、Android、iOS、HarmonyOS 包。

## 6. 测试和证据目录

子模块测试：

```powershell
Set-Location D:\Engine\XEngine\SanGuoXEngine
py -3 -m pytest Tools -q
dotnet test SanGuoXEngine.Tests.csproj --nologo -v q
```

引擎渲染节点：

```powershell
Set-Location D:\Engine\XEngine
dotnet build XEngine.Runtime\XEngine.Runtime.csproj -c Release
dotnet test XEngine.Runtime.Test\XEngine.Runtime.Test.csproj -c Release --filter "FullyQualifiedName~Rhi|FullyQualifiedName~ShaderCompiler|FullyQualifiedName~HeadlessGraphics"
```

实时编辑器统一使用 `SanGuoXEngine/Tools/xengine_live/mcp_live.py`。每个节点将命令、原始结果、截图、Unity 对照和 README 放入 `SanGuoXEngine/docs/evidence/replan/<节点>/`。证据文件必须记录 backend、surface 尺寸、RenderScale、机位、战斗时刻、预热帧数、采集帧数、draw、instanced draw、CPU/GPU frame、GC 和内存。

## 7. 预计提交顺序

1. 子模块 E1 原生 GameView/捕获分辨率回归。
2. 引擎 `main` E3a EXR/HDR 浮点导入，测试和桃园 GameView 对照通过后提交。
3. 引擎 `main` E3b Tonemap/Blit/sRGB/FlipY 契约，D3D12/Vulkan 对照通过后提交。
4. 子模块 E2 角色清晰度与材质保真。
5. 子模块 E4 桃园机位和遮挡对齐。
6. 子模块 E5 静态批处理、动态合批和 GPU Instancing。
7. 子模块 E6 编辑器 CPU、蒙皮、HUD 和内存性能。
8. 子模块 E7 特效、音频和战斗交互。
9. 子模块 E8 编辑器终验通过后，才解冻 PC/手机包。

每个提交只包含一个节点。父仓库只记录已经推送并通过截图验收的子模块 SHA。与本计划相关的旧基线、旧机位、低 RenderScale 截图继续保留为历史证据，不得作为当前通过结论。

