Shader "Sanguo/BillBoard"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_NORMALS")
    Variant("HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("GPU_INSTANCING")
    Variant("GPU_INSTANCING", "HAS_UV")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_NORMALS")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
}

Properties
{
    [MainTexture] _MainTex ("Billboard Atlas", Texture2D) = "white"
    _CutOff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
    _TreePosition ("Tree World Position", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _UV_Offset ("UV Offset (uvX, uvY, uvWidth, 0)", Vector4) = (0.0, 0.0, 1.0, 0.0)
    _AddColor ("Add Color (RGB * Weight)", Vector4) = (1.0, 1.0, 1.0, 1.0)
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Opaque", "DisableBatching" = "True" }
    Cull None
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform vec4 _TreePosition;
            uniform vec4 _UV_Offset;

            out vec2 vUV0;
            out vec3 vWorldPos;

            void main()
            {
                mat4 modelMat = GetModelMatrix();
                vec3 treePos = _TreePosition.w > 0.5 ? _TreePosition.xyz : modelMat[3].xyz;
                vec3 dir = _WorldSpaceCameraPos - treePos;
                dir.y = 0.0;
                float lenSq = dot(dir, dir);
                vec3 fwd = lenSq > 1e-6 ? dir * inversesqrt(lenSq) : vec3(0.0, 0.0, 1.0);
                float c = clamp(dot(fwd, vec3(0.0, 0.0, 1.0)), -1.0, 1.0);
                float s = (dot(fwd, vec3(1.0, 0.0, 0.0)) >= 0.0 ? 1.0 : -1.0) * sqrt(max(1.0 - c * c, 0.0));

                vec3 v = vertexPosition;
                vec3 rotV = vec3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
                vec4 worldPos = modelMat * vec4(rotV, 1.0);
                vWorldPos = worldPos.xyz;
                gl_Position = xengine_MatVP * worldPos;

                float uvW = _UV_Offset.z > 0.0001 ? _UV_Offset.z : 1.0;
                vUV0 = vec2(vertexTexCoord0.x * uvW + _UV_Offset.x, vertexTexCoord0.y + _UV_Offset.y);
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
            uniform float _CutOff;
            uniform vec4 _AddColor;
            uniform float _MainTex_SrgbDecode;

            uniform vec4 TK_LOD2Color;
            uniform vec4 _BillBoardAmbientColor;
            uniform float _DarkScreen;
            uniform float _LodFogOpacity;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                if (tex.a < _CutOff)
                    discard;

                vec3 col = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                vec3 addCol = length(_AddColor.rgb) > 0.001 ? _AddColor.rgb : vec3(1.0);
                vec3 lod2Tint = length(TK_LOD2Color.rgb) > 0.001 ? TK_LOD2Color.rgb : vec3(1.0);
                vec3 bbAmb = length(_BillBoardAmbientColor.rgb) > 0.001 ? _BillBoardAmbientColor.rgb : vec3(1.0);

                col = col * addCol * bbAmb * lod2Tint;
                col *= clamp(1.0 - _DarkScreen, 0.0, 1.0);

                vec3 fogged = ApplyFog(col, vWorldPos);
                float lodOpacity = _LodFogOpacity > 0.001 ? clamp(_LodFogOpacity, 0.0, 1.0) : 0.801;
                col = mix(col, fogged, lodOpacity);
                fragColor = vec4(max(col, vec3(0.0)), 1.0);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer BillBoardProperties : register(b2)
            {
                float4 _TreePosition;
                float4 _UV_Offset;
                float4 _AddColor;
                float _CutOff;
                float _MainTex_SrgbDecode;
                float _DarkScreen;
                float _LodFogOpacity;
                float4 TK_LOD2Color;
                float4 _BillBoardAmbientColor;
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
                float4x4 objToWorld = XENGINE_MATRIX_M;
                float3 objOrigin = float3(objToWorld[0][3], objToWorld[1][3], objToWorld[2][3]);
                float3 treePos = _TreePosition.w > 0.5 ? _TreePosition.xyz : objOrigin;
                float3 dir = _WorldSpaceCameraPos - treePos;
                dir.y = 0.0;
                float lenSq = dot(dir, dir);
                float3 fwd = lenSq > 1e-6 ? dir * rsqrt(lenSq) : float3(0.0, 0.0, 1.0);
                float c = clamp(dot(fwd, float3(0.0, 0.0, 1.0)), -1.0, 1.0);
                float s = (dot(fwd, float3(1.0, 0.0, 0.0)) >= 0.0 ? 1.0 : -1.0) * sqrt(max(1.0 - c * c, 0.0));

                float3 v = input.vertexPosition;
                float3 rotV = float3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
                float4 worldPos = mul(objToWorld, float4(rotV, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.position = mul(xengine_MatVP, worldPos);

                #ifdef HAS_UV
                    float2 rawUV = input.vertexTexCoord0;
                #else
                    float2 rawUV = float2(0.0, 0.0);
                #endif
                float uvW = _UV_Offset.z > 0.0001 ? _UV_Offset.z : 1.0;
                o.vUV0 = float2(rawUV.x * uvW + _UV_Offset.x, rawUV.y + _UV_Offset.y);
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer BillBoardProperties : register(b2)
            {
                float4 _TreePosition;
                float4 _UV_Offset;
                float4 _AddColor;
                float _CutOff;
                float _MainTex_SrgbDecode;
                float _DarkScreen;
                float _LodFogOpacity;
                float4 TK_LOD2Color;
                float4 _BillBoardAmbientColor;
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
                if (tex.a < _CutOff)
                    discard;

                float3 col = DecodeColorTexture(tex.rgb, _MainTex_SrgbDecode);
                float3 addCol = length(_AddColor.rgb) > 0.001 ? _AddColor.rgb : 1.0.xxx;
                float3 lod2Tint = length(TK_LOD2Color.rgb) > 0.001 ? TK_LOD2Color.rgb : 1.0.xxx;
                float3 bbAmb = length(_BillBoardAmbientColor.rgb) > 0.001 ? _BillBoardAmbientColor.rgb : 1.0.xxx;

                col = col * addCol * bbAmb * lod2Tint;
                col *= saturate(1.0 - _DarkScreen);

                float3 fogged = StandardApplyFog(col, input.vWorldPos);
                float lodOpacity = _LodFogOpacity > 0.001 ? saturate(_LodFogOpacity) : 0.801;
                col = lerp(col, fogged, lodOpacity);
                return float4(max(col, 0.0.xxx), 1.0);
            }
        }
    ENDSLANG
}
