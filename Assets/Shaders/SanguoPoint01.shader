Shader "Sanguo/Point01"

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
    [MainTexture] _MainTex ("Halo Texture", Texture2D) = "white"
    _TintColor ("Glow Color", Color) = (2.0046487, 0.3721486, 0.0, 1.0)
    _CircleMaskPower ("Circle Mask Power", Float) = 7.53
    _CircleMaskLight ("Circle Mask Light", Float) = 0.92
    _Intensity ("Glow Intensity", Float) = 1.0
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
            uniform vec4 _TintColor;
            uniform float _CircleMaskPower;
            uniform float _CircleMaskLight;
            uniform float _Intensity;
            uniform float _MainTex_SrgbDecode;

            void main()
            {
                // Exact port of jws2 Effects/S_Point_01:
                // emissive = _Color.rgb * vertexColor.rgb * saturate(pow((1 - distance(uv0, 0.5)) * _CircleMaskLight, max(0.1, _CircleMaskPower)))
                float power = _CircleMaskPower > 0.001 ? _CircleMaskPower : 7.53;
                float lightScale = _CircleMaskLight > 0.001 ? _CircleMaskLight : 0.92;
                float baseMask = max(1.0 - distance(vUV0, vec2(0.5, 0.5)), 0.0) * lightScale;
                float mask = clamp(pow(baseMask, max(0.1, power)), 0.0, 1.0);
                float intensity = _Intensity > 0.001 ? _Intensity : 1.0;
                vec3 col = _TintColor.rgb * vColor.rgb * mask * intensity;
                fragColor = vec4(max(col, vec3(0.0)), 1.0);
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

            cbuffer Point01Properties : register(b2)
            {
                float4 _TintColor;
                float _CircleMaskPower;
                float _CircleMaskLight;
                float _Intensity;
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
                float power = _CircleMaskPower > 0.001 ? _CircleMaskPower : 7.53;
                float lightScale = _CircleMaskLight > 0.001 ? _CircleMaskLight : 0.92;
                float baseMask = max(1.0 - distance(input.vUV0, float2(0.5, 0.5)), 0.0) * lightScale;
                float mask = saturate(pow(baseMask, max(0.1, power)));
                float intensity = _Intensity > 0.001 ? _Intensity : 1.0;
                float3 col = _TintColor.rgb * input.vColor.rgb * mask * intensity;
                return float4(max(col, 0.0.xxx), 1.0);
            }
        }
    ENDSLANG
}
