# P8 胜负提示与重新开始真实验收（2026-12-03）

本节点使用当前整合分支的真实 XEngine Editor D3D12 Play 会话，命令和原始返回保存在 `commands-d3d12.json` 与 `result-d3d12.json`。两张 PNG 来自同一会话的 GameView，尺寸均为 1280×720。

进入 Play 后，运行时查到 `Sanguo Outcome Canvas`，提示文本为“战败 · 按 R 重新开始”，并保存 `gameview-before-d3d12.png`。随后调用 `SanguoBattleDriver.RestartBattle`，等待重建完成后查到一个 Canvas 和一个 driver，提示恢复为“战斗进行中 · J 攻击 K 闪避 R 重新开始”，并保存 `gameview-after-d3d12.png`。

两次状态查询都来自运行时对象，不是静态文本扫描。重开前后 GameView RenderTarget 都是 1280×720，音频与角色场景仍可渲染。重开后 `staticRegistryFullRebuilds` 从 1 增加到 2，说明重建路径会重新初始化静态注册表，后续需要继续确认重复重开不会累计资源和内存。

当前开放项是完整胜利路径、Wwise 转码与真实设备响度验证，以及长时间重复重开的内存回归。P7 性能门禁仍按独立节点处理。
