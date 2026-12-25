Shader "Sanguo/ScenePlant"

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
    [HideInInspector] _Cull ("Render Face", Float) = 0.0
    [HideInInspector] _AlphaClip ("Alpha Clipping", Float) = 1.0
    _AlphaCutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
    [MainTexture] _MainTex ("Base Map", Texture2D) = "white"
    [HideInInspector] _Tiling ("Tiling", Vector2) = (1.0, 1.0)
    [HideInInspector] _Offset ("Offset", Vector2) = (0.0, 0.0)
    [MainColor] _MainColor ("Base Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _EmissionColor ("Grass Emission Color", Color) = (0.0, 0.0, 0.0, 1.0)
    _SpecularColor ("Plant Indirect Tint", Color) = (1.0, 1.0, 1.0, 1.0)
    _PlantMode ("Plant Mode (0=Plant, 1=Grass)", Float) = 0.0
    _SpecularRange ("Plant Direct Scale", Float) = 1.5
    _SpecularScale ("Plant Indirect Scale", Float) = 1.0
    _GrassRigidness ("Grass Indirect Scale", Float) = 1.0
    [Normal][NoScaleOffset] _NormalTex ("Normal Map", Texture2D) = "normal"
    [NoScaleOffset] _SurfaceTex ("Surface Map (R 1-AO, G Roughness, B Metallic)", Texture2D) = "surface"
    _Speed ("Wind Speed", Float) = 20.0
    _Rigidness ("Wind Rigidness", Float) = 1.0
    _SwayMax ("Wind Sway Max", Float) = 0.001
    _YOffset ("Wind Y Offset", Float) = 0.0
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Opaque", "DisableBatching" = "True" }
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
            uniform float _Speed;
            uniform float _Rigidness;
            uniform float _SwayMax;
            uniform float _YOffset;

            out vec2 vUV0;
            out vec2 vUV2;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;
            out vec3 vWorldTangent;
            out vec3 vWorldBitangent;

            void main()
            {
                mat4 modelMat = GetModelMatrix();
                vec3 localPos = vertexPosition;
                vec3 preWorld = (modelMat * vec4(localPos, 1.0)).xyz;
                float swayH = max(0.0, localPos.y - _YOffset);
                float rigid = max(_Rigidness, 0.001);
                float sx = sin(preWorld.x / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                float sz = sin(preWorld.z / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                localPos.x += sx * _SwayMax;
                localPos.z += sz * _SwayMax;

                vec4 worldPos = modelMat * vec4(localPos, 1.0);
                vWorldPos = worldPos.xyz;
                gl_Position = xengine_MatVP * worldPos;
                vUV0 = vertexTexCoord0 * _Tiling + _Offset;
                #ifdef HAS_UV2
                    vUV2 = vertexTexCoord1;
                #else
                    vUV2 = vertexTexCoord0;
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

            uniform vec4 _MainColor;
            uniform vec4 _EmissionColor;
            uniform vec4 _SpecularColor;
            uniform float _PlantMode;
            uniform float _SpecularRange;
            uniform float _SpecularScale;
            uniform float _GrassRigidness;
            uniform float _AlphaClip;
            uniform float _AlphaCutoff;
            uniform float _MainTex_SrgbDecode;
            uniform vec4 _GlobalLightMapColor;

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
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;

                vec3 surf = texture(_SurfaceTex, vUV0).rgb;
                float metallic = clamp(surf.b, 0.0, 1.0);
                vec3 diffColor = albedo.rgb * (0.96 - metallic * 0.96);

                vec3 tsNormal = texture(_NormalTex, vUV0).rgb * 2.0 - 1.0;
                mat3 tbn = mat3(normalize(vWorldTangent), normalize(vWorldBitangent), normalize(vWorldNormal));
                vec3 worldNormal = normalize(tbn * tsNormal);

                float bakedShadowMask = SampleBakedShadowMask(vUV2, vUV0, _LightmapScaleOffset);
                vec3 lmTint = length(_GlobalLightMapColor.rgb) > 0.001 ? _GlobalLightMapColor.rgb : vec3(1.0);

                // Exact Unity RayPbrShader BRDF3_Unity_PBS_New:
                // _GRASS (_PlantMode > 0.5): direct = diffColor * lightCol, indirect = gi * diffColor * _grassRigidness, + diffColor * _EmissionColor
                // _PLANT (_PlantMode <= 0.5): direct = diffColor * lightCol * _SpecularRange * nl, indirect = gi * diffColor * _SpecularScale * _SpecularColor
                vec3 gi = CalculateGI(vWorldPos, worldNormal, vUV2, vUV0, _LightmapScaleOffset);
                if (_GIMode == 1) gi *= lmTint;

                vec3 direct = vec3(0.0);
                if (_DirectionalLightEnabled != 0 && LightAffectsObject(_DirectionalLightRenderingLayers)
                    && !(_GIMode == 1 && XEngineGetMixedLightingMode(_BakedLightingFlags) == 3))
                {
                    vec3 lightDir = normalize(_DirectionalLightDirection);
                    float nl = clamp(dot(worldNormal, lightDir), 0.0, 1.0);
                    float directMask = (_PlantMode > 0.5) ? 1.0 : ((_SpecularRange > 0.001 ? _SpecularRange : 1.5) * nl);
                    if (directMask > 0.0)
                    {
                        float shadowFactor = 1.0;
                        if (_ReceiveShadows > 0.5)
                        {
                            float shadow = (_DirectionalLightShadowEnabled != 0)
                                ? SampleDirectionalShadow(vWorldPos, worldNormal) : 0.0;
                            float shadowFade = ComputeShadowFade(vWorldPos);
                            float mixedAtten = XEngineMixRealtimeAndBakedShadow(shadow, bakedShadowMask, shadowFade, _BakedLightingFlags);
                            shadowFactor = ApplyScreenSpaceShadows(mixedAtten);
                        }
                        vec3 lightColLinear = pow(max(_DirectionalLightColor, vec3(0.0)), vec3(2.2))
                            * pow(max(_DirectionalLightIntensity, 0.0), 2.2)
                            * SampleMainLightCookie(vWorldPos);
                        direct = diffColor * lightColLinear * directMask * shadowFactor;
                    }
                }

                vec3 specCol = (dot(_SpecularColor.rgb, vec3(1.0)) > 0.001) ? _SpecularColor.rgb : vec3(1.0);
                float plantIndScale = (_SpecularScale > 0.001) ? _SpecularScale : 1.0;
                float grassIndScale = (_GrassRigidness > 0.001) ? _GrassRigidness : 1.0;
                vec3 indirect = (_PlantMode > 0.5)
                    ? (gi * diffColor * grassIndScale)
                    : (gi * diffColor * plantIndScale * specCol);
                vec3 emission = (_PlantMode > 0.5) ? (diffColor * _EmissionColor.rgb) : vec3(0.0);
                vec3 color = clamp(indirect + direct + emission, vec3(0.0), vec3(10.0));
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

            cbuffer ScenePlantProperties : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float4 _EmissionColor;
                float4 _SpecularColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Speed;
                float _Rigidness;
                float _SwayMax;
                float _YOffset;
                float _MainTex_SrgbDecode;
                float _Cull;
                float _PlantMode;
                float _SpecularRange;
                float _SpecularScale;
                float _GrassRigidness;
                float4 _GlobalLightMapColor;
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

                float3 localPos = input.vertexPosition;
                float3 preWorld = mul(objToWorld, float4(localPos, 1.0)).xyz;
                float swayH = max(0.0, localPos.y - _YOffset);
                float rigid = max(_Rigidness, 0.001);
                float sx = sin(preWorld.x / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                float sz = sin(preWorld.z / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                localPos.x += sx * _SwayMax;
                localPos.z += sz * _SwayMax;

                float4 worldPos = mul(objToWorld, float4(localPos, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.position = mul(xengine_MatVP, worldPos);
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0 * _Tiling + _Offset;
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

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _NormalTex : register(t1);
            SamplerState _NormalTexSampler : register(s1);
            Texture2D _SurfaceTex : register(t2);
            SamplerState _SurfaceTexSampler : register(s2);

            cbuffer ScenePlantProperties : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float4 _EmissionColor;
                float4 _SpecularColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Speed;
                float _Rigidness;
                float _SwayMax;
                float _YOffset;
                float _MainTex_SrgbDecode;
                float _Cull;
                float _PlantMode;
                float _SpecularRange;
                float _SpecularScale;
                float _GrassRigidness;
                float4 _GlobalLightMapColor;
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

            float4 main(PSInput input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;
            #endif

                float4 albedo = _MainTex.Sample(_MainTexSampler, input.vUV0);
                albedo.rgb = DecodeColorTexture(albedo.rgb, _MainTex_SrgbDecode);
                float4 mainCol = (dot(_MainColor.rgb, 1.0.xxx) > 0.001) ? _MainColor : float4(1.0, 1.0, 1.0, 1.0);
                albedo *= mainCol;
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;

                float3 surf = _SurfaceTex.Sample(_SurfaceTexSampler, input.vUV0).rgb;
                float metallic = saturate(surf.b);
                float3 diffColor = albedo.rgb * (0.96 - metallic * 0.96);

                float3 tsNormal = _NormalTex.Sample(_NormalTexSampler, input.vUV0).rgb * 2.0 - 1.0;
                float3 nW = normalize(input.vWorldNormal);
                float3 tW = normalize(input.vWorldTangent);
                float3 bW = normalize(input.vWorldBitangent);
                float3 worldNormal = normalize(tW * tsNormal.x + bW * tsNormal.y + nW * tsNormal.z);

                float bakedShadowMask = StandardSampleBakedShadowMask(input.vUV2, input.vUV0, input.vInstanceLightmapScaleOffset);
                float3 lmTint = length(_GlobalLightMapColor.rgb) > 0.001 ? _GlobalLightMapColor.rgb : 1.0.xxx;

                // Exact Unity RayPbrShader BRDF3_Unity_PBS_New (_GRASS vs _PLANT)
                float3 gi = StandardCalculateGI(input.vWorldPos, worldNormal, input.vUV2, input.vUV0,
                    input.vInstanceLightmapScaleOffset, input.position.xy);
                if (_GIMode == 1) gi *= lmTint;

                float3 direct = 0.0.xxx;
                if (_StandardLightFlags.x != 0 && LightAffectsObject(_StandardLightFlags.w)
                    && !(_GIMode == 1 && XEngineGetMixedLightingMode(_BakedLightingFlags) == 3))
                {
                    float3 lightDir = normalize(_StandardDirectionalDirectionIntensity.xyz);
                    float nl = saturate(dot(worldNormal, lightDir));
                    float directMask = (_PlantMode > 0.5) ? 1.0 : ((_SpecularRange > 0.001 ? _SpecularRange : 1.5) * nl);
                    if (directMask > 0.0)
                    {
                        float shadowFactor = 1.0;
                        if (_ReceiveShadows > 0.5)
                        {
                            float shadow = (_ShadowParams0.x != 0.0)
                                ? StandardSampleDirectionalShadow(input.vWorldPos, worldNormal, input.position.xy) : 0.0;
                            float shadowFade = StandardComputeShadowFade(input.vWorldPos);
                            float mixedAtten = XEngineMixRealtimeAndBakedShadow(shadow, bakedShadowMask, shadowFade, _BakedLightingFlags);
                            shadowFactor = StandardApplyScreenSpaceShadows(mixedAtten, input.position.xy);
                        }
                        float3 lightColLinear = pow(max(_StandardDirectionalColor.rgb, 0.0.xxx), 2.2)
                            * pow(max(_StandardDirectionalDirectionIntensity.w, 0.0), 2.2)
                            * SampleMainLightCookie(input.vWorldPos);
                        direct = diffColor * lightColLinear * directMask * shadowFactor;
                    }
                }

                float3 specCol = (dot(_SpecularColor.rgb, 1.0.xxx) > 0.001) ? _SpecularColor.rgb : 1.0.xxx;
                float plantIndScale = (_SpecularScale > 0.001) ? _SpecularScale : 1.0;
                float grassIndScale = (_GrassRigidness > 0.001) ? _GrassRigidness : 1.0;
                float3 indirect = (_PlantMode > 0.5)
                    ? (gi * diffColor * grassIndScale)
                    : (gi * diffColor * plantIndScale * specCol);
                float3 emission = (_PlantMode > 0.5) ? (diffColor * _EmissionColor.rgb) : 0.0.xxx;
                float3 color = clamp(indirect + direct + emission, 0.0.xxx, 10.0.xxx);
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, 0.0.xxx), 1.0);
            }
        }
    ENDSLANG
}

Pass "Prepass"
{
    Tags { "LightMode" = "Prepass", "DisableBatching" = "True" }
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
            uniform float _Speed;
            uniform float _Rigidness;
            uniform float _SwayMax;
            uniform float _YOffset;
            out vec2 vUV0;

            void main()
            {
                mat4 modelMat = GetModelMatrix();
                vec3 localPos = vertexPosition;
                vec3 preWorld = (modelMat * vec4(localPos, 1.0)).xyz;
                float swayH = max(0.0, localPos.y - _YOffset);
                float rigid = max(_Rigidness, 0.001);
                float sx = sin(preWorld.x / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                float sz = sin(preWorld.z / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                localPos.x += sx * _SwayMax;
                localPos.z += sz * _SwayMax;
                vec4 worldPos = modelMat * vec4(localPos, 1.0);
                gl_Position = xengine_MatVP * worldPos;
                vUV0 = vertexTexCoord0 * _Tiling + _Offset;
            }
        }
        Fragment
        {
            #include "XEngineCG"
            layout (location = 0) out vec4 fragColor;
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
                if (_AlphaClip > 0.5 && texture(_MainTex, vUV0).a * _MainColor.a < _AlphaCutoff)
                    discard;
                fragColor = vec4(0.0, 0.0, 0.0, 1.0);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer PlantPrepassMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Speed;
                float _Rigidness;
                float _SwayMax;
                float _YOffset;
                float2 _PadPP;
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
                float4x4 objToWorld = XENGINE_MATRIX_M;
                float3 localPos = input.vertexPosition;
                float3 preWorld = mul(objToWorld, float4(localPos, 1.0)).xyz;
                float swayH = max(0.0, localPos.y - _YOffset);
                float rigid = max(_Rigidness, 0.001);
                float sx = sin(preWorld.x / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                float sz = sin(preWorld.z / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0;
                localPos.x += sx * _SwayMax;
                localPos.z += sz * _SwayMax;
                float4 worldPos = mul(objToWorld, float4(localPos, 1.0));
                o.position = mul(xengine_MatVP, worldPos);
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0 * _Tiling + _Offset;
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

            cbuffer PlantPrepassMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Speed;
                float _Rigidness;
                float _SwayMax;
                float _YOffset;
                float2 _PadPP;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target
            {
            #ifdef LOD_FADE_CROSSFADE
                if (!XEngineLodDitherVisible(_LodFade, input.position.xy))
                    discard;
            #endif
                if (_AlphaClip > 0.5 && _MainTex.Sample(_MainTexSampler, input.vUV0).a * _MainColor.a < _AlphaCutoff)
                    discard;
                return float4(0.0, 0.0, 0.0, 1.0);
            }
        }
    ENDSLANG
}

Pass "ShadowCaster"
{
    Tags { "LightMode" = "ShadowCaster", "DisableBatching" = "True" }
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
            uniform float _Speed;
            uniform float _Rigidness;
            uniform float _SwayMax;
            uniform float _YOffset;
            out vec2 vUV0;

            void main()
            {
                mat4 modelMat = GetModelMatrix();
                vec3 localPos = vertexPosition;
                vec3 preWorld = (modelMat * vec4(localPos, 1.0)).xyz;
                float swayH = max(0.0, localPos.y - _YOffset);
                float rigid = max(_Rigidness, 0.001);
                localPos.x += sin(preWorld.x / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0 * _SwayMax;
                localPos.z += sin(preWorld.z / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0 * _SwayMax;
                gl_Position = ApplyShadowPancakeClamp(TransformClip(localPos));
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
                if (_AlphaClip > 0.5 && texture(_MainTex, vUV0).a * _MainColor.a < _AlphaCutoff)
                    discard;
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer PlantShadowMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Speed;
                float _Rigidness;
                float _SwayMax;
                float _YOffset;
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
                float4x4 objToWorld = XENGINE_MATRIX_M;
                float3 localPos = input.vertexPosition;
                float3 preWorld = mul(objToWorld, float4(localPos, 1.0)).xyz;
                float swayH = max(0.0, localPos.y - _YOffset);
                float rigid = max(_Rigidness, 0.001);
                localPos.x += sin(preWorld.x / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0 * _SwayMax;
                localPos.z += sin(preWorld.z / rigid + ((_Time.y * 0.05) * _Speed)) * swayH * 5.0 * _SwayMax;
                o.position = ApplyShadowPancakeClamp(mul(xengine_MatVP, mul(objToWorld, float4(localPos, 1.0))));
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0 * _Tiling + _Offset;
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

            cbuffer PlantShadowMat : register(b2)
            {
                float2 _Tiling;
                float2 _Offset;
                float4 _MainColor;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Speed;
                float _Rigidness;
                float _SwayMax;
                float _YOffset;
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
                if (_AlphaClip > 0.5 && _MainTex.Sample(_MainTexSampler, input.vUV0).a * _MainColor.a < _AlphaCutoff)
                    discard;
            }
        }
    ENDSLANG
}
