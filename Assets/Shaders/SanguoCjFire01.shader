Shader "Sanguo/CjFire01"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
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
            uniform float _Intensity;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                float t = _Time.y * _Speed;
                vec2 noise = texture(_NoiseTex, vUV0 + vec2(0.0, -t * 0.85)).rg * 2.0 - 1.0;
                vec2 fireUV = vUV0 + vec2(0.0, -t * 0.5) + noise * _Distort;
                vec4 fire = texture(_MainTex, fireUV);
                fire.rgb = DecodeColorTexture(fire.rgb, _MainTex_SrgbDecode);
                float mask = texture(_MaskTex, vUV0).r;

                // Procedural flame tongue mask so untextured fire meshes render as warm flickering flames.
                float sway = sin(vUV0.y * 7.0 - t * 3.5 + vWorldPos.x * 0.35) * 0.14 * vUV0.y;
                float dx = abs((vUV0.x - 0.5) + sway);
                float widthAtY = mix(0.42, 0.04, pow(clamp(vUV0.y, 0.0, 1.0), 0.85));
                float tongue = smoothstep(widthAtY, widthAtY * 0.2, dx) * smoothstep(0.0, 0.15, vUV0.y) * smoothstep(1.0, 0.35, vUV0.y);
                float flicker = 0.78 + 0.22 * sin(t * 5.2 + vUV0.y * 11.0 + vWorldPos.z * 0.2);
                float flameMask = mask * tongue * flicker;

                vec3 flameGrad = mix(vec3(1.0, 0.92, 0.45), _TintColor.rgb, smoothstep(0.15, 0.75, vUV0.y));
                vec3 col = fire.rgb * flameGrad * vColor.rgb * _Intensity * flameMask;
                float alpha = clamp(fire.a * _TintColor.a * vColor.a * flameMask, 0.0, 1.0);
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
                float2 noise = _NoiseTex.Sample(_NoiseTexSampler, input.vUV0 + float2(0.0, -t * 0.85)).rg * 2.0 - 1.0;
                float2 fireUV = input.vUV0 + float2(0.0, -t * 0.5) + noise * _Distort;
                float4 fire = _MainTex.Sample(_MainTexSampler, fireUV);
                fire.rgb = DecodeColorTexture(fire.rgb, _MainTex_SrgbDecode);
                float mask = _MaskTex.Sample(_MaskTexSampler, input.vUV0).r;

                float sway = sin(input.vUV0.y * 7.0 - t * 3.5 + input.vWorldPos.x * 0.35) * 0.14 * input.vUV0.y;
                float dx = abs((input.vUV0.x - 0.5) + sway);
                float widthAtY = lerp(0.42, 0.04, pow(saturate(input.vUV0.y), 0.85));
                float tongue = smoothstep(widthAtY, widthAtY * 0.2, dx) * smoothstep(0.0, 0.15, input.vUV0.y) * smoothstep(1.0, 0.35, input.vUV0.y);
                float flicker = 0.78 + 0.22 * sin(t * 5.2 + input.vUV0.y * 11.0 + input.vWorldPos.z * 0.2);
                float flameMask = mask * tongue * flicker;

                float3 flameGrad = lerp(float3(1.0, 0.92, 0.45), _TintColor.rgb, smoothstep(0.15, 0.75, input.vUV0.y));
                float3 col = fire.rgb * flameGrad * input.vColor.rgb * _Intensity * flameMask;
                float alpha = saturate(fire.a * _TintColor.a * input.vColor.a * flameMask);
                return float4(max(col, 0.0.xxx), alpha);
            }
        }
    ENDSLANG
}
