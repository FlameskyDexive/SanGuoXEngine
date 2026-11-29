# P3 天空显示纹理与 Cubemap 角色 IBL 分离

- 日期：2026-11-30
- 代码：`SanguoSceneBuilder` 将显示天空固定为 `Tex_taoyuan_sky.png`，HDR `Tex_hdr_the_sky_dusk.hdr` 继续只用于 Cubemap/IBL。
- 资产：`Assets/Environment/SkyDusk.mat` 的 `_MainTex` 已切换到 PNG GUID `c6abe599-4cc5-4cd1-8b06-9d53dc4f679e`。

## 结果

当前源码真实 D3D12 GameView 返回 `materialLoaded=True`，PNG 为 1280×720，`ambientReflectionFallback=false`。天空从灰白平面恢复为蓝天、橙色地平线和山体层次，角色反射仍走 HDR 派生 Cubemap。该节点不改变静态/动态批次统计。

- `drawCalls=167`
- `instancedDrawCalls=88`
- `gpuFrameTimeMs=6.78`
- `cpuFrameTimeP95Ms=23.30 ms`
- `presentWaitMs=8.41 ms`

## 开放差异

黑色块状几何仍需继续定位，当前 Frame Debugger 已证明 HeightPlane 和 Terrain 纹理资源绑定正常，下一步排查光照图/材质光照路径。P7 60 FPS 门禁继续开放。

## 证据

- `commands-d3d12-verified.json`
- `result-d3d12-verified.json`
- `gameview-d3d12-verified.png`