# P8 编辑器音频反馈运行时复验（2026-12-03）

本节点复验当前整合分支 `sub/sanguo-demo-rebuild`（源码提交 `2336232`）中的音频桥接。真实 XEngine Editor D3D12 会话进入 `TaoYuanBattle` Play，GameView、运行统计和音频事件计数来自同一条命令流。命令和原始 MCP 返回分别见 `commands-d3d12.json` 与 `result-d3d12.json`，截图见 `gameview-d3d12.png`。

## 结果

- `SanguoAudioDirector` 成功创建并启动战斗循环，`loop=True`。
- 运行时调用技能和命中事件后，计数为 `skill=1`、`hit=145`。计数器证明事件已经经过 `AudioSource` 桥接，Wwise bank 转码和真实设备响度仍需独立节点验证。
- 同一采样的 GameView RT 为 `1280×720`，D3D12 `drawCalls=42`、`instancedDrawCalls=7`、`triangles=136390`、GPU `4.661875 ms`、CPU P95 `17.4121 ms`。当前性能门禁仍按 P7 记录。
- 截图是有效的真实 Editor GameView PNG。默认面板 `0.7626805x + Linear` 的显示缩放仍属于 P2 清晰度开放项。

## 关闭范围

编辑器 PCM 反馈链、战斗循环启动和技能/命中事件触发已完成一次真实运行时复验。完整 Wwise 事件表、WEM→OGG 转码、平台音频设备回放和胜负/重开闭环继续保留在 P8 后续节点。
