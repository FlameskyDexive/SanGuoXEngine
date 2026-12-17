Shader "Sanguo/SkillSlash"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Slash Texture", Texture2D) = "white"
    _DissolveTex ("Dissolve Noise", Texture2D) = "white"
    _TintColor ("Primary Color", Color) = (1.0, 0.78, 0.25, 1.0)
    _EdgeColor ("Dissolve Edge Color", Color) = (1.0, 0.35, 0.08, 1.0)
    _Intensity ("HDR Intensity", Float) = 1.85
    _DissolveAmount ("Dissolve Amount", Float) = 0.0
    _EdgeWidth ("Edge Width", Float) = 0.12
    _U_Speed ("U Speed", Float) = 1.8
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
            uniform sampler2D _DissolveTex;
            uniform vec4 _TintColor;
            uniform vec4 _EdgeColor;
            uniform float _Intensity;
            uniform float _DissolveAmount;
            uniform float _EdgeWidth;
            uniform float _U_Speed;

            void main()
            {
                vec2 uv = vec2(vUV0.x - _Time.y * _U_Speed, vUV0.y);
                vec4 tex = texture(_MainTex, uv);
                float n = texture(_DissolveTex, vUV0 * 1.5).r;

                float threshold = clamp(_DissolveAmount, 0.0, 1.0);
                float dissolveMask = smoothstep(threshold - 0.04, threshold + 0.04, n);
                float edgeBand = smoothstep(threshold, threshold + max(_EdgeWidth, 0.01), n);
                float edge = dissolveMask * (1.0 - edgeBand);

                // Procedural crescent blade arc so untextured quads render as sharp sweeping slashes, not solid squares.
                float u = clamp(vUV0.x, 0.0, 1.0);
                float v = clamp(vUV0.y, 0.0, 1.0);
                float arcFade = pow(sin(u * 3.14159265), 0.75);
                float bladeCenter = 0.52 + 0.24 * sin(u * 3.14159265);
                float bladeHalfWidth = 0.035 + 0.135 * arcFade;
                float distToBlade = abs(v - bladeCenter) / max(bladeHalfWidth, 0.01);
                float bladeMask = smoothstep(1.0, 0.22, distToBlade) * arcFade;
                float hotSpine = smoothstep(0.45, 0.0, distToBlade) * arcFade;

                vec3 baseCol = mix(_TintColor.rgb, _EdgeColor.rgb * 1.35, edge);
                baseCol = mix(baseCol, vec3(1.0, 0.98, 0.92), hotSpine * 0.28);
                vec3 col = tex.rgb * baseCol * vColor.rgb * _Intensity * bladeMask;
                float alpha = clamp(tex.a * _TintColor.a * vColor.a * dissolveMask * bladeMask, 0.0, 1.0);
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
            Texture2D _DissolveTex : register(t1);
            SamplerState _DissolveTexSampler : register(s1);

            cbuffer SkillSlashProperties : register(b2)
            {
                float4 _TintColor;
                float4 _EdgeColor;
                float _Intensity;
                float _DissolveAmount;
                float _EdgeWidth;
                float _U_Speed;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float2 uv = float2(input.vUV0.x - _Time.y * _U_Speed, input.vUV0.y);
                float4 tex = _MainTex.Sample(_MainTexSampler, uv);
                float n = _DissolveTex.Sample(_DissolveTexSampler, input.vUV0 * 1.5).r;

                float threshold = clamp(_DissolveAmount, 0.0, 1.0);
                float dissolveMask = smoothstep(threshold - 0.04, threshold + 0.04, n);
                float edgeBand = smoothstep(threshold, threshold + max(_EdgeWidth, 0.01), n);
                float edge = dissolveMask * (1.0 - edgeBand);

                float u = saturate(input.vUV0.x);
                float v = saturate(input.vUV0.y);
                float arcFade = pow(sin(u * 3.14159265), 0.75);
                float bladeCenter = 0.52 + 0.24 * sin(u * 3.14159265);
                float bladeHalfWidth = 0.035 + 0.135 * arcFade;
                float distToBlade = abs(v - bladeCenter) / max(bladeHalfWidth, 0.01);
                float bladeMask = smoothstep(1.0, 0.22, distToBlade) * arcFade;
                float hotSpine = smoothstep(0.45, 0.0, distToBlade) * arcFade;

                float3 baseCol = lerp(_TintColor.rgb, _EdgeColor.rgb * 1.35, edge);
                baseCol = lerp(baseCol, float3(1.0, 0.98, 0.92), hotSpine * 0.28);
                float3 col = tex.rgb * baseCol * input.vColor.rgb * _Intensity * bladeMask;
                float alpha = clamp(tex.a * _TintColor.a * input.vColor.a * dissolveMask * bladeMask, 0.0, 1.0);
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
