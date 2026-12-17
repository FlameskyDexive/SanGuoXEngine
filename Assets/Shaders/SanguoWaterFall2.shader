Shader "Sanguo/WaterFall2"

Variants
{
    Variant("HAS_UV")
}

Properties
{
    [HideInInspector] _Culled ("Cull Mode", Float) = 0.0
    [MainTexture] _Tex1 ("Layer 1 Texture", Texture2D) = "white"
    _Tex2 ("Layer 2 Texture", Texture2D) = "white"
    _Tex_Noise ("Noise Texture", Texture2D) = "white"
    _Mask ("Mask Texture", Texture2D) = "white"
    _Color1 ("Layer 1 Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _Color2 ("Layer 2 Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _Tex1Scale ("Layer 1 Tiling", Vector2) = (1.0, 2.0)
    _Tex2Scale ("Layer 2 Tiling", Vector2) = (2.0, 3.0)
    _U1 ("Layer 1 U Speed", Float) = 0.0
    _V1 ("Layer 1 V Speed", Float) = -0.6
    _Alpha1 ("Layer 1 Alpha", Float) = 1.0
    _U2 ("Layer 2 U Speed", Float) = 0.0
    _V2 ("Layer 2 V Speed", Float) = -0.35
    _Alpha2 ("Layer 2 Alpha", Float) = 0.7
    _U_Noise ("Noise U Speed", Float) = 0.0
    _V_Noise ("Noise V Speed", Float) = -0.2
    _Noise_Intensity ("Noise Intensity", Float) = 0.05
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull [_Culled]
    Blend SrcAlpha OneMinusSrcAlpha
    ZWrite Off
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec3 vWorldPos;

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                vWorldPos = worldPos.xyz;
                gl_Position = xengine_MatVP * worldPos;
                vUV0 = vertexTexCoord0;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec3 vWorldPos;

            uniform sampler2D _Tex1;
            uniform sampler2D _Tex2;
            uniform sampler2D _Tex_Noise;
            uniform sampler2D _Mask;

            uniform vec4 _Color1;
            uniform vec4 _Color2;
            uniform vec2 _Tex1Scale;
            uniform vec2 _Tex2Scale;
            uniform float _U1;
            uniform float _V1;
            uniform float _Alpha1;
            uniform float _U2;
            uniform float _V2;
            uniform float _Alpha2;
            uniform float _U_Noise;
            uniform float _V_Noise;
            uniform float _Noise_Intensity;

            void main()
            {
                float t = _Time.y;
                vec2 noiseUV = vUV0 * vec2(0.5, 2.0) + vec2(_U_Noise, _V_Noise) * t;
                vec2 distort = (texture(_Tex_Noise, noiseUV).rg * 2.0 - 1.0) * _Noise_Intensity;

                vec2 s1 = max(_Tex1Scale, vec2(0.01));
                vec2 s2 = max(_Tex2Scale, vec2(0.01));
                vec4 c1 = texture(_Tex1, (vUV0 + vec2(_U1, _V1) * t + distort) * s1);
                vec4 c2 = texture(_Tex2, (vUV0 + vec2(_U2, _V2) * t + distort * 0.7) * s2);
                vec2 maskUV = vec2(vUV0.x, clamp(vUV0.y * 0.6 + 0.2, 0.0, 1.0));
                float mask = texture(_Mask, maskUV).r;

                vec3 rgb = c1.rgb * _Color1.rgb * _Alpha1 + c2.rgb * _Color2.rgb * _Alpha2;
                float alpha = clamp((c1.a * _Alpha1 + c2.a * _Alpha2) * mask * 1.35, 0.0, 0.96);
                rgb = ApplyFog(rgb, vWorldPos);
                fragColor = vec4(max(rgb, vec3(0.0)), alpha);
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
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
                float4 worldPos = mul(xengine_ObjectToWorld, float4(input.vertexPosition, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.position = mul(xengine_MatVP, worldPos);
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
            #include "StandardLighting"

            Texture2D _Tex1 : register(t0);
            SamplerState _Tex1Sampler : register(s0);
            Texture2D _Tex2 : register(t1);
            SamplerState _Tex2Sampler : register(s1);
            Texture2D _Tex_Noise : register(t2);
            SamplerState _Tex_NoiseSampler : register(s2);
            Texture2D _Mask : register(t3);
            SamplerState _MaskSampler : register(s3);

            cbuffer WaterFall2Properties : register(b2)
            {
                float4 _Color1;
                float4 _Color2;
                float2 _Tex1Scale;
                float2 _Tex2Scale;
                float _U1;
                float _V1;
                float _Alpha1;
                float _U2;
                float _V2;
                float _Alpha2;
                float _U_Noise;
                float _V_Noise;
                float _Noise_Intensity;
                float _Culled;
                float2 _WfPad;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
            };

            float4 main(PSInput input) : SV_Target
            {
                float t = _Time.y;
                float2 noiseUV = input.vUV0 * float2(0.5, 2.0) + float2(_U_Noise, _V_Noise) * t;
                float2 distort = (_Tex_Noise.Sample(_Tex_NoiseSampler, noiseUV).rg * 2.0 - 1.0) * _Noise_Intensity;

                float2 s1 = max(_Tex1Scale, float2(0.01, 0.01));
                float2 s2 = max(_Tex2Scale, float2(0.01, 0.01));
                float4 c1 = _Tex1.Sample(_Tex1Sampler, (input.vUV0 + float2(_U1, _V1) * t + distort) * s1);
                float4 c2 = _Tex2.Sample(_Tex2Sampler, (input.vUV0 + float2(_U2, _V2) * t + distort * 0.7) * s2);
                float2 maskUV = float2(input.vUV0.x, saturate(input.vUV0.y * 0.6 + 0.2));
                float mask = _Mask.Sample(_MaskSampler, maskUV).r;

                float3 rgb = c1.rgb * _Color1.rgb * _Alpha1 + c2.rgb * _Color2.rgb * _Alpha2;
                float alpha = clamp((c1.a * _Alpha1 + c2.a * _Alpha2) * mask * 1.35, 0.0, 0.96);
                rgb = StandardApplyFog(rgb, input.vWorldPos);
                return float4(max(rgb, 0.0.xxx), alpha);
            }
        }
    ENDSLANG
}
