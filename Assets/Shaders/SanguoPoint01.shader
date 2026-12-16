Shader "Sanguo/Point01"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Halo Texture", Texture2D) = "white"
    _TintColor ("Glow Color", Color) = (1.0, 0.72, 0.35, 1.0)
    _Intensity ("Glow Intensity", Float) = 1.8
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull None
    Blend SrcAlpha One
    ZWrite Off
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec4 vColor;

            void main()
            {
                gl_Position = TransformClip(vertexPosition);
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

            uniform sampler2D _MainTex;
            uniform vec4 _TintColor;
            uniform float _Intensity;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                tex.rgb = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                vec2 centered = vUV0 * 2.0 - 1.0;
                float radial = clamp(1.0 - dot(centered, centered), 0.0, 1.0);
                float falloff = radial * radial;
                vec3 col = tex.rgb * _TintColor.rgb * vColor.rgb * _Intensity * falloff;
                float alpha = clamp(tex.a * _TintColor.a * vColor.a * falloff, 0.0, 1.0);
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
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
                o.position = TransformClip(input.vertexPosition);
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0;
                #else
                    o.vUV0 = float2(0.5, 0.5);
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

            cbuffer Point01Properties : register(b2)
            {
                float4 _TintColor;
                float _Intensity;
                float _MainTex_SrgbDecode;
                float2 _PointPad;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);
                tex.rgb = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                float2 centered = input.vUV0 * 2.0 - 1.0;
                float radial = saturate(1.0 - dot(centered, centered));
                float falloff = radial * radial;
                float3 col = tex.rgb * _TintColor.rgb * input.vColor.rgb * _Intensity * falloff;
                float alpha = saturate(tex.a * _TintColor.a * input.vColor.a * falloff);
                return float4(max(col, 0.0.xxx), alpha);
            }
        }
    ENDSLANG
}
