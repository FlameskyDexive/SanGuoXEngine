# P8 audio feedback acceptance

- D3D12 current Editor Play, TaoYuanBattle, GameView PNG 1280×720.
- `runtime_eval` found `SanguoAudioDirector`, `BattleLoopStarted=true`, and after explicit probe calls returned `hit=144 skill=2`. The hit count includes ongoing battle hits during the 45 second settle window. The skill count includes the two probe calls.
- `runtime_stats` was captured in the same Play. This audio node does not close the editor FPS gate. The sample remains CPU/render-collect bound.
- The cue implementation is an editor-demo PCM bridge while Wwise bank conversion remains a later P8 asset task.
