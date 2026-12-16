Shader "Sanguo/DistortAdd"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Distortion Noise Texture", Texture2D) = "white"
    _MaskTex ("Mask Texture", Texture2D) = "white"
    _TintColor ("Additive Tint", Color) = (1.0, 0.85, 0.65, 0.6)
    _DistortStrength ("Distort Strength", Float) = 0.025
    _U_Speed ("U Speed", Float) = 0.1
    _V_Speed ("V Speed", Float) = -0.6
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent", "RequireOpaqueTexture" = "True" }
    Cull None
    Blend SrcAlpha OneMinusSrcAlpha
    ZWrite Off
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec4 vColor;
            out vec4 vClipPos;

            void main()
            {
                vClipPos = TransformClip(vertexPosition);
                gl_Position = vClipPos;
                vUV0 = vertexTexCoord0;
                #ifdef HAS_COLORS
                    vColor = vertexColor;
                #else
                    vColor = vec4(1.0);
                #endif
            }
        }

        Fragment
        {
            #include "XEngineCG"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec4 vColor;
            in vec4 vClipPos;

            uniform sampler2D _MainTex;
            uniform sampler2D _MaskTex;
            uniform sampler2D _CameraOpaqueTexture;
            uniform vec4 _TintColor;
            uniform float _DistortStrength;
            uniform float _U_Speed;
            uniform float _V_Speed;

            void main()
            {
                vec2 uv = vUV0 + vec2(_U_Speed, _V_Speed) * _Time.y;
                vec2 offset = (texture(_MainTex, uv).rg * 2.0 - 1.0) * _DistortStrength;
                float mask = texture(_MaskTex, vUV0).r * vColor.a * _TintColor.a;

                vec2 screenUV = (vClipPos.xy / max(vClipPos.w, 1e-5)) * 0.5 + 0.5;
                vec2 refrUV = clamp(screenUV + offset * mask, vec2(0.001), vec2(0.999));
                vec3 bg = texture(_CameraOpaqueTexture, refrUV).rgb;
                vec3 col = bg + _TintColor.rgb * vColor.rgb * mask * 0.35;
                fragColor = vec4(max(col, vec3(0.0)), clamp(mask, 0.0, 1.0));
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
                #ifdef HAS_COLORS
                    float4 vertexColor : COLOR0;
                #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
                o.position = TransformClip(input.vertexPosition);
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0;
                #else
                    o.vUV0 = float2(0.0, 0.0);
                #endif
                #ifdef HAS_COLORS
                    o.vColor = input.vertexColor;
                #else
                    o.vColor = float4(1.0, 1.0, 1.0, 1.0);
                #endif
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _MaskTex : register(t1);
            SamplerState _MaskTexSampler : register(s1);
            Texture2D _CameraOpaqueTexture : register(t9);
            SamplerState _CameraOpaqueTextureSampler : register(s9);

            cbuffer DistortAddProperties : register(b2)
            {
                float4 _TintColor;
                float _DistortStrength;
                float _U_Speed;
                float _V_Speed;
                float _DistPad;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float2 uv = input.vUV0 + float2(_U_Speed, _V_Speed) * _Time.y;
                float2 offset = (_MainTex.Sample(_MainTexSampler, uv).rg * 2.0 - 1.0) * _DistortStrength;
                float mask = _MaskTex.Sample(_MaskTexSampler, input.vUV0).r * input.vColor.a * _TintColor.a;

                float2 screenUV = input.position.xy / max(_ScreenParams.xy, float2(1.0, 1.0));
                float2 refrUV = clamp(screenUV + offset * mask, 0.001.xx, 0.999.xx);
                float3 bg = _CameraOpaqueTexture.Sample(_CameraOpaqueTextureSampler, refrUV).rgb;
                float3 col = bg + _TintColor.rgb * input.vColor.rgb * mask * 0.35;
                return float4(max(col, 0.0.xxx), saturate(mask));
            }
        }
    ENDSLANG
}
