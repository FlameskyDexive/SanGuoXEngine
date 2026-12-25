Shader "Sanguo/TKWater"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_NORMALS")
}

Properties
{
    [MainTexture] _BumpMap ("Water Normal Map", Texture2D) = "normal"
    _FoamTex ("Foam Texture (R:Wave G:Shore B:Distort)", Texture2D) = "white"
    _WaveTex ("Wave Texture", Texture2D) = "black"
    _DepthTex ("Depth Texture", Texture2D) = "white"
    _Gradient ("Depth Color Ramp (optional)", Texture2D) = "black"
    _Color ("Deep Water Color (A=Opacity)", Color) = (0.0, 0.133, 0.205, 0.953)
    _LOD0Color ("Shallow Water Color", Color) = (0.0, 0.077, 0.080, 0.463)
    _FoamColor ("Foam Color", Color) = (0.251, 0.314, 0.323, 1.0)
    _Specular ("Sun Specular Color", Color) = (0.105, 0.098, 0.053, 1.0)
    _Gloss ("Sun Gloss", Float) = 1.26
    _WaveRefraction ("Refraction Strength", Float) = 1.42
    _WavesTiling ("Waves Tiling", Float) = 100.0
    _LargeWavesSpeed ("Large Waves Speed", Float) = -10.0
    _MediumWavesSpeed ("Medium Waves Speed", Float) = 10.0
    _BumpScale2 ("Reflection Normal Scale", Float) = 0.1
    _CubeBlur ("Reflection Roughness", Float) = 1.0
    _ReflectionIntensity ("Reflection Intensity", Float) = 0.0
    _ReflectionPow ("Fresnel Power", Float) = 6.0
    _DepthValue ("Depth Scale", Float) = 0.547
    _DepthValueFade ("Depth Fade", Float) = 1.0
    _FoamToggle ("Enable Shore Foam", Float) = 0.0
    _HasGradient ("Use Gradient Ramp Texture", Float) = 0.0
    _InterSectionFoamDepth ("Shore Foam Depth", Float) = 1.0
    _InterSectionWaveSpeed ("Shore Wave Speed", Float) = 10.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent", "RequireOpaqueTexture" = "True" }
    Cull Back
    Blend SrcAlpha OneMinusSrcAlpha
    ZWrite Off
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;
            out vec4 vClipPos;

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                vWorldPos = worldPos.xyz;
                vClipPos = xengine_MatVP * worldPos;
                gl_Position = vClipPos;
                vUV0 = vertexTexCoord0;
                vWorldNormal = normalize(mat3(transpose(xengine_WorldToObject)) * vertexNormal);
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardSurface"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec3 vWorldPos;
            in vec3 vWorldNormal;
            in vec4 vClipPos;

            uniform sampler2D _BumpMap;
            uniform sampler2D _FoamTex;
            uniform sampler2D _WaveTex;
            uniform sampler2D _DepthTex;
            uniform sampler2D _Gradient;
            uniform sampler2D _CameraOpaqueTexture;
            uniform sampler2D _CameraDepthTexture;

            uniform vec4 _Color;
            uniform vec4 _LOD0Color;
            uniform vec4 _FoamColor;
            uniform vec4 _Specular;
            uniform float _Gloss;
            uniform float _WaveRefraction;
            uniform float _WavesTiling;
            uniform float _LargeWavesSpeed;
            uniform float _MediumWavesSpeed;
            uniform float _BumpScale2;
            uniform float _CubeBlur;
            uniform float _ReflectionIntensity;
            uniform float _ReflectionPow;
            uniform float _DepthValue;
            uniform float _DepthValueFade;
            uniform float _FoamToggle;
            uniform float _HasGradient;
            uniform float _InterSectionFoamDepth;
            uniform float _InterSectionWaveSpeed;

            uniform vec4 _ReflectionColor;
            uniform vec4 _RotateSceneCubeMap;
            uniform vec4 _SunDirection;

            vec3 RotateByY(vec3 dir, vec4 rot)
            {
                if (rot.x < 0.5) return dir;
                return vec3(dir.x * rot.z - dir.z * rot.y, dir.y, dir.x * rot.y + dir.z * rot.z);
            }

            void main()
            {
                float tile = max(_WavesTiling * 0.001, 0.01);
                float tUnity = _Time.y * 0.05;
                vec2 uvA = vWorldPos.xz * tile + vec2(tUnity * _LargeWavesSpeed * 0.002, tUnity * _LargeWavesSpeed * 0.0013);
                vec2 uvB = vWorldPos.xz * tile * 1.47 + vec2(-tUnity * _MediumWavesSpeed * 0.0017, tUnity * _MediumWavesSpeed * 0.0021);

                vec3 nA = texture(_BumpMap, uvA).rgb * 2.0 - 1.0;
                vec3 nB = texture(_BumpMap, uvB).rgb * 2.0 - 1.0;
                vec3 rippleTS = normalize(vec3((nA.xy + nB.xy) * max(_BumpScale2, 0.05) * 2.0, 1.0));
                vec3 worldNormal = normalize(vec3(rippleTS.x, 1.0, rippleTS.y));

                vec2 screenUV = (vClipPos.xy / max(vClipPos.w, 1e-5)) * 0.5 + 0.5;
                float rawSceneDepth = texture(_CameraDepthTexture, screenUV).r;
                float eyeScene = linearizeDepthFromProjection(rawSceneDepth);
                float eyeSurface = linearizeDepthFromProjection(gl_FragCoord.z);
                float realDepth = max(eyeScene - eyeSurface, 0.0);
                float depthTex = texture(_DepthTex, vUV0).r;
                float depthFade = clamp(pow(clamp(realDepth * max(_DepthValue, 0.05) * 0.25 + (1.0 - depthTex) * 0.55, 0.0, 1.0), max(_DepthValueFade, 0.1)), 0.0, 1.0);

                float camDist = length(_WorldSpaceCameraPos - vWorldPos);
                float distFade = clamp(camDist * 0.02, 0.0, 1.0);
                float refractAmp = clamp(_WaveRefraction * 0.015, 0.0, 0.04) * depthFade * (1.0 - distFade * distFade);
                vec2 refrUV = clamp(screenUV + rippleTS.xy * refractAmp, vec2(0.001), vec2(0.999));
                vec3 sceneColor = texture(_CameraOpaqueTexture, refrUV).rgb;

                vec3 gradRamp = _HasGradient > 0.5
                    ? texture(_Gradient, vec2(depthFade, 0.5)).rgb
                    : mix(_LOD0Color.rgb, _Color.rgb * _Color.a, depthFade);
                vec3 refracted = _HasGradient > 0.5
                    ? min(gradRamp + _Color.rgb * _Color.a, vec3(1.0)) * sceneColor
                    : mix(sceneColor, gradRamp, clamp(_Color.a * (0.45 + 0.55 * depthFade), 0.2, 0.96));

                vec3 viewDir = normalize(_WorldSpaceCameraPos - vWorldPos);
                float ndotv = clamp(dot(worldNormal, viewDir), 0.0, 1.0);
                float fresnel = pow(1.0 - ndotv, max(_ReflectionPow, 1.0));

                vec3 reflDir = reflect(-viewDir, normalize(vec3(worldNormal.x * max(_BumpScale2, 0.01), worldNormal.y, worldNormal.z * max(_BumpScale2, 0.01))));
                vec3 rotRefl = RotateByY(reflDir, _RotateSceneCubeMap);
                vec3 reflTint = length(_ReflectionColor.rgb) > 0.001 ? _ReflectionColor.rgb : vec3(1.0);
                vec3 envRefl = MixIndirectSpecular(gradRamp, vWorldPos, rotRefl, viewDir, vec3(0.04), clamp(_CubeBlur, 0.04, 0.95))
                    * reflTint;

                vec3 sunDir = length(_SunDirection.xyz) > 0.001 ? normalize(_SunDirection.xyz) : normalize(vec3(0.4, 0.7, 0.5));
                vec3 halfVec = normalize(sunDir + viewDir);
                float specPow = exp2(clamp(_Gloss, 0.0, 1.5) * 10.0 + 1.0);
                vec3 sunSpec = _Specular.rgb * _Specular.a * pow(clamp(dot(worldNormal, halfVec), 0.0, 1.0), specPow);

                vec3 foamRgb = vec3(0.0);
                if (_FoamToggle > 0.5)
                {
                    vec2 foamUV = vWorldPos.xz * tile * 2.0 + vec2(tUnity * _InterSectionWaveSpeed * 0.01, 0.0);
                    float foamMask = texture(_FoamTex, foamUV).g * (1.0 - smoothstep(0.0, max(_InterSectionFoamDepth * 0.25, 0.05), depthFade));
                    foamRgb = _FoamColor.rgb * _FoamColor.a * foamMask;
                }

                vec3 indirectFresnel = envRefl * fresnel;
                vec3 color = mix(refracted, mix(refracted, indirectFresnel, clamp(_ReflectionIntensity, 0.0, 1.0)), depthFade)
                    + sunSpec + foamRgb;
                color = ApplyFog(color, vWorldPos);
                fragColor = vec4(max(color, vec3(0.0)), clamp(_Color.a, 0.0, 1.0));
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
                #ifdef HAS_NORMALS
                    float3 vertexNormal : NORMAL;
                #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float4 vClipPos : TEXCOORD3;
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
                float4 worldPos = mul(xengine_ObjectToWorld, float4(input.vertexPosition, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.vClipPos = mul(xengine_MatVP, worldPos);
                o.position = o.vClipPos;
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0;
                #else
                    o.vUV0 = float2(0.0, 0.0);
                #endif
                #ifdef HAS_NORMALS
                    o.vWorldNormal = normalize(mul(transpose((float3x3)xengine_WorldToObject), input.vertexNormal));
                #else
                    o.vWorldNormal = float3(0.0, 1.0, 0.0);
                #endif
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardLighting"
            #include "ShaderLibrary/ImageBasedLighting"

            Texture2D _BumpMap : register(t0);
            SamplerState _BumpMapSampler : register(s0);
            Texture2D _FoamTex : register(t1);
            SamplerState _FoamTexSampler : register(s1);
            Texture2D _WaveTex : register(t2);
            SamplerState _WaveTexSampler : register(s2);
            Texture2D _DepthTex : register(t3);
            SamplerState _DepthTexSampler : register(s3);
            Texture2D _Gradient : register(t12);
            SamplerState _GradientSampler : register(s12);
            Texture2D _CameraOpaqueTexture : register(t9);
            SamplerState _CameraOpaqueTextureSampler : register(s9);
            Texture2D _CameraDepthTexture : register(t10);
            SamplerState _CameraDepthTextureSampler : register(s10);

            cbuffer TKWaterProperties : register(b2)
            {
                float4 _Color;
                float4 _LOD0Color;
                float4 _FoamColor;
                float4 _Specular;
                float _Gloss;
                float _WaveRefraction;
                float _WavesTiling;
                float _LargeWavesSpeed;
                float _MediumWavesSpeed;
                float _BumpScale2;
                float _CubeBlur;
                float _ReflectionIntensity;
                float _ReflectionPow;
                float _DepthValue;
                float _DepthValueFade;
                float _FoamToggle;
                float _HasGradient;
                float _InterSectionFoamDepth;
                float _InterSectionWaveSpeed;
                float _WaterPad;
                float4 _ReflectionColor;
                float4 _RotateSceneCubeMap;
                float4 _SunDirection;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float4 vClipPos : TEXCOORD3;
            };

            float3 RotateByY(float3 dir, float4 rot)
            {
                if (rot.x < 0.5) return dir;
                return float3(dir.x * rot.z - dir.z * rot.y, dir.y, dir.x * rot.y + dir.z * rot.z);
            }

            float4 main(PSInput input) : SV_Target
            {
                float tile = max(_WavesTiling * 0.001, 0.01);
                float tUnity = _Time.y * 0.05;
                float2 uvA = input.vWorldPos.xz * tile + float2(tUnity * _LargeWavesSpeed * 0.002, tUnity * _LargeWavesSpeed * 0.0013);
                float2 uvB = input.vWorldPos.xz * tile * 1.47 + float2(-tUnity * _MediumWavesSpeed * 0.0017, tUnity * _MediumWavesSpeed * 0.0021);

                float3 nA = _BumpMap.Sample(_BumpMapSampler, uvA).rgb * 2.0 - 1.0;
                float3 nB = _BumpMap.Sample(_BumpMapSampler, uvB).rgb * 2.0 - 1.0;
                float3 rippleTS = normalize(float3((nA.xy + nB.xy) * max(_BumpScale2, 0.05) * 2.0, 1.0));
                float3 worldNormal = normalize(float3(rippleTS.x, 1.0, rippleTS.y));

                float2 screenUV = input.position.xy / max(_ScreenParams.xy, float2(1.0, 1.0));
                float rawSceneDepth = _CameraDepthTexture.Sample(_CameraDepthTextureSampler, screenUV).r;
                float eyeScene = linearizeDepthFromProjection(rawSceneDepth);
                float eyeSurface = linearizeDepthFromProjection(input.position.z);
                float realDepth = max(eyeScene - eyeSurface, 0.0);
                float depthTex = _DepthTex.Sample(_DepthTexSampler, input.vUV0).r;
                float depthFade = saturate(pow(saturate(realDepth * max(_DepthValue, 0.05) * 0.25 + (1.0 - depthTex) * 0.55), max(_DepthValueFade, 0.1)));

                float camDist = length(_WorldSpaceCameraPos - input.vWorldPos);
                float distFade = saturate(camDist * 0.02);
                float refractAmp = clamp(_WaveRefraction * 0.015, 0.0, 0.04) * depthFade * (1.0 - distFade * distFade);
                float2 refrUV = clamp(screenUV + rippleTS.xy * refractAmp, 0.001.xx, 0.999.xx);
                float3 sceneColor = _CameraOpaqueTexture.Sample(_CameraOpaqueTextureSampler, refrUV).rgb;

                float3 gradRamp = _HasGradient > 0.5
                    ? _Gradient.Sample(_GradientSampler, float2(depthFade, 0.5)).rgb
                    : lerp(_LOD0Color.rgb, _Color.rgb * _Color.a, depthFade);
                float3 refracted = _HasGradient > 0.5
                    ? min(gradRamp + _Color.rgb * _Color.a, 1.0.xxx) * sceneColor
                    : lerp(sceneColor, gradRamp, clamp(_Color.a * (0.45 + 0.55 * depthFade), 0.2, 0.96));

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.vWorldPos);
                float ndotv = saturate(dot(worldNormal, viewDir));
                float fresnel = pow(1.0 - ndotv, max(_ReflectionPow, 1.0));

                float3 reflDir = reflect(-viewDir, normalize(float3(worldNormal.x * max(_BumpScale2, 0.01), worldNormal.y, worldNormal.z * max(_BumpScale2, 0.01))));
                float3 rotRefl = RotateByY(reflDir, _RotateSceneCubeMap);
                float3 reflTint = length(_ReflectionColor.rgb) > 0.001 ? _ReflectionColor.rgb : 1.0.xxx;
                float3 envRefl = MixIndirectSpecular(gradRamp, input.vWorldPos, rotRefl, viewDir, 0.04.xxx, clamp(_CubeBlur, 0.04, 0.95))
                    * reflTint;

                float3 sunDir = length(_SunDirection.xyz) > 0.001 ? normalize(_SunDirection.xyz) : normalize(float3(0.4, 0.7, 0.5));
                float3 halfVec = normalize(sunDir + viewDir);
                float specPow = exp2(clamp(_Gloss, 0.0, 1.5) * 10.0 + 1.0);
                float3 sunSpec = _Specular.rgb * _Specular.a * pow(saturate(dot(worldNormal, halfVec)), specPow);

                float3 foamRgb = 0.0.xxx;
                if (_FoamToggle > 0.5)
                {
                    float2 foamUV = input.vWorldPos.xz * tile * 2.0 + float2(tUnity * _InterSectionWaveSpeed * 0.01, 0.0);
                    float foamMask = _FoamTex.Sample(_FoamTexSampler, foamUV).g * (1.0 - smoothstep(0.0, max(_InterSectionFoamDepth * 0.25, 0.05), depthFade));
                    foamRgb = _FoamColor.rgb * _FoamColor.a * foamMask;
                }

                float3 indirectFresnel = envRefl * fresnel;
                float3 color = lerp(refracted, lerp(refracted, indirectFresnel, saturate(_ReflectionIntensity)), depthFade)
                    + sunSpec + foamRgb;
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, 0.0.xxx), saturate(_Color.a));
            }
        }
    ENDSLANG
}
