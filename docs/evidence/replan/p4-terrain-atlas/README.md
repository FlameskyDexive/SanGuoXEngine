# P4 桃园三层地形图集

候选分支 `sub/sanguo-terrain-atlas` 从整合版本 `0827211` 派生。离线导入、D3D12/Vulkan 着色器编译和真实 GameView 采样已完成。

## 源资产与采样

Unity 的两个 Renderer 都来自 `GameLevels/Levels/ScenesObj/C-HuangJin/t_zxty_Terrain.prefab`。`t_zxty_Terrain01` 使用 `Mat_t_taoyuan01_terrain` 和光照图页 0，`t_zxty_Terrain02` 使用 `Mat_t_taoyuan01_01_terrain` 和页 1。材质 GUID 仍分别为 `ede58894-c433-3854-8cf4-eea949f0547b` 与 `47cd885c-ed2b-6a1b-feaa-fe4e55abc7e9`。

两个材质原来都用 Standard 把 4×4 图集当整张地表。它们现在引用项目着色器 `Sanguo/TerrainAtlas`、既有 2048² 漫反射与法线图集，以及新导入的两张 1024² 控制图。

| 输入 | XEngine GUID | 导入设置 |
| --- | --- | --- |
| `Tex_HuangJin_ZhuoXianTaoYuan_Index.png` | `fccf6fa5-bfd4-479d-8f72-01cd84cc4a7a` | Linear、Point、无 mip、Repeat |
| `Tex_HuangJin_ZhuoXianTaoYuan_Blend.png` | `5fae1ce3-7500-e20e-9fe8-9f73e42c3dd4` | Linear、Bilinear、无 mip、Repeat |

Unity `RayPbrShader.cginc` 的 `TexCoords` 用 `v.vertex.xz` 平铺，`MetallicTerrain` 用索引和混合权重逐层取图。这个细节决定桃园根节点旋转 180°、平移 `(260,0,855)` 后的纹理相位。候选使用各实例的原始网格局部 XZ，深度 LOD 使用世界坐标变到视图空间。两个 MeshPainter 都使用同一套 16 项 BlockScale、零金属度及光滑度倍率 1，采样保留每个 512 px 单元的 16 px 边距和 480 px 有效范围。索引 0 在次级通道表示无图层，边界线性过滤出非零权重时仍安全跳过。

项目 Shader 由 `Tools/sanguo_import/build_terrain_atlas_shader.py` 从 XEngine `Default/Standard` 生成。它保留了 Forward、Prepass、GBuffer、GiAlbedo、ShadowCaster 和实例数据入口。图集采样统一用于颜色、法线、粗糙度，Shift/UV2 和 `_GIMode` 由引擎 Standard GI 路径绑定。雨水和涟漪保持待移植状态。

## 复现与测试

```powershell
py -3 Tools/sanguo_import/build_terrain_atlas_shader.py D:/Engine/XEngine/XEngine.Runtime/Assets/Defaults/Standard.shader
py -3 -m pytest Tools -q
```

Python 135 passed。独立 `RuntimeSlangShaderCompiler` 进程以 `HAS_UV`、`HAS_UV2`、`HAS_TANGENTS`、`HAS_NORMALS`、`DIRECTIONAL_ONLY` 编译了 D3D12 和 Vulkan 的五个 Pass，各自覆盖每物件和 `GPU_INSTANCING` 两种布局，20/20。OpenGL 驱动编译与画面尚待同场景验收。

未来重导使用 `Tools/sanguo_import/import_scene_assets.py` 生成 `Export/import/scene-assets.json`，刷新控制图和 Shader 后运行 `Tools/xengine_live/evals/generate_scene_materials.cs`。两个生成材质保留既有 .meta GUID，现有 `.scene` 无需重建。

## 实际画面验收

1. 同一个引擎构建运行基线和候选，刷新资产后各取 D3D12 Unity 对照机位 close、mid、panorama 和默认 battle。保持 1280×720、RenderScale 1.0、native 1.0x、同一 LOD bias 与曝光，使用原始 GameView PNG 裁出目标区域。固定机位可读 `Export/scene/scene.json` 的 `frames`。
2. Unity 960×540 参考图按归一化坐标取样。close 橋边碎石路面 `(0.12,0.76)–(0.37,0.96)` 看平铺细节和桥侧接缝。mid 火把坡道 `(0.15,0.58)–(0.37,0.69)` 看草土过渡。panorama 右侧台地 `(0.71,0.30)–(0.84,0.40)` 看远距离图层均匀度。仅比较 Frame Debugger 确认为 Terrain01/02 的像素。
3. Frame Debugger 证实两个 Renderer 的材质引用、UV2、光照图页和索引/混合纹理，核对 ShadowCaster、Prepass 与主 Pass 的轮廓像素，复测 Vulkan 和 OpenGL。旁路测试复制同 Mesh 和材质的两个静态 Renderer，给它们不同的光照图 ST，以验证批处理前后保持独立 ST、原始局部 XZ 及一致颜色。
4. 固定曝光测稳态 CPU/GPU 帧时间与三类 Draw 数，留同一帧截图和统计。远处灌木、岩体背面、整体光照方向或阴影遮罩单列对照，地形层权重验收以路面和草地为准。

本轮真实采样保存在本目录的 `commands-d3d12-v2.json`、`result-d3d12-v2.json`、`commands-vulkan.json`、`result-vulkan.json` 和 `acceptance-summary.json`。D3D12 与 Vulkan 都使用 1280×720、RenderScale 1、GameView 1.0× Nearest。两个 Renderer 均解析到 UV2、光照图页和 `SanguoTerrainAtlas`，Vulkan Frame Debugger 的 Terrain01 Draw 同时出现 `StandardShadow` 与主场景 Pass。D3D12 记录了 close、mid、panorama、battle 的旧 Standard 与新图集截图，四个机位的 Draw / Instanced Draw 分别保持 442/379、467/399、488/418、164/88。close 的路面和桥侧碎石由整张漫反射图采样变为索引/混合图集采样，像素差异分别为 48,666、35,898、38,126、8,253 个 RGB 像素。

同一 D3D12 编辑器会话的单点统计为：close GPU 85.01→67.17 ms，mid 78.59→74.56 ms，panorama 128.10→266.15 ms，battle 7.23→8.48 ms。Vulkan close、mid、panorama、battle 的 GPU 读数分别为 95.39、210.67、233.46、31.84 ms。该数据只证明本次采样的渲染结果和批次数量，采样窗口包含缓存、编译和 Present 抖动，不能关闭 P7 性能门禁。图集节点已通过画面/绑定门禁，性能继续由 P7 连续采样处理。

D3D12 截图： [标准 close](d3d12-standard-close.png)、[图集 close](d3d12-atlas-close.png)、[标准 mid](d3d12-standard-mid.png)、[图集 mid](d3d12-atlas-mid.png)、[标准 panorama](d3d12-standard-panorama.png)、[图集 panorama](d3d12-atlas-panorama.png)、[标准 battle](d3d12-standard-battle.png)、[图集 battle](d3d12-atlas-battle.png)。Vulkan 截图与逐 Draw 结果见 `vulkan-close.png`、`vulkan-mid.png`、`vulkan-panorama.png`、`vulkan-battle.png`、`vulkan-frame-tree.json` 和 `vulkan-terrain-draws.json`。
