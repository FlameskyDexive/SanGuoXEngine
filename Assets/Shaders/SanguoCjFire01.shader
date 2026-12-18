Shader "Sanguo/CjFire01"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
    Variant("GPU_INSTANCING")
    Variant("GPU_INSTANCING", "HAS_UV")
    Variant("GPU_INSTANCING", "HAS_COLORS")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Fire Texture", Texture2D) = "white"
    _NoiseTex ("Noise Texture", Texture2D) = "white"
    _MaskTex ("Mask Texture", Texture2D) = "white"
    _TintColor ("Fire Tint Color", Color) = (1.0, 0.65, 0.25, 1.0)
    _Speed ("Scroll Speed", Float) = 1.2
    _Distort ("Distortion Strength", Float) = 0.08
    _Intensity ("HDR Fire Intensity", Float) = 2.5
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
                vec3 wp = TransformPosition(vertexPosition);
                vWorldPos = wp;
                gl_Position = xengine_MatVP * vec4(wp, 1.0);
                vUV0 = vertexTexCoord0;
                #ifdef HAS_COLORS
                    vColor = GetInstanceColor();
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
            uniform float _Intensity;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                float t = _Time.y * _Speed;
                vec2 noise = texture(_NoiseTex, vUV0 * vec2(0.5, 0.35) + vec2(0.0, -t * 0.45)).rg * 2.0 - 1.0;
                vec2 fireUV = vUV0 * vec2(1.0, 0.85) + vec2(0.0, -t * 0.65) + noise * _Distort;
                vec4 fire = texture(_MainTex, fireUV);
                fire.rgb = DecodeColorTexture(fire.rgb, _MainTex_SrgbDecode);
                float mask = texture(_MaskTex, vUV0).r;
                float vFade = smoothstep(0.0, 0.14, vUV0.y) * smoothstep(1.0, 0.45, vUV0.y);
                float lum = dot(fire.rgb, vec3(0.3, 0.59, 0.11));
                float flameMask = mask * vFade * clamp(lum * 2.4, 0.0, 1.0);

                vec3 flameGrad = mix(vec3(1.0, 0.88, 0.38), _TintColor.rgb, smoothstep(0.15, 0.72, vUV0.y));
                vec3 col = fire.rgb * flameGrad * vColor.rgb * _Intensity * mask * vFade;
                float alpha = clamp(flameMask * _TintColor.a * vColor.a, 0.0, 1.0);
                fragColor = vec4(max(col, vec3(0.0)), alpha);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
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
                XENGINE_SETUP_INSTANCE(input);
                VSOutput o;
                float4 worldPos = mul(XENGINE_MATRIX_M, float4(input.vertexPosition, 1.0));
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

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _NoiseTex : register(t1);
            SamplerState _NoiseTexSampler : register(s1);
            Texture2D _MaskTex : register(t2);
            SamplerState _MaskTexSampler : register(s2);

            cbuffer CjFire01Properties : register(b2)
            {
                float4 _TintColor;
                float _Speed;
                float _Distort;
                float _Intensity;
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
                float t = _Time.y * _Speed;
                float2 noise = _NoiseTex.Sample(_NoiseTexSampler, input.vUV0 * float2(0.5, 0.35) + float2(0.0, -t * 0.45)).rg * 2.0 - 1.0;
                float2 fireUV = input.vUV0 * float2(1.0, 0.85) + float2(0.0, -t * 0.65) + noise * _Distort;
                float4 fire = _MainTex.Sample(_MainTexSampler, fireUV);
                fire.rgb = DecodeColorTexture(fire.rgb, _MainTex_SrgbDecode);
                float mask = _MaskTex.Sample(_MaskTexSampler, input.vUV0).r;
                float vFade = smoothstep(0.0, 0.14, input.vUV0.y) * smoothstep(1.0, 0.45, input.vUV0.y);
                float lum = dot(fire.rgb, float3(0.3, 0.59, 0.11));
                float flameMask = mask * vFade * saturate(lum * 2.4);

                float3 flameGrad = lerp(float3(1.0, 0.88, 0.38), _TintColor.rgb, smoothstep(0.15, 0.72, input.vUV0.y));
                float3 col = fire.rgb * flameGrad * input.vColor.rgb * _Intensity * mask * vFade;
                float alpha = saturate(flameMask * _TintColor.a * input.vColor.a);
                return float4(max(col, 0.0.xxx), alpha);
            }
        }
    ENDSLANG
}
