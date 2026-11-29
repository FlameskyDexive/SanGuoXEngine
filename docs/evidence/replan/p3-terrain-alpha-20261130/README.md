# P3 Terrain alpha-clip root cause

## Static evidence

`Standard.shader` defaults `_AlphaClip=1.0`. Unity scene and terrain materials leave clipping disabled on opaque surfaces. The scene importer previously emitted no `_AlphaClip` property for ordinary terrain materials, so the XEngine default clipped their diffuse alpha.

The imported terrain diffuse `Tex_HuangJin_ZhuoXian_Terrain_D.png` is RGBA 2048x2048. Its alpha channel has 75.93% of pixels below 0.5 and 99.71% below 250/255. With the old default, most terrain fragments were discarded, matching the black block-shaped holes in the GameView capture.

The fix is in commit `f8a7109`. Non-alpha scene materials now write `_AlphaClip=0.0`. The two generated terrain materials were updated to the same value.

A delayed runtime resource audit opened `TaoYuanBattle.scene`, waited 60 seconds, and found the three terrain renderers but no resident material resource in the isolated editor process. This is recorded in `runtime-material-audit-delayed.json` and remains an import/cache verification gap, not a visual pass.

## Tests

- `py -3 -m pytest Tools -q` -> 121 passed.

## Live verification status

The isolated D3D12 editor process entered Play mode but did not expose a visible `GameViewPanel.ActiveInstance`. `runtime_stats` returned zero render draws and `runtime_screenshot` returned `No active GameView panel or render target`. No screenshot is claimed as acceptance. Re-run `commands-full.json` from a visible GameView after cherry-picking the fix.
