# 角色与场景模糊审计（编辑器优先）

日期：2026-12-04；分支：`sub/sanguo-role-blur-audit`；基线：`126b3b0`。

## 已证实的链路

1. 运行时角色相机是 `RenderScale=1`、`1920x1080`、FOV `38°`，近景 `Hero_GuanYu` 距离约 `5.711m`；5 个蒙皮网格均已加载，首个身体网格 5016 顶点。渲染目标本身没有被降到低分辨率。
2. GameView 目标为 `1280x720`，编辑器面板显示矩形为 `1242.6667x699`，显示缩放 `0.97083336`，Min/Mag 均为 `Linear`。因此 1280x720 已被非整数线性重采样到面板，角色和场景同时产生软化；这是公共根因，优先级高于角色材质微调。
3. 角色身体主贴图、法线、Surface 均为 `512x512` 并启用 mip。头发贴图多为 `256x256`，而腿部有 `1024x1024`；近景头发边缘会比身体先丢细节，但不能解释全场景一起模糊。
4. Unity 导入记录的 `mipBias=-0.3` 没有写入 XEngine `.meta`。当前导入器只传递 `generateMipmaps/minFilter/magFilter/wrapMode`，采样器无法复现 Unity 的负 mip bias；这是第二个明确的清晰度差异。
5. 角色映射把皮肤 shader 降级到 `Standard`，头发降级到 `StandardAnisotropic`，且已记录 fake-skin、rim light、头发透明多遍 pass 未复现。这会改变局部对比度、边缘和高光，表现为“糊/灰”，但属于材质保真问题，不应和面板缩放混为一谈。
6. GameViewPanel 离屏截图曾出现垂直翻转且真实可见截图超时；该路径只能作诊断证据，不能据此调整相机或模型。

## 优先修复顺序

- **P0 编辑器显示链**：GameView 预览优先提供 native `1.0x + Nearest`；非整数 auto-fit 显式标记为软化预览。整数放大使用 Point/Nearest，保存相同 1280x720 RT 的 A/B 截图。
- **P1 引擎 sampler contract**：在引擎侧增加可序列化 mip bias（默认 0，Unity 导入为 `-0.3`），在 minification 采样调用中真正应用；不能只改子模块 `.meta` 字段而无运行时消费。角色和场景分别做同机位 A/B，并记录 GPU/CPU 帧时。
- **P2 资源清晰度**：对近景角色保留 Unity 导入尺寸；重点复核 256² 头发 atlas 的源尺寸和用途，禁止未经证据的全局放大。若 Unity 源本身仅 256²，应通过 shader alpha/各向异性和 mip bias 对齐，而不是伪造像素。
- **P3 材质保真**：单独建立 skin/hair/rim/alpha 多 pass 任务。每项必须有 Unity 同机位截图、XEngine 截图、纹理采样参数和 runtime stats，避免把材质问题误判为分辨率问题。
- **P4 场景**：沿用相同 native/Point GameView 复验；再处理场景 LOD、远景白化、光照图方向/阴影遮罩。场景与角色同时模糊时先排除 P0 显示链。

## 关闭条件

同一编辑器会话、同一机位分别取得 native 1.0x Nearest、整数 Point 2x、auto-fit 三张桌面可见 GameView 截图；运行时报告 RT 尺寸、display scale、min/mag、mip bias，并在 warm frame 下记录稳定帧率。只有 native/Point 图像细节恢复且 sampler A/B 可解释时，才可关闭“模糊”门禁。
