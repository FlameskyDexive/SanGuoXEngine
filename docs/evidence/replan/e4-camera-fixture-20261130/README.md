# E4 桃园相机 fixture 对齐（编辑器优先）

日期：2026-11-30  
主场景：`TaoYuanBattle.scene`  
主验收面：XEngine Editor Play / GameView

## 这次收口的内容

- `Tools/xengine_live/fixtures/taoyuan-camera-fixtures.json` 固化 Unity `close`、`mid`、`panorama` 三个原始机位。
- `battle-editor-default` 保留当前编辑器近景展示映射。
- `battle-editor-open-road` 提供可逆的横移机位，用于把战斗展示从前景岩体移到开放道路。它只改相机与展示坐标映射，`hideObjects` 始终为空。
- `occlusion-audit.json` 根据原始场景相机射线列出近距离遮挡候选，供 GameView 截图逐项核对。报告把 `Root/StaticObject/Building/b_zx_fangzi03_01 (4)`、`Root/StaticObject/Building/b_zx_shitai02_01 (15)` 和两棵 `i_ly_mutong01_01` 标为主要候选。

## 验收证据

- `Tools/sanguo_import/tests/test_camera_fixtures.py` 覆盖 fixture 名称、原始坐标、四元数归一化、可逆偏移和无隐藏策略。
- `baseline-close-gameview.png` 是当前真实 D3D12 GameView 基线截图，保留了前景岩体和道路，用来判断新 fixture 是否通过相机修正解决遮挡。
- `occlusion-audit.json` 是同一导出场景的射线审计，未修改场景节点。

## 运行

```powershell
py -3 -m pytest Tools/sanguo_import/tests/test_camera_fixtures.py -q
```

编辑器验证时，在真实 Play 中分别采集 `battle-editor-default` 与 `battle-editor-open-road`，并在同一时间窗保存 D3D12/Vulkan GameView、`runtime_stats` 和当前 fixture 名称。只有角色、道路和门楼地标同帧可见且 `hideObjects=[]` 时才关闭 E4 门禁。
