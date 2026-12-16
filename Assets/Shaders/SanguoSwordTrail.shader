Shader "Sanguo/SwordTrail"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Trail Texture", Texture2D) = "white"
    _NoiseTex ("Noise Texture", Texture2D) = "white"
    _TintColor ("Head Color", Color) = (1.0, 0.92, 0.65, 1.0)
    _TailColor ("Tail Color", Color) = (0.95, 0.32, 0.08, 0.0)
    _Intensity ("HDR Intensity", Float) = 2.4
    _ScrollSpeed ("Scroll Speed", Float) = 2.5
    _DistortStrength ("Distort Strength", Float) = 0.08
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
            uniform sampler2D _NoiseTex;
            uniform vec4 _TintColor;
            uniform vec4 _TailColor;
            uniform float _Intensity;
            uniform float _ScrollSpeed;
            uniform float _DistortStrength;

            void main()
            {
                vec2 noiseUV = vec2(vUV0.x * 2.0 - _Time.y * _ScrollSpeed, vUV0.y);
                float noise = texture(_NoiseTex, noiseUV).r;
                vec2 uv = vUV0 + vec2(0.0, (noise - 0.5) * _DistortStrength);
                vec4 tex = texture(_MainTex, uv);

                // U = 0 at newest blade tip, 1 at oldest tail; soft fade along V edges.
                float headToTail = clamp(vUV0.x, 0.0, 1.0);
                float tailMask = pow(1.0 - headToTail, 1.35);
                float edgeMask = smoothstep(0.0, 0.14, vUV0.y) * smoothstep(1.0, 0.86, vUV0.y);
                float bladeCore = smoothstep(0.55, 1.0, vUV0.y) * 0.6 + 0.4;

                vec4 grad = mix(_TintColor, _TailColor, headToTail);
                vec3 col = tex.rgb * grad.rgb * vColor.rgb * _Intensity * (0.65 + 0.55 * noise) * bladeCore;
                float alpha = clamp(tex.a * grad.a * vColor.a * tailMask * edgeMask, 0.0, 1.0);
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
            Texture2D _NoiseTex : register(t1);
            SamplerState _NoiseTexSampler : register(s1);

            cbuffer SwordTrailProperties : register(b2)
            {
                float4 _TintColor;
                float4 _TailColor;
                float _Intensity;
                float _ScrollSpeed;
                float _DistortStrength;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float2 noiseUV = float2(input.vUV0.x * 2.0 - _Time.y * _ScrollSpeed, input.vUV0.y);
                float noise = _NoiseTex.Sample(_NoiseTexSampler, noiseUV).r;
                float2 uv = input.vUV0 + float2(0.0, (noise - 0.5) * _DistortStrength);
                float4 tex = _MainTex.Sample(_MainTexSampler, uv);

                float headToTail = clamp(input.vUV0.x, 0.0, 1.0);
                float tailMask = pow(1.0 - headToTail, 1.35);
                float edgeMask = smoothstep(0.0, 0.14, input.vUV0.y) * smoothstep(1.0, 0.86, input.vUV0.y);
                float bladeCore = smoothstep(0.55, 1.0, input.vUV0.y) * 0.6 + 0.4;

                float4 grad = lerp(_TintColor, _TailColor, headToTail);
                float3 col = tex.rgb * grad.rgb * input.vColor.rgb * _Intensity * (0.65 + 0.55 * noise) * bladeCore;
                float alpha = clamp(tex.a * grad.a * input.vColor.a * tailMask * edgeMask, 0.0, 1.0);
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
