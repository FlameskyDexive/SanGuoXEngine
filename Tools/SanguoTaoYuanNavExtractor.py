"""Read-only extractor for jws2 ZhuoXian_TaoYuan.unity collision bounds & air walls.

Outputs deterministic JSON to SanGuoXEngine/Assets/Data/TaoYuan/TaoYuanNavCollision.json
without modifying anything inside F:/jws2/client.
"""
from __future__ import annotations

import json
import math
import pathlib
import re

UNITY_SCENE = pathlib.Path(r"F:/jws2/client/Assets/GameLevels/Scenes/C-Huangjin/Map/ZhuoXian_TaoYuan.unity")
OUT_JSON = pathlib.Path(r"d:/Engine/XEngine/SanGuoXEngine/Assets/Data/TaoYuan/TaoYuanNavCollision.json")


def q_mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (
        aw * bx + ax * bw + ay * bz - az * by,
        aw * by - ax * bz + ay * bw + az * bx,
        aw * bz + ax * by - ay * bx + az * bw,
        aw * bw - ax * bx - ay * by - az * bz,
    )


def q_rot(q, v):
    x, y, z, w = q
    vx, vy, vz = v
    tx = 2.0 * (y * vz - z * vy)
    ty = 2.0 * (z * vx - x * vz)
    tz = 2.0 * (x * vy - y * vx)
    return (
        vx + w * tx + (y * tz - z * ty),
        vy + w * ty + (z * tx - x * tz),
        vz + w * tz + (x * ty - y * tx),
    )


def extract():
    txt = UNITY_SCENE.read_text(encoding="utf-8", errors="ignore")
    docs = {}
    for m in re.finditer(r"--- !u!(\d+) &(\d+)[^\n]*\n(.*?)(?=\n--- !u!|\Z)", txt, re.S):
        docs[m.group(2)] = (m.group(1), m.group(3))

    def go_name(gid):
        info = docs.get(gid)
        if not info:
            return "?"
        nm = re.search(r"m_Name: ([^\r\n]*)", info[1])
        return nm.group(1).strip() if nm else "?"

    def get_tf(tid):
        info = docs.get(tid)
        if not info:
            return None
        b = info[1]
        g = re.search(r"m_GameObject: \{fileID: (\d+)\}", b)
        p = re.search(r"m_LocalPosition: \{x: ([-\d\.eE]+), y: ([-\d\.eE]+), z: ([-\d\.eE]+)\}", b)
        r = re.search(r"m_LocalRotation: \{x: ([-\d\.eE]+), y: ([-\d\.eE]+), z: ([-\d\.eE]+), w: ([-\d\.eE]+)\}", b)
        s = re.search(r"m_LocalScale: \{x: ([-\d\.eE]+), y: ([-\d\.eE]+), z: ([-\d\.eE]+)\}", b)
        f = re.search(r"m_Father: \{fileID: (\d+)\}", b)
        if not (g and p and r and s and f):
            return None
        return (
            g.group(1),
            tuple(float(x) for x in p.groups()),
            tuple(float(x) for x in r.groups()),
            tuple(float(x) for x in s.groups()),
            f.group(1),
        )

    go_to_tf = {}
    for fid, (cid, b) in docs.items():
        if cid == "4":
            g = re.search(r"m_GameObject: \{fileID: (\d+)\}", b)
            if g:
                go_to_tf[g.group(1)] = fid

    def world_trs(tid):
        chain = []
        while tid and tid != "0" and tid in docs:
            t = get_tf(tid)
            if not t:
                break
            chain.append(t)
            tid = t[4]
        chain.reverse()
        pos = (0.0, 0.0, 0.0)
        rot = (0.0, 0.0, 0.0, 1.0)
        scl = (1.0, 1.0, 1.0)
        for _, lp, lr, ls, _ in chain:
            sp = (lp[0] * scl[0], lp[1] * scl[1], lp[2] * scl[2])
            rp = q_rot(rot, sp)
            pos = (pos[0] + rp[0], pos[1] + rp[1], pos[2] + rp[2])
            rot = q_mul(rot, lr)
            scl = (scl[0] * ls[0], scl[1] * ls[1], scl[2] * ls[2])
        # Normalize quaternion
        mag = math.sqrt(sum(c * c for c in rot)) or 1.0
        rot = tuple(c / mag for c in rot)
        return pos, rot, scl

    # NavMeshSettings from scene
    nav_m = re.search(r"NavMeshSettings:.*?m_BuildSettings:(.*?)(?=\n  m_NavMeshData:)", txt, re.S)
    build_settings = {
        "agentRadius": 0.13,
        "agentHeight": 3.02,
        "agentMaxSlope": 60.0,
        "agentMaxClimb": 1.75,
        "cellSize": 0.043333333,
    }
    if nav_m:
        blk = nav_m.group(1)
        for key, yaml_k in [
            ("agentRadius", "agentRadius"),
            ("agentHeight", "agentHeight"),
            ("agentMaxSlope", "agentSlope"),
            ("agentMaxClimb", "agentClimb"),
            ("cellSize", "cellSize"),
        ]:
            km = re.search(rf"{yaml_k}: ([-\d\.eE]+)", blk)
            if km:
                build_settings[key] = float(km.group(1))

    mesh_colliders = []
    for fid, (cid, b) in docs.items():
        if cid == "64":
            mm = re.search(r"m_Mesh: \{fileID: (\d+), guid: ([0-9a-f]+)", b)
            en = re.search(r"m_Enabled: (\d)", b)
            mesh_colliders.append({
                "unityFileId": fid,
                "enabled": en.group(1) == "1" if en else True,
                "meshFileId": mm.group(1) if mm else "",
                "meshGuid": mm.group(2) if mm else "",
            })

    air_walls = []
    for fid, (cid, b) in docs.items():
        if cid == "65":
            gid = re.search(r"m_GameObject: \{fileID: (\d+)\}", b).group(1)
            en = re.search(r"m_Enabled: (\d)", b).group(1) == "1"
            trig = re.search(r"m_IsTrigger: (\d)", b).group(1) == "1"
            sz = tuple(float(x) for x in re.search(r"m_Size: \{x: ([-\d\.eE]+), y: ([-\d\.eE]+), z: ([-\d\.eE]+)\}", b).groups())
            ct = tuple(float(x) for x in re.search(r"m_Center: \{x: ([-\d\.eE]+), y: ([-\d\.eE]+), z: ([-\d\.eE]+)\}", b).groups())
            tid = go_to_tf.get(gid)
            pos, rot, scl = world_trs(tid) if tid else ((0, 0, 0), (0, 0, 0, 1), (1, 1, 1))
            air_walls.append({
                "name": go_name(gid),
                "enabled": en,
                "isTrigger": trig,
                "worldPosition": [round(x, 5) for x in pos],
                "worldRotation": [round(x, 6) for x in rot],
                "worldScale": [round(x, 5) for x in scl],
                "center": [round(x, 5) for x in ct],
                "size": [round(x, 5) for x in sz],
            })
    air_walls.sort(key=lambda w: w["name"])

    payload = {
        "sourceScene": "Assets/GameLevels/Scenes/C-Huangjin/Map/ZhuoXian_TaoYuan.unity",
        "unityBuildSettings": build_settings,
        "meshColliders": mesh_colliders,
        "airWalls": air_walls,
    }
    OUT_JSON.parent.mkdir(parents=True, exist_ok=True)
    OUT_JSON.write_text(json.dumps(payload, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"Wrote {OUT_JSON}: {len(mesh_colliders)} meshColliders, {len(air_walls)} airWalls")


if __name__ == "__main__":
    extract()
