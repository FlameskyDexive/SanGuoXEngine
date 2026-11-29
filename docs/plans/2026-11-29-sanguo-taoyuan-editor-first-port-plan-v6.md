# 三国桃园 XEngine 编辑器优先移植 Demo 规划（v6）

- 日期：2026-11-29
- 状态：执行中
- 子模块：SanGuoXEngine/
- 源工程：F:\jws2\client（Unity 2022.3.62f3，只读）
- 交付顺序：XEngine Editor Play/GameView → E7 编辑器性能终验 → PC/手机包
- 关联交接：docs/plans/2026-11-27-m4-handoff-codex.md
- 历史重规划：docs/plans/2026-11-29-sanguo-taoyuan-editor-first-port-plan.md

## 1. 目标和硬边界

桃园 Demo 的第一目标是在 XEngine 编辑器中稳定打开 TaoYuanBattle.scene，固定 GameView 机位看到可识别的桃园场景、四英雄、吕布/首波敌人、HUD、技能反馈和音频，并且编辑器 Play 保持可交互的高帧率。

E0–E7 未通过前不构建或验收 PC、Android、iOS、HarmonyOS 包。出包问题不能反过来掩盖编辑器渲染、性能或交互问题。

主验收配置固定为 D3D12、1280×720 GameView、TaoYuanBattle.scene、Battle Camera、同一战斗时间窗口和同一展示机位。预热 300 帧、采集 600 帧、至少重复 3 次。Vulkan 做同机位回归，OpenGL 做启动烟测。

每个功能节点必须按“实现 → Python/C# 测试 → 当前源码启动真实编辑器 → GameView 截图 → 原始 runtime_stats → README 对照 → 子模块 commit/push → 父仓库 gitlink”收口。

## 2. 渲染批处理硬契约

### 2.1 Static 标记

GameObject.IsStatic=true 表示当前场景生命周期内 Transform、Mesh、材质状态、光照状态和渲染通道稳定。它是运行时批处理契约，不表示把整张桃园焊成无法剔除的大 Mesh。

编辑器 Play 首帧建立场景级 StaticBatchRegistry。注册键必须包含 Mesh、子网格、顶点布局、Material、Shader Pass、PropertyState、透明/双面状态、Layer、RenderingLayer、ShadowCaster 状态、Lightmap 页、每实例 Lightmap ST、GI 模式、当前 LOD 和空间块。

按 64 m 空间块保存 AABB、实例 Transform 和源对象映射。普通帧只做块级视锥剔除，实例数据上传有效数量后发 DrawIndexedInstanced。单例仍由 registry 接管源 Renderer 生命周期，但只有兼容组有两个或更多实例时才发实例化 draw。

静态 Transform、材质、Lightmap、LOD 或资源版本变化时，只让受影响的组失效并在下一帧重建。动态对象变化不能让整场静态 registry 重建。SceneView 过滤、对象定位、资源卸载和不可读资源必须有可验证回退。

### 2.2 动态合批

未勾选 Static 的小型 MeshRenderer 使用独立动态缓存。缓存键至少包含 Mesh、材质 AssetID/状态哈希、Shader Pass、子网格、Layer、RenderingLayer、Lightmap ST 和 Transform 版本。

同 Mesh、同材质状态的可移动对象优先进入 GPU Instancing。移动只使对应动态组 dirty，不能污染静态组。

跨 Mesh CPU 动态合批只有在顶点布局、索引宽度、Lightmap UV/ST、材质属性、透明排序、Depth/Motion/Picking/ShadowCaster pass 和资源生命周期都等价时才允许打开。任何 UV、深度、阴影或颜色差异都回退到同 Mesh Instancing 或逐 Renderer。禁止以 draw 数下降替代画面正确性。

### 2.3 GPU Instancing

树、石块、围栏、旗帜、火把、公告板、重复 VFX 和相同敌人模型作为第一批实例化对象。实例流至少带 Model、颜色和受击参数、LOD、Lightmap ST/GI 数据、调试源 ID。

UpdateBuffer 与 DrawIndexedInstanced 必须在同一有序命令流。池化数组必须显式携带 InstanceCount，不能把租用容量当绘制数量。提交完成后再归还数组。

蒙皮角色不进入静态批次。近景英雄和 Boss 使用独立高质量蒙皮，中景同 Mesh/材质/动画状态使用骨骼调色板实例，远景降低动画频率并切换低 LOD。

### 2.4 可观测性

RenderStats 和 Frame Debugger 必须区分 staticBatchGroups/staticBatchInstances、dynamicBatchGroups/dynamicBatchInstances、instancedDrawCalls、源 Renderer 回退数量、静态/动态 registry rebuild、实例上传字节和实例数量、块剔除数量、批次构建尖峰、CPU frame P50/P95/P99、GPU frame、GC、managed/private memory 和长期增量。

## 3. 模块计划

### E0 当前基线和证据协议

固定编辑器、后端、分辨率、质量、机位和战斗时间。修复游戏程序集重建链，确认 GameView 真实渲染而非零帧/空闲节流。

门禁是当前源码启动后没有组件缺失，GameView PNG 与原始 stats 属于同一运行，旧零帧、旧机位和旧后处理截图只标历史。

当前结果：已完成。D3D12 基线约 49 FPS，drawCalls=130、instancedDrawCalls=99。

### E1 战斗机位与角色可见性

修正 Battle Camera、CullingMask、门楼遮挡和角色展示映射。固定近景、战斗和远景三个取景点，保留可复现 camera fixture。

门禁是四英雄、吕布/首个 Boss 展示体和首波敌人在同帧可见，角色不被静态门楼完全遮挡，D3D12 不低于 E0，Vulkan 不黑屏、不倒置。

当前结果：首个可见性版本已完成，角色材质和场景遮挡仍开放。

### E2 StaticBatchRegistry 稳定性

覆盖静态标记注册、空间块、LOD/SceneView 过滤、Transform/材质/Lightmap 失效、对象定位、不可读 Mesh、不同 Lightmap 页、不同 UV ST、材质变体、ShadowCaster 和单例 proxy。

门禁是静态源不重复提交，动态变化不重建整场静态组，静态变化只重建相关组，同机位颜色、UV、深度和阴影一致。

当前结果：首个 registry 探针已通过，真实场景材质差异继续在 E4 处理。

### E3 动态合批和 GPU Instancing

接入真实重复环境物件、重复 VFX 和同模型敌人。扩展 Frame Debugger、实例上传和 ArrayPool 生命周期检查。

门禁是 D3D12 真实场景形成可见 Instanced draw，动态移动只更新对应动态组，静态组计数保持稳定，稳态无持续分配增长，Vulkan 保持批次数和实例数量语义一致。

当前结果：首个失效验证版本已完成，继续增加真实重复物件覆盖。

### E4 桃园场景保真

按以下顺序拆分节点，每个节点单独截图和提交：

1. 天空 HDR exposure、Tint 和低成本显示变换
2. 岩体遮挡、战斗桥区可见性和远近裁剪
3. 场景 Standard 材质的颜色空间、光照贴图采样和透明/双面状态
4. 方向光照图、阴影遮罩和 GI 数据消费
5. SpeedTree/植物资产和远近景 LOD
6. 水面、桥面、门楼和远景层次
7. 后处理对照，逐项验证 ACES/LUT/Bloom 的颜色和 CPU/GPU 成本

门禁是天空、门楼、桥、水面、植物、岩体和远景结构可识别，白化、错误曝光、UV 错位、倒置、远裁和大型遮挡关闭。后处理开启时没有绿色偏色，性能下降有单独记录。

E4.1 天空 HDR 节点已完成。当前截图证明高光由裁白恢复为黄昏渐变，岩体遮挡和场景材质白化仍未关闭。

### E5 角色、敌人和 Boss 保真

逐项完成四英雄、黄巾兵、吕布基础形态，包括真实 prefab、材质槽、贴图和法线，ModelID、ModelScale、DmgNumHeight，Idle/Run/Attack/Hurt/Die，近中远景 LOD 和动画频率，头发、布料、武器、受击闪白近似，HUD 头顶位置和伤害数字。

门禁是比例、材质、姿态、阴影、HUD 位置与 Unity 同机位对照通过。

### E6 战斗逻辑、特效、音频和交互

保持固定 60 Hz 模拟、空间哈希、对象池、集中视图更新和 XTask。完成技能命中、共享粒子、42 类效果材质、Wwise→OGG 事件、血条、伤害数字、相机震动、胜负流程和 WASD/J/K 输入。

门禁是编辑器 GameView 可重复演示完整战斗反馈，不用离线脚本替代实际 Play。

### E7 编辑器终验

D3D12 1280×720 的稳态 CPU P95 ≤ 16.6 ms、P99 ≤ 25 ms、600 帧无 Gen0 GC、稳态每帧目标 0 B、30 秒战斗和 10 分钟稳定性，Vulkan 同机位回归。

批次构建尖峰必须单独列出。不能通过关闭角色、删除场景、降低分辨率或只保留天空来伪造通过。E7 通过前不进入 E8。

### E8 PC/手机包

E7 通过后单独规划 PC、Android、iOS、HarmonyOS。处理 AssetBundle/Addressables、Shader 变体、纹理压缩、安装、启动、热更新和包体性能。包体数据不回写编辑器基线。

## 4. 当前已交付和开放项

已推送节点：

- 778e0b6 E1 默认近景
- c36c065 E7 默认敌人展示预算 8→4
- 4fe6da5 E7 Vulkan 批处理回归
- 5deb757 执行台账
- e3994bd E4.1 天空 HDR 曝光和低成本显示变换

E7 当前有效样本：

- D3D12：drawCalls=178、instancedDrawCalls=96、staticBatchGroups=168、staticBatchInstances=674、dynamicBatchGroups=8、dynamicBatchInstances=62、CPU P95 约 22.87 ms、约 54.78 FPS
- Vulkan：批次数和实例数量保持一致，CPU P95 约 22.58 ms、约 46.13 FPS

开放问题：

- 岩体仍遮挡部分战斗路段
- 场景 Standard 材质和烘焙光照偏白
- 方向光照图、阴影遮罩和完整 GI 未消费
- SpeedTree、粒子、42 类效果材质和音频未完成
- CPU P95 和 60 FPS 门禁未通过
- E8 出包冻结

## 5. 证据、分支和提交

证据路径：

docs/evidence/replan/e0-editor-baseline-20261129/
docs/evidence/replan/e1-camera-visibility/
docs/evidence/replan/e2-static-registry-20261129/
docs/evidence/replan/e3-dynamic-instancing-20261129/
docs/evidence/replan/e4-sky-exposure-20261129/
docs/evidence/replan/v5/e4-taoyuan-visual/
docs/evidence/replan/v5/e5-characters/
docs/evidence/replan/v5/e6-battle-vfx-audio/
docs/evidence/replan/v5/e7-editor-final/

子模块分支固定为 sub/sanguo-demo-rebuild。标题固定为 [feat]sanguo port function + 简介。父仓库只提交已经推送并通过截图验收的 gitlink。引擎能力缺口走 XEngine main，不把引擎源码混入子模块。

## 6. 下一执行顺序

1. E4.2 岩体遮挡和战斗桥区可见性
2. E4.3 场景材质颜色空间与光照贴图对照
3. E4.4 方向光照图、阴影遮罩和 GI
4. E5 角色材质、动作和比例逐角色验收
5. E6 特效和音频
6. E7 CPU 收集、批次构建尖峰、GC 和长期稳定性
7. E7 通过后再写 E8 出包计划

## 7. 2026-11-29 并行调查补充

- f98c884：编辑器 Battle Camera 和 CaptureSceneFrame 恢复 RenderScale=1.0。真实 D3D12 GameView 证明场景与角色清晰度显著提升，批次统计保持不变。
- E4.2 岩体探针确认遮挡体是 Unity close fixture 视线中的真实静态几何。横移 40/80 m 会让角色出画，隐藏近体会挖空桥面，暂不提交相机或对象隐藏 workaround。
- E4.3 材质探针确认桃园光照贴图由 EXR 导入链路的 Q8/Color4b 量化造成精度损失。正确修复需要 XEngine main 保留 HDR/EXR 浮点纹理，或经过受控曝光的离线 LDR 光照贴图。子模块不绕过引擎契约。
- E4 后处理探针确认 Tonemapper 中间 Color4b RT、sRGB 标记、最终 Blit 编码和行序契约存在引擎缺口。当前编辑器默认后处理保持关闭，等待 XEngine main 独立节点完成 D3D12/Vulkan/GLSL/Slang 对照。
