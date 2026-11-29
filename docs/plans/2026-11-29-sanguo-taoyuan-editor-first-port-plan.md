# 三国桃园 XEngine 编辑器优先移植 Demo 规划（v5）

- 日期：2026-11-29
- 状态：执行中，主验收面为 XEngine Editor Play/GameView
- 子模块：`SanGuoXEngine/`
- 源工程：`F:\jws2\client`（Unity 2022.3.62f3，只读）
- 目标：先在 XEngine 编辑器里完成可见、可玩的桃园吕布战斗 Demo，再考虑 PC/手机包

## 1. 这次重规划解决的问题

之前的移植有若干“统计看起来完成、画面和性能没有完成”的节点。旧截图和旧 stats 不再自动作为当前证据。每个新节点必须从当前源码启动编辑器，使用固定机位和同一 GameView 截图，并保留原始 `runtime_stats`。

2026-11-29 的当前基线已经确认：

- D3D12，编辑器 Play，GameView 实际截图可产生，编辑器没有停在零帧。
- 稳态样本约 49 FPS，CPU frame-time P50 18.9 ms，P95 25.7 ms，GPU frame-time 6.28 ms。
- `drawCalls=130`，`instancedDrawCalls=99`，`staticBatchGroups=178`，`staticBatchInstances=792`，`dynamicBatchGroups=8`，`dynamicBatchInstances=113`。
- 当前战斗机位只看到门楼和天空，英雄/敌人位于门楼后方，角色截图验收失败。
- 新增游戏脚本必须同时重建 `SanGuoXEngine.Game`。只重建 Editor 程序集会造成场景组件类型缺失和导入循环。

## 2. 编辑器优先交付边界

1. E0–E7 完成前不构建 PC、Android、iOS、HarmonyOS 包，不把出包问题混入编辑器基线。
2. 主验收固定 D3D12、1280×720 GameView、TaoYuanBattle、Battle Camera、同一战斗时刻。Vulkan 做回归抽测，OpenGL 做最小启动烟测。
3. 每个节点按“实现 → C# / Python 测试 → 编辑器 Play → 同机位截图 → 原始 stats → 对照说明 → 子模块 commit + push”收口。引擎能力缺口另在 XEngine `main` 提交，子模块不绕过引擎契约。
4. 工作区中的其他项目改动不参与本 Demo，提交只包含 `SanGuoXEngine/` 内本节点明确路径和父仓库已验收的 gitlink。

## 3. 渲染策略：Static 标记、动态合批与 GPU Instancing

### 3.1 `IsStatic` 的语义

`GameObject.IsStatic` 表示当前场景生命周期内 Transform 和渲染状态稳定。它不表示把整个桃园焊成一个不可剔除的大 Mesh，也不表示每帧继续逐组件提交。

编辑器 Play 首帧建立场景级 StaticBatchRegistry，按以下完整状态分组：

- Mesh、子网格和顶点布局
- Material、Shader Pass、PropertyState、透明/双面状态
- Layer、RenderingLayer、阴影接收/投射状态
- Lightmap 页、每实例 Lightmap ST、GI 数据
- LOD 当前级别和 64 m 空间块

通过契约的对象由 registry 接管。每个空间块保存 AABB、实例变换、源对象定位映射和资源所有权。普通帧只做块级视锥剔除，更新可见实例范围并上传有效实例数。单例保留 proxy 生命周期，只有同 Mesh、同材质状态且至少两个实例的组才发出 `DrawIndexedInstanced`。

静态 Transform、材质、光照页、LOD 或资源版本改变时只让相关组失效，在下一帧一次性重建。动态物件的变化不能触发整场静态场景重建。SceneView 过滤、对象定位、LOD 选择和资源卸载失败时回退到源 Renderer。

### 3.2 动态合批

未勾选 Static 的小型可移动 Mesh 在运行时按 Mesh、材质状态、Shader Pass、子网格和空间块进入兼容分组。每帧只重建发生变化的分组，视锥裁剪后使用同 Mesh Instancing。移动对象不得复用静态 Transform，动态组需要独立 dirty 标记和上限。

跨 Mesh CPU 动态合批只在以下契约全部满足后启用：顶点布局缺省通道、索引宽度、Lightmap UV/ST、材质属性、ShadowCaster/Depth/Motion/Picking Pass、透明排序和资源生命周期完全等价，并且支持 32-bit/64K 顶点边界和可逆回退。此前出现的白化、UV、深度或阴影差异时立即禁用跨 Mesh 路径，保留同 Mesh Instancing 或逐 Renderer。

### 3.3 GPU Instancing

树、石块、围栏、旗帜、火把、公告板、重复特效、相同敌人模型优先进入 GPU Instancing。实例数据至少包含 Model、颜色/受击参数、LOD、Lightmap ST/GI 数据和调试源 ID。实例缓冲使用池化数组时必须携带有效 `InstanceCount`，不能把租用数组容量当绘制数量。UpdateBuffer 与 DrawIndexedInstanced 必须在同一有序命令流，提交完成后再归还数组。

蒙皮角色不直接混入静态批次。近景英雄和 Boss 保留独立高质量 GPU 蒙皮，中景相同 Mesh/材质/动画状态使用独立骨骼调色板实例，远景降低动画更新频率并使用低 LOD。不同姿态、阴影、受击参数和透明裁剪必须逐 pass 对照。

### 3.4 可观测性

`RenderStats` 和 Frame Debugger 必须能区分静态组、动态组、GPU 实例 draw、源 Renderer 回退、批次重建次数、实例上传字节、块剔除数和批次构建尖峰。每个节点同时保存冷启动、批次构建尖峰和预热稳态，不能只报一个瞬时 FPS。

## 4. 节点顺序与完成条件

### E0 基线与证据协议

固定场景、机位、分辨率、后端、质量设置和战斗时刻。预热 300 帧、采集 600 帧、重复 3 次，记录 CPU/GPU/render thread、draw、实例 draw、renderables、阴影、GC、managed/private memory 和批次构建耗时。修复脚本程序集重建链，建立当前有效的截图和 stats 目录。

完成条件：编辑器进入 Play 不报组件缺失；截图能证明当前机位状态；原始 JSON 与截图同批次；旧证据标记为历史或失效。

### E1 战斗取景与角色可见性

修正 Battle Camera 的世界坐标、朝向和门楼遮挡关系，建立“近景四英雄 + 首波敌人 + Boss”三个固定取景点。保留可复现的 camera fixture，不靠手动拖动窗口。核对角色根节点、SkinnedMeshRenderer、材质加载、骨骼姿态和相机 CullingMask。

完成条件：编辑器 GameView 看到四英雄、Boss 和首波敌人，角色不被静态门楼遮挡，截图与运行时对象位置一致；D3D12 稳态不低于 E0，Vulkan 同机位不出现黑屏/倒置。

### E2 StaticBatchRegistry 稳定性

验证 Static 标记注册、空间块、LOD/SceneView 过滤、Transform/材质/Lightmap 变化失效、对象定位、资源卸载回退。补齐不可读 Mesh、不同 Lightmap 页、不同 UV ST、不同材质变体、ShadowCaster 和单例 proxy 测试。

完成条件：静态源不重复提交，批次只在依赖变化时重建，Transform 改动只重建相关块，截图保持颜色/UV/深度/阴影一致。

### E3 动态合批与 GPU Instancing

接入真实重复环境物件、重复 VFX 和同模型敌人。动态对象使用独立 dirty 分组，静态对象不被动态变更拖入重建。扩展 Frame Debugger 标识和实例上传统计，验证不同姿态、阴影、透明裁剪以及 ArrayPool 生命周期。

完成条件：相同 Mesh/材质状态在 D3D12 形成可见 Instanced draw，动态移动后只更新对应组，稳态无持续分配增长；统计减少必须伴随同机位画面通过。

### E4 桃园场景保真

按 Unity 参考逐项对齐天空全景、曝光、ACES/LUT/Bloom、光照贴图解码、阴影遮罩、环境材质、SpeedTree、远近景 LOD 和静态物件遮挡。每个固定取景点保存 Unity/XEngine 并排图、差异表和 Frame Debugger pass 对照。

完成条件：门楼、桥、水面、植物、天空和远景层次达到可接受的结构和色调一致性，白化、UV 错位、倒置和远裁问题关闭。

### E5 角色、敌人与 Boss 保真

导入真实黄巾兵 prefab 和动作，按 MonsterID/ModelID/ModelScale/DmgNumHeight 驱动。接入四英雄动作、吕布 Boss 基础形态、材质变体、头发/布料/武器和受击闪白近似。近、中、远景分别验收，禁止只用绑定姿态截图。

完成条件：英雄、黄巾兵、吕布的比例、材质槽、骨骼姿态、动画状态、阴影和 HUD 位置与参考一致。

### E6 战斗逻辑、特效、音频和交互

保持固定 60 Hz 模拟、空间哈希、对象池和集中视图更新。接入技能命中、共享粒子、42 类效果材质、Wwise→OGG 事件、血条/伤害数字、相机震动和胜负流程。延迟特效和相机反馈使用 XTask。

完成条件：可切换英雄、WASD/J/K、敌人波次、Boss 血量、技能命中、特效、音频和 HUD 在编辑器 GameView 可复现。

### E7 编辑器终验

D3D12 1280×720，预热后稳态 CPU frame-time P95 ≤ 16.6 ms、P99 ≤ 25 ms，600 帧内无 Gen0 GC，稳态每帧分配目标 0 B。记录批次构建尖峰并与稳态分开。30 秒战斗和 10 分钟稳定性通过，Vulkan 同机位回归。

E7 未通过时继续优化编辑器路径，不允许用降低分辨率、关闭角色或删场景物件伪造通过。

### E8 出包

仅在 E7 通过后单独规划 PC、Android、iOS、HarmonyOS 包。处理 AssetBundle/Addressables 收集、Shader 变体、纹理压缩、安装/启动、热更新和包体性能。出包结果不得回写编辑器基线。

## 5. 证据、分支和提交

证据目录固定为：

```text
docs/evidence/replan/v5/e0-baseline/
docs/evidence/replan/v5/e1-camera-visibility/
docs/evidence/replan/v5/e2-static-registry/
docs/evidence/replan/v5/e3-dynamic-instancing/
docs/evidence/replan/v5/e4-taoyuan-visual/
docs/evidence/replan/v5/e5-characters/
docs/evidence/replan/v5/e6-battle-vfx-audio/
docs/evidence/replan/v5/e7-editor-final/
docs/evidence/replan/v5/e8-packages/
```

子模块分支为 `sub/sanguo-demo-rebuild`。每个节点只提交本节点文件，标题格式为 `[feat]sanguo port function + 简介`，测试和截图验收完成后立即 push，再开始下一个节点。父仓库只在子模块 SHA 已推送且证据可复现后更新 gitlink。引擎能力改动直接在 XEngine `main` 按引擎节点提交，不把引擎源码混入子模块提交。

## 6. 当前开放问题

- E0 之前旧的 2026-11-27/28 截图只作历史参考，不能替代当前基线。
- 当前 2026-11-29 基线角色被门楼遮挡，E1 必须先关闭该问题。
- 当前 CPU P95 高于 E7，批次统计已有但仍需确认场景真实材质状态和批次构建尖峰。
- 方向光照图、阴影遮罩、完整角色材质、特效材质和音频仍未完成。
- PC/手机包保持冻结。

## 7. 2026-11-29 执行台账

- `778e0b6`：E1 默认编辑器近景 fixture 与 D3D12 GameView 证据，四英雄、吕布和首波敌人可同帧观察。
- `c36c065`：E7 默认 Play 真实敌人 presenter 上限从 8 降到 4，234 个逻辑敌人保持完整，D3D12 稳态 54.78 FPS、CPU P95 22.87 ms。
- `4fe6da5`：E7 同节点 Vulkan 回归，静态/动态批次数与实例数量保持一致，Vulkan 稳态 46.13 FPS、CPU P95 22.58 ms。
- 编辑器后处理开启试验被拒绝，当前 Tonemap 输出出现绿色偏色且稳态下降到约 30 FPS，未进入正式提交。E4 仍需完成正确的 HDR/ACES/LUT 路径后再重新启用。
- 下一顺序为 E4 场景色调与材质保真、E5 角色材质和动作逐项对照、E7 CPU 收集与批次尖峰优化，E8 出包继续冻结。
