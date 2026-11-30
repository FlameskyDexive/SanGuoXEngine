from __future__ import annotations

import json
from pathlib import Path

from Tools.sanguo_import.batch_contract import (
    load_contract,
    summarize_contract,
    summarize_cross_backend,
    validate_contract,
)


def stats(**overrides):
    value = {
        "surfaceWidth": 1920,
        "surfaceHeight": 1080,
        "drawCalls": 172,
        "instancedDrawCalls": 93,
        "staticBatchGroups": 163,
        "staticBatchInstances": 748,
        "dynamicBatchGroups": 8,
        "dynamicBatchInstances": 81,
        "staticCollectionCacheHits": 0,
        "staticCollectionCacheBuilds": 0,
        "dynamicCollectionCacheHits": 197,
        "dynamicCollectionCacheBuilds": 0,
        "staticRegistryFullRebuilds": 1,
        "staticRegistryPartialRebuilds": 0,
        "staticInstanceUploadBytes": 128256,
        "cpuFrameTimeP95Ms": 25.5,
        "gpuFrameTimeMs": 9.0,
        "presentWaitMs": 3.9,
        "sustainedFps": 44.8,
        "backendName": "Direct3D 12",
    }
    value.update(overrides)
    return value


def write_result(path: Path, *, invalid_frame_debug: bool = False) -> None:
    static_after = stats(
        staticRegistryPartialRebuilds=1,
        staticInstanceUploadBytes=131520,
    )
    event_label = "Draw Mesh rock (instanced) [StaticBatch[3] sources=aaa,bbb]"
    if invalid_frame_debug:
        event_label = "Draw Mesh rock (instanced)"
    path.write_text(json.dumps([
        {"tag": "baseline", "text": json.dumps(stats())},
        {"tag": "dynamic-after", "text": json.dumps(stats())},
        {"tag": "static-after", "text": json.dumps(static_after)},
        {
            "tag": "frame-debug-status",
            "text": json.dumps({
                "captureStale": False,
                "events": [{"kind": "DrawInstanced", "label": event_label}],
            }),
        },
        {"tag": "gameview", "text": json.dumps({"path": "frame.png"})},
    ]), encoding="utf-8")


def test_contract_accepts_stable_dynamic_and_partial_static_samples(tmp_path: Path):
    source = tmp_path / "result.json"
    write_result(source)
    contract = load_contract(source)
    assert validate_contract(contract) == []
    report = summarize_contract(source)
    assert report["contractAcceptance"] == "passed"
    assert report["frameDebuggerVerified"] is True
    assert report["screenshots"] == ["frame.png"]


def test_contract_rejects_dynamic_rebuild(tmp_path: Path):
    source = tmp_path / "result.json"
    write_result(source)
    payload = json.loads(source.read_text(encoding="utf-8"))
    payload[1]["text"] = json.dumps(stats(staticRegistryPartialRebuilds=1))
    source.write_text(json.dumps(payload), encoding="utf-8")
    errors = validate_contract(load_contract(source))
    assert any("dynamic-after" in error and "partial" in error.lower() for error in errors)


def test_contract_rejects_missing_source_ids(tmp_path: Path):
    source = tmp_path / "result.json"
    write_result(source, invalid_frame_debug=True)
    report = summarize_contract(source)
    assert report["contractAcceptance"] == "failed"
    assert any("source renderer IDs" in error for error in report["errors"])


def test_cross_backend_requires_matching_surface_and_source_ids(tmp_path: Path):
    d3d = tmp_path / "result-d3d12.json"
    vulkan = tmp_path / "result-vulkan.json"
    write_result(d3d)
    write_result(vulkan)
    payload = json.loads(vulkan.read_text(encoding="utf-8"))
    for item in payload[:2]:
        item["text"] = json.dumps(stats(backendName="Vulkan"))
    payload[2]["text"] = json.dumps(stats(
        backendName="Vulkan", staticRegistryPartialRebuilds=1,
        staticInstanceUploadBytes=131520,
    ))
    vulkan.write_text(json.dumps(payload), encoding="utf-8")

    report = summarize_cross_backend([d3d, vulkan])
    assert report["crossBackendAcceptance"] == "passed"
    assert report["backends"]["result-d3d12"]["baseline"] == "Direct3D 12"
    assert report["backends"]["result-vulkan"]["baseline"] == "Vulkan"


def test_cross_backend_rejects_surface_mismatch(tmp_path: Path):
    d3d = tmp_path / "result-d3d12.json"
    vulkan = tmp_path / "result-vulkan.json"
    write_result(d3d)
    write_result(vulkan)
    payload = json.loads(vulkan.read_text(encoding="utf-8"))
    for item in payload[:2]:
        item["text"] = json.dumps(stats(
            backendName="Vulkan", surfaceWidth=1280, surfaceHeight=720
        ))
    payload[2]["text"] = json.dumps(stats(
        backendName="Vulkan", surfaceWidth=1280, surfaceHeight=720,
        staticRegistryPartialRebuilds=1, staticInstanceUploadBytes=131520,
    ))
    vulkan.write_text(json.dumps(payload), encoding="utf-8")

    report = summarize_cross_backend([d3d, vulkan])
    assert report["crossBackendAcceptance"] == "failed"
    assert any("surface dimensions differ" in error for error in report["errors"])
