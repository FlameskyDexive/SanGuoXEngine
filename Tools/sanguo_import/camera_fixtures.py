"""Validation and selection helpers for the 桃园 editor camera fixtures.

The fixture file is deliberately data-only. It records authored Unity frames and
reversible editor presentation offsets. A fixture may report occluders, but it may
never hide scene objects, which keeps camera alignment separate from scene edits.
"""
from __future__ import annotations

import json
import math
from pathlib import Path
from typing import Any

FIXTURE_PATH = Path(__file__).resolve().parents[1] / "xengine_live" / "fixtures" / "taoyuan-camera-fixtures.json"
REQUIRED_FIXTURES = (
    "close-authored",
    "mid-authored",
    "panorama-authored",
    "battle-editor-default",
    "battle-editor-open-road",
)


def load_fixture_manifest(path: Path | str = FIXTURE_PATH) -> dict[str, Any]:
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def fixture_by_name(manifest: dict[str, Any], name: str) -> dict[str, Any]:
    for fixture in manifest.get("fixtures", []):
        if fixture.get("name") == name:
            return fixture
    raise KeyError(name)


def validate_fixture_manifest(manifest: dict[str, Any]) -> list[str]:
    errors: list[str] = []
    fixtures = manifest.get("fixtures")
    if not isinstance(fixtures, list):
        return ["fixtures must be an array"]
    names = [fixture.get("name") for fixture in fixtures]
    for required in REQUIRED_FIXTURES:
        if required not in names:
            errors.append(f"missing fixture {required}")
    if len(names) != len(set(names)):
        errors.append("fixture names must be unique")
    for fixture in fixtures:
        name = fixture.get("name", "<unnamed>")
        position = fixture.get("position", [])
        target = fixture.get("target", [])
        rotation = fixture.get("rotation", [])
        resolution = fixture.get("resolution", [])
        if len(position) != 3 or len(target) != 3:
            errors.append(f"{name}: position and target must have 3 components")
        if len(rotation) != 4:
            errors.append(f"{name}: rotation must have 4 components")
        elif not math.isclose(sum(float(value) ** 2 for value in rotation), 1.0, abs_tol=2e-4):
            errors.append(f"{name}: rotation is not normalized")
        if len(position) == 3 and len(target) == 3 and position == target:
            errors.append(f"{name}: camera target must differ from position")
        if len(resolution) != 2 or any(int(value) <= 0 for value in resolution):
            errors.append(f"{name}: resolution must be positive width and height")
        fov = float(fixture.get("fov", 0))
        if not 1.0 < fov < 179.0:
            errors.append(f"{name}: fov out of range")
        policy = fixture.get("occlusionPolicy", {})
        hidden = policy.get("hideObjects", []) if isinstance(policy, dict) else []
        if hidden:
            errors.append(f"{name}: hideObjects must remain empty")
        presentation = fixture.get("presentation", {})
        for key in ("cameraOffsetRight", "cameraOffsetForward", "originOffsetRight", "originOffsetForward", "originOffsetUp", "depthScale"):
            if key not in presentation:
                errors.append(f"{name}: missing presentation.{key}")
        if float(presentation.get("depthScale", 0)) <= 0:
            errors.append(f"{name}: depthScale must be positive")
    return errors


def fixture_summary(manifest: dict[str, Any], name: str) -> dict[str, Any]:
    fixture = fixture_by_name(manifest, name)
    return {
        "name": fixture["name"],
        "position": fixture["position"],
        "target": fixture["target"],
        "fov": fixture["fov"],
        "resolution": fixture["resolution"],
        "presentation": fixture["presentation"],
        "reportedOccluders": fixture["occlusionPolicy"]["reportObjects"],
        "hiddenObjectCount": len(fixture["occlusionPolicy"]["hideObjects"]),
    }
