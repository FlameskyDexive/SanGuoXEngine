# E5 角色、敌人与 Boss 保真（编辑器 Play 验收）

日期：2026-11-29  
后端：D3D12  
验收档：设置 `SANGUO_ROLE_SHOWCASE=1` 后进入 `TaoYuanBattle.scene` Play

## 当前验收结果

- 近景 GameView 能同时看到四英雄、真实黄巾兵 prefab 和吕布 Boss prefab。
- 角色使用导入的 SkinnedMeshRenderer、材质槽和 Animator Controller。黄巾兵和 Boss 的 Idle/Run/Attack/Hurt/Dead 状态映射仍走 `SanguoActorPresenter`。
- `SANGUO_ROLE_SHOWCASE` 只改变编辑器展示机位、视场角和 render-only 坐标映射，战斗内核位置、寻敌、伤害和波次不变。
- 默认编辑器路径不启用 showcase，避免把近景角色预算强加到普通战斗视图。

## D3D12 原始样本

来源：`xengine/runtime-result.json`

- `drawCalls=183`
- `instancedDrawCalls=101`
- `staticBatchGroups=178`
- `staticBatchInstances=708`
- `dynamicBatchGroups=7`
- `dynamicBatchInstances=61`
- `skinnedPaletteRows=46`
- `skinnedPaletteUploads=1`
- `cpuFrameTimeP95Ms=26.19`
- `gpuFrameTimeMs=7.13`
- `sustainedFps=43.76`

截图：`xengine/gameview-d3d12-role-showcase.png`

## 开放差异

- 当前场景光照仍偏白，角色边缘光、皮肤、头发双遍透明和受击闪白尚未达到 Unity 原作效果。
- 近景中黄巾兵数量会形成拥挤队列，下一节点继续处理角色展示预算、波次编排和战斗特效。
- `SANGUO_ROLE_SHOWCASE` 是编辑器验收辅助档，不能替代 E7 默认战斗机位性能结论。

