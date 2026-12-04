# P7 敌人 AI 冷却热路径复验（2026-12-04）

本节点把敌人 AI 冷却从 `Dictionary<SanguoFieldActor, float>` 移到 `SanguoFieldActor.AiCooldown`，保留 60 Hz 固定步进、寻敌和攻击时序。这样每个敌人每个固定步只读写自身字段，重开时也随 Actor 一起释放，不再维护独立字典。

当前整合源码真实 D3D12 Editor 采样保存在 `commands-d3d12.json`、`result-d3d12.json` 和 `gameview-d3d12.png`。采样结果为 RT 1280×720、draw/instanced=42/7、稳态 59.66 FPS、CPU P95 17.87 ms、GPU 5.13 ms，`dynamicCollectionCacheBuilds=0`。Python 125 项和 C# 53 项测试通过。

本次采样与前一轮 17.94 ms CPU P95 的差异处于运行噪声范围，不能宣称已经关闭 P7 的 16.6 ms 门禁。代码减少了逻辑热路径的字典访问和重开状态清理，后续仍需在多次重复采样中确认收益。
