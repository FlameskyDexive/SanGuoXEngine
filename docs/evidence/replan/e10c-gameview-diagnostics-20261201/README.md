# E10c GameView 输出链路诊断

本节点使用当前 `XEngine.Editor` Debug 构建、D3D12、`TaoYuanBattle.scene` 和活动 GameView
完成了三种显示采样。每个 JSON 同时保存了 GameView 诊断字段、同一次采样的 `runtime_stats`
和 PNG 回读结果。

| 样本 | RT | 面板显示 | 过滤 | 结论 |
|---|---:|---:|---|---|
| [auto-fit](auto-fit.png) | 1280×720 | 976.23×549.13，0.76268x | Linear | 线性缩放会使面板画面变软 |
| [native-1x](native-1x.png) | 1280×720 | 1280×720，1.0x | Nearest | 原生 1.0x 显示链路保持像素清晰 |
| [integer-point](integer-point.png) | 1280×720 | 1280×720，1.0x | Nearest | 整数 Point 与原生 1.0x 使用同一采样契约 |

`integer-point.json` 的 `sourceSample=native-1x` 明确记录了两种显示模式在固定 1280×720
目标上的等价关系。引擎诊断来自已推送的 `main` 提交 `49f9f2d15`，其
`GameViewDisplayTextureFilterTests` 为 5/5，Editor Debug 构建无错误。

三组 PNG 都来自活动 GameView 的 1280×720 render target。auto-fit 仅改变面板显示矩形，未
改变相机 RT，因此场景和角色的整体软化根因是显示阶段的降采样。当前 PNG 仍能看到岩体倒置、
黑色背面和遮挡异常，属于 P4 场景保真节点。
