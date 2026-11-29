# P3 黑色块状几何审计

- Frame Debugger 的 HeightPlane draw 绑定 `t_shanshi04_01_d 512x512`、`t_shanshi04_01_n 1024x1024` 和 `t_shanshi04_01_m_SFX 512x512`，不是空材质或缺失纹理。
- Terrain draw 也进入 Standard 路径。两次运行时 A/B 将 `t_zxty_HeightPlane` 与 `t_zxty_Terrain01` 的 `LightmapIndex` 改为 -1，黑色块状区域仍存在，暂不把问题归因到这两个 Renderer 的 LightmapIndex。
- 当前开放方向是静态光照数据绑定、背面/几何缺口或场景材质光照路径，继续用 Frame Debugger 和同机位对照定位。

证据：`commands.json`、`result.json`、`commands-disable-lightmap.json`、`result-disable-lightmap.json`、`gameview-disable-lightmap.png`。