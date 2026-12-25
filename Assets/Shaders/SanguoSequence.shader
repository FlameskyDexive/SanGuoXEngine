Shader "Sanguo/Sequence"

Variants
{
    Variant("HAS_UV")
    Variant("GPU_INSTANCING")
    Variant("GPU_INSTANCING", "HAS_UV")
}

Properties
{
    [MainTexture] _MainTex ("Flipbook Atlas", Texture2D) = "white"
    _Width ("Columns", Float) = 4.0
    _Height ("Rows", Float) = 4.0
    _StartIndex ("Start Index", Float) = 0.0
    _EndIndex ("End Index", Float) = 15.0
    _Speed ("Playback Speed (FPS)", Float) = 12.0
    _Offset ("Time Offset", Float) = 0.0
    _AlphaCutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.3
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Opaque" }
    Cull None
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform float _Width;
            uniform float _Height;
            uniform float _StartIndex;
            uniform float _EndIndex;
            uniform float _Speed;
            uniform float _Offset;

            out vec2 vUV0;
            out vec3 vWorldPos;

            void main()
            {
                mat4 modelMat = GetModelMatrix();
                vec4 worldPos = modelMat * vec4(vertexPosition, 1.0);
                vWorldPos = worldPos.xyz;
                gl_Position = xengine_MatVP * worldPos;

                float cols = max(floor(_Width + 0.5), 1.0);
                float rows = max(floor(_Height + 0.5), 1.0);
                float total = max(_EndIndex - _StartIndex + 1.0, 1.0);
                float frameIdx = floor(mod((_Time.y + _Offset) * _Speed, total)) + _StartIndex;
                float rowIdx = floor(frameIdx / cols);
                float colIdx = mod(frameIdx, cols);
                vec2 cellSize = vec2(1.0 / cols, 1.0 / rows);
                vUV0 = vertexTexCoord0 * cellSize + vec2(colIdx / cols, rowIdx / rows);
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec3 vWorldPos;

            uniform sampler2D _MainTex;
            uniform float _AlphaCutoff;
            uniform float _MainTex_SrgbDecode;
            uniform float _DarkScreen;
            uniform vec4 TK_LOD2Color;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                if (tex.a < _AlphaCutoff)
                    discard;
                vec3 col = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                vec3 lod2Tint = length(TK_LOD2Color.rgb) > 0.001 ? TK_LOD2Color.rgb : vec3(1.0);
                col *= lod2Tint * clamp(1.0 - _DarkScreen, 0.0, 1.0);
                col = ApplyFog(col, vWorldPos);
                fragColor = vec4(max(col, vec3(0.0)), tex.a);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer SequenceProperties : register(b2)
            {
                float _Width;
                float _Height;
                float _StartIndex;
                float _EndIndex;
                float _Speed;
                float _Offset;
                float _AlphaCutoff;
                float _MainTex_SrgbDecode;
                float _DarkScreen;
                float3 _SeqPad;
                float4 TK_LOD2Color;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
                #ifdef HAS_UV
                    float2 vertexTexCoord0 : TEXCOORD0;
                #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                VSOutput o;
                float4 worldPos = mul(XENGINE_MATRIX_M, float4(input.vertexPosition, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.position = mul(xengine_MatVP, worldPos);

                float cols = max(floor(_Width + 0.5), 1.0);
                float rows = max(floor(_Height + 0.5), 1.0);
                float total = max(_EndIndex - _StartIndex + 1.0, 1.0);
                float frameIdx = floor(fmod(abs((_Time.y + _Offset) * _Speed), total)) + _StartIndex;
                float rowIdx = floor(frameIdx / cols);
                float colIdx = fmod(frameIdx, cols);
                float2 cellSize = float2(1.0 / cols, 1.0 / rows);
                #ifdef HAS_UV
                    float2 rawUV = input.vertexTexCoord0;
                #else
                    float2 rawUV = float2(0.0, 0.0);
                #endif
                o.vUV0 = rawUV * cellSize + float2(colIdx / cols, rowIdx / rows);
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer SequenceProperties : register(b2)
            {
                float _Width;
                float _Height;
                float _StartIndex;
                float _EndIndex;
                float _Speed;
                float _Offset;
                float _AlphaCutoff;
                float _MainTex_SrgbDecode;
                float _DarkScreen;
                float3 _SeqPad;
                float4 TK_LOD2Color;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
            };

            float4 main(PSInput input) : SV_Target
            {
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);
                if (tex.a < _AlphaCutoff)
                    discard;
                float3 col = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                float3 lod2Tint = length(TK_LOD2Color.rgb) > 0.001 ? TK_LOD2Color.rgb : 1.0.xxx;
                col *= lod2Tint * saturate(1.0 - _DarkScreen);
                col = StandardApplyFog(col, input.vWorldPos);
                return float4(max(col, 0.0.xxx), tex.a);
            }
        }
    ENDSLANG
}
