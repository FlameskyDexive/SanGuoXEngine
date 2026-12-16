# SanGuoXEngine（jws2 Unity Built-in RP → XEngine）全量对齐移植与引擎补齐计划

- **日期**：2026-12-16
- **源工程（只读）**：`F:\jws2\client` + `F:\jws2\Shaders`（Unity 2022.3.62f3，Built-in Render Pipeline，Linear 色彩空间，Forward 渲染路径，HDR）
- **移植子模块**：[SanGuoXEngine](file:///d:/Engine/XEngine/SanGuoXEngine)（私有子模块，纯 C# 零 Lua）
- **宿主引擎**：[XEngine](file:///d:/Engine/XEngine)（.NET 10 / CoreCLR，D3D12 / Vulkan / OpenGL 三后端）
- **核心目标**：以真实商业级 3D ARPG《极无双2》桃园关卡 + 吕布 Boss 战为试金石，**引擎层缺什么就按商业通用标准补齐引擎层**，全面对齐画面效果、动画打击感、特效、UI/CJK 字体、音频、人群性能与出包链路，客观检验并锤炼 XEngine 的商业化游戏开发能力。

---

## 1. 全量现状审计：为什么此前 12 版计划仍未对齐效果？

通过对 [PORT-STATUS.md](file:///d:/Engine/XEngine/SanGuoXEngine/docs/PORT-STATUS.md)、当前截图证据（[close](file:///d:/Engine/XEngine/SanGuoXEngine/docs/evidence/replan/p4-opaque-scene-culling/d3d12-views-back-close.png) / [mid](file:///d:/Engine/XEngine/SanGuoXEngine/docs/evidence/replan/p4-opaque-scene-culling/d3d12-views-back-mid.png) / [panorama](file:///d:/Engine/XEngine/SanGuoXEngine/docs/evidence/replan/p4-opaque-scene-culling/d3d12-views-back-panorama.png) / [battle](file:///d:/Engine/XEngine/SanGuoXEngine/docs/evidence/replan/p4-opaque-scene-culling/d3d12-battle-back-battle.png) / [heroes](file:///d:/Engine/XEngine/SanGuoXEngine/docs/evidence/m1/heroes-four-way.png)）、`F:\jws2` 源码与着色器、以及 `XEngine.Runtime` / `XEngine.Editor` / `Packages` 引擎源码的交叉逐行核查，定位出 **10 类决定性根因**：

| 现象（实拍肉眼可见） | 源工程真实实现（`F:\jws2`） | 当前移植状态 / 引擎根因 |
|---|---|---|
| **1. 路面与地表成片发灰模糊涂抹** | 2 个地形网格使用 [S_Standard_TerrainAtla.shader](file:///F:/jws2/Shaders/RayShader/S_Standard_TerrainAtla.shader) + [MeshPainter.cs](file:///F:/jws2/client/Assets/Packages/TerrainAtlas/MeshPainter.cs)（`_IndexTex` + `_BlendTex` 驱动 4×4 图集 3 层混合 + 每层 `float[16]` BlockScale） | [SanguoSceneGenerator.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Editor/Sanguo/SanguoSceneGenerator.cs#L64) 将全部 131 个场景材质强行映射为 `Default/Standard`，把 4×4 图集整张拉伸铺在地表；虽在分支 `sub/sanguo-terrain-atlas`（`06d2b7d`）有原型但未合入，且引擎缺少 `MaterialPropertyBlock` |
| **2. 满山竖直灰绿纸片尖刺** | 109 个竹林/远树公告板使用 [BillBoardPlant.shader](file:///F:/jws2/Shaders/Scene/BillBoard/BillBoardPlant.shader)（`Unlit/BillBoard`）+ [RuntimeBillBoardItem.cs](file:///F:/jws2/client/Assets/Scripts/Graphics/BillBoard/RuntimeBillBoardItem.cs)（每实例 `MaterialPropertyBlock` 传 `_TreePosition`/`_UV_Offset`/`_AddColor`，VS 绕 Y 轴朝向相机） | 映射为 `Default/Standard` 且未移植 `RuntimeBillBoardItem`，109 个 Quad 未旋转且未按图集切分 UV，直接垂直插在岩石上 |
| **3. 天空发暗发绿成泥沼色，整体色调发冷偏绿** | 天空为旋转 99° 的 Cubemap [Mat_zhuoxian_yuannei_sky.mat](file:///F:/jws2/client/Assets/GameLevels/Levels/Sky/Mat_zhuoxian_yuannei_sky.mat)（[S_Standard_Skybox_Cubed.shader](file:///F:/jws2/Shaders/RayShader/S_Standard_Skybox_Cubed.shader) 乘 `unity_ColorSpaceDouble` + 高度雾）；场景运行 [GlobalParamSetterImpl_BRP.cs](file:///F:/jws2/client/Assets/Scripts/RenderPipeline/Runtime/Implement/BRP/GlobalParamSetterImpl_BRP.cs) + [PostEffectFinalPass.shader](file:///F:/jws2/Shaders/Graphics/PostEffectShaders/Base/PostEffectFinalPass.shader)（Kino Bloom + ACES + `Lut0..5.png` 2D Strip LUT + UE 高度雾） | [SkyPanorama.shader](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Environment/SkyPanorama.shader#L11-L115) 对已转 LDR 的 PNG 施加 `exp2(-1.25)` 并做一次 Reinhard `c/(1+c)`，再叠加 ACES 二次色调映射导致严重压暗偏色；同时 [Tonemapper.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/Tonemapper.shader#L508-L540) 的 SLANG `contrastMatrix()` 存在行/列主序 Bug；且 `GlobalParamSetter` 与 `Lut0..5` 完全未接入 |
| **4. 岩体大面积死黑、草树/房屋与 Unity 参考图数量不一致** | 场景有 2 页 2048² **Color + Directional + ShadowMask** 光照图；LOD2 使用 `_BRDF_5` + `TK_LOD2Color` 抬亮远景；`SceneDetailManager` 控制 `Hid_lod0/1` 与 LOD2 阴影关闭；Unity 参考图在 `lodBias=0.4` 拍摄 | ① 引擎**不消费方向光照图与 ShadowMask**，岩体法线失去烘焙间接光方向与混合阴影；② [SanguoSceneBuilder.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Editor/Sanguo/SanguoSceneBuilder.cs#L249-L255) 先建父节点 `LODGroup` 再建子节点导致**子级 LOD 渲染器引用丢失**（修复在未合入分支 `ce7c38e`）；③ 旧 `export_scene.csx` 用裸 Edit-Mode 相机拍参考图，本身缺少 `PostProcessMain` 与 `GlobalParamSetter` |
| **5. 瀑布与水池全黑/品红异常** | 1 处水体用 [TKWater.shader](file:///F:/jws2/Shaders/Scene/TKWater.shader)（采样 `_OpaqueColorTexture` 折射、`_OpaqueDepthTexture` 水深渐变与岸边浪花、双层滚动法线、反射），10 处瀑布用 [S_WaterFall2.shader](file:///F:/jws2/Shaders/Effect/S_WaterFall2.shader)（双层 UV 滚动 + 噪波扰动 + Mask 透明叠加） | 全部回退到 `Default/Standard` 或跳过 Effect 材质；引擎缺少 `_CameraOpaqueTexture` 单次拷贝 opt-in 与透明排序修正 |
| **6. 场景篝火/火焰/飘花/远景军阵/旗帜全无动画或消失** | 场景含 **125 个 ParticleSystem**、**93 个 `S_Cj_Fire_01`**、**598 个 `S_Standard_Sequence` 远景序列帧小兵**、**21 个蒙皮旗帜/油纸灯**、**16 个 SpeedTree** | [SanguoSceneBuilder.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Editor/Sanguo/SanguoSceneBuilder.cs#L212-L303) 直接跳过粒子、场景蒙皮物件、SpeedTree `.asset`、42 个 Effect 材质与序列帧着色器 |
| **7. 五英雄材质发暗、发片断层、金属/皮肤远逊 Unity 商业效果** | [RayPbrShader.cginc](file:///F:/jws2/Shaders/RayShader/RayPbrShader.cginc) 实现：`_DarkFaceIntensity` 暗面抬亮、`_FAKESKIN` `_SSSLUT` 皮肤次表面查找表、每材质独立 `_Unity_SpecCube` IBL、每材质 `TK_unity_SH*` 预烘焙 SH、三遍头发（不透明核心 + `Cull Front` 混合 + `Cull Back` 混合 + 双瓣 Kajiya-Kay 各向异性 + 独立 RGB/Alpha 混合因子）、方向边缘光与受击闪白 | [SanguoHeroGenerator.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Editor/Sanguo/SanguoHeroGenerator.cs#L140) 退化为 `Default/Standard`（仅对齐了 Unity 原生 Standard，未对齐 jws2 商业 Shader）；引擎缺少分离 Alpha 混合因子、D3D12/Vulkan 每材质 `TextureCube`、Cubemap 导入器、自定义 Shader `SetGlobal*` 与 `SkinnedPaletteAtlas` 泛化 |
| **8. UI 中文渲染成 `□□□□□` 豆腐块** | 商业战斗 UI（血条、连击、技能 CD、Boss 血条、飘字）全部使用中文及描边/阴影 | 运行时 [UIFontSystem.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/UI/UIFontSystem.cs#L32-L51) 仅加载 90 KB 拉丁字体 `Geist-Regular.ttf`，**从未注册系统 CJK 回退字体**（与编辑器 Paper/Quill 分离），且 `HudNumberWidget.cs:196` 硬编码默认字体、`Outline/Shadow` 对 `Text` 完全无效 |
| **9. 吕布浮空卡石、黄巾兵穿模堆叠且仅画 4 个、战斗无真实音效** | 234 敌人按真实地形/NavMesh 寻路与 RVO 避让、9 种黄巾兵走 GPU Skinning（`S_Standard_GPUSkinning`）同屏渲染 50–200+、技能由 `PsEffect` 粒子 + 刀光 + 预警贴花 + 顿帧 + 震屏组成、音频来自 Wwise 17,341 事件 | [SanguoBattleDriver.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Scripts/Battle/SanguoBattleDriver.cs#L30-L84) 硬编码 `BaseY=180f` + 压缩 `PresentationDepthScale=0.15f` + `DefaultMaxEnemyViewCount=4`；[SanguoAudioDirector.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Scripts/Audio/SanguoAudioDirector.cs) 仅播放 3 个正弦波蜂鸣；且引擎存在 `Animator.Speed` 在 FSM 失效、`AudioSource.PlayOneShot` 相互打断、`NavMeshAgent.SetDestination` 清零速度等硬伤 |
| **10. 30+ 历史分支碎片化，编辑器 60 FPS 门禁长期未过** | `SceneDetailManager` 静动态合批 + GPU Instancing + GPU 蒙皮人群 | 子模块残留 30+ 个未清理的 `sub/sanguo-*` 分支；引擎存在多相机 `StaticBatchRegistry` 重建抖动、单线程蒙皮与收集、自定义 Shader 无法走蒙皮合批等瓶颈 |

---

## 2. 总体架构与执行治理（严格遵循 `AGENTS.md` 强制纪律）

```mermaid
flowchart LR
    P0["Phase 0: 基线收口 & 真运行时参考基准"] --> P1["Phase 1: 引擎渲染/着色器/GI/后处理底座 (main)"]
    P1 --> P2["Phase 2: 桃园全场景视觉 1:1 对齐 (SanGuo)"]
    P1 --> P3E["Phase 3A: 引擎蒙皮/GPU人群/动画/布料 (main + pkg)"]
    P3E --> P3S["Phase 3B: 五英雄/吕布/黄巾兵保真对齐 (SanGuo)"]
    P2 --> P4E["Phase 4A: 引擎粒子/刀光/贴花/相机/导航/物理 (main + pkg)"]
    P3S --> P4E
    P4E --> P4S["Phase 4B: 全技能 VFX 与商业级动作战斗闭环 (SanGuo)"]
    P4S --> P5E["Phase 5A: 引擎 CJK UI/音频/Timeline (main + pkg)"]
    P5E --> P5S["Phase 5B: 商业战斗 HUD/Wwise 音频/过场演出 (SanGuo)"]
    P5S --> P6["Phase 6: 60 FPS 性能收敛、三后端终验与出包"]
```

### 双线隔离与提交纪律（强制）
1. **引擎核心线（Track E，前缀 `E*`）**：凡触及 `XEngine.Runtime/`、`XEngine.Editor/`、`XEngine.Editor.UI/`、引擎测试与构建配置，**全部直接在父仓库 `main` 上逐节点开发**。每完成 1 个节点 → 跑引擎单元测试 + 最小复现/截图验收 → `git commit`（格式：`[feat]<module> function + 简介`）→ `git push`，**绝不把引擎改动混入子模块分支，也不攒批提交**。
2. **官方包线（Track P，前缀 `P*`）**：`Packages/com.xengine.*`（`gpu-animation`、`magicacloth2`、`cinemachine`、`xgui`、`hudmesh`、`ai.navigation`、`timeline`、`unityimporter`、`rpgvfx`）使用独立 `pkg/<topic>` worktree，测试与截图通过后合并回 `main`。
3. **项目移植线（Track S，前缀 `S*`）**：`SanGuoXEngine` 子模块内**零 Lua、100% C#（协程一律用 `XTask`）**，Python 仅限 `Tools/` 离线转换，`F:\jws2` 严格只读，单文件 `< 100 MB`、总仓 `< 1 GB`、私有不公开发布。在子模块内逐节点 `commit` + `push` 后，再更新父仓库 `SanGuoXEngine` gitlink。
4. **反作弊验收红线**：禁止通过降 `RenderScale`、隐藏 Renderer、将真实同屏敌人硬砍成 4 个、跳过阴影/后处理 Pass、或用全屏锐化掩盖缺陷来“过关”。所有节点必须基于 **1280×720（及 1080p 终验）原生 RenderScale=1.0 真实可见 GameView + `runtime_stats` + Unity 真运行时同机位对照**关闭。

---

## 3. 引擎层缺口全景清单（已逐行核实源码）

> 以下全部缺口均已在 `XEngine.Runtime/`、`XEngine.Editor/`、`Packages/` 实测代码定位，将作为 Phase 1 / 3A / 4A / 5A / 6A 的正式引擎节点补齐，一次性提升 XEngine 对商业 Unity 项目的承接力。

### A. 渲染管线、RHI 与着色器系统
| ID | 缺口 / 缺陷（已定位源码） | 对商业化与 jws2 的影响 |
|---|---|---|
| **E-R1** | [GenericMaterialUniformPacking.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/GenericMaterialUniformPacking.cs#L218-L325) 不回退读取 `PropertyState.s_global*`；`Shader` 缺少 `SetGlobal*`、`SetGlobalTexture2DArray` 与全局 Keyword (`EnableKeyword`/`DisableKeyword`) | 自定义 Slang 着色器在 D3D12/Vulkan/Metal/WebGPU 上所有全局 Uniform（高度雾、`_GlobalLightMapColor`、`_ReflectionColor`、`_DarkScreen`、`TK_LOD2Color`、雨雪参数）全为 0 |
| **E-R2** | `ShaderPropertyType` 无 `TextureCube`；[MaterialUniforms.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/MaterialUniforms.cs#L1142-L1197) 漏绑每材质 `TextureCube`；[PropertyState.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/PropertyState.cs#L155-L173) 哈希漏计 `_texturesCube`；[TextureImporter.cs](file:///d:/Engine/XEngine/XEngine.Editor/AssetsDatabase/Importers/TextureImporter.cs#L54-L194) **无 Cubemap 导入器**；[ReflectionProbe.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Rendering/ReflectionProbe.cs#L106-L115) `RenderProbe()` 为空壳且无旋转/HDR 解码 | 角色每材质 `_Unity_SpecCube` 在 D3D12/Vulkan 失效；天空与反射探针只能用 C# 手工生成 32px 非卷积贴图 |
| **E-R3** | [Primitives.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Graphics/Primitives.cs#L124-L188) `RasterizerState` 与 [ShaderParser.cs](file:///d:/Engine/XEngine/XEngine.Runtime/AssetImporting/ShaderParser.cs#L936-L1027) 不支持**分离 RGB/Alpha 混合因子**（[BlendStateDescription.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/Shaders/BlendStateDescription.cs) 是死代码）与 `BlendOp` | 无法还原 `S_Standard_Hair` 的 `Blend SrcAlpha OneMinusSrcAlpha, One One` 及复杂透明合成 |
| **E-R4** | **3D 透明排序致命 Bug**：[RenderPipeline.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/RenderPipeline.cs#L708-L711) 用 `p.Z * 1_000_000f ± distSq`（2D Z 轴排序键）排 3D 透明物体；[ShaderPass.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/Shaders/ShaderPass.cs#L643-L651) 与 `RenderPipeline.cs:1071-1179` 在显式 `RenderQueue` 或偏移 Tag 时破坏多 Pass 排序 | 相机旋转时透明头发、水体、瀑布、火焰、粒子深度排序严重错乱 |
| **E-R5** | 缺少 **`MaterialPropertyBlock`** 与任意每实例属性；[Mesh.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Resources/Mesh.cs#L244-L286) 仅支持 `UV`/`UV2`（缺 `UV3`/`UV4`） | 无法零材质复制驱动 `MeshPainter` 地形 16 层数组、`RuntimeBillBoardItem` 109 个树卡参数、受击闪白 `_RimParamsUsed`、GPU 蒙皮权重通道 |
| **E-R6** | 缺少共享 `_CameraOpaqueTexture` 单次拷贝 opt-in；[D3D12GraphicsDevice.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Graphics/D3D12/D3D12GraphicsDevice.cs#L1053-L1078) 根签名按单槽展开易撞 **64-DWORD 上限**；D3D12/Vulkan `Texture2DArray.GenerateMipmap` 抛 `NotSupportedException` | `TKWater` 与折射特效被迫每批次全屏 Grab+Mipgen；商业多纹理 Uber Shader 在 D3D12 上会创建根签名失败 |
| **E-R7** | Slang 后端一致性缺陷：[Standard.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/Standard.shader#L1349) `ShadowCaster` 忽略 `_AlphaClip`；[Tonemapper.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/Tonemapper.shader#L508-L540) SLANG `contrastMatrix()` 写错行导致破坏 alpha/对比度；`MeshRenderer`/`SkinnedMeshRenderer` 缺少每对象 `CastShadows`/`ReceiveShadows`；`TextureImporter` 默认 `sRGBSampling=false` 与 Unity 行为分歧 | 不透明物体透明通道误裁阴影、D3D12/Vulkan 色调对比度失真、LOD2 无法关闭阴影投射、移植 Shader 易发生 sRGB 过曝 |

### B. 光照、烘焙 GI、阴影与雾效
| ID | 缺口 / 缺陷 | 影响 |
|---|---|---|
| **E-L1** | [Scene.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Scene.cs#L435-L450) 与 [LightmapBinding.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/LightmapBinding.cs#L26-L98) **缺少 Directional Lightmap（方向图）与 ShadowMask / Distance Shadowmask / Subtractive 消费** | 桃园 2 页方向图与 ShadowMask 闲置，静态岩体/建筑法线失去间接光方向立体感，近距实时阴影与远距烘焙阴影无法平滑衔接 |
| **E-L2** | [DirectionalLight.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Lights/DirectionalLight.cs#L95-L163) 仅支持线性均匀级联划分、无级联混合与远距淡出、正交深度未做 Pancake 夹紧 | 角色近景阴影分辨率低、级联切缝明显、高大遮挡物阴影截断 |
| **E-L3** | `Scene.FogParams` 与 `StandardLighting.hlsl` **缺少 UE 式双层指数高度雾（Exponential Height Fog）及太阳方向内散射** | 桃园远景层次感与黄昏/夜雨大气氛围无法对齐 |

### C. 后处理与 RenderGraph 扩展性
| ID | 缺口 / 缺陷 | 影响 |
|---|---|---|
| **E-PP1** | 缺少 Volume 驱动的 **2D Strip / 3D LUT 与双 LUT 平滑渐变**；`BloomVolumeComponent` 缺 `SoftKnee`/`Diffusion`/`Tint`；缺少 **RadialBlur（径向模糊）、ScreenFlash / DarkScreen / Grayscale** Volume 组件；[CinematicEffects.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/Image%20Effects/CinematicEffects.cs#L211) GodRays `View * Projection` 矩阵顺序写反 | 无法对齐 jws2 的 `Lut0..5` 区域调色、Kino Bloom、受击/无双径向模糊与压黑特写 |
| **E-PP2** | [UniversalRenderPipeline.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/UniversalRenderPipeline.cs#L63-L457) `AddRendererFeature` 为 `internal`，[UniversalRenderData.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/UniversalRenderData.cs#L33-L34) 无序列化 Feature 列表；[LODGroup.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/LODGroup.cs#L26-L30) 与 `LodCrossFade.cs` 未接入 Dither 过渡 | 游戏工程无法插拔自定义 RenderFeature；LOD 切换硬跳变 |

### D. 蒙皮、人群、动画、布料、VFX、贴花与性能
| ID | 缺口 / 缺陷 | 影响 |
|---|---|---|
| **E-SK1** | [SkinnedPaletteAtlas.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/SkinnedPaletteAtlas.cs#L25-L26) 硬编码仅支持 `Default/Standard`；[SkinnedInstanceBatch.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/SkinnedInstanceBatch.cs#L32-L153) 拒绝 Light Probe SH (`_GIMode == 2`) 且存在 Morph Stride Bug | 自定义角色/怪物 Shader 无法走骨骼合批，开启 Light Probe 即退化为逐对象提交 |
| **E-SK2** | [com.xengine.gpu-animation](file:///d:/Engine/XEngine/Packages/com.xengine.gpu-animation/Runtime/Shaders/GpuAnimLit.shader#L72-L162) `GpuAnimLit.shader` 光照硬编码且不接阴影/雾/PBR，仅支持 VAT 无骨骼矩阵纹理模式、无动作混合与武器挂点 | 无法支撑商业无双类 50–200+ 黄巾兵同屏真实受光与持械冲锋 |
| **E-AN1** | [Animator.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Animator.cs#L332-L350) 与 `AnimatorControllerRuntime.cs` **忽略 `Animator.Speed`**；缺少 `AnimatorCullingMode` 与 `AnimatorUpdateMode`；编辑态根运动不可自动步进 | **动作游戏顿帧（Hitstop）与子弹时间失效**；离屏敌人仍全量求值动画 |
| **E-CL1** | [BoneCloth.cs](file:///d:/Engine/XEngine/Packages/com.xengine.magicacloth2/Runtime/BoneCloth.cs) 缺固定步长子步、Capsule/Plane 碰撞、角度/Backstop/瞬移限幅与横向约束 | 吕布长翎/披风、关羽长须、武将战袍易穿模或帧率抖动时炸飞 |
| **E-VX1** | [ParticleSystemComponent.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/ParticleSystem/ParticleSystemComponent.cs#L860-L993) 缺 `HorizontalBillboard`/`VerticalBillboard`、`SimulationSpeed`、`Mesh`/`Hemisphere`/`Donut` 发射形状、`Custom1.ZW`/`Custom2`、`LightModule` 数量上限；[UnityPrefabImporter.cs](file:///d:/Engine/XEngine/Packages/com.xengine.unityimporter/Editor/UnityPrefabImporter.cs) 未接入 `UnityParticleReader` | `PsEffect` 地面法阵、冲击波环、自定义顶点流溶解粒子与顿帧暂停无法完整还原 |
| **E-VX2** | [TrailRenderer.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/TrailRenderer.cs#L132-L151) 相机转动不重建网格、每帧分配数组、缺 `Emitting`/`WidthCurve`/`ColorGradient`/`TransformZ`；**缺少双挂点武器刀光组件（`WeaponTrailRenderer`）**；[ScreenSpaceDecal.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/ScreenSpaceDecal.shader#L158) `_NormalFade` 乘 0 且不支持自定义预警/地裂材质与排序 | 武将普攻/无双刀光、Boss 地面矩形/扇形/圆形预警与地裂效果缺失 |
| **E-PF1** | [StaticBatchRegistry.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/StaticBatchRegistry.cs#L188) 多相机切换每帧触发全量 `Rebuild`；`SceneComponentRegistry.RunRenderCollect` 每帧分配 `Frustum`；`RecomputeSkinning`/批处理构建单线程；D3D12 切场景 CommandBuffer 复用偶发异常；`Magick.NET-Q16-HDRI` NU1902/NU1903 审计告警 | 多相机（主相机+小地图/角色展示）性能雪崩，编辑器稳态 60 FPS 与正式发布受阻 |

### E. UI / CJK 字体、HUD、音频、相机、导航、物理与 Timeline
| ID | 缺口 / 缺陷 | 影响 |
|---|---|---|
| **E-UI1** | [UIFontSystem.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/UI/UIFontSystem.cs#L32-L51) 无 CJK 回退字体与多页/LRU 图集淘汰；[HudNumberWidget.cs](file:///d:/Engine/XEngine/Packages/com.xengine.hudmesh/Runtime/HudNumberWidget.cs#L196) 硬编码默认拉丁字体；[HudManager.cs](file:///d:/Engine/XEngine/Packages/com.xengine.hudmesh/Runtime/HudManager.cs#L182) `LateUpdate()` 为 `private void` 未覆盖虚方法；XGUI `Outline`/`Shadow` 在 `Text` 上失效；[DefaultUI.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/DefaultUI.shader#L85-L89) Stencil `Mask` 无 Alpha 裁剪；缺 UI 置灰/AlphaMask 着色器与 `RawImage` 直接绑定 `RenderTexture` | 游戏内中文全部变 `□□□□□`、战斗飘字无法显示“暴击/闪避”、圆形头像遮罩失效、文字无描边阴影导致战场背景中不可读 |
| **E-AU1** | [AudioSource.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Audio/AudioSource.cs#L538-L556) **`PlayOneShot` 停止覆盖主声道无法重叠播放**；[AudioListener.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Audio/AudioListener.cs#L61) `Update()` 传 `-Transform.Up` 导致 3D 左右声道翻转；`AudioSource.Volume` 漏乘混音增益；缺引擎级 `AudioEvent`/`SoundBank`（多 Clip 随机、音高/音量抖动、同音冷却与最大发声数限制） | 连续挥砍/多怪受击音效互相截断、3D 定位反向、无法商业化替代 Wwise 事件语义 |
| **E-CM1** | [com.xengine.cinemachine](file:///d:/Engine/XEngine/Packages/com.xengine.cinemachine/Runtime/) 仅 5 个 P0 文件，缺 `Impulse`（震屏）、`TargetGroup`（Boss 锁定）、Perlin 噪声、`BlenderSettings` 与带阻尼的 `SphereCast` 相机防穿墙 | 无法实现商业 ARPG 相机打击震屏、锁定吕布构图与平滑防穿墙 |
| **E-NV1** | [NavMeshAgent.cs](file:///d:/Engine/XEngine/Packages/com.xengine.ai.navigation/Runtime/NavMeshAgent.cs#L133) `SetDestination` 清零 `_currentSpeed` 且未接入 `NavMeshCrowd` RVO 避让，无 `Move(offset)`；`NavMeshObstacle` 缺少移动阈值；[CharacterController.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Physics/CharacterController.cs#L310) 碰撞查询硬编码 `LayerMask.Everything` 且缺 `Center`；静态 `Physics.*` 外观缺失 `Overlap*`/`BoxCast`/`CapsuleCast` | 追击目标时速度归零、小兵重叠成一团、角色控制器无法按层过滤武器/空气墙 |
| **E-TL1** | [PlayableDirector.cs](file:///d:/Engine/XEngine/Packages/com.xengine.timeline/Runtime/PlayableDirector.cs#L31) `_bindings` 未序列化；`AudioTrack` 每帧重定位导致卡顿；`ParticleTrack` 共享资产状态污染；缺 `CinemachineTrack`、`ControlTrack`、`Property/VolumeTrack` | 无法保存和播放 Boss 出场与无双大招过场演出 |

---

## 4. 全量分阶段执行计划（Phase 0 → Phase 6）

> **执行节奏**：每个节点严格做到 `设计/实现 → 单元测试 → 真实 Editor GameView（必要时含 Standalone）对照截图与 runtime_stats → 更新进度与证据 README → commit + push`。

### Phase 0：基线收口、分支治理与 Unity 真运行时参考基准
- **S0.1 分支整合与垃圾清理**（`SanGuoXEngine`）
  - 审阅并安全摘取已有高价值未合入改动：`ce7c38e`（[SanguoSceneBuilder.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Editor/Sanguo/SanguoSceneBuilder.cs) 延迟绑定子级 `LODGroup` 渲染器）、`06d2b7d`（地形控制图导入与测试基线）。
  - 在 `SanGuoXEngine` 建立单一主开发基线（并回合并至子模块 `main` 或单一整合分支），清理/归档 30+ 过期 `sub/sanguo-*` worktree，将本计划归档为权威执行基线并重置 `PORT-STATUS.md` 状态表。
- **S0.2 补全 Unity 导出器与“真运行时”对照基准**（`Tools/unity_export/`）
  - 升级 `export_scene.csx` 补导此前遗漏的完整源数据：
    1. `Root/Param`（`GlobalParamSetter` 全部 6 套黄昏/夜雨 `CommonParam` + `DifferentParam`：高度雾、`_GlobalLightMapColor`、`_ReflectionColor`、`_RotateSceneCubeMap`、`TK_LOD2Color`、`_BillBoardAmbientColor`、天空材质、6 张 `Lut0..5.png`、Bloom/ColorGrading 参数）。
    2. `MeshPainter`（两块地形各 4 组 `float[16]` 数组）、`RuntimeBillBoardItem`（109 个公告板 `UVOffsetArray` + `AddColor`）、`SceneDetailManager`（`_optimizeObjects` 隐藏层级、`ScenePsCullingDistance`、`NoBatchCount`/`InstancingCount`）。
    3. 全部 **125 个场景 `ParticleSystem`** 完整模块参数、**21 个蒙皮场景物件**（旗帜/油纸灯模型与循环动画）、**16 个 SpeedTree `.asset` 网格**（导出为中性 FBX/Mesh）、全部 **Collider** 与 **NavMesh** / `TerrainInfo/*.bytes` 可行走面。
  - **重建真正的 Unity 商业参考截图基准**：在只读 jws2 编辑器内，以 `BaseCamera.prefab` 同等渲染管线（`PostProcessMain` 开启 `EnableNewBloom` + `EnableColorGrading` + `ACES` + `Lut0` + `GlobalParamSetter` 生效 + 指定质量档 `Beautiful/Good/Simple` 与统一 `lodBias`）重新抓取 6 组黄金机位参考图（`close` 道路桥梁、`mid` 桃林战场、`panorama` 全景、`waterfall` 瀑布水池、`hero_studio` 五英雄商业 Shader 近景、`battle_action` 实战机位）及英雄技能关键帧条带，彻底取代此前“裸 Edit-Mode 相机”旧参考图。
- **Phase 0 门禁**：新导出 JSON 与 6 组黄金参考图归档至 `docs/evidence/v2-baseline/`；子模块分支唯一干净；`NoLuaGuardTests` 全绿。

---

### Phase 1：引擎渲染、着色器、光照与后处理底座补齐（全部在引擎 `main` 逐节点提交）

| 节点 | 所在仓库/路径 | 核心工程内容 | 验收标准与测试 |
|---|---|---|---|
| **E1.1 全局 Uniform、Texture2DArray 与全局关键字** | `XEngine.Runtime` (`main`) | ① 在 [GenericMaterialUniformPacking.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/GenericMaterialUniformPacking.cs) 增加 `PropertyState.s_global*` 回退查找（Scalar/Vec/Color/Matrix/FloatArray）；② 暴露公开 `Shader.SetGlobal*`（含 `SetGlobalFloatArray`/`SetGlobalVectorArray`/`SetGlobalTextureCube`/`SetGlobalTexture2DArray`）；③ 在 D3D12/Vulkan/OpenGL/Metal/WebGPU 接入 `SetGlobalTexture2DArray` 与 `SetGlobalTexture3D`；④ 实现全局着色器关键字 `Shader.EnableKeyword`/`DisableKeyword` 并接入变体选择与状态哈希 | D3D12 / Vulkan / OpenGL 三后端单测：自定义 Slang Shader 读取全局 Color/Vector/FloatArray/Texture2DArray 与切换全局关键字像素一致 |
| **E1.2 每材质 `TextureCube` 与原生 Cubemap 导入器 / 探针烘焙** | `XEngine.Runtime` + `XEngine.Editor` (`main`) | ① `ShaderPropertyType` 新增 `TextureCube`，`ShaderParser` 支持 `TextureCube` 属性，`MaterialUniforms.ApplyTextureBindings` 与 `PropertyState.ComputeHash` 全后端补齐每材质 `TextureCube`；② 在 [TextureImporter.cs](file:///d:/Engine/XEngine/XEngine.Editor/AssetsDatabase/Importers/TextureImporter.cs) 实现原生 **Cubemap 导入模式**（支持 Equirectangular HDR/EXR、6-Face Cross、DDS 转为带 GGX 预滤波 MipChain 的 `Cubemap` 资产，支持 HDR 解码参数）；③ 实现 [ReflectionProbe.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Rendering/ReflectionProbe.cs) 真正的 6 面渲染 + GGX 卷积与 Cubemap Y 轴旋转（`_RotateSceneCubeMap`） | 用桃园 `Tex_hdr_the_sky_dusk.hdr` 与角色自带 SpecCube 导入验证：金属球在 D3D12/Vulkan/OpenGL 正确反射且粗糙度 Mip 平滑过渡 |
| **E1.3 分离 Alpha 混合因子与 3D 透明/多 Pass 排序修复** | `XEngine.Runtime` (`main`) | ① 将 [Primitives.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Graphics/Primitives.cs) `RasterizerState` 扩展为独立 RGB/Alpha 混合因子与 `BlendOp`（移除死代码 `BlendStateDescription.cs`），同步更新 D3D12/Vulkan/OpenGL/Metal/WebGPU 管线创建与 `ShaderParser`（支持 `Blend SrcRGB DstRGB, SrcA DstA`、`BlendOp`）；② **修复 [RenderPipeline.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/RenderPipeline.cs#L708-L711) 3D 透明排序 Bug**（改为纯相机空间深度/距离排序，仅 2D 正交保留 Z-Layer）；③ 修复多 Pass 材质（Opaque Cutout + Transparent Front + Transparent Back）在显式 `RenderQueue` 与 `RenderOrder` 偏移下的分桶与按对象逐 Pass 顺序提交 | 3-Pass 透明头发测试场景 360° 旋转相机无排序穿帮；分离 Alpha 混合单测三后端通过 |
| **E1.4 `MaterialPropertyBlock`、UV3/UV4、`_CameraOpaqueTexture` 与 D3D12 根签名压缩** | `XEngine.Runtime` (`main`) | ① 新增商业标准 `MaterialPropertyBlock`（支持 Float/Int/Vector/Color/Matrix/FloatArray/Texture），绑定到 `MeshRenderer`/`SkinnedMeshRenderer` 并在批处理哈希与合批/实例路径正确隔离；② [Mesh.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Resources/Mesh.cs) 与 `ModelImporter` 扩展 `UV3`/`UV4`（`TEXCOORD2`/`TEXCOORD3`）顶点流；③ `UniversalAdditionalCameraData` 新增 `RequiresOpaqueTexture`（及 Shader `RequireOpaqueTexture` Tag），支持多水体/折射材质共享单次 `_CameraOpaqueTexture` 拷贝；④ 优化 [D3D12GraphicsDevice.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Graphics/D3D12/D3D12GraphicsDevice.cs#L1053-L1078) 根签名：按频次将 SRV/Sampler 合并为连续 DescriptorTable，彻底突破 64-DWORD 上限；补齐 D3D12/Vulkan `Texture2DArray.GenerateMipmap` | 单测覆盖 `MaterialPropertyBlock` 同材质多实例差异渲染、16+ 纹理 Uber Shader 在 D3D12 正常编译运行、水体折射单次 Opaque 拷贝验证 |
| **E1.5 Slang 一致性修复与每对象阴影控制** | `XEngine.Runtime` + `XEngine.Editor` (`main`) | ① 修复 [Standard.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/Standard.shader#L1349) SLANG `ShadowCaster` 漏判 `_AlphaClip`；② 修复 [Tonemapper.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/Tonemapper.shader#L508-L540) SLANG `contrastMatrix()` 行列转置 Bug；③ 为 `MeshRenderer`/`SkinnedMeshRenderer` 增加序列化 `ShadowCastingMode`（Off/On/TwoSided/ShadowsOnly）与 `ReceiveShadows`；④ 梳理 `TextureImporter` 硬件 `sRGBSampling` 策略（提供 Unity 兼容预设使颜色纹理默认硬件 sRGB 采样，避免移植 Shader 双重/缺失 Gamma 转换） | D3D12/Vulkan vs OpenGL 同帧像素差 `< 1/255`；不透明低 Alpha 纹理不再错误裁切阴影；`CastShadows=Off` 在 Frame Debugger 零阴影 Draw |
| **E1.6 烘焙 GI 完备消费（方向图 + ShadowMask + 级联阴影升级）** | `XEngine.Runtime` (`main`) | ① [Scene.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Scene.cs) `BakedLighting` 扩展 `DirectionalLightmaps` 与 `ShadowMasks`（及 `MixedLightingMode`: BakedIndirect / Shadowmask / DistanceShadowmask / Subtractive）；② [LightmapBinding.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/LightmapBinding.cs) 与公共 `ShaderLibrary` 补齐 `DecodeDirectionalLightmap` 与 `SampleShadowMask` + 实时/烘焙阴影距离混合；③ [DirectionalLight.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Lights/DirectionalLight.cs) 支持可配 4 级联比例（如 `0.06/0.20/0.46`）、级联平滑混合、远距阴影淡出与 Pancake 深度夹紧 | 桃园单块岩体/地面 A/B 验收：开启方向图后法线凹凸立体感恢复，开启 Distance Shadowmask 后近距实时阴影与远距烘焙阴影无缝融合 |
| **E1.7 指数高度雾、商业后处理与公开 `RendererFeature` / LOD Dither** | `XEngine.Runtime` (`main`) | ① `Scene.FogParams` 新增 `ExponentialHeightFog`（双层高度密度、起始距离、截止距离、最大不透明度、太阳方向内散射颜色/指数/起始距离）并提供公共 Slang/GLSL `HeightFog.hlsl` 头文件供前景、水体、天空盒复用；② 新增/升级 Volume 组件：`ColorGradingLutVolumeComponent`（支持 2D Strip LUT / 3D LUT + 双 LUT 权重平滑过渡）、`BloomVolumeComponent`（补充 SoftKnee/Diffusion/Tint 与 Kino 4-tap/13-tap 降采样+升采样）、`RadialBlurVolumeComponent`、`ScreenFadeVolumeComponent`（闪白/压黑/置灰）；③ 修复 [CinematicEffects.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/Image%20Effects/CinematicEffects.cs#L211) GodRays `Proj * View` 矩阵顺序与深度依赖声明；④ 将 `UniversalRenderData.RendererFeatures` 序列化并公开 `RendererFeature` 注册 API；⑤ 接通 `LODGroup` + `LodCrossFade` Dither 过渡 | 全套后处理回归单测 + 桃园 6 套 `Lut0..5` 切换与高度雾/径向模糊/闪白截图验收（D3D12 + Vulkan） |

---

### Phase 2：桃园全场景视觉 1:1 对齐（`SanGuoXEngine`，逐节点提交）

| 节点 | 核心内容 | 对齐目标与验收 |
|---|---|---|
| **S2.1 `GlobalParamSetter` 与场景氛围中枢** | 移植 C# `SanguoGlobalParamController`，完整载入导出的 6 套桃园预设（黄昏 0/1/2/4 与夜雨 5/6）：驱动方向光、环境光、`_GlobalLightMapColor`、`_ReflectionColor`、`_RotateSceneCubeMap`、`TK_LOD2Color`、`_BillBoardAmbientColor`、UE 双层高度雾、Kino Bloom、ACES + `Lut0..5` 平滑过渡与天空切换 | 编辑器内一键切换黄昏/夜雨预设，全局 Uniform 与后处理参数与 jws2 逐项一致 |
| **S2.2 天空盒与真实 IBL 对齐** | 废弃 `SkyPanorama.shader` 的二次压暗逻辑，编写 `Sanguo/SkyCubemap.shader`（1:1 复刻 [S_Standard_Skybox_Cubed.shader](file:///F:/jws2/Shaders/RayShader/S_Standard_Skybox_Cubed.shader)：Y 轴 `_Rotation=99°`、`_Tint * ColorSpaceDouble`、`_Exposure`、`_DarkScreen`、高度雾）；使用 E1.2 原生 Cubemap 导入器导入 `Tex_taoyuan_sky_Cube` 与 `Tex_hdr_the_sky_dusk.hdr`（GGX MipChain）驱动场景反射探针 | 彻底消除泥沼暗绿天空，恢复明亮金橙黄昏云层与正确太阳方位 |
| **S2.3 桃园地形 16 合一图集正式落地** | 基于 E1.4 `MaterialPropertyBlock` + E1.6 方向图/ShadowMask + E1.7 高度雾，重写 `Sanguo/TerrainAtlas.shader`（完整复刻 `MetallicTerrain` 3 层混合、局部 XZ 世界平铺、ViewZ MipLOD、16px 单元保护边距、动态读 `MeshPainter` 4×16 浮点数组），升级 [SanguoSceneGenerator.cs](file:///d:/Engine/XEngine/SanGuoXEngine/Assets/Editor/Sanguo/SanguoSceneGenerator.cs) 按源着色器路由映射 | 路面碎石、草土过渡、桥接缝、光照图与实时阴影在近/中/远三机位对齐 Unity |
| **S2.4 场景 PBR、LOD0/1/2 材质族、延迟 LOD 绑定与 SpeedTree** | ① 编写 `Sanguo/Scene.shader`（47 材质：`BRDF2` + `_Occlusion*0.8` + `_SpecularBloom` + 方向图 + ShadowMask + 高度雾 + `_CustomEmission`）、`Sanguo/SceneLod1.shader`（30 材质：`BRDF3`）、`Sanguo/SceneLod2.shader`（19 材质：`BRDF5` + `TK_LOD2Color` + 高度雾）；② 合入延迟子级 LOD 绑定修复（`ce7c38e`）并补全 `SceneDetailManager` 规则（`Hid_lod0/1`、`CastShadows=Off` on LOD2、匹配 `LodBias`）；③ 导入 16 个缺失的 SpeedTree 网格与材质 | 消除岩体死黑面、消除重影、建筑/桃树/竹林/岩体轮廓与数量同机位对齐 Unity |
| **S2.5 植被风摆与 109 个树/竹公告板** | ① 编写 `Sanguo/ScenePlant.shader`（83 节点）、`Sanguo/ScenePbrPlant.shader`（84 节点，含透光散射）与 `Sanguo/SceneGrass.shader`（119 节点），实现 `_WAGGLE` 顶点风摆（主 Pass + ShadowCaster 同步摆动）与双面 AlphaTest；② 编写 `Sanguo/BillBoard.shader`（复刻 [BillBoardPlant.shader](file:///F:/jws2/Shaders/Scene/BillBoard/BillBoardPlant.shader) / [TK_Scene_BillBoard.shader](file:///F:/jws2/Shaders/Scene/BillBoard/TK_Scene_BillBoard.shader)）并移植 `SanguoBillboardItem`（通过 `MaterialPropertyBlock` 上传 `_TreePosition`/`_UV_Offset`/`_AddColor`） | 109 个灰绿竖直纸片尖刺彻底消失，恢复自然朝向相机且受光雾融合的远景竹林/桃树 |
| **S2.6 水体、瀑布、598 远景序列帧军阵与 21 蒙皮动态景物** | ① 编写 `Sanguo/TKWater.shader`（复刻 [TKWaterCginc.cginc](file:///F:/jws2/Shaders/Scene/TKWaterCginc.cginc)：双层波纹法线、`_CameraDepthTexture` 深度梯度与岸边浪花泡沫、`_CameraOpaqueTexture` 水底折射、Cubemap 菲涅耳反射与太阳高光、高度雾）；② 编写 `Sanguo/WaterFall2.shader`（10 处瀑布双层旋转滚动+噪波扰动+Mask 透明）；③ 编写 `Sanguo/Sequence.shader`（598 处远景军阵翻页动画）；④ 在 `SanguoSceneBuilder` 接入 21 个蒙皮旗帜（`Flag_HuangJinJunQi2`）与油纸灯（`Youzhideng01`）循环动画 | 瀑布、水池、飘动战旗、摇曳灯笼与远景军阵全部恢复动态视觉，对齐 `panorama` 参考帧 |
| **S2.7 场景 125 粒子系统与 93 篝火/烟雾/光晕特效** | 编写场景 VFX 着色器（`Sanguo/CjFire01`、`Sanguo/Smoke01`、`Sanguo/EffectAdd`、`Sanguo/EffectAlpha`、`Sanguo/Point01`、`Sanguo/DistortAdd`），由 `SanguoSceneBuilder` 还原全部 125 个 `ParticleSystem`（篝火 `PT_Cj_Fire_02`、火星、烟雾、瀑布水汽、落花）及 93 个火焰网格 | `close`/`mid`/`panorama` 中所有火堆、火把、烟雾与水雾全部点亮且带 Bloom 辉光 |

- **Phase 2 里程碑闸门**：4 机位（`close`/`mid`/`panorama`/`waterfall`）+ 夜雨切换，Unity 真运行时 vs XEngine D3D12 & Vulkan 并排验收通过，ROI 色差/轮廓/光照/透明度无明显结构偏差。

---

### Phase 3：引擎蒙皮/动画/布料/GPU 人群底座 + 五英雄与吕布/黄巾兵保真对齐

#### 3A. 引擎与包底座节点（`main` / `pkg/*`）
- **E3.1 泛化蒙皮调色板与蒙皮 GPU Instancing（`XEngine.Runtime`，`main`）**：
  - 解除 [SkinnedPaletteAtlas.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/SkinnedPaletteAtlas.cs#L25-L26) 对 `Default/Standard` 的硬编码限制（改为基于 Shader 声明支持 `SKINNED_PALETTE_ATLAS` / `SKINNED_INSTANCING` 标签）；
  - 解除 [SkinnedInstanceBatch.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/SkinnedInstanceBatch.cs#L32) 对 Light Probe SH（`_GIMode == 2`）的屏蔽（按组或每实例注入 SH），修复 `SkinnedInstanceBatch.cs:153` Morph Atlas 步长 Bug。
- **E3.2 商业级 GPU 骨骼矩阵蒙皮人群升级（`Packages/com.xengine.gpu-animation`，`pkg/gpu-skinning-crowd`）**：
  - 修复 `GpuAnimLit.shader` 硬编码太阳光/环境光缺陷，接入引擎真实场景光照、实时阴影接收/投射、高度雾、PBR 法线与 IBL；
  - 新增 **GPU 骨骼矩阵纹理蒙皮模式（Bone-Matrix Texture Skinning）**（对标 [S_Standard_GPUSkinningInclude.cginc](file:///F:/jws2/Shaders/RayShader/S_Standard_GPUSkinningInclude.cginc)）：支持 `RGBA16F/RGBA32F` 骨骼矩阵烘焙、双帧/跨动作插值混合（Crossfade）、每实例 `MaterialPropertyBlock`/InstanceData 帧段控制、视锥剔除与武器静态挂点。
- **E3.3 `Animator` 商业动作游戏修复（`XEngine.Runtime`，`main`）**：
  - 修复 [Animator.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Animator.cs#L332-L350) 与 `AnimatorControllerRuntime.cs` 忽略 `Animator.Speed` 的 Bug（使 `Speed = 0` 顿帧与 `0.2` 慢动作对 FSM 状态机与 BlendTree 100% 生效）；
  - 新增 `AnimatorCullingMode`（`AlwaysAnimate` / `CullUpdateTransforms` / `CullCompletely`）与 `AnimatorUpdateMode`（`Normal` / `AnimatePhysics` / `UnscaledTime`）；补齐 Edit-Mode 控制器绑定与根运动预览支持。
- **E3.4 角色次级动态布料与飘带加固（`Packages/com.xengine.magicacloth2`，`pkg/magicacloth2-hardening`）**：
  - 为 [BoneCloth.cs](file:///d:/Engine/XEngine/Packages/com.xengine.magicacloth2/Runtime/BoneCloth.cs) 补齐：固定步长子步积分（防止掉帧炸飞）、`CapsuleCollider`/`PlaneCollider` 身体防穿模、骨骼最大偏转角与 Backstop 限制、瞬移/切角色距离阈值重置、链间横向约束与距离 LOD 降频。

#### 3B. `SanGuoXEngine` 角色与敌军全量对齐节点
- **S3.1 完整移植 `RayShader` 角色 PBR 着色器族**：
  - 编写 Slang/GLSL 完整着色器族（接入 `SKINNED_PALETTE_ATLAS`、高度雾、实时级联阴影与 ShadowCaster）：
    1. `Sanguo/Hero.shader`（15 材质）：`BRDF2` + `_DarkFaceIntensity` 暗部抬亮 + 每材质 `_Unity_SpecCube`（`_CubeStrength`）+ `TK_unity_SH*` 预烘焙环境 SH + 视图方向边缘光 `_RimLightColor` + 受击闪白曲线 `_Rim`（`MaterialPropertyBlock` 驱动）+ 自发光呼吸 + Specular Bloom + 4 区染色（`_PassColor`）+ 死亡溶解（`_DISSOLUTION`）。
    2. `Sanguo/Skin.shader`（6 材质）：在 `Hero` 基础上增加 `_FAKESKIN` `_SSSLUT` 次表面散射查表、`_BackColor` 暗面暖色、`_SkinNl` 阴影柔化、`_SkinLightScale` 与 `_BumpMapBlur` 法线模糊。
    3. `Sanguo/Hair.shader`（5 材质）：严格 3-Pass 渲染——`Pass 0` Opaque AlphaTest 写深度核心、`Pass 1` Transparent `Cull Front` + `Blend SrcAlpha OneMinusSrcAlpha, One One`（背面柔边，反转法线 `_CULLFRONT`）、`Pass 2` Transparent `Cull Back` + `Blend SrcAlpha OneMinusSrcAlpha, One One`（正面柔边），双瓣 Kajiya-Kay `RayStrandSpecular` 各向异性高光 + `ShadowCaster`！
    4. `Sanguo/Monster.shader` & `Sanguo/MonsterGpuSkinning.shader`（黄巾小兵与 GPU 人群专用，支持受击闪白与死亡溶解）。
- **S3.2 五英雄（赵云/关羽/刘备/张飞/吕布）商业级材质、武器与布料对齐**：
  - 导入 5 位英雄对应的 `_SSSLUT`、每材质 `_Unity_SpecCube`（经 E1.2 转为原生 Cubemap）、`TK_unity_SH*` 系数、完整武器模型挂点与受击闪白控制；
  - 为吕布双红翎与披风、关羽长须与下摆、赵云/刘备/张飞战袍飘带配置 `BoneCloth` + 身体 Capsule 碰撞体，消除僵硬穿模。
- **S3.3 黄巾军多兵种与 GPU 蒙皮人群接入**：
  - 导入 `Monster_YellowArmy` 真实多兵种（刀兵 `Dao`、刀盾兵 `DaoDun`、弓箭兵 `GongJian`、火把兵 `HuoBa` 等）武器/贴图/动作，烘焙为 E3.2 GPU 骨骼矩阵蒙皮人群资源；
  - 彻底取消 `DefaultMaxEnemyViewCount = 4` 的演示裁剪，使 50–200+ 黄巾兵真实同屏以极少 Instanced Draw 渲染。
- **Phase 3 里程碑闸门**：五英雄中性棚与桃园实景近景 A/B 对比，视觉全面对齐 Unity **商业游戏着色器**（原 `heroes-four-way.png` 第一行，而非第二行 Standard）；头发 360° 透明层次与各向异性高光对齐；100 名 GPU 蒙皮黄巾兵同屏流畅运行。

---

### Phase 4：引擎 VFX/刀光/贴花/相机/导航/物理底座 + 技能特效与动作战斗闭环

#### 4A. 引擎与包底座节点（`main` / `pkg/*`）
- **E4.1 粒子系统商业能力补齐与 `UnityImporter` 接通（`XEngine.Runtime` + `Packages/com.xengine.unityimporter`）**：
  - 为 `ParticleSystemComponent` 补齐：`HorizontalBillboard` / `VerticalBillboard` 渲染模式、`Facing` / `Velocity` 对齐、`SimulationSpeed`（受击顿帧/慢动作联动）、`Mesh` / `Hemisphere` / `Donut` 发射形状、`Custom1.ZW` & `Custom2` 顶点流、`LightModule` 概率与 `MaxLights` 上限、`TrailsModule` Ribbon 模式与纹理平铺；
  - 将 `UnityParticleReader` 正式接入 `UnityPrefabImporter`，支持通用 Unity VFX Prefab 与粒子材质导入。
- **E4.2 修复 `TrailRenderer` 并新增双挂点 `WeaponTrailRenderer`（`XEngine.Runtime`，`main`）**：
  - 修复 [TrailRenderer.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/TrailRenderer.cs#L132-L151) 相机旋转不刷新 Bug 与每帧数组分配，补齐 `Emitting`、`Clear()`、`WidthCurve`、`ColorGradient`、`TextureMode`、`TransformZ` 对齐；
  - 新增商业动作游戏标配 **`WeaponTrailRenderer`**（剑尖/剑柄双 Transform 挂点 + Catmull-Rom 细分平滑弧面 + 独立 UV/Alpha 淡出 + 顿帧冻结），直接服务刀光着色器。
- **E4.3 屏幕空间贴花商业化升级（`XEngine.Runtime`，`main`）**：
  - 升级 `DecalProjector` 与 `ScreenSpaceDecalPass`：允许指定自定义 Decal 材质（支持 Additive 发光预警框/圆/扇形、AlphaBlend 地裂焦痕）、修复 [ScreenSpaceDecal.shader](file:///d:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/ScreenSpaceDecal.shader#L158) `_NormalFade * 0.0` 失效 Bug、支持 UV Tiling/Offset/Flipbook 与 `DrawOrder` 排序。
- **E4.4 `Cinemachine` 商业动作相机补齐（`Packages/com.xengine.cinemachine`，`pkg/cinemachine-action`）**：
  - 新增 `CinemachineImpulseSource` / `CinemachineImpulseListener`（衰减曲线 + 方向冲击震屏）、`CinemachineTargetGroup`（玩家+Boss 锁定双目标构图）、`CinemachineBasicMultiChannelPerlin`、按机位对配置的 `CinemachineBlenderSettings`、以及 `SphereCast` 带平滑回弹阻尼的 `CinemachineCollider`。
- **E4.5 导航与物理实战修复（`Packages/com.xengine.ai.navigation` + `XEngine.Runtime`）**：
  - 修复 [NavMeshAgent.cs](file:///d:/Engine/XEngine/Packages/com.xengine.ai.navigation/Runtime/NavMeshAgent.cs#L133) `SetDestination` 清零 `_currentSpeed` 的缺陷；将 `NavMeshCrowd`（RVO 避让）集成到 `NavMeshAgent` 使群怪自然散开包抄；新增 `NavMeshAgent.Move(offset)` 约束根运动/击退不出界；为 `NavMeshObstacle` 增加移动阈值防每帧重建；
  - 为 [CharacterController.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Physics/CharacterController.cs#L310) 补齐 `CollisionLayerMask` 与 `Center` 偏移；补齐静态 `Physics.*` 外观（`OverlapSphere/Box/Capsule`、`BoxCast`、`CapsuleCast`、`SphereCastAll`）。

#### 4B. `SanGuoXEngine` 全技能 VFX 与动作战斗对齐节点
- **S4.1 彻底移除假演示坐标系，接入真实地形/NavMesh 与 234 敌人真实布阵**：
  - 删除 `SanguoBattleDriver` 中 `UsePresentationFrame`、`PresentationDepthScale=0.15f`、`BaseY=180f` 与 `DefaultMaxEnemyViewCount=4` 等临时脚手架；
  - 烘焙/导入桃园真实 `NavMesh`（对接 `TerrainInfo` 边界与场景碰撞体），所有英雄、吕布与黄巾兵均真实贴地走位、受空气墙/坡度约束，由 `NavMeshCrowd` 避让，彻底消除“吕布站在石头顶上”“黄巾兵挤成一团”的穿帮。
- **S4.2 `PsEffect` 全技能特效管线与核心 VFX 着色器移植**：
  - 梳理五英雄（普攻 1–4 段、技能 1–3、无双大招、闪避、受击、命中火花）及吕布 Boss 招式用到的 `PsEffect` Prefab，批量转换为原生粒子/网格特效 Prefab 与 `SanguoEffectTimeline`（对标 `PsRoot`/`PsActionEffect`）；
  - 移植核心 jws2 特效着色器家族：`Sanguo/VfxDissolve`（软硬边勾边溶解）、`Sanguo/VfxDistort`（屏幕热浪扭曲，复刻 `S_Niuqu`）、`Sanguo/VfxWeaponTrail`（复刻 `S_04_dao_guang` / `S_04_dao_guang_add`）、`Sanguo/VfxFlowLight`（UV 流动/旋转/噪波）、`Sanguo/VfxFresnel`、`Sanguo/VfxWarnDecal`（Boss 矩形/圆形/扇形地面预警 `S_Add_WarnBox`/`S_Add_WarnCircle`/`S_Sector`）与 `Sanguo/VfxGroundCrack`（地裂贴花 `S_dihen`）。
- **S4.3 商业级动作战斗手感闭环（“打击感”与连段 AI）**：
  - 全面接通：**受击顿帧**（`Animator.Speed = 0` + `ParticleSystem.SimulationSpeed = 0` 按招式表毫秒冻结）、**受击闪白边缘光**（`MaterialPropertyBlock` 写 `_RimParamsUsed`/`_RimColorUsed`）、**Cinemachine Impulse 方向震屏**、**重击/大招径向模糊 + 屏幕压黑 + 击杀慢镜头**、**精准闪避/无敌帧/霸体/击退/浮空/倒地起身**、**1–4 键切将（带出场技/离场技与 3 名队友 AI）**、**吕布多阶段 Boss AI（预警红圈→大招→破防硬直）**。
- **Phase 4 里程碑闸门**：每个英雄核心技能与吕布招式输出同归一化时间点 Unity vs XEngine 特效帧条对照；完整 234 敌人实战流程录屏帧验收（贴地无穿石、刀光/预警/受击反馈齐全）。

---

### Phase 5：引擎 UI/CJK 字体/音频/Timeline 底座 + 商业化 HUD、Wwise 音频与过场演出

#### 5A. 引擎与包底座节点（`main` / `pkg/*`）
- **E5.1 CJK 字体与商业 XGUI / Hudmesh 全面修复（`XEngine.Runtime` + `com.xengine.xgui` + `com.xengine.hudmesh`）**：
  - **彻底根除 `□□□□□` 豆腐块**：在运行时 [UIFontSystem.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/UI/UIFontSystem.cs) 自动注册系统 CJK 回退字体（Windows `Microsoft YaHei` / macOS `PingFang SC` / Linux `Noto Sans CJK`）并开放公开配置 API；为 `FontAsset` 增加序列化 `FallbackFonts` 链；支持多页或 LRU 策略防止 4096² CJK 字库图集耗尽；
  - 修复 [HudNumberWidget.cs](file:///d:/Engine/XEngine/Packages/com.xengine.hudmesh/Runtime/HudNumberWidget.cs#L196) 硬编码默认字体，允许 `HudNumberStyle` 指定字体；修复 [HudManager.cs](file:///d:/Engine/XEngine/Packages/com.xengine.hudmesh/Runtime/HudManager.cs#L182) `private void LateUpdate()` 未覆盖虚方法的 Bug；
  - 升级 `DefaultText.shader` 原生支持 **SDF 描边（Outline）、底阴影（Underlay）与辉光（Glow）**（彻底修复 XGUI `Text` 上描边/阴影失效问题）；
  - 修复 `DefaultUI.shader` Stencil `Mask` 增加 Alpha 裁剪（支持圆形/异形头像遮罩）；新增内置 `UI/Grayscale` 与 `UI/AlphaMask` 着色器；允许 `RawImage` 直接引用 `RenderTexture`（供小地图/3D 武将头像使用）。
- **E5.2 音频引擎重叠发声、3D 声场与商业 `AudioEvent` 补齐（`XEngine.Runtime`，`main`）**：
  - 修复 [AudioSource.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Audio/AudioSource.cs#L538-L556) `PlayOneShot` 相互覆盖 Bug（改为内置池化重叠 OneShot 声道）；修复 [AudioListener.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Components/Audio/AudioListener.cs#L61) 反转 Up 轴导致左右声道颠倒 Bug 与 `Volume` 混音增益 Bug；
  - 新增引擎通用 `AudioEventAsset` / `AudioEventPlayer`（多 Clip 随机/不重复抽取、Pitch/Volume 随机范围、同事件冷却时间、最大同屏发声数 & 优先级抢占、`AudioMixerGroup` 总线绑定与 Ducking）。
- **E5.3 Timeline 序列化与过场轨道补齐（`Packages/com.xengine.timeline`，`pkg/timeline-commercial`）**：
  - 序列化 `PlayableDirector` 轨道绑定与 `SignalReceiver` 回调；修复 `AudioTrack` 每帧重定位卡顿与 `ParticleTrack` 共享资产状态污染；新增 `CinemachineTrack`（机位平滑切镜）、`ControlTrack` 与 `Volume/PropertyTrack`。

#### 5B. `SanGuoXEngine` 商业 UI、真 Wwise 音频与过场演出节点
- **S5.1 商业级战斗 UI 与头顶 HUD**（参考 `F:\jws2\client\Assets\UI\View\Battle\` 布局）：
  - 主 HUD：当前操控武将头像 + HP/无双槽、左侧 4 武将切将栏（含圆形冷却 `Radial360` 与阵亡置灰）、右下普攻/闪避/3 技能/无双按钮（含 CD 遮罩与可用发光）、顶部吕布 Boss 多管血条 + 霸体/破防条、右侧动态连击数（`Combo` 弹性缩放动画）、战场目标提示、暂停/画质档切换与胜负结算重开界面；
  - 世界空间 `Hudmesh`：小兵与队友头顶血条、多色浮空伤害数字（普通/暴击/受击/“闪避”“格挡”“破防” CJK 飘字），**零豆腐块**。
- **S5.2 真 Wwise → OGG 音频转码与全事件表接入**：
  - 完善 `Tools/wwise2ogg/`（`vgmstream-cli` 解码 + `ffmpeg -c:a libvorbis` 编码，带时长 ±20 ms 校验），转换范围内全部音库（赵云/关羽/张飞/刘备/吕布 SFX + 中文配音 VO、`Hits`、`Footstep`、`Monster`、`MUSIC` 战斗主题曲）；
  - 离线解析 `SoundbanksInfo.xml` + `effect-sound.cfg` + `AnimSound.lua` 生成原生 `AudioEventAsset` 与事件映射表，配置 `AudioMixer`（Master / BGM / SFX / VO / Ambience 总线与大招压低 BGM Ducking），彻底替换 `SanguoAudioDirector` 中的正弦波占位音。
- **S5.3 Boss 出场与无双特写过场验证（Timeline）**：
  - 使用 E5.3 `Timeline` 制作 1 段「桃园吕布登场」过场与 1 段「无双大招特写」（融合动画轨 + Cinemachine 切镜轨 + 特效轨 + 配音音效轨 + 景深/暗屏/黑边后处理轨），验证引擎商业演出管线。
- **Phase 5 里程碑闸门**：实机战斗 UI 中文字体锐利带描边、零 `□□□□□`；连续挥砍/多怪命中/配音/BGM 重叠自然且 3D 定位准确；Boss 登场与胜负重开全流程通畅。

---

### Phase 6：性能收敛、稳定性修复、三后端终验与商业化出包验证

#### 6A. 引擎性能与发布修复（`main`）
- **E6.1 渲染与 CPU 热路径优化**：
  - 修复 [StaticBatchRegistry.cs](file:///d:/Engine/XEngine/XEngine.Runtime/Rendering/StaticBatchRegistry.cs#L188) 多相机每帧重建抖动（按相机缓存可见性，不销毁静态批次）；
  - 消除 `SceneComponentRegistry.RunRenderCollect` 每帧 `Frustum` 数组分配，缓存 `Scene.Render` 活跃相机列表；
  - 将 `SkinnedMeshRenderer.RecomputeSkinning` 与 `RenderPipeline.DrawRenderables` 关键遍历并行化（`JobSystem.ParallelFor`），并落实 HotPath 零分配回归基准。
- **E6.2 编辑器稳定性与安全审计清零**：
  - 根治 D3D12 场景重开偶发 CommandBuffer 复用异常；
  - 升级/替换含 NU1902/NU1903 安全告警的 `Magick.NET-Q16-HDRI 14.13.0` 依赖，确保发布零高危告警。

#### 6B. `SanGuoXEngine` 商业性能验收、三后端矩阵与出包
- **S6.1 商业满载性能收敛与长稳压测**：
  - 在 **RenderScale=1.0、全场景特效/水体/高度雾/后处理/音频/UI 全开、234 逻辑敌人 + 50–100+ 同屏真实 GPU 蒙皮士兵 + 4 英雄 + 吕布** 的真实满载下：
    - 1280×720 Editor Play：**稳态 FPS ≥ 60、CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms**；
    - 1920×1080 Standalone Player：**稳态 FPS ≥ 60、CPU P95 ≤ 16.6 ms、GPU ≤ 16.6 ms**；
    - 10 分钟连续战斗 + 连续 5 次 `RestartBattle` 内存零持续增长、GC Gen2 稳定、零报错。
- **S6.2 三后端全量验收矩阵**：
  - D3D12（主验收 3 次采样 + Frame Debugger 逐 Pass 审计）、Vulkan（同机位视觉 + 合批 + 性能回归）、OpenGL（兼容性与功能降级基线），所有证据归档至 `SanGuoXEngine/docs/evidence/final-acceptance/`。
- **S6.3 商业 AssetBundle 与多平台出包验证**：
  - 完整配置 `ProjectSettings/AssetBundles.yaml` 收集器（覆盖全部动态加载的英雄/怪物/VFX/Audio/Data/Scene），验证 `EditorSimulate → Offline Bundle` 无漏资源；
  - 使用 `DesktopBuildPipeline` 打出 `win-x64` 独立可玩包体并执行实机端到端录制验收；
  - （可选扩展）执行 Android（Vulkan/ASTC）或 HarmonyOS 构建管线冒烟验证，全面检验 XEngine 跨端商业交付能力；
  - 更新父仓库 `SanGuoXEngine` gitlink，按 `AGENTS.md` 规范对期间引擎改动执行正式版本号递增与 Release 同步。

---

## 5. 商业化游戏开发能力终验记分卡

| 商业能力维度 | 量化 / 视觉验收门槛 | 对应节点 |
|---|---|---|
| **1. 自定义着色器与 RHI 完备性** | 支持多 Pass、分离 Alpha 混合、每材质 `TextureCube`、全局 Uniform/Keyword、`MaterialPropertyBlock`、16+ 纹理 D3D12 零根签名错误 | E1.1–E1.5 |
| **2. 烘焙光照与阴影系统** | Color + Directional Lightmap + Distance Shadowmask 全消费；4 级联阴影平滑过渡无断层；逐对象阴影开关生效 | E1.6, S2.4 |
| **3. 商业户外大场景表现** | 16 层地形图集、109 朝向公告板、风摆植被、折射深度水体、瀑布、598 序列帧军阵、125 场景粒子、6 套天空/高度雾/LUT 与 Unity 真运行时对齐 | E1.2, E1.7, S2.1–S2.7 |
| **4. 商业角色材质与物理动态** | 皮肤 SSS LUT、暗面抬亮、双瓣各向异性 3-Pass 柔边头发、独立 SpecCube IBL、边缘光/受击闪白、`BoneCloth` 披风长翎防穿模 | E1.2–E1.3, E3.1, E3.4, S3.1–S3.2 |
| **5. 大规模无双人群渲染** | 50–200+ 黄巾兵 GPU 骨骼矩阵蒙皮 + 真实受光/阴影/雾 + 持械 + `NavMeshCrowd` RVO 避让，无堆叠穿模 | E3.2, E4.5, S3.3, S4.1 |
| **6. 动作战斗特效与打击感** | `PsEffect` 粒子转换、双挂点武器刀光、自定义预警/地裂贴花、真顿帧（`Animator.Speed=0`）、震屏、径向模糊与连段取消 | E3.3, E4.1–E4.4, S4.2–S4.3 |
| **7. 商业 UI 与中文排版** | CJK 字体自动回退与多页图集、SDF 描边/阴影、异形 Stencil 遮罩、CD 扇形、世界空间 `Hudmesh` 血条与中文飘字，零 `□□□` | E5.1, S5.1 |
| **8. 商业音频中间件替代能力** | Wwise 实源 OGG 转码、重叠 OneShot、正确 3D 声像、`AudioEvent` 随机/冷却/抢占、`AudioMixer` 多总线 Ducking | E5.2, S5.2 |
| **9. 过场演出与镜头叙事** | Timeline 序列化绑定 + Cinemachine 切镜 + 动画/特效/音频/后处理同步驱动 Boss 出场与无双特写 | E4.4, E5.3, S5.3 |
| **10. 商业性能与多后端交付** | 1280×720 Editor & 1080p Standalone 满载稳态 ≥ 60 FPS（CPU/GPU P95 ≤ 16.6 ms）、10 分钟零泄漏、D3D12/Vulkan/OpenGL 矩阵 + AssetBundle 独立出包 | E6.1–E6.2, S6.1–S6.3 |

---

## 6. 风险控制与开工前待确认事项

### 主要风险与缓解
1. **jws2 编辑器独占导出**：Phase 0 补导与真运行时参考图抓取需要 jws2 Unity 编辑器处于空闲开启状态；离线 YAML 解析能覆盖的材料/粒子/配置优先用 Python 离线解析，尽量减少 AIBridge 依赖。
2. **D3D12/Vulkan/OpenGL 三后端着色器维护成本**：所有新增的 `Sanguo/*.shader` 与引擎内置 Shader 统一保持 Slang + GLSL 双段规范，并通过引擎 `RuntimeSlangShaderCompiler` 自动化测试覆盖三后端编译，避免出现“D3D12 能跑、Vulkan/OpenGL 崩”的回归。
3. **子模块仓库体积红线（`< 1 GB`、单文件 `< 100 MB`、无 LFS）**：音库 Wwise→OGG 仅转码范围内 5 英雄 + 公共打击/脚步/小兵/桃园战斗音乐；贴图统一无损 PNG/压缩格式；`Export/` 保持 gitignore。

### 已锁定的 3 个范围决策（2026-12-16 用户批准）
1. **画质基准档位**：锁定 **Desktop High（等同 jws2 `Beautiful` / `FourBones` / 4 级联阴影 / `BaseCamera.prefab` + `PostProcessMain` + `Bloom` + `ACES` + `Lut0..5` + UE `HeightFog` + `GlobalParamSetter`）** 为唯一视觉对齐金标准。
2. **天气与二阶段范围**：主流程（Phase 0–6）锁定 **黄昏桃园（`C-ZhuoXian_TaoYuan`）+ 4 可切英雄（刘备/关羽/张飞/赵云）+ 吕布基础形态 + 234 真实 GPU 蒙皮黄巾兵** 端到端全链路；夜雨天气与吕布 P2 变身保留架构扩展位作为扩展节点。
3. **跨平台出包验证**：Phase 6 强制门禁为 **Windows `win-x64` Standalone Player + AssetBundle（`ProjectSettings/AssetBundles.yaml`）**；Android / HarmonyOS 作为可选附加冒烟验证项。
