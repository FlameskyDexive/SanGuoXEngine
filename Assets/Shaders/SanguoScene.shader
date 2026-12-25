Shader "Sanguo/Scene"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_UV2")
    Variant("HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("GPU_INSTANCING")
    Variant("GPU_INSTANCING", "HAS_UV")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_UV2")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "HAS_UV")
    Variant("DIRECTIONAL_ONLY", "HAS_UV", "HAS_UV2")
    Variant("DIRECTIONAL_ONLY", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "GPU_INSTANCING")
    Variant("DIRECTIONAL_ONLY", "GPU_INSTANCING", "HAS_UV")
    Variant("DIRECTIONAL_ONLY", "GPU_INSTANCING", "HAS_UV", "HAS_UV2")
    Variant("DIRECTIONAL_ONLY", "GPU_INSTANCING", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "GPU_INSTANCING", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "_ALPHATEST_ON", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("DIRECTIONAL_ONLY", "_ALPHATEST_ON", "GPU_INSTANCING", "HAS_UV", "HAS_UV2", "HAS_NORMALS", "HAS_TANGENTS")
}

Properties
{
    [HideInInspector] _Cull ("Render Face", Float) = 2.0
    [HideInInspector] _AlphaClip ("Alpha Clipping", Float) = 0.0
    _AlphaCutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
    [MainTexture] _MainTex ("Base Map", Texture2D) = "white"
    [HideInInspector] _Tiling ("Tiling", Vector2) = (1.0, 1.0)
    [HideInInspector] _Offset ("Offset", Vector2) = (0.0, 0.0)
    [MainColor] _MainColor ("Base Color", Color) = (1.0, 1.0, 1.0, 1.0)
    [Normal][NoScaleOffset] _NormalTex ("Normal Map", Texture2D) = "normal"
    [NoScaleOffset] _SurfaceTex ("Surface Map (R 1-AO, G Roughness, B Metallic)", Texture2D) = "surface"
    [NoScaleOffset] _EmissionTex ("Emission Map", Texture2D) = "emission"
    _EmissionIntensity ("Emission Intensity", Float) = 0.0
    _CustomEmission ("Custom Emission Enable", Float) = 0.0
    _EmissionColor ("Emission Color", Color) = (0.0, 0.0, 0.0, 1.0)
    _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 0.8
    _GlossMapScale ("Smoothness Scale", Range(0.0, 1.0)) = 1.0
    _LodGlossintensity ("LOD1 Specular Scale", Float) = 1.0
    _BumpScale ("Normal Scale", Float) = 1.0
    _SceneLodTier ("Scene LOD Tier (0=LOD0, 1=LOD1, 2=LOD2)", Float) = 0.0
    _SpecularRange ("Specular Bloom Range", Float) = 1.0
    _SpecularScale ("Specular Bloom Scale", Float) = 0.0
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
    _EmissionTex_SrgbDecode ("EmissionTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Opaque" }
    Cull [_Cull]
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform vec2 _Tiling;
            uniform vec2 _Offset;

            out vec2 vUV0;
            out vec2 vUV2;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;
            out vec3 vWorldTangent;
            out vec3 vWorldBitangent;

            void main()
            {
                mat4 modelMat = GetModelMatrix();
                vec4 worldPos = modelMat * vec4(vertexPosition, 1.0);
                vWorldPos = worldPos.xyz;
                gl_Position = xengine_MatVP * worldPos;
                vec2 tile = (abs(_Tiling.x) + abs(_Tiling.y) > 0.0001) ? _Tiling : vec2(1.0, 1.0);
                vUV0 = vertexTexCoord0 * tile + _Offset;
                #ifdef HAS_UV2
                    vUV2 = vertexTexCoord1;
                #else
                    vUV2 = vUV0;
                #endif

                #ifdef GPU_INSTANCING
                    mat3 normalMat = transpose(inverse(mat3(modelMat)));
                #else
                    mat3 normalMat = mat3(transpose(xengine_WorldToObject));
                #endif
                #ifdef HAS_NORMALS
                    vec3 nRaw = normalMat * vertexNormal;
                    vec3 n = dot(nRaw, nRaw) > 1e-8 ? normalize(nRaw) : vec3(0.0, 1.0, 0.0);
                #else
                    vec3 n = vec3(0.0, 1.0, 0.0);
                #endif
                #ifdef HAS_TANGENTS
                    vec3 tRaw = mat3(modelMat) * vertexTangent.xyz;
                    tRaw = tRaw - n * dot(n, tRaw);
                    vec3 t;
                    vec3 b;
                    if (dot(tRaw, tRaw) > 1e-8)
                    {
                        t = normalize(tRaw);
                        b = cross(n, t) * (abs(vertexTangent.w) > 0.5 ? vertexTangent.w : 1.0);
                    }
                    else
                    {
                        vec3 up = abs(n.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
                        t = normalize(cross(up, n));
                        b = cross(n, t);
                    }
                #else
                    vec3 up = abs(n.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
                    vec3 t = normalize(cross(up, n));
                    vec3 b = cross(n, t);
                #endif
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
            in vec3 vWorldNormal;
            in vec3 vWorldTangent;
            in vec3 vWorldBitangent;

            uniform sampler2D _MainTex;
            uniform sampler2D _NormalTex;
            uniform sampler2D _SurfaceTex;
            uniform sampler2D _EmissionTex;

            uniform vec4 _MainColor;
            uniform float _AlphaClip;
            uniform float _AlphaCutoff;
            uniform float _EmissionIntensity;
            uniform float _CustomEmission;
            uniform vec4 _EmissionColor;
            uniform float _OcclusionStrength;
            uniform float _GlossMapScale;
            uniform float _LodGlossintensity;
            uniform float _BumpScale;
            uniform float _SceneLodTier;
            uniform float _SpecularRange;
            uniform float _SpecularScale;
            uniform float _MainTex_SrgbDecode;
            uniform float _EmissionTex_SrgbDecode;

            uniform vec4 _GlobalLightMapColor;
            uniform vec4 _ReflectionColor;
            uniform vec4 TK_LOD2Color;
            uniform vec4 _CustomEmissionColor;
            uniform float _GlobalRef;
            uniform float _GlobalMetallicRef;
            uniform float _LodFogOpacity;

            float SanguoSpecularTerm(float nh, float lh, float roughness)
            {
                float a2 = roughness * roughness;
                float d = nh * nh * (a2 - 1.0) + 1.00001;
                return a2 / (max(0.1, lh * lh) * (roughness + 0.5) * (d * d) * 4.0);
            }

            void main()
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, gl_FragCoord.xy))
                    discard;
            #endif

                vec4 albedo = texture(_MainTex, vUV0);
                albedo.rgb = DecodeColorTexture(albedo.rgb, _MainTex_SrgbDecode);
                vec4 mainCol = (dot(_MainColor.rgb, vec3(1.0)) > 0.001) ? _MainColor : vec4(1.0, 1.0, 1.0, 1.0);
                albedo *= mainCol;
            #ifdef _ALPHATEST_ON
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;
            #endif

                vec3 lmTint = length(_GlobalLightMapColor.rgb) > 0.001 ? _GlobalLightMapColor.rgb : vec3(1.0);
                vec3 reflTint = length(_ReflectionColor.rgb) > 0.001 ? _ReflectionColor.rgb : vec3(1.0);
                vec3 lod2Tint = length(TK_LOD2Color.rgb) > 0.001 ? TK_LOD2Color.rgb : vec3(1.0);
                vec3 emiTint = length(_CustomEmissionColor.rgb) > 0.001 ? _CustomEmissionColor.rgb : vec3(1.0);

                // Tier 2 (S_Standard_Scene_Lod2 / BRDF5): fast lightmap + TK_LOD2Color + height fog
                if (_SceneLodTier > 1.5)
                {
                    vec3 nW = normalize(vWorldNormal);
                    vec3 gi = CalculateGI(vWorldPos, nW, vUV2, vUV0, _LightmapScaleOffset);
                    if (_GIMode == 1) gi *= lmTint;
                    vec3 col = albedo.rgb * gi * lod2Tint;
                    vec3 fogged = ApplyFog(col, vWorldPos);
                    float lodOpacity = _LodFogOpacity > 0.001 ? clamp(_LodFogOpacity, 0.0, 1.0) : 0.801;
                    col = mix(col, fogged, lodOpacity);
                    fragColor = vec4(max(col, vec3(0.0)), 1.0);
                    return;
                }

                // Exact Unity RayPbrShader MetallicSetup: _SurfaceTex = (1-AO, 1-Smoothness, Metallic)
                vec3 surf = texture(_SurfaceTex, vUV0).rgb;
                float occScale = (_OcclusionStrength > 0.001) ? _OcclusionStrength : 0.8;
                float ao = clamp(1.0 - surf.r, 0.0, 1.0) * occScale;
                float glossScale = (_GlossMapScale > 0.001) ? _GlossMapScale : 1.0;
                float smoothness = clamp((1.0 - surf.g) * glossScale, 0.0, 1.0);
                float perceptualRoughness = clamp(1.0 - smoothness, 0.04, 1.0);
                float roughness = perceptualRoughness * perceptualRoughness;
                float metallic = clamp(surf.b, 0.0, 1.0);
                float oneMinusReflectivity = 0.96 - metallic * 0.96;
                vec3 diffColor = albedo.rgb * oneMinusReflectivity;
                vec3 specColor = mix(vec3(0.04), albedo.rgb, metallic);

                vec3 tsNormal = texture(_NormalTex, vUV0).rgb * 2.0 - 1.0;
                float bumpScale = (_BumpScale > 0.001) ? _BumpScale : 1.0;
                tsNormal.xy *= bumpScale;
                tsNormal.z = sqrt(max(1.0 - clamp(dot(tsNormal.xy, tsNormal.xy), 0.0, 1.0), 0.0));
                mat3 tbn = mat3(normalize(vWorldTangent), normalize(vWorldBitangent), normalize(vWorldNormal));
                vec3 worldNormal = normalize(tbn * tsNormal);

                vec3 viewDir = normalize(_WorldSpaceCameraPos - vWorldPos);
                float bakedShadowMask = SampleBakedShadowMask(vUV2, vUV0, _LightmapScaleOffset);

                vec3 gi = CalculateGI(vWorldPos, worldNormal, vUV2, vUV0, _LightmapScaleOffset);
                if (_GIMode == 1) gi *= lmTint;
                vec3 diffuseGI = gi * diffColor * ao;

                // Exact Unity Unity_GlossyEnvironment_New + BRDF2 surfaceReduction * FresnelLerpFast
                vec3 specIBL = vec3(0.0);
                if (_SceneLodTier < 0.5)
                {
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
                    float globalRef = (_GlobalRef > 0.001) ? _GlobalRef : 0.3;
                    float globalMetalRef = (_GlobalMetallicRef > 0.001) ? _GlobalMetallicRef : 0.5;
                    float refScale = mix(globalRef, globalMetalRef, step(0.01, metallic));
                    specIBL = surfaceReduction * (env * reflTint * refScale * ao) * fresnelTerm;
                }

                // Exact Unity BRDF2_Unity_PBS_New direct sun + _BLOOM dual-lobe specular (AO never darkens direct light)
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
                        float specTerm = SanguoSpecularTerm(nh, lh, roughness);
                        float lodSpecMult = (_SceneLodTier > 0.5 && _LodGlossintensity > 0.001) ? _LodGlossintensity : 1.0;
                        directSun = (diffColor + specTerm * specColor * lodSpecMult) * radiance;

                        if (_SceneLodTier < 0.5 && _SpecularScale > 0.001)
                        {
                            float specRange = (_SpecularRange > 0.001) ? _SpecularRange : 1.0;
                            float pr2 = 1.0 - clamp(smoothness * specRange, 0.0, 1.0);
                            float r2 = pr2 * pr2;
                            float specTerm2 = SanguoSpecularTerm(nh, lh, r2);
                            directSun += specTerm2 * specColor * _SpecularScale * radiance;
                        }
                    }
                }

                // Local lights only (suppress directional to avoid double counting; AO = 1.0 for direct light)
            #ifdef DIRECTIONAL_ONLY
                vec3 localLights = vec3(0.0);
            #else
                vec3 localLights = CalculateForwardLightingWithShadowMask(
                    vWorldPos, worldNormal, viewDir,
                    albedo.rgb, metallic, perceptualRoughness, 1.0,
                    0.0, 1.0, 0.0, 0.0, bakedShadowMask, true);
            #endif

                vec3 emission = vec3(0.0);
                if (_CustomEmission > 0.5)
                {
                    float emiMask = texture(_EmissionTex, vUV0).b;
                    emission = diffColor * emiMask * _EmissionColor.rgb * emiTint;
                }
                else if (_EmissionIntensity > 0.001)
                {
                    emission = DecodeColorTexture(texture(_EmissionTex, vUV0).rgb, _EmissionTex_SrgbDecode)
                        * _EmissionIntensity * emiTint;
                }

                vec3 color = clamp(diffuseGI + specIBL + directSun + localLights + emission, vec3(0.0), vec3(10.0));
                color = ApplyFog(color, vWorldPos);
                fragColor = vec4(max(color, vec3(0.0)), 1.0);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer SanguoSceneProperties : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float4 _EmissionColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _EmissionIntensity;
                float _CustomEmission;
                float _OcclusionStrength;
                float _GlossMapScale;
                float _LodGlossintensity;
                float _BumpScale;
                float _SceneLodTier;
                float _SpecularRange;
                float _SpecularScale;
                float _MainTex_SrgbDecode;
                float _EmissionTex_SrgbDecode;
                float _Cull;
                float _LodFogOpacity;
                float _GlobalRef;
                float _GlobalMetallicRef;
                float3 _Pad0;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float4 TK_LOD2Color;
                float4 _CustomEmissionColor;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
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
                float4 vInstanceLightmapScaleOffset : TEXCOORD6;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                VSOutput o;
                float4x4 objToWorld = XENGINE_MATRIX_M;
                float4 worldPos = mul(objToWorld, float4(input.vertexPosition, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.position = mul(xengine_MatVP, worldPos);
                #ifdef HAS_UV
                    float2 tile = (abs(_Tiling.x) + abs(_Tiling.y) > 0.0001) ? _Tiling : float2(1.0, 1.0);
                    o.vUV0 = input.vertexTexCoord0 * tile + _Offset;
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
                #if defined(GPU_INSTANCING) && defined(XENGINE_STANDARD_INSTANCE_VERTEX)
                    float3 n = normalize(mul((float3x3)objToWorld, nLocal));
                    o.vInstanceLightmapScaleOffset = xengine_InstanceCustomData;
                #else
                    float3 n = normalize(mul(transpose((float3x3)xengine_WorldToObject), nLocal));
                    o.vInstanceLightmapScaleOffset = _LightmapScaleOffset;
                #endif

                #ifdef HAS_TANGENTS
                    float3 t = normalize(mul((float3x3)objToWorld, input.vertexTangent.xyz));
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
            #include "StandardLighting"
            #include "ShaderLibrary/ImageBasedLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _NormalTex : register(t1);
            SamplerState _NormalTexSampler : register(s1);
            Texture2D _SurfaceTex : register(t2);
            SamplerState _SurfaceTexSampler : register(s2);
            Texture2D _EmissionTex : register(t3);
            SamplerState _EmissionTexSampler : register(s3);

            cbuffer SanguoSceneProperties : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float4 _EmissionColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _EmissionIntensity;
                float _CustomEmission;
                float _OcclusionStrength;
                float _GlossMapScale;
                float _LodGlossintensity;
                float _BumpScale;
                float _SceneLodTier;
                float _SpecularRange;
                float _SpecularScale;
                float _MainTex_SrgbDecode;
                float _EmissionTex_SrgbDecode;
                float _Cull;
                float _LodFogOpacity;
                float _GlobalRef;
                float _GlobalMetallicRef;
                float3 _Pad0;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float4 TK_LOD2Color;
                float4 _CustomEmissionColor;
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
                float4 vInstanceLightmapScaleOffset : TEXCOORD6;
            };

            float SanguoSpecularTerm(float nh, float lh, float roughness)
            {
                float a2 = roughness * roughness;
                float d = nh * nh * (a2 - 1.0) + 1.00001;
                return a2 / (max(0.1, lh * lh) * (roughness + 0.5) * (d * d) * 4.0);
            }

            float3 SanguoEvaluateLocalLights(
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

            float4 main(PSInput input) : SV_Target
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;
            #endif

                float4 albedo = _MainTex.Sample(_MainTexSampler, input.vUV0);
                albedo.rgb = DecodeColorTexture(albedo.rgb, _MainTex_SrgbDecode);
                float4 mainCol = (dot(_MainColor.rgb, 1.0.xxx) > 0.001) ? _MainColor : float4(1.0, 1.0, 1.0, 1.0);
                albedo *= mainCol;
            #ifdef _ALPHATEST_ON
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;
            #endif

                float3 lmTint = length(_GlobalLightMapColor.rgb) > 0.001 ? _GlobalLightMapColor.rgb : 1.0.xxx;
                float3 reflTint = length(_ReflectionColor.rgb) > 0.001 ? _ReflectionColor.rgb : 1.0.xxx;
                float3 lod2Tint = length(TK_LOD2Color.rgb) > 0.001 ? TK_LOD2Color.rgb : 1.0.xxx;
                float3 emiTint = length(_CustomEmissionColor.rgb) > 0.001 ? _CustomEmissionColor.rgb : 1.0.xxx;

                if (_SceneLodTier > 1.5)
                {
                    float3 nW = normalize(input.vWorldNormal);
                    float3 gi = StandardCalculateGI(input.vWorldPos, nW, input.vUV2, input.vUV0,
                        input.vInstanceLightmapScaleOffset, input.position.xy);
                    if (_GIMode == 1) gi *= lmTint;
                    float3 col = albedo.rgb * gi * lod2Tint;
                    float3 fogged = StandardApplyFog(col, input.vWorldPos);
                    float lodOpacity = _LodFogOpacity > 0.001 ? saturate(_LodFogOpacity) : 0.801;
                    col = lerp(col, fogged, lodOpacity);
                    return float4(max(col, 0.0.xxx), 1.0);
                }

                // Exact Unity RayPbrShader MetallicSetup: _SurfaceTex = (1-AO, 1-Smoothness, Metallic)
                float3 surf = _SurfaceTex.Sample(_SurfaceTexSampler, input.vUV0).rgb;
                float occScale = (_OcclusionStrength > 0.001) ? _OcclusionStrength : 0.8;
                float ao = saturate(1.0 - surf.r) * occScale;
                float glossScale = (_GlossMapScale > 0.001) ? _GlossMapScale : 1.0;
                float smoothness = saturate((1.0 - surf.g) * glossScale);
                float perceptualRoughness = clamp(1.0 - smoothness, 0.04, 1.0);
                float roughness = perceptualRoughness * perceptualRoughness;
                float metallic = saturate(surf.b);
                float oneMinusReflectivity = 0.96 - metallic * 0.96;
                float3 diffColor = albedo.rgb * oneMinusReflectivity;
                float3 specColor = lerp(0.04.xxx, albedo.rgb, metallic);

                float3 tsNormal = _NormalTex.Sample(_NormalTexSampler, input.vUV0).rgb * 2.0 - 1.0;
                float bumpScale = (_BumpScale > 0.001) ? _BumpScale : 1.0;
                tsNormal.xy *= bumpScale;
                tsNormal.z = sqrt(max(1.0 - saturate(dot(tsNormal.xy, tsNormal.xy)), 0.0));
                float3 nW = normalize(input.vWorldNormal);
                float3 tW = normalize(input.vWorldTangent);
                float3 bW = normalize(input.vWorldBitangent);
                float3 worldNormal = normalize(tW * tsNormal.x + bW * tsNormal.y + nW * tsNormal.z);

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.vWorldPos);
                float bakedShadowMask = StandardSampleBakedShadowMask(input.vUV2, input.vUV0, input.vInstanceLightmapScaleOffset);

                float3 gi = StandardCalculateGI(input.vWorldPos, worldNormal, input.vUV2, input.vUV0,
                    input.vInstanceLightmapScaleOffset, input.position.xy);
                if (_GIMode == 1) gi *= lmTint;
                float3 diffuseGI = gi * diffColor * ao;

                // Exact Unity Unity_GlossyEnvironment_New + BRDF2 surfaceReduction * FresnelLerpFast
                float3 specIBL = 0.0.xxx;
                if (_SceneLodTier < 0.5)
                {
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
                    float globalRef = (_GlobalRef > 0.001) ? _GlobalRef : 0.3;
                    float globalMetalRef = (_GlobalMetallicRef > 0.001) ? _GlobalMetallicRef : 0.5;
                    float refScale = lerp(globalRef, globalMetalRef, step(0.01, metallic));
                    specIBL = surfaceReduction * (env * reflTint * refScale * ao) * fresnelTerm;
                }

                // Exact Unity BRDF2_Unity_PBS_New direct sun + _BLOOM dual-lobe specular (AO never darkens direct light)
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
                        float specTerm = SanguoSpecularTerm(nh, lh, roughness);
                        float lodSpecMult = (_SceneLodTier > 0.5 && _LodGlossintensity > 0.001) ? _LodGlossintensity : 1.0;
                        directSun = (diffColor + specTerm * specColor * lodSpecMult) * radiance;

                        if (_SceneLodTier < 0.5 && _SpecularScale > 0.001)
                        {
                            float specRange = (_SpecularRange > 0.001) ? _SpecularRange : 1.0;
                            float pr2 = 1.0 - saturate(smoothness * specRange);
                            float r2 = pr2 * pr2;
                            float specTerm2 = SanguoSpecularTerm(nh, lh, r2);
                            directSun += specTerm2 * specColor * _SpecularScale * radiance;
                        }
                    }
                }

            #ifdef DIRECTIONAL_ONLY
                float3 localLights = 0.0.xxx;
            #else
                float3 localLights = SanguoEvaluateLocalLights(
                    input.vWorldPos, worldNormal, viewDir, input.position.xy,
                    albedo.rgb, metallic, perceptualRoughness);
            #endif

                float3 emission = 0.0.xxx;
                if (_CustomEmission > 0.5)
                {
                    float emiMask = _EmissionTex.Sample(_EmissionTexSampler, input.vUV0).b;
                    emission = diffColor * emiMask * _EmissionColor.rgb * emiTint;
                }
                else if (_EmissionIntensity > 0.001)
                {
                    emission = DecodeColorTexture(_EmissionTex.Sample(_EmissionTexSampler, input.vUV0).rgb,
                        _EmissionTex_SrgbDecode) * _EmissionIntensity * emiTint;
                }

                float3 color = clamp(diffuseGI + specIBL + directSun + localLights + emission, 0.0.xxx, 10.0.xxx);
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, 0.0.xxx), 1.0);
            }
        }
    ENDSLANG
}

Pass "Prepass"
{
    Tags { "LightMode" = "Prepass" }
    Cull [_Cull]
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform vec2 _Tiling;
            uniform vec2 _Offset;
            out vec2 vUV0;
            out vec3 vViewNormal;

            void main()
            {
                mat4 modelMat = GetModelMatrix();
                gl_Position = xengine_MatVP * (modelMat * vec4(vertexPosition, 1.0));
                vec2 tile = (abs(_Tiling.x) + abs(_Tiling.y) > 0.0001) ? _Tiling : vec2(1.0, 1.0);
                vUV0 = vertexTexCoord0 * tile + _Offset;
                #ifdef HAS_NORMALS
                    vec3 wn = mat3(modelMat) * vertexNormal;
                #else
                    vec3 wn = vec3(0.0, 1.0, 0.0);
                #endif
                vec3 vn = mat3(xengine_MatV) * wn;
                vViewNormal = dot(vn, vn) > 1e-8 ? normalize(vn) : vec3(0.0, 0.0, 1.0);
            }
        }
        Fragment
        {
            #include "XEngineCG"
            layout (location = 0) out vec4 fragColor;
            in vec2 vUV0;
            in vec3 vViewNormal;
            uniform sampler2D _MainTex;
            uniform vec4 _MainColor;
            uniform float _AlphaClip;
            uniform float _AlphaCutoff;

            void main()
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, gl_FragCoord.xy))
                    discard;
            #endif
            #ifdef _ALPHATEST_ON
                if (_AlphaClip > 0.5)
                {
                    float a = texture(_MainTex, vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
            #endif
                fragColor = vec4(normalize(vViewNormal) * 0.5 + 0.5, 1.0);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer PrepassMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float2 _PadPre;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
                #ifdef HAS_UV
                    float2 vertexTexCoord0 : TEXCOORD0;
                #endif
                #ifdef HAS_NORMALS
                    float3 vertexNormal : NORMAL;
                #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vViewNormal : TEXCOORD1;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                VSOutput o;
                float4x4 objToWorld = XENGINE_MATRIX_M;
                float4 worldPos = mul(objToWorld, float4(input.vertexPosition, 1.0));
                o.position = mul(xengine_MatVP, worldPos);
                #ifdef HAS_UV
                    float2 tile = (abs(_Tiling.x) + abs(_Tiling.y) > 0.0001) ? _Tiling : float2(1.0, 1.0);
                    o.vUV0 = input.vertexTexCoord0 * tile + _Offset;
                #else
                    o.vUV0 = float2(0.0, 0.0);
                #endif
                #ifdef HAS_NORMALS
                    float3 wn = mul((float3x3)objToWorld, input.vertexNormal);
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
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer PrepassMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float2 _PadPre;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vViewNormal : TEXCOORD1;
            };

            float4 main(PSInput input) : SV_Target
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;
            #endif
            #ifdef _ALPHATEST_ON
                if (_AlphaClip > 0.5)
                {
                    float a = _MainTex.Sample(_MainTexSampler, input.vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
            #endif
                return float4(normalize(input.vViewNormal) * 0.5 + 0.5, 1.0);
            }
        }
    ENDSLANG
}

Pass "ShadowCaster"
{
    Tags { "LightMode" = "ShadowCaster" }
    Cull [_Cull]
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform vec2 _Tiling;
            uniform vec2 _Offset;
            out vec2 vUV0;

            void main()
            {
                gl_Position = ApplyShadowPancakeClamp(TransformClip(vertexPosition));
                vUV0 = vertexTexCoord0 * _Tiling + _Offset;
            }
        }
        Fragment
        {
            #include "XEngineCG"
            in vec2 vUV0;
            uniform sampler2D _MainTex;
            uniform vec4 _MainColor;
            uniform float _AlphaClip;
            uniform float _AlphaCutoff;

            void main()
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, gl_FragCoord.xy))
                    discard;
            #endif
            #ifdef _ALPHATEST_ON
                if (_AlphaClip > 0.5)
                {
                    float a = texture(_MainTex, vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
            #endif
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer ShadowMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float2 _PadSh;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
                #ifdef HAS_UV
                    float2 vertexTexCoord0 : TEXCOORD0;
                #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                VSOutput o;
                float4 worldPos = mul(XENGINE_MATRIX_M, float4(input.vertexPosition, 1.0));
                o.position = ApplyShadowPancakeClamp(mul(xengine_MatVP, worldPos));
                #ifdef HAS_UV
                    float2 tile = (abs(_Tiling.x) + abs(_Tiling.y) > 0.0001) ? _Tiling : float2(1.0, 1.0);
                    o.vUV0 = input.vertexTexCoord0 * tile + _Offset;
                #else
                    o.vUV0 = float2(0.0, 0.0);
                #endif
                return o;
            }
        }
        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer ShadowMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float2 _PadSh;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
            };

            void main(PSInput input)
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;
            #endif
            #ifdef _ALPHATEST_ON
                if (_AlphaClip > 0.5)
                {
                    float a = _MainTex.Sample(_MainTexSampler, input.vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
            #endif
            }
        }
    ENDSLANG
}
