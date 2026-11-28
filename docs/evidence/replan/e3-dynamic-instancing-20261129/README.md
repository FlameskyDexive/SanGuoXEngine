# E3 dynamic invalidation and GPU instancing

- Runtime: D3D12 editor Play with `SANGUO_BATCH_PROBE=1`, same bridge camera and GameView.
- Before mutation: `staticBatchGroups=179`, `staticBatchInstances=814`, `dynamicBatchGroups=8`, `dynamicBatchInstances=88`, `instancedDrawCalls=103`.
- Dynamic mutation: `BatchProbe.Dynamic.0` moved by 3 m. The next frame kept `staticBatchGroups=179` and `staticBatchInstances=814`, while the dynamic visible count changed to 87. The dynamic group stayed at 8 groups.
- Static mutation: `BatchProbe.Static.0` moved by 3 m. The runtime returned `structure=7011->7012`, proving the scene registry invalidated once. The next frame rebuilt the visible static set and reported `staticBatchGroups=111`, `staticBatchInstances=557` with the moved object outside the current view. Dynamic groups remained 8.
- The after-invalidation screenshot is a live editor frame. The probe geometry is partly behind the scene rock, so the counters and explicit object/structure queries are the authoritative acceptance evidence.
- Tests before this capture: C# `51/51`, Python `108/108`.
- This node validates per-group invalidation and instanced draw accounting. E7 CPU and visual gates remain open.
