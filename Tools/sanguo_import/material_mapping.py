# -*- coding: utf-8 -*-
"""Unity material to XEngine `Default/Standard` / `Default/StandardAnisotropic` property set.

Input is one material record as `Tools/unity_export/scripts/export_heroes.csx` writes it. The
result is data only: which engine shader, which engine properties with which values (textures named
by their Unity guid; the import resolves them to files), and an emission description. Texture
properties that Unity samples but XEngine's Standard has no slot for are listed in `notes`, so the
differences are recorded rather than silently dropped.

Formulas and why they hold are in `docs/evidence/m1/heroes.md`:
  _SurfaceTex  R = 1 - AO(_M_Alpha.G)   G = 1 - smoothness(_M_Alpha.A)   B = metallic(_M_Alpha.R)
  _MainColor   linear(_Color)              XEngine colours are linear by default, Unity's are sRGB-authored
  emission     linear(_EmissionColor) * _EmissionScale * mask  (see texture_math.emission_recipe)
"""

from __future__ import annotations

from sanguo_import import texture_math

# jws2 character shader -> custom commercial XEngine character shader (Node S3.1).
SHADER_MAP = {
    "Standards/S_Standard_Hero": "Sanguo/Hero",
    "Standards/S_Standard_Hero_FlowLight1": "Sanguo/Hero",
    "Standards/S_Standard_Hero_Dissolve": "Sanguo/Hero",
    "Standards/S_Standard_Skin": "Sanguo/Skin",
    "Standards/S_Standard_Monster": "Sanguo/Monster",
    "Standards/S_Standard_Monster_Advance": "Sanguo/Monster",
    "Standards/S_Standard_Monster_GPUSkinning": "Sanguo/MonsterGpuSkinning",
    "Standards/S_Standard_Hair": "Sanguo/Hair",
    "Standards/S_Standard_Hair_FlowLight1": "Sanguo/Hair",
}

HERO_CUSTOM_SHADER_PATHS = {
    "Sanguo/Hero": "Shaders/SanguoHero.shader",
    "Sanguo/Skin": "Shaders/SanguoSkin.shader",
    "Sanguo/Hair": "Shaders/SanguoHair.shader",
    "Sanguo/Monster": "Shaders/SanguoMonster.shader",
    "Sanguo/MonsterGpuSkinning": "Shaders/SanguoMonsterGpuSkinning.shader",
}

_WHITE = (1.0, 1.0, 1.0)


def _properties_by_name(material):
    """{name: value} out of either property shape: export_heroes.csx writes a list of
    {name, type, value} records, export_scene_assets.csx a {name: {type, value}} object."""
    properties = material.get("properties", {})
    if isinstance(properties, dict):
        # Scalar records carry "value"; TexEnv records are {type, texture, texturePath, scale,
        # offset} — the same keys the hero export puts inside "value", so pass the record itself.
        return {name: record.get("value", record) if isinstance(record, dict) else record
                for name, record in properties.items() if record is not None}
    return {p["name"]: p["value"] for p in properties if p.get("value") is not None}


def _texture_guid(props, name):
    """The Unity guid bound to a texture property, or None when no texture is bound."""
    value = props.get(name)
    return value.get("texture") if value else None


def _is_white(color):
    return all(abs(component - 1.0) < 1e-5 for component in color[:3])


def _enabled(props, keywords, toggle_name, keyword):
    return bool(props.get(toggle_name, 0.0)) or keyword in keywords


def _reflection_metadata(props):
    """Describe the Unity reflection source so the native importer can bind it later.

    XEngine's current material schema has no cubemap slot, so the importer must keep this
    information in the manifest instead of dropping it or pretending that a 2D texture was
    imported.  ``guid`` is present only for an actual Unity Cubemap.  A missing or non-cubemap
    slot still records that the scene IBL fallback is the intended runtime source.
    """
    value = props.get("_Unity_SpecCube")
    if not value or not value.get("texture"):
        return None
    kind = value.get("textureKind") or "Texture2D"
    return {
        "source": "UnityMaterialCubemap" if kind == "Cubemap" else "UnityMaterialTexture",
        "guid": value.get("texture") if kind == "Cubemap" else None,
        "textureKind": kind,
        "fallback": "SceneIBL",
        "binding": "pending-engine-ibl",
    }


def map_material(material):
    """Maps one exported Unity material record; see the module docstring for the result's shape."""
    shader_name = material.get("shader")
    props = _properties_by_name(material)
    keywords = set(material.get("keywords", []))
    notes = []

    engine_shader = SHADER_MAP.get(shader_name)
    if engine_shader is None:
        engine_shader = "Standard"
        notes.append(f"shader {shader_name!r} has no mapping; Default/Standard stands in")

    properties = {}

    base = props.get("_MainTex")
    if base:
        if base.get("texture"):
            properties["_MainTex"] = base["texture"]
        if tuple(base.get("scale", (1.0, 1.0))) != (1.0, 1.0):
            properties["_Tiling"] = list(base["scale"])
        if tuple(base.get("offset", (0.0, 0.0))) != (0.0, 0.0):
            properties["_Offset"] = list(base["offset"])

    color = props.get("_Color")
    if color is not None and not _is_white(color):
        linear = texture_math.srgb_to_linear(color[:3])
        properties["_MainColor"] = [float(linear[0]), float(linear[1]), float(linear[2]), float(color[3])]

    normal = _texture_guid(props, "_BumpMap")
    if normal:
        properties["_NormalTex"] = normal

    surface = _texture_guid(props, "_MetallicGlossMap")
    if surface:
        properties["_SurfaceTex"] = surface
    else:
        # Every jws2 character shader samples _MetallicGlossMap unconditionally; unbound, Unity
        # hands it the "white" default: metallic 1, smoothness 1, no occlusion.
        notes.append("no _MetallicGlossMap bound: Unity samples the white default (fully metallic, fully smooth)")
        properties["_SurfaceTex"] = None

    # jws2's character shaders only cut holes when _ALPHATEST_ON is set; the hair shader always does.
    alpha_test = "_ALPHATEST_ON" in keywords or engine_shader in ("StandardAnisotropic", "Sanguo/Hair")
    if alpha_test:
        if engine_shader == "Sanguo/Hair":
            properties["_Cutoff"] = float(props.get("_Cutoff", 0.65))
        else:
            properties["_AlphaCutoff"] = float(props.get("_Cutoff", 0.5))
            properties["_AlphaClip"] = 1.0
    elif engine_shader in ("Standard", "Sanguo/Hero", "Sanguo/Monster", "Sanguo/MonsterGpuSkinning"):
        properties["_AlphaClip"] = 0.0

    if "_Cull" in props:
        properties["_Cull"] = int(props["_Cull"])
    elif engine_shader in ("StandardAnisotropic", "Sanguo/Hair"):
        properties["_Cull"] = 0

    if "_DarkFaceIntensity" in props:
        properties["_DarkFaceIntensity"] = float(props["_DarkFaceIntensity"])

    if engine_shader == "Sanguo/Skin":
        sss_lut = _texture_guid(props, "_SSSLUT")
        if sss_lut:
            properties["_SSSLUT"] = sss_lut
        if "_SkinLightScale" in props:
            properties["_SkinLightScale"] = float(props["_SkinLightScale"])
        if "_SkinNl" in props:
            properties["_SkinNl"] = float(props["_SkinNl"])

    if engine_shader == "Sanguo/Hair":
        for k in ("_HighlightPosition", "_HighlightStrength", "_HighlightExponent",
                  "_HighlightPosition2", "_HighlightStrength2", "_HighlightExponent2", "_Noise"):
            if k in props:
                properties[k] = float(props[k])
        for ck in ("_SpecularColor1", "_SpecularColor2"):
            cval = props.get(ck)
            if cval is not None:
                lin = texture_math.srgb_to_linear(cval[:3])
                properties[ck] = [float(lin[0]), float(lin[1]), float(lin[2]), float(cval[3])]

    if _enabled(props, keywords, "_RimLight", "_RIMLIGHT_ON"):
        if "_RimWidth" in props:
            properties["_RimWidth"] = float(props["_RimWidth"])
        if "_RimShadeWidth" in props:
            properties["_RimShadeWidth"] = float(props["_RimShadeWidth"])
        rim_c = props.get("_RimLightColor")
        if rim_c is not None:
            lin = texture_math.srgb_to_linear(rim_c[:3])
            properties["_RimLightColor"] = [float(lin[0]), float(lin[1]), float(lin[2]), float(rim_c[3])]

    if _enabled(props, keywords, "_EffectToggle", "_EFFECTTOGGLE_ON") and engine_shader == "Sanguo/Hero":
        properties["_FlowIntensity"] = 1.0

    emission = None
    recipe = texture_math.emission_recipe(props.get("_EmissionColor", (0.0, 0.0, 0.0, 1.0)), props.get("_EmissionScale", 0.0))
    if recipe is not None:
        emission = {"maskTexture": surface, "recipe": recipe}
        properties["_EmissionIntensity"] = recipe["intensity"]
        properties["_EmissionScale"] = float(props.get("_EmissionScale", 1.0))
        notes.append("emission pulse replaced by its mean")

    if float(props.get("_PassColor", 0.0) or 0.0) != 0.0:
        notes.append("dye recolouring is not reproduced")
    reflection = _reflection_metadata(props)
    if reflection is not None:
        spec_cube = props.get("_Unity_SpecCube")
        if spec_cube.get("textureKind") == "Cubemap":
            notes.append("per-material reflection cubemap replaced by the scene's image-based lighting "
                         "(Unity Cubemap GUID recorded; runtime binding is not reproduced)")
        else:
            notes.append("per-material reflection cubemap replaced by the scene's image-based lighting")

    return {"shader": engine_shader, "shaderPath": HERO_CUSTOM_SHADER_PATHS.get(engine_shader),
            "properties": properties, "emission": emission,
            "notes": notes, "reflection": reflection}


# jws2 桃园 scene shader -> XEngine built-in shader that stands in for it. The Scene family shares
# the hero shaders' texture slots (_MainTex / _BumpMap / _MetallicGlossMap / _EmissionMap), so the
# same property mapping applies; wind, wetness and snow layers are recorded as degraded.
SCENE_SHADER_MAP = {
    "Standards/S_Standard_Scene": "Sanguo/Scene",
    "Standards/S_Standard_Scene_Lod1": "Sanguo/Scene",
    "Standards/S_Standard_Scene_Lod2": "Sanguo/Scene",
    "Standards/S_Standard_Scene_Monster": "Sanguo/Scene",
    # Animated flipbook of distant soldiers (598 instances, Node S2.6).
    "Standards/S_Standard_Sequence": "Sanguo/Sequence",
    "Standards/S_Standard_Scene_Grass": "Sanguo/ScenePlant",
    "Standards/S_Standard_Scene_Plant": "Sanguo/ScenePlant",
    "Standards/S_Standard_Scene_PBR_Plant": "Sanguo/ScenePlant",
    # Native 16-cell 4x4 terrain atlas shader (Node S2.3).
    "Standards/S_Standard_TerrainAtla": "Sanguo/TerrainAtlas",
    # Native 8-angle cylindrical billboard shader (Node S2.5).
    "Unlit/BillBoard": "Sanguo/BillBoard",
    # Native refraction/foam/Fresnel river water & 2-layer waterfall shaders (Node S2.6).
    "FX/TKWater": "Sanguo/TKWater",
    "Effects/S_WaterFall": "Sanguo/WaterFall2",
    "Effects/S_WaterFall2": "Sanguo/WaterFall2",
    "Effects/Scenes/S_WaterFall2": "Sanguo/WaterFall2",
    # Native TaoYuan scene VFX & particle shaders (Node S2.7).
    "Effects/S_Cj_Fire_01": "Sanguo/CjFire01",
    "Effects/Scenes/S_Smoke_01": "Sanguo/Smoke01",
    "Effects/S_Add": "Sanguo/EffectAdd",
    "Effects/Particles/Additive": "Sanguo/EffectAdd",
    "Effects/S_Alpha": "Sanguo/EffectAlpha",
    "Effects/Scenes/S_Alpha": "Sanguo/EffectAlpha",
    "Effects/Scenes/S_Base_Alpha": "Sanguo/EffectAlpha",
    "Effects/Particles/Alpha Blended": "Sanguo/EffectAlpha",
    "Effects/S_Point_01": "Sanguo/Point01",
    "Effects/S_Distort_add": "Sanguo/DistortAdd",
}

SCENE_CUSTOM_SHADER_PATHS = {
    "Sanguo/TerrainAtlas": "Shaders/SanguoTerrainAtlas.shader",
    "Sanguo/Scene": "Shaders/SanguoScene.shader",
    "Sanguo/ScenePlant": "Shaders/SanguoScenePlant.shader",
    "Sanguo/BillBoard": "Shaders/SanguoBillBoard.shader",
    "Sanguo/TKWater": "Shaders/SanguoTKWater.shader",
    "Sanguo/WaterFall2": "Shaders/SanguoWaterFall2.shader",
    "Sanguo/Sequence": "Shaders/SanguoSequence.shader",
    "Sanguo/CjFire01": "Shaders/SanguoCjFire01.shader",
    "Sanguo/Smoke01": "Shaders/SanguoSmoke01.shader",
    "Sanguo/EffectAdd": "Shaders/SanguoEffectAdd.shader",
    "Sanguo/EffectAlpha": "Shaders/SanguoEffectAlpha.shader",
    "Sanguo/Point01": "Shaders/SanguoPoint01.shader",
    "Sanguo/DistortAdd": "Shaders/SanguoDistortAdd.shader",
}

OPAQUE_SCENE_BACKFACE_SHADERS = frozenset({
    "Standards/S_Standard_Scene",
    "Standards/S_Standard_Scene_Lod1",
    "Standards/S_Standard_Scene_Lod2",
})


def map_scene_material(material):
    """Maps one 桃园 scene material (as export_scene_assets.csx writes it) to engine properties.

    Returns {"shader", "properties", "emission", "notes", "sequence"} where `shader` is "Standard"
    or "Skybox" (the builder treats the sky node specially) and `sequence` describes the flipbook
    frame crop for the two Sequence materials (None otherwise).
    """
    shader_name = material.get("shader")
    engine_shader = SCENE_SHADER_MAP.get(shader_name)
    if engine_shader is None:
        raise ValueError(f"scene shader {shader_name!r} has no mapping (effects belong to M5)")

    props = _properties_by_name(material)
    keywords = set(material.get("keywords", []))
    notes = []

    if engine_shader == "Skybox":
        texture = _texture_guid(props, "_Tex")
        if texture is None:
            raise ValueError("the skybox material binds no _Tex")
        notes.append(f"exposure {_Exposure(props)} and rotation {_Rotation(props)} are not reproduced "
                     "(the engine samples the panorama directly)")
        return {"shader": "Skybox", "shaderPath": None, "properties": {"_MainTex": texture, "_MainColor": _Tint(props)},
                "emission": None, "notes": notes, "sequence": None}

    if engine_shader == "Sanguo/TerrainAtlas":
        t_props = {}
        for tex_key in ("_MainTex", "_BumpMap", "_IndexTex", "_BlendTex"):
            tex_guid = _texture_guid(props, tex_key)
            if tex_guid:
                t_props[tex_key] = tex_guid
        color = props.get("_Color")
        if color is not None:
            linear = texture_math.srgb_to_linear(color[:3])
            t_props["_Color"] = [float(linear[0]), float(linear[1]), float(linear[2]), float(color[3])]
        block_params = props.get("_BlockParams")
        if isinstance(block_params, (list, tuple)) and len(block_params) == 4:
            t_props["_BlockParams"] = [float(v) for v in block_params]
        if "_ReflectionMultiplier" in props:
            t_props["_ReflectionMultiplier"] = float(props["_ReflectionMultiplier"])
        if "_SpecularRange" in props:
            t_props["_SpecularRange"] = float(props["_SpecularRange"])
        if "_SpecularScale" in props:
            t_props["_SpecularScale"] = float(props["_SpecularScale"])
        return {
            "shader": engine_shader,
            "shaderPath": SCENE_CUSTOM_SHADER_PATHS[engine_shader],
            "properties": t_props,
            "emission": None,
            "notes": notes,
            "sequence": None,
        }

    if engine_shader == "Sanguo/Sequence":
        seq_props = {}
        main = _texture_guid(props, "_MainTex")
        if main:
            seq_props["_MainTex"] = main
        seq_props["_Width"] = float(props.get("_Width", 4.0))
        seq_props["_Height"] = float(props.get("_Height", 4.0))
        seq_props["_StartIndex"] = float(props.get("_StartIndex", 0.0))
        seq_props["_EndIndex"] = float(props.get("_EndIndex", 15.0))
        seq_props["_Speed"] = float(props.get("_Speed", 12.0))
        seq_props["_Offset"] = float(props.get("_Offset", 0.0))
        return {
            "shader": "Sanguo/Sequence",
            "shaderPath": SCENE_CUSTOM_SHADER_PATHS["Sanguo/Sequence"],
            "properties": seq_props,
            "emission": None,
            "notes": notes,
            "sequence": None,
        }

    if engine_shader == "Sanguo/TKWater":
        w_props = {}
        for tex_key in ("_BumpMap", "_FoamTex", "_WaveTex", "_DepthTex"):
            tex_guid = _texture_guid(props, tex_key)
            if tex_guid:
                w_props[tex_key] = tex_guid
        for col_key in ("_Color", "_LOD0Color", "_FoamColor", "_Specular"):
            c = props.get(col_key)
            if c is not None:
                lin = texture_math.srgb_to_linear(c[:3])
                w_props[col_key] = [float(lin[0]), float(lin[1]), float(lin[2]), float(c[3])]
        for f_key in ("_Gloss", "_WaveRefraction", "_WavesTiling", "_LargeWavesSpeed", "_MediumWavesSpeed",
                      "_BumpScale2", "_CubeBlur", "_ReflectionIntensity", "_ReflectionPow",
                      "_DepthValue", "_DepthValueFade", "_InterSectionFoamDepth", "_InterSectionWaveSpeed"):
            if f_key in props:
                w_props[f_key] = float(props[f_key])
        return {
            "shader": "Sanguo/TKWater",
            "shaderPath": SCENE_CUSTOM_SHADER_PATHS["Sanguo/TKWater"],
            "properties": w_props,
            "emission": None,
            "notes": notes,
            "sequence": None,
        }

    if engine_shader == "Sanguo/WaterFall2":
        wf_props = {}
        for tex_key, dst_key in (("_Tex1", "_Tex1"), ("_Tex", "_Tex1"), ("_Tex2", "_Tex2"),
                                 ("_Tex_Noise", "_Tex_Noise"), ("_Mask", "_Mask")):
            tex_guid = _texture_guid(props, tex_key)
            if tex_guid and dst_key not in wf_props:
                wf_props[dst_key] = tex_guid
        for col_key in ("_Color1", "_Color2"):
            c = props.get(col_key)
            if c is not None:
                lin = texture_math.srgb_to_linear(c[:3])
                wf_props[col_key] = [float(lin[0]), float(lin[1]), float(lin[2]), float(c[3])]
        for f_key in ("_U1", "_V1", "_Alpha1", "_U2", "_V2", "_Alpha2",
                      "_U_Noise", "_V_Noise", "_Noise_Intensity", "_Culled"):
            if f_key in props:
                wf_props[f_key] = float(props[f_key])
        return {
            "shader": "Sanguo/WaterFall2",
            "shaderPath": SCENE_CUSTOM_SHADER_PATHS["Sanguo/WaterFall2"],
            "properties": wf_props,
            "emission": None,
            "notes": notes,
            "sequence": None,
        }

    if engine_shader in ("Sanguo/CjFire01", "Sanguo/Smoke01", "Sanguo/EffectAdd",
                         "Sanguo/EffectAlpha", "Sanguo/Point01", "Sanguo/DistortAdd"):
        fx_props = {}
        main_guid = (_texture_guid(props, "_MainTex") or _texture_guid(props, "_Tex")
                     or _texture_guid(props, "_Tex1") or _texture_guid(props, "_BaseMap"))
        if main_guid:
            fx_props["_MainTex"] = main_guid
        noise_guid = _texture_guid(props, "_NoiseTex") or _texture_guid(props, "_Tex_Noise")
        if noise_guid and engine_shader in ("Sanguo/CjFire01", "Sanguo/Smoke01"):
            fx_props["_NoiseTex"] = noise_guid
        mask_guid = _texture_guid(props, "_MaskTex") or _texture_guid(props, "_Mask")
        if mask_guid and engine_shader != "Sanguo/Point01":
            fx_props["_MaskTex"] = mask_guid
        tint = props.get("_TintColor") or props.get("_Color") or props.get("_Color1")
        if tint is not None:
            lin = texture_math.srgb_to_linear(tint[:3])
            fx_props["_TintColor"] = [float(lin[0]), float(lin[1]), float(lin[2]), float(tint[3])]
        if engine_shader in ("Sanguo/CjFire01", "Sanguo/EffectAdd", "Sanguo/EffectAlpha", "Sanguo/Point01"):
            for k in ("_Intensity", "_Bright", "_Alpha"):
                if k in props:
                    fx_props["_Intensity"] = float(props[k])
                    break
        if engine_shader in ("Sanguo/CjFire01", "Sanguo/Smoke01"):
            if "_Speed" in props:
                fx_props["_Speed"] = float(props["_Speed"])
            if "_Distort" in props or "_Noise_Intensity" in props:
                fx_props["_Distort"] = float(props.get("_Distort", props.get("_Noise_Intensity", 0.06)))
        if engine_shader in ("Sanguo/EffectAdd", "Sanguo/EffectAlpha", "Sanguo/DistortAdd"):
            if "_U_Speed" in props or "_U1" in props:
                fx_props["_U_Speed"] = float(props.get("_U_Speed", props.get("_U1", 0.0)))
            if "_V_Speed" in props or "_V1" in props:
                fx_props["_V_Speed"] = float(props.get("_V_Speed", props.get("_V1", 0.0)))
        if engine_shader == "Sanguo/DistortAdd" and ("_DistortStrength" in props or "_Noise_Intensity" in props):
            fx_props["_DistortStrength"] = float(props.get("_DistortStrength", props.get("_Noise_Intensity", 0.025)))
        return {
            "shader": engine_shader,
            "shaderPath": SCENE_CUSTOM_SHADER_PATHS[engine_shader],
            "properties": fx_props,
            "emission": None,
            "notes": notes,
            "sequence": None,
        }

    sequence = None

    properties = {}
    cutoff_name = "_CutOff" if shader_name == "Unlit/BillBoard" else "_Cutoff"
    alpha_test = "_ALPHATEST_ON" in keywords or shader_name in (
        "Unlit/BillBoard", "Standards/S_Standard_Sequence",
        "Standards/S_Standard_Scene_Grass", "Standards/S_Standard_Scene_Plant",
        "Standards/S_Standard_Scene_PBR_Plant")
    if alpha_test:
        properties["_AlphaClip"] = 1.0
        properties["_AlphaCutoff"] = float(props.get(cutoff_name, props.get("_Cutoff", 0.5)))
    else:
        # XEngine Standard enables alpha clipping by default for legacy material compatibility.
        # Unity scene/terrain shaders leave clipping disabled on opaque surfaces, and terrain
        # diffuse pages commonly carry a non-opaque alpha channel for authoring data.  Preserve
        # the opaque contract explicitly or the renderer discards most of the terrain.
        properties["_AlphaClip"] = 0.0

    main = _texture_guid(props, "_MainTex")
    if main:
        properties["_MainTex"] = main
    normal = _texture_guid(props, "_BumpMap")
    if normal:
        properties["_NormalTex"] = normal
    packed = _texture_guid(props, "_MetallicGlossMap")
    if packed:
        properties["_SurfaceTex"] = packed
    color = props.get("_Color")
    if color is not None and not _is_white(color):
        linear = texture_math.srgb_to_linear(color[:3])
        properties["_MainColor"] = [float(linear[0]), float(linear[1]), float(linear[2]), float(color[3])]

    # These three Unity shaders use ShaderLab's default back-face culling in their
    # runtime passes. Their Cull Off directive belongs to the baking Meta pass.
    opaque_cull = (shader_name in OPAQUE_SCENE_BACKFACE_SHADERS
                   and not alpha_test
                   and not keywords.intersection(("_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON"))
                   and material.get("renderQueue", 2000) <= 2500
                   and props.get("_Mode", 0) == 0
                   and props.get("_SrcBlend", 1) == 1
                   and props.get("_DstBlend", 0) == 0)
    properties["_Cull"] = 2 if opaque_cull else 0

    emission = None
    recipe = texture_math.emission_recipe(props.get("_EmissionColor", (0.0, 0.0, 0.0, 1.0)), props.get("_EmissionScale", 0.0))
    if recipe is not None and _texture_guid(props, "_EmissionMap") is None:
        notes.append("flat emission colour is not reproduced (the engine bakes emission from a mask)")
    elif recipe is not None:
        emission = {"maskTexture": packed, "recipe": recipe}
        properties["_EmissionIntensity"] = recipe["intensity"]

    if shader_name == "Standards/S_Standard_Scene":
        properties["_SceneLodTier"] = 0.0
    elif shader_name == "Standards/S_Standard_Scene_Lod1":
        properties["_SceneLodTier"] = 1.0
    elif shader_name == "Standards/S_Standard_Scene_Lod2":
        properties["_SceneLodTier"] = 2.0
    elif shader_name == "Standards/S_Standard_Scene_Monster":
        properties["_SceneLodTier"] = 0.0

    if shader_name in ("Standards/S_Standard_Scene_Grass", "Standards/S_Standard_Scene_Plant",
                       "Standards/S_Standard_Scene_PBR_Plant"):
        properties["_Speed"] = float(props.get("_Speed", 20.0))
        properties["_Rigidness"] = float(props.get("_Rigidness", 1.0))
        properties["_SwayMax"] = float(props.get("_SwayMax", 0.001))
        properties["_YOffset"] = float(props.get("_YOffset", 0.0))
    if shader_name == "Unlit/BillBoard":
        bb_props = {}
        if main:
            bb_props["_MainTex"] = main
        bb_props["_CutOff"] = float(props.get("_CutOff", props.get("_Cutoff", 0.5)))
        return {
            "shader": "Sanguo/BillBoard",
            "shaderPath": SCENE_CUSTOM_SHADER_PATHS["Sanguo/BillBoard"],
            "properties": bb_props,
            "emission": None,
            "notes": notes,
            "sequence": None,
        }
    if shader_name == "FX/TKWater":
        notes.append("the water shader degrades to a static wave texture "
                     "(no refraction, foam, SSR or flow)")

    out_shader = engine_shader if engine_shader in SCENE_CUSTOM_SHADER_PATHS else "Standard"
    return {
        "shader": out_shader,
        "shaderPath": SCENE_CUSTOM_SHADER_PATHS.get(out_shader),
        "properties": properties,
        "emission": emission,
        "notes": notes,
        "sequence": sequence,
    }


def _Exposure(props):
    return props.get("_Exposure", 1.0)


def _Rotation(props):
    return props.get("_Rotation", 0.0)


def _Tint(props):
    tint = props.get("_Tint", (1.0, 1.0, 1.0, 1.0))
    linear = texture_math.srgb_to_linear(tint[:3])
    return [float(linear[0]), float(linear[1]), float(linear[2]), float(tint[3])]
