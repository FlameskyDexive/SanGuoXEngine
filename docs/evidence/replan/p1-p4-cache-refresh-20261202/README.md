# P1/P4 资产缓存刷新复验

分支：`sub/sanguo-asset-cache-fix`  
后端：D3D12  
场景：`TaoYuanBattle.scene`

首次在全新 worktree 直接启动 Editor 时，`Library/` 不存在，运行时只解析出 Cube、Quad、Sphere，出现 `meshMissing=2976`，并且 GameView 没有 render target。这个结果来自冷缓存初始化，不代表源场景 Mesh 引用为空。

本次先执行 `XEngine.Editor.exe --refresh-assets --project <worktree>`，等待导入结束，再启动同一工程进入 Play，打开 GameView 后采样。复验结果为：

- `MeshRenderer total=3256`
- `idBound=3256`
- `resolved=3256`
- `meshMissing=0`
- `materialMissing=0`
- `meshKinds=245`
- GameView RT/PNG `1280x720`
- D3D12 `drawCalls=170`、`instancedDrawCalls=90`、`triangles=272714`

这关闭了“全新 worktree 未建立 Library 导致 Mesh 大面积未解析”的误判路径。仍需在整合分支按相同刷新顺序重拍四机位，并继续处理 GameView auto-fit 软化、LOD2、光照图方向图/ShadowMask 和 P7 性能门禁。

原始命令、结果和截图见本目录。