# P2 模糊根因：岩体主 Mesh GUID 失配

## 结论

这次审计确认有一条会直接丢失场景几何的资源身份错误，不能靠锐化、后处理或降低 RenderScale 修复：

- `Assets/Scene/Fbx/GameLevels/Raw/Fbx/t_shanshi04_01.FBX` 的 GUID 是 `5f3cf56c-965d-42a5-114d-ba0a2c701065`。
- 原场景把它的主 Mesh 写成 `DeriveSubAssetGuid(parent, "t_shanshi04_01")`：`7bad6c9b-6a32-5878-2b9d-5e750a77e3b3`。
- 重新导入后，编辑器实际暴露的 Mesh stable source id 是 `t_shanshi04_01/slot0`，GUID 为 `3a1f01c3-403d-7e32-1eb2-8dc8c9a9f2c0`。
- 两个场景各有 83 个主岩体 Renderer 仍指向旧 GUID，LOD1 子资产则已经使用有效的 `3749926b-1975-3d5d-b05b-9ed9491b5713`。

因此此前 `SanguoSceneBuilder.ResolveImportedMeshGuid` 虽然能在重新生成场景时选择真实子资产，但直接打开已生成的 `TaoYuan.scene` / `TaoYuanBattle.scene` 不会再次经过 Builder，83 个 Renderer 仍然得到空 Mesh。这会让岩体和地标缺失、轮廓断裂，并放大“场景模糊/失真”的观感。

## 修复

`TaoYuan.scene` 与 `TaoYuanBattle.scene` 的 83 个主 Mesh 引用已改为实际导入子资产 GUID `3a1f01c3-403d-7e32-1eb2-8dc8c9a9f2c0`。未修改 LOD1、材质、相机、RenderScale 或对象数量。

## 证据与限制

- `p1-mesh-subasset-rootcause-20261130/probe-reimport.json`：真实 D3D12 编辑器 Reimport 探针返回 `Mesh|t_shanshi04_01/slot0|3a1f...`。
- 本 worktree 的离线校验确认两个场景都不再含旧 GUID，合计 166 个引用切换到实际子资产。
- 本次采样没有可见 GameView 面板，`runtime_screenshot` 返回 `No active GameView panel`; 因此不能宣称画面截图验收已完成。GameView 清晰度、角色材质和显示链仍需在可见编辑器中复验。
