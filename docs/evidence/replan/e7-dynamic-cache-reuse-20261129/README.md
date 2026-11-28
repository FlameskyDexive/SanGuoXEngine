# E7 动态缓存与性能探针

这是 E7 的诊断节点，记录编辑器 Play 的 600 帧分配探针和当前失败状态，不代表 E7 通过。

## 测试配置

- 后端：D3D12
- 场景：`Scenes/TaoYuanBattle.scene`
- 入口：`Tools/xengine_live/mcp_live.py --graphics d3d12 --cmds commands.json`
- 探针：`SANGUO_PERF_PROBE=1`
- 预热：120 帧
- 采样：600 帧

## 当前结果

原始日志记录：

```text
[SanguoPerf] 600-frame probe allocatedBytes=425637336 gen0=53
```

后续延长探针以便跨过战斗失败状态后，结果约为 4.2–4.35 GB 分配、379–388 次 Gen0。固定步模拟段约 2.3 MB，LateUpdate 段约 0.36 MB，主要分配发生在编辑器渲染与收集路径。

本轮 GameView 接口在长采样后返回 `No active GameView panel or render target`，没有可接受的新截图。D3D12 稳态也只有约 14–17 FPS，远未达到 E7 的 CPU P95 ≤ 16.6 ms、600 帧零 Gen0 GC 和稳定 60 FPS 门禁。

## 结论

静态物件仍按 `IsStatic` 进入场景级静态实例注册表，同 Mesh/材质状态的动态物件仍走 GPU Instancing。E7 性能门禁保持未通过，PC/手机包继续冻结。下一轮需要在可复现的低宿主负载下继续拆分渲染收集、编辑器 UI 和 D3D12 资源创建分配。
