# -*- coding: utf-8 -*-
"""Static checks for hero material texture references used by the editor-first port."""

import json
import re
from pathlib import Path


ROOT = Path(__file__).resolve().parents[3]
HERO_MATERIALS = ROOT / "Assets" / "Heroes" / "Materials"
HERO_TEXTURES = ROOT / "Assets" / "Heroes" / "Textures"


def _texture_guids() -> set[str]:
    return {
        json.loads(meta.read_text(encoding="utf-8"))["guid"]
        for meta in HERO_TEXTURES.glob("*.png.meta")
    }


def _material_texture_guids(material: Path) -> list[str]:
    # Echo source files intentionally allow a trailing comma, so use the
    # texture-entry block instead of Python's strict JSON decoder.
    text = material.read_text(encoding="utf-8")
    texture_block = text.split('"_textures":', 1)[1].split('"_textures3D":', 1)[0]
    return re.findall(r'"AssetID"\s*:\s*"([0-9a-f-]{36})"', texture_block)


def test_all_hero_material_texture_references_have_source_assets():
    texture_guids = _texture_guids()
    missing: list[str] = []
    for material in sorted(HERO_MATERIALS.glob("Hero_*.mat")):
        for guid in _material_texture_guids(material):
            if guid and guid not in texture_guids:
                missing.append(f"{material.name}: {guid}")
    assert not missing, "missing hero texture source assets\n" + "\n".join(missing)

