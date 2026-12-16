Shader "Sanguo/Smoke01"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Smoke Texture", Texture2D) = "white"
    _NoiseTex ("Noise Texture", Texture2D) = "white"
    _MaskTex ("Mask Texture", Texture2D) = "white"
    _TintColor ("Smoke Tint", Color) = (0.7, 0.68, 0.65, 0.75)
    _Speed ("Rise Speed", Float) = 0.35
    _Distort ("Noise Warp", Float) = 0.06
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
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
            out vec3 vWorldPos;

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                vWorldPos = worldPos.xyz;
                gl_Position = xengine_MatVP * worldPos;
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
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec4 vColor;
            in vec3 vWorldPos;

            uniform sampler2D _MainTex;
            uniform sampler2D _NoiseTex;
            uniform sampler2D _MaskTex;
            uniform vec4 _TintColor;
            uniform float _Speed;
            uniform float _Distort;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                float t = _Time.y * _Speed;
                vec2 warp = (texture(_NoiseTex, vUV0 + vec2(t * 0.25, -t)).rg * 2.0 - 1.0) * _Distort;
                vec4 smoke = texture(_MainTex, vUV0 + vec2(0.0, -t * 0.6) + warp);
                smoke.rgb = DecodeColorTexture(smoke.rgb, _MainTex_SrgbDecode);
                float mask = texture(_MaskTex, vUV0).r;

                vec3 col = smoke.rgb * _TintColor.rgb * vColor.rgb;
                float alpha = clamp(smoke.a * _TintColor.a * vColor.a * mask, 0.0, 1.0);
                col = ApplyFog(col, vWorldPos);
                fragColor = vec4(max(col, vec3(0.0)), alpha);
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
            #include "StandardLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _NoiseTex : register(t1);
            SamplerState _NoiseTexSampler : register(s1);
            Texture2D _MaskTex : register(t2);
            SamplerState _MaskTexSampler : register(s2);

            cbuffer Smoke01Properties : register(b2)
            {
                float4 _TintColor;
                float _Speed;
                float _Distort;
                float _MainTex_SrgbDecode;
                float _SmokePad;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
                float3 vWorldPos : TEXCOORD1;
            };

            float4 main(PSInput input) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 warp = (_NoiseTex.Sample(_NoiseTexSampler, input.vUV0 + float2(t * 0.25, -t)).rg * 2.0 - 1.0) * _Distort;
                float4 smoke = _MainTex.Sample(_MainTexSampler, input.vUV0 + float2(0.0, -t * 0.6) + warp);
                smoke.rgb = DecodeColorTexture(smoke.rgb, _MainTex_SrgbDecode);
                float mask = _MaskTex.Sample(_MaskTexSampler, input.vUV0).r;

                float3 col = smoke.rgb * _TintColor.rgb * input.vColor.rgb;
                float alpha = saturate(smoke.a * _TintColor.a * input.vColor.a * mask);
                col = StandardApplyFog(col, input.vWorldPos);
                return float4(max(col, 0.0.xxx), alpha);
            }
        }
    ENDSLANG
}
