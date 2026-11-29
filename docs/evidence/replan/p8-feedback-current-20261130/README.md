# P8 当前源码战斗反馈闭环

- 日期：2026-11-30
- 后端：D3D12
- GameView：HD 1280×720，去雾场景，真实 Editor Play

## 音频桥接

同一次 Play 采样中，`SanguoAudioDirector` 返回 `BattleLoopStarted=true`，战斗循环累计 `PlayedHitEvents=144`。显式触发两次技能 cue 后 `PlayedSkillEvents=2`。音频使用编辑器 PCM bridge，Wwise bank 的 `.wem → OGG` 转码和完整事件表继续保持开放。

## VFX 反馈

同一次 Play 采样通过场景驱动器私有反馈入口触发一次受击粒子和一次技能粒子，运行时返回：

- `hitParticles=96`
- `skillParticles=10`
- `drawCalls=167`
- `instancedDrawCalls=88`
- `staticBatchGroups=155`
- `dynamicBatchGroups=7`
- `gpuFrameTimeMs=7.17`

受击、技能、音频和 GameView 截图均来自当前源码的真实 Play。VFX 使用共享粒子系统，触发后没有改变静态 registry 计数。

## 性能状态

该节点不关闭 P7 60 FPS 门禁。反馈采样 CPU P95 为 23.12 ms，GPU 为 7.17 ms，Present wait 为 7.08 ms。

## 证据

- `commands-d3d12.json` / `result-d3d12.json` / `gameview-audio-d3d12.png`
- `commands-vfx.json` / `result-vfx.json` / `gameview-vfx-d3d12.png`