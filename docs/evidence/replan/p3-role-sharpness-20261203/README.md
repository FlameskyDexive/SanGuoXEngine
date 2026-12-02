# 角色清晰度复验（2026-12-02）

## 采样范围

本节点在独立 worktree `sub/sanguo-role-sharpness` 中用真实 `XEngine.Editor.exe --serve --graphics=d3d12` 打开 `Scenes/TaoYuanBattle.scene`。运行时设置 `SANGUO_ROLE_FIXTURE=close` 和 `SANGUO_ROLE_SHOWCASE=1`，再读取角色相机、蒙皮网格、材质纹理和 GameView 显示链。

命令文件是 [commands-d3d12-v4.json](commands-d3d12-v4.json)，原始 MCP 返回是 [result-d3d12-v4.json](result-d3d12-v4.json)，结构化结论在 [audit.json](audit.json)。

## 已确认的运行时状态

- 近景目标是 `Hero_GuanYu`，相机到角色距离 `5.711069 m`，FOV `38°`，`RenderScale=1`，相机像素为 `1920×1080`。
- 角色有 5 个 `SkinnedMeshRenderer`，5 个网格均已解析。首个身体网格是 `Hero_GuanYu_Body`，顶点数 5016。
- 身体材质的主贴图、法线和 Surface 贴图都是 `512×512`，都启用 mip。主贴图和法线为 `LinearMipmapNearest/Linear`，Surface 为 `LinearMipmapLinear/Linear`。
- 这组数据排除了“角色源贴图被导入成极低分辨率”这一根因。

## 仍能解释肉眼发糊的链路

GameView 目标是 `1280×720`，当前显示矩形是 `1242.6667×699`，缩放 `0.97083336`，Min/Mag 都是 `Linear`。即使角色相机本身以 `RenderScale=1` 渲染，编辑器面板仍会做一次非整数线性缩放。这个结果与已完成的 GameView 显示链审计一致。

Unity 参考导入记录还包含 `mipBias=-0.3`。XEngine 纹理元数据没有该字段，子模块不能凭空改变采样器行为。需要在引擎侧补齐 sampler contract 后，再用同一近景机位做 A/B。

## 截图和限制

[gameview-panel-d3d12.png](gameview-panel-d3d12.png) 是同一真实编辑器会话的 `runtime_panel_screenshot` 1280×720 PNG。图中角色和场景整体上下翻转，说明离屏 GameViewPanel 读回仍有垂直方向问题。该图可证明面板确实有内容和角色细节，不能用来修改相机变换，也不能替代桌面可见 GameView 验收。

同一会话的 `runtime_screenshot` 在等待完整可见 GameView 帧时超时。`runtime_stats` 记录了 RT 存在和清晰度相关字段，但该次采样包含离屏截图造成的长帧，不能作为性能门禁。父任务仍需完成桌面可见 GameView 的 native 1.0x Nearest、整数 Point 和 auto-fit 对照。

## 结论

角色纹理尺寸、mipmap、材质绑定和近景 LOD 在本次运行时检查中没有发现新的导入错误。当前可落地的清晰度修复属于编辑器显示缩放和引擎 sampler contract。角色专用 shader 的头发多遍透明、边缘光和假皮肤差异仍是独立的材质保真节点。
