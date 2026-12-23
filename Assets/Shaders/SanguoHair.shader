Shader "Sanguo/Hair"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_NORMALS")
    Variant("HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS")
    Variant("SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS")
    Variant("SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("GPU_INSTANCING", "SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
}

Properties
{
    [MainTexture] _MainTex ("Hair Albedo + Alpha", Texture2D) = "white"
    [MainColor] _MainColor ("Color", Color) = (1.0, 1.0, 1.0, 1.0)
    [Normal][NoScaleOffset] _NormalTex ("Normal Map", Texture2D) = "normal"
    [NoScaleOffset] _SurfaceTex ("Surface (R AO, G Roughness, B ShiftNoise)", Texture2D) = "surface"
    _Cutoff ("Opaque Core Cutoff", Range(0.0, 1.0)) = 0.65
    _SpecularColor1 ("Primary Hair Specular", Color) = (0.95, 0.90, 0.85, 1.0)
    _SpecularColor2 ("Secondary Hair Specular", Color) = (0.65, 0.58, 0.50, 1.0)
    _HighlightPosition ("Primary Shift", Range(-1.0, 3.0)) = 0.12
    _HighlightStrength ("Primary Strength", Range(0.0, 2.0)) = 0.65
    _HighlightExponent ("Primary Exponent", Range(1.0, 128.0)) = 48.0
    _HighlightPosition2 ("Secondary Shift", Range(-1.0, 3.0)) = -0.18
    _HighlightStrength2 ("Secondary Strength", Range(0.0, 2.0)) = 0.45
    _HighlightExponent2 ("Secondary Exponent", Range(1.0, 128.0)) = 22.0
    _Noise ("Shift Noise Strength", Range(0.0, 1.0)) = 0.35
    _DarkFaceIntensity ("Dark Face Lift", Range(0.0, 1.0)) = 0.3
    _RimLightColor ("Rim Color", Color) = (0.9, 0.82, 0.72, 1.0)
    _RimWidth ("Rim Intensity", Range(0.0, 8.0)) = 0.6
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "HairCutoutCore"
{
    Tags { "RenderOrder" = "Opaque", "SkinnedInstancing" = "True" }
    Cull Back
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;
            out vec3 vWorldTangent;
            out vec3 vWorldBitangent;

            void main()
            {
                gl_Position = TransformClip(vertexPosition);
                vWorldPos = TransformPosition(vertexPosition);
                vUV0 = vertexTexCoord0;
                vec3 n = TransformDirection(GetMorphedNormal(vertexNormal));
            #ifdef HAS_TANGENTS
                vec3 t = TransformDirection(GetMorphedTangent(vertexTangent.xyz));
                t = normalize(t - n * dot(n, t));
                vec3 b = cross(n, t) * vertexTangent.w;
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
            in vec3 vWorldPos;
            in vec3 vWorldNormal;
            in vec3 vWorldTangent;
            in vec3 vWorldBitangent;

            uniform sampler2D _MainTex;
            uniform sampler2D _NormalTex;
            uniform sampler2D _SurfaceTex;
            uniform vec4 _MainColor;
            uniform float _Cutoff;
            uniform vec4 _SpecularColor1;
            uniform vec4 _SpecularColor2;
            uniform float _HighlightPosition;
            uniform float _HighlightStrength;
            uniform float _HighlightExponent;
            uniform float _HighlightPosition2;
            uniform float _HighlightStrength2;
            uniform float _HighlightExponent2;
            uniform float _Noise;
            uniform float _DarkFaceIntensity;
            uniform vec4 _RimLightColor;
            uniform float _RimWidth;
            uniform float _MainTex_SrgbDecode;
            uniform vec4 _SunDirection;

            float KajiyaStrand(vec3 T, vec3 V, vec3 L, float expPower)
            {
                vec3 H = normalize(L + V);
                float dotTH = dot(T, H);
                float sinTH = sqrt(max(0.0, 1.0 - dotTH * dotTH));
                float dirAtten = smoothstep(-1.0, 0.0, dotTH);
                // jws2 RayPbrShader.cginc:103 multiplies authored _HighlightExponent by 1000
                float scaledExp = clamp(expPower <= 10.0 ? expPower * 1000.0 : expPower, 1.0, 512.0);
                return dirAtten * pow(sinTH, scaledExp);
            }

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                if (tex.a < _Cutoff) discard;
                vec3 albedo = (_MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb) * _MainColor.rgb;
                vec3 surf = texture(_SurfaceTex, vUV0).rgb;
                float ao = clamp(1.0 - surf.r, 0.25, 1.0);
                float shiftNoise = (surf.b - 0.5) * _Noise;

                vec3 N = normalize(vWorldNormal);
                vec3 B = normalize(vWorldBitangent);
                vec3 V = normalize(_WorldSpaceCameraPos - vWorldPos);
                vec3 L = _DirectionalLightEnabled != 0
                    ? normalize(_DirectionalLightDirection)
                    : normalize(length(_SunDirection.xyz) > 0.01 ? _SunDirection.xyz : vec3(0.45, 0.75, 0.45));
                float nl = clamp(dot(N, L), 0.0, 1.0);
                float specMask = nl * nl * nl;

                vec3 t1 = normalize(B + N * (_HighlightPosition + shiftNoise));
                vec3 t2 = normalize(B + N * (_HighlightPosition2 + shiftNoise * 0.7));
                vec3 anisoSpec = (_SpecularColor1.rgb * KajiyaStrand(t1, V, L, _HighlightExponent) * _HighlightStrength
                                + _SpecularColor2.rgb * KajiyaStrand(t2, V, L, _HighlightExponent2) * _HighlightStrength2) * specMask;

                vec3 gi = CalculateGI(vWorldPos, N, vec2(0.0), vUV0, vec4(1.0, 1.0, 0.0, 0.0));
                float nlNew = mix(_DarkFaceIntensity, 1.0, nl);
                vec3 mainRadiance = _DirectionalLightEnabled != 0 ? _DirectionalLightColor * (_DirectionalLightIntensity * 8.0) : vec3(1.5);
                vec3 color = albedo * (gi + min(mainRadiance * 0.08, vec3(0.9)) * nlNew) * ao + anisoSpec * ao;
                float fresnel = pow(1.0 - clamp(dot(N, V), 0.0, 1.0), 3.0);
                color += _RimLightColor.rgb * fresnel * _RimWidth * 0.35;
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

            cbuffer SanguoHairProperties : register(b2)
            {
                float4 _MainColor;
                float4 _SpecularColor1;
                float4 _SpecularColor2;
                float4 _RimLightColor;
                float4 _SunDirection;
                float _Cutoff;
                float _HighlightPosition;
                float _HighlightStrength;
                float _HighlightExponent;
                float _HighlightPosition2;
                float _HighlightStrength2;
                float _HighlightExponent2;
                float _Noise;
                float _DarkFaceIntensity;
                float _RimWidth;
                float _MainTex_SrgbDecode;
                float _Pad0;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
            #ifdef HAS_NORMALS
                float3 vertexNormal : NORMAL;
            #endif
            #ifdef HAS_TANGENTS
                float4 vertexTangent : TANGENT;
            #endif
            #ifdef HAS_UV
                float2 vertexTexCoord0 : TEXCOORD0;
            #endif
            #ifdef HAS_BONEINDICES
                uint4 vertexBoneIndices : BLENDINDICES;
            #endif
            #ifdef HAS_BONEWEIGHTS
                float4 vertexBoneWeights : BLENDWEIGHT;
            #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float3 vWorldTangent : TEXCOORD3;
                float3 vWorldBitangent : TEXCOORD4;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                float3 localPos = input.vertexPosition;
            #ifdef HAS_NORMALS
                float3 localNrm = input.vertexNormal;
            #else
                float3 localNrm = float3(0.0, 1.0, 0.0);
            #endif
            #ifdef HAS_TANGENTS
                float3 localTan = input.vertexTangent.xyz;
                float tanSign = input.vertexTangent.w;
            #else
                float3 localTan = float3(1.0, 0.0, 0.0);
                float tanSign = 1.0;
            #endif
            #if defined(SKINNED) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                localPos = XSkinPosition(localPos, input.vertexBoneIndices, input.vertexBoneWeights).xyz;
                localNrm = XSkinNormal(localNrm, input.vertexBoneIndices, input.vertexBoneWeights);
                localTan = XSkinNormal(localTan, input.vertexBoneIndices, input.vertexBoneWeights);
            #endif

                float4x4 model = XENGINE_MATRIX_M;
                float4 worldPos4 = mul(model, float4(localPos, 1.0));
                float3 n = normalize(mul((float3x3)model, localNrm));
            #ifdef HAS_TANGENTS
                float3 t = normalize(mul((float3x3)model, localTan));
                t = normalize(t - n * dot(n, t));
                float3 b = cross(n, t) * tanSign;
            #else
                float3 up = abs(n.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 t = normalize(cross(up, n));
                float3 b = cross(n, t);
            #endif

                VSOutput o;
                o.position = mul(XENGINE_MATRIX_VP, worldPos4);
            #ifdef HAS_UV
                o.vUV0 = input.vertexTexCoord0;
            #else
                o.vUV0 = float2(0.0, 0.0);
            #endif
                o.vWorldPos = worldPos4.xyz;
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

            cbuffer SanguoHairProperties : register(b2)
            {
                float4 _MainColor;
                float4 _SpecularColor1;
                float4 _SpecularColor2;
                float4 _RimLightColor;
                float4 _SunDirection;
                float _Cutoff;
                float _HighlightPosition;
                float _HighlightStrength;
                float _HighlightExponent;
                float _HighlightPosition2;
                float _HighlightStrength2;
                float _HighlightExponent2;
                float _Noise;
                float _DarkFaceIntensity;
                float _RimWidth;
                float _MainTex_SrgbDecode;
                float _Pad0;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float3 vWorldTangent : TEXCOORD3;
                float3 vWorldBitangent : TEXCOORD4;
            };

            float KajiyaStrand(float3 T, float3 V, float3 L, float expPower)
            {
                float3 H = normalize(L + V);
                float dotTH = dot(T, H);
                float sinTH = sqrt(max(0.0, 1.0 - dotTH * dotTH));
                float dirAtten = smoothstep(-1.0, 0.0, dotTH);
                // jws2 RayPbrShader.cginc:103 multiplies authored _HighlightExponent by 1000
                float scaledExp = clamp(expPower <= 10.0 ? expPower * 1000.0 : expPower, 1.0, 512.0);
                return dirAtten * pow(sinTH, scaledExp);
            }

            float4 main(PSInput input) : SV_Target
            {
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);
                if (tex.a < _Cutoff) discard;
                float3 albedo = (_MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb) * _MainColor.rgb;
                float3 surf = _SurfaceTex.Sample(_SurfaceTexSampler, input.vUV0).rgb;
                float ao = clamp(1.0 - surf.r, 0.25, 1.0);
                float shiftNoise = (surf.b - 0.5) * _Noise;

                float3 N = normalize(input.vWorldNormal);
                float3 B = normalize(input.vWorldBitangent);
                float3 V = normalize(_WorldSpaceCameraPos - input.vWorldPos);
                float3 L = _StandardLightFlags.x != 0
                    ? normalize(_StandardDirectionalDirectionIntensity.xyz)
                    : normalize(length(_SunDirection.xyz) > 0.01 ? _SunDirection.xyz : float3(0.45, 0.75, 0.45));
                float nl = saturate(dot(N, L));
                float specMask = nl * nl * nl;

                float3 t1 = normalize(B + N * (_HighlightPosition + shiftNoise));
                float3 t2 = normalize(B + N * (_HighlightPosition2 + shiftNoise * 0.7));
                float3 anisoSpec = (_SpecularColor1.rgb * KajiyaStrand(t1, V, L, _HighlightExponent) * _HighlightStrength
                                  + _SpecularColor2.rgb * KajiyaStrand(t2, V, L, _HighlightExponent2) * _HighlightStrength2) * specMask;

                float3 gi = StandardCalculateGI(input.vWorldPos, N, float2(0.0, 0.0), input.vUV0, float4(1.0, 1.0, 0.0, 0.0), input.position.xy);
                float nlNew = lerp(_DarkFaceIntensity, 1.0, nl);
                float3 mainRadiance = _StandardLightFlags.x != 0 ? _StandardDirectionalColor.rgb * (_StandardDirectionalDirectionIntensity.w * 8.0) : float3(1.5, 1.5, 1.5);
                float3 color = albedo * (gi + min(mainRadiance * 0.08, float3(0.9, 0.9, 0.9)) * nlNew) * ao + anisoSpec * ao;
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);
                color += _RimLightColor.rgb * fresnel * _RimWidth * 0.35;
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, float3(0.0, 0.0, 0.0)), 1.0);
            }
        }
    ENDSLANG
}

Pass "HairAlphaBack"
{
    Tags { "RenderOrder" = "Transparent", "SkinnedInstancing" = "True" }
    Cull Front
    ZWrite Off
    ZTest LEqual
    Blend SrcAlpha OneMinusSrcAlpha

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;

            void main()
            {
                gl_Position = TransformClip(vertexPosition);
                vWorldPos = TransformPosition(vertexPosition);
                vUV0 = vertexTexCoord0;
                vWorldNormal = -TransformDirection(GetMorphedNormal(vertexNormal));
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec3 vWorldPos;
            in vec3 vWorldNormal;

            uniform sampler2D _MainTex;
            uniform vec4 _MainColor;
            uniform float _DarkFaceIntensity;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                float alpha = tex.a * _MainColor.a;
                if (alpha < 0.02) discard;
                vec3 albedo = (_MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb) * _MainColor.rgb;
                vec3 gi = CalculateGI(vWorldPos, normalize(vWorldNormal), vec2(0.0), vUV0, vec4(1.0, 1.0, 0.0, 0.0));
                vec3 color = albedo * (gi + vec3(0.35 + _DarkFaceIntensity * 0.25));
                color = ApplyFog(color, vWorldPos);
                fragColor = vec4(max(color, vec3(0.0)), alpha);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer SanguoHairAlphaProperties : register(b2)
            {
                float4 _MainColor;
                float _DarkFaceIntensity;
                float _MainTex_SrgbDecode;
                float2 _Pad0;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
            #ifdef HAS_NORMALS
                float3 vertexNormal : NORMAL;
            #endif
            #ifdef HAS_UV
                float2 vertexTexCoord0 : TEXCOORD0;
            #endif
            #ifdef HAS_BONEINDICES
                uint4 vertexBoneIndices : BLENDINDICES;
            #endif
            #ifdef HAS_BONEWEIGHTS
                float4 vertexBoneWeights : BLENDWEIGHT;
            #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                float3 localPos = input.vertexPosition;
            #ifdef HAS_NORMALS
                float3 localNrm = input.vertexNormal;
            #else
                float3 localNrm = float3(0.0, 1.0, 0.0);
            #endif
            #if defined(SKINNED) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                localPos = XSkinPosition(localPos, input.vertexBoneIndices, input.vertexBoneWeights).xyz;
                localNrm = XSkinNormal(localNrm, input.vertexBoneIndices, input.vertexBoneWeights);
            #endif
                float4x4 model = XENGINE_MATRIX_M;
                float4 worldPos4 = mul(model, float4(localPos, 1.0));
                VSOutput o;
                o.position = mul(XENGINE_MATRIX_VP, worldPos4);
            #ifdef HAS_UV
                o.vUV0 = input.vertexTexCoord0;
            #else
                o.vUV0 = float2(0.0, 0.0);
            #endif
                o.vWorldPos = worldPos4.xyz;
                o.vWorldNormal = -normalize(mul((float3x3)model, localNrm));
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer SanguoHairAlphaProperties : register(b2)
            {
                float4 _MainColor;
                float _DarkFaceIntensity;
                float _MainTex_SrgbDecode;
                float2 _Pad0;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
            };

            float4 main(PSInput input) : SV_Target
            {
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);
                float alpha = tex.a * _MainColor.a;
                if (alpha < 0.02) discard;
                float3 albedo = (_MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb) * _MainColor.rgb;
                float3 gi = StandardCalculateGI(input.vWorldPos, normalize(input.vWorldNormal), float2(0.0, 0.0), input.vUV0, float4(1.0, 1.0, 0.0, 0.0), input.position.xy);
                float lift = 0.35 + _DarkFaceIntensity * 0.25;
                float3 color = albedo * (gi + float3(lift, lift, lift));
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}

Pass "HairAlphaFront"
{
    Tags { "RenderOrder" = "Transparent", "SkinnedInstancing" = "True" }
    Cull Back
    ZWrite Off
    ZTest LEqual
    Blend SrcAlpha OneMinusSrcAlpha

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;
            out vec3 vWorldBitangent;

            void main()
            {
                gl_Position = TransformClip(vertexPosition);
                vWorldPos = TransformPosition(vertexPosition);
                vUV0 = vertexTexCoord0;
                vec3 n = TransformDirection(GetMorphedNormal(vertexNormal));
            #ifdef HAS_TANGENTS
                vec3 t = TransformDirection(GetMorphedTangent(vertexTangent.xyz));
                t = normalize(t - n * dot(n, t));
                vec3 b = cross(n, t) * vertexTangent.w;
            #else
                vec3 up = abs(n.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
                vec3 b = cross(n, normalize(cross(up, n)));
            #endif
                vWorldNormal = n;
                vWorldBitangent = b;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec3 vWorldPos;
            in vec3 vWorldNormal;
            in vec3 vWorldBitangent;

            uniform sampler2D _MainTex;
            uniform vec4 _MainColor;
            uniform vec4 _SpecularColor1;
            uniform float _HighlightPosition;
            uniform float _HighlightStrength;
            uniform float _HighlightExponent;
            uniform float _DarkFaceIntensity;
            uniform float _MainTex_SrgbDecode;
            uniform vec4 _SunDirection;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                float alpha = tex.a * _MainColor.a;
                if (alpha < 0.02) discard;
                vec3 albedo = (_MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb) * _MainColor.rgb;
                vec3 N = normalize(vWorldNormal);
                vec3 V = normalize(_WorldSpaceCameraPos - vWorldPos);
                vec3 L = _DirectionalLightEnabled != 0
                    ? normalize(_DirectionalLightDirection)
                    : normalize(length(_SunDirection.xyz) > 0.01 ? _SunDirection.xyz : vec3(0.45, 0.75, 0.45));
                vec3 T = normalize(normalize(vWorldBitangent) + N * _HighlightPosition);
                vec3 H = normalize(L + V);
                float dotTH = dot(T, H);
                float sinTH = sqrt(max(0.0, 1.0 - dotTH * dotTH));
                float nl = clamp(dot(N, L), 0.0, 1.0);
                float scaledExp = clamp(_HighlightExponent <= 10.0 ? _HighlightExponent * 1000.0 : _HighlightExponent, 1.0, 512.0);
                vec3 spec = _SpecularColor1.rgb * pow(sinTH, scaledExp) * _HighlightStrength * 0.75 * (nl * nl * nl);
                vec3 gi = CalculateGI(vWorldPos, N, vec2(0.0), vUV0, vec4(1.0, 1.0, 0.0, 0.0));
                float nlNew = mix(_DarkFaceIntensity, 1.0, nl);
                vec3 mainRadiance = _DirectionalLightEnabled != 0 ? _DirectionalLightColor * (_DirectionalLightIntensity * 8.0) : vec3(1.5);
                vec3 color = albedo * (gi + min(mainRadiance * 0.08, vec3(0.9)) * nlNew) + spec;
                color = ApplyFog(color, vWorldPos);
                fragColor = vec4(max(color, vec3(0.0)), alpha);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer SanguoHairFrontProperties : register(b2)
            {
                float4 _MainColor;
                float4 _SpecularColor1;
                float4 _SunDirection;
                float _HighlightPosition;
                float _HighlightStrength;
                float _HighlightExponent;
                float _DarkFaceIntensity;
                float _MainTex_SrgbDecode;
                float3 _Pad0;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
            #ifdef HAS_NORMALS
                float3 vertexNormal : NORMAL;
            #endif
            #ifdef HAS_TANGENTS
                float4 vertexTangent : TANGENT;
            #endif
            #ifdef HAS_UV
                float2 vertexTexCoord0 : TEXCOORD0;
            #endif
            #ifdef HAS_BONEINDICES
                uint4 vertexBoneIndices : BLENDINDICES;
            #endif
            #ifdef HAS_BONEWEIGHTS
                float4 vertexBoneWeights : BLENDWEIGHT;
            #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float3 vWorldBitangent : TEXCOORD3;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                float3 localPos = input.vertexPosition;
            #ifdef HAS_NORMALS
                float3 localNrm = input.vertexNormal;
            #else
                float3 localNrm = float3(0.0, 1.0, 0.0);
            #endif
            #ifdef HAS_TANGENTS
                float3 localTan = input.vertexTangent.xyz;
                float tanSign = input.vertexTangent.w;
            #else
                float3 localTan = float3(1.0, 0.0, 0.0);
                float tanSign = 1.0;
            #endif
            #if defined(SKINNED) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                localPos = XSkinPosition(localPos, input.vertexBoneIndices, input.vertexBoneWeights).xyz;
                localNrm = XSkinNormal(localNrm, input.vertexBoneIndices, input.vertexBoneWeights);
                localTan = XSkinNormal(localTan, input.vertexBoneIndices, input.vertexBoneWeights);
            #endif
                float4x4 model = XENGINE_MATRIX_M;
                float4 worldPos4 = mul(model, float4(localPos, 1.0));
                float3 n = normalize(mul((float3x3)model, localNrm));
            #ifdef HAS_TANGENTS
                float3 t = normalize(mul((float3x3)model, localTan));
                t = normalize(t - n * dot(n, t));
                float3 b = cross(n, t) * tanSign;
            #else
                float3 up = abs(n.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 b = cross(n, normalize(cross(up, n)));
            #endif
                VSOutput o;
                o.position = mul(XENGINE_MATRIX_VP, worldPos4);
            #ifdef HAS_UV
                o.vUV0 = input.vertexTexCoord0;
            #else
                o.vUV0 = float2(0.0, 0.0);
            #endif
                o.vWorldPos = worldPos4.xyz;
                o.vWorldNormal = n;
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

            cbuffer SanguoHairFrontProperties : register(b2)
            {
                float4 _MainColor;
                float4 _SpecularColor1;
                float4 _SunDirection;
                float _HighlightPosition;
                float _HighlightStrength;
                float _HighlightExponent;
                float _DarkFaceIntensity;
                float _MainTex_SrgbDecode;
                float3 _Pad0;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float3 vWorldBitangent : TEXCOORD3;
            };

            float4 main(PSInput input) : SV_Target
            {
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);
                float alpha = tex.a * _MainColor.a;
                if (alpha < 0.02) discard;
                float3 albedo = (_MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb) * _MainColor.rgb;
                float3 N = normalize(input.vWorldNormal);
                float3 V = normalize(_WorldSpaceCameraPos - input.vWorldPos);
                float3 L = _StandardLightFlags.x != 0
                    ? normalize(_StandardDirectionalDirectionIntensity.xyz)
                    : normalize(length(_SunDirection.xyz) > 0.01 ? _SunDirection.xyz : float3(0.45, 0.75, 0.45));
                float3 T = normalize(normalize(input.vWorldBitangent) + N * _HighlightPosition);
                float3 H = normalize(L + V);
                float dotTH = dot(T, H);
                float sinTH = sqrt(max(0.0, 1.0 - dotTH * dotTH));
                float nl = saturate(dot(N, L));
                float scaledExp = clamp(_HighlightExponent <= 10.0 ? _HighlightExponent * 1000.0 : _HighlightExponent, 1.0, 512.0);
                float3 spec = _SpecularColor1.rgb * pow(sinTH, scaledExp) * _HighlightStrength * 0.75 * (nl * nl * nl);
                float3 gi = StandardCalculateGI(input.vWorldPos, N, float2(0.0, 0.0), input.vUV0, float4(1.0, 1.0, 0.0, 0.0), input.position.xy);
                float nlNew = lerp(_DarkFaceIntensity, 1.0, nl);
                float3 mainRadiance = _StandardLightFlags.x != 0 ? _StandardDirectionalColor.rgb * (_StandardDirectionalDirectionIntensity.w * 8.0) : float3(1.5, 1.5, 1.5);
                float3 color = albedo * (gi + min(mainRadiance * 0.08, float3(0.9, 0.9, 0.9)) * nlNew) + spec;
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}

Pass "ShadowCaster"
{
    Tags { "LightMode" = "ShadowCaster", "SkinnedInstancing" = "True" }
    Cull Off
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;

            void main()
            {
                vUV0 = vertexTexCoord0;
                gl_Position = ApplyShadowPancakeClamp(TransformClip(vertexPosition));
            }
        }

        Fragment
        {
            #include "XEngineCG"

            in vec2 vUV0;
            uniform sampler2D _MainTex;
            uniform float _Cutoff;

            void main()
            {
                if (texture(_MainTex, vUV0).a < _Cutoff * 0.5) discard;
                gl_FragDepth = gl_FragCoord.z;
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer SanguoHairShadowProperties : register(b2)
            {
                float _Cutoff;
                float3 _Pad0;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
            #ifdef HAS_UV
                float2 vertexTexCoord0 : TEXCOORD0;
            #endif
            #ifdef HAS_BONEINDICES
                uint4 vertexBoneIndices : BLENDINDICES;
            #endif
            #ifdef HAS_BONEWEIGHTS
                float4 vertexBoneWeights : BLENDWEIGHT;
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
                float3 localPos = input.vertexPosition;
            #if defined(SKINNED) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                localPos = XSkinPosition(localPos, input.vertexBoneIndices, input.vertexBoneWeights).xyz;
            #endif
                VSOutput o;
                o.position = ApplyShadowPancakeClamp(mul(XENGINE_MATRIX_VP, mul(XENGINE_MATRIX_M, float4(localPos, 1.0))));
            #ifdef HAS_UV
                o.vUV0 = input.vertexTexCoord0;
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

            cbuffer SanguoHairShadowProperties : register(b2)
            {
                float _Cutoff;
                float3 _Pad0;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
            };

            void main(PSInput input)
            {
                if (_MainTex.Sample(_MainTexSampler, input.vUV0).a < _Cutoff * 0.5)
                    discard;
            }
        }
    ENDSLANG
}
