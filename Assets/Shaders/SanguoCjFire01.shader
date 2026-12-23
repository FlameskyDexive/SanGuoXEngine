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
    [MainTexture] _MainTex ("Tex1 Fire", Texture2D) = "white"
    _Tex2 ("Tex2 Secondary Fire", Texture2D) = "white"
    _NoiseTex ("Noise Texture", Texture2D) = "white"
    _MaskTex ("Mask Texture", Texture2D) = "white"
    _TintColor ("Fire HDR Color", Color) = (95.87451, 40.156864, 9.537255, 1.0)
    _Tex1ST ("Tex1 Tiling/Offset", Vector4) = (1.0, 0.82, 0.19, 0.21)
    _Tex2ST ("Tex2 Tiling/Offset", Vector4) = (2.0, 1.0, 0.0, 0.0)
    _NoiseST ("Noise Tiling/Offset", Vector4) = (0.5, 0.3, 0.0, 0.0)
    _ScrollUV ("Tex1 (xy) Tex2 (zw) Scroll", Vector4) = (0.0, 0.0, 0.1, -0.6)
    _NoiseScroll ("Noise (xy) Scroll, Distort (z), Desaturate (w)", Vector4) = (0.0, -0.3, -0.33, 0.5)
    _Distort ("Distortion Strength", Float) = -0.33
    _Desaturate ("Desaturate", Float) = 0.5
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull None
    Blend One One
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
                vec3 wp = TransformPosition(vertexPosition);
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

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec4 vColor;

            uniform sampler2D _MainTex;
            uniform sampler2D _Tex2;
            uniform sampler2D _NoiseTex;
            uniform sampler2D _MaskTex;
            uniform vec4 _TintColor;
            uniform vec4 _Tex1ST;
            uniform vec4 _Tex2ST;
            uniform vec4 _NoiseST;
            uniform vec4 _ScrollUV;
            uniform vec4 _NoiseScroll;
            uniform float _Distort;
            uniform float _Desaturate;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                // Exact port of jws2 Effects/S_Cj_Fire_01:
                // emissive = vColor.rgb * (_Color.rgb * lerp(tex2*tex1, lum(tex2*tex1), _Desaturate) * mask.r) * vColor.a * _Color.a
                float t = _Time.y;
                vec4 st1 = (length(_Tex1ST.xy) > 0.001) ? _Tex1ST : vec4(1.0, 1.0, 0.0, 0.0);
                vec4 st2 = (length(_Tex2ST.xy) > 0.001) ? _Tex2ST : vec4(1.0, 1.0, 0.0, 0.0);
                vec4 stN = (length(_NoiseST.xy) > 0.001) ? _NoiseST : vec4(0.5, 0.3, 0.0, 0.0);

                vec2 uv2 = (vUV0 + _ScrollUV.zw * t) * st2.xy + st2.zw;
                vec3 tex2 = DecodeColorTexture(texture(_Tex2, uv2).rgb, _MainTex_SrgbDecode);

                vec2 uvN = (vUV0 + _NoiseScroll.xy * t) * stN.xy + stN.zw;
                float noiseR = DecodeColorTexture(texture(_NoiseTex, uvN).rgb, _MainTex_SrgbDecode).r;

                vec2 uv1 = (vUV0 + _ScrollUV.xy * t + vec2(noiseR * _Distort)) * st1.xy + st1.zw;
                vec3 tex1 = DecodeColorTexture(texture(_MainTex, uv1).rgb, _MainTex_SrgbDecode);

                float maskR = DecodeColorTexture(texture(_MaskTex, vUV0).rgb, _MainTex_SrgbDecode).r;

                vec3 prod = tex1 * tex2;
                float lum = dot(prod, vec3(0.3, 0.59, 0.11));
                vec3 desat = mix(prod, vec3(lum), clamp(_Desaturate, 0.0, 1.0));
                vec3 col = vColor.rgb * (_TintColor.rgb * desat * maskR) * vColor.a * _TintColor.a;
                fragColor = vec4(clamp(col, vec3(0.0), vec3(15.0)), 1.0);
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
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                VSOutput o;
                float4 worldPos = mul(XENGINE_MATRIX_M, float4(input.vertexPosition, 1.0));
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
            Texture2D _Tex2 : register(t1);
            SamplerState _Tex2Sampler : register(s1);
            Texture2D _NoiseTex : register(t2);
            SamplerState _NoiseTexSampler : register(s2);
            Texture2D _MaskTex : register(t3);
            SamplerState _MaskTexSampler : register(s3);

            cbuffer CjFire01Properties : register(b2)
            {
                float4 _TintColor;
                float4 _Tex1ST;
                float4 _Tex2ST;
                float4 _NoiseST;
                float4 _ScrollUV;
                float4 _NoiseScroll;
                float _Distort;
                float _Desaturate;
                float _MainTex_SrgbDecode;
                float _FirePad;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float t = _Time.y;
                float4 st1 = (length(_Tex1ST.xy) > 0.001) ? _Tex1ST : float4(1.0, 1.0, 0.0, 0.0);
                float4 st2 = (length(_Tex2ST.xy) > 0.001) ? _Tex2ST : float4(1.0, 1.0, 0.0, 0.0);
                float4 stN = (length(_NoiseST.xy) > 0.001) ? _NoiseST : float4(0.5, 0.3, 0.0, 0.0);

                float2 uv2 = (input.vUV0 + _ScrollUV.zw * t) * st2.xy + st2.zw;
                float3 tex2 = DecodeColorTexture(_Tex2.Sample(_Tex2Sampler, uv2).rgb, _MainTex_SrgbDecode);

                float2 uvN = (input.vUV0 + _NoiseScroll.xy * t) * stN.xy + stN.zw;
                float noiseR = DecodeColorTexture(_NoiseTex.Sample(_NoiseTexSampler, uvN).rgb, _MainTex_SrgbDecode).r;

                float2 uv1 = (input.vUV0 + _ScrollUV.xy * t + (noiseR * _Distort).xx) * st1.xy + st1.zw;
                float3 tex1 = DecodeColorTexture(_MainTex.Sample(_MainTexSampler, uv1).rgb, _MainTex_SrgbDecode);

                float maskR = DecodeColorTexture(_MaskTex.Sample(_MaskTexSampler, input.vUV0).rgb, _MainTex_SrgbDecode).r;

                float3 prod = tex1 * tex2;
                float lum = dot(prod, float3(0.3, 0.59, 0.11));
                float3 desat = lerp(prod, lum.xxx, saturate(_Desaturate));
                float3 col = input.vColor.rgb * (_TintColor.rgb * desat * maskR) * input.vColor.a * _TintColor.a;
                return float4(clamp(col, 0.0.xxx, 15.0.xxx), 1.0);
            }
        }
    ENDSLANG
}
