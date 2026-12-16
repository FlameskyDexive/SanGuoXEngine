# -*- coding: utf-8 -*-
"""Unit tests for offline_scene_export.py (Node S0.2)."""

from __future__ import annotations

import json
import struct
import sys
from pathlib import Path

import pytest

TOOLS_DIR = Path(__file__).resolve().parent.parent
if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import offline_scene_export as ose


def test_parse_unity_block_nested_and_inline():
    body = """MonoBehaviour:
  m_GameObject: {fileID: 12345}
  m_Enabled: 1
  BlockScale:
  - 25
  - 12.5
  - 18
  HeightFogData:
    HeightFogDensity: 0.0135
    HeightFogColor: {r: 0.7, g: 0.8, b: 1, a: 1}
  m_DiffParamList:
  - ID: 0
    comment: "\\u9662\\u5185"
    EnableShaderHeightFog: 1
  - ID: 1
    comment: "outside"
    EnableShaderHeightFog: 0
"""
    parsed = ose.parse_unity_block(body)["MonoBehaviour"]
    assert parsed["m_GameObject"] == {"fileID": 12345}
    assert parsed["BlockScale"] == [25, 12.5, 18]
    assert parsed["HeightFogData"]["HeightFogDensity"] == pytest.approx(0.0135)
    assert parsed["HeightFogData"]["HeightFogColor"]["g"] == pytest.approx(0.8)
    assert len(parsed["m_DiffParamList"]) == 2
    assert parsed["m_DiffParamList"][0]["ID"] == 0
    assert parsed["m_DiffParamList"][0]["comment"] == "院内"
    assert parsed["m_DiffParamList"][1]["comment"] == "outside"


def test_build_scene_fileid_paths_resolves_regular_and_stripped_prefab():
    yaml_text = """%YAML 1.1
--- !u!1 &10
GameObject:
  m_Name: Root
--- !u!4 &11
Transform:
  m_GameObject: {fileID: 10}
  m_Father: {fileID: 0}
--- !u!1 &20
GameObject:
  m_Name: Effect
--- !u!4 &21
Transform:
  m_GameObject: {fileID: 20}
  m_Father: {fileID: 11}
--- !u!1 &30 stripped
GameObject:
  m_CorrespondingSourceObject: {fileID: 99, guid: aabbcc, type: 3}
  m_PrefabInstance: {fileID: 100}
  m_PrefabAsset: {fileID: 0}
--- !u!1001 &100
PrefabInstance:
  m_Modification:
    m_TransformParent: {fileID: 21}
    m_Modifications:
    - target: {fileID: 99, guid: aabbcc, type: 3}
      propertyPath: m_Name
      value: PT_Fire (1)
      objectReference: {fileID: 0}
"""
    docs = ose.split_unity_yaml_docs(yaml_text)
    paths = ose.build_scene_fileid_paths(docs)
    assert paths[10] == "Root"
    assert paths[20] == "Root/Effect"
    assert paths[30] == "Root/Effect/PT_Fire (1)"


def test_decode_unity_yaml_mesh_and_write_obj(tmp_path: Path):
    # Build a synthetic 3-vertex, 1-triangle Unity YAML Mesh (.asset)
    verts = [
        (0.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0),
        (1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 1.0, 0.0),
        (0.0, 0.0, 1.0, 0.0, 1.0, 0.0, 0.0, 1.0),
    ]
    vb = b"".join(struct.pack("<3f3f2f", *v) for v in verts)
    ib = struct.pack("<3H", 0, 1, 2)
    asset = tmp_path / "tri.asset"
    asset.write_text(
        f"""%YAML 1.1
--- !u!43 &4300000
Mesh:
  m_Name: TestTri
  m_SubMeshes:
  - serializedVersion: 2
    firstByte: 0
    indexCount: 3
    topology: 0
    baseVertex: 0
  m_IndexFormat: 0
  m_IndexBuffer: {ib.hex()}
  m_VertexData:
    serializedVersion: 3
    m_VertexCount: 3
    m_Channels:
    - stream: 0
      offset: 0
      format: 0
      dimension: 3
    - stream: 0
      offset: 12
      format: 0
      dimension: 3
    - stream: 0
      offset: 0
      format: 0
      dimension: 0
    - stream: 0
      offset: 0
      format: 0
      dimension: 0
    - stream: 0
      offset: 24
      format: 0
      dimension: 2
    m_DataSize: {len(vb)}
    _typelessdata: {vb.hex()}
""",
        encoding="utf-8",
    )
    decoded = ose.decode_unity_yaml_mesh(asset)
    assert decoded["name"] == "TestTri"
    assert decoded["vertexCount"] == 3
    assert decoded["stride"] == 32
    assert len(decoded["submeshes"]) == 1
    assert decoded["submeshes"][0]["indices"] == [0, 1, 2]

    obj_path = tmp_path / "tri.obj"
    ose.write_obj_from_decoded_mesh(decoded, obj_path)
    obj_text = obj_path.read_text(encoding="utf-8")
    assert "v 1.000000 0.000000 0.000000" in obj_text
    assert "f 1/1/1 2/2/2 3/3/3" in obj_text


def test_parse_terrain_info_binary(tmp_path: Path):
    # 2x2 grid: 2 walkable cells at 180.0m and 185.5m, 2 blocked cells
    header = struct.pack("<4i", 2, 2, -10, 400)
    cells = b"".join([
        struct.pack("<BBBi", 0, 0, 0, 0),
        struct.pack("<BBBi", 1, 0, 0, 180000),
        struct.pack("<BBBi", 2, 1, 0, 185500),
        struct.pack("<BBBi", 0, 0, 0, 0),
    ])
    p = tmp_path / "grid.bytes"
    p.write_bytes(header + cells)
    info = ose.parse_terrain_info(p)
    assert info["xMax"] == 2
    assert info["zMax"] == 2
    assert info["offsetX"] == -10
    assert info["offsetZ"] == 400
    assert info["walkableCells"] == 2
    assert info["minWalkableHeight"] == pytest.approx(180.0)
    assert info["maxWalkableHeight"] == pytest.approx(185.5)


def test_exported_taoyuan_artifacts_integrity():
    repo_root = TOOLS_DIR.parent.parent
    presets_path = repo_root / "Assets/Data/TaoYuan/TaoYuanScenePresets.json"
    extras_path = repo_root / "Export/scene/scene-v2-extras.json"
    grid_path = repo_root / "Assets/Data/TaoYuan/TaoYuanTerrainGrid.bytes"
    if not presets_path.is_file():
        pytest.skip("TaoYuanScenePresets.json not generated")

    bundle = json.loads(presets_path.read_text(encoding="utf-8"))
    assert bundle["schemaVersion"] == 2
    presets = bundle["globalParams"]["presets"]
    assert [p["id"] for p in presets] == [0, 1, 2, 4, 5, 6]
    p0 = presets[0]
    assert p0["globalLightMapIntensity"] == pytest.approx(1.5)
    assert p0["heightFog"]["density"] == pytest.approx(0.0135)
    assert p0["lut2DPath"].endswith("C-ZhuoXian_TaoYuan_Lut0.png")
    assert all(not h.startswith("GO_") for p in presets for h in p["hiddenObjects"])

    assert len(bundle["meshPainters"]) == 2
    assert len(bundle["meshPainters"][0]["blockScale"]) == 16
    assert bundle["meshPainters"][0]["blockScale"][0] == pytest.approx(25.0)
    assert len(bundle["billboardTemplates"]) == 4
    assert all(len(t["uvOffsets"]) == 8 for t in bundle["billboardTemplates"].values())

    assert grid_path.is_file() and grid_path.stat().st_size == 664120
    assert bundle["terrainInfo"]["walkableCells"] == 13022

    luts_dir = repo_root / "Assets/Scene/Textures/Luts"
    for i in range(6):
        assert (luts_dir / f"C-ZhuoXian_TaoYuan_Lut{i}.png").is_file()

    if extras_path.is_file():
        extras = json.loads(extras_path.read_text(encoding="utf-8"))
        assert extras["particles"]["total"] == 125
        assert extras["particles"]["resolvedFromPrefabs"] == 125
        assert len(extras["skinnedProps"]) == 21
        assert all(s["prefabInfo"] for s in extras["skinnedProps"])
        assert len(extras["speedTreeMeshes"]) == 1
        assert extras["speedTreeMeshes"][0]["vertexCount"] == 2349
