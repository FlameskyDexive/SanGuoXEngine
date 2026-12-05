import math
from pathlib import Path
import re

import pytest


SHADERS = Path(__file__).resolve().parents[3] / "Assets/Scene/Shaders"
SAMPLING = (SHADERS / "SanguoTerrainAtlasSampling.hlsl").read_text(encoding="utf-8")


def test_zero_index_is_a_missing_secondary_layer():
    # The RGB control PNG is uncompressed UNORM8. Encoded 0 is absent; 16 is tile 0.
    slope, rounding, offset = map(float, re.search(
        r"floor\(encoded \* ([\d.]+) \+ ([\d.]+)\)\) - TerrainInt3\(([\d.]+),", SAMPLING).groups())
    decode = lambda byte: math.floor(byte / 255.0 * slope + rounding) - offset
    assert [decode(value) for value in (0, 16, 32, 255)] == [-1, 0, 1, 15]
    assert "if (layers.y >= 0 && blend.x > 0.0)" in SAMPLING
    assert "if (layers.z >= 0 && blend.y > 0.0)" in SAMPLING


def test_painter_block_scale_respects_tile_padding():
    vec4_rows = re.findall(r"TerrainBlockScale\d = TerrainFloat4\(([^)]+)\);", SAMPLING)
    scales = [float(value) for row in vec4_rows for value in row.split(",")]
    assert scales == [25, 12, 18, 20, 22, 22, 20, 18, 22, 22, 12, 22, 22, 1, 1, 1]
    sizing = {name: float(value) for name, value in re.findall(r"float TerrainBlock(\w+) = ([\d.]+);", SAMPLING)}
    assert sizing["Padding"] * 2048 == 16
    assert sizing["Interior"] * 2048 == 480
    assert sizing["Stride"] * 2048 == 512
    assert sizing["Interior"] + sizing["Padding"] * 2 == sizing["Stride"]

    # Tile 1 has a 12% local repeat. Negative coordinates still wrap inside the padded cell.
    scale = scales[1] * 0.01
    for coordinate, expected in ((2, 0.3140625), (-2, 0.4359375)):
        scaled = coordinate * scale
        uv = sizing["Stride"] + (scaled - math.floor(scaled)) * sizing["Interior"] + sizing["Padding"]
        assert uv == pytest.approx(expected)
        assert 0.25 < uv < 0.5


def test_generated_shader_retains_standard_passes_and_dual_sampling():
    source = (SHADERS / "SanguoTerrainAtlas.shader").read_text(encoding="utf-8")
    assert re.findall(r'^Pass "([^"]+)"', source, re.MULTILINE) == [
        "Standard", "Prepass", "GBuffer", "GiAlbedo", "StandardShadow"]
    assert source.count('#include "SanguoTerrainAtlasSampling"') == 8
    assert "o.terrainLocalXZ = input.vertexPosition.xz;" in source
    assert "input.vInstanceLightmapScaleOffset" in source
    assert "TerrainAtlasSample" not in source.split('Pass "StandardShadow"', 1)[1]
    assert (SHADERS / "SanguoTerrainAtlasSampling.glsl").read_text(encoding="utf-8") == SAMPLING
