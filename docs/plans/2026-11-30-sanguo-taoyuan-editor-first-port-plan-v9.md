# 三国桃园 XEngine 编辑器优先移植 Demo 执行计划（v9）

- 日期：2026-11-30
- 状态：执行中，作为 v8 的修订执行基线
- 子模块：SanGuoXEngine/
- Unity 源工程：F:\\jws2\\client（Unity 2022.3.62f3，只读）
- 首要验收面：XEngine Editor Play / GameView
- 关联文档：
  - `docs/plans/2026-11-26-sanguo-taoyuan-port-plan.md`
  - `docs/plans/2026-11-27-m4-handoff-codex.md`
  - `docs/plans/2026-11-30-sanguo-taoyuan-editor-first-port-plan-v8.md`

## 1. 这次重排要解决的问题

当前移植已经有场景、角色、动画、战斗内核和部分特效，但编辑器中的可交付质量仍未达标。角色和场景同时发糊，说明输出链路、RenderScale、纹理采样或后处理至少有一处公共错误。XEngine 端战斗 Play 的稳态帧率也远低于目标，必须把每帧 CPU、GPU、Present、蒙皮、HUD、批次构建和资源生命周期拆开测量。

静态场景物件勾选 `IsStatic` 后，运行时按 Unity 的实际使用方式进入场景级批处理。批处理必须保留视锥剔除、LOD、Lightmap ST、阴影和源对象追踪。相同 Mesh、材质状态和渲染 Pass 的动态物件优先使用 GPU Instancing。CPU 动态合批只在几何和所有相关 Pass 等价时启用，不能为了增加批次数字破坏颜色、深度、透明排序或拾取。

计划采用编辑器优先的单一验收顺序。PC、手机、HarmonyOS、AssetBundle 和安装器在编辑器终验通过之前保持冻结。

## 2. 完成定义

一个节点只有同时满足以下条件才算完成。

1. 代码和资产只落在该节点允许的路径内。
2. 针对性 Python、C# 或引擎测试通过。
3. 使用当前源码构建的 XEngine Editor，在真实 GameView Play 中完成截图和 `runtime_stats` 采样。
4. 截图和统计来自同一次采样，记录后端、分辨率、RenderScale、机位、帧区间和质量配置。
5. Unity 对照图或明确的可接受降级记录在节点证据中。
6. 子模块节点已 commit 和 push。引擎能力节点直接在引擎 `main` 上测试、commit 和 push。
7. 子模块 `PORT-STATUS.md` 与证据目录状态一致。
8. 父仓库只更新已验收的 `SanGuoXEngine` gitlink，不触碰其他脏改动。

没有真实 GameView 证据的离屏渲染、静态扫描、旧截图和单元测试只算辅助证据，不能关闭节点。

## 3. 固定验收配置

- 主后端：D3D12。Vulkan 做同机位回归，OpenGL 做启动和最小画面烟测。
- GameView 显示区域：1280×720。
- 渲染目标：1920×1080，`RenderScale=1.0`，禁止二次低分辨率 RT 放大。
- 场景：`Assets/Scenes/TaoYuanBattle.scene`。
- 机位：`close`、`mid`、`panorama`、`battle` 四个 fixture，参数写入 JSON。
- 质量：固定曝光、Tonemap、Bloom、LUT、阴影距离、各向异性和纹理 mip 设置。
- 采样：冷启动一次，批次首次构建单独记录，预热 300 帧后采集 600 帧，重复 3 次。
- 逻辑规模：保留 234 个逻辑敌人。展示体预算、远景动画频率和 HUD 刷新频率单独测量，不删除逻辑对象。

每份结果至少保存截图尺寸、RenderScale、机位 JSON、原始 `runtime_stats`、Frame Debugger 摘要、CPU P50/P95/P99、GPU、Present wait、GC、managed/private memory、批次重建次数和实例上传字节。

## 4. 当前事实和不可回退的约束

- `RenderScale=0.67` 曾同时造成角色和场景发糊，已恢复原生分辨率，但必须以当前源码重新验收。
- 桃园光照图曾被导入成 8 位 Color4b，造成高光量化和远景白化。Float4 导入节点和 Tonemap、Blit、sRGB、FlipY 契约已有引擎提交，后续改动必须回归。
- 角色有 26 个 Unity SpecCube 引用，空 ReflectionProbe 不算有效 IBL。角色近景仍开放头发双遍透明、边缘光、假皮肤和各向异性差异。
- 场景实测约 1378 个 LODGroup。角色蒙皮不能进入静态批次。
- 既有静态注册和同 Mesh Instancing 探针只证明首版路径可运行，局部失效、源 Renderer 追踪和跨后端统计仍需收口。
- 当前 D3D12 长时间基线约 40 FPS，CPU P95 约 27 ms。不能用降低分辨率、隐藏场景物件、关闭正确性 Pass 或减少逻辑敌人伪造 60 FPS。

## 5. 分支和工作树

| 分支 | 工作范围 | 进入主线的条件 |
|---|---|---|
| `sub/sanguo-demo-rebuild` | 子模块整合、计划、PORT-STATUS、公共验证 | 节点证据齐全后逐节点 push |
| `sub/sanguo-blur-gameview` | GameView 输出、原生分辨率、RT/截图链 | 角色和场景 ROI 清晰度回归通过 |
| `sub/sanguo-blur-rootcause` | 模糊根因审计和长期性能基线 | 根因证据可复现，不能只写推测 |
| `sub/sanguo-blur-texture` | 纹理导入、mip、过滤、材质采样 | 五角色和三类场景材质近景对照通过 |
| `sub/sanguo-role-ibl` | 角色 Cubemap、IBL、头发和角色材质 | 五角色加吕布四向近景通过 |
| `sub/sanguo-scene-fixture` | 桃园机位、遮挡、Unity/XEngine 对照 | 固定机位能看到角色、道路、门楼和关键地标 |
| `sub/sanguo-battle-perf` | 战斗展示体、动画频率、HUD 和 CPU 路径 | 234 逻辑敌人保留且分段性能证据齐全 |
| `sub/sanguo-batch-evidence` | 批次与 Frame Debugger 采集工具 | 统计能追溯源 Renderer 和实例数量 |
| `sub/sanguo-vfx-feedback` | 命中特效、技能反馈、反馈后处理 | Play 中复现普攻、技能、受击和死亡 |
| `sub/sanguo-audio` | Wwise 事件转换、音频运行时和交互 | 事件映射和 Play 触发证据齐全 |

每个 writer 使用独立 worktree。子模块分支只修改 `SanGuoXEngine` 内的非引擎路径。引擎核心能力单独在 XEngine `main` 上完成，不把引擎源码混入子模块分支。

## 6. 节点总览

| 节点 | 内容 | 依赖 | 状态 |
|---|---|---|---|
| P0 | 基线、证据协议、资源清单 | 无 | 进行中 |
| P1 | 公共输出链路和清晰度根因 | P0 | 首轮已有，需重新关闭 |
| P2 | 角色纹理、材质和有效 IBL | P1 | 进行中 |
| P3 | 场景 HDR、天空、光照图和后处理 | P1 | 进行中 |
| P4 | 桃园固定机位和遮挡保真 | P1、P3 | 首版已有，需回归 |
| P5 | Static 运行时动态批处理 | P3、P4 | 首版已有，需局部失效收口 |
| P6 | GPU Instancing、动态合批和批次可观测性 | P5 | 首版已有，需跨 Mesh 兼容性门禁 |
| P7 | 编辑器 CPU、蒙皮、HUD、内存和 Present | P5、P6 | 60 FPS 未通过 |
| P8 | 战斗反馈、特效、音频和交互 | P2、P3、P7 | 进行中 |
| P9 | 编辑器终验 | P2–P8 | 未开始 |
| P10 | PC、手机和安装器计划 | P9 | 冻结 |

## 7. 节点细则

### P0 基线和证据协议

- 固定四个机位、战斗时刻、Unity 参考配置和 XEngine 配置。
- 统一真实 GameView 截图、`runtime_stats`、Frame Debugger 和结果 JSON 的字段。
- 角色 ROI 固定脸部、头发、武器和服装。场景 ROI 固定地面、岩体、桥面、树叶和天空地平线。
- 性能报告拆分冷启动、批次首建、预热稳态、重复 Play 和长时间 Play。

门禁是同一采样同时有图像和统计，配置可追溯，缺字段的结果不能进入通过目录。

### P1 公共输出链路和模糊根因

按以下顺序排查并保留每一项的前后样本。

1. GameView surface、相机 RT、最终 Blit、sRGB 转换、FlipY 和 PNG 回读尺寸一致。默认编辑器基线固定为 1280×720，Full HD 只作为独立保真采样。
2. `RenderScale`、动态分辨率、内部 RT 重建和窗口缩放没有二次降采样。
3. 纹理实际导入尺寸、mip 数、mip bias、过滤、各向异性、法线格式和压缩可追溯。
4. 角色与场景分别验证 mip 选择，近景不因为错误包围盒或错误 LOD 使用低级资源。
5. Tonemap、Bloom、LUT、曝光和 HDR 光照图线性采样不把高光量化成白块。
6. 相机 near/far、运动模糊、TAA 或任何临时后处理不改变静止参考图的边缘梯度。

门禁是 D3D12、Vulkan 的最终 PNG 尺寸正确，角色和场景 ROI 的边缘梯度达到 native-resolution 基线，模糊原因能在重复运行中复现并被对应修复。禁止用锐化、曝光或拉近裁剪面掩盖根因。

### P2 角色清晰度、材质和 IBL

- 五位英雄和吕布逐个列出 Mesh、材质实例、贴图尺寸、mip、过滤、各向异性、压缩、法线、金属度、AO、光滑度和发光图。
- 完成 Cubemap 资产链，记录 `textureKind=Cubemap`、GUID、内容、采样方向和降级原因。
- 近景固定最高 LOD，角色蒙皮、法线、切线、阴影和头发双面单独验证。
- 头发透明、边缘光、假皮肤和受击闪白作为独立材质项，不用空 ReflectionProbe 代替 IBL。

门禁是 Unity/XEngine 同机位四向近景能核对脸部、头发、武器和服装纹理。实时统计显示有效天空或 Cubemap 被采样，节点不引入每帧持续分配。

### P3 场景 HDR、天空、光照图和后处理

- EXR/HDR 保持 Float4 或受控线性浮点格式，PNG/JPG 继续走 8 位路径。
- 明确光照图线性采样、RGBM/EXR 解码、mip、方向图和阴影遮罩的消费边界。
- 对无后处理、ACES、Bloom、LUT 四种模式分别截图，定位远景白化和颜色偏差。
- 天空、SpeedTree、地面、岩体、桥面和粒子使用固定 ROI 做近景、中景和全景对照。

门禁是 HDR 单测证明大于 1.0 的值未被量化，D3D12 与 Vulkan 颜色和行序一致，OpenGL 启动且画面不翻转。

### P4 桃园机位和场景保真

- 保留 Unity 的位置、目标点、FOV、裁剪面、CullingMask 和固定战斗时刻。
- 记录前景岩体路径、包围盒、深度和遮挡比例，禁止隐藏整类场景物件。
- 在同一机位确认四英雄、吕布、首波敌人、桥面、道路、门楼和地平线可见。

门禁是屏幕坐标和深度关系有 JSON 证据，取景修正不改变对象数量和静态标记。

### P5 Static 标记运行时动态批处理

`IsStatic=true` 的 MeshRenderer 在 Play 首帧进入 `StaticBatchRegistry`，而不是导入时焊成不可剔除的大 Mesh。

兼容键至少包含 Mesh、子网格、顶点布局、材质和 Shader Pass、PropertyState、透明和双面、Layer、RenderingLayer、ShadowCaster、Lightmap 页与 ST、GI、LOD 和 64 m 空间块。每个实例保留源 GameObject ID、Renderer ID、AABB、Transform、资源版本和 LOD 状态。

批次按空间块做视锥剔除和实例数据上传。单例先走 proxy，兼容实例达到两个时使用实例化 draw。Transform、材质、Lightmap、LOD 或资源卸载变化只使受影响组失效。原始 Renderer 不得和 proxy 重复提交。

门禁是静态路径和逐 Renderer 路径像素一致，静态物件可剔除，Frame Debugger 可追溯源对象和实例数。移动或修改一个静态对象只增加局部 rebuild，不得触发全场重建。

### P6 GPU Instancing、动态合批和可观测性

- 树、石块、围栏、旗帜、火把、公告板、重复 VFX 和相同敌人 Mesh 优先 GPU Instancing。
- 动态对象使用独立缓存。移动对象只标记对应动态组，不污染静态 registry。
- 跨 Mesh CPU 动态合批只有在几何、材质、Lightmap、透明排序、Depth、Motion、Picking 和 ShadowCaster Pass 全部兼容时启用。
- 实例数据携带 Model、颜色或受击参数、LOD、Lightmap ST、GI 和源调试 ID。
- `UpdateBuffer` 和 `DrawIndexedInstanced` 复用同一有序命令流，池化容量不能替代有效 `InstanceCount`。
- `runtime_stats` 与 Frame Debugger 同时记录 static/dynamic group、instance、instanced draw、fallback、剔除、上传字节和批次构建时间。

门禁是动态物件移动不重建静态组，InstanceCount 等于可见对象数，颜色、UV、深度、阴影和透明排序与未批处理路径一致，长时间 Play 无实例池或资源引用增长。

### P7 编辑器性能和内存

- 把静态收集、动态缓存、SkinnedPaletteAtlas、HUD、粒子和 Present 分成可观测阶段。
- 近景角色保持高质量蒙皮。中远景只降低动画更新频率，不降低参考图质量。
- Transform 仅在位置、朝向或缩放变化时写入。HUD 百分比和伤害数字只在变化或固定刷新时写入。
- 移除每命中日志、每帧批次重建、未归还数组租借和重复材质代理。
- 记录 10 分钟连续 Play、重复进入和退出 Play 的 managed、private、GC、资源实例和缓存命中率。

目标是 CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms、稳态 FPS ≥ 60。未达标时按阶段贡献继续修最大项，不能减少逻辑敌人、关闭阴影或后处理、降低 RenderScale 或隐藏场景物件。

### P8 战斗反馈、特效、音频和交互

- 接入黄巾兵、吕布基础 Boss、血条、伤害数字、受击、死亡、胜负和重新开始。
- 完成不透明、透明、加法、折射、溶解和拖尾材质分类，接入共享 GPU 命中特效和技能特效。
- 接入固定战斗音乐、五人 SFX、受击、脚步和怪物音频。
- 验证震屏、顿帧和反馈不会导致批次回退或持续 GC。

门禁是普攻、技能、受击、死亡、胜负和重新开始都能在 GameView 复现，音频事件有触发日志，VFX 不破坏批次统计。

### P9 编辑器终验

- D3D12 三次重复采样，Vulkan 同机位回归，OpenGL 烟测。
- 10 分钟连续 Play，重复进入和退出 Play，资源卸载和重新加载。
- 汇总所有节点的 Unity/XEngine 对照、截图、统计、测试和已知降级。

只有 P1–P8 证据齐全、编辑器稳定运行并且开放差异有影响范围时才能通过。

### P10 出包解冻

P9 通过后才制定 PC、Android、iOS、HarmonyOS 的平台预算和出包流程。包体、启动、内存和 FPS 证据独立保存，不反向改变已验收的编辑器实现。平台回退必须重新触发 P9 相关节点。

## 8. 引擎能力节点

移植暴露的引擎缺口单独在 XEngine `main` 上处理，使用引擎提交格式 `[feat]xxx function + 简介`。

1. 输出链路和 HDR 浮点导入的回归测试。
2. StaticBatchRegistry 的源 Renderer、局部失效、空间块剔除和 Frame Debugger 追踪。
3. GPU Instancing 的跨后端实例计数、Lightmap ST、阴影 Pass 和资源生命周期。
4. SkinnedPalette、Present 和编辑器收集阶段的计时与分配统计。

每个引擎节点都要先测试和真实编辑器截图，再 commit 和 push。引擎改动不混入 `SanGuoXEngine` 分支。

## 9. 证据目录和命令

节点证据统一放在 `docs/evidence/replan/<节点>/`，至少包含 `README.md`、`commands-*.json`、`result-*.json`、真实 GameView PNG、Frame Debugger 摘要、`unity/` 和 `xengine/` 对照图。

```powershell
Set-Location D:\\Engine\\XEngine\\SanGuoXEngine
py -3 -m pytest Tools -q
dotnet test SanGuoXEngine.Tests.csproj --nologo -v q

Set-Location D:\\Engine\\XEngine
 dotnet build XEngine.Runtime\\XEngine.Runtime.csproj -c Release
 dotnet test XEngine.Runtime.Test\\XEngine.Runtime.csproj -c Release --filter "FullyQualifiedName~Rhi|ShaderCompiler|HeadlessGraphics|StaticBatch"
```

真实编辑器统一使用 `SanGuoXEngine/Tools/xengine_live/mcp_live.py`。启动前清理残留 Editor 进程和 `Temp/EditorProject.lock`，多步 Play、等待、采集和退出写在同一份 commands 文件中。离屏测试不能替代 GameView。

## 10. 执行顺序

1. 保存并推送本 v9 计划，更新 `PORT-STATUS.md` 的计划指针。
2. 先关闭 P0 和 P1，确认角色与场景的公共清晰度根因已经可复现和修复。
3. 并行推进 P2 角色材质、P4 场景 fixture、P7 性能和 P8 特效音频分支。每个分支完成一个节点后测试、截图、commit、push，再进入下一个节点。
4. 引擎能力节点按输出链路、批次可观测性、局部失效、实例化和性能统计顺序在 `main` 收口。
5. 将已验收子模块分支逐节点合入 `sub/sanguo-demo-rebuild`，更新 `PORT-STATUS.md`，再更新父仓库 gitlink。
6. 依赖满足后依次关闭 P3、P5、P6、P8、P9。
7. P9 通过前不构建任何 PC 或手机包。P10 最后开始。

## 11. 当前开放门禁

- 角色和场景的 Unity 同机位清晰度仍需真实 GameView 对照。
- 角色有效 IBL、头发多遍透明、边缘光和假皮肤仍需材质级验收。
- 场景方向光照图和阴影遮罩仍未消费。
- Static 局部失效和 GPU Instancing 跨 Mesh 兼容性尚未完全收口。
- 编辑器稳态 CPU P95 高于目标，Present wait 和渲染收集仍在定位。
- 完整 42 个效果材质、音频事件、吕布胜负流程尚未完成。

这些门禁保持开放，不能以“首个版本有截图”或“测试通过”代替完成定义。

