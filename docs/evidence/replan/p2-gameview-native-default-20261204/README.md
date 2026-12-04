# P2 GameView 默认清晰预览验收（2026-12-04）

本节点修复编辑器固定 Game 分辨率的默认显示策略。`TaoYuanBattle` 的相机仍渲染
1280×720、`RenderScale=1`；当 GameView 面板小于 RT 时，固定分辨率默认使用
1.0x + `Nearest/Nearest`，避免 0.76268x 的 Linear 二次缩放把角色和场景整体软化。
用户仍可手动切回 auto-fit（Linear）或整数 Point 2x。Free Aspect、比例分辨率和
Simulator 保留原来的 fit 行为。

## 真实编辑器证据

命令由当前 `Build/Editor/Debug/net10.0/XEngine.Editor.exe` 执行，D3D12、同一 Play
会话、同一场景和同一相机，先等待编译与资源稳定，再依次采集三种显示模式。截图是
1280×720 RT 回读；显示缩放、过滤器和帧统计来自同一步骤的 diagnostics/runtime_stats。

| 模式 | RT | display rect | scale | Min/Mag | CPU P95 | GPU | 结论 |
| --- | --- | --- | --- | --- | ---: | ---: | --- |
| 默认 native | 1280×720 | 1280×720 | 1.0 | Nearest/Nearest | 18.20 ms | 9.25 ms | 默认不再软化，少量边缘按 1:1 裁剪 |
| auto-fit | 1280×720 | 976.23096×549.12994 | 0.7626805 | Linear/Linear | 18.06 ms | 8.77 ms | 诊断用，仍会产生面板缩放软化 |
| Point 2x | 1280×720 | 2560×1440 | 2.0 | Nearest/Nearest | 18.47 ms | 9.04 ms | 整数放大保持像素边界，面板裁剪 |

有效帧均为 170 draw calls、90 instanced draws、272,698 triangles、`missing=0` 的
当前场景；默认 native 样本 `presentFps=55`，本节点只改变编辑器预览缩放，不改变
相机 RT、渲染对象或画质设置。

## 文件

- `commands.json`：同一会话的 native、auto-fit、Point 2x 命令。
- `result-v2.json`：原始 MCP 结果和 runtime_stats。
- `native-default.png`、`auto-fit.png`、`point-2x.png`：三次真实 GameView RT 回读。
- `GameViewPanel.Navigation.cs` / `GameViewPanel.cs`：固定 Game 分辨率默认 native 策略。

## 自动化验证

```powershell
dotnet test XEngine.Editor.Test/XEngine.Editor.Test.csproj --no-restore --nologo -v q `
  --filter "FullyQualifiedName~GameViewViewportNavigationTests|FullyQualifiedName~GameViewDisplayTextureFilterTests"
```

结果：**41 passed**。编辑器 Debug 构建：0 errors；依赖包的 NU1901/NU1902/NU1903
仍按仓库基线保留。
