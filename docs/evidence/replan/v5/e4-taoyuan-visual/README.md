# E4 桃园场景保真（编辑器 Play 验收）

日期：2026-11-29  
后端：D3D12  
入口：`TaoYuanBattle.scene` → Editor Play → GameView  
机位：Unity close fixture 派生的 Battle Camera

## 当前验收结果

- GameView 能稳定显示桃园道路、桥墙、岩石、枯树、天空和战斗展示层。
- 四英雄、吕布和首波黄巾兵被映射到开放道路侧，角色不再落在门楼近裁面或被中央岩石完全遮挡。
- `SanguoBattleDriver` 的展示映射只改变渲染坐标，战斗内核坐标、寻敌和命中坐标保持不变。
- 场景生成后编辑器可正常导入，静态注册与同 Mesh GPU Instancing 仍然生效。

## D3D12 原始样本

来源：`xengine/runtime-result.json`

- `drawCalls=205`
- `instancedDrawCalls=112`
- `staticBatchGroups=193`
- `staticBatchInstances=770`
- `dynamicBatchGroups=8`
- `dynamicBatchInstances=73`
- `cpuFrameTimeP50Ms=25.16`
- `cpuFrameTimeP95Ms=30.07`
- `gpuFrameTimeMs=7.51`
- `sustainedFps=36.73`
- `postFxSubmissions=0`

截图：`xengine/gameview-d3d12-close.png`

## 开放差异

- Unity 参考画面的天空、曝光和烘焙光照仍有明显色调差异。编辑器默认关闭全分辨率后处理以保护交互帧率，后处理只保留为可选画质路径。
- 16 个 SpeedTree `.asset` 网格当前没有 scene manifest，生成器跳过这些树节点。
- 角色尺寸、桥区遮挡和远景材质仍需在 E5 角色保真与后续场景资产节点继续对齐。

