# SanGuoXEngine 移植进度

- **当前权威计划**：[`plans/2026-12-16-sanguo-full-alignment-plan.md`](plans/2026-12-16-sanguo-full-alignment-plan.md)（全量视觉与商业能力对齐计划，Phase 0–6；此前 v11/v10/v9/v5 保留作历史索引）
- **锁定基准**：Desktop High（等同 jws2 `Beautiful` / `FourBones` / 4 级联阴影 / `PostProcessMain` + `Bloom` + `ACES` + `Lut0..5` + UE `HeightFog` + `GlobalParamSetter`）；主流程聚焦黄昏桃园 + 4 可切英雄 + 吕布基础形态 + 234 真实 GPU 蒙皮黄巾兵；Phase 6 强制 `win-x64` Standalone + AssetBundle。
- 纪律：引擎层缺口在父仓库 `main` 逐节点补齐并提交推送；子模块内零 Lua、100% C#（协程一律 `XTask`），单节点 = 代码 + 测试 + 真实对照证据 → commit（`[feat]sanguo <module> function + …`）→ push
- 仓库：私有的 `FlameskyDexive/SanGuoXEngine`，在 XEngine 仓库里登记为子模块 `SanGuoXEngine`

## 全量对齐计划进度（2026-12-16 起）

| 阶段 / 节点 | 所在轨 | 状态 | 说明 / 证据 |
|---|---|---|---|
| **S0.1** 基线收口与延迟 LOD 绑定 | `SanGuoXEngine` | **完成** | 权威计划入库（`plans/2026-12-16-sanguo-full-alignment-plan.md`）、合入 `ce7c38e` 延迟子级 `LODGroup` 渲染器绑定修复 + C# 54/54 全绿（含 `SanguoSceneBuilderTests` 与 `NoLuaGuardTests`）+ Python 契约测试、`Build/` 加入 `.gitignore`，证据见 `evidence/v2-baseline/s0.1-baseline.md` |
| **S0.2** 补全 Unity 导出器与真运行时参考基准 | `SanGuoXEngine` | 待开始 | 升级 `export_scene.csx` + 离线 YAML 解析（`GlobalParamSetter` / `MeshPainter` / `RuntimeBillBoardItem` / `SceneDetailManager` / 125 粒子 / 21 蒙皮景物 / 16 SpeedTree） |
| **E1.1–E1.7** 引擎渲染/着色器/GI/后处理底座 | 引擎 `main` | 待开始 | 全局 Uniform/Keyword、每材质 Cubemap+导入器、分离 Alpha 混合+3D 透明排序修复、MPB+UV3/4+OpaqueTex+D3D12 根签名、Slang 一致性+阴影开关、方向图+ShadowMask+CSM、高度雾+LUT/Bloom/FX+RendererFeature |
| **S2.1–S2.7** 桃园全场景视觉 1:1 对齐 | `SanGuoXEngine` | 待开始 | 6 套氛围预设、天空 Cubemap、16 层地形图集、LOD0/1/2+SpeedTree、风摆植被+109 公告板、TKWater+瀑布+598 序列帧军阵+21 蒙皮旗帜、125 粒子+93 火焰 |
| **E3.1–E3.4 / S3.1–S3.3** 蒙皮/GPU 人群/动画/布料 + 五英雄与黄巾军 | 引擎 `main`/`pkg` + `SanGuo` | 待开始 | 泛化蒙皮合批、GPU 骨骼矩阵人群、Animator.Speed 修复、BoneCloth 加固、RayShader 英雄/皮肤/3-Pass 头发/怪物族、全员 50–200+ 黄巾兵同屏 |
| **E4.1–E4.5 / S4.1–S4.3** VFX/刀光/贴花/相机/导航/物理 + 实战动作闭环 | 引擎 `main`/`pkg` + `SanGuo` | 待开始 | 移除假坐标/4 怪上限、真实 NavMesh+RVO、PsEffect 粒子+武器刀光+预警贴花、顿帧/震屏/闪白/连段 AI |
| **E5.1–E5.3 / S5.1–S5.3** CJK UI/音频/Timeline + 商业 HUD/Wwise/过场 | 引擎 `main`/`pkg` + `SanGuo` | 待开始 | 根除 CJK `□□□`、SDF 描边、PlayOneShot 重叠+3D 声场、Wwise→OGG 全事件、Boss 出场与无双 Timeline |
| **E6.1–E6.2 / S6.1–S6.3** 60 FPS 性能收敛、三后端终验与出包 | 引擎 `main` + `SanGuo` | 待开始 | 1280×720 Editor & 1080p Standalone ≥60 FPS、10 分钟零泄漏、D3D12/Vulkan/OpenGL 矩阵、AssetBundle + `win-x64` 独立出包 |

---

## 历史里程碑（M0–M8 / v5–v11 归档记录）

| 里程碑 | 状态 | 节点 / 说明 | 证据 |
|---|---|---|---|
| M0 脚手架与导出探针 | 完成 | 工程已建（引擎 1.1.0-a19）；harness、manifest、`.gitignore`、`AGENTS.md`、计划、`NoLuaGuardTests`（4/4，含反向验证）；AIBridge 探针 5/5 通过（闸门通过）；实时编辑器可打开工程 | `evidence/m0/probe.md` |
| M1 角色模型与 PBR 材质 | 完成 | 5 个 FBX、78 张贴图（+31 张派生图）、26 个材质、5 个 prefab 已导入（头发材质在 M2 改为双面，截图已重拍）；模型节点与 Unity 一一对应（位置差 ≤ 4.5 mm）；蒙皮经数据与渲染剪影双重核对（GPU 剪影重合 0.997–1.000）；Python 测试 70 个、C# 测试 8 个通过。Unity 参考图在 FourBones 质量等级下抓取 | `evidence/m1/heroes.md` |
| M2 动画 | 完成 | 124 条战斗剪辑（5 个控制器）已导入；按实测的 Unity 播放规则转换曲线（密曲线逐帧、根运动按帧）；根运动走引擎的模型根轨迹；`SanguoAnimator`（点名播放、加法受击层、变速）已验证。引擎里播放出的姿态对 Unity 采样：旋转最大差 0.396°、位置 2.08 mm、根运动 18.5 mm；Python 测试 90 个、C# 测试 22 个通过 | `evidence/m2/animation.md` |
| M3 桃园场景 | 完成 | 场景 `Assets/Scenes/TaoYuan.scene` 已生成并验收：4047 对象 / 1378 LODGroup（精确）/ 2 页光照贴图 / 全景黄昏天空 / 1 盏方向光；天空源已按 Unity `Root/sky` 改为 `Tex_taoyuan_sky_Cube.tga` 的 PNG 版本并完成 Play 取样。三机位并排对照（D3D12）+ runtime_stats（13720 drawCalls / 11.7M 三角 / lod-hidden 4664）见 `evidence/m3/scene.md`。已知差异：远景白化（无 ACES/LUT 后期，M8 打磨）、粒子 M5、Effects 材质 42 个 M5、SpeedTree ×16 与 dir/shadowmask 消费在引擎缺口清单 | `evidence/m3/scene.md` |
| M4 战斗内核 | 核心完成 | 数据管线（8 张 Lua 表 33963 行 → 7 张原生资产，Python 108 测试）+ 纯逻辑内核（判定几何/血量/状态机/移动/布阵/BattleStage/技能时间轴/连段窗口/导弹伤害帧，C# 45 测试）+ 场景侧驱动器（英雄 prefab/怪物 AI/输入/相机）+ `TaoYuanBattle.scene`。play 实测：234 怪全数追击接敌命中（日志为证）。引擎节点：描述符池规模化（Vulkan 256 池/D3D12 256 页）已落地。待 M4-5 收尾：可玩帧取景/M7 怪物 prefab/M7 HUD | `evidence/m4/battle.md` |
| M5 特效 | 进行中 | `evidence/replan/b6-visual/hit-particles/`，B6b 接入共享 GPU 命中粒子反馈；完整 42 个 Effect 材质、技能特效和场景粒子仍待处理 | |
| M6 音频 | 进行中 | 编辑器 PCM 音频桥接、Wwise 事件报告已完成；WEM→OGG 转码和完整事件表仍开放 | |
| M7 吕布 / 小兵 / 胜负 | 进行中 | 吕布基础 Boss、黄巾兵、血条/伤害数字和战斗胜负内核已落地；重开交互和完整结算仍开放 | |
| M8 打磨 / 性能 / 出包 | 未开始 | 自写着色器、性能预算、出包验收、gitlink | |

## 重构计划进度

| 节点 | 状态 | 证据 |
|---|---|---|
| B0 编辑器性能基线 | 完成 | `evidence/replan/b0-baseline/`，D3D12 战斗基线 3097 draw / 0 instanced draw |
| B1 静态场景自动实例批处理 | 完成 | `evidence/replan/b1-static-batching/`，2818 draw / 56 instanced draw / 1515 static instances |
| B2 GPU Instancing 和动态合批 | 完成 | `evidence/replan/b2-gpu-instancing/`，2079 draw / 73 instanced draw / 3914 dynamic instances |
| B3 桃园场景接入 | 完成 | `evidence/replan/b3-taoyuan/`，完整桃园层级、静态标志、LOD、光照贴图和批次路径已接入；SpeedTree、粒子和效果材质列入 B6 |
| B4 角色和敌人接入 | 进行中 | `evidence/replan/b4-characters/`，B4b 接入 MonsterID→ModelID→ModelScale/DmgNumHeight 数据映射，四英雄和真实黄巾兵 prefab 可见；`evidence/replan/e4-characters/monster-animation/` 已接入黄巾兵 Idle/Run/Attack/Hurt/Die 原生动作和 Animator Controller，`boss-actions/` 已把 Idle/Run/Attack/Hurt/Dead 状态映射到真实动作，`hud-damage/` 已验收血条/伤害数字链路（D3D12 Play 70 draw / 3 instanced draw / 58 palette rows）；Boss 专属 `SkillAttack_1` 已在 D3D12 Play 探针返回 true；同机位 Unity 对照仍待处理 |
| B5 战斗逻辑优化 | 完成 | `evidence/replan/b5-battle/`，B5c 接入怪物 GroupID/Atk 数据驱动近战伤害；固定 60 Hz 步进、复用战斗 scratch 缓冲；46 个子模块测试通过 |
| B6 视觉和特效 | 进行中 | `evidence/replan/b6-visual/`，B6a 接入 Hudmesh 血条和伤害数字回调；Volume/HDR/ACES/Bloom 已接入，敌人材质、粒子和 SpeedTree 仍待处理 |
| B7 编辑器 Play 终验 | 进行中 | `evidence/replan/b7-editor-acceptance/`，B7f 增加静态 MeshRenderer 场景收集缓存；E5 `enemy-view-budget` 保留 234 个逻辑敌人、限制 20 个真实展示 prefab，D3D12 1280×720 采样 P95 24.645 ms，60 FPS gate 仍未通过 |
| B7l 战斗相机取景 | 取景修正完成，D3D12 待复测 | `evidence/replan/b7-editor-acceptance/camera-follow/`，Vulkan 960×540 四英雄可见；D3D12 复测被 CommandBuffer 已提交错误阻塞 |
| B7m 命中日志热路径 | 完成 | `evidence/replan/b7-editor-acceptance/hit-log-perf/`，每命中 Debug.Log 改为两秒心跳汇总；C# 50/50、Python 98/98；D3D12 Play CPU p95 57.80 ms，60 FPS gate 仍未通过 |
| B7n HUD 更新缓存 | 完成 | `evidence/replan/b7-editor-acceptance/hud-cache/`，血条百分比只在变化时写入；C# 50/50、Python 98/98；D3D12 Play CPU p95 54.84 ms，60 FPS gate 仍未通过 |
| B7o Shove 分离闸门 | 完成 | `evidence/replan/b7-editor-acceptance/shove-gate/`，living scratch 只在 15 Hz 分离步构建；C# 50/50、Python 98/98；D3D12 Play CPU p95 59.71 ms，未证明 FPS 改善 |

补充节点：B5f 战斗空间哈希已完成，C# 测试 50/50、Python 测试 108/108；寻敌与技能命中不再对
全量敌人线性扫描。B7 的编辑器实测帧率门槛仍未通过，后续继续处理场景收集与角色 GPU 蒙皮。

## 引擎缺口（在引擎 `main` 上单独成节点）

| 缺口 | 触发里程碑 | 状态 |
|---|---|---|
| 用户程序集无法解析 `Directory.Build.props` 声明的 NuGet 依赖（带 xUnit 测试的工程打不开） | M0 | **已修复**，引擎 `cfab4988a` |
| 内置着色器 `StandardAnisotropic` / `Unlit` / `StandardTransparent` 不做 GPU 蒙皮（`Variants` 未声明蒙皮关键字 + Slang 顶点阶段不蒙皮），蒙皮网格画在绑定姿态 | M1 | **已修复**，引擎 `fcf643108` |
| `Default/Standard` 的 Slang Prepass / GBuffer 只蒙皮位置，法线、切线与运动矢量起点仍是绑定姿态的值（影响 Deferred 路径，以及读取 Prepass 法线 / 运动矢量的 GTAO、SSGI、SSR、ScreenSpaceDecal；Forward 光照不受影响） | M2 / M3 | **已修复**，引擎 `f0f68d5a3` |
| LODGroup 组件（场景实测 1378 组） | M3 | **已修复**，引擎 `fa2cf7d08`：按相机做 Unity 公式的屏幕相对高度选级（实测 268/268 一致，含 lodBias），末级空层级剔除，`QualitySettings.LodBias`，采集跳过隐藏层级，`runtime_stats` 上报 |
| 光照贴图不消费方向图 / 阴影遮罩（桃园有 2 张图集的方向图与阴影遮罩） | M3 | 未开始，先用颜色图 |
| 无立方体贴图导入器（天空 HDR → IBL、角色自带反射立方体贴图） | M1 / M3 | 未开始，先在移植仓库的 Editor 侧生成 |
| Cinemachine 无 Impulse（震屏） | M4 | 移植仓库内手写 |
| 编辑模式（非播放）下 Animator 不自动绑定控制器（要先 `SetControllerAsset`），`Animator.Update` 不施加根运动 | 截图工具 | 未处理；`SanguoCaptureStudio.CapturePoses` 自己绑定并步进 |
| 无径向模糊 / 屏幕闪白后处理 | M5 | 先降级 |

## Lua 逻辑重写范围

只重写「桃园吕布 Boss 战」用到部分；原项目的帧同步、定点数、联网校验、绝大部分 Buff / 技能分支不移植。

| 已重写 | 状态 |
|---|---|
| — | |

## 未移植 / 有意降级

| 项 | 说明 |
|---|---|
| 交互式音乐层级 | 取固定战斗曲目循环播放 |
| 剧情过场（Timeline `Plot_*`） | 不在 Demo 范围 |
| 吕布 P2 变身形态 | 先做基础形态 |
| 方向光照贴图、阴影遮罩 | 引擎暂不消费；阴影靠实时级联 |
| 角色材质的边缘光、假皮肤、受击闪白、头发各向异性 | M1 先用 `Default/Standard` / `StandardAnisotropic` 近似，M8 再补自写着色器 |
| 头发的两次透明叠加 | 引擎是单遍双面（`_Cull = 0`）的 alpha 测试不透明；发片双面可见，但少了透明叠加的层次 |
| 受击加法层的合成 | 引擎按「剪辑 − 首帧」叠加，Unity 侧没有合成姿态的采样，没有数值比对 |
| 角色材质自带的反射立方贴图 | M1 的截图场景里没有 IBL，金属件反光偏暗；M3 随场景接 `ReflectionProbe` |
| 头发的两遍（正面 + 背面）透明绘制 | 引擎是单遍 alpha 测试；吕布左侧的长翎短一截，M8 评估 |
| Unity 的 OneBone 质量档 | 引擎固定 4 骨混合，对应 Unity 的 FourBones 档；低端档的对齐未做 |

## 核对 Unity 时的注意点（M1 实测）

- jws2 的活动质量等级是 Fastest，**每顶点只用 1 根骨头**；`SkinnedMeshRenderer.BakeMesh` 也只取第一骨，不能当蒙皮基准。参考图一律在 FourBones 等级下抓。
- Unity 的「网格压缩 = Low」会把权重量化；引擎原样读取 FBX。两侧权重不同是 Unity 改的，不是导入错误。
- 引擎截图前要对每个材质的每个贴图槽 `EnsureLoaded()`，否则贴图被画成白色蒙版。

## 核对 Unity 时的注意点（M2 实测）

- **Unity 编辑模式下渲染蒙皮网格会滞后**：采样后立刻渲染，画出来的可能是上一次的蒙皮。渲染前把每个
  `SkinnedMeshRenderer` 关一下再开；并用「采样关节的投影是否落在身体上」验证。
- **Unity 不按存储的关键帧播放曲线**：关键帧密的曲线逐帧求值、帧间线性，其余才是 Hermite。引擎侧由
  `SanguoClipBuilder` 按同一规则转换。
- 采样（`AnimationMode.SampleAnimationClip`）会把角色放到 `RootT` 的绝对位置；运行时是按增量移动。参考帧要减去
  起点偏移，相机跟着角色走。
- 编辑模式下 `Animator` 的用法与播放模式不同：先 `SetControllerAsset`，再 `HasState` / `CrossFade`；`Update(dt)`
  只推进姿态，根运动要另外施加。





## v5 编辑器优先节点进度

| 节点 | 状态 | 证据 |
|---|---|---|
| E0 当前基线 | 完成 | `evidence/replan/e0-editor-baseline-20261129/`，D3D12 真实 GameView 基线，旧零帧/旧取景结果不作当前结论 |
| E1 战斗取景与角色可见性 | 完成首个可见性版本 | `evidence/replan/e1-camera-visibility/`，C# 51/51、Python 108/108，D3D12 GameView 可见四英雄、吕布和首波敌人；性能与材质保真门禁仍开放 |
| E2 StaticBatchRegistry 稳定性 | 完成首个编辑器探针版本 | `evidence/replan/e2-static-registry-20261129/`，64 静态 + 64 动态探针，D3D12 记录 179 static groups / 814 static instances / 88 dynamic instances / 103 instanced draws |
| E3 动态合批与 GPU Instancing | 完成首个失效验证版本 | `evidence/replan/e3-dynamic-instancing-20261129/`，动态物件移动不重建静态组，Static 移动使 StructureVersion 7011→7012 并重建可见组 |
| E4 桃园场景保真 | 编辑器首个验收版本完成，保真差异开放 | `evidence/replan/v5/e4-taoyuan-visual/` |
| E5 角色、敌人与 Boss 保真 | 编辑器首个近景验收版本完成，材质差异开放 | `evidence/replan/v5/e5-characters/` |
| E6 战斗、特效、音频和交互 | 编辑器首个反馈版本完成，音频和完整特效映射开放 | `evidence/replan/v5/e6-battle-vfx-audio/` |
| E7 编辑器终验 | 进行中，当前 D3D12 默认档未通过性能门禁 | `evidence/replan/v5/e7-editor-final/` |
| E8 出包 | 冻结 | `evidence/replan/v5/e8-packages/`



| E7 editor budget4 | 完成首轮预算验证 | `evidence/replan/e7-editor-budget4/`，默认 Play 真实敌人 presenter 上限 8→4，保留 234 逻辑敌人；D3D12 p95 22.87 ms / sustained 54.78 FPS，60 FPS 门禁仍未通过 |


| E4.1b 编辑器原生分辨率清晰度 | 完成 | evidence/replan/e4-editor-native-resolution-20261129，RenderScale 0.67→1.0，真实 GameView 角色区域梯度提升约 52%，捕获路径同步恢复原始分辨率 |

| E4.3 清晰度根因调查 | HDR/EXR 浮点导入运行时验证完成，后处理和发布审计开放 | RenderScale 0.67 是场景和角色同时变糊的直接原因；EXR/HDR Q8/Color4b 量化造成光照图白化和细节损失。引擎 `443a85ed3` 已让两张桃园光照图走 Float4，真实 D3D12 证据见 `evidence/replan/e4.3-hdr-float-20261129/`。Tonemap 中间 RT/sRGB/Blit/FlipY 契约仍需引擎 main 单独修复。当前 Magick.NET-Q16-HDRI 14.13.0 仍有 NU1902/NU1903 审计告警，不能作为发布完成。详见 `plans/2026-11-30-sanguo-taoyuan-editor-first-port-plan-v9.md` |

| E3b 后处理输出契约 | 完成 | 引擎 `main` `807b9f3d4` 已收口 Tonemapper/Blit/sRGB/FlipY，D3D12 与 Vulkan 真实 GameView 证据见 `evidence/replan/e3b-tonemap-contract-20261129/`。颜色传输测试 5/5、行序测试 3/3、sRGB 采样测试 4/4。Magick.NET-Q16-HDRI 14.13.0 的 NU1902/NU1903 审计告警仍开放 |

| E2 角色清晰度与材质复验 | 完成首轮编辑器近景复验 | 五角色 D3D12 真实离屏捕获、Unity/XEngine 对照和像素指标见 `evidence/replan/e2-role-fidelity-20261129/`。资源绑定、蒙皮、mip/过滤无新错误；IBL、边缘光/假皮肤、头发多遍透明叠加仍是后续材质差异 |


## v9 编辑器优先执行状态（2026-11-30）

| 节点 | 状态 | 当前证据 | 开放门禁 |
|---|---|---|---|
| V2 角色 IBL 前置 | 完成元数据和引擎 fallback 首轮验收 | `evidence/replan/e2-cubemap-audit-20261130/`，实时 D3D12 `reflectionProbeCount=1`、`ambientReflectionFallback=true` | 26 个角色 Cubemap 的真实内容、头发多遍透明、假皮肤和边缘光仍需 Unity 对照 |
| V4 桃园相机 fixture | 完成双后端首轮验收 | `evidence/replan/e4-camera-fixture-20261130/`，D3D12/Vulkan authored 与 open-road 四张 GameView 截图，`hideObjects=[]` | 角色、道路和门楼地标的 Unity 同帧像素对照仍开放 |
| V5/V6 批次证据 | 完成统计校验工具 | `evidence/replan/batch-evidence-20261130/`，static/dynamic group、instance、cache 和 surface schema 已校验 | 引擎侧源 Renderer ID、局部 registry rebuild 和 Frame Debugger 追踪仍开放 |
| V7 动画更新间隔守门 | 完成首个性能节点 | `evidence/replan/e6-animation-interval-guard/`，D3D12 实时 GameView，dynamic cache builds=0、hits=180 | CPU P95 31.541 ms，60 FPS 门禁仍开放 |

V8 不改变编辑器主验收优先级。PC、手机和安装器仍冻结到 V9 终验。

| V5 static registry partial rebuild | 完成首个真实编辑器节点 | `evidence/replan/e5-static-partial-registry-20261130/`，D3D12 178 draw / 96 instanced，`staticRegistryFullRebuilds=1`、`staticRegistryPartialRebuilds=1`、`staticInstanceUploadBytes=122112`，Frame Debugger 已显示 StaticBatch 源 GUID 列表 | V6 动态合批跨 Mesh 兼容性和 60 FPS 总门禁仍开放 |

| V7 编辑器 30 秒基线 | 完成长时间基线采样 | `evidence/replan/e7-editor-30s-20261130/`，D3D12 sustained FPS 40.003、CPU P95 27.283 ms、GPU 9.633 ms、present wait 8.267 ms | 60 FPS 门禁开放，继续处理 Editor Present/CPU 收集瓶颈 |


## v9 新增清晰度节点（2026-11-30）

| 节点 | 状态 | 证据 |
|---|---|---|
| P1 GameView 默认输出分辨率 | 完成首轮验收 | `evidence/replan/e8-gameview-hd-20261130/`，旧 Free Aspect 状态迁移到 HD 1280×720，真实 D3D12 GameView PNG 尺寸为 1280×720；60 FPS 和整体材质保真门禁仍开放 |
| P8 音频反馈桥接 | 完成首轮编辑器验收 | `evidence/replan/e8-audio-feedback-20261130/`，战斗循环、音频 director、命中/技能 cue 触发计数和 1280×720 GameView 证据齐全；Wwise bank 转码与完整事件表仍开放 |
| P8 Wwise 事件表报告 | 完成解析节点，转码未完成 | `evidence/replan/e8-audio-report-20261130/`，真实 SoundbanksInfo.xml 解析 17,341 事件；解码器和 Vorbis 编码器未验证，不能宣称完整音频资产完成 |
| P7 Shove/HUD 热路径优化 | 完成实现和真实 integration 复测，性能门禁未通过 | `evidence/replan/e9-perf-shove-hud-20261130/`，推挤先平方距离过滤，HUD 按 30Hz 更新，真实 D3D12 1280×720 37.73 FPS / GPU 6.64 ms；CPU P95 80.55 ms，60 FPS 门禁继续开放 |

| P2 角色有效 IBL | 完成运行时 Cubemap 和 GameView 首轮验收 | `evidence/replan/e8-role-ibl-audit-20261130/`，天空全景生成 32px mipmapped Cubemap，真实角色展示图与运行时 `ambientReflectionFallback=false` 已验证；Unity/XEngine 同帧材质和色彩对照仍开放 |

## v10 当前执行状态（2026-11-30）

| 节点 | 状态 | 证据 | 开放门禁 |
|---|---|---|---|
| P0 计划与证据协议 | 完成 | `plans/2026-11-30-sanguo-taoyuan-editor-first-port-plan-v10.md`，提交 `4c87f02` | 后续节点必须继续遵守真实 GameView、runtime_stats、commit/push |
| P1 GameView 原生 HD 输出复验 | 完成 RT 与可见显示链首轮验收 | `evidence/replan/p1-gameview-native-20261130/` 与 `evidence/replan/p1-gameview-display-chain-20261130/`，当前源码真实 D3D12 GameView 记录 `RenderScale=1`、RT/PNG 1280×720、默认 auto-fit `0.76268x + Linear` 和原生 1.0x `Nearest`；默认采样 168 draws / 88 instanced draws / 20.289 ms frame | P7 60 FPS、P2/P3 材质与场景同帧保真、默认可见画面仍有场景缺口与后处理色彩差异 |
| P2 角色展示当前源码复验 | 完成首轮展示验收 | `evidence/replan/p2-role-showcase-current-20261130/`，`SANGUO_ROLE_SHOWCASE=1`，真实 D3D12 GameView，`ambientReflectionFallback=false`、`skinnedPaletteRows=46`，提交 `340d406` | Unity/XEngine 同帧材质、头发多遍透明、边缘光和 P7 60 FPS 仍开放 |
| P6 静态运行时动态合批与 GPU Instancing | 完成首轮当前源码验收 | `evidence/replan/p6-batching-verified-20261130/`，D3D12 163 static groups / 748 static instances / 8 dynamic groups / 81 dynamic instances / 93 instanced draws；动态移动不改 StructureVersion，静态移动只产生 1 次 partial rebuild；Frame Debugger 179 leaf / 172 draws，提交 `00b3efc` | 跨 Vulkan 的批次回归、材质/Lightmap/阴影全 Pass 等价性和 P7 60 FPS 仍开放 |
| P3 桃园雾设置迁移修复 | 完成当前源码双后端验收 | `evidence/replan/p3-fog-fix-20261130/`，D3D12/Vulkan 真实 GameView 均返回 `fogMode=Off`，PNG 1280×720；同步修正 Builder 与两份场景数据，提交 `fc107e5` | 光照图方向/阴影遮罩、材质高光、天空颜色、黑色缺失材质和 P7 60 FPS 仍开放 |
| P3 天空显示纹理与 Cubemap 分离 | 完成当前源码 D3D12 验收 | `evidence/replan/p3-sky-png-20261130/`，显示天空切换到 `Tex_taoyuan_sky.png`，HDR 继续用于 Cubemap/IBL，`materialLoaded=true`、`ambientReflectionFallback=false`，提交 `8a1db27` | 光照图方向/阴影遮罩、材质高光和 P7 60 FPS 仍开放；地形 Alpha 修复待可见 GameView 重拍 |
| P3 地形 Alpha 裁剪根因修复 | 完成导入器与资产修复，真实场景缺口仍开放 | `evidence/replan/p3-terrain-alpha-20261130/`，2048² 地形贴图 alpha<0.5 占 75.93%，普通 Terrain/岩体显式写 `_AlphaClip=0`，提交 `ba46c96`、`bff8334`；当前 D3D12 GameView 仍见黑色几何/材质区域，关闭光照图、岩体法线和 AlphaClip 的运行时对照未消除 | 需继续按具体 LOD2 城墙材质、岩体几何和 Unity 同帧图核对，不能关闭场景保真门禁 |
| P7 去雾后的编辑器 30 秒性能基线 | 完成基线采样，性能门禁未通过 | `evidence/replan/p7-perf-fogfix-20261130/` 与 `evidence/replan/e9-perf-shove-hud-20261130-stable/`，D3D12 sustained 49.51 / 35.11 FPS、稳定采样 CPU P95 21.42 / 30.08 ms、GPU 6.97 / 6.92 ms | CPU P95 ≤16.6 ms、稳态 ≥60 FPS 仍开放，动态渲染收集和蒙皮仍是主瓶颈 |
| P8 战斗音频与 VFX 反馈闭环 | 音频/VFX 首轮完成，胜负/重开已实现待可见 GameView 复验 | `evidence/replan/p8-feedback-current-20261130/` 已验收音频与粒子；`evidence/replan/p8-outcome-restart-20261130/` 已实现 GameCanvas、胜负提示和 R 重开，编译与 52/52 C#、121 Python 通过 | Wwise bank 转码、完整 42 个效果材质、胜负/重新开始真实 GameView 截图和 P7 60 FPS 仍开放 |


## v11 当前执行状态（2026-11-30）

| 节点 | 状态 | 当前证据 | 开放门禁 |
|---|---|---|---|
| P0 计划与资源完整性 | 完成 | `evidence/replan/p0-plan-baseline-20261130/`，真实 D3D12 Editor 资源审计与 1280×720 截图；修复前 Mesh.Res 成功 3160/3256 | 后续节点继续复用同一资源完整性审计 |
| P1 Mesh 子资产和模型清晰度 | 完成 | `evidence/replan/p1-mesh-subasset-20261130/`、`p1-mesh-subasset-rootcause-20261130/`、`evidence/replan/p1-p4-cache-refresh-20261202/`；SceneBuilder、legacy FBX 转换器和全新 worktree 资产刷新顺序已验证，Mesh.Res 3256/3256、materialMissing=0 | SpeedTree 16 个 manifest 缺失警告、其他 malformed LOD FBX 作为独立场景资产节点 |
| P2 GameView 输出和清晰度链 | 首轮通过，复验开放 | `evidence/replan/p1-gameview-native-20261130/` 与 `p1-gameview-display-chain-20261130/` | 需用当前源码复验 Mesh 修复后的四机位，并保留 native/整数 Point/auto-fit |
| P2 GameView 输出和清晰度链 | 诊断节点完成，公共模糊根因审计完成，场景保真开放 | `evidence/replan/e10c-gameview-diagnostics-20261201/`、`evidence/replan/e10c-gameview-blur-20261130/` | auto-fit 约 0.76268x 线性采样会软化面板显示；native/整数 Point 1.0x 使用 Nearest。headless 无可见 GameView，需桌面 Editor 采集三组样本；岩体倒置和遮挡继续归入 P4 |
| P2 GameView 清晰度复验 | 完成三种显示模式的真实 D3D12 采样 | `evidence/replan/p2-gameview-clarity-20261203/` | auto-fit `0.7626805x + Linear` 会软化面板；native 1.0x 和整数 Point 2x 使用 Nearest，RT/PNG 均为 1280×720；默认面板策略仍待产品决定 |
| P3 角色模型、材质和 IBL | 近景 fixture 已完成真实 GameView 首轮验收，贴图/过滤审计完成，材质对齐开放 | `evidence/replan/p2-role-fixture-20261201/`、`evidence/replan/p2-role-showcase-current-20261130/`、`evidence/replan/e8-role-ibl-audit-20261130/`、`evidence/replan/p3-role-material-20261202/` | GameView auto-fit 软化、Unity mipBias=-0.3 的引擎表达、披风/飘带动态附属物、头发多遍透明、边缘光、假皮肤和 P7 性能 |
| P3 角色清晰度复验 | 完成角色近景资源与显示链审计 | `evidence/replan/p3-role-sharpness-20261203/` | 5/5 角色蒙皮网格解析，主/法线/Surface 贴图均 512² 且有 mip；面板 1242.6667×699、0.97083336x Linear 仍会软化；Unity mipBias=-0.3、材质 shader 对齐和桌面可见 GameView 门禁仍开放 |
| P4 桃园场景和颜色保真 | 上下方向、相机镜像、65 个碰撞体 Cube 的误渲染和冷缓存误判已修复，材质/几何保真进行中 | `evidence/replan/p4-scene-fidelity-20261201/`、`evidence/replan/p4-scene-fixture-20261202/`、`evidence/replan/p1-p4-cache-refresh-20261202/`、`p3-sky-png-20261130/`、`p3-terrain-alpha-20261130/` | GameView auto-fit 软化、光照图方向/阴影遮罩、LOD2、远景白化和地标 ROI 仍开放 |
| P4 场景清晰度复验 | 完成真实 D3D12 场景截图、资源审计和 LOD 辅助探针 | `evidence/replan/p4-scene-sharpness-20261203/` | 3256/3256 Renderer 解析、1378 LODGroup、光照图/方向图/ShadowMask 文件存在；截图仍见岩体黑面、草片穿插和远景白化，方向图/ShadowMask 消费、LOD2、材质/后处理和 Unity 同帧 ROI 继续开放 |
| P5 Static 运行时动态合批 | D3D12 行为契约和源 Renderer 追踪通过，解析器回归通过，完整 Pass 等价性开放 | `evidence/replan/p6-batching-verified-20261130/`、`evidence/replan/e5-static-partial-registry-20261130/`、`evidence/replan/batch-contract-audit/`、`evidence/replan/e10a-static-lod-20261130/`；引擎 `e59863ddd` | Vulkan 同机位、阴影/深度/透明/拾取、源 Renderer 追踪跨后端和空间块缓存 |
| P6 GPU Instancing 和动态合批 | D3D12 行为契约通过，契约/证据测试 9 passed，跨后端回归开放 | `evidence/replan/p6-batching-verified-20261130/`、`evidence/replan/batch-contract-audit/report-p6-runtime.json`、`evidence/replan/batch-contract-audit/README.md` | Vulkan GameView target 初始化、InstanceCount/上传命令顺序、fallback、资源生命周期和全 Pass 等价性 |
| P6 Vulkan 合批回归 | 完成真实 Vulkan GameView 与 Frame Debugger 源 Renderer 追踪 | `evidence/replan/p6-vulkan-retry-20261203/` | RT=1280×720，draw/instanced=170/90，Frame Debugger=178 leaf/170 draws，StaticBatch 源 Renderer 可追踪；Vulkan 稳态 41.05 FPS、CPU P95=59.98 ms、GPU=19.46 ms，性能门禁仍开放 |
| P7 编辑器高帧率、战斗 CPU 和内存 | 未通过，E10a/E10b 完成，编辑器默认帧管线已切到一帧，瓶颈审计仍开放 | `evidence/replan/p7-perf-fogfix-20261130/`、`evidence/replan/e9-perf-shove-hud-20261130-stable/`、`evidence/replan/e10-editor-perf-audit-20261130/`、`evidence/replan/e10a-static-lod-20261130/`、`evidence/replan/e10b-static-registry-probe-20261130/`、`evidence/replan/p7-editor-frame-pipelining-20261203/`；引擎 `c852424b4` | CPU P95 <= 16.6 ms、GPU <= 16.6 ms、稳态 FPS >= 60；帧管线已关闭 Present wait 主线程阻塞，仍需继续收敛 render/component collect、蒙皮和整体稳态 FPS |
| P7 远景展示更新间隔 | 完成实现与真实 D3D12 复测，性能门禁未通过 | `evidence/replan/e6-far-presentation-cadence-20261201/` | 53/53 C#、125 Python；CPU P95 21.55 ms、稳态 48.91 FPS。继续处理引擎侧 render/component collect、蒙皮和 Present wait |
| P7 远景展示节拍复验 | 完成当前整合源码真实 D3D12 证据 | `evidence/replan/p7-far-cadence-20261203/` | 234 个逻辑敌人保持完整，远景姿态更新按动画 LOD 间隔降频；draw/instanced=178/96，CPU P95=22.8728 ms，GPU=6.2339 ms，稳态=54.78 FPS；60 FPS 和 CPU P95 门禁仍开放 |
| P7 三次重开稳定性 | 完成连续三次 RestartBattle 的真实 D3D12 采样 | `evidence/replan/p7-restart-stability-20261204/` | 三次重开后 GameView 仍为 1280×720，稳态约 59.48–60.64 FPS，dynamicCollectionCacheBuilds=0；managed/private memory 首次增长后趋稳，CPU P95=19.01–19.34 ms，16.6 ms 门禁和长时间内存回归仍开放 |
| P7 敌人 AI 冷却热路径 | 完成 Actor 字段缓存和真实 D3D12 复验 | `evidence/replan/p7-ai-cooldown-20261204/` | 234 逻辑敌人和 60 Hz 固定步进保持，RT=1280×720，稳态 59.66 FPS，CPU P95=17.87 ms，GPU=5.13 ms；收益处于噪声范围，16.6 ms 门禁仍开放 |

| P7 编辑器默认帧管线 | 完成实现与真实 D3D12 复验，P7 总门禁未通过 | `evidence/replan/p7-editor-frame-pipelining-20261203/`；`XENGINE_FRAME_PIPELINING=off` 的 `presentWaitMs=0.8443`、CPU P50=21.6347，默认一帧管线预热后 `presentWaitMs=0.0002`、CPU P50=16.6658、draw/instanced=170/90 | 该节点只关闭主线程等待，不代表整体 60 FPS 已通过；继续处理 P7 的 CPU P95、GPU 和 10 分钟稳定性 |

| P1 Mesh 子资产失配复验 | 已修复 166 个主岩体引用并推送 | `evidence/replan/p2-blur-rootcause-20261130/` | 仍需当前源码四机位视觉复验；截图显示的整体几何/材质失真继续归入 P2/P4 |
| P2 全局模糊根因审计 | 根因已定位，修复与可见 GameView 复验分开 | `evidence/replan/e10c-gameview-blur-20261130/`、`evidence/replan/e10b-static-registry-probe-20261130/` | auto-fit 约 0.85x 线性采样会软化面板显示；需引擎 main 的可见 native/整数 Point 门禁与当前源码四机位复验 |
| P8 战斗反馈、特效、音频和交互 | 首轮完成，终验开放 | `evidence/replan/p8-feedback-current-20261130/` 与 `p8-outcome-restart-20261130/` | 完整效果材质、Wwise 转码、胜负/重开真实 GameView |
| P8 音频运行时复验 | 完成当前整合源码真实 D3D12 音频事件采样 | `evidence/replan/p8-audio-runtime-20261203/` | `SanguoAudioDirector loop=True`，skill=1、hit=145，RT=1280×720，draw/instanced=42/7，GPU=4.661875 ms，CPU P95=17.4121 ms；Wwise 转码、设备响度和胜负/重开闭环仍开放 |
| P8 胜负与重新开始真实验收 | 完成当前整合源码真实 D3D12 GameView 取证 | `evidence/replan/p8-outcome-restart-20261203/` | 战败提示和 `RestartBattle` 后的战斗提示均由运行时对象查询确认，前后截图均为 1280×720；重开后静态注册表重新初始化，重复重开内存回归仍开放 |
| P9 编辑器终验 | 三后端首轮回归进行中 | `evidence/replan/p6-vulkan-retry-20261203/`、`evidence/replan/p7-restart-stability-20261204/`、`evidence/replan/p9-editor-final-20261204/` | D3D12、Vulkan、OpenGL 已取得真实 GameView 画面；Vulkan 性能、长时间 Play、资源卸载和 P7 CPU/GPU 门禁仍开放 |
| P10 出包解冻 | 冻结 | — | P9 完成后另立包体计划 |


## 2026-12-05 复验

| 节点 | 状态 | 证据与剩余工作 |
| --- | --- | --- |
| P2 GameView 默认固定分辨率 | 已启用 | 引擎 `e4e85a375`。当前 D3D12 Play 验证 1280×720、1.0x、Nearest。角色近景 fixture 额外滚转导致上下颠倒，默认战斗机位正常。 |
| P3 纹理采样 | 完成 Windows 编辑器节点 | 引擎 `a4be8a3db`，335 张贴图按 Unity 源参数导入。D3D12 默认战斗机位 A/B 确认 239 张已加载纹理使用 authored sampler，Runtime 25 项、项目 C# 53 项、Python 130 项通过。见 [验收记录](evidence/replan/p3-sampler-assets-20261205/README.md)。 |
| P7 启动场景重导入 | 完成启动依赖合并 | 引擎 `c9c007c42`，独立 worktree 完整刷新 1753/1753 个资产，三份场景各导入一次，Editor 测试 84 项通过。稳态帧率仍需按 P7 客观验收。 |
| P3 头发源 Alpha 和蒙皮提交 | 源 Alpha 与发片出图已验收 | 五张头发贴图恢复 Unity Alpha，引擎 `97dbd505e` 修正非实例材质的骨骼调色板选择。刘备发片同姿态 A/B 和裁剪控制通过，见 [验收记录](evidence/replan/p3-hair-alpha-20261205/README.md)。Windows 发片 PBR、双面排序和 Unity 透明多遍仍开放。 |
| P4 不透明剔除 | 84 个源材质已通过验收 | D3D12 四机位的主轮廓和 Draw 数保持一致。Vulkan 逐 Draw 确认岩体主 Pass、阴影 Pass 样本和静态实例组使用 Back，植被样本保留双面。[复验记录](evidence/replan/p4-opaque-scene-culling/README.md) |
| P4 场景保真 | 进行中 | 地形图集候选在 `sub/sanguo-terrain-atlas`。线性 EXR 光照图 UV 选择、实例 ST、方向图、ShadowMask 和天空色差继续单独取证。 |
| P2 角色固定检查机位 | close/mid 方向验收通过 | D3D12 两档和 Vulkan mid 角色均正向，1280×720、RenderScale=1，关羽 5/5 蒙皮网格。[角色机位记录](evidence/replan/p2-role-fixture-orientation-20261205/README.md)。D3D12 重开场景的命令缓冲复用异常继续归入 P7。 |
