# P2 role material and IBL audit

- 日期：2026-11-30
- 分支：`sub/sanguo-role-ibl`
- 结论：角色资源导入和材质通道映射没有新的清晰度错误。角色 IBL 仍被引擎能力阻塞。

## 已验证

- 26 个英雄基础材质保留了 Unity `_Unity_SpecCube` 的 Cubemap 类型和 GUID 元数据。
- `_M_Alpha` 通道重排和 `_MainTex`、`_NormalTex`、`_SurfaceTex` 绑定测试通过 20/20。
- 引擎 `Default/Standard` 的反射采样来自全局 `_SpecCube0` / `_SpecCube1`。材质内保留的 `_Unity_SpecCube` 不会自动参与该路径。
- 真实编辑器统计中的 `reflectionProbeCount=1` 伴随 `ambientReflectionFallback=true`，说明当前 probe 没有有效 Cubemap 内容。

## 未关闭门禁

本节点没有把空 probe 或截图缩放当成 IBL 通过。`ReflectionProbe.RenderProbe()` 当前只分配空 Cubemap，不捕获天空或场景。金属反射、边缘光、假皮肤和头发多遍透明的 Unity 对齐保持开放。

当前节点的真实 GameView 视觉接受为 `unverified`，因为没有有效 Cubemap 可供同机位角色材质对照。引擎主线需要先完成天空或场景 Cubemap capture，再重拍角色近景。

## Runtime IBL follow-up

The original audit observed `ambientReflectionFallback=true` because the scene probe referenced no imported cubemap. The scene builder now derives a 32px mipmapped cubemap from the dusk panorama, writes `Assets/Scene/Sky/SkyDuskReflection.asset`, adds a large scene probe, and the battle driver binds the imported cubemap once at Play startup to cover dependency-order races.

Current D3D12 Play probe evidence reports `probe=True size=32`, `reflectionProbeCount=1`, and `ambientReflectionFallback=false`. The same sample reports 167 draws, 88 instanced draws and 6.29 ms GPU. A Unity/XEngine material screenshot comparison is still open because the GameView import storm prevented a same-run visual capture.

## Real GameView role showcase after Cubemap binding

- `gameview-role-showcase-ibl-d3d12.png` is a current 1280×720 D3D12 Play sample with `SANGUO_ROLE_SHOWCASE=1` and `SANGUO_EDITOR_POST=1`.
- The same sample reports `reflectionProbeCount=1`, `ambientReflectionFallback=false`, 176 draw calls, 78 instanced draws, 25.25 ms GPU and 29.71 sustained FPS.
- The cubemap path is active in the real GameView. Scene color grading and authored pose/camera composition still differ from the Unity reference and remain open under P3/P4.

## Default quality role sample

A second 1280×720 D3D12 sample without post FX keeps the authored dusk color closer to the existing scene baseline. It reports `ambientReflectionFallback=false`, 167 draws, 78 instanced draws, 8.95 ms GPU and 47.15 sustained FPS. The scene still has the known white-lightmap and camera-composition differences.
