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
                    valid_frame_debug = "sources=" in label and len(label.split("sources=", 1)[1]) > 0
    if require_frame_debug and not valid_frame_debug:
        errors.append("frame debugger has no DrawInstanced StaticBatch event with source renderer IDs")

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


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path, help="mcp_live result JSON")
    parser.add_argument("--out", type=Path, help="write the contract report")
    parser.add_argument("--allow-missing-frame-debug", action="store_true")
    args = parser.parse_args(argv)
    try:
        report = summarize_contract(args.input, require_frame_debug=not args.allow_missing_frame_debug)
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
