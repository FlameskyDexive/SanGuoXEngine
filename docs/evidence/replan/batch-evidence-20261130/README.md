# V5/V6 批次证据采集与校验

本目录的采集结果来自 XEngine Editor Play 的 mcp_live.py。批次统计工具只负责把
runtime_stats 归一化为可审查的 JSON，并检查字段完整性、数值类型和 surface 尺寸。
它不把计数下降或截图存在自动判定为画面通过，真实 GameView 截图仍需逐帧检查。

## 使用

在 SanGuoXEngine 根目录执行：

    py -3 Tools/sanguo_import/batch_evidence.py docs/evidence/replan/e3-dynamic-instancing-20261129/result.json --out docs/evidence/replan/batch-evidence-20261130/normalized.json

多个采样可以直接把 mcp_live 的命令结果放在同一个输入文件中。输出包含：

- schemaVersion、sampleCount、latest
- surfaceWidth、surfaceHeight
- staticBatchGroups、staticBatchInstances
- dynamicBatchGroups、dynamicBatchInstances
- instancedDrawCalls、drawCalls
- static/dynamic collection cache hits and rebuilds
- cpuFrameTimeP95Ms、gpuFrameTimeMs、presentWaitMs、sustainedFps
- screenshots 和 visualAcceptance=unverified

缺少字段或出现负数时命令返回退出码 1。旧的样本如果没有新统计字段，会被标成不完整，不能当作 V5/V6 当前通过证据。

## 证据协议

每份报告必须与原始 result JSON、commands JSON 和同一次真实 Play 的 GameView PNG 放在同一节点目录。
截图路径由 runtime_screenshot 返回，若工具写入 .xengine/screenshots，应将实际 PNG 复制到节点目录后再引用。


现有真实编辑器截图：source-gameview-d3d12.png，来源为 e3-dynamic-instancing-20261129 的同一 mcp_live Play 采样。该截图用于确认采集上下文，当前工具自身不改变画面。
