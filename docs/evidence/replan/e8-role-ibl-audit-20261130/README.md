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
