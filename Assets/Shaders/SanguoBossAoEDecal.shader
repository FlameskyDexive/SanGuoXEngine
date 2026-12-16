Shader "Sanguo/BossAoEDecal"

Variants
{
    Variant("HAS_UV")
}

Properties
{
    [MainTexture] _MainTex ("Mask Texture", Texture2D) = "white"
    _WarningColor ("Outer Ring Color", Color) = (1.0, 0.12, 0.08, 0.95)
    _FillColor ("Inner Fill Color", Color) = (1.0, 0.28, 0.05, 0.45)
    _Progress ("Telegraph Progress", Float) = 0.5
    _Fade ("Opacity", Float) = 1.0
    _PulseSpeed ("Pulse Speed", Float) = 8.0
    _UvScaleOffset ("UV Scale Offset", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _NormalFade ("Normal Fade", Float) = 0.5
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

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                gl_Position = xengine_MatVP * worldPos;
                vUV0 = vertexTexCoord0;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;

            uniform sampler2D _MainTex;
            uniform vec4 _WarningColor;
            uniform vec4 _FillColor;
            uniform float _Progress;
            uniform float _Fade;
            uniform float _PulseSpeed;
            uniform vec4 _UvScaleOffset;
            uniform float _NormalFade;

            void main()
            {
                vec2 uv = vUV0 * _UvScaleOffset.xy + _UvScaleOffset.zw;
                vec2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) discard;

                float texMask = texture(_MainTex, uv).a;
                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed);
                float outerBorder = smoothstep(0.88, 0.96, r) * (1.0 - smoothstep(0.98, 1.0, r));
                float prog = clamp(_Progress, 0.0, 1.0);
                float innerFill = 1.0 - smoothstep(max(prog - 0.03, 0.0), prog + 0.01, r);
                float innerRim = smoothstep(max(prog - 0.05, 0.0), prog, r) * innerFill;
                float baseZone = 0.22 * (1.0 - r * 0.4);

                vec3 col = _FillColor.rgb * (baseZone + innerFill * 0.65) + _WarningColor.rgb * (outerBorder * 1.8 + innerRim * 1.5);
                col *= pulse;
                float alpha = clamp((baseZone * _FillColor.a + innerFill * _FillColor.a + outerBorder * _WarningColor.a + innerRim * 0.7) * texMask * _Fade, 0.0, 1.0);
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
                float2 vUV0 : TEXCOORD0;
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
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer BossAoEDecalProperties : register(b2)
            {
                float4 _WarningColor;
                float4 _FillColor;
                float _Progress;
                float _Fade;
                float _PulseSpeed;
                float4 _UvScaleOffset;
                float _NormalFade;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float2 uv = input.vUV0 * _UvScaleOffset.xy + _UvScaleOffset.zw;
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) discard;

                float texMask = _MainTex.Sample(_MainTexSampler, uv).a;
                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed);
                float outerBorder = smoothstep(0.88, 0.96, r) * (1.0 - smoothstep(0.98, 1.0, r));
                float prog = clamp(_Progress, 0.0, 1.0);
                float innerFill = 1.0 - smoothstep(max(prog - 0.03, 0.0), prog + 0.01, r);
                float innerRim = smoothstep(max(prog - 0.05, 0.0), prog, r) * innerFill;
                float baseZone = 0.22 * (1.0 - r * 0.4);

                float3 col = _FillColor.rgb * (baseZone + innerFill * 0.65) + _WarningColor.rgb * (outerBorder * 1.8 + innerRim * 1.5);
                col *= pulse;
                float alpha = clamp((baseZone * _FillColor.a + innerFill * _FillColor.a + outerBorder * _WarningColor.a + innerRim * 0.7) * texMask * _Fade, 0.0, 1.0);
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
