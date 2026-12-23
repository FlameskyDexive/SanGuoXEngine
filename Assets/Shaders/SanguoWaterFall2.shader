Shader "Sanguo/WaterFall2"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_COLORS")
}

Properties
{
    [HideInInspector] _Culled ("Cull Mode", Float) = 2.0
    [MainTexture] _Tex1 ("Layer 1 Texture", Texture2D) = "white"
    _Tex2 ("Layer 2 Texture", Texture2D) = "white"
    _Tex_Noise ("Noise Texture", Texture2D) = "white"
    _Mask ("Mask Texture", Texture2D) = "white"
    _Color1 ("Layer 1 Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _Color2 ("Layer 2 Color", Color) = (1.0, 1.0, 1.0, 1.0)
    _Tex1Scale ("Layer 1 Tiling", Vector2) = (1.0, 2.0)
    _Tex2Scale ("Layer 2 Tiling", Vector2) = (2.0, 3.0)
    _NoiseScale ("Noise Tiling", Vector2) = (0.5, 2.0)
    _MaskScale ("Mask Tiling", Vector2) = (1.0, 0.6)
    _MaskOffset ("Mask Offset", Vector2) = (0.0, 0.2)
    _U1 ("Layer 1 U Speed", Float) = 0.0
    _V1 ("Layer 1 V Speed", Float) = 0.4
    _Rotator1 ("Layer 1 Rotator", Float) = 0.0
    _Desaturate1 ("Layer 1 Desaturate", Float) = 0.5
    _Alpha1 ("Layer 1 Alpha", Float) = 1.0
    _U2 ("Layer 2 U Speed", Float) = 0.0
    _V2 ("Layer 2 V Speed", Float) = 0.5
    _Rotator2 ("Layer 2 Rotator", Float) = 0.0
    _Desaturate2 ("Layer 2 Desaturate", Float) = 0.5
    _Alpha2 ("Layer 2 Alpha", Float) = 0.3
    _U_Noise ("Noise U Speed", Float) = 0.0
    _V_Noise ("Noise V Speed", Float) = 0.5
    _NoiseRotator ("Noise Rotator", Float) = 0.0
    _Noise_Intensity ("Noise Intensity", Float) = 0.05
    _MaskRotator ("Mask Rotator", Float) = 0.0
    _Tex1_SrgbDecode ("Tex1 sRGB Decode", Float) = 1.0
    _Tex2_SrgbDecode ("Tex2 sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull [_Culled]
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

            uniform sampler2D _Tex1;
            uniform sampler2D _Tex2;
            uniform sampler2D _Tex_Noise;
            uniform sampler2D _Mask;

            uniform vec4 _Color1;
            uniform vec4 _Color2;
            uniform vec2 _Tex1Scale;
            uniform vec2 _Tex2Scale;
            uniform vec2 _NoiseScale;
            uniform vec2 _MaskScale;
            uniform vec2 _MaskOffset;
            uniform float _U1;
            uniform float _V1;
            uniform float _Rotator1;
            uniform float _Desaturate1;
            uniform float _Alpha1;
            uniform float _U2;
            uniform float _V2;
            uniform float _Rotator2;
            uniform float _Desaturate2;
            uniform float _Alpha2;
            uniform float _U_Noise;
            uniform float _V_Noise;
            uniform float _NoiseRotator;
            uniform float _Noise_Intensity;
            uniform float _MaskRotator;
            uniform float _Tex1_SrgbDecode;
            uniform float _Tex2_SrgbDecode;

            vec2 RotateUV(vec2 uv, float rotPi)
            {
                float ang = rotPi * 3.141592654;
                float c = cos(ang);
                float s = sin(ang);
                vec2 p = uv - vec2(0.5);
                return vec2(p.x * c + p.y * s, -p.x * s + p.y * c) + vec2(0.5);
            }

            void main()
            {
                float t = _Time.y;
                vec2 ns = (abs(_NoiseScale.x) + abs(_NoiseScale.y) > 0.001) ? _NoiseScale : vec2(0.5, 2.0);
                vec2 ms = (abs(_MaskScale.x) + abs(_MaskScale.y) > 0.001) ? _MaskScale : vec2(1.0, 0.6);
                vec2 s1 = (abs(_Tex1Scale.x) + abs(_Tex1Scale.y) > 0.001) ? _Tex1Scale : vec2(1.0, 2.0);
                vec2 s2 = (abs(_Tex2Scale.x) + abs(_Tex2Scale.y) > 0.001) ? _Tex2Scale : vec2(2.0, 3.0);

                // Exact jws2 S_WaterFall2 math: noise.r * _Noise_Intensity, vertex color RGB/A fade, desaturate, no 1.35x alpha boost.
                vec2 noiseUV = RotateUV(vUV0 + vec2(_U_Noise, _V_Noise) * t, _NoiseRotator) * ns;
                float distort = texture(_Tex_Noise, noiseUV).r * _Noise_Intensity;

                vec2 uv1 = (RotateUV(vUV0 + vec2(_U1, _V1) * t, _Rotator1) + vec2(distort)) * s1;
                vec2 uv2 = (RotateUV(vUV0 + vec2(_U2, _V2) * t, _Rotator2) + vec2(distort)) * s2;
                vec4 c1 = texture(_Tex1, uv1);
                vec4 c2 = texture(_Tex2, uv2);
                c1.rgb = DecodeColorTexture(c1.rgb, _Tex1_SrgbDecode);
                c2.rgb = DecodeColorTexture(c2.rgb, _Tex2_SrgbDecode);

                float l1 = dot(c1.rgb, vec3(0.3, 0.59, 0.11));
                float l2 = dot(c2.rgb, vec3(0.3, 0.59, 0.11));
                vec3 d1 = mix(c1.rgb, vec3(l1), _Desaturate1);
                vec3 d2 = mix(c2.rgb, vec3(l2), _Desaturate2);

                vec2 maskUV = RotateUV(vUV0, _MaskRotator) * ms + _MaskOffset;
                float mask = texture(_Mask, maskUV).r;

                vec3 rgb = vColor.rgb * (_Color1.rgb * d1 + _Color2.rgb * d2);
                float alpha = clamp(vColor.a * ((c1.a * _Alpha1 * _Color1.a + c2.a * _Alpha2 * _Color2.a) * mask), 0.0, 1.0);
                rgb = ApplyFog(rgb, vWorldPos);
                fragColor = vec4(max(rgb, vec3(0.0)), alpha);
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
                float4 vColor : TEXCOORD1;
                float3 vWorldPos : TEXCOORD2;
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
            #include "StandardLighting"

            Texture2D _Tex1 : register(t0);
            SamplerState _Tex1Sampler : register(s0);
            Texture2D _Tex2 : register(t1);
            SamplerState _Tex2Sampler : register(s1);
            Texture2D _Tex_Noise : register(t2);
            SamplerState _Tex_NoiseSampler : register(s2);
            Texture2D _Mask : register(t3);
            SamplerState _MaskSampler : register(s3);

            cbuffer WaterFall2Properties : register(b2)
            {
                float4 _Color1;
                float4 _Color2;
                float2 _Tex1Scale;
                float2 _Tex2Scale;
                float2 _NoiseScale;
                float2 _MaskScale;
                float2 _MaskOffset;
                float _U1;
                float _V1;
                float _Rotator1;
                float _Desaturate1;
                float _Alpha1;
                float _U2;
                float _V2;
                float _Rotator2;
                float _Desaturate2;
                float _Alpha2;
                float _U_Noise;
                float _V_Noise;
                float _NoiseRotator;
                float _Noise_Intensity;
                float _MaskRotator;
                float _Tex1_SrgbDecode;
                float _Tex2_SrgbDecode;
                float _Culled;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : TEXCOORD1;
                float3 vWorldPos : TEXCOORD2;
            };

            float2 RotateUV(float2 uv, float rotPi)
            {
                float ang = rotPi * 3.141592654;
                float c = cos(ang);
                float s = sin(ang);
                float2 p = uv - float2(0.5, 0.5);
                return float2(p.x * c + p.y * s, -p.x * s + p.y * c) + float2(0.5, 0.5);
            }

            float4 main(PSInput input) : SV_Target
            {
                float t = _Time.y;
                float2 ns = (abs(_NoiseScale.x) + abs(_NoiseScale.y) > 0.001) ? _NoiseScale : float2(0.5, 2.0);
                float2 ms = (abs(_MaskScale.x) + abs(_MaskScale.y) > 0.001) ? _MaskScale : float2(1.0, 0.6);
                float2 s1 = (abs(_Tex1Scale.x) + abs(_Tex1Scale.y) > 0.001) ? _Tex1Scale : float2(1.0, 2.0);
                float2 s2 = (abs(_Tex2Scale.x) + abs(_Tex2Scale.y) > 0.001) ? _Tex2Scale : float2(2.0, 3.0);

                float2 noiseUV = RotateUV(input.vUV0 + float2(_U_Noise, _V_Noise) * t, _NoiseRotator) * ns;
                float distort = _Tex_Noise.Sample(_Tex_NoiseSampler, noiseUV).r * _Noise_Intensity;

                float2 uv1 = (RotateUV(input.vUV0 + float2(_U1, _V1) * t, _Rotator1) + distort.xx) * s1;
                float2 uv2 = (RotateUV(input.vUV0 + float2(_U2, _V2) * t, _Rotator2) + distort.xx) * s2;
                float4 c1 = _Tex1.Sample(_Tex1Sampler, uv1);
                float4 c2 = _Tex2.Sample(_Tex2Sampler, uv2);
                c1.rgb = DecodeColorTexture(c1.rgb, _Tex1_SrgbDecode);
                c2.rgb = DecodeColorTexture(c2.rgb, _Tex2_SrgbDecode);

                float l1 = dot(c1.rgb, float3(0.3, 0.59, 0.11));
                float l2 = dot(c2.rgb, float3(0.3, 0.59, 0.11));
                float3 d1 = lerp(c1.rgb, l1.xxx, _Desaturate1);
                float3 d2 = lerp(c2.rgb, l2.xxx, _Desaturate2);

                float2 maskUV = RotateUV(input.vUV0, _MaskRotator) * ms + _MaskOffset;
                float mask = _Mask.Sample(_MaskSampler, maskUV).r;

                float3 rgb = input.vColor.rgb * (_Color1.rgb * d1 + _Color2.rgb * d2);
                float alpha = saturate(input.vColor.a * ((c1.a * _Alpha1 * _Color1.a + c2.a * _Alpha2 * _Color2.a) * mask));
                rgb = StandardApplyFog(rgb, input.vWorldPos);
                return float4(max(rgb, 0.0.xxx), alpha);
            }
        }
    ENDSLANG
}
