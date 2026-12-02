# P3 角色清晰度审计（2026-12-02）

## 结论

本节点没有对角色纹理做猜测性锐化或降低 mip 级别。角色贴图源文件和 Unity 导出记录均为 512×512，XEngine `.meta` 保留了 mipmap、Bilinear 和最大尺寸 512，材质绑定完整。角色近景旧对照图中可见的软化主要来自 GameView 面板 auto-fit / 历史 RenderScale，而不是角色纹理被错误缩小。GameView 显示链由 `sub/sanguo-blur-gameview` 继续修复。

角色与 Unity 的可见差异仍存在于披风/飘带等动态附属物和材质着色模型，属于模型/动画/材质保真问题，不应以锐化处理掩盖。

## 证据

- Unity `Tex_LvBu_Body_D.tga.meta` 记录 `maxTextureSize=2048`、`enableMipMap=1`、`filterMode=1`、`aniso=1`、`mipBias=-0.3`，源 TGA 实际尺寸 512×512。
- XEngine `Tex_LvBu_Body_D.png.meta` 记录 `maxTextureSize=512`、`generateMipmaps=true`、`minFilter=3`（LinearMipmapNearest）、`magFilter=1`（Linear）。PNG 实际尺寸 512×512。
- 角色材质 `Hero_LvBu_Body.mat` 的 `_MainTex`、`_NormalTex`、`_SurfaceTex` 和 `_EmissionTex` 均有有效 AssetID。
- Unity/XEngine 角色图对照保存在历史目录 `e2-role-fidelity-20261129`。差异集中在披风/飘带和着色外观，不是贴图尺寸缺失。

## 未关闭项

1. GameView native 1.0x、整数 Point 和 auto-fit 三组真实截图需要由显示链分支重新采样。
2. XEngine 尚未消费 Unity 的 `mipBias=-0.3`，需要引擎侧 sampler contract 节点单独实现和测量，不能在子模块内伪造。
3. 角色披风/飘带动态骨骼、透明排序和材质边缘光仍待 P3/P8。

## 验证

`py -3 -m pytest Tools/sanguo_import/tests/test_engine_meta.py Tools/sanguo_import/tests/test_visual_asset_references.py -q` 应作为本节点回归命令。
