Shader "Sanguo/TerrainAtlas"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_UV2")
    Variant("HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "HAS_UV")
    Variant("DIRECTIONAL_ONLY", "HAS_UV", "HAS_UV2")
    Variant("DIRECTIONAL_ONLY", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
}

Properties
{
    [MainTexture] _MainTex ("Albedo Atlas (4x4)", Texture2D) = "white"
    _BumpMap ("Normal Atlas (4x4)", Texture2D) = "normal"
    _IndexTex ("Index Map (RGB)", Texture2D) = "black"
    _BlendTex ("Blend Map (RGB)", Texture2D) = "black"
    _Color ("Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _BlockParams ("Block Params", Vector4) = (0.0078125, 0.234375, 0.25, 0.0)
    _ReflectionMultiplier ("Reflection Multiplier", Float) = 1.0
    _SpecularRange ("Specular Bloom Range", Float) = 1.0
    _SpecularScale ("Specular Bloom Scale", Float) = 0.0
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
    _BlockScale0 ("Block Scale 0..3", Vector4) = (25.0, 12.0, 18.0, 20.0)
    _BlockScale1 ("Block Scale 4..7", Vector4) = (22.0, 22.0, 20.0, 18.0)
    _BlockScale2 ("Block Scale 8..11", Vector4) = (22.0, 22.0, 12.0, 22.0)
    _BlockScale3 ("Block Scale 12..15", Vector4) = (22.0, 1.0, 1.0, 1.0)
    _SmoothnessScale0 ("Smoothness Scale 0..3", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _SmoothnessScale1 ("Smoothness Scale 4..7", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _SmoothnessScale2 ("Smoothness Scale 8..11", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _SmoothnessScale3 ("Smoothness Scale 12..15", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _MetallicScale0 ("Metallic Scale 0..3", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _MetallicScale1 ("Metallic Scale 4..7", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _MetallicScale2 ("Metallic Scale 8..11", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _MetallicScale3 ("Metallic Scale 12..15", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _SpecularScale0 ("Specular Scale 0..3", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _SpecularScale1 ("Specular Scale 4..7", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _SpecularScale2 ("Specular Scale 8..11", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _SpecularScale3 ("Specular Scale 12..15", Vector4) = (1.0, 1.0, 1.0, 1.0)
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Opaque" }
    Cull Back
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec2 vUV2;
            out vec3 vWorldPos;
            out vec2 vLocalXZ;
            out vec3 vWorldNormal;
            out vec3 vWorldTangent;
            out vec3 vWorldBitangent;

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                vWorldPos = worldPos.xyz;
                vLocalXZ = vertexPosition.xz;
                gl_Position = xengine_MatVP * worldPos;
                vUV0 = vertexTexCoord0;
                #ifdef HAS_UV2
                    vUV2 = vertexTexCoord1;
                #else
                    vUV2 = vertexTexCoord0;
                #endif

                mat3 normalMat = mat3(transpose(xengine_WorldToObject));
                vec3 n = normalize(normalMat * vertexNormal);
                vec3 t = normalize(mat3(xengine_ObjectToWorld) * vertexTangent.xyz);
                t = normalize(t - n * dot(n, t));
                vec3 b = cross(n, t) * vertexTangent.w;
                vWorldNormal = n;
                vWorldTangent = t;
                vWorldBitangent = b;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec2 vUV2;
            in vec3 vWorldPos;
            in vec2 vLocalXZ;
            in vec3 vWorldNormal;
            in vec3 vWorldTangent;
            in vec3 vWorldBitangent;

            uniform sampler2D _MainTex;
            uniform sampler2D _BumpMap;
            uniform sampler2D _IndexTex;
            uniform sampler2D _BlendTex;

            uniform vec4 _Color;
            uniform vec4 _BlockParams;
            uniform float _ReflectionMultiplier;
            uniform float _SpecularRange;
            uniform float _SpecularScale;
            uniform float _MainTex_SrgbDecode;
            uniform vec4 _BlockScale0;
            uniform vec4 _BlockScale1;
            uniform vec4 _BlockScale2;
            uniform vec4 _BlockScale3;
            uniform vec4 _SmoothnessScale0;
            uniform vec4 _SmoothnessScale1;
            uniform vec4 _SmoothnessScale2;
            uniform vec4 _SmoothnessScale3;
            uniform vec4 _MetallicScale0;
            uniform vec4 _MetallicScale1;
            uniform vec4 _MetallicScale2;
            uniform vec4 _MetallicScale3;

            uniform vec4 _GlobalLightMapColor;
            uniform vec4 _ReflectionColor;

            float SanguoTerrainSpecularTerm(float nh, float lh, float roughness)
            {
                float a2 = roughness * roughness;
                float d = nh * nh * (a2 - 1.0) + 1.00001;
                return a2 / (max(0.1, lh * lh) * (roughness + 0.5) * (d * d) * 4.0);
            }

            float FetchPacked16(int idx, vec4 v0, vec4 v1, vec4 v2, vec4 v3)
            {
                int i = clamp(idx, 0, 15);
                vec4 g = (i < 4) ? v0 : ((i < 8) ? v1 : ((i < 12) ? v2 : v3));
                int c = i & 3;
                return (c == 0) ? g.x : ((c == 1) ? g.y : ((c == 2) ? g.z : g.w));
            }

            void SampleTerrainCell(float rawIdx, vec2 worldXZ,
                out vec4 outAlbedo, out vec4 outNormal, out float outMetallic)
            {
                int idx = clamp(int(rawIdx + 0.5), 0, 12);
                float col = float(idx & 3);
                // XEngine Texture2D flips PNG rows on import (v=0 is PNG bottom, matching Unity).
                // Tile indices 0..3 live in PNG bottom row (v=0..0.25), 12 in PNG top-left (v=0.75..1).
                float row = float(idx >> 2);
                vec4 bp = (_BlockParams.y > 0.001) ? _BlockParams : vec4(0.0078125, 0.234375, 0.25, 0.0);
                vec4 bs0 = (dot(_BlockScale0, _BlockScale0) > 0.001) ? _BlockScale0 : vec4(25.0, 12.0, 18.0, 20.0);
                vec4 bs1 = (dot(_BlockScale1, _BlockScale1) > 0.001) ? _BlockScale1 : vec4(22.0, 22.0, 20.0, 18.0);
                vec4 bs2 = (dot(_BlockScale2, _BlockScale2) > 0.001) ? _BlockScale2 : vec4(22.0, 22.0, 12.0, 22.0);
                vec4 bs3 = (dot(_BlockScale3, _BlockScale3) > 0.001) ? _BlockScale3 : vec4(22.0, 1.0, 1.0, 1.0);
                float rawScale = FetchPacked16(idx, bs0, bs1, bs2, bs3);
                float scale = (rawScale > 0.0001 ? rawScale : 1.0) * 0.01;
                float smoothScale = FetchPacked16(idx, _SmoothnessScale0, _SmoothnessScale1, _SmoothnessScale2, _SmoothnessScale3);
                if (smoothScale < 0.001) smoothScale = 1.0;
                float metal = FetchPacked16(idx, _MetallicScale0, _MetallicScale1, _MetallicScale2, _MetallicScale3);

                vec2 tiled = worldXZ * scale;
                vec2 dx = dFdx(tiled) * bp.y * 0.85;
                vec2 dy = dFdy(tiled) * bp.y * 0.85;
                vec2 cellUV = vec2(col, row) * 0.25 + fract(tiled) * bp.yy + bp.xx;
                vec4 alb = textureGrad(_MainTex, cellUV, dx, dy);
                alb.rgb = DecodeColorTexture(alb.rgb, _MainTex_SrgbDecode);
                alb.a = clamp(alb.a * smoothScale, 0.0, 1.0);
                outAlbedo = alb;
                outNormal = textureGrad(_BumpMap, cellUV, dx, dy);
                outMetallic = clamp(metal, 0.0, 1.0);
            }

            void main()
            {
                vec3 idxRgb = floor(texture(_IndexTex, vUV0).rgb * 16.0 + 0.5) - vec3(1.0);
                vec3 blend = texture(_BlendTex, vUV0).rgb;

                vec4 alb1, nrm1, alb2, nrm2, alb3, nrm3;
                float met1, met2, met3;
                SampleTerrainCell(idxRgb.r, vLocalXZ, alb1, nrm1, met1);
                SampleTerrainCell(idxRgb.g, vLocalXZ, alb2, nrm2, met2);
                SampleTerrainCell(idxRgb.b, vLocalXZ, alb3, nrm3, met3);

                vec4 albedo = mix(mix(alb1, alb2, blend.r), alb3, blend.g);
                vec4 nrmPack = mix(mix(nrm1, nrm2, blend.r), nrm3, blend.g);
                float metallic = mix(mix(met1, met2, blend.r), met3, blend.g);

                vec3 baseColor = albedo.rgb * _Color.rgb;
                float smoothness = clamp(albedo.a, 0.0, 1.0);
                float perceptualRoughness = clamp(1.0 - smoothness, 0.04, 1.0);
                float roughness = perceptualRoughness * perceptualRoughness;
                float oneMinusReflectivity = 0.96 - metallic * 0.96;
                vec3 diffColor = baseColor * oneMinusReflectivity;
                vec3 specColor = mix(vec3(0.04), baseColor, metallic);

                vec3 tsNormal;
                tsNormal.xy = nrmPack.xy * 2.0 - 1.0;
                tsNormal.z = sqrt(max(1.0 - clamp(dot(tsNormal.xy, tsNormal.xy), 0.0, 1.0), 0.0));
                mat3 tbn = mat3(normalize(vWorldTangent), normalize(vWorldBitangent), normalize(vWorldNormal));
                vec3 worldNormal = normalize(tbn * tsNormal);

                vec3 viewDir = normalize(_WorldSpaceCameraPos - vWorldPos);
                float bakedShadowMask = SampleBakedShadowMask(vUV2, vUV0, _LightmapScaleOffset);
                vec3 lmTint = length(_GlobalLightMapColor.rgb) > 0.001 ? _GlobalLightMapColor.rgb : vec3(1.0);
                vec3 reflTint = length(_ReflectionColor.rgb) > 0.001 ? _ReflectionColor.rgb : vec3(1.0);

                // Exact Unity _TERRAIN GI: occlusion = 1.0, lightmap * _GlobalLightMapColor
                vec3 gi = CalculateGI(vWorldPos, worldNormal, vUV2, vUV0, _LightmapScaleOffset);
                if (_GIMode == 1) gi *= lmTint;
                vec3 diffuseGI = gi * diffColor;

                // Exact Unity Unity_GlossyEnvironment_New (_TERRAIN -> * _ReflectionMultiplier) + BRDF2 surfaceReduction
                float nv = clamp(abs(dot(worldNormal, viewDir)), 0.0, 1.0);
                float surfaceReduction = 1.0 - roughness * perceptualRoughness * (0.6 - 0.08 * perceptualRoughness);
                float grazingTerm = clamp(smoothness + (1.0 - oneMinusReflectivity), 0.0, 1.0);
                float tPow = 1.0 - nv;
                tPow *= tPow;
                tPow *= tPow;
                vec3 fresnelTerm = mix(specColor, vec3(grazingTerm), tPow);

                vec3 env = gi * 0.25;
                if (_ReflectionProbeCount >= 1)
                {
                    vec3 R = reflect(-viewDir, worldNormal);
                    vec3 dir0 = R;
                    if (_Probe0Params.y > 0.5)
                        dir0 = BoxProjectedCubemapDirection(R, vWorldPos, _Probe0Position, _Probe0BoxMin, _Probe0BoxMax);
                    dir0 = RotateCubemapDirY(dir0, _Probe0Params.w);
                    float prMip = perceptualRoughness * (1.7 - 0.7 * perceptualRoughness);
                    float mip = prMip * max(_Probe0Params.z - 1.0, 0.0);
                    env = textureLod(_SpecCube0, dir0, mip).rgb * _Probe0Params.x;
                }
                vec3 specIBL = surfaceReduction * (env * reflTint * _ReflectionMultiplier) * fresnelTerm;

                // Exact Unity BRDF2_Unity_PBS_New direct sun + _BLOOM dual-lobe specular
                vec3 directSun = vec3(0.0);
                if (_DirectionalLightEnabled != 0 && LightAffectsObject(_DirectionalLightRenderingLayers)
                    && !(_GIMode == 1 && XEngineGetMixedLightingMode(_BakedLightingFlags) == 3))
                {
                    vec3 lightDir = normalize(_DirectionalLightDirection);
                    float nl = clamp(dot(worldNormal, lightDir), 0.0, 1.0);
                    if (nl > 0.0)
                    {
                        float shadow = (_DirectionalLightShadowEnabled != 0)
                            ? SampleDirectionalShadow(vWorldPos, worldNormal) : 0.0;
                        float shadowFade = ComputeShadowFade(vWorldPos);
                        float mixedAtten = XEngineMixRealtimeAndBakedShadow(shadow, bakedShadowMask, shadowFade, _BakedLightingFlags);
                        float shadowFactor = ApplyScreenSpaceShadows(mixedAtten);

                        vec3 lightColLinear = pow(max(_DirectionalLightColor, vec3(0.0)), vec3(2.2))
                            * pow(max(_DirectionalLightIntensity, 0.0), 2.2)
                            * SampleMainLightCookie(vWorldPos);
                        vec3 radiance = lightColLinear * nl * shadowFactor;

                        vec3 halfDir = normalize(lightDir + viewDir);
                        float nh = clamp(dot(worldNormal, halfDir), 0.0, 1.0);
                        float lh = clamp(dot(lightDir, halfDir), 0.0, 1.0);
                        float specTerm = SanguoTerrainSpecularTerm(nh, lh, roughness);
                        directSun = (diffColor + specTerm * specColor) * radiance;

                        if (_SpecularScale > 0.001)
                        {
                            float specRange = (_SpecularRange > 0.001) ? _SpecularRange : 1.0;
                            float pr2 = 1.0 - clamp(smoothness * specRange, 0.0, 1.0);
                            float r2 = pr2 * pr2;
                            float specTerm2 = SanguoTerrainSpecularTerm(nh, lh, r2);
                            directSun += specTerm2 * specColor * _SpecularScale * radiance;
                        }
                    }
                }

            #ifdef DIRECTIONAL_ONLY
                vec3 localLights = vec3(0.0);
            #else
                vec3 localLights = CalculateForwardLightingWithShadowMask(
                    vWorldPos, worldNormal, viewDir,
                    baseColor, metallic, perceptualRoughness, 1.0,
                    0.0, 1.0, 0.0, 0.0, bakedShadowMask, true);
            #endif

                vec3 color = clamp(diffuseGI + specIBL + directSun + localLights, vec3(0.0), vec3(10.0));
                color = ApplyFog(color, vWorldPos);
                fragColor = vec4(max(color, vec3(0.0)), 1.0);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #include "XEngineCG"

            struct VSInput
            {
                float3 vertexPosition : POSITION;
                #ifdef HAS_UV
                    float2 vertexTexCoord0 : TEXCOORD0;
                #endif
                #ifdef HAS_UV2
                    float2 vertexTexCoord1 : TEXCOORD1;
                #endif
                #ifdef HAS_NORMALS
                    float3 vertexNormal : NORMAL;
                #endif
                #ifdef HAS_TANGENTS
                    float4 vertexTangent : TANGENT;
                #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float2 vUV2 : TEXCOORD1;
                float3 vWorldPos : TEXCOORD2;
                float3 vWorldNormal : TEXCOORD3;
                float3 vWorldTangent : TEXCOORD4;
                float3 vWorldBitangent : TEXCOORD5;
                float2 vLocalXZ : TEXCOORD6;
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
                float4 worldPos = mul(xengine_ObjectToWorld, float4(input.vertexPosition, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.vLocalXZ = input.vertexPosition.xz;
                o.position = mul(xengine_MatVP, worldPos);
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0;
                #else
                    o.vUV0 = float2(0.0, 0.0);
                #endif
                #ifdef HAS_UV2
                    o.vUV2 = input.vertexTexCoord1;
                #else
                    o.vUV2 = o.vUV0;
                #endif

                #ifdef HAS_NORMALS
                    float3 nLocal = input.vertexNormal;
                #else
                    float3 nLocal = float3(0.0, 1.0, 0.0);
                #endif
                float3 n = normalize(mul(transpose((float3x3)xengine_WorldToObject), nLocal));

                #ifdef HAS_TANGENTS
                    float3 t = normalize(mul((float3x3)xengine_ObjectToWorld, input.vertexTangent.xyz));
                    t = normalize(t - n * dot(n, t));
                    float3 b = cross(n, t) * input.vertexTangent.w;
                #else
                    float3 up = abs(n.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                    float3 t = normalize(cross(up, n));
                    float3 b = cross(n, t);
                #endif

                o.vWorldNormal = n;
                o.vWorldTangent = t;
                o.vWorldBitangent = b;
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "ShaderLibrary/GiProbes"
            #include "StandardLighting"
            #include "ShaderLibrary/ImageBasedLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _BumpMap : register(t1);
            SamplerState _BumpMapSampler : register(s1);
            Texture2D _IndexTex : register(t2);
            SamplerState _IndexTexSampler : register(s2);
            Texture2D _BlendTex : register(t3);
            SamplerState _BlendTexSampler : register(s3);

            cbuffer TerrainAtlasProperties : register(b2)
            {
                float4 _Color;
                float4 _BlockParams;
                float _ReflectionMultiplier;
                float _SpecularRange;
                float _SpecularScale;
                float _MainTex_SrgbDecode;
                float4 _BlockScale0;
                float4 _BlockScale1;
                float4 _BlockScale2;
                float4 _BlockScale3;
                float4 _SmoothnessScale0;
                float4 _SmoothnessScale1;
                float4 _SmoothnessScale2;
                float4 _SmoothnessScale3;
                float4 _MetallicScale0;
                float4 _MetallicScale1;
                float4 _MetallicScale2;
                float4 _MetallicScale3;
                float4 _SpecularScale0;
                float4 _SpecularScale1;
                float4 _SpecularScale2;
                float4 _SpecularScale3;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float2 vUV2 : TEXCOORD1;
                float3 vWorldPos : TEXCOORD2;
                float3 vWorldNormal : TEXCOORD3;
                float3 vWorldTangent : TEXCOORD4;
                float3 vWorldBitangent : TEXCOORD5;
                float2 vLocalXZ : TEXCOORD6;
            };

            float SanguoTerrainSpecularTerm(float nh, float lh, float roughness)
            {
                float a2 = roughness * roughness;
                float d = nh * nh * (a2 - 1.0) + 1.00001;
                return a2 / (max(0.1, lh * lh) * (roughness + 0.5) * (d * d) * 4.0);
            }

            float3 SanguoTerrainEvaluateLocalLights(
                float3 worldPosition, float3 worldNormal, float3 viewDirection, float2 screenPosition,
                float3 albedo, float metallic, float roughness)
            {
                float3 result = StandardEvaluateSecondaryDirectional(worldNormal, viewDirection, albedo, metallic, roughness, 1.0, 0.0, 1.0, 0.0, 0.0);
            #ifdef XENGINE_CLUSTERED_LIGHTS
                if (_ClusterGridParams.w > 0.5)
                {
                    int2 header = StandardClusterHeader(worldPosition);
                    for (int i = 0; i < header.y; i++)
                    {
                        StandardLightSample light = StandardClusterFetchLight(header.x + i);
                        result += StandardEvaluateLight(light, worldPosition, worldNormal, viewDirection, screenPosition, albedo, metallic, roughness, 1.0, 0.0, 1.0, 0.0, 0.0);
                    }
                    return result;
                }
            #endif
                if (_StandardLightFlags.y >= 0 && _StandardStaticLightMeta.x > 0 && _StandardStaticLightMeta.z > 0)
                {
                    int current = _StandardLightFlags.y;
                    int slot;
                    while ((slot = StandardBvhNext(current, _StaticLightNodes, _StandardStaticLightMeta.z,
                                                   _StandardStaticLightMeta.w, worldPosition)) >= 0)
                    {
                        StandardLightSample light = StandardFetchLight(_StaticLightData, _StandardStaticLightMeta.x,
                                                                       _StandardStaticLightMeta.y, slot);
                        result += StandardEvaluateLight(light, worldPosition, worldNormal, viewDirection, screenPosition, albedo, metallic, roughness, 1.0, 0.0, 1.0, 0.0, 0.0);
                    }
                }
                if (_StandardLightFlags.z >= 0 && _StandardDynamicLightMeta.x > 0 && _StandardDynamicLightMeta.z > 0)
                {
                    int current = _StandardLightFlags.z;
                    int slot;
                    while ((slot = StandardBvhNext(current, _DynamicLightNodes, _StandardDynamicLightMeta.z,
                                                   _StandardDynamicLightMeta.w, worldPosition)) >= 0)
                    {
                        StandardLightSample light = StandardFetchLight(_DynamicLightData, _StandardDynamicLightMeta.x,
                                                                       _StandardDynamicLightMeta.y, slot);
                        result += StandardEvaluateLight(light, worldPosition, worldNormal, viewDirection, screenPosition, albedo, metallic, roughness, 1.0, 0.0, 1.0, 0.0, 0.0);
                    }
                }
                return result;
            }

            float FetchPacked16(int idx, float4 v0, float4 v1, float4 v2, float4 v3)
            {
                int i = clamp(idx, 0, 15);
                float4 g = (i < 4) ? v0 : ((i < 8) ? v1 : ((i < 12) ? v2 : v3));
                int c = i & 3;
                return (c == 0) ? g.x : ((c == 1) ? g.y : ((c == 2) ? g.z : g.w));
            }

            void SampleTerrainCell(float rawIdx, float2 worldXZ,
                out float4 outAlbedo, out float4 outNormal, out float outMetallic)
            {
                int idx = clamp((int)floor(rawIdx + 0.5), 0, 12);
                float col = (float)(idx & 3);
                float row = (float)(idx >> 2);
                float4 bp = (_BlockParams.y > 0.001) ? _BlockParams : float4(0.0078125, 0.234375, 0.25, 0.0);
                float4 bs0 = (dot(_BlockScale0, _BlockScale0) > 0.001) ? _BlockScale0 : float4(25.0, 12.0, 18.0, 20.0);
                float4 bs1 = (dot(_BlockScale1, _BlockScale1) > 0.001) ? _BlockScale1 : float4(22.0, 22.0, 20.0, 18.0);
                float4 bs2 = (dot(_BlockScale2, _BlockScale2) > 0.001) ? _BlockScale2 : float4(22.0, 22.0, 12.0, 22.0);
                float4 bs3 = (dot(_BlockScale3, _BlockScale3) > 0.001) ? _BlockScale3 : float4(22.0, 1.0, 1.0, 1.0);
                float rawScale = FetchPacked16(idx, bs0, bs1, bs2, bs3);
                float scale = (rawScale > 0.0001 ? rawScale : 1.0) * 0.01;
                float smoothScale = FetchPacked16(idx, _SmoothnessScale0, _SmoothnessScale1, _SmoothnessScale2, _SmoothnessScale3);
                if (smoothScale < 0.001) smoothScale = 1.0;
                float metal = FetchPacked16(idx, _MetallicScale0, _MetallicScale1, _MetallicScale2, _MetallicScale3);

                float2 tiled = worldXZ * scale;
                float2 dx = ddx(tiled) * bp.y * 0.85;
                float2 dy = ddy(tiled) * bp.y * 0.85;
                float2 cellUV = float2(col, row) * 0.25 + frac(tiled) * bp.yy + bp.xx;
                float4 alb = _MainTex.SampleGrad(_MainTexSampler, cellUV, dx, dy);
                alb.rgb = DecodeColorTexture(alb.rgb, _MainTex_SrgbDecode);
                alb.a = clamp(alb.a * smoothScale, 0.0, 1.0);
                outAlbedo = alb;
                outNormal = _BumpMap.SampleGrad(_BumpMapSampler, cellUV, dx, dy);
                outMetallic = saturate(metal);
            }

            float4 main(PSInput input) : SV_Target
            {
                float3 idxRgb = round(_IndexTex.Sample(_IndexTexSampler, input.vUV0).rgb * 16.0) - 1.0.xxx;
                float3 blend = _BlendTex.Sample(_BlendTexSampler, input.vUV0).rgb;

                float4 alb1, nrm1, alb2, nrm2, alb3, nrm3;
                float met1, met2, met3;
                SampleTerrainCell(idxRgb.r, input.vLocalXZ, alb1, nrm1, met1);
                SampleTerrainCell(idxRgb.g, input.vLocalXZ, alb2, nrm2, met2);
                SampleTerrainCell(idxRgb.b, input.vLocalXZ, alb3, nrm3, met3);

                float4 albedo = lerp(lerp(alb1, alb2, blend.r), alb3, blend.g);
                float4 nrmPack = lerp(lerp(nrm1, nrm2, blend.r), nrm3, blend.g);
                float metallic = lerp(lerp(met1, met2, blend.r), met3, blend.g);

                float3 baseColor = albedo.rgb * _Color.rgb;
                float smoothness = saturate(albedo.a);
                float perceptualRoughness = clamp(1.0 - smoothness, 0.04, 1.0);
                float roughness = perceptualRoughness * perceptualRoughness;
                float oneMinusReflectivity = 0.96 - metallic * 0.96;
                float3 diffColor = baseColor * oneMinusReflectivity;
                float3 specColor = lerp(0.04.xxx, baseColor, metallic);

                float3 tsNormal;
                tsNormal.xy = nrmPack.xy * 2.0 - 1.0;
                tsNormal.z = sqrt(max(1.0 - saturate(dot(tsNormal.xy, tsNormal.xy)), 0.0));
                float3 nW = normalize(input.vWorldNormal);
                float3 tW = normalize(input.vWorldTangent);
                float3 bW = normalize(input.vWorldBitangent);
                float3 worldNormal = normalize(tW * tsNormal.x + bW * tsNormal.y + nW * tsNormal.z);

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.vWorldPos);
                float bakedShadowMask = StandardSampleBakedShadowMask(input.vUV2, input.vUV0, _LightmapScaleOffset);
                float3 lmTint = length(_GlobalLightMapColor.rgb) > 0.001 ? _GlobalLightMapColor.rgb : 1.0.xxx;
                float3 reflTint = length(_ReflectionColor.rgb) > 0.001 ? _ReflectionColor.rgb : 1.0.xxx;

                // Exact Unity _TERRAIN GI: occlusion = 1.0, lightmap * _GlobalLightMapColor
                float3 gi = StandardCalculateGI(input.vWorldPos, worldNormal, input.vUV2, input.vUV0,
                    _LightmapScaleOffset, input.position.xy);
                if (_GIMode == 1) gi *= lmTint;
                float3 diffuseGI = gi * diffColor;

                // Exact Unity Unity_GlossyEnvironment_New (_TERRAIN -> * _ReflectionMultiplier) + BRDF2 surfaceReduction
                float nv = saturate(abs(dot(worldNormal, viewDir)));
                float surfaceReduction = 1.0 - roughness * perceptualRoughness * (0.6 - 0.08 * perceptualRoughness);
                float grazingTerm = saturate(smoothness + (1.0 - oneMinusReflectivity));
                float tPow = 1.0 - nv;
                tPow *= tPow;
                tPow *= tPow;
                float3 fresnelTerm = lerp(specColor, grazingTerm.xxx, tPow);

                float3 env = gi * 0.25;
                if (_ProbeCountWeights.x > 0.5)
                {
                    float3 R = reflect(-viewDir, worldNormal);
                    float3 dir0 = R;
                    if (_Probe0BoxMinProjection.w > 0.5)
                        dir0 = BoxProjectedCubemapDirection(R, input.vWorldPos, _Probe0PositionIntensity.xyz, _Probe0BoxMinProjection.xyz, _Probe0BoxMaxMips.xyz);
                    dir0 = RotateCubemapDirY(dir0, _ProbeCountWeights.w);
                    float prMip = perceptualRoughness * (1.7 - 0.7 * perceptualRoughness);
                    float mip = prMip * max(_Probe0BoxMaxMips.w - 1.0, 0.0);
                    env = _SpecCube0.SampleLevel(_SpecCube0Sampler, dir0, mip).rgb * _Probe0PositionIntensity.w;
                }
                float3 specIBL = surfaceReduction * (env * reflTint * _ReflectionMultiplier) * fresnelTerm;

                // Exact Unity BRDF2_Unity_PBS_New direct sun + _BLOOM dual-lobe specular
                float3 directSun = 0.0.xxx;
                if (_StandardLightFlags.x != 0 && LightAffectsObject(_StandardLightFlags.w)
                    && !(_GIMode == 1 && XEngineGetMixedLightingMode(_BakedLightingFlags) == 3))
                {
                    float3 lightDir = normalize(_StandardDirectionalDirectionIntensity.xyz);
                    float nl = saturate(dot(worldNormal, lightDir));
                    if (nl > 0.0)
                    {
                        float shadow = (_ShadowParams0.x != 0.0)
                            ? StandardSampleDirectionalShadow(input.vWorldPos, worldNormal, input.position.xy) : 0.0;
                        float shadowFade = StandardComputeShadowFade(input.vWorldPos);
                        float mixedAtten = XEngineMixRealtimeAndBakedShadow(shadow, bakedShadowMask, shadowFade, _BakedLightingFlags);
                        float shadowFactor = StandardApplyScreenSpaceShadows(mixedAtten, input.position.xy);

                        float3 lightColLinear = pow(max(_StandardDirectionalColor.rgb, 0.0.xxx), 2.2)
                            * pow(max(_StandardDirectionalDirectionIntensity.w, 0.0), 2.2)
                            * SampleMainLightCookie(input.vWorldPos);
                        float3 radiance = lightColLinear * nl * shadowFactor;

                        float3 halfDir = normalize(lightDir + viewDir);
                        float nh = saturate(dot(worldNormal, halfDir));
                        float lh = saturate(dot(lightDir, halfDir));
                        float specTerm = SanguoTerrainSpecularTerm(nh, lh, roughness);
                        directSun = (diffColor + specTerm * specColor) * radiance;

                        if (_SpecularScale > 0.001)
                        {
                            float specRange = (_SpecularRange > 0.001) ? _SpecularRange : 1.0;
                            float pr2 = 1.0 - saturate(smoothness * specRange);
                            float r2 = pr2 * pr2;
                            float specTerm2 = SanguoTerrainSpecularTerm(nh, lh, r2);
                            directSun += specTerm2 * specColor * _SpecularScale * radiance;
                        }
                    }
                }

            #ifdef DIRECTIONAL_ONLY
                float3 localLights = 0.0.xxx;
            #else
                float3 localLights = SanguoTerrainEvaluateLocalLights(
                    input.vWorldPos, worldNormal, viewDir, input.position.xy,
                    baseColor, metallic, perceptualRoughness);
            #endif

                float3 color = clamp(diffuseGI + specIBL + directSun + localLights, 0.0.xxx, 10.0.xxx);
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, 0.0.xxx), 1.0);
            }
        }
    ENDSLANG
}

Pass "Prepass"
{
    Tags { "LightMode" = "Prepass" }
    Cull Back
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec3 vViewNormal;

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                gl_Position = xengine_MatVP * worldPos;
                #ifdef HAS_NORMALS
                    vec3 wn = mat3(transpose(xengine_WorldToObject)) * vertexNormal;
                #else
                    vec3 wn = vec3(0.0, 1.0, 0.0);
                #endif
                vec3 vn = mat3(xengine_MatV) * wn;
                vViewNormal = dot(vn, vn) > 1e-8 ? normalize(vn) : vec3(0.0, 0.0, 1.0);
            }
        }
        Fragment
        {
            layout (location = 0) out vec4 fragColor;
            in vec3 vViewNormal;
            void main()
            {
                fragColor = vec4(normalize(vViewNormal) * 0.5 + 0.5, 1.0);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #include "XEngineCG"
            struct VSInput
            {
                float3 vertexPosition : POSITION;
                #ifdef HAS_NORMALS
                    float3 vertexNormal : NORMAL;
                #endif
            };
            struct VSOutput
            {
                float4 position : SV_Position;
                float3 vViewNormal : TEXCOORD0;
            };
            VSOutput main(VSInput input)
            {
                VSOutput o;
                float4 worldPos = mul(xengine_ObjectToWorld, float4(input.vertexPosition, 1.0));
                o.position = mul(xengine_MatVP, worldPos);
                #ifdef HAS_NORMALS
                    float3 wn = mul(transpose((float3x3)xengine_WorldToObject), input.vertexNormal);
                #else
                    float3 wn = float3(0.0, 1.0, 0.0);
                #endif
                float3 vn = mul((float3x3)xengine_MatV, wn);
                o.vViewNormal = dot(vn, vn) > 1e-8 ? normalize(vn) : float3(0.0, 0.0, 1.0);
                return o;
            }
        }
        Fragment
        {
            struct PSInput
            {
                float4 position : SV_Position;
                float3 vViewNormal : TEXCOORD0;
            };
            float4 main(PSInput input) : SV_Target
            {
                return float4(normalize(input.vViewNormal) * 0.5 + 0.5, 1.0);
            }
        }
    ENDSLANG
}

Pass "ShadowCaster"
{
    Tags { "LightMode" = "ShadowCaster" }
    Cull Back
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            void main()
            {
                gl_Position = ApplyShadowPancakeClamp(TransformClip(vertexPosition));
            }
        }
        Fragment
        {
            void main()
            {
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #include "XEngineCG"
            struct VSInput { float3 vertexPosition : POSITION; };
            struct VSOutput { float4 position : SV_Position; };
            VSOutput main(VSInput input)
            {
                VSOutput o;
                o.position = ApplyShadowPancakeClamp(TransformClip(input.vertexPosition));
                return o;
            }
        }
        Fragment
        {
            struct PSInput { float4 position : SV_Position; };
            void main(PSInput input) {}
        }
    ENDSLANG
}
