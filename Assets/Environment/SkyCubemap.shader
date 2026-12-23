Shader "Sanguo/SkyCubemap"

Variants
{
    Variant("ENABLE_HEIGHT_FOG")
    Variant("ENABLE_RAIN")
    Variant("ENABLE_HEIGHT_FOG", "ENABLE_RAIN")
}

Properties
{
    _Tex ("Cubemap (HDR)", Cube) = "white"
    _Tint ("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
    _Exposure ("Exposure", Float) = 1.0
    _Rotation ("Rotation", Float) = 0.0
    _SkyFogDistance ("Sky Fog Distance", Float) = 2000.0
}

Pass "SkyCubemap"
{
    Tags { "RenderOrder" = "Opaque" }
    Cull None
    ZWrite Off
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform float _Rotation;

            out vec3 vTexcoord;
            out vec3 vWorldDir;

            vec3 RotateAroundYInDegrees(vec3 v, float degrees)
            {
                float alpha = degrees * 0.01745329252;
                float s = sin(alpha);
                float c = cos(alpha);
                return vec3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            void main()
            {
                vec3 rotated = RotateAroundYInDegrees(vertexPosition, _Rotation);
                gl_Position = TransformSkyboxClip(rotated);
                vTexcoord = vertexPosition;
                vWorldDir = rotated;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "ShaderLibrary/HeightFog"

            layout (location = 0) out vec4 fragColor;

            in vec3 vTexcoord;
            in vec3 vWorldDir;

            uniform samplerCube _Tex;
            uniform vec4 _Tint;
            uniform float _Exposure;
            uniform float _SkyFogDistance;

            uniform float _DarkScreen;
            uniform vec4 _WetnessParams;
            uniform vec4 _SunDirection;
            uniform vec4 _HeightFogFirstData;
            uniform vec4 _HeightFogSecondData;
            uniform vec4 _HeightFogCommonData;
            uniform vec4 _HeightFogInscatterData;
            uniform vec4 _HeightFogColor;
            uniform vec4 _HeightFogInscatteringColor;

            void main()
            {
                vec3 dir = normalize(vTexcoord);
                vec3 c = texture(_Tex, dir).rgb;
                // jws2 S_Standard_Skybox_Cubed: c * _Tint * unity_ColorSpaceDouble * _Exposure
                // In Linear color space, unity_ColorSpaceDouble = 4.5947938.
                c = c * _Tint.rgb * 4.5947938 * _Exposure;
                c *= clamp(1.0 - _DarkScreen, 0.0, 1.0);
                #ifdef ENABLE_RAIN
                    c *= (1.0 - clamp(_WetnessParams.x, 0.0, 1.0) * 0.3);
                #endif
                #ifdef ENABLE_HEIGHT_FOG
                    vec3 worldPos = _WorldSpaceCameraPos + normalize(vWorldDir) * _SkyFogDistance;
                    vec3 sunDir = length(_SunDirection.xyz) > 0.001 ? normalize(_SunDirection.xyz) : vec3(0.0, 1.0, 0.0);
                    vec4 fog = XEngineEvaluateHeightFog(
                        _HeightFogFirstData, _HeightFogSecondData, _HeightFogCommonData,
                        _HeightFogInscatterData, _HeightFogColor, _HeightFogInscatteringColor,
                        worldPos, _WorldSpaceCameraPos, sunDir);
                    c = XEngineApplyHeightFog(c, fog);
                #endif
                fragColor = vec4(max(c, vec3(0.0)), 1.0);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #include "XEngineCG"

            cbuffer SkyCubemapProperties : register(b2)
            {
                float4 _Tint;
                float _Exposure;
                float _Rotation;
                float _SkyFogDistance;
                float _DarkScreen;
                float4 _WetnessParams;
                float4 _SunDirection;
                float4 _HeightFogFirstData;
                float4 _HeightFogSecondData;
                float4 _HeightFogCommonData;
                float4 _HeightFogInscatterData;
                float4 _HeightFogColor;
                float4 _HeightFogInscatteringColor;
            };

            struct VSInput
            {
                float3 vertexPosition : POSITION;
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float3 vTexcoord : TEXCOORD0;
                float3 vWorldDir : TEXCOORD1;
            };

            float3 RotateAroundYInDegrees(float3 v, float degrees)
            {
                float alpha = degrees * 0.01745329252;
                float s = sin(alpha);
                float c = cos(alpha);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            VSOutput main(VSInput input)
            {
                VSOutput output;
                float3 rotated = RotateAroundYInDegrees(input.vertexPosition, _Rotation);
                output.position = TransformSkyboxClip(rotated);
                output.vTexcoord = input.vertexPosition;
                output.vWorldDir = rotated;
                return output;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "ShaderLibrary/HeightFog"

            TextureCube _Tex : register(t0);
            SamplerState _TexSampler : register(s0);

            cbuffer SkyCubemapProperties : register(b2)
            {
                float4 _Tint;
                float _Exposure;
                float _Rotation;
                float _SkyFogDistance;
                float _DarkScreen;
                float4 _WetnessParams;
                float4 _SunDirection;
                float4 _HeightFogFirstData;
                float4 _HeightFogSecondData;
                float4 _HeightFogCommonData;
                float4 _HeightFogInscatterData;
                float4 _HeightFogColor;
                float4 _HeightFogInscatteringColor;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float3 vTexcoord : TEXCOORD0;
                float3 vWorldDir : TEXCOORD1;
            };

            float4 main(PSInput input) : SV_Target
            {
                float3 dir = normalize(input.vTexcoord);
                float3 c = _Tex.Sample(_TexSampler, dir).rgb;
                // In Linear color space, unity_ColorSpaceDouble = 4.5947938.
                c = c * _Tint.rgb * 4.5947938 * _Exposure;
                c *= saturate(1.0 - _DarkScreen);
                #ifdef ENABLE_RAIN
                    c *= (1.0 - saturate(_WetnessParams.x) * 0.3);
                #endif
                #ifdef ENABLE_HEIGHT_FOG
                    float3 worldPos = _WorldSpaceCameraPos + normalize(input.vWorldDir) * _SkyFogDistance;
                    float3 sunDir = length(_SunDirection.xyz) > 0.001 ? normalize(_SunDirection.xyz) : float3(0.0, 1.0, 0.0);
                    XEngineHeightFogParams hf;
                    hf.first = _HeightFogFirstData;
                    hf.second = _HeightFogSecondData;
                    hf.commonData = _HeightFogCommonData;
                    hf.inscatter = _HeightFogInscatterData;
                    hf.color = _HeightFogColor;
                    hf.inscatterColor = _HeightFogInscatteringColor;
                    float4 fog = XEngineEvaluateHeightFog(hf, worldPos, _WorldSpaceCameraPos, sunDir);
                    c = XEngineApplyHeightFog(c, fog);
                #endif
                return float4(max(c, 0.0.xxx), 1.0);
            }
        }
    ENDSLANG
}
