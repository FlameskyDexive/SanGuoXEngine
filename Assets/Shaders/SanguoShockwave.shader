Shader "Sanguo/Shockwave"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Ring Texture", Texture2D) = "white"
    _TintColor ("Shockwave Color", Color) = (1.0, 0.72, 0.28, 1.0)
    _Intensity ("HDR Intensity", Float) = 1.9
    _RingRadius ("Ring Radius", Float) = 0.82
    _RingThickness ("Ring Thickness", Float) = 0.09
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
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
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

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec4 vColor;

            uniform sampler2D _MainTex;
            uniform vec4 _TintColor;
            uniform float _Intensity;
            uniform float _RingRadius;
            uniform float _RingThickness;

            void main()
            {
                vec2 p = vUV0 * 2.0 - 1.0;
                float r = length(p);
                float thickness = max(_RingThickness, 0.02);
                float band = 1.0 - smoothstep(0.0, thickness, abs(r - _RingRadius));
                float outerCutoff = smoothstep(1.0, 0.92, r);
                vec4 tex = texture(_MainTex, vUV0);

                vec3 col = tex.rgb * _TintColor.rgb * vColor.rgb * _Intensity * band * outerCutoff;
                float alpha = clamp(band * outerCutoff * tex.a * _TintColor.a * vColor.a, 0.0, 1.0);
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
                float4 worldPos = mul(xengine_ObjectToWorld, float4(input.vertexPosition, 1.0));
                o.position = mul(xengine_MatVP, worldPos);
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

            cbuffer ShockwaveProperties : register(b2)
            {
                float4 _TintColor;
                float _Intensity;
                float _RingRadius;
                float _RingThickness;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float2 p = input.vUV0 * 2.0 - 1.0;
                float r = length(p);
                float thickness = max(_RingThickness, 0.02);
                float band = 1.0 - smoothstep(0.0, thickness, abs(r - _RingRadius));
                float outerCutoff = smoothstep(1.0, 0.92, r);
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);

                float3 col = tex.rgb * _TintColor.rgb * input.vColor.rgb * _Intensity * band * outerCutoff;
                float alpha = clamp(band * outerCutoff * tex.a * _TintColor.a * input.vColor.a, 0.0, 1.0);
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
