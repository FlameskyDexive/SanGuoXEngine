# P4 桃园不透明场景材质背面剔除

候选在 `sub/sanguo-scene-culling-live` 从整合版本 `0827211` 验收，沿用 `sub/sanguo-scene-culling` 的导入器改动。

## Unity 对照与变更范围

只读 Unity 工程 `F:/jws2/client` 的 `Assets/AllShaders/RayShader/S_Standard_Scene*.shader` 中，`S_Standard_Scene`、`S_Standard_Scene_Lod1` 和 `S_Standard_Scene_Lod2` 的 Forward 与启用的 ShadowCaster Pass 使用默认背面剔除，`Cull Off` 写在 Meta Pass。`t_shanshi04_01.mat` 和 `t_shanshi04_01_lod1.mat` 保存的 `_Cull` 也为 `2`。XEngine `Default/Standard` 通过 `Cull [_Cull]` 读材质，而之前的场景转换把这三个 Shader 的所有材质写成 `0`。

转换器只对这三个 Shader 的不透明、不裁剪材质写 `_Cull=2`。按 `Export/scene/scene-assets.json` 的 Unity 原始材质与 `Export/import/scene-assets.json` 的 `enginePath` 对照，共回填 84 个材质，按主 Shader、LOD1、LOD2 分别为 41、26、17 个。12 个 AlphaTest 变体维持原值。每个 `.mat` 仅改变一个 `_Cull` 标量。常规再生成使用 `Tools/sanguo_import/import_scene_assets.py` 生成材质清单，再运行 `Tools/xengine_live/evals/generate_scene_materials.cs`，同样从转换器输出的 `_Cull` 写入原生材质。

Unity FBX 6100 源文件 `Assets/GameLevels/Raw/Fbx/t_shanshi04_01.FBX` 只有一个 UV 层，含 605 对 UV 和 2676 个角点索引，Unity `.meta` 的 `generateSecondaryUV` 为 `0`。现有 XEngine 导入结果中的 LOD0 `hasUV2=False` 与源文件相符。此处需要另行核对 Unity 实际 baked mesh 的 UV1 输入，重新展 UV 会与现有光照图的烘焙位置失配。

## 测试

当前候选 `py -3 -m pytest Tools -q` 为 142 passed，`dotnet test SanGuoXEngine.Tests.csproj --nologo -v q` 为 53 passed。`git diff --check` 通过。原始输出见 [Python](python.txt) 和 [C#](csharp.txt)。

## 编辑器验收

Editor 启动后等待项目打开和脚本编译，解析并检查磁盘候选的 84 个 `_Cull=2` 材质。同一个 Play 会话暂停模拟，只把这些材质设为 `_Cull=0` 模拟旧值，再恢复磁盘的 `_Cull=2` 重拍。两个配置使用同一个 Debug 引擎构建和预热缓存。GameView 为 1280×720，显示 1.0×、Nearest。三个对照机位沿用 Unity 导出的位姿、50° FOV、0.1–4000 裁剪面和 LOD bias 0.4。战斗样本沿用默认战斗相机和质量配置。Unity 三张参考图和机位见 [M3 桃园场景](../../m3/scene.md)。

| D3D12 GameView | 旧双面 | Unity 背面剔除 | 改变的 RGB 像素 | Draw / Instanced Draw |
| --- | --- | --- | ---: | ---: |
| close | [Off](d3d12-views-off-close.png) | [Back](d3d12-views-back-close.png) | 4,359 | 442 / 379 |
| mid | [Off](d3d12-views-off-mid.png) | [Back](d3d12-views-back-mid.png) | 3,442 | 467 / 399 |
| panorama | [Off](d3d12-views-off-panorama.png) | [Back](d3d12-views-back-panorama.png) | 6,459 | 488 / 418 |
| battle | [Off](d3d12-battle-off-battle.png) | [Back](d3d12-battle-back-battle.png) | 137 | 170 / 90 |

Vulkan close 的 Frame Debugger 两侧各记录 472 个叶事件。岩体 LOD1 的 3 实例静态组保持相同 Renderer ID、实例数和 CW winding，主 Pass 的剔除从 `None` 切为 `Back`。使用 `t_shanshi04_01` 材质的 `t_zxty_HeightPlane` 同时在 `Standard` 和 `StandardShadow` 切为 `Back`。桃树干的 2 实例静态组也切到 `Back`。草、桃树叶和桃树 billboard 的采样行仍为 `None`。见 [Vulkan 原始结果](result-vulkan-close.json)、[Off](vulkan-close-off-close.png) 和 [Back](vulkan-close-back-close.png)。

Unity 导出中 2121 个使用候选材质的 active 节点没有负世界行列式。正面轮廓在四个 D3D12 机位保持，全部机位的 draw 和实例 draw 数一致。像素差异集中在小范围遮挡与材质背面。地形路面缺少 Unity 图集细节，天空偏绿和岩体明暗差保留在 P4；本次画面采样只验收剔除契约与可见正面，没有做性能门禁所需的连续采样。

D3D12 首轮启用 Frame Debugger 后遇到 `D3D12 depth testing requires a depth framebuffer attachment.`，调用栈经过 `BlitShadowAtlasDepth`。D3D12 可见图为关闭调试器的独立采样，逐 Draw 栅格状态取自 Vulkan。D3D12 调试重放问题仍需引擎端复现和修复。

复现时用 `Tools/xengine_live/mcp_live.py --graphics d3d12` 加载 `commands-d3d12-views.json` 或 `commands-d3d12-battle.json`，用 `--graphics vulkan` 加载 `commands-vulkan-close.json`。前三机位的项目启动场景为 `Assets/Scenes/TaoYuan.scene`。PNG、运行时统计和 GPU 事件原始结果与命令同目录。
