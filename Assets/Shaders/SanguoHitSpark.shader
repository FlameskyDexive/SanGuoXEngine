Shader "Sanguo/HitSpark"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Spark Texture", Texture2D) = "white"
    _TintColor ("Outer Color", Color) = (1.0, 0.55, 0.12, 1.0)
    _CoreColor ("Hot Core Color", Color) = (1.0, 0.97, 0.85, 1.0)
    _Intensity ("HDR Intensity", Float) = 2.4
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
            uniform vec4 _CoreColor;
            uniform float _Intensity;

            void main()
            {
                vec2 p = vUV0 * 2.0 - 1.0;
                float r = length(p);
                float star = exp(-r * r * 11.0);
                float crossRay = exp(-abs(p.x) * 14.0) * exp(-abs(p.y) * 2.2) + exp(-abs(p.y) * 14.0) * exp(-abs(p.x) * 2.2);
                float radial = clamp(star + crossRay * 0.45, 0.0, 1.0) * smoothstep(1.0, 0.45, r);
                float core = smoothstep(0.32, 0.0, r);
                vec4 tex = texture(_MainTex, vUV0);

                vec3 col = mix(_TintColor.rgb, _CoreColor.rgb, core) * tex.rgb * vColor.rgb * _Intensity * radial;
                float alpha = clamp(radial * tex.a * _TintColor.a * vColor.a, 0.0, 1.0);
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

            cbuffer HitSparkProperties : register(b2)
            {
                float4 _TintColor;
                float4 _CoreColor;
                float _Intensity;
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
                float star = exp(-r * r * 11.0);
                float crossRay = exp(-abs(p.x) * 14.0) * exp(-abs(p.y) * 2.2) + exp(-abs(p.y) * 14.0) * exp(-abs(p.x) * 2.2);
                float radial = saturate(star + crossRay * 0.45) * smoothstep(1.0, 0.45, r);
                float core = smoothstep(0.32, 0.0, r);
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);

                float3 col = lerp(_TintColor.rgb, _CoreColor.rgb, core) * tex.rgb * input.vColor.rgb * _Intensity * radial;
                float alpha = clamp(radial * tex.a * _TintColor.a * input.vColor.a, 0.0, 1.0);
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
