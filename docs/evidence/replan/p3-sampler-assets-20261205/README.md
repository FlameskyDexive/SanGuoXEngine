# P3 角色与桃园纹理采样资产

旧版导出缺少 Unity `TextureImporter` 的各向异性和 mip 偏置。这次从原工程 `.meta` 中按 Unity GUID 核对 `textureSettings`，用英雄与场景导入器在临时目录重生成纹理元数据，再按 XEngine GUID 验证目标资产。迁移只写入现有 `.meta` 的 `anisoLevel` 与 `mipBias`。重跑导入时，拆分同一原始贴图通道的 Surface 和 Emission 也继承原采样值。

| 范围 | 直接导入 | 通道拆分 | `anisoLevel` 分布 | `mipBias` |
| --- | ---: | ---: | --- | ---: |
| 英雄与吕布 | 78 | 31 | `1` × 102，`2` × 7 | -0.3 |
| 桃园场景 | 177 | 48 | `1` × 223，`4` × 2 | -0.3 |
| 黄巾兵 | 1 | 0 | `1` × 1 | -0.3 |
| 合计 | 256 | 79 | `1` × 326，`2` × 7，`4` × 2 | -0.3 |

`Tex_GuanYu_Skin_N_NRM` 是 2× 各向异性的近景检查点。`b_hn_zhangpeng01_m` 的 Unity 源贴图与实际材质使用的 `b_hn_zhangpeng01_m_SFX` 都写入 4×。黄巾兵独立导入的主贴图通过 Unity 原材质 GUID 和两个 1024² RGBA 图像逐通道像素相等核对。上述元数据保持已提交的纹理尺寸、颜色空间、mip 生成开关及导入过滤模式。

## 验证

- 基线为 SanGuoXEngine `c6662df`。输入使用 `Export/heroes/heroes.json`、`Export/scene/scene.json`、`Export/scene/scene-assets.json` 和只读 Unity 工程 `F:\jws2\client`。已有导出文件缺少两项参数，重生成前直接从同 GUID 的 Unity 纹理 `.meta` 补入。
- Python 命令为 `py -3 -m pytest Tools -q`，共 130 个测试通过。角色与场景导入测试覆盖纹理通道拆分的 sampler 继承。
- `asset-audit.json` 记录资产范围、分布和校验样本。`git diff --check` 通过。
- C# 工程测试 53 项通过。XEngine Runtime 采样、D3D12 描述符、sRGB 回归 25 项通过，覆盖 D3D12、Vulkan 和 OpenGL。测试以同一纹理提交超过 2048 个历史采样组合，验证 D3D12 描述符在帧 fence 后可回收。引擎采样提交为 `a4be8a3db`。
- 编辑器启动导入回归 84 项通过。基线的独立 worktree 刷新超过六分钟仍反复解析两份桃园场景。引擎 `c9c007c42` 将启动阶段的场景依赖刷新合并，当前候选在约 4 分 51 秒内完成头一次完整刷新。1753/1753 项成功，`SampleScene`、`TaoYuan` 和 `TaoYuanBattle` 各导入一次。启动优化与采样为不同的引擎提交，原始验证摘要见 `verification.txt`。

## D3D12 编辑器 GameView

真实 `TaoYuanBattle` Play 在冷导入完成后新启编辑器进入。固定 HD 1280×720、1.0x、Nearest，使用默认战斗相机。暂停同一画面，先以旧采样设置抓图，再恢复项目实际载入的 Unity 设置重拍。两次只改已加载纹理的采样参数。有效对象中共有 239 张纹理实际载入了 `mipBias=-0.3`，其中 8 张请求 2× 或 4× 各向异性。旧设置的双线性和三线性默认各向异性分别是 1× 和 8×。

| 样本 | PNG |
| --- | --- |
| 旧采样 | [battle-legacy.png](battle-legacy.png) |
| Unity 导入采样 | [battle-unity-sampler.png](battle-unity-sampler.png) |

两张原始 PNG 有 93,362 个像素的 RGB 变化。该结果验证实景取样生效，前后触及的局部纹理可由同机位截图对照。导入来源与运行时值见 `asset-audit.json` 和 `battle-result.json`。单独的采样测试验证材质所用的 mip 像素读值随负偏置变化。Unity 场景参考机位和旧对照见 [M3 场景](../../m3/scene.md)，本节点的暂停战斗帧与参考场景机位不同。

同次短窗口采样为 170 draw / 90 instanced、272,714 triangles、GPU 8.74 ms，CPU P95 45.24 ms。采样发生在进入 Play 后的第一个短窗口，未达到 P7 的稳态样本要求。旧脚本里的辅助角色探针在此轮引用了过期的字段，场景状态、显示诊断、暂停、采样切换、两帧截图和退出均另由 MCP 返回确认。使用修正的近景探针采集 `close-diagnostics.json`，确认关羽机位距离 5.70 m、解析 5/5 蒙皮网格，载入 242 张有偏置的贴图。此轮桌面和 RT 均发现 close 机位上下颠倒，归入后续角色检查机位修复。默认战斗画面上下正常。

候选用当前本地源码构建。同一 A/B 两侧共享引擎构建，工作区其他已有引擎改动未纳入这两个提交。Windows 后端的采样验收通过，Metal/WebGPU 继续读取旧后端默认值，留待平台阶段验证。
