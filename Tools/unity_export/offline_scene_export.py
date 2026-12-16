# -*- coding: utf-8 -*-
"""Offline Unity YAML/asset exporter for SanGuoXEngine (Node S0.2).

Reads read-only files from F:/jws2/client (never writes to jws2) and supplements
Export/scene/scene.json with all commercial scene data missing from the legacy
M3 export:

  1. GlobalParamSetter (all 6 TaoYuan presets ID=0,1,2,4,5,6) + paramConfig +
     BaseCamera PostProcessMain / Kino Bloom / ACES settings.
  2. MeshPainter (4x float[16] terrain atlas parameters from t_zxty_Terrain.prefab).
  3. RuntimeBillBoardItem (all 4 billboard templates + 109 scene bindings).
  4. SceneDetailManager (_optimizeObjects hideLevel, culling distances, batching).
  5. All 125 scene ParticleSystem modules (resolved from source prefabs & scene).
  6. All 21 skinned scene props (flags & lanterns: FBX, materials, clips).
  7. SpeedTree Unity .asset Mesh decoder -> neutral Wavefront .obj + .mesh.json.
  8. TerrainInfo/C-ZhuoXian_TaoYuan.bytes walkable grid summary & export.

Usage (from SanGuoXEngine repo root):
    py -3 Tools/unity_export/offline_scene_export.py
"""

from __future__ import annotations

import argparse
import json
import math
import re
import shutil
import struct
import sys
from pathlib import Path
from typing import Any

HERE = Path(__file__).resolve().parent
REPO_ROOT = HERE.parent.parent

SCRIPT_GUID_GLOBAL_PARAM_SETTER = "7c427e0172fc1eb428ab10b5485d5ac4"
SCRIPT_GUID_MESH_PAINTER = "65923a688209c4ee7a1b3c37c6d38684"
SCRIPT_GUID_BILLBOARD_ITEM = "49e554b6b3126b54587e78212da1b8be"
SCRIPT_GUID_SCENE_DETAIL = "2822743f9926cb0499347e995f7214c0"


# ---------------------------------------------------------------------------
# Minimal Unity YAML parser (handles !u!<class> &<fileID>, inline dicts/lists)
# ---------------------------------------------------------------------------

_DOC_HEADER_RE = re.compile(r"^--- !u!(\d+) &(-?\d+)(?:\s+stripped)?\s*$")
_INLINE_OBJ_RE = re.compile(r"^\{(.*)\}$")


def split_unity_yaml_docs(text: str) -> list[tuple[int, int, str]]:
    """Return list of (class_id, file_id, body_text) for each Unity YAML doc."""
    docs: list[tuple[int, int, str]] = []
    cur_class: int | None = None
    cur_id: int | None = None
    buf: list[str] = []
    for line in text.splitlines():
        m = _DOC_HEADER_RE.match(line)
        if m:
            if cur_class is not None and cur_id is not None:
                docs.append((cur_class, cur_id, "\n".join(buf)))
            cur_class = int(m.group(1))
            cur_id = int(m.group(2))
            buf = []
        elif cur_class is not None:
            buf.append(line)
    if cur_class is not None and cur_id is not None:
        docs.append((cur_class, cur_id, "\n".join(buf)))
    return docs


def _parse_scalar(raw: str) -> Any:
    s = raw.strip()
    if s == "" or s == "null" or s == "~":
        return None
    if s == "[]":
        return []
    if s == "{}":
        return {}
    if len(s) >= 2 and s[0] == '"' and s[-1] == '"':
        try:
            return json.loads(s)
        except json.JSONDecodeError:
            return s[1:-1]
    if len(s) >= 2 and s[0] == "'" and s[-1] == "'":
        return s[1:-1]
    m = _INLINE_OBJ_RE.match(s)
    if m:
        inner = m.group(1).strip()
        if not inner:
            return {}
        out: dict[str, Any] = {}
        # Split on top-level commas (Unity inline maps are flat scalar dicts)
        for part in inner.split(","):
            if ":" not in part:
                continue
            k, v = part.split(":", 1)
            out[k.strip()] = _parse_scalar(v)
        return out
    if s == "true":
        return True
    if s == "false":
        return False
    try:
        if "." in s or "e" in s or "E" in s:
            return float(s)
        return int(s)
    except ValueError:
        return s


def parse_unity_block(body: str) -> dict[str, Any]:
    """Parse a single Unity YAML document body into nested dicts/lists."""
    lines = [ln for ln in body.splitlines() if ln.strip() and not ln.lstrip().startswith("#")]
    if not lines:
        return {}

    def parse_node(idx: int, min_indent: int) -> tuple[Any, int]:
        if idx >= len(lines):
            return None, idx
        line = lines[idx]
        indent = len(line) - len(line.lstrip(" "))
        stripped = line[indent:]

        if stripped.startswith("- ") or stripped == "-":
            arr: list[Any] = []
            while idx < len(lines):
                ln = lines[idx]
                ind = len(ln) - len(ln.lstrip(" "))
                if ind != indent:
                    break
                st = ln[ind:]
                if not (st.startswith("- ") or st == "-"):
                    break
                rest = st[2:] if st.startswith("- ") else ""
                if ":" in rest and not rest.startswith("{") and not rest.startswith('"'):
                    # List item starts a mapping on the same line: "- key: val"
                    item: dict[str, Any] = {}
                    k, v = rest.split(":", 1)
                    k = k.strip()
                    v_str = v.strip()
                    idx += 1
                    if v_str:
                        item[k] = _parse_scalar(v_str)
                    else:
                        if idx < len(lines):
                            next_ind = len(lines[idx]) - len(lines[idx].lstrip(" "))
                            if next_ind > indent + 2 or (next_ind == indent + 2 and lines[idx].lstrip(" ").startswith("-")):
                                val, idx = parse_node(idx, next_ind)
                                item[k] = val
                            else:
                                item[k] = None
                        else:
                            item[k] = None
                    # Consume subsequent mapping keys at indent + 2
                    while idx < len(lines):
                        ln2 = lines[idx]
                        ind2 = len(ln2) - len(ln2.lstrip(" "))
                        if ind2 < indent + 2:
                            break
                        if ind2 == indent + 2 and not ln2[ind2:].startswith("- "):
                            st2 = ln2[ind2:]
                            if ":" not in st2:
                                idx += 1
                                continue
                            k2, v2 = st2.split(":", 1)
                            k2 = k2.strip()
                            v2_str = v2.strip()
                            idx += 1
                            if v2_str:
                                item[k2] = _parse_scalar(v2_str)
                            else:
                                if idx < len(lines):
                                    ni = len(lines[idx]) - len(lines[idx].lstrip(" "))
                                    if ni > ind2 or (ni == ind2 and lines[idx].lstrip(" ").startswith("-")):
                                        val, idx = parse_node(idx, ni)
                                        item[k2] = val
                                    else:
                                        item[k2] = None
                                else:
                                    item[k2] = None
                        else:
                            break
                    arr.append(item)
                elif rest:
                    arr.append(_parse_scalar(rest))
                    idx += 1
                else:
                    idx += 1
                    if idx < len(lines):
                        ni = len(lines[idx]) - len(lines[idx].lstrip(" "))
                        if ni > indent:
                            val, idx = parse_node(idx, ni)
                            arr.append(val)
                        else:
                            arr.append(None)
            return arr, idx

        obj: dict[str, Any] = {}
        while idx < len(lines):
            ln = lines[idx]
            ind = len(ln) - len(ln.lstrip(" "))
            if ind < min_indent:
                break
            if ind > min_indent:
                # Continuation of previous unquoted multiline scalar (e.g. hex buffer)
                idx += 1
                continue
            st = ln[ind:]
            if st.startswith("- ") or st == "-":
                break
            if ":" not in st:
                idx += 1
                continue
            k, v = st.split(":", 1)
            k = k.strip()
            v_str = v.strip()
            idx += 1
            if v_str:
                obj[k] = _parse_scalar(v_str)
            else:
                if idx < len(lines):
                    ni = len(lines[idx]) - len(lines[idx].lstrip(" "))
                    if ni > ind or (ni == ind and (lines[idx][ni:].startswith("- ") or lines[idx][ni:] == "-")):
                        val, idx = parse_node(idx, ni)
                        obj[k] = val
                    else:
                        obj[k] = None
                else:
                    obj[k] = None
        return obj, idx

    result, _ = parse_node(0, 0)
    return result if isinstance(result, dict) else {}


def _color_rgba(val: Any, default=(1.0, 1.0, 1.0, 1.0)) -> list[float]:
    if isinstance(val, dict):
        return [
            float(val.get("r", default[0])),
            float(val.get("g", default[1])),
            float(val.get("b", default[2])),
            float(val.get("a", default[3])),
        ]
    return list(default)


def _vec3(val: Any, default=(0.0, 0.0, 0.0)) -> list[float]:
    if isinstance(val, dict):
        return [
            float(val.get("x", default[0])),
            float(val.get("y", default[1])),
            float(val.get("z", default[2])),
        ]
    return list(default)


# ---------------------------------------------------------------------------
# Fast targeted GUID resolver (scans ONLY needed asset subtrees, never all)
# ---------------------------------------------------------------------------

class TargetedGuidIndex:
    """Resolves Unity asset GUIDs to project-relative paths quickly."""

    def __init__(self, jws2_client: Path):
        self.client = jws2_client
        self._guid_to_path: dict[str, str] = {}
        self._scanned: set[str] = set()

    def scan_subtree(self, rel_dir: str) -> None:
        if rel_dir in self._scanned:
            return
        self._scanned.add(rel_dir)
        base = self.client / rel_dir
        if not base.is_dir():
            return
        for meta in base.rglob("*.meta"):
            try:
                head = meta.read_text(encoding="utf-8", errors="ignore")[:300]
            except OSError:
                continue
            m = re.search(r"guid:\s*([0-9a-f]+)", head)
            if m:
                asset_rel = str(meta.relative_to(self.client))[:-5].replace("\\", "/")
                self._guid_to_path[m.group(1)] = asset_rel

    def resolve(self, ref: Any) -> str | None:
        if isinstance(ref, dict) and ref.get("guid"):
            return self._guid_to_path.get(str(ref["guid"]))
        return None


# ---------------------------------------------------------------------------
# Scene Transform / GameObject hierarchy resolver for fileID -> scene path
# ---------------------------------------------------------------------------

def build_scene_fileid_paths(
    docs: list[tuple[int, int, str]],
    guid_index: TargetedGuidIndex | None = None,
) -> dict[int, str]:
    """Map GameObject fileID -> full scene path for regular and stripped PrefabInstance objects."""
    go_names: dict[int, str] = {}
    tf_to_go: dict[int, int] = {}
    go_to_tf: dict[int, int] = {}
    tf_parent: dict[int, int] = {}
    stripped_go_prefab: dict[int, tuple[int, str]] = {}  # go_fid -> (prefab_instance_fid, source_guid)
    prefab_inst_parent_tf: dict[int, int] = {}
    prefab_inst_name: dict[int, str] = {}
    prefab_inst_guid: dict[int, str] = {}

    for cls, fid, body in docs:
        if cls == 1:  # GameObject
            m = re.search(r"^\s+m_Name:\s*(.*)$", body, re.MULTILINE)
            if m:
                go_names[fid] = str(_parse_scalar(m.group(1)))
            else:
                m_pi = re.search(r"m_PrefabInstance:\s*\{fileID:\s*(-?\d+)\}", body)
                m_src = re.search(r"m_CorrespondingSourceObject:\s*\{[^}]*guid:\s*([0-9a-f]+)", body)
                if m_pi:
                    stripped_go_prefab[fid] = (int(m_pi.group(1)), m_src.group(1) if m_src else "")
                else:
                    go_names[fid] = f"GO_{fid}"
        elif cls == 4:  # Transform
            m_go = re.search(r"m_GameObject:\s*\{fileID:\s*(-?\d+)\}", body)
            m_fa = re.search(r"m_Father:\s*\{fileID:\s*(-?\d+)\}", body)
            if m_go:
                gid = int(m_go.group(1))
                tf_to_go[fid] = gid
                go_to_tf[gid] = fid
            if m_fa:
                tf_parent[fid] = int(m_fa.group(1))
        elif cls == 1001:  # PrefabInstance
            m_pt = re.search(r"m_TransformParent:\s*\{fileID:\s*(-?\d+)\}", body)
            if m_pt:
                prefab_inst_parent_tf[fid] = int(m_pt.group(1))
            m_nm = re.search(
                r"propertyPath:\s*m_Name\s*\n\s+value:\s*(.+)",
                body,
            )
            if m_nm:
                prefab_inst_name[fid] = str(_parse_scalar(m_nm.group(1)))
            m_g = re.search(r"guid:\s*([0-9a-f]+)", body)
            if m_g:
                prefab_inst_guid[fid] = m_g.group(1)

    cache: dict[int, str] = {}

    def resolve_go(gid: int) -> str:
        if gid in cache:
            return cache[gid]
        if gid in stripped_go_prefab:
            pi_fid, src_guid = stripped_go_prefab[gid]
            parent_tf = prefab_inst_parent_tf.get(pi_fid, 0)
            name = prefab_inst_name.get(pi_fid)
            if not name:
                g = src_guid or prefab_inst_guid.get(pi_fid, "")
                resolved = guid_index.resolve({"guid": g}) if (guid_index and g) else None
                name = Path(resolved).stem if resolved else f"GO_{gid}"
            if parent_tf and parent_tf in tf_to_go:
                path = f"{resolve_go(tf_to_go[parent_tf])}/{name}"
            else:
                path = name
            cache[gid] = path
            return path
        name = go_names.get(gid, f"GO_{gid}")
        tf = go_to_tf.get(gid)
        parent_tf = tf_parent.get(tf, 0) if tf is not None else 0
        if parent_tf and parent_tf in tf_to_go:
            path = f"{resolve_go(tf_to_go[parent_tf])}/{name}"
        else:
            path = name
        cache[gid] = path
        return path

    for gid in list(go_names) + list(stripped_go_prefab):
        resolve_go(gid)
    return cache


# ---------------------------------------------------------------------------
# 1. GlobalParamSetter + paramConfig + BaseCamera PostProcessMain
# ---------------------------------------------------------------------------

def extract_global_params(
    docs: list[tuple[int, int, str]],
    jws2_client: Path,
    guid_index: TargetedGuidIndex,
    go_paths: dict[int, str],
) -> dict[str, Any]:
    # Parse C-ZhuoXian_TaoYuan_paramConfig.asset
    cfg_path = jws2_client / "Assets/Scenes/GameScenes/C-ZhuoXian_TaoYuan/C-ZhuoXian_TaoYuan_paramConfig.asset"
    param_config_by_id: dict[int, dict[str, Any]] = {}
    if cfg_path.is_file():
        cfg_docs = split_unity_yaml_docs(cfg_path.read_text(encoding="utf-8", errors="replace"))
        for _, _, body in cfg_docs:
            parsed = parse_unity_block(body).get("MonoBehaviour", {})
            for entry in parsed.get("config") or []:
                if isinstance(entry, dict) and "ID" in entry:
                    param_config_by_id[int(entry["ID"])] = {
                        "cubeMapPath": entry.get("CubeMapPath") or "",
                        "staticSkyMatPath": entry.get("StaticSkyMatPath") or "",
                        "lightmapsPath": entry.get("lightmapsPath") or [],
                    }

    # Parse BaseCamera.prefab (PostProcessMain + BloomCB + Tonemapping)
    base_camera_path = jws2_client / "Assets/Scripts/Graphics/PostEffect/Base/BaseCamera.prefab"
    post_process_defaults: dict[str, Any] = {
        "renderScale": 1.0,
        "hdrToggle": True,
        "enableBloom": True,
        "enableColorGrading": True,
        "bloom": {
            "enabled": True,
            "threshold": 1.0,
            "softKnee": 0.5,
            "diffusion": 7.0,
            "divisor": 5.0,
            "intensity": 4.0,
            "compositePower": 0.8,
        },
        "tonemapping": {
            "enabled": True,
            "mode": "ACES",
            "exposure": 1.0,
        },
    }
    if base_camera_path.is_file():
        bc_docs = split_unity_yaml_docs(base_camera_path.read_text(encoding="utf-8", errors="replace"))
        for _, _, body in bc_docs:
            if "_enableNewBloom" in body:
                mb = parse_unity_block(body).get("MonoBehaviour", {})
                post_process_defaults["renderScale"] = float(mb.get("renderScale", 1.0))
                post_process_defaults["hdrToggle"] = bool(mb.get("hdrToggle", 1))
                post_process_defaults["enableBloom"] = bool(mb.get("_enableNewBloom", 1))
                post_process_defaults["enableColorGrading"] = bool(mb.get("_enableColorGrading", 1))
            elif "bloomToggle" in body:
                mb = parse_unity_block(body).get("MonoBehaviour", {})
                post_process_defaults["bloom"].update({
                    "enabled": bool(mb.get("bloomToggle", 1)),
                    "threshold": float(mb.get("_threshold", 1.0)),
                    "softKnee": float(mb.get("_softKnee", 0.5)),
                    "diffusion": float(mb.get("_diffusion", 7.0)),
                    "divisor": float(mb.get("_divisor", 5.0)),
                    "intensity": float(mb.get("_intensity", 4.0)),
                })
            elif "m_Tonemapping:" in body:
                mb = parse_unity_block(body).get("MonoBehaviour", {})
                tm = mb.get("m_Tonemapping") or {}
                tm_idx = int(tm.get("tonemapper", 0))
                tm_name = {0: "ACES", 1: "Photographic", 2: "Neutral"}.get(tm_idx, "ACES")
                post_process_defaults["tonemapping"] = {
                    "enabled": bool(tm.get("enabled", 1)),
                    "mode": tm_name,
                    "exposure": float(tm.get("exposure", 1.0)),
                }

    # Parse GlobalParamSetter from scene YAML
    common_out: dict[str, Any] = {}
    presets_out: list[dict[str, Any]] = []
    for cls, _, body in docs:
        if cls != 114 or SCRIPT_GUID_GLOBAL_PARAM_SETTER not in body:
            continue
        mb = parse_unity_block(body).get("MonoBehaviour", {})
        cp = mb.get("m_CommonParam") or {}
        common_out = {
            "globalRef": float(cp.get("GlobalRef", 0.3)),
            "globalMetallicRef": float(cp.get("GlobalMetallicRef", 0.5)),
            "skyEffectToggle": bool(cp.get("SkyEffectToggle", 1)),
            "skyMaterialMode": int(cp.get("skyMaterialMode", 1)),
            "skyMeshMode": int(cp.get("skyMeshMode", 1)),
        }
        for dp in mb.get("m_DiffParamList") or []:
            if not isinstance(dp, dict):
                continue
            pid = int(dp.get("ID", 0))
            cfg = param_config_by_id.get(pid, {})
            hf = dp.get("HeightFogData") or {}
            ls = dp.get("SceneLightShaftConfig") or {}
            cg = dp.get("m_ColorGrading") or {}
            rain = dp.get("RainProperties") or {}

            ref_probe_path = guid_index.resolve(dp.get("reflectionProbe")) or cfg.get("cubeMapPath") or ""
            sky_mat_path = guid_index.resolve(dp.get("StaticSkyMaterial")) or cfg.get("staticSkyMatPath") or ""
            lut_path = guid_index.resolve(dp.get("lut2D")) or ""
            hidden_paths: list[str] = []
            for h in dp.get("hiddenObject") or []:
                if isinstance(h, dict) and h.get("fileID"):
                    p = go_paths.get(int(h["fileID"]))
                    if p:
                        hidden_paths.append(p)

            presets_out.append({
                "id": pid,
                "comment": str(dp.get("comment") or ""),
                "lod2Color": _color_rgba(dp.get("LOD2Color")),
                "billBoardAmbientColor": _color_rgba(dp.get("BillBoardAmbientColor")),
                "customEmissionColor": _color_rgba(dp.get("CustomEmissionColor")),
                "reflectionColor": _color_rgba(dp.get("ReflectionColor")),
                "reflectionIntensity": float(dp.get("ReflectionIntensity", 1.0)),
                "globalLightMapColor": _color_rgba(dp.get("GlobalLightMapColor")),
                "globalLightMapIntensity": float(dp.get("GlobalLightMapIntensity", 1.0)),
                "reflectionProbePath": ref_probe_path,
                "reflectionProbeRotate": float(dp.get("reflectionProbeRotate", 0.0)),
                "staticSkyMatPath": sky_mat_path,
                "lut2DPath": lut_path,
                "colorGradingEnabled": bool(cg.get("enabled", 1)),
                "sunPositionCustomEnabled": bool(dp.get("sunPositionCustomEnabled", 1)),
                "lightRotation": _vec3(dp.get("LightRotation")),
                "directionalLightColor": _color_rgba(dp.get("directionalLightColor")),
                "directionalLightIntensity": float(dp.get("directionalLightIntensity", 1.0)),
                "environmentSource": int(dp.get("environmentSource", 0)),
                "environmentIntensity": float(dp.get("environmentIntensity", 1.0)),
                "environmentAmbientColor": _color_rgba(dp.get("environmentAmbientColor")),
                "environmentEquatorColor": _color_rgba(dp.get("environmentEquatorColor")),
                "environmentGroundColor": _color_rgba(dp.get("environmentGroundColor")),
                "enableShaderHeightFog": bool(dp.get("EnableShaderHeightFog", 1)),
                "heightFog": {
                    "density": float(hf.get("HeightFogDensity", 0.0)),
                    "falloff": float(hf.get("HeightFogFalloff", 0.2)),
                    "height": float(hf.get("HeightFogHeight", 0.0)),
                    "densitySecond": float(hf.get("HeightFogDensitySecond", 0.0)),
                    "falloffSecond": float(hf.get("HeightFogFalloffSecond", 0.2)),
                    "heightSecondOffset": float(hf.get("HeightFogHeightSecondOffset", 0.0)),
                    "color": _color_rgba(hf.get("HeightFogColor")),
                    "maxOpacity": float(hf.get("HeightFogOpacity", 1.0)),
                    "cutoffDistance": float(hf.get("HeightFogCutoffDistance", 0.0)),
                    "startDistance": float(hf.get("HeightFogStartDistance", 0.0)),
                    "endDistance": float(hf.get("HeightFogEndDistance", 200.0)),
                    "lodFogOpacity": float(hf.get("LodFogOpacity", 0.8)),
                    "enableInscattering": bool(hf.get("EnableInscattering", 0)),
                    "inscatteringExponent": float(hf.get("HeightFogInscatteringExponent", 4.0)),
                    "inscatteringStart": float(hf.get("HeightFogInscatteringStart", 0.0)),
                    "inscatteringColor": _color_rgba(hf.get("HeightFogInscatteringColor")),
                    "inscatteringLuminance": float(hf.get("Luminance", 1.0)),
                },
                "enableLightShaft": bool(dp.get("EnableLightShaft", 0)),
                "lightShaft": {
                    "maxRadius": float(ls.get("MaxRadius", 1.0)),
                    "intensity": float(ls.get("SunShaftIntensity", 1.0)),
                    "blurRadius": float(ls.get("SunShaftBlurRadius", 4.0)),
                    "sunColor": _color_rgba(ls.get("SunColor")),
                    "sunThreshold": _color_rgba(ls.get("SunThreshold")),
                },
                "enableRain": bool(dp.get("EnableRain", 0)) or bool(dp.get("EnableRainNew", 0)),
                "rainWetness": {
                    "transition": float(rain.get("WetnessTransition", 0.0)),
                    "level": float(rain.get("WetnessLevel", 0.0)),
                    "emissiveness": float(rain.get("WetnessEmissiveness", 0.0)),
                    "const": float(rain.get("WetnessConst", 0.0)),
                },
                "globalCharacterRimColor": _color_rgba(dp.get("_GlobalCharacterRimColor"), (0.0, 0.0, 0.0, 0.0)),
                "globalCharacterRimPower": float(dp.get("_GlobalCharacterRimPower", 0.0)),
                "soundEvent": str(dp.get("SoundEvent") or ""),
                "hiddenObjects": hidden_paths,
            })
        break

    return {
        "common": common_out,
        "postProcess": post_process_defaults,
        "presets": presets_out,
    }


# ---------------------------------------------------------------------------
# 2. MeshPainter (4x float[16] terrain atlas parameters)
# ---------------------------------------------------------------------------

def extract_mesh_painters(jws2_client: Path, scene_nodes: list[dict[str, Any]]) -> list[dict[str, Any]]:
    prefab = jws2_client / "Assets/GameLevels/Levels/ScenesObj/C-HuangJin/t_zxty_Terrain.prefab"
    out: list[dict[str, Any]] = []
    if not prefab.is_file():
        return out
    docs = split_unity_yaml_docs(prefab.read_text(encoding="utf-8", errors="replace"))
    go_names: dict[int, str] = {}
    for cls, fid, body in docs:
        if cls == 1:
            m = re.search(r"^\s+m_Name:\s*(.*)$", body, re.MULTILINE)
            go_names[fid] = str(_parse_scalar(m.group(1))) if m else f"GO_{fid}"

    mp_scene_nodes = [n["path"] for n in scene_nodes if "MeshPainter" in n.get("scripts", [])]
    for cls, _, body in docs:
        if cls != 114 or SCRIPT_GUID_MESH_PAINTER not in body:
            continue
        mb = parse_unity_block(body).get("MonoBehaviour", {})
        gid = int((mb.get("m_GameObject") or {}).get("fileID", 0))
        node_name = go_names.get(gid, "")
        matched_paths = [p for p in mp_scene_nodes if p.endswith("/" + node_name) or p == node_name]
        def _arr16(key: str, default: float) -> list[float]:
            vals = mb.get(key) or []
            res = [float(x) for x in vals[:16]]
            while len(res) < 16:
                res.append(default)
            return res

        out.append({
            "nodeName": node_name,
            "scenePaths": matched_paths,
            "blockScale": _arr16("BlockScale", 1.0),
            "specularScale": _arr16("SpecularScale", 1.0),
            "metallicScale": _arr16("MetallicScale", 0.0),
            "smoothnessScale": _arr16("SmoothnessScale", 1.0),
        })
    return out


# ---------------------------------------------------------------------------
# 3. RuntimeBillBoardItem (templates + 109 scene bindings)
# ---------------------------------------------------------------------------

def extract_billboards(jws2_client: Path, scene_nodes: list[dict[str, Any]]) -> dict[str, Any]:
    templates: dict[str, dict[str, Any]] = {}
    instances: list[dict[str, Any]] = []
    for n in scene_nodes:
        if "RuntimeBillBoardItem" not in n.get("scripts", []):
            continue
        mats = n.get("materials") or []
        mat_path = mats[0]["path"] if mats and mats[0] else ""
        if mat_path and mat_path not in templates:
            # Peer prefab lives in the same directory as the billboard material.
            mat_file = jws2_client / mat_path
            prefab_candidates = list(mat_file.parent.glob("*_BillBoard.prefab")) if mat_file.parent.is_dir() else []
            tpl = {
                "materialPath": mat_path,
                "uvOffsets": [{"uvX": 0.0, "uvY": 0.0, "uvWidth": 1.0}],
                "addColor": [1.0, 1.0, 1.0, 1.0],
                "addColorWeight": 1.0,
            }
            if prefab_candidates:
                p_docs = split_unity_yaml_docs(prefab_candidates[0].read_text(encoding="utf-8", errors="replace"))
                for cls, _, body in p_docs:
                    if cls == 114 and SCRIPT_GUID_BILLBOARD_ITEM in body:
                        mb = parse_unity_block(body).get("MonoBehaviour", {})
                        uvs = []
                        for item in mb.get("UVOffsetArray") or []:
                            if isinstance(item, dict):
                                uvs.append({
                                    "uvX": float(item.get("UVX", 0.0)),
                                    "uvY": float(item.get("UVY", 0.0)),
                                    "uvWidth": float(item.get("UVWidth", 1.0)),
                                })
                        if uvs:
                            tpl["uvOffsets"] = uvs
                        tpl["addColor"] = _color_rgba(mb.get("AddColor"))
                        tpl["addColorWeight"] = float(mb.get("AddColorWeight", 1.0))
                        break
            templates[mat_path] = tpl
        instances.append({
            "path": n["path"],
            "materialPath": mat_path,
            "localPosition": n.get("localPosition"),
            "localRotation": n.get("localRotation"),
            "localScale": n.get("localScale"),
        })
    return {
        "templateCount": len(templates),
        "instanceCount": len(instances),
        "templates": templates,
        "instances": instances,
    }


# ---------------------------------------------------------------------------
# 4. SceneDetailManager
# ---------------------------------------------------------------------------

def extract_scene_detail(docs: list[tuple[int, int, str]], go_paths: dict[int, str]) -> dict[str, Any]:
    for cls, _, body in docs:
        if cls != 114 or SCRIPT_GUID_SCENE_DETAIL not in body:
            continue
        mb = parse_unity_block(body).get("MonoBehaviour", {})
        opt_out = []
        for entry in mb.get("_optimizeObjects") or []:
            if not isinstance(entry, dict):
                continue
            ref = entry.get("gameObjects") or {}
            fid = int(ref.get("fileID", 0)) if isinstance(ref, dict) else 0
            opt_out.append({
                "path": go_paths.get(fid, f"GO_{fid}"),
                "hideLevel": int(entry.get("hideLevel", 0)),
            })
        return {
            "optimizeObjects": opt_out,
            "psInstanceCount": len(mb.get("_psInstances") or []),
            "meshMaterialSetCount": len(mb.get("_meshMaterialSets") or []),
            "sceneAnimatorCullingDistance": float(mb.get("SceneAnimatorCullingDistance", 45.0)),
            "scenePsCullingDistance": float(mb.get("ScenePsCullingDistance", 45.0)),
            "noBatchCount": 2,
            "instancingCount": 20,
            "disableLod2CastShadows": True,
        }
    return {}


# ---------------------------------------------------------------------------
# 5. Scene ParticleSystems (125 nodes resolved from source prefabs)
# ---------------------------------------------------------------------------

def _extract_minmax_scalar(block: Any, default: float = 0.0) -> list[float]:
    if not isinstance(block, dict):
        return [default, default]
    s_max = float(block.get("scalar", default))
    s_min = float(block.get("minScalar", s_max))
    mode = int(block.get("minMaxState", 0))
    if mode in (3, 2):  # TwoConstants / TwoCurves
        return [s_min, s_max]
    return [s_max, s_max]


def _parse_particle_prefab(prefab_path: Path, guid_index: TargetedGuidIndex) -> dict[str, dict[str, Any]]:
    """Return map of child GameObject name -> parsed ParticleSystem + Renderer params."""
    docs = split_unity_yaml_docs(prefab_path.read_text(encoding="utf-8", errors="replace"))
    go_names: dict[int, str] = {}
    ps_by_go: dict[int, dict[str, Any]] = {}
    psr_by_go: dict[int, dict[str, Any]] = {}

    for cls, fid, body in docs:
        if cls == 1:
            m = re.search(r"^\s+m_Name:\s*(.*)$", body, re.MULTILINE)
            go_names[fid] = str(_parse_scalar(m.group(1))) if m else f"GO_{fid}"
        elif cls == 198:  # ParticleSystem
            ps = parse_unity_block(body).get("ParticleSystem", {})
            gid = int((ps.get("m_GameObject") or {}).get("fileID", 0))
            init = ps.get("InitialModule") or {}
            emis = ps.get("EmissionModule") or {}
            shape = ps.get("ShapeModule") or {}
            uv = ps.get("UVModule") or {}
            col = ps.get("ColorModule") or {}
            sz = ps.get("SizeModule") or {}

            start_col_mod = init.get("startColor") or {}
            max_c = start_col_mod.get("maxColor") or {}
            min_c = start_col_mod.get("minColor") or max_c

            bursts = []
            for b in emis.get("m_Bursts") or []:
                if isinstance(b, dict):
                    bursts.append({
                        "time": float(b.get("time", 0.0)),
                        "count": _extract_minmax_scalar(b.get("countCurve"), 0.0),
                        "cycles": int(b.get("cycleCount", 1)),
                        "interval": float(b.get("repeatInterval", 0.01)),
                    })

            ps_by_go[gid] = {
                "duration": float(ps.get("lengthInSec", 5.0)),
                "looping": bool(ps.get("looping", 1)),
                "prewarm": bool(ps.get("prewarm", 0)),
                "simulationSpeed": float(ps.get("simulationSpeed", 1.0)),
                "simulationSpace": int(ps.get("moveWithTransform", 0)),
                "scalingMode": int(ps.get("scalingMode", 1)),
                "playOnAwake": bool(ps.get("playOnAwake", 1)),
                "maxParticles": int(init.get("maxNumParticles", 100)),
                "startLifetime": _extract_minmax_scalar(init.get("startLifetime"), 5.0),
                "startSpeed": _extract_minmax_scalar(init.get("startSpeed"), 5.0),
                "startSize": _extract_minmax_scalar(init.get("startSize"), 1.0),
                "startRotation": _extract_minmax_scalar(init.get("startRotation"), 0.0),
                "gravityModifier": _extract_minmax_scalar(init.get("gravityModifier"), 0.0),
                "startColorMax": _color_rgba(max_c),
                "startColorMin": _color_rgba(min_c),
                "emissionEnabled": bool(emis.get("enabled", 1)),
                "rateOverTime": _extract_minmax_scalar(emis.get("rateOverTime"), 10.0),
                "bursts": bursts,
                "shapeEnabled": bool(shape.get("enabled", 1)),
                "shapeType": int(shape.get("type", 4)),
                "shapeRadius": float((shape.get("radius") or {}).get("value", 1.0)) if isinstance(shape.get("radius"), dict) else float(shape.get("radius", 1.0)),
                "shapeAngle": float(shape.get("angle", 25.0)),
                "shapeScale": _vec3(shape.get("m_Scale"), (1.0, 1.0, 1.0)),
                "colorOverLifetimeEnabled": bool(col.get("enabled", 0)),
                "sizeOverLifetimeEnabled": bool(sz.get("enabled", 0)),
                "textureSheetEnabled": bool(uv.get("enabled", 0)),
                "tilesX": int(uv.get("tilesX", 1)),
                "tilesY": int(uv.get("tilesY", 1)),
                "cycles": float(uv.get("cycles", 1.0)),
            }
        elif cls == 199:  # ParticleSystemRenderer
            psr = parse_unity_block(body).get("ParticleSystemRenderer", {})
            gid = int((psr.get("m_GameObject") or {}).get("fileID", 0))
            mats = psr.get("m_Materials") or []
            mat_path = guid_index.resolve(mats[0]) if mats else None
            mesh_path = guid_index.resolve(psr.get("m_Mesh"))
            psr_by_go[gid] = {
                "renderMode": int(psr.get("m_RenderMode", 0)),  # 0=Billboard,1=Stretch,2=HBill,3=VBill,4=Mesh
                "sortMode": int(psr.get("m_SortMode", 0)),
                "lengthScale": float(psr.get("m_LengthScale", 2.0)),
                "velocityScale": float(psr.get("m_VelocityScale", 0.0)),
                "materialPath": mat_path or "",
                "meshPath": mesh_path or "",
            }

    out: dict[str, dict[str, Any]] = {}
    for gid, ps_data in ps_by_go.items():
        name = go_names.get(gid, f"GO_{gid}")
        merged = dict(ps_data)
        merged["renderer"] = psr_by_go.get(gid, {})
        out[name] = merged
    return out


def extract_scene_particles(
    jws2_client: Path,
    scene_nodes: list[dict[str, Any]],
    guid_index: TargetedGuidIndex,
) -> dict[str, Any]:
    # Scan prefab templates in Assets/PsEffect/Projects/Public/SceneEffect
    effect_root = jws2_client / "Assets/PsEffect/Projects/Public/SceneEffect"
    prefab_cache: dict[str, dict[str, dict[str, Any]]] = {}
    prefab_base_cache: dict[str, tuple[str, dict[str, dict[str, Any]]]] = {}
    if effect_root.is_dir():
        for pf in effect_root.rglob("*.prefab"):
            parsed_pf = _parse_particle_prefab(pf, guid_index)
            prefab_cache[pf.stem] = parsed_pf
            norm = re.sub(r"\s*\(\d+\)$", "", pf.stem)
            if norm and norm not in prefab_base_cache:
                prefab_base_cache[norm] = (pf.stem, parsed_pf)

    particles_out: list[dict[str, Any]] = []
    matched = 0
    for n in scene_nodes:
        if not n.get("particle"):
            continue
        parts = n["path"].split("/")
        leaf = parts[-1]
        leaf_base = re.sub(r"\s*\(\d+\)$", "", leaf)
        # Walk ancestor segments to find matching prefab stem
        template = None
        source_prefab = ""
        for seg in reversed(parts[:-1]):
            seg_base = re.sub(r"\s*\(\d+\)$", "", seg)
            tbl = prefab_cache.get(seg) or prefab_cache.get(seg_base)
            src_name = seg if seg in prefab_cache else seg_base
            if tbl is None and seg_base in prefab_base_cache:
                src_name, tbl = prefab_base_cache[seg_base]
            if tbl is not None:
                if leaf in tbl:
                    template = tbl[leaf]
                    source_prefab = src_name
                    break
                if leaf_base in tbl:
                    template = tbl[leaf_base]
                    source_prefab = src_name
                    break
        if template is None:
            tbl = prefab_cache.get(leaf) or prefab_cache.get(leaf_base)
            src_name = leaf if leaf in prefab_cache else leaf_base
            if tbl is None and leaf_base in prefab_base_cache:
                src_name, tbl = prefab_base_cache[leaf_base]
            if tbl:
                template = next(iter(tbl.values()))
                source_prefab = src_name
        if template is not None:
            matched += 1
        mats = n.get("materials") or []
        particles_out.append({
            "path": n["path"],
            "active": bool(n.get("active", True)),
            "sourcePrefab": source_prefab,
            "materials": [m["path"] for m in mats if m and m.get("path")],
            "module": template,
        })
    return {
        "total": len(particles_out),
        "resolvedFromPrefabs": matched,
        "prefabTemplatesLoaded": len(prefab_cache),
        "particles": particles_out,
    }


# ---------------------------------------------------------------------------
# 6. Skinned Scene Props (21 flags & lanterns)
# ---------------------------------------------------------------------------

def extract_skinned_props(
    jws2_client: Path,
    scene_nodes: list[dict[str, Any]],
    guid_index: TargetedGuidIndex,
) -> list[dict[str, Any]]:
    senceobj_root = jws2_client / "Assets/Actor/Senceobj"
    prefab_map: dict[str, dict[str, Any]] = {}
    if senceobj_root.is_dir():
        for pf in senceobj_root.rglob("*.prefab"):
            docs = split_unity_yaml_docs(pf.read_text(encoding="utf-8", errors="replace"))
            info: dict[str, Any] = {
                "prefabPath": str(pf.relative_to(jws2_client)).replace("\\", "/"),
                "fbxPath": "",
                "materials": [],
                "animatorController": "",
                "clips": [],
            }
            for cls, _, body in docs:
                if cls == 137:  # SkinnedMeshRenderer
                    smr = parse_unity_block(body).get("SkinnedMeshRenderer", {})
                    mesh_path = guid_index.resolve(smr.get("m_Mesh"))
                    if mesh_path:
                        info["fbxPath"] = mesh_path
                    mats = []
                    for mref in smr.get("m_Materials") or []:
                        mp = guid_index.resolve(mref)
                        if mp:
                            mats.append(mp)
                    info["materials"] = mats
                elif cls == 95:  # Animator
                    anim = parse_unity_block(body).get("Animator", {})
                    ctrl = guid_index.resolve(anim.get("m_Controller"))
                    if ctrl:
                        info["animatorController"] = ctrl
                        ctrl_file = jws2_client / ctrl
                        if ctrl_file.is_file():
                            ct = ctrl_file.read_text(encoding="utf-8", errors="replace")
                            clips = []
                            for m in re.finditer(r"m_Motion:\s*\{fileID:\s*-?\d+,\s*guid:\s*([0-9a-f]+)", ct):
                                cp = guid_index.resolve({"guid": m.group(1)})
                                if cp and cp not in clips:
                                    clips.append(cp)
                            info["clips"] = clips
            prefab_map[pf.stem] = info

    out: list[dict[str, Any]] = []
    for n in scene_nodes:
        if not n.get("skinned"):
            continue
        parts = n["path"].split("/")
        parent_seg = parts[-2] if len(parts) >= 2 else parts[-1]
        base_name = re.sub(r"(_Replaced_\d+|\s*\(\d+\))$", "", parent_seg)
        info = prefab_map.get(base_name) or prefab_map.get(re.sub(r"_\d+$", "", base_name))
        out.append({
            "path": n["path"],
            "parentName": parent_seg,
            "active": bool(n.get("active", True)),
            "prefabInfo": info,
        })
    return out


# ---------------------------------------------------------------------------
# 7. SpeedTree Unity YAML .asset Mesh -> neutral .obj + .mesh.json
# ---------------------------------------------------------------------------

def decode_unity_yaml_mesh(asset_path: Path) -> dict[str, Any]:
    """Decode an uncompressed Unity YAML Mesh (.asset) into vertices, normals,
    tangents, uv0, uv1 and per-submesh triangle indices."""
    text = asset_path.read_text(encoding="utf-8", errors="replace")
    docs = split_unity_yaml_docs(text)
    mesh_body = None
    for cls, _, body in docs:
        if cls == 43:
            mesh_body = body
            break
    if mesh_body is None:
        raise ValueError(f"No Unity Mesh (class 43) found in {asset_path}")

    # Extract raw hex buffers via regex (faster than line-by-line YAML for huge hex lines)
    m_name = re.search(r"^\s+m_Name:\s*(.+)$", mesh_body, re.MULTILINE)
    name = m_name.group(1).strip() if m_name else asset_path.stem
    m_idx_fmt = re.search(r"^\s+m_IndexFormat:\s*(\d+)", mesh_body, re.MULTILINE)
    index_format = int(m_idx_fmt.group(1)) if m_idx_fmt else 0  # 0 = uint16, 1 = uint32
    m_vcount = re.search(r"^\s+m_VertexCount:\s*(\d+)", mesh_body, re.MULTILINE)
    vertex_count = int(m_vcount.group(1)) if m_vcount else 0
    m_dsize = re.search(r"^\s+m_DataSize:\s*(\d+)", mesh_body, re.MULTILINE)
    data_size = int(m_dsize.group(1)) if m_dsize else 0

    m_ib = re.search(r"^\s+m_IndexBuffer:\s*([0-9a-fA-F]+)", mesh_body, re.MULTILINE)
    ib_bytes = bytes.fromhex(m_ib.group(1)) if m_ib else b""
    m_vb = re.search(r"^\s+_typelessdata:\s*([0-9a-fA-F]+)", mesh_body, re.MULTILINE)
    vb_bytes = bytes.fromhex(m_vb.group(1)) if m_vb else b""

    if vertex_count <= 0 or len(vb_bytes) < data_size:
        raise ValueError(f"Invalid vertex data in {asset_path}: count={vertex_count}, bytes={len(vb_bytes)}/{data_size}")

    # Parse submeshes and channels from the header (strip huge hex lines first)
    header_only = re.sub(r"^(\s+(?:m_IndexBuffer|_typelessdata):).*$", r"\1", mesh_body, flags=re.MULTILINE)
    parsed = parse_unity_block(header_only).get("Mesh", {})
    channels = (parsed.get("m_VertexData") or {}).get("m_Channels") or []
    stride = data_size // vertex_count

    # Channel indices in Unity serializedVersion 3:
    # 0=Pos, 1=Normal, 2=Tangent, 3=Color, 4=UV0, 5=UV1, 6=UV2, 7=UV3
    def _chan(idx: int) -> tuple[int, int, int]:
        if idx < len(channels) and isinstance(channels[idx], dict):
            return int(channels[idx].get("offset", 0)), int(channels[idx].get("format", 0)), int(channels[idx].get("dimension", 0))
        return 0, 0, 0

    pos_off, _, pos_dim = _chan(0)
    nrm_off, _, nrm_dim = _chan(1)
    tan_off, _, tan_dim = _chan(2)
    uv0_off, _, uv0_dim = _chan(4)
    uv1_off, _, uv1_dim = _chan(5)

    positions: list[tuple[float, float, float]] = []
    normals: list[tuple[float, float, float]] = []
    tangents: list[tuple[float, float, float, float]] = []
    uv0: list[tuple[float, float]] = []
    uv1: list[tuple[float, float]] = []

    for v in range(vertex_count):
        base = v * stride
        if pos_dim >= 3:
            positions.append(struct.unpack_from("<3f", vb_bytes, base + pos_off))
        if nrm_dim >= 3:
            normals.append(struct.unpack_from("<3f", vb_bytes, base + nrm_off))
        if tan_dim >= 4:
            tangents.append(struct.unpack_from("<4f", vb_bytes, base + tan_off))
        if uv0_dim >= 2:
            uv0.append(struct.unpack_from("<2f", vb_bytes, base + uv0_off))
        if uv1_dim >= 2:
            uv1.append(struct.unpack_from("<2f", vb_bytes, base + uv1_off))

    idx_size = 4 if index_format == 1 else 2
    idx_code = "<I" if index_format == 1 else "<H"
    submeshes = []
    for sm in parsed.get("m_SubMeshes") or []:
        if not isinstance(sm, dict):
            continue
        first_byte = int(sm.get("firstByte", 0))
        count = int(sm.get("indexCount", 0))
        base_v = int(sm.get("baseVertex", 0))
        indices = [
            struct.unpack_from(idx_code, ib_bytes, first_byte + k * idx_size)[0] + base_v
            for k in range(count)
        ]
        submeshes.append({
            "indexCount": count,
            "triangleCount": count // 3,
            "indices": indices,
        })

    return {
        "name": name,
        "vertexCount": vertex_count,
        "stride": stride,
        "positions": positions,
        "normals": normals,
        "tangents": tangents,
        "uv0": uv0,
        "uv1": uv1,
        "submeshes": submeshes,
    }


def write_obj_from_decoded_mesh(decoded: dict[str, Any], obj_path: Path) -> None:
    """Write a multi-submesh Wavefront .obj (preserving Unity coordinate space & groups)."""
    obj_path.parent.mkdir(parents=True, exist_ok=True)
    lines: list[str] = [f"# Decoded from Unity YAML Mesh: {decoded['name']}"]
    for x, y, z in decoded["positions"]:
        lines.append(f"v {x:.6f} {y:.6f} {z:.6f}")
    for u, v in decoded["uv0"]:
        lines.append(f"vt {u:.6f} {v:.6f}")
    for nx, ny, nz in decoded["normals"]:
        lines.append(f"vn {nx:.6f} {ny:.6f} {nz:.6f}")
    has_uv = len(decoded["uv0"]) == decoded["vertexCount"]
    has_nrm = len(decoded["normals"]) == decoded["vertexCount"]
    for si, sm in enumerate(decoded["submeshes"]):
        lines.append(f"g submesh_{si}")
        lines.append(f"usemtl mat_{si}")
        inds = sm["indices"]
        for t in range(0, len(inds) - 2, 3):
            a, b, c = inds[t] + 1, inds[t + 1] + 1, inds[t + 2] + 1
            if has_uv and has_nrm:
                lines.append(f"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}")
            elif has_uv:
                lines.append(f"f {a}/{a} {b}/{b} {c}/{c}")
            elif has_nrm:
                lines.append(f"f {a}//{a} {b}//{b} {c}//{c}")
            else:
                lines.append(f"f {a} {b} {c}")
    obj_path.write_text("\n".join(lines) + "\n", encoding="utf-8")


# ---------------------------------------------------------------------------
# 8. TerrainInfo binary grid summary
# ---------------------------------------------------------------------------

def parse_terrain_info(bytes_path: Path) -> dict[str, Any]:
    data = bytes_path.read_bytes()
    xmax, zmax, ox, oz = struct.unpack_from("<4i", data, 0)
    expected = 16 + xmax * zmax * 7
    if len(data) != expected:
        raise ValueError(f"Unexpected TerrainInfo size {len(data)} != {expected}")
    states: dict[int, int] = {}
    h_min = math.inf
    h_max = -math.inf
    walkable = 0
    off = 16
    for _ in range(xmax * zmax):
        st = data[off]
        h_raw = struct.unpack_from("<i", data, off + 3)[0]
        off += 7
        states[st] = states.get(st, 0) + 1
        if st != 0 and h_raw > 0:
            walkable += 1
            hm = h_raw * 0.001
            if hm < h_min:
                h_min = hm
            if hm > h_max:
                h_max = hm
    return {
        "sourcePath": "Assets/StreamingAssets/TerrainInfo/C-ZhuoXian_TaoYuan.bytes",
        "xMax": xmax,
        "zMax": zmax,
        "offsetX": ox,
        "offsetZ": oz,
        "cellSize": 1.0,
        "heightScale": 0.001,
        "walkableCells": walkable,
        "stateCounts": {str(k): v for k, v in sorted(states.items())},
        "minWalkableHeight": round(h_min, 3) if walkable else 0.0,
        "maxWalkableHeight": round(h_max, 3) if walkable else 0.0,
    }


# ---------------------------------------------------------------------------
# Main orchestrator
# ---------------------------------------------------------------------------

def run_offline_export(
    jws2_client: Path,
    scene_json_path: Path,
    out_extras_path: Path,
    data_out_dir: Path | None = None,
    luts_out_dir: Path | None = None,
    speedtree_out_dir: Path | None = None,
) -> dict[str, Any]:
    scene_doc = json.loads(scene_json_path.read_text(encoding="utf-8"))
    scene_nodes = scene_doc.get("nodes") or []

    # Targeted GUID index: scans ONLY the folders TaoYuan references (<1s!)
    guid_index = TargetedGuidIndex(jws2_client)
    for sub in (
        "Assets/Scenes/GameScenes/C-ZhuoXian_TaoYuan",
        "Assets/GameLevels/Levels/ReflectionProbe",
        "Assets/GameLevels/Levels/Sky",
        "Assets/GameLevels/Levels/ScenesObj/C-HuangJin",
        "Assets/GameLevels/Raw/BillBoard",
        "Assets/GameLevels/Raw/Fbx/SpeedTreeMesh",
        "Assets/PsEffect/Projects/Public/SceneEffect",
        "Assets/Actor/Senceobj",
    ):
        guid_index.scan_subtree(sub)

    scene_unity = jws2_client / "Assets/Scenes/GameScenes/C-ZhuoXian_TaoYuan.unity"
    docs = split_unity_yaml_docs(scene_unity.read_text(encoding="utf-8", errors="replace"))
    go_paths = build_scene_fileid_paths(docs, guid_index)

    global_params = extract_global_params(docs, jws2_client, guid_index, go_paths)
    mesh_painters = extract_mesh_painters(jws2_client, scene_nodes)
    billboards = extract_billboards(jws2_client, scene_nodes)
    scene_detail = extract_scene_detail(docs, go_paths)
    particles = extract_scene_particles(jws2_client, scene_nodes, guid_index)
    skinned_props = extract_skinned_props(jws2_client, scene_nodes, guid_index)

    # Decode SpeedTree .asset meshes referenced in scene.json
    st_paths = sorted({
        n["mesh"]["path"]
        for n in scene_nodes
        if n.get("mesh") and (n["mesh"].get("path") or "").lower().endswith(".asset")
    })
    speedtree_out: list[dict[str, Any]] = []
    for sp in st_paths:
        src = jws2_client / sp
        if not src.is_file():
            continue
        decoded = decode_unity_yaml_mesh(src)
        entry = {
            "sourcePath": sp,
            "name": decoded["name"],
            "vertexCount": decoded["vertexCount"],
            "subMeshCount": len(decoded["submeshes"]),
            "triangleCounts": [sm["triangleCount"] for sm in decoded["submeshes"]],
            "hasNormals": len(decoded["normals"]) == decoded["vertexCount"],
            "hasTangents": len(decoded["tangents"]) == decoded["vertexCount"],
            "hasUV0": len(decoded["uv0"]) == decoded["vertexCount"],
            "hasUV1": len(decoded["uv1"]) == decoded["vertexCount"],
        }
        if speedtree_out_dir is not None:
            obj_file = speedtree_out_dir / f"{decoded['name']}.obj"
            write_obj_from_decoded_mesh(decoded, obj_file)
            entry["objFile"] = obj_file.name
        speedtree_out.append(entry)

    # TerrainInfo walkable grid
    ti_src = jws2_client / "Assets/StreamingAssets/TerrainInfo/C-ZhuoXian_TaoYuan.bytes"
    terrain_info = parse_terrain_info(ti_src) if ti_src.is_file() else {}

    result = {
        "schemaVersion": 2,
        "scenePath": "Assets/Scenes/GameScenes/C-ZhuoXian_TaoYuan.unity",
        "globalParams": global_params,
        "meshPainters": mesh_painters,
        "billboards": billboards,
        "sceneDetail": scene_detail,
        "particles": particles,
        "skinnedProps": skinned_props,
        "speedTreeMeshes": speedtree_out,
        "terrainInfo": terrain_info,
    }

    out_extras_path.parent.mkdir(parents=True, exist_ok=True)
    out_extras_path.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")

    # Optionally stage tracked runtime data & Lut0..5 textures into SanGuoXEngine/Assets/
    if data_out_dir is not None:
        data_out_dir.mkdir(parents=True, exist_ok=True)
        # Compact runtime preset bundle (GlobalParamSetter + MeshPainter + Billboards + SceneDetail + TerrainInfo)
        runtime_bundle = {
            "schemaVersion": 2,
            "globalParams": global_params,
            "meshPainters": mesh_painters,
            "billboardTemplates": billboards["templates"],
            "sceneDetail": scene_detail,
            "terrainInfo": terrain_info,
        }
        (data_out_dir / "TaoYuanScenePresets.json").write_text(
            json.dumps(runtime_bundle, ensure_ascii=False, indent=2), encoding="utf-8"
        )
        if ti_src.is_file():
            shutil.copyfile(ti_src, data_out_dir / "TaoYuanTerrainGrid.bytes")

    if luts_out_dir is not None:
        luts_out_dir.mkdir(parents=True, exist_ok=True)
        lut_dir = jws2_client / "Assets/Scenes/GameScenes/C-ZhuoXian_TaoYuan"
        for i in range(6):
            src_lut = lut_dir / f"C-ZhuoXian_TaoYuan_Lut{i}.png"
            if src_lut.is_file():
                shutil.copyfile(src_lut, luts_out_dir / src_lut.name)

    return result


def main(argv=None) -> int:
    cfg = json.loads((HERE / "config.json").read_text(encoding="utf-8"))
    parser = argparse.ArgumentParser(description="Offline TaoYuan scene v2 supplemental exporter (S0.2).")
    parser.add_argument("--jws2-client", default=cfg["jws2_client"])
    parser.add_argument("--scene-json", default=str(REPO_ROOT / "Export/scene/scene.json"))
    parser.add_argument("--out", default=str(REPO_ROOT / "Export/scene/scene-v2-extras.json"))
    parser.add_argument("--data-dir", default=str(REPO_ROOT / "Assets/Data/TaoYuan"))
    parser.add_argument("--luts-dir", default=str(REPO_ROOT / "Assets/Scene/Textures/Luts"))
    parser.add_argument("--speedtree-dir", default=str(REPO_ROOT / "Export/scene/speedtree"))
    args = parser.parse_args(argv)

    res = run_offline_export(
        jws2_client=Path(args.jws2_client),
        scene_json_path=Path(args.scene_json),
        out_extras_path=Path(args.out),
        data_out_dir=Path(args.data_dir) if args.data_dir else None,
        luts_out_dir=Path(args.luts_dir) if args.luts_dir else None,
        speedtree_out_dir=Path(args.speedtree_dir) if args.speedtree_dir else None,
    )
    print(
        f"[S0.2 offline export] presets={len(res['globalParams']['presets'])}, "
        f"meshPainters={len(res['meshPainters'])}, "
        f"billboards={res['billboards']['instanceCount']} ({res['billboards']['templateCount']} templates), "
        f"optimizeObjs={len(res['sceneDetail'].get('optimizeObjects', []))}, "
        f"particles={res['particles']['resolvedFromPrefabs']}/{res['particles']['total']}, "
        f"skinnedProps={len(res['skinnedProps'])}, "
        f"speedTrees={len(res['speedTreeMeshes'])}, "
        f"walkableCells={res['terrainInfo'].get('walkableCells', 0)}"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
