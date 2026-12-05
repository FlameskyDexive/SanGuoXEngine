"""Specialize the XEngine Standard passes for the two TaoYuan TerrainAtla materials.

    py -3 Tools/sanguo_import/build_terrain_atlas_shader.py <engine Standard.shader>

The checked-in output keeps Standard's pass states, binding layouts, transforms,
and shadow path. The entry-point substitutions fail on unknown upstream layouts.
"""

from pathlib import Path
import re
import sys


SAMPLING = '#include "SanguoTerrainAtlasSampling"'
SLANG_SAMPLING = '#define SANGUO_TERRAIN_SLANG\n\t\t\t' + SAMPLING


def replace(source, before, after):
    if source.count(before) != 1:
        raise ValueError(f"Unsupported Standard shader layout near {before!r}")
    return source.replace(before, after, 1)


def stages(source):
    vertex, fragment = source.split("\n\t\tFragment\n")
    return vertex, fragment


def join_stages(vertex, fragment):
    return vertex + "\n\t\tFragment\n" + fragment


def forward(glsl, slang):
    vertex, fragment = stages(glsl)
    vertex = replace(vertex, "out vec3 worldPos;", "out vec3 worldPos;\n\t\t\tout vec2 terrainLocalXZ;")
    vertex = replace(vertex, "worldPos = TransformPosition(vertexPosition);",
                     "worldPos = TransformPosition(vertexPosition);\n\t\t\t\tterrainLocalXZ = vertexPosition.xz;")
    fragment = replace(fragment, "in vec3 worldPos;", "in vec3 worldPos;\n\t\t\tin vec2 terrainLocalXZ;")
    fragment = replace(fragment, "void main()", SAMPLING + '\n\t\t\t#include "SanguoTerrainAtlasForward"\n\n\t\t\tvoid main()')
    begin = fragment.index("vec4 result = StandardSurface(")
    end = fragment.index("vLightmapUV2, vInstanceLightmapScaleOffset);", begin) + len("vLightmapUV2, vInstanceLightmapScaleOffset);")
    fragment = fragment[:begin] + ("vec4 result = TerrainAtlasForward(texCoord0, terrainLocalXZ, worldPos, vColor,\n"
                                   "\t\t\t\t    surfaceNormal, surfaceTangent, surfaceBitangent, vLightmapUV2, vInstanceLightmapScaleOffset);") + fragment[end:]
    glsl = join_stages(vertex, fragment)

    vertex, fragment = stages(slang)
    varying = "float4 vInstanceLightmapScaleOffset : TEXCOORD6;"
    replacement = varying + "\n\t\t\t\tfloat2 terrainLocalXZ : TEXCOORD7;"
    vertex = replace(vertex, varying, replacement)
    fragment = replace(fragment, varying, replacement)
    vertex = replace(vertex, "VSOutput o;", "VSOutput o;\n\t\t\t\to.terrainLocalXZ = input.vertexPosition.xz;"
                     "\n\t\t\t\to.vInstanceLightmapScaleOffset = GetInstanceCustomData();")
    if "#define XENGINE_STANDARD_INSTANCE_VERTEX" not in fragment:
        fragment = replace(fragment, '#include "XEngineCG"', '#define XENGINE_STANDARD_INSTANCE_VERTEX\n\t\t\t#include "XEngineCG"')
    fragment = replace(fragment, "struct PSInput", SLANG_SAMPLING + "\n\n\t\t\tstruct PSInput")
    fragment = replace(fragment, "float4 albedo = _MainTex.Sample(_MainTexSampler, finalUV);\n\t\t\t\talbedo.rgb = DecodeColorTexture(albedo.rgb, _MainTex_SrgbDecode);",
                       "TerrainAtlasSample terrain = SampleTerrainAtlas(input.texCoord0, input.terrainLocalXZ, input.worldPos, _MainTex_SrgbDecode);"
                       "\n\t\t\t\tfloat4 albedo = float4(terrain.albedo.rgb, 1.0);")
    begin = fragment.index("float3 tangentNormal = _NormalTex.Sample")
    end = fragment.index("// Translucency map:", begin)
    fragment = fragment[:begin] + ("normal = ResolveTerrainNormal(terrain, normal, tangent, bitangent);\n"
                                  "\t\t\t\tfloat ao = 1.0;\n\t\t\t\tfloat roughness = TerrainRoughness(terrain);\n"
                                  "\t\t\t\tfloat metallic = 0.0;\n\t\t\t\t") + fragment[end:]
    return glsl, join_stages(vertex, fragment)


def scene_varyings(glsl, slang, gi):
    vertex, fragment = stages(glsl)
    vertex = replace(vertex, "out vec2 texCoord0;", "out vec2 texCoord0;\n\t\t\tout vec2 terrainLocalXZ;\n\t\t\tout vec3 terrainWorldPos;")
    coord = "texCoord0 = vertexTexCoord0 * _Tiling + _Offset;"
    vertex = replace(vertex, coord, coord + "\n\t\t\t\tterrainLocalXZ = vertexPosition.xz;"
                     "\n\t\t\t\tterrainWorldPos = TransformPosition(vertexPosition);")
    fragment = replace(fragment, "in vec2 texCoord0;", "in vec2 texCoord0;\n\t\t\tin vec2 terrainLocalXZ;\n\t\t\tin vec3 terrainWorldPos;")
    if gi:
        fragment = replace(fragment, "uniform sampler2D _MainTex;", "uniform sampler2D _MainTex;\n\t\t\tuniform sampler2D _NormalTex;")
    fragment = replace(fragment, "void main()", SAMPLING + "\n\n\t\t\tvoid main()")
    glsl = join_stages(vertex, fragment)

    vertex, fragment = stages(slang)
    varying = "float2 texCoord0 : TEXCOORD0;" if gi else "float2 texCoord0 : TEXCOORD3;"
    replacement = varying + "\n\t\t\t\tfloat2 terrainLocalXZ : TEXCOORD6;\n\t\t\t\tfloat3 terrainWorldPos : TEXCOORD7;"
    vertex = replace(vertex, varying, replacement)
    fragment = replace(fragment, varying, replacement)
    world = "TransformPosition(morphedPos)" if gi else "worldPos.xyz"
    vertex = replace(vertex, "return o;", "o.terrainLocalXZ = input.vertexPosition.xz;"
                     f"\n\t\t\t\to.terrainWorldPos = {world};\n\t\t\t\treturn o;")
    if gi:
        fragment = replace(fragment, "SamplerState _MainTexSampler : register(s0);",
                           "SamplerState _MainTexSampler : register(s0);\n\t\t\tTexture2D _NormalTex : register(t2);"
                           "\n\t\t\tSamplerState _NormalTexSampler : register(s2);")
    fragment = replace(fragment, "struct PSInput", SLANG_SAMPLING + "\n\n\t\t\tstruct PSInput")
    return glsl, join_stages(vertex, fragment)


def buffer_pass(name, glsl, slang):
    gi = name == "GiAlbedo"
    glsl, slang = scene_varyings(glsl, slang, gi)
    color_decode = "0.0" if name == "Prepass" else "_MainTex_SrgbDecode"
    gl_sample = f"TerrainAtlasSample terrain = SampleTerrainAtlas(texCoord0, terrainLocalXZ, terrainWorldPos, {color_decode});"
    sl_sample = f"TerrainAtlasSample terrain = SampleTerrainAtlas(input.texCoord0, input.terrainLocalXZ, input.terrainWorldPos, {color_decode});"
    if gi:
        glsl = replace(glsl, "vec4 mainTex = texture(_MainTex, texCoord0);\n\t\t\t\tmainTex.rgb = DecodeColorTexture(mainTex.rgb, _MainTex_SrgbDecode);",
                       gl_sample + "\n\t\t\t\tvec4 mainTex = vec4(terrain.albedo.rgb, 1.0);")
        glsl = replace(glsl, "vec4 surface = texture(_SurfaceTex, texCoord0);\n\t\t\t\talbedoOut = vec4(mainTex.rgb, saturate(1.0 - surface.r));",
                       "albedoOut = vec4(mainTex.rgb, 1.0);")
        slang = replace(slang, "float4 mainTex = _MainTex.Sample(_MainTexSampler, input.texCoord0);\n\t\t\t\tmainTex.rgb = DecodeColorTexture(mainTex.rgb, _MainTex_SrgbDecode);",
                        sl_sample + "\n\t\t\t\tfloat4 mainTex = float4(terrain.albedo.rgb, 1.0);")
        slang = replace(slang, "float4 surface = _SurfaceTex.Sample(_SurfaceTexSampler, input.texCoord0);\n\t\t\t\treturn float4(mainTex.rgb, saturate(1.0 - surface.r));",
                        "return float4(mainTex.rgb, 1.0);")
        return glsl, slang

    glsl = replace(glsl, "vec3 worldNormal = ApplyNormalMap(_NormalTex, texCoord0, vNormal, vTangent, vBitangent);",
                   gl_sample + "\n\t\t\t\tvec3 worldNormal = ResolveTerrainNormal(terrain, vNormal, vTangent, vBitangent);")
    glsl = replace(glsl, "vec4 surface = texture(_SurfaceTex, texCoord0);\n\t\t\t\tmotionRM = vec4(currNDC - prevNDC, surface.g, surface.b);",
                   "motionRM = vec4(currNDC - prevNDC, TerrainRoughness(terrain), 0.0);")
    slang = replace(slang, "float4 surface = _SurfaceTex.Sample(_SurfaceTexSampler, input.texCoord0);\n\t\t\t\to.motionRM = float4(currNDC - prevNDC, surface.g, surface.b);",
                    "o.motionRM = float4(currNDC - prevNDC, TerrainRoughness(terrain), 0.0);")
    if name == "Prepass":
        slang = replace(slang, "o.normalOut = EncodeViewNormal(normalize(input.vNormal));", sl_sample +
                        "\n\t\t\t\to.normalOut = EncodeViewNormal(ResolveTerrainNormal(terrain, input.vNormal, input.vTangent, input.vBitangent));")
    else:
        glsl = replace(glsl, "vec3 albedo = DecodeColorTexture(texture(_MainTex, texCoord0).rgb, _MainTex_SrgbDecode) * vColor.rgb * _MainColor.rgb;\n\t\t\t\tfloat ao = 1.0 - surface.r;\n\t\t\t\talbedoAO = vec4(albedo, ao);",
                       "albedoAO = vec4(terrain.albedo.rgb * vColor.rgb * _MainColor.rgb, 1.0);")
        slang = replace(slang, "float4 albedoSample = _MainTex.Sample(_MainTexSampler, input.texCoord0);\n\t\t\t\talbedoSample.rgb = DecodeColorTexture(albedoSample.rgb, _MainTex_SrgbDecode);",
                        sl_sample + "\n\t\t\t\tfloat4 albedoSample = float4(terrain.albedo.rgb, 1.0);")
        slang = replace(slang, "float3 tangentNormal = _NormalTex.Sample(_NormalTexSampler, input.texCoord0).xyz * 2.0 - 1.0;\n\t\t\t\tnormal = normalize(tangentNormal.x * tangent + tangentNormal.y * bitangent + tangentNormal.z * normal);",
                        "normal = ResolveTerrainNormal(terrain, normal, tangent, bitangent);")
        slang = replace(slang, "o.albedoAO = float4(albedoSample.rgb, saturate(1.0 - surface.r));", "o.albedoAO = float4(albedoSample.rgb, 1.0);")
    return glsl, slang


def build_shader(standard):
    parts = re.split(r'(?m)(^Pass "[^"]+")', standard)
    header, pass_parts = parts[0], parts[1:]
    header = replace(header, 'Shader "Default/Standard"', 'Shader "Sanguo/TerrainAtlas"')
    header = re.sub(r'(?m)^.*Variant\(.*(?:SKINNED|BLENDSHAPES|HAS_BONEINDICES).*\n', '', header)
    header = replace(header, "Properties\n{", 'Properties\n{\n    _IndexTex ("Tile indices", Texture2D) = "black"\n    _BlendTex ("Tile blend weights", Texture2D) = "black"')
    output = ["// Generated by Tools/sanguo_import/build_terrain_atlas_shader.py from XEngine Standard.shader.\n", header]
    expected = ["Standard", "Prepass", "GBuffer", "GiAlbedo", "StandardShadow"]
    actual = [part.split('"')[1] for part in pass_parts[::2]]
    if actual != expected:
        raise ValueError(f"Unsupported Standard shader passes {actual!r}")
    for index, name in enumerate(actual):
        marker, body = pass_parts[index * 2:index * 2 + 2]
        if name != "StandardShadow":
            glsl, slang = body.split("SLANGPROGRAM")
            glsl, slang = forward(glsl, slang) if name == "Standard" else buffer_pass(name, glsl, slang)
            body = glsl + "SLANGPROGRAM" + slang
        output.extend((marker, body))
    return "".join(output)


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    standard = Path(sys.argv[1]).read_text(encoding="utf-8-sig")
    output = Path(__file__).resolve().parents[2] / "Assets/Scene/Shaders/SanguoTerrainAtlas.shader"
    output.write_text(build_shader(standard), encoding="utf-8", newline="\n")
    sampling = output.with_name("SanguoTerrainAtlasSampling.hlsl").read_text(encoding="utf-8-sig")
    output.with_name("SanguoTerrainAtlasSampling.glsl").write_text(sampling, encoding="utf-8", newline="\n")
