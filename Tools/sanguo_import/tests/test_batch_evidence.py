from __future__ import annotations

import json
from pathlib import Path

from Tools.sanguo_import.batch_evidence import load_stats, summarize, validate_sample


def stats(**overrides):
    value = {
        "surfaceWidth": 1920, "surfaceHeight": 1080, "drawCalls": 188,
        "instancedDrawCalls": 103, "staticBatchGroups": 179,
        "staticBatchInstances": 814, "dynamicBatchGroups": 8,
        "dynamicBatchInstances": 88, "staticCollectionCacheHits": 0,
        "staticCollectionCacheBuilds": 0, "dynamicCollectionCacheHits": 90,
        "dynamicCollectionCacheBuilds": 114, "cpuFrameTimeP95Ms": 31.67,
        "gpuFrameTimeMs": 6.31, "presentWaitMs": 6.82, "sustainedFps": 36.8,
    }
    value.update(overrides)
    return value


def write_result(path: Path, payload: object) -> None:
    path.write_text(json.dumps(payload), encoding="utf-8")


def test_loads_mcp_result_and_unwraps_result_string(tmp_path: Path):
    source = tmp_path / "result.json"
    write_result(source, [
        {"tag": "screenshot", "text": json.dumps({"path": "frame.png"})},
        {"tag": "stats", "text": json.dumps({
            "succeeded": True, "result": json.dumps(stats())
        })},
    ])
    samples, screenshots = load_stats(source)
    assert len(samples) == 1
    assert screenshots == ["frame.png"]
    assert samples[0]["staticbatchgroups"] == 179


def test_summary_preserves_batch_and_surface_fields(tmp_path: Path):
    source = tmp_path / "result.json"
    write_result(source, [{"tag": "stats", "text": json.dumps(stats())}])
    report = summarize(source)
    assert report["schemaVersion"] == 1
    assert report["sampleCount"] == 1
    assert report["latest"]["surfaceWidth"] == 1920
    assert report["latest"]["staticBatchInstances"] == 814
    assert report["latest"]["dynamicCollectionCacheBuilds"] == 114
    assert report["visualAcceptance"] == "unverified"
    assert report["errors"] == []


def test_missing_required_counter_is_reported():
    errors = validate_sample({"surfaceWidth": 1920, "surfaceHeight": 1080}, 0)
    assert "sample 0: missing drawCalls" in errors
    assert any("missing staticBatchGroups" in item for item in errors)


def test_negative_counter_is_reported():
    errors = validate_sample(stats(drawCalls=-1), 0)
    assert "sample 0: drawCalls is negative" in errors

