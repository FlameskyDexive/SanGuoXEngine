"""Read Wwise SoundbanksInfo.xml into an auditable event/media report.

The converter deliberately keeps decoding and Vorbis encoding as optional adapters. This module
runs in the repository test suite without Wwise or ffmpeg and never becomes a runtime dependency.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import xml.etree.ElementTree as ET

FNV_OFFSET_BASIS_32 = 0x811C9DC5
FNV_PRIME_32 = 0x01000193


def fnv1_32(value: str) -> int:
    """Return the 32-bit FNV-1 hash used by the port's event table."""
    result = FNV_OFFSET_BASIS_32
    for byte in value.encode("utf-8"):
        result = (result * FNV_PRIME_32) & 0xFFFFFFFF
        result ^= byte
    return result


def _text(node: ET.Element, name: str) -> str:
    child = node.find(name)
    return (child.text or "").strip() if child is not None else ""


def read_soundbanks_info(path: Path) -> dict:
    root = ET.parse(path).getroot()
    events: list[dict] = []
    for bank in root.findall("./SoundBanks/SoundBank"):
        bank_name = _text(bank, "ShortName") or bank.get("Id", "")
        language = bank.get("Language", "")
        for included in bank.findall("./IncludedEvents"):
            for event in included.findall("./Event"):
                name = event.get("Name", "")
                events.append({
                    "name": name,
                    "id": int(event.get("Id", "0")),
                    "hash": fnv1_32(name),
                    "bank": bank_name,
                    "language": language,
                    "durationMin": float(event.get("DurationMin", "0") or 0),
                    "durationMax": float(event.get("DurationMax", "0") or 0),
                    "durationType": event.get("DurationType", ""),
                })
    events.sort(key=lambda item: (item["name"], item["bank"], item["language"]))
    return {
        "platform": root.get("Platform", ""),
        "schemaVersion": root.get("SchemaVersion", ""),
        "soundbankVersion": root.get("SoundbankVersion", ""),
        "eventCount": len(events),
        "events": events,
    }


def write_report(source: Path, output: Path) -> None:
    report = read_soundbanks_info(source)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("soundbanks_info", type=Path)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    write_report(args.soundbanks_info, args.output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
