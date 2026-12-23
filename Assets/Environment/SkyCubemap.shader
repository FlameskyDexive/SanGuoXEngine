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
    _SkyFogDistance ("Sky Fog Distance", Float) = 525.43
    _SkyCenter ("Sky Sphere Center (xyz, w=enabled)", Vector4) = (0.0, 90.71, 595.0, 1.0)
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

            out vec3 vWorldDir;

            void main()
            {
                gl_Position = TransformSkyboxClip(vertexPosition);
                vWorldDir = vertexPosition;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "Lighting"

            layout (location = 0) out vec4 fragColor;

            in vec3 vWorldDir;

            uniform samplerCube _Tex;
            uniform vec4 _Tint;
            uniform float _Exposure;
            uniform float _Rotation;
            uniform float _SkyFogDistance;
            uniform vec4 _SkyCenter;

            uniform float _DarkScreen;
            uniform vec4 _WetnessParams;

            vec3 RotateAroundYInDegrees(vec3 v, float degrees)
            {
                float alpha = degrees * 0.01745329252;
                float s = sin(alpha);
                float c = cos(alpha);
                return vec3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            void main()
            {
                vec3 rayDir = normalize(vWorldDir);
                vec3 worldPos;
                vec3 sphereDir;
                if (_SkyCenter.w > 0.5)
                {
                    // Exact ray-sphere intersection matching Unity Root/sky 3D sphere mesh.
                    vec3 oc = _WorldSpaceCameraPos - _SkyCenter.xyz;
                    float R = max(_SkyFogDistance, 1.0);
                    float b = dot(oc, rayDir);
                    float cSph = dot(oc, oc) - R * R;
                    float disc = max(b * b - cSph, 0.0);
                    float t = max(-b + sqrt(disc), 0.0);
                    worldPos = _WorldSpaceCameraPos + rayDir * t;
                    sphereDir = normalize(worldPos - _SkyCenter.xyz);
                }
                else
                {
                    worldPos = _WorldSpaceCameraPos + rayDir * _SkyFogDistance;
                    sphereDir = rayDir;
                }

                vec3 texDir = RotateAroundYInDegrees(sphereDir, -_Rotation);
                vec3 c = texture(_Tex, texDir).rgb;
                // jws2 S_Standard_Skybox_Cubed: c * _Tint * unity_ColorSpaceDouble * _Exposure
                // In Linear color space, unity_ColorSpaceDouble = 4.5947938.
                c = c * _Tint.rgb * 4.5947938 * _Exposure;
                c *= clamp(1.0 - _DarkScreen, 0.0, 1.0);
                #ifdef ENABLE_RAIN
                    c *= (1.0 - clamp(_WetnessParams.x, 0.0, 1.0) * 0.3);
                #endif
                #ifdef ENABLE_HEIGHT_FOG
                    vec3 sunDir = (_DirectionalLightEnabled != 0 && length(_DirectionalLightDirection) > 0.001)
                        ? normalize(_DirectionalLightDirection) : vec3(0.0, 1.0, 0.0);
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

            struct VSInput
            {
                float3 vertexPosition : POSITION;
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float3 vWorldDir : TEXCOORD0;
            };

            VSOutput main(VSInput input)
            {
                VSOutput output;
                output.position = TransformSkyboxClip(input.vertexPosition);
                output.vWorldDir = input.vertexPosition;
                return output;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardLighting"

            TextureCube _Tex : register(t0);
            SamplerState _TexSampler : register(s0);

            cbuffer SkyCubemapProperties : register(b2)
            {
                float4 _Tint;
                float4 _SkyCenter;
                float4 _WetnessParams;
                float _Exposure;
                float _Rotation;
                float _SkyFogDistance;
                float _DarkScreen;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float3 vWorldDir : TEXCOORD0;
            };

            float3 RotateAroundYInDegrees(float3 v, float degrees)
            {
                float alpha = degrees * 0.01745329252;
                float s = sin(alpha);
                float c = cos(alpha);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            float4 main(PSInput input) : SV_Target
            {
                float3 rayDir = normalize(input.vWorldDir);
                float3 worldPos;
                float3 sphereDir;
                if (_SkyCenter.w > 0.5)
                {
                    // Exact ray-sphere intersection matching Unity Root/sky 3D sphere mesh.
                    float3 oc = _WorldSpaceCameraPos - _SkyCenter.xyz;
                    float R = max(_SkyFogDistance, 1.0);
                    float b = dot(oc, rayDir);
                    float cSph = dot(oc, oc) - R * R;
                    float disc = max(b * b - cSph, 0.0);
                    float t = max(-b + sqrt(disc), 0.0);
                    worldPos = _WorldSpaceCameraPos + rayDir * t;
                    sphereDir = normalize(worldPos - _SkyCenter.xyz);
                }
                else
                {
                    worldPos = _WorldSpaceCameraPos + rayDir * _SkyFogDistance;
                    sphereDir = rayDir;
                }

                float3 texDir = RotateAroundYInDegrees(sphereDir, -_Rotation);
                float3 c = _Tex.Sample(_TexSampler, texDir).rgb;
                // In Linear color space, unity_ColorSpaceDouble = 4.5947938.
                c = c * _Tint.rgb * 4.5947938 * _Exposure;
                c *= saturate(1.0 - _DarkScreen);
                #ifdef ENABLE_RAIN
                    c *= (1.0 - saturate(_WetnessParams.x) * 0.3);
                #endif
                #ifdef ENABLE_HEIGHT_FOG
                    float3 sunDir = (_StandardLightFlags.x != 0 && length(_StandardDirectionalDirectionIntensity.xyz) > 0.001)
                        ? normalize(_StandardDirectionalDirectionIntensity.xyz) : float3(0.0, 1.0, 0.0);
                    float4 fog = XEngineEvaluateHeightFog(StandardHeightFogParams(), worldPos, _WorldSpaceCameraPos, sunDir);
                    c = XEngineApplyHeightFog(c, fog);
                #endif
                return float4(max(c, 0.0.xxx), 1.0);
            }
        }
    ENDSLANG
}
