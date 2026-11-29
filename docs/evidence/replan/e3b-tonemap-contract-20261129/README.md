# E3b 后处理输出契约验收

本节点统一 Tonemapper、硬件 sRGB 中间目标、最终 GameView Blit 和截图读取的颜色契约。

## 引擎验证

- `dotnet build XEngine.Editor/XEngine.Editor.csproj --no-restore` 通过。
- `SrgbTextureSamplingTests`：4/4 通过，覆盖 D3D12/Vulkan 的 sRGB 采样、Alpha、Tonemapper 行序和低强度值。
- `ViewportColorTransferPixelTests`：5/5 通过，覆盖 OpenGL、D3D12、Vulkan 的 raw、Paper 和 GameView capture。
- `RenderTextureCopyOrientationPixelTests`：3/3 通过。

## 真实编辑器 Play

- D3D12 后处理 GameView：`gameview-tonemap-d3d12-e3b-final5.png`。
- Vulkan 后处理 GameView：`gameview-tonemap-vulkan-e3b-final.png`。
- 两端均为 `imageEffects=2`、`postFxSubmissions=2`、`blitOperations=2`，截图无上下翻转，D3D12 与后处理基线的 RGB 均值差异约 0.1。
- D3D12 稳态样本约 29.9 FPS，GPU frame time 约 20.9 ms，Vulkan 稳态样本约 42.8 FPS，GPU frame time 约 22.6 ms。后处理正确性已收口，编辑器整体性能门禁仍由 E5/E7 负责。

## 变更边界

- Tonemapper 中间目标使用 `Color4bSrgb`，shader 保持线性输出，由硬件 sRGB 目标完成一次编码。
- 普通 UNORM GameView 目标由最终 Blit 显式执行一次 sRGB 编码，并发布实际目标编码状态。
- D3D12 HDR `Short4` 后处理使用对应行序，普通 LDR 输入保持原始行序。

Magick.NET-Q16-HDRI 14.13.0 的 NU1902/NU1903 安全审计告警仍是发布门禁开放项。
