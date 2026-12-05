# P3 角色发片源 Alpha

Unity `Standards/S_Standard_Hair` 的主贴图 Alpha 参与原始材质的遮罩和透明覆盖。五张 `_MainTex` 的导出参数显示 `alphaSource=None`，但本地 Unity 已导入纹理是保留 Alpha 的 DXT5。直接把这个枚举搬到 XEngine 时，`Texture2D.ApplyAlphaSourceToPixels` 将每个 Alpha 值改成 255，发片的剪切阈值由此失效。

从只读 Unity `Library/ArtifactDB` 按材质引用的源 GUID 定位缓存，用 UnityPy 解码各 `Texture2D` 的 mip 0。资产 ID、缓存散列、尺寸、分布和近似误差见 `asset-audit.json`。五张 PNG 的输入 Alpha 与源 TGA 逐像素一致，Unity 缓存解码均得到 0–255 的 Alpha，和源值的平均绝对误差为 0.379–1.275 个字节值。

| 材质 | 各自阈值 | Unity 缓存低于阈值的 mip 0 像素占比 |
| --- | ---: | ---: |
| 赵云 | 0.95 | 51.99% |
| 关羽 | 0.95 | 42.07% |
| 刘备 | 0.90 | 60.62% |
| 张飞 | 0.944 | 28.37% |
| 吕布 | 0.90 | 53.68% |

英雄导入器在头发材质绑定 `_MainTex`、导出标记为 `None` 且读到 RGBA 时使用 `FromInput`。五个现有 `.meta` 仅修改 `alphaSource`。材质裁剪阈值、双面设置、贴图尺寸及采样参数沿用当前资产。

Unity 仍有两层附加颜色绘制。第一遍正面裁剪并写入深度，后续背面、正面依序绘制，深度比较 `LEqual`，深度写入关闭，按源 Alpha 混合 RGB，背面翻转世界法线。XEngine 当前走双面 alpha test。多遍颜色和 Windows 后端头发着色需单独验证。

## 验证

- `py -3 -m pytest Tools/sanguo_import/tests/test_import_heroes.py -q` 通过 9 项。测试覆盖头发与常规英雄材质的 Alpha 策略、像素、剪切阈值和 mip 采样参数。
- `py -3 -m pytest Tools -q` 通过 132 项。
- 项目 C# 测试 53 项通过。
- 真实 D3D12 GameView 使用相同的刘备头部姿态、镜头和 1280×720 输出。诊断相机隔离该发片网格，当前项目画质和资产保持相同。保留 Alpha、全不透明、恢复原 Alpha 三帧的相机、骨骼及 Renderer 姿态散列一致，临时纹理与导入纹理的 mip 0 RGB 散列相同。
- [图集错误基线](before-palette-fix.png)提交 1 个可见发片 Renderer、1,806 三角形，画面只有背景。`StandardAnisotropic` 没有蒙皮实例的模型矩阵与图集行读取能力。引擎 `97dbd505e` 给这类材质使用独立骨骼纹理，场景中支持实例蒙皮的 Standard 材质仍记录到 10 个调色板行。
- [保留 Alpha](hair-preserved.png)和[全不透明](hair-opaque.png)有 6,987 个 RGB 像素不同，集中在发片区域。恢复后与保留 Alpha 样本逐像素一致。将裁剪阈值临时调为 1.1 后，[对照截图](hair-clipped-control.png)中发片消失，差异为 27,728 个像素，确认正向 Pass 消费了实际裁剪参数。运行时刘备发片 mip 0 为 256×256，Alpha 最小/最大为 0/255，其中 19,854 个全透明像素。原始回执和像素统计已保存。
- 引擎选定回归 102 项，100 项通过。OpenGL Standard 与 StandardTransparent 的 GLSL `sample` 语法错误在引擎补丁前复现。新增混合材质测试通过，校验同一蒙皮网格中支持实例的子网格使用图集，另一子网格持有独立骨骼纹理。


[桃园战斗近景](role-gameview.png)为独立的真实 D3D12 Play 复验。关羽胡须、赵云发髻和吕布长翎出现在正常战斗画面。该短窗口记录 176 draw / 106 instanced draw，接续 P7 的相同画质稳态采样仍开放。
