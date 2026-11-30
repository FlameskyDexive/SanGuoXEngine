#!/usr/bin/env python3
"""Validate the runtime contract for static and dynamic batching evidence.

``batch_evidence.py`` validates that a runtime result contains numeric counters.
This module adds the behavioural checks needed before claiming Unity-style
runtime batching: the dynamic probe must leave the static registry unchanged,
the static probe must cause only a partial rebuild, and the Frame Debugger must
identify the source renderers used by an instanced static draw.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any

try:
    from .batch_evidence import _decode, _key, _mapping, validate_sample
except ImportError:  # direct ``py Tools/sanguo_import/batch_contract.py`` invocation
    from batch_evidence import _decode, _key, _mapping, validate_sample


STABLE_FIELDS = (
    "drawCalls",
    "instancedDrawCalls",
    "staticBatchGroups",
    "staticBatchInstances",
    "dynamicBatchGroups",
    "dynamicBatchInstances",
)

COUNTER_FIELDS = STABLE_FIELDS + (
    "staticCollectionCacheHits",
    "staticCollectionCacheBuilds",
    "dynamicCollectionCacheHits",
    "dynamicCollectionCacheBuilds",
)


def _number(sample: dict[str, Any], field: str) -> float | None:
    value = sample.get(_key(field))
    if isinstance(value, bool):
        return float(value)
    if isinstance(value, (int, float)):
        return float(value)
    return None


def _runtime_entries(path: Path) -> list[tuple[str, Any]]:
    raw = json.loads(path.read_text(encoding="utf-8"))
    entries = raw if isinstance(raw, list) else [raw]
    result: list[tuple[str, Any]] = []
    for entry in entries:
        if not isinstance(entry, dict):
            continue
        result.append((str(entry.get("tag", "")).lower(), _decode(entry.get("text"))))
    return result


def _stats_from_payload(payload: Any) -> dict[str, Any] | None:
    mapping = _mapping(payload)
    if mapping is None or "drawcalls" not in mapping or "surfacewidth" not in mapping:
        return None
    return mapping


def _source_ids(event: dict[str, Any]) -> list[str]:
    """Read source renderer IDs from structured fields or the legacy label."""

    event = _mapping(event) or {}
    for field in ("sourceIds", "sourceRendererIds", "sources"):
        value = event.get(_key(field))
        if isinstance(value, list):
            return [str(item).strip() for item in value if str(item).strip()]
        if isinstance(value, str):
            return [item.strip() for item in value.split(",") if item.strip()]
    label = str(event.get("label", ""))
    if "sources=" not in label:
        return []
    return [item.strip() for item in label.split("sources=", 1)[1].split("]", 1)[0].split(",") if item.strip()]


def load_contract(path: Path) -> dict[str, Any]:
    """Load tagged samples and Frame Debugger events from one mcp_live result."""

    samples: dict[str, dict[str, Any]] = {}
    frame_debug: list[dict[str, Any]] = []
    screenshots: list[str] = []
    for tag, payload in _runtime_entries(path):
        stats = _stats_from_payload(payload)
        if stats is not None:
            samples[tag] = stats
        mapping = _mapping(payload)
        if mapping is not None and isinstance(mapping.get("events"), list):
            frame_debug.append(mapping)
        if mapping is not None and isinstance(mapping.get("path"), str):
            if "screenshot" in tag or "gameview" in tag:
                screenshots.append(mapping["path"])
    return {"samples": samples, "frameDebug": frame_debug, "screenshots": screenshots}


def _compare_fields(
    errors: list[str],
    left_name: str,
    left: dict[str, Any],
    right_name: str,
    right: dict[str, Any],
) -> None:
    for field in STABLE_FIELDS:
        left_value = _number(left, field)
        right_value = _number(right, field)
        if left_value is None or right_value is None:
            continue
        if left_value != right_value:
            errors.append(
                f"{left_name}/{right_name}: {field} changed "
                f"from {left_value:g} to {right_value:g}"
            )


def validate_contract(contract: dict[str, Any], require_frame_debug: bool = True) -> list[str]:
    """Return contract violations. An empty list means the batch contract passed."""

    errors: list[str] = []
    samples = contract.get("samples", {})
    if not isinstance(samples, dict) or not samples:
        return ["no tagged runtime_stats samples found"]
    required_tags = ("baseline", "dynamic-after", "static-after")
    missing_tags = [tag for tag in required_tags if tag not in samples]
    if missing_tags:
        errors.append("missing required runtime sample tags: " + ", ".join(missing_tags))

    for tag, sample in samples.items():
        errors.extend(validate_sample(sample, tag))
        static_groups = _number(sample, "staticBatchGroups")
        static_instances = _number(sample, "staticBatchInstances")
        dynamic_groups = _number(sample, "dynamicBatchGroups")
        dynamic_instances = _number(sample, "dynamicBatchInstances")
        if static_groups is not None and static_instances is not None and static_instances < static_groups:
            errors.append(f"{tag}: staticBatchInstances is below staticBatchGroups")
        if dynamic_groups is not None and dynamic_instances is not None and dynamic_instances < dynamic_groups:
            errors.append(f"{tag}: dynamicBatchInstances is below dynamicBatchGroups")

    baseline = samples.get("baseline")
    dynamic_after = samples.get("dynamic-after")
    static_after = samples.get("static-after")
    if baseline is not None and dynamic_after is not None:
        _compare_fields(errors, "baseline", baseline, "dynamic-after", dynamic_after)
        for field in ("staticRegistryFullRebuilds", "staticRegistryPartialRebuilds"):
            before = _number(baseline, field)
            after = _number(dynamic_after, field)
            if before is not None and after is not None and before != after:
                errors.append(f"dynamic-after: {field} changed during dynamic move")

    if baseline is not None and static_after is not None:
        _compare_fields(errors, "baseline", baseline, "static-after", static_after)
        before_full = _number(baseline, "staticRegistryFullRebuilds")
        after_full = _number(static_after, "staticRegistryFullRebuilds")
        before_partial = _number(baseline, "staticRegistryPartialRebuilds")
        after_partial = _number(static_after, "staticRegistryPartialRebuilds")
        if before_full is not None and after_full is not None and before_full != after_full:
            errors.append("static-after: staticRegistryFullRebuilds changed during local invalidation")
        if before_partial is not None and after_partial is not None and after_partial <= before_partial:
            errors.append("static-after: staticRegistryPartialRebuilds did not increase")

    frame_debug = contract.get("frameDebug", [])
    valid_frame_debug = False
    tracked_events = 0
    instanced_static_events = 0
    if isinstance(frame_debug, list):
        for capture in frame_debug:
            if capture.get("capturestale") is True:
                errors.append("frame debugger capture is stale")
            events = capture.get("events")
            if not isinstance(events, list):
                continue
            for event in events:
                if not isinstance(event, dict):
                    continue
                label = str(event.get("label", ""))
                if "DrawInstanced" in str(event.get("kind", "")) and "StaticBatch[" in label:
                    instanced_static_events += 1
                    ids = _source_ids(event)
                    if ids:
                        tracked_events += 1
                    else:
                        errors.append("frame debugger StaticBatch event has no source renderer IDs")
                    valid_frame_debug = bool(ids)
    if require_frame_debug and not valid_frame_debug:
        errors.append("frame debugger has no DrawInstanced StaticBatch event with source renderer IDs")

    return errors


def _backend_names(contract: dict[str, Any]) -> dict[str, str]:
    names: dict[str, str] = {}
    for tag, sample in contract.get("samples", {}).items():
        value = sample.get(_key("backendName"))
        if isinstance(value, str) and value.strip():
            names[tag] = value.strip()
    return names


def _source_id_set(contract: dict[str, Any]) -> set[str]:
    result: set[str] = set()
    for capture in contract.get("frameDebug", []):
        for event in capture.get("events", []):
            if not isinstance(event, dict):
                continue
            if "StaticBatch[" not in str(event.get("label", "")):
                continue
            result.update(_source_ids(event))
    return result


def validate_cross_backend(contracts: dict[str, dict[str, Any]]) -> list[str]:
    """Validate that D3D12/Vulkan reports expose the same contract semantics."""

    errors: list[str] = []
    if len(contracts) < 2:
        return ["cross-backend validation needs at least two reports"]
    backend_by_report: dict[str, str] = {}
    for name, contract in contracts.items():
        names = _backend_names(contract)
        if not names:
            errors.append(f"{name}: runtime_stats has no backendName")
            continue
        unique = sorted(set(names.values()))
        if len(unique) != 1:
            errors.append(f"{name}: runtime_stats mixes backends: {', '.join(unique)}")
        backend_by_report[name] = unique[0]
        errors.extend(f"{name}: {item}" for item in validate_contract(contract))
    if len(set(backend_by_report.values())) < 2:
        errors.append("cross-backend reports do not contain two distinct backendName values")

    baseline_sizes: dict[str, tuple[int, int]] = {}
    for name, contract in contracts.items():
        sample = contract.get("samples", {}).get("baseline")
        if not isinstance(sample, dict):
            errors.append(f"{name}: missing baseline sample for cross-backend comparison")
            continue
        width = _number(sample, "surfaceWidth")
        height = _number(sample, "surfaceHeight")
        if width is None or height is None:
            errors.append(f"{name}: baseline has no surface dimensions")
            continue
        baseline_sizes[name] = (int(width), int(height))
    if baseline_sizes and len(set(baseline_sizes.values())) != 1:
        errors.append("cross-backend baseline surface dimensions differ")

    tags = set.intersection(*(set(contract.get("samples", {})) for contract in contracts.values()))
    for tag in sorted(tags):
        for name, contract in contracts.items():
            sample = contract["samples"][tag]
            missing = [field for field in COUNTER_FIELDS if _key(field) not in sample]
            if missing:
                errors.append(f"{name}/{tag}: missing counters: {', '.join(missing)}")
    source_sets = {name: _source_id_set(contract) for name, contract in contracts.items()}
    populated = [ids for ids in source_sets.values() if ids]
    if len(populated) >= 2 and any(ids != populated[0] for ids in populated[1:]):
        errors.append("cross-backend StaticBatch source renderer ID sets differ")
    elif len(populated) < 2:
        errors.append("cross-backend reports do not both contain StaticBatch source renderer IDs")
    return errors


def summarize_contract(path: Path, require_frame_debug: bool = True) -> dict[str, Any]:
    contract = load_contract(path)
    errors = validate_contract(contract, require_frame_debug=require_frame_debug)
    samples = contract["samples"]
    return {
        "schemaVersion": 1,
        "source": str(path),
        "sampleTags": sorted(samples),
        "sampleCount": len(samples),
        "screenshots": contract["screenshots"],
        "frameDebuggerVerified": not any("frame debugger" in error for error in errors),
        "contractAcceptance": "passed" if not errors else "failed",
        "errors": errors,
    }


def summarize_cross_backend(paths: list[Path]) -> dict[str, Any]:
    contracts = {path.stem: load_contract(path) for path in paths}
    errors = validate_cross_backend(contracts)
    return {
        "schemaVersion": 2,
        "reports": [str(path) for path in paths],
        "backends": {name: _backend_names(contract) for name, contract in contracts.items()},
        "sourceRendererIds": {name: sorted(_source_id_set(contract)) for name, contract in contracts.items()},
        "crossBackendAcceptance": "passed" if not errors else "failed",
        "errors": errors,
    }


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path, nargs="+", help="mcp_live result JSON")
    parser.add_argument("--out", type=Path, help="write the contract report")
    parser.add_argument("--allow-missing-frame-debug", action="store_true")
    args = parser.parse_args(argv)
    try:
        if len(args.input) > 1:
            report = summarize_cross_backend(args.input)
        else:
            report = summarize_contract(args.input[0], require_frame_debug=not args.allow_missing_frame_debug)
    except (OSError, json.JSONDecodeError, TypeError) as error:
        print(f"batch contract error: {error}", file=sys.stderr)
        return 2
    encoded = json.dumps(report, ensure_ascii=False, indent=2) + "\n"
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(encoded, encoding="utf-8")
    else:
        print(encoded, end="")
    return 0 if report["contractAcceptance"] == "passed" else 1


if __name__ == "__main__":
    raise SystemExit(main())
