
## Valid integration GameView sample

A stable integration-project replay was captured after the asset import window settled. It is a valid same-Play sample with a 1280x720 GameView PNG and `runtime_stats` from that frame window.

- drawCalls 167, instancedDrawCalls 88, staticBatchInstances 620
- CPU frame 18.665 ms, CPU P50 23.984 ms, CPU P95 30.083 ms
- renderCollect 4.269 ms, componentCollect 3.364 ms, skinnedCollect 2.165 ms, skinningUpdate 1.979 ms
- GPU 6.919 ms, present wait 6.434 ms, sustained FPS 35.11
- c17304a's HUD and shove changes are present in the tested integration source. This sample does not pass the 60 FPS gate. The P7 gate remains open.
