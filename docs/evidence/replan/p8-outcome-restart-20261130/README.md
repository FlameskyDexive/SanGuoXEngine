# P8 胜负反馈与重新开始实现

## 实现

- `SanguoBattleDriver` 创建编辑器内 `GameCanvas`，显示战斗操作提示。
- 战斗进入 `Won` 或 `Lost` 后更新为胜利/战败提示。
- 终局后按 `R` 进入清理路径，释放运行时 GameObject、HUD、材质代理、粒子、音频和相机，再重新创建战斗。
- 重新开始不改变逻辑敌人数量，也不修改静态场景对象。

## 自动化结果

- `dotnet build SanGuoXEngine.Game.csproj`：通过，0 errors。
- `dotnet test SanGuoXEngine.Tests.csproj`：52/52 通过。
- `py -3 -m pytest Tools -q`：121 passed。

## 真实编辑器状态

本轮启动了当前源码的 XEngine Editor D3D12 进程，但 Windows Security 的 `PickerHost.exe` 覆盖了编辑器输入，GameView 无法激活，`runtime_screenshot` 返回无活动 GameView。该结果不能作为功能通过截图，因此本目录只记录实现和阻塞状态，待可见 GameView 会话中重拍胜负提示、按 R 重开、runtime_stats 和截图。
