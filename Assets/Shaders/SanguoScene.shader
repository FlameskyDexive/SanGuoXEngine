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
    _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 0.8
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
            uniform float _OcclusionStrength;
            uniform float _SceneLodTier;
            uniform float _SpecularRange;
            uniform float _SpecularScale;
            uniform float _MainTex_SrgbDecode;
            uniform float _EmissionTex_SrgbDecode;

            uniform vec4 _GlobalLightMapColor;
            uniform vec4 _ReflectionColor;
            uniform vec4 TK_LOD2Color;
            uniform vec4 _CustomEmissionColor;
            uniform float _LodFogOpacity;

            void main()
            {
                if (!XEngineLodDitherVisible(_LodFade, gl_FragCoord.xy))
                    discard;

                vec4 albedo = texture(_MainTex, vUV0);
                albedo.rgb = DecodeColorTexture(albedo.rgb, _MainTex_SrgbDecode);
                vec4 mainCol = (dot(_MainColor.rgb, vec3(1.0)) > 0.001) ? _MainColor : vec4(1.0, 1.0, 1.0, 1.0);
                albedo *= mainCol;
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;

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

                vec3 surf = texture(_SurfaceTex, vUV0).rgb;
                float rawAo = clamp(1.0 - (1.0 - surf.r) * _OcclusionStrength, 0.0, 1.0);
                float ao = mix(0.55, 1.0, rawAo);
                float roughness = clamp(max(surf.g, 0.58), 0.04, 1.0);
                float metallic = clamp(surf.b, 0.0, 1.0);

                vec3 tsNormal = texture(_NormalTex, vUV0).rgb * 2.0 - 1.0;
                mat3 tbn = mat3(normalize(vWorldTangent), normalize(vWorldBitangent), normalize(vWorldNormal));
                vec3 worldNormal = normalize(tbn * tsNormal);

                vec3 viewDir = normalize(_WorldSpaceCameraPos - vWorldPos);
                float bakedShadowMask = SampleBakedShadowMask(vUV2, vUV0, _LightmapScaleOffset);

                vec3 gi = CalculateGI(vWorldPos, worldNormal, vUV2, vUV0, _LightmapScaleOffset);
                if (_GIMode == 1) gi *= lmTint;
                float hemi = worldNormal.y * 0.5 + 0.5;
                vec3 skyFloor = mix(vec3(0.035, 0.030, 0.026), vec3(0.075, 0.065, 0.056), hemi);
                gi = max(gi, skyFloor);

                vec3 diffuseGI = gi * albedo.rgb * (1.0 - metallic) * ao;
                vec3 specIBL = vec3(0.0);
                if (_SceneLodTier < 0.5)
                {
                    vec3 f0 = mix(vec3(0.04), albedo.rgb, metallic);
                    specIBL = MixIndirectSpecular(gi * 0.25, vWorldPos, worldNormal, viewDir, f0, roughness)
                        * reflTint * ao;
                }

                vec3 direct = CalculateForwardLightingWithShadowMask(
                    vWorldPos, worldNormal, viewDir,
                    albedo.rgb, metallic, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, bakedShadowMask, false);

                vec3 emission = DecodeColorTexture(texture(_EmissionTex, vUV0).rgb, _EmissionTex_SrgbDecode)
                    * _EmissionIntensity * emiTint;

                vec3 color = diffuseGI + specIBL + direct + emission;
                float fogDist = length(_WorldSpaceCameraPos - vWorldPos);
                float fogFactor = clamp((fogDist - 85.0) / 420.0, 0.0, 0.55);
                color = mix(color, vec3(0.68, 0.54, 0.42), fogFactor);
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
                float _AlphaClip;
                float _AlphaCutoff;
                float _EmissionIntensity;
                float _OcclusionStrength;
                float _SceneLodTier;
                float _SpecularRange;
                float _SpecularScale;
                float _MainTex_SrgbDecode;
                float _EmissionTex_SrgbDecode;
                float _Cull;
                float _LodFogOpacity;
                float _Pad0;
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
                float _AlphaClip;
                float _AlphaCutoff;
                float _EmissionIntensity;
                float _OcclusionStrength;
                float _SceneLodTier;
                float _SpecularRange;
                float _SpecularScale;
                float _MainTex_SrgbDecode;
                float _EmissionTex_SrgbDecode;
                float _Cull;
                float _LodFogOpacity;
                float _Pad0;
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

            float4 main(PSInput input) : SV_Target
            {
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;

                float4 albedo = _MainTex.Sample(_MainTexSampler, input.vUV0);
                albedo.rgb = DecodeColorTexture(albedo.rgb, _MainTex_SrgbDecode);
                float4 mainCol = (dot(_MainColor.rgb, 1.0.xxx) > 0.001) ? _MainColor : float4(1.0, 1.0, 1.0, 1.0);
                albedo *= mainCol;
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;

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

                float3 surf = _SurfaceTex.Sample(_SurfaceTexSampler, input.vUV0).rgb;
                float rawAo = saturate(1.0 - (1.0 - surf.r) * _OcclusionStrength);
                float ao = lerp(0.55, 1.0, rawAo);
                float roughness = clamp(max(surf.g, 0.58), 0.04, 1.0);
                float metallic = saturate(surf.b);

                float3 tsNormal = _NormalTex.Sample(_NormalTexSampler, input.vUV0).rgb * 2.0 - 1.0;
                float3 nW = normalize(input.vWorldNormal);
                float3 tW = normalize(input.vWorldTangent);
                float3 bW = normalize(input.vWorldBitangent);
                float3 worldNormal = normalize(tW * tsNormal.x + bW * tsNormal.y + nW * tsNormal.z);

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.vWorldPos);
                float bakedShadowMask = StandardSampleBakedShadowMask(input.vUV2, input.vUV0, input.vInstanceLightmapScaleOffset);

                float3 gi = StandardCalculateGI(input.vWorldPos, worldNormal, input.vUV2, input.vUV0,
                    input.vInstanceLightmapScaleOffset, input.position.xy);
                if (_GIMode == 1) gi *= lmTint;
                float hemi = worldNormal.y * 0.5 + 0.5;
                float3 skyFloor = lerp(float3(0.035, 0.030, 0.026), float3(0.075, 0.065, 0.056), hemi);
                gi = max(gi, skyFloor);

                float3 diffuseGI = gi * albedo.rgb * (1.0 - metallic) * ao;
                float3 specIBL = 0.0.xxx;
                if (_SceneLodTier < 0.5)
                {
                    float3 f0 = lerp(0.04.xxx, albedo.rgb, metallic);
                    specIBL = MixIndirectSpecular(gi * 0.25, input.vWorldPos, worldNormal, viewDir, f0, roughness)
                        * reflTint * ao;
                }

                float3 direct = StandardCalculateLightingWithShadowMask(
                    input.vWorldPos, worldNormal, viewDir, input.position.xy,
                    albedo.rgb, metallic, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, bakedShadowMask);

                float3 emission = DecodeColorTexture(_EmissionTex.Sample(_EmissionTexSampler, input.vUV0).rgb,
                    _EmissionTex_SrgbDecode) * _EmissionIntensity * emiTint;

                float3 color = diffuseGI + specIBL + direct + emission;
                float fogDist = length(_WorldSpaceCameraPos - input.vWorldPos);
                float fogFactor = clamp((fogDist - 85.0) / 420.0, 0.0, 0.55);
                color = lerp(color, float3(0.68, 0.54, 0.42), fogFactor);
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
                if (!XEngineLodDitherVisible(_LodFade, gl_FragCoord.xy))
                    discard;
                if (_AlphaClip > 0.5)
                {
                    float a = texture(_MainTex, vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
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
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;
                if (_AlphaClip > 0.5)
                {
                    float a = _MainTex.Sample(_MainTexSampler, input.vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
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
                if (!XEngineLodDitherVisible(_LodFade, gl_FragCoord.xy))
                    discard;
                if (_AlphaClip > 0.5)
                {
                    float a = texture(_MainTex, vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
                gl_FragDepth = gl_FragCoord.z;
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
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;
                if (_AlphaClip > 0.5)
                {
                    float a = _MainTex.Sample(_MainTexSampler, input.vUV0).a * _MainColor.a;
                    if (a < _AlphaCutoff) discard;
                }
            }
        }
    ENDSLANG
}
