// Faithful port of jws2 Effects/S_CanYing02 (3D Spirit Dragons for GuanYu/ZhaoYun/LiuBei/LvBu).
// Blend SrcAlpha OneMinusSrcAlpha + ZWrite On + Fresnel rim + dual-panning energy scales
// + procedural helical spine coil so bind-pose straight dragon meshes spiral gracefully around heroes.
Shader "Sanguo/JwsDragon"

Variants
{
    Variant("GPU_INSTANCING")
    Variant("PARTICLE_MESH")
}

Properties
{
    [MainTexture] _MainTex ("MainTex", Texture2D) = "white"
    _DetailTex ("Wenli Energy Scales", Texture2D) = "white"
    _MaskTex ("Mask", Texture2D) = "white"
    _MainST ("Main ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _DetailST ("Detail ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _MaskST ("Mask ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _Color ("TintColor (HDR Linear)", Color) = (0.2, 1.2, 0.6, 0.4)
    _Color2 ("FColor2 (HDR Linear)", Color) = (0.1, 0.8, 1.0, 1.0)
    _EdgeColor ("BColor Rim (HDR Linear)", Color) = (0.5, 2.0, 1.2, 0.85)
    _DragonParams ("FresnelPow Scale2 Speed Alpha", Vector4) = (1.6, 1.5, 0.5, 0.85)
    _Flags ("UseDetail UseMask Cutout Glow", Vector4) = (1.0, 1.0, 0.0, 1.0)
    _CoilParams ("Radius Turns RiseHeight OrbitAngle", Vector4) = (0.0, 0.85, 2.4, 0.0)
    _SpineInfo ("AxisIdx SpineMin SpineLen CrossScale", Vector4) = (0.0, 0.0, 1.0, 1.0)
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull Off
    ZWrite On
    Blend Alpha

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform vec4 _CoilParams;
            uniform vec4 _SpineInfo;

            out vec2 vUV0;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;
            out vec4 vColor;

            void ApplyHelixCoil(inout vec3 pos, inout vec3 nrm)
            {
                if (_CoilParams.x <= 0.001) return;
                int ax = int(_SpineInfo.x + 0.5);
                float sVal = ax == 0 ? pos.x : (ax == 1 ? pos.y : pos.z);
                float cA   = ax == 0 ? pos.y : (ax == 1 ? pos.x : pos.x);
                float cB   = ax == 0 ? pos.z : (ax == 1 ? pos.z : pos.y);
                float nS   = ax == 0 ? nrm.x : (ax == 1 ? nrm.y : nrm.z);
                float nA   = ax == 0 ? nrm.y : (ax == 1 ? nrm.x : nrm.x);
                float nB   = ax == 0 ? nrm.z : (ax == 1 ? nrm.z : nrm.y);

                float u = clamp((sVal - _SpineInfo.y) / max(_SpineInfo.z, 0.001), 0.0, 1.0);
                float t = _Time.y;
                float turns = _CoilParams.y * 6.2831853;
                float ang = _CoilParams.w + u * turns;
                float rad = _CoilParams.x * (1.0 - 0.18 * u + 0.07 * sin(u * 10.0 - t * 6.0));
                float yPos = u * _CoilParams.z + 0.07 * _CoilParams.x * cos(u * 8.0 - t * 5.0);

                float ca = cos(ang);
                float sa = sin(ang);
                vec3 center = vec3(rad * ca, yPos, rad * sa);
                vec3 tangent = normalize(vec3(-rad * sa * turns, _CoilParams.z, rad * ca * turns));
                vec3 radial = vec3(ca, 0.0, sa);
                vec3 binorm = normalize(cross(tangent, radial));
                radial = normalize(cross(binorm, tangent));

                float cs = _SpineInfo.w;
                pos = center + radial * (cA * cs) + binorm * (cB * cs);
                nrm = normalize(tangent * nS + radial * nA + binorm * nB);
            }

            void main()
            {
                vec3 localPos = vertexPosition;
                vec3 localNrm = vertexNormal;
                ApplyHelixCoil(localPos, localNrm);
#ifdef GPU_INSTANCING
                vec3 worldPosition = instanceModelRow0.xyz * localPos.x
                    + instanceModelRow1.xyz * localPos.y
                    + instanceModelRow2.xyz * localPos.z
                    + instanceModelRow3.xyz;
                vec3 worldNormal = normalize(
                    instanceModelRow0.xyz * localNrm.x
                    + instanceModelRow1.xyz * localNrm.y
                    + instanceModelRow2.xyz * localNrm.z);
                vColor = instanceColor;
#else
                vec3 worldPosition = (XENGINE_MATRIX_M * vec4(localPos, 1.0)).xyz;
                vec3 worldNormal = normalize(mat3(XENGINE_MATRIX_M) * localNrm);
                vColor = vec4(1.0);
#endif
                gl_Position = XENGINE_MATRIX_VP * vec4(worldPosition, 1.0);
                vWorldPos = worldPosition;
                vWorldNormal = worldNormal;
                vUV0 = vertexTexCoord0;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec3 vWorldPos;
            in vec3 vWorldNormal;
            in vec4 vColor;

            uniform sampler2D _MainTex;
            uniform sampler2D _DetailTex;
            uniform sampler2D _MaskTex;
            uniform vec4 _MainST;
            uniform vec4 _DetailST;
            uniform vec4 _MaskST;
            uniform vec4 _Color;
            uniform vec4 _Color2;
            uniform vec4 _EdgeColor;
            uniform vec4 _DragonParams;
            uniform vec4 _Flags;

            void main()
            {
                float t = _Time.y;
                vec3 N = normalize(vWorldNormal);
                vec3 V = normalize(_WorldSpaceCameraPos.xyz - vWorldPos);
                float ndotv = abs(dot(N, V));
                float fresnel = pow(1.0 - clamp(ndotv, 0.0, 1.0), max(_DragonParams.x, 0.35));

                vec4 mainT = texture(_MainTex, vUV0 * _MainST.xy + _MainST.zw);
                vec3 mainLin = XEngineToWorkingSpace(mainT.rgb);

                float energy = 0.0;
                if (_Flags.x > 0.5)
                {
                    vec2 uv1 = (vUV0 + t * vec2(0.075, 0.05)) * _DetailST.xy + _DetailST.zw;
                    vec2 uv2 = (vUV0 + t * vec2(0.0, -0.10)) * _DetailST.xy + _DetailST.zw;
                    float w1 = texture(_DetailTex, uv1).r;
                    float w2 = texture(_DetailTex, uv2).r;
                    energy = w1 * w2 * mainT.a;
                }

                float mask = _Flags.y > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                if (_Flags.z > 0.001 && mask < _Flags.z) discard;

                // Exact S_CanYing02.shader body formula: saturate(fresnel + wenli + mainTex*tintA) * osc
                vec3 osc = mix(_Color.rgb, _Color2.rgb, sin(t * 2.0) * 0.5 + 0.5);
                vec3 vcLin = XEngineToWorkingSpace(vColor.rgb);
                vec3 sumTerm = clamp(vec3(fresnel + energy) + mainLin * clamp(_Color.a, 0.2, 1.0) + _EdgeColor.rgb * (fresnel * 0.25), vec3(0.0), vec3(1.0));
                vec3 finalCol = sumTerm * osc * vcLin * _Flags.w;
                float alpha = clamp(_DragonParams.w * vColor.a * (0.45 + 0.55 * fresnel), 0.0, 1.0);
                if (alpha < 0.004) discard;
                fragColor = vec4(max(finalCol, vec3(0.0)), alpha);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #include "XEngineCG"

            cbuffer JwsDragonProperties : register(b2)
            {
                float4 _MainST;
                float4 _DetailST;
                float4 _MaskST;
                float4 _Color;
                float4 _Color2;
                float4 _EdgeColor;
                float4 _DragonParams;
                float4 _Flags;
                float4 _CoilParams;
                float4 _SpineInfo;
            };

            struct VSInput
            {
                float3 vertexPosition : POSITION;
                float3 vertexNormal : NORMAL;
                float2 vertexTexCoord0 : TEXCOORD0;
#ifdef GPU_INSTANCING
                float4 instanceModelRow0 : TEXCOORD8;
                float4 instanceModelRow1 : TEXCOORD9;
                float4 instanceModelRow2 : TEXCOORD10;
                float4 instanceModelRow3 : TEXCOORD11;
                float4 instanceColor : TEXCOORD12;
                float4 instanceCustomData : TEXCOORD13;
#endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float4 vColor : COLOR0;
            };

            void ApplyHelixCoil(inout float3 pos, inout float3 nrm)
            {
                if (_CoilParams.x <= 0.001) return;
                int ax = (int)(_SpineInfo.x + 0.5);
                float sVal = ax == 0 ? pos.x : (ax == 1 ? pos.y : pos.z);
                float cA   = ax == 0 ? pos.y : (ax == 1 ? pos.x : pos.x);
                float cB   = ax == 0 ? pos.z : (ax == 1 ? pos.z : pos.y);
                float nS   = ax == 0 ? nrm.x : (ax == 1 ? nrm.y : nrm.z);
                float nA   = ax == 0 ? nrm.y : (ax == 1 ? nrm.x : nrm.x);
                float nB   = ax == 0 ? nrm.z : (ax == 1 ? nrm.z : nrm.y);

                float u = saturate((sVal - _SpineInfo.y) / max(_SpineInfo.z, 0.001));
                float t = _Time.y;
                float turns = _CoilParams.y * 6.2831853;
                float ang = _CoilParams.w + u * turns;
                float rad = _CoilParams.x * (1.0 - 0.18 * u + 0.07 * sin(u * 10.0 - t * 6.0));
                float yPos = u * _CoilParams.z + 0.07 * _CoilParams.x * cos(u * 8.0 - t * 5.0);

                float ca = cos(ang);
                float sa = sin(ang);
                float3 center = float3(rad * ca, yPos, rad * sa);
                float3 tangent = normalize(float3(-rad * sa * turns, _CoilParams.z, rad * ca * turns));
                float3 radial = float3(ca, 0.0, sa);
                float3 binorm = normalize(cross(tangent, radial));
                radial = normalize(cross(binorm, tangent));

                float cs = _SpineInfo.w;
                pos = center + radial * (cA * cs) + binorm * (cB * cs);
                nrm = normalize(tangent * nS + radial * nA + binorm * nB);
            }

            VSOutput main(VSInput input)
            {
                VSOutput o;
                float3 localPos = input.vertexPosition;
                float3 localNrm = input.vertexNormal;
                ApplyHelixCoil(localPos, localNrm);
#ifdef GPU_INSTANCING
                float3 worldPosition = input.instanceModelRow0.xyz * localPos.x
                    + input.instanceModelRow1.xyz * localPos.y
                    + input.instanceModelRow2.xyz * localPos.z
                    + input.instanceModelRow3.xyz;
                float3 worldNormal = normalize(
                    input.instanceModelRow0.xyz * localNrm.x
                    + input.instanceModelRow1.xyz * localNrm.y
                    + input.instanceModelRow2.xyz * localNrm.z);
                o.vColor = input.instanceColor;
#else
                float3 worldPosition = mul(XENGINE_MATRIX_M, float4(localPos, 1.0)).xyz;
                float3 worldNormal = normalize(mul((float3x3)XENGINE_MATRIX_M, localNrm));
                o.vColor = float4(1.0, 1.0, 1.0, 1.0);
#endif
                o.position = mul(XENGINE_MATRIX_VP, float4(worldPosition, 1.0));
                o.vWorldPos = worldPosition;
                o.vWorldNormal = worldNormal;
                o.vUV0 = input.vertexTexCoord0;
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _DetailTex : register(t1);
            SamplerState _DetailTexSampler : register(s1);
            Texture2D _MaskTex : register(t2);
            SamplerState _MaskTexSampler : register(s2);

            cbuffer JwsDragonProperties : register(b2)
            {
                float4 _MainST;
                float4 _DetailST;
                float4 _MaskST;
                float4 _Color;
                float4 _Color2;
                float4 _EdgeColor;
                float4 _DragonParams;
                float4 _Flags;
                float4 _CoilParams;
                float4 _SpineInfo;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float t = _Time.y;
                float3 N = normalize(input.vWorldNormal);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - input.vWorldPos);
                float ndotv = abs(dot(N, V));
                float fresnel = pow(1.0 - saturate(ndotv), max(_DragonParams.x, 0.35));

                float4 mainT = _MainTex.Sample(_MainTexSampler, input.vUV0 * _MainST.xy + _MainST.zw);
                float3 mainLin = XEngineToWorkingSpace(mainT.rgb);

                float energy = 0.0;
                if (_Flags.x > 0.5)
                {
                    float2 uv1 = (input.vUV0 + t * float2(0.075, 0.05)) * _DetailST.xy + _DetailST.zw;
                    float2 uv2 = (input.vUV0 + t * float2(0.0, -0.10)) * _DetailST.xy + _DetailST.zw;
                    float w1 = _DetailTex.Sample(_DetailTexSampler, uv1).r;
                    float w2 = _DetailTex.Sample(_DetailTexSampler, uv2).r;
                    energy = w1 * w2 * mainT.a;
                }

                float mask = _Flags.y > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                if (_Flags.z > 0.001 && mask < _Flags.z) discard;

                float3 osc = lerp(_Color.rgb, _Color2.rgb, sin(t * 2.0) * 0.5 + 0.5);
                float3 vcLin = XEngineToWorkingSpace(input.vColor.rgb);
                float3 sumTerm = saturate(float3(fresnel + energy, fresnel + energy, fresnel + energy)
                    + mainLin * clamp(_Color.a, 0.2, 1.0) + _EdgeColor.rgb * (fresnel * 0.25));
                float3 finalCol = sumTerm * osc * vcLin * _Flags.w;
                float alpha = saturate(_DragonParams.w * input.vColor.a * (0.45 + 0.55 * fresnel));
                if (alpha < 0.004) discard;
                return float4(max(finalCol, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
