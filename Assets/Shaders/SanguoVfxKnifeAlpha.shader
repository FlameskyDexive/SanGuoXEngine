Shader "Sanguo/VfxKnifeAlpha"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Main Texture", Texture2D) = "white"
    _MaskTex ("Mask Texture", Texture2D) = "white"
    _NoiseTex ("Noise Texture", Texture2D) = "black"
    _DetailTex ("Detail Texture", Texture2D) = "white"
    _TintColor ("Tint Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _TilingOffset ("Tiling Offset", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _SheetParams ("Sheet Cols Rows Frame Enable", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _Intensity ("Intensity", Float) = 1.0
    _Alpha ("Alpha", Float) = 1.0
    _U_Speed ("U Speed", Float) = 0.0
    _V_Speed ("V Speed", Float) = 0.0
    _DistortStrength ("Distort Strength", Float) = 0.0
    _UseDetail ("Use Detail", Float) = 0.0
    _UseMask ("Use Mask", Float) = 0.0
    _UseLumaAlpha ("Use Luma Alpha", Float) = 0.0
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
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
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec4 vColor;

            uniform sampler2D _MainTex;
            uniform sampler2D _MaskTex;
            uniform sampler2D _NoiseTex;
            uniform sampler2D _DetailTex;
            uniform vec4 _TintColor;
            uniform vec4 _TilingOffset;
            uniform vec4 _SheetParams;
            uniform float _Intensity;
            uniform float _Alpha;
            uniform float _U_Speed;
            uniform float _V_Speed;
            uniform float _DistortStrength;
            uniform float _UseDetail;
            uniform float _UseMask;
            uniform float _UseLumaAlpha;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                vec2 baseUV = vUV0;
                if (_SheetParams.w > 0.5)
                {
                    float cols = max(1.0, _SheetParams.x);
                    float rows = max(1.0, _SheetParams.y);
                    float frame = floor(_SheetParams.z);
                    float cx = mod(frame, cols);
                    float cy = floor(frame / cols);
                    baseUV = vec2((cx + vUV0.x) / cols, (rows - 1.0 - cy + vUV0.y) / rows);
                }

                vec2 scrollUV = baseUV * _TilingOffset.xy + _TilingOffset.zw + vec2(_U_Speed, _V_Speed) * _Time.y;
                if (_DistortStrength > 0.001)
                {
                    vec2 n = texture(_NoiseTex, vUV0 + vec2(_U_Speed * 0.5, _V_Speed * 0.5) * _Time.y).rg * 2.0 - 1.0;
                    scrollUV += n * _DistortStrength;
                }

                vec4 tex = texture(_MainTex, scrollUV);
                vec3 rgbLin = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                if (_UseDetail > 0.5)
                {
                    vec3 det = texture(_DetailTex, vUV0 + vec2(_U_Speed * 0.5, _V_Speed * 0.5) * _Time.y).rgb;
                    rgbLin *= mix(vec3(1.0), det, 0.7);
                }

                float mask = _UseMask > 0.5 ? texture(_MaskTex, vUV0).r : 1.0;
                float lum = dot(tex.rgb, vec3(0.299, 0.587, 0.114));
                float srcAlpha = _UseLumaAlpha > 0.5 ? smoothstep(0.03, 0.28, lum) : tex.a;
                float alpha = clamp(srcAlpha * _TintColor.a * vColor.a * _Alpha * mask, 0.0, 1.0);
                vec3 col = rgbLin * _TintColor.rgb * vColor.rgb * _Intensity;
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
            #include "StandardLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _MaskTex : register(t1);
            SamplerState _MaskTexSampler : register(s1);
            Texture2D _NoiseTex : register(t2);
            SamplerState _NoiseTexSampler : register(s2);
            Texture2D _DetailTex : register(t3);
            SamplerState _DetailTexSampler : register(s3);

            cbuffer VfxKnifeAlphaProperties : register(b2)
            {
                float4 _TintColor;
                float4 _TilingOffset;
                float4 _SheetParams;
                float _Intensity;
                float _Alpha;
                float _U_Speed;
                float _V_Speed;
                float _DistortStrength;
                float _UseDetail;
                float _UseMask;
                float _UseLumaAlpha;
                float _MainTex_SrgbDecode;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float2 baseUV = input.vUV0;
                if (_SheetParams.w > 0.5)
                {
                    float cols = max(1.0, _SheetParams.x);
                    float rows = max(1.0, _SheetParams.y);
                    float frame = floor(_SheetParams.z);
                    float cx = fmod(frame, cols);
                    float cy = floor(frame / cols);
                    baseUV = float2((cx + input.vUV0.x) / cols, (rows - 1.0 - cy + input.vUV0.y) / rows);
                }

                float2 scrollUV = baseUV * _TilingOffset.xy + _TilingOffset.zw + float2(_U_Speed, _V_Speed) * _Time.y;
                if (_DistortStrength > 0.001)
                {
                    float2 n = _NoiseTex.Sample(_NoiseTexSampler, input.vUV0 + float2(_U_Speed * 0.5, _V_Speed * 0.5) * _Time.y).rg * 2.0 - 1.0;
                    scrollUV += n * _DistortStrength;
                }

                float4 tex = _MainTex.Sample(_MainTexSampler, scrollUV);
                float3 rgbLin = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                if (_UseDetail > 0.5)
                {
                    float3 det = _DetailTex.Sample(_DetailTexSampler, input.vUV0 + float2(_U_Speed * 0.5, _V_Speed * 0.5) * _Time.y).rgb;
                    rgbLin *= lerp(float3(1.0, 1.0, 1.0), det, 0.7);
                }

                float mask = _UseMask > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0).r : 1.0;
                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                float srcAlpha = _UseLumaAlpha > 0.5 ? smoothstep(0.03, 0.28, lum) : tex.a;
                float alpha = saturate(srcAlpha * _TintColor.a * input.vColor.a * _Alpha * mask);
                float3 col = rgbLin * _TintColor.rgb * input.vColor.rgb * _Intensity;
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
