Shader "Sanguo/GroundCrackDecal"

Variants
{
    Variant("HAS_UV")
}

Properties
{
    [MainTexture] _MainTex ("Crack Albedo", Texture2D) = "white"
    _CrackColor ("Crack Tint", Color) = (0.14, 0.11, 0.09, 1.0)
    _CrackGlowColor ("Ember Glow Color", Color) = (1.0, 0.42, 0.08, 1.0)
    _GlowIntensity ("Glow Intensity", Float) = 2.2
    _Fade ("Opacity", Float) = 1.0
    _UvScaleOffset ("UV Scale Offset", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _NormalFade ("Normal Fade", Float) = 0.5
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull Front
    Blend SrcAlpha OneMinusSrcAlpha
    ZWrite Off
    ZTest Greater

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec4 vClipPos;
            out vec2 vUV0;

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                vClipPos = xengine_MatVP * worldPos;
                vUV0 = vertexTexCoord0;
                gl_Position = vClipPos;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            layout (location = 0) out vec4 fragColor;

            in vec4 vClipPos;
            in vec2 vUV0;

            uniform sampler2D _MainTex;
            uniform vec4 _CrackColor;
            uniform vec4 _CrackGlowColor;
            uniform float _GlowIntensity;
            uniform float _Fade;
            uniform vec4 _UvScaleOffset;
            uniform float _NormalFade;

            void main()
            {
                vec2 uv = vUV0 * _UvScaleOffset.xy + _UvScaleOffset.zw;
                vec2 centered = uv * 2.0 - 1.0;
                float r = length(centered);
                float angle = atan(centered.y, centered.x);

                // Procedural radial fracture pattern combined with optional crack texture.
                float spokes = abs(sin(angle * 7.0 + sin(r * 10.0) * 0.75));
                float crackLine = smoothstep(0.18, 0.02, spokes * (0.35 + r * 0.85));
                float radialMask = smoothstep(1.0, 0.25, r);
                vec4 tex = texture(_MainTex, uv);

                float emberCore = crackLine * smoothstep(0.75, 0.0, r) * _GlowIntensity;
                vec3 col = mix(_CrackColor.rgb * tex.rgb, _CrackGlowColor.rgb * emberCore, clamp(emberCore * 0.55, 0.0, 1.0));
                float alpha = clamp(max(crackLine, (1.0 - r) * 0.35) * radialMask * tex.a * _Fade * (0.5 + 0.5 * clamp(_NormalFade, 0.0, 1.0)), 0.0, 1.0);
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
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float4 vClipPos : TEXCOORD0;
                float2 vUV0 : TEXCOORD1;
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
                float4 worldPos = mul(xengine_ObjectToWorld, float4(input.vertexPosition, 1.0));
                o.vClipPos = mul(xengine_MatVP, worldPos);
                o.position = o.vClipPos;
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0;
                #else
                    o.vUV0 = float2(0.5, 0.5);
                #endif
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer GroundCrackDecalProperties : register(b2)
            {
                float4 _CrackColor;
                float4 _CrackGlowColor;
                float _GlowIntensity;
                float _Fade;
                float4 _UvScaleOffset;
                float _NormalFade;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float4 vClipPos : TEXCOORD0;
                float2 vUV0 : TEXCOORD1;
            };

            float4 main(PSInput input) : SV_Target
            {
                float2 uv = input.vUV0 * _UvScaleOffset.xy + _UvScaleOffset.zw;
                float2 centered = uv * 2.0 - 1.0;
                float r = length(centered);
                float angle = atan2(centered.y, centered.x);

                float spokes = abs(sin(angle * 7.0 + sin(r * 10.0) * 0.75));
                float crackLine = smoothstep(0.18, 0.02, spokes * (0.35 + r * 0.85));
                float radialMask = smoothstep(1.0, 0.25, r);
                float4 tex = _MainTex.Sample(_MainTexSampler, uv);

                float emberCore = crackLine * smoothstep(0.75, 0.0, r) * _GlowIntensity;
                float3 col = lerp(_CrackColor.rgb * tex.rgb, _CrackGlowColor.rgb * emberCore, clamp(emberCore * 0.55, 0.0, 1.0));
                float alpha = clamp(max(crackLine, (1.0 - r) * 0.35) * radialMask * tex.a * _Fade * (0.5 + 0.5 * clamp(_NormalFade, 0.0, 1.0)), 0.0, 1.0);
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
