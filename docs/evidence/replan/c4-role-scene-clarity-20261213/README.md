# C4 角色与场景清晰度节点

## 当前改动

`SanguoSceneBuilder` 现在把 LODGroup 的 renderer 路径放入待解析列表，完成所有节点创建后再绑定。Unity 导出顺序中父节点携带 LODGroup，子节点 renderer 在后面出现。原实现只在当前节点表中查找，导致树、竹子和部分场景物件的 LOD level 为空，运行时会表现为错误的远景层级和细节缺失。

## 测试

```text
py -3 -m pytest Tools -q
143 passed
```

新增 `test_scene_builder_lod_contract.py`，检查两阶段绑定和缺失引用警告。

## 运行时审计

当前源码启动 D3D12 Editor 后，离线/运行时资源审计返回 `TaoYuanBattle objects=4853 lods=1378 renderers=3256 resolved=3256 missing=0 skinned=30`。这证明资源解析完整，但不能证明 LOD renderer 引用已经在重新生成场景后生效。

尝试使用 `Tools/xengine_live/mcp_live.py` 进入 Play 时，当前会话没有 active 可见 GameView，`runtime_screenshot` 返回 `No active GameView panel or render target`，`runtime_stats.gameViewHasRenderTarget=false`。因此本节点暂不宣称真实 GameView 截图验收通过。重新生成场景需要 `Export/scene/scene.json`，该文件不在本独立 worktree 中，生成探针返回 `DirectoryNotFoundException`。

## 后续验收

在有可见 GameView 的桌面 Editor 中重新生成 `TaoYuanBattle.scene`，分别采集 close、mid、panorama 的 native 1.0x 和整数 Point 截图，并记录每个 LODGroup 的 level renderer 数量、当前 level、Mesh、RT 尺寸和 `runtime_stats`。该证据完成前，父整合分支不应把本节点标为画质关闭。
