Shader "Sanguo/EffectAdd"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Main Texture", Texture2D) = "white"
    _MaskTex ("Mask Texture", Texture2D) = "white"
    _TintColor ("Tint Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _Intensity ("Intensity", Float) = 1.5
    _U_Speed ("U Speed", Float) = 0.0
    _V_Speed ("V Speed", Float) = 0.0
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
            uniform sampler2D _MaskTex;
            uniform vec4 _TintColor;
            uniform float _Intensity;
            uniform float _U_Speed;
            uniform float _V_Speed;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                vec2 uv = vUV0 + vec2(_U_Speed, _V_Speed) * _Time.y;
                vec4 tex = texture(_MainTex, uv);
                tex.rgb = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                float mask = texture(_MaskTex, vUV0).r;
                vec3 col = tex.rgb * _TintColor.rgb * vColor.rgb * _Intensity * mask;
                float alpha = clamp(tex.a * _TintColor.a * vColor.a * mask, 0.0, 1.0);
                // Additive pass attenuates by fog transmittance (never adds fog color)
                vec3 fogged = ApplyFog(col, vWorldPos);
                col = mix(col, fogged, 0.5);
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
            Texture2D _MaskTex : register(t1);
            SamplerState _MaskTexSampler : register(s1);

            cbuffer EffectAddProperties : register(b2)
            {
                float4 _TintColor;
                float _Intensity;
                float _U_Speed;
                float _V_Speed;
                float _MainTex_SrgbDecode;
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
                float2 uv = input.vUV0 + float2(_U_Speed, _V_Speed) * _Time.y;
                float4 tex = _MainTex.Sample(_MainTexSampler, uv);
                tex.rgb = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                float mask = _MaskTex.Sample(_MaskTexSampler, input.vUV0).r;
                float3 col = tex.rgb * _TintColor.rgb * input.vColor.rgb * _Intensity * mask;
                float alpha = saturate(tex.a * _TintColor.a * input.vColor.a * mask);
                float3 fogged = StandardApplyFog(col, input.vWorldPos);
                col = lerp(col, fogged, 0.5);
                return float4(max(col, 0.0.xxx), alpha);
            }
        }
    ENDSLANG
}
