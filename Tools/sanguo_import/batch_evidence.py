#!/usr/bin/env python3
"""Validate and summarize XEngine runtime_stats batch evidence."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path
from typing import Any

SCHEMA_VERSION = 1
REQUIRED_FIELDS = (
    "surfaceWidth", "surfaceHeight", "drawCalls", "instancedDrawCalls",
    "staticBatchGroups", "staticBatchInstances", "dynamicBatchGroups",
    "dynamicBatchInstances", "staticCollectionCacheHits",
    "staticCollectionCacheBuilds", "dynamicCollectionCacheHits",
    "dynamicCollectionCacheBuilds", "cpuFrameTimeP95Ms",
    "gpuFrameTimeMs", "presentWaitMs", "sustainedFps",
)


def _key(value: str) -> str:
    return re.sub(r"[^a-z0-9]", "", value.lower())


def _mapping(value: Any) -> dict[str, Any] | None:
    if isinstance(value, dict):
        return {_key(str(key)): item for key, item in value.items()}
    return None


def _decode(value: Any) -> Any:
    if isinstance(value, str):
        stripped = value.strip()
        if stripped.startswith("{") or stripped.startswith("["):
            try:
                return _decode(json.loads(stripped))
            except json.JSONDecodeError:
                return value
        return value
    if isinstance(value, dict):
        if "result" in value:
            return _decode(value["result"])
        return value
    if isinstance(value, list):
        return [_decode(item) for item in value]
    return value


def _stats_from_entry(entry: Any) -> dict[str, Any] | None:
    decoded = _decode(entry.get("text") if isinstance(entry, dict) else entry)
    mapping = _mapping(decoded)
    if not mapping or "drawcalls" not in mapping or "surfacewidth" not in mapping:
        return None
    return mapping


def load_stats(path: Path) -> tuple[list[dict[str, Any]], list[str]]:
    raw = json.loads(path.read_text(encoding="utf-8"))
    entries = raw if isinstance(raw, list) else [raw]
    samples: list[dict[str, Any]] = []
    screenshots: list[str] = []
    for entry in entries:
        if isinstance(entry, dict):
            tag = str(entry.get("tag", ""))
            decoded = _decode(entry.get("text"))
            payload = _mapping(decoded)
            if "screenshot" in tag.lower() and payload and isinstance(payload.get("path"), str):
                screenshots.append(payload["path"])
        sample = _stats_from_entry(entry)
        if sample is not None:
            samples.append(sample)
    return samples, screenshots


def _number(sample: dict[str, Any], field: str) -> float | None:
    value = sample.get(_key(field))
    if isinstance(value, bool):
        return float(value)
    if isinstance(value, (int, float)):
        return float(value)
    return None


def validate_sample(sample: dict[str, Any], index: int) -> list[str]:
    sample = _mapping(sample) or {}
    errors: list[str] = []
    for field in REQUIRED_FIELDS:
        if _key(field) not in sample:
            errors.append(f"sample {index}: missing {field}")
            continue
        value = _number(sample, field)
        if value is None:
            errors.append(f"sample {index}: {field} is not numeric")
        elif field != "sustainedFps" and value < 0:
            errors.append(f"sample {index}: {field} is negative")
    width = _number(sample, "surfaceWidth")
    height = _number(sample, "surfaceHeight")
    if width == 0 or height == 0:
        errors.append(f"sample {index}: surface size must be non-zero")
    return errors


def summarize(path: Path) -> dict[str, Any]:
    samples, screenshots = load_stats(path)
    errors: list[str] = []
    normalized: list[dict[str, Any]] = []
    for index, sample in enumerate(samples):
        errors.extend(validate_sample(sample, index))
        normalized.append({field: sample.get(_key(field)) for field in REQUIRED_FIELDS})
    report: dict[str, Any] = {
        "schemaVersion": SCHEMA_VERSION,
        "source": str(path),
        "sampleCount": len(normalized),
        "samples": normalized,
        "screenshots": screenshots,
        "visualAcceptance": "unverified",
        "errors": errors,
    }
    if normalized:
        report["latest"] = normalized[-1]
    return report


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("input", type=Path, help="mcp_live result JSON")
    parser.add_argument("--out", type=Path, help="write the normalized report")
    args = parser.parse_args(argv)
    try:
        report = summarize(args.input)
    except (OSError, json.JSONDecodeError, TypeError) as error:
        print(f"batch evidence error: {error}", file=sys.stderr)
        return 2
    encoded = json.dumps(report, ensure_ascii=False, indent=2) + "\n"
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(encoded, encoding="utf-8")
    else:
        print(encoded, end="")
    return 0 if report["sampleCount"] > 0 and not report["errors"] else 1


if __name__ == "__main__":
    raise SystemExit(main())

