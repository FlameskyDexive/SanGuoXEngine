# E6 战斗、特效、音频和交互（编辑器首个反馈版本）

日期：2026-11-29  
后端：D3D12  
验收入口：`TaoYuanBattle.scene` → Editor Play → GameView

## 已验收链路

- 固定 60 Hz 战斗步进、空间哈希寻敌、对象池命中集合、技能时间轴和数据驱动伤害继续运行。
- 命中特效和技能粒子复用两个共享粒子系统，不为每次命中创建新粒子对象。
- 血条、伤害数字和受击状态在 GameView 可见。
- 新增命中、技能触发的相机震动。震动使用固定步进时间、正弦扰动和衰减包络，运行时不分配托管对象。
- 现有 WASD、1–4 切换、J 普攻连段和 K 闪避输入保持可用。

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
- `cpuFrameTimeP95Ms=29.17`
- `gpuFrameTimeMs=6.26`
- `sustainedFps=39.20`

截图：`xengine/gameview-d3d12-camera-shake.png`

## 开放项

- Wwise→OGG 事件和音频混音尚未接入。
- 原作 42 类特效材质仍未完成逐项映射，当前使用共享粒子近似。
- 胜负流程已有内核状态和日志，GameView 结算 UI 仍待补齐。

