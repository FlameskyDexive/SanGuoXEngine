from pathlib import Path

from sanguo_import.camera_fixtures import (
    REQUIRED_FIXTURES,
    fixture_by_name,
    fixture_summary,
    load_fixture_manifest,
    validate_fixture_manifest,
)


def test_taoyuan_fixture_manifest_is_valid():
    manifest = load_fixture_manifest()
    assert validate_fixture_manifest(manifest) == []
    assert [fixture["name"] for fixture in manifest["fixtures"]] == list(REQUIRED_FIXTURES)


def test_authored_frames_preserve_exported_camera_values():
    manifest = load_fixture_manifest()
    close = fixture_by_name(manifest, "close-authored")
    mid = fixture_by_name(manifest, "mid-authored")
    panorama = fixture_by_name(manifest, "panorama-authored")
    assert close["position"] == [38.0, 179.0, 470.0]
    assert close["target"] == [55.0, 176.0, 545.0]
    assert mid["position"] == [95.0, 196.0, 415.0]
    assert panorama["target"] == [110.0, 160.0, 590.0]


def test_open_road_fixture_is_reversible_and_does_not_hide_objects():
    manifest = load_fixture_manifest()
    default = fixture_by_name(manifest, "battle-editor-default")
    open_road = fixture_by_name(manifest, "battle-editor-open-road")
    assert default["occlusionPolicy"]["hideObjects"] == []
    assert open_road["occlusionPolicy"]["hideObjects"] == []
    assert open_road["presentation"]["cameraOffsetRight"] == 17.25
    assert open_road["presentation"]["originOffsetForward"] == 20.0
    assert open_road["presentation"] != default["presentation"]


def test_fixture_summary_exposes_reported_occluders_without_mutating_scene():
    summary = fixture_summary(load_fixture_manifest(), "close-authored")
    assert summary["hiddenObjectCount"] == 0
    assert "Root/StaticObject/Building/b_zx_fangzi03_01 (4)" in summary["reportedOccluders"]
