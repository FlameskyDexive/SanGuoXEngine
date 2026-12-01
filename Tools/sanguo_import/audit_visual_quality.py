# -*- coding: utf-8 -*-
"""Read-only audit for Sanguo image sharpness and rock mesh identity."""
from __future__ import annotations

import argparse
import json
import re
from collections import Counter
from pathlib import Path

try:
    from PIL import Image
except ImportError:  # pragma: no cover
    Image = None

OLD_ROCK_MESH = "7bad6c9b-6a32-5878-2b9d-5e750a77e3b3"
ROCK_MESH = "3a1f01c3-403d-7e32-1eb2-8dc8c9a9f2c0"
ROCK_LOD1_MESH = "3749926b-1975-3d5d-b05b-9ed9491b5713"
IMAGE_EXTENSIONS = {".png", ".jpg", ".jpeg", ".tga", ".exr", ".hdr"}


def read_json(path: Path) -> dict:
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {}


def raw_asset_id(text: str, field: str) -> str | None:
    match = re.search(rf'"{re.escape(field)}".*?"AssetID"\s*:\s*"([^"]+)"', text, re.S)
    return match.group(1) if match else None


def raw_float(text: str, field: str) -> float | None:
    match = re.search(rf'"key"\s*:\s*"{re.escape(field)}".*?"value"\s*:\s*([-+0-9.Ee]+)F?', text, re.S)
    return float(match.group(1)) if match else None


def image_record(path: Path, root: Path) -> dict:
    record = {"path": path.relative_to(root).as_posix()}
    if Image is None:
        record["error"] = "Pillow is not installed"
        return record
    try:
        with Image.open(path) as image:
            record["size"] = list(image.size)
            record["mode"] = image.mode
            alpha = image.convert("RGBA").getchannel("A")
            record["alphaMin"], record["alphaMax"] = alpha.getextrema()
            record["alphaNotOpaque"] = sum(1 for value in alpha.getdata() if value != 255)
    except Exception as exc:
        record["error"] = f"{type(exc).__name__}: {exc}"
        return record
    meta = read_json(path.with_name(path.name + ".meta"))
    settings = meta.get("settings", {}) if isinstance(meta, dict) else {}
    record.update({
        "guid": meta.get("guid"),
        "generateMipmaps": settings.get("generateMipmaps"),
        "minFilter": settings.get("minFilter"),
        "magFilter": settings.get("magFilter"),
        "maxTextureSize": settings.get("maxTextureSize"),
        "textureType": settings.get("textureType"),
    })
    return record


def collect_images(path: Path, root: Path) -> list[dict]:
    return [image_record(file, root) for file in sorted(path.rglob("*"))
            if file.is_file() and file.suffix.lower() in IMAGE_EXTENSIONS]


def dimension_counts(rows: list[dict]) -> dict[str, int]:
    return {f"{width}x{height}": count for (width, height), count in
            Counter(tuple(row["size"]) for row in rows if "size" in row).items()}


def audit(root: Path) -> dict:
    hero = collect_images(root / "Assets/Heroes/Textures", root)
    scene = collect_images(root / "Assets/Scene/Textures", root)
    scene_text = "\n".join(path.read_text(encoding="utf-8", errors="ignore")
                             for path in (root / "Assets/Scenes").glob("*.scene"))
    rock = [row for row in scene if "t_shanshi04_01" in row["path"]]
    material_path = root / "Assets/Scene/Materials/GameLevels/Raw/Materials/t_shanshi04_01.mat"
    material_text = material_path.read_text(encoding="utf-8", errors="ignore") if material_path.is_file() else ""
    material = read_json(material_path)
    properties = material.get("_properties", {})
    floats = properties.get("_floats", {}).get("entries", [])
    textures = properties.get("_textures", {}).get("entries", [])
    return {
        "readOnly": True,
        "pillowAvailable": Image is not None,
        "heroes": {"count": len(hero), "dimensions": dimension_counts(hero)},
        "scene": {"count": len(scene), "dimensions": dimension_counts(scene)},
        "rockTextures": rock,
        "rockMaterial": {
            "shaderAssetId": material.get("_shader", {}).get("AssetID") or raw_asset_id(material_text, "_shader"),
            "cull": next((entry.get("value") for entry in floats if entry.get("key") == "_Cull"), None) or raw_float(material_text, "_Cull"),
            "textureAssetIds": {entry.get("key"): entry.get("value", {}).get("AssetID") for entry in textures},
        },
        "rockMeshReferences": {
            "legacyGuidCount": scene_text.count(OLD_ROCK_MESH),
            "mainGuidCount": scene_text.count(ROCK_MESH),
            "lod1GuidCount": scene_text.count(ROCK_LOD1_MESH),
        },
        "knownLiveEvidence": {
            "d3d12GameViewHd": "docs/evidence/replan/e8-gameview-hd-20261130/result-d3d12-v2.json",
            "gameViewDisplayChain": "docs/evidence/replan/e10c-gameview-diagnostics-20261201/auto-fit.json",
            "gameViewNative1x": "docs/evidence/replan/e10c-gameview-diagnostics-20261201/native-1x.json",
            "renderScaleAb": "docs/evidence/replan/e4-editor-native-resolution-20261129/runtime-result.json",
            "rockMeshAudit": "docs/evidence/replan/p1-mesh-subasset-20261130/README.md",
        },
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    rendered = json.dumps(audit(args.project.resolve()), ensure_ascii=False, indent=2) + "\n"
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(rendered, encoding="utf-8", newline="\n")
    else:
        print(rendered, end="")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
