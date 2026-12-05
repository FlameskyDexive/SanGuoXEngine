// Shared by the Slang and GLSL stages of the TaoYuan terrain material.
#ifdef SANGUO_TERRAIN_SLANG
Texture2D _IndexTex : register(t20);
SamplerState _IndexTexSampler : register(s20);
Texture2D _BlendTex : register(t21);
SamplerState _BlendTexSampler : register(s21);
#define TerrainFloat2 float2
#define TerrainFloat3 float3
#define TerrainFloat4 float4
#define TerrainInt2 int2
#define TerrainInt3 int3
#define TerrainConst static const
#define TerrainMix lerp
#define TerrainFract frac
#define TerrainSampleControl(tex, uv) tex.Sample(tex##Sampler, uv)
#define TerrainSampleLevel(tex, uv, lod) tex.SampleLevel(tex##Sampler, uv, lod)
#define TerrainViewZ(worldPos) mul(XENGINE_MATRIX_V, float4(worldPos, 1.0)).z
#else
uniform sampler2D _IndexTex;
uniform sampler2D _BlendTex;
#define TerrainFloat2 vec2
#define TerrainFloat3 vec3
#define TerrainFloat4 vec4
#define TerrainInt2 ivec2
#define TerrainInt3 ivec3
#define TerrainConst const
#define TerrainMix mix
#define TerrainFract fract
#define TerrainSampleControl(tex, uv) texture(tex, uv)
#define TerrainSampleLevel(tex, uv, lod) textureLod(tex, uv, lod)
#define TerrainViewZ(worldPos) (XENGINE_MATRIX_V * vec4(worldPos, 1.0)).z
#endif

// Both meshes in the authored t_zxty_Terrain prefab have this MeshPainter BlockScale.
// The same prefab has MetallicScale = 0 and SmoothnessScale = 1 for all 16 tiles.
TerrainConst TerrainFloat4 TerrainBlockScale0 = TerrainFloat4(25.0, 12.0, 18.0, 20.0);
TerrainConst TerrainFloat4 TerrainBlockScale1 = TerrainFloat4(22.0, 22.0, 20.0, 18.0);
TerrainConst TerrainFloat4 TerrainBlockScale2 = TerrainFloat4(22.0, 22.0, 12.0, 22.0);
TerrainConst TerrainFloat4 TerrainBlockScale3 = TerrainFloat4(22.0, 1.0, 1.0, 1.0);
TerrainConst float TerrainBlockPadding = 0.0078125;
TerrainConst float TerrainBlockInterior = 0.234375;
TerrainConst float TerrainBlockStride = 0.25;

TerrainInt3 DecodeTerrainLayers(TerrainFloat3 encoded)
{
    return TerrainInt3(floor(encoded * 16.0 + 0.5)) - TerrainInt3(1, 1, 1);
}

float GetTerrainBlockScale(int layer)
{
    int column = layer % 4;
    if (layer < 4) return TerrainBlockScale0[column];
    if (layer < 8) return TerrainBlockScale1[column];
    if (layer < 12) return TerrainBlockScale2[column];
    return TerrainBlockScale3[column];
}

TerrainFloat2 TerrainTileUV(int layer, TerrainFloat2 localXZ)
{
    TerrainInt2 cell = TerrainInt2(layer % 4, layer / 4);
    TerrainFloat2 detail = TerrainFract(localXZ * (GetTerrainBlockScale(layer) * 0.01));
    return TerrainFloat2(cell) * TerrainBlockStride + detail * TerrainBlockInterior + TerrainBlockPadding;
}

struct TerrainAtlasSample
{
    TerrainFloat4 albedo;
    TerrainFloat3 tangentNormal;
};

TerrainAtlasSample SampleTerrainTile(int layer, TerrainFloat2 localXZ, float lod, float colorDecode)
{
    TerrainFloat2 uv = TerrainTileUV(layer, localXZ);
    TerrainAtlasSample result;
    result.albedo = TerrainSampleLevel(_MainTex, uv, lod);
    result.albedo.rgb = DecodeColorTexture(result.albedo.rgb, colorDecode);
    result.tangentNormal = TerrainSampleLevel(_NormalTex, uv, lod).xyz * 2.0 - 1.0;
    return result;
}

TerrainAtlasSample SampleTerrainAtlas(TerrainFloat2 controlUV, TerrainFloat2 localXZ,
                                      TerrainFloat3 worldPos, float colorDecode)
{
    TerrainInt3 layers = DecodeTerrainLayers(TerrainSampleControl(_IndexTex, controlUV).rgb);
    TerrainFloat2 blend = TerrainSampleControl(_BlendTex, controlUV).rg;
    float lod = min(abs(TerrainViewZ(worldPos)) * 0.05, 3.0) * 0.9;
    TerrainAtlasSample result = SampleTerrainTile(max(0, layers.x), localXZ, lod, colorDecode);
    // Zero is the missing-layer sentinel for the second and third channels. At a
    // boundary the bilinear weight may be positive even though the point index is zero.
    if (layers.y >= 0 && blend.x > 0.0)
    {
        TerrainAtlasSample second = SampleTerrainTile(layers.y, localXZ, lod, colorDecode);
        result.albedo = TerrainMix(result.albedo, second.albedo, blend.x);
        result.tangentNormal = TerrainMix(result.tangentNormal, second.tangentNormal, blend.x);
    }
    if (layers.z >= 0 && blend.y > 0.0)
    {
        TerrainAtlasSample third = SampleTerrainTile(layers.z, localXZ, lod, colorDecode);
        result.albedo = TerrainMix(result.albedo, third.albedo, blend.y);
        result.tangentNormal = TerrainMix(result.tangentNormal, third.tangentNormal, blend.y);
    }
    return result;
}

TerrainFloat3 ResolveTerrainNormal(TerrainAtlasSample terrain, TerrainFloat3 n, TerrainFloat3 t, TerrainFloat3 b)
{
#ifdef HAS_TANGENTS
    TerrainFloat3 tangentNormal = terrain.tangentNormal;
    return normalize(tangentNormal.x * normalize(t) + tangentNormal.y * normalize(b) + tangentNormal.z * normalize(n));
#else
    return normalize(n);
#endif
}

float TerrainRoughness(TerrainAtlasSample terrain)
{
    return max(1.0 - terrain.albedo.a, 0.045);
}
