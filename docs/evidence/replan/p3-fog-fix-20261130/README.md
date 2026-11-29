# P3 桃园雾设置迁移修复

- 日期：2026-11-30
- 修复：`SanguoSceneBuilder` 消费 Unity `renderSettings.fog=false`，生成场景显式写入 `FogMode.Off`。已同步修正 `TaoYuan.scene` 和 `TaoYuanBattle.scene` 的序列化场景数据。
- 代码测试：Python 121/121，SanGuoXEngine C# 52/52，`SanGuoXEngine.Editor.csproj` 构建 0 error。

## 真实 GameView

| 后端 | `fogMode` | PNG | GPU | CPU P95 | sustained FPS |
|---|---|---:|---:|---:|---:|
| D3D12 | Off | 1280×720 | 6.60 ms | 24.22 ms | 28.03 |
| Vulkan | Off | 1280×720 | 22.68 ms | 27.61 ms | 23.78 |

两次采样都在真实 Editor Play 中返回 `fogMode=Off`，并保存了同一 commands 流的截图与 `runtime_stats`。关闭错误的 ExponentialSquared 雾后，桥面、岩体、树木和角色轮廓不再被 100 m 雾距离直接压成灰白，静态/动态批次计数保持不变。

## 开放差异

这一步关闭的是错误的 Unity 设置迁移，不等于场景最终保真。光照图方向/阴影遮罩、材质高光、天空颜色和部分黑色缺失材质仍需 P2/P3 后续节点继续处理。P7 的编辑器 60 FPS 门禁仍开放。

## 证据

- `commands-d3d12.json`
- `result-d3d12.json`
- `result-vulkan.json`
- `gameview-d3d12.png`
- `gameview-vulkan.png`