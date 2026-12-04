# 纹理采样参数审计（P3，编辑器优先）

日期：2026-12-04；分支：`sub/sanguo-blur-texture`；基线：`b405bca`。

## 结论

角色与场景共同变糊首先来自 GameView 的非整数线性显示缩放；本节点没有把这个显示链问题误改成资产放大。纹理侧还存在一个确定的 Unity 对齐缺口：Unity 的 BattleMat 纹理普遍写入 `mipBias=-0.3`，部分皮肤/脸部法线使用 `aniso=2`，而 XEngine 当前导出脚本和生成的 `.meta` 丢弃了这两个字段。`minFilter=3`（Bilinear + mipmaps）与 Unity `filterMode=1` 的语义一致，不能把它误报成根因。

## 实测输入

- Unity 只读工程：`F:\jws2\client`。
- 目标角色目录：`Hero_GuanYu`、`Hero_LiuBei`、`Hero_ZhangFei`、`Hero_ZhaoYun`、`Hero_DiaoChan` 的 `BattleMat`。
- Unity 五个目录共抽取 105 个纹理 meta：83 个 `filterMode=1, aniso=1, mipBias=-0.3`，16 个 `filterMode=1, aniso=1, mipBias=0`，6 个 `filterMode=1, aniso=2, mipBias=-0.3`。
- `Hero_GuanYu` 例子：`Tex_GuanYu_Body_D` 为 `filterMode=1/aniso=1/mipBias=-0.3`；`Tex_GuanYu_Skin_N_NRM` 为 `filterMode=1/aniso=2/mipBias=-0.3`；`Tex_GuanYu_Body_Mask` 为 `filterMode=1/aniso=1/mipBias=0`。
- XEngine 当前 `Assets/Heroes/Textures` 有 109 张 PNG：92 张 512²、14 张 256²、3 张 1024²。头发纹理集中在 256²，这是源资产尺寸，禁止未经对照证据全局放大。
- 109 个现有 XEngine `.meta` 全部缺少 `anisoLevel` 和 `mipBias`；`minFilter` 为 3（78 张）或 5（31 张派生 SFX/发光图）。

## 已实现

- Unity 导出公共纹理描述 `__T`、英雄纹理导出和场景纹理导出现在保留 `anisoLevel` 与 `mipBias`。
- `engine_meta.texture_settings` 将两项值写入 XEngine source meta，默认分别为 `1` 和 `0.0`，并校验 Unity 合法范围（aniso `[0,16]`，mip bias `[-16,16]`）。
- 这些字段目前是可追溯的 source metadata；XEngine `TextureImporter` 尚未消费它们，运行时 mip-bias/aniso 合同必须在引擎 `main` 单独完成，不能把本节点宣称为运行时清晰度修复。

## 验证

- `py -3 -m pytest Tools -q`：113 passed。
- 现有编辑器截图证据（同一项目的历史 GameView）：`../b7-editor-acceptance/editor-render-scale/battle-gameview-d3d12-1280x720.png`。该样本显示目标 RT 1280×720 在编辑器 surface 上缩放，不能替代新的 native/Point/auto-fit 三组截图。
- 角色模糊运行时根因由 companion 分支 `sub/sanguo-role-blur-audit` 以真实 GameView 统计确认：1280×720 RT 显示为 1242.6667×699，scale 0.97083336，Min/Mag Linear。

## 后续门禁

1. XEngine `main` 增加可序列化 mip bias、aniso sampler contract，并在 D3D12/Vulkan/OpenGL 采样器中消费。
2. 同一机位采集 native 1.0x Nearest、整数 Point 2x、auto-fit 三张桌面 GameView 图；记录 RT、display rect、filter、mip bias、GPU/CPU。
3. 只有 native/Point 图像细节恢复且 A/B 能解释，才关闭“模糊”门禁；不通过拉近相机、锐化、降低 RenderScale 或伪造头发纹理尺寸。
