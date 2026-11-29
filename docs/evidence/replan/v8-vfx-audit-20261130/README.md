# V8 P8 画面清晰度与材质加载审计

日期：2026-11-30  
分支：`sub/sanguo-vfx-feedback`  
工作树：`D:\Engine\XEngine\Build\Worktrees\sanguo-vfx-feedback`  
后端：D3D12，编辑器 Play，`TaoYuanBattle.scene`

## 结论

1. 运行时相机没有继续使用低分辨率缩放。相机探针记录 `RenderScale=1`、`PixelWidth×PixelHeight=1920×1080`、`PixelRect=1920×1080`、`HDR=false`、`Effects=0`。
2. 角色材质的纹理引用没有发现持久性 GUID 缺失。等待资产导入稳定后，关羽、赵云、刘备、张飞和吕布的材质引用均能解析到纹理，实测尺寸为 256²、512² 或 1024²，且带 mip 链。静态引用测试覆盖全部 `Assets/Heroes/Materials/Hero_*.mat`，确认每个纹理 GUID 都有对应 `Assets/Heroes/Textures/*.png.meta`。
3. 资产未稳定时会出现假性的“角色灰/糊”。10–15 秒窗口内，部分角色材质的纹理 `Res=null`，编辑器日志持续导入角色动画、RPG VFX 包和材质，`runtime_stats` 仍是零渲染帧。等待 60 秒后同一探针中的纹理引用恢复，说明这是编辑器资产导入/缓存未完成造成的首帧状态，不能据此修改材质 GUID。
4. 当前 MCP 启动的编辑器没有可见 GameView。`runtime_screenshot` 返回 `width=0,height=0`，`runtime_stats` 没有场景帧。诊断捕获通过 `CaptureSceneFrame` 得到 960×540 PNG，但画面为灰底且角色上下倒置，因此 `visualAcceptance=unverified`，该 PNG 不能作为 GameView 通过证据。

## 复现命令

`commands-settle.json` 记录同一 Play 的完整命令，包含编译等待、进入战斗、60 秒资产导入稳定窗口、捕获、`runtime_stats` 和材质尺寸探针。`result-settle.json` 保留原始返回，`capture-d3d12.png` 是诊断捕获。

关键尺寸链：

```text
GameView runtime_screenshot: width=0, height=0, no active GameView panel
Battle Camera: RenderScale=1, Pixel=1920x1080, Rect=1920x1080, target=surface
CaptureSceneFrame diagnostic PNG: 960x540
```

## 测试

- `py -3 -m pytest Tools -q` → 119 passed
- `dotnet test SanGuoXEngine.Tests.csproj --nologo -v q` → 52 passed

本节点没有修改引擎源码，也没有调整材质或纹理参数。下一步需要在可见 GameView 中重复同一尺寸探针，并单独修复 GameView 面板激活和 CaptureSceneFrame 行序/姿态问题后，才能对角色和场景清晰度做截图验收。

