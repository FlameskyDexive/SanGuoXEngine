Shader "Sanguo/Hero"

Variants
{
    Variant("HAS_UV")
    Variant("HAS_UV", "HAS_NORMALS")
    Variant("HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS")
    Variant("SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS")
    Variant("SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
    Variant("GPU_INSTANCING", "SKINNED", "HAS_BONEINDICES", "HAS_BONEWEIGHTS", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS")
}

Properties
{
    [HideInInspector] _Cull ("Render Face", Float) = 2.0
    [HideInInspector] _AlphaClip ("Alpha Clipping", Float) = 0.0
    _AlphaCutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
    [MainTexture] _MainTex ("Albedo", Texture2D) = "white"
    [MainColor] _MainColor ("Color", Color) = (1.0, 1.0, 1.0, 1.0)
    [Normal][NoScaleOffset] _NormalTex ("Normal Map", Texture2D) = "normal"
    [NoScaleOffset] _SurfaceTex ("Surface Map (R AO, G Roughness, B Metallic)", Texture2D) = "surface"
    [NoScaleOffset] _EmissionTex ("Emission Map", Texture2D) = "emission"
    _Metallic ("Metallic Boost", Range(0.0, 1.0)) = 0.0
    _Smoothness ("Smoothness Scale", Range(0.0, 2.0)) = 1.0
    _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0
    _DarkFaceIntensity ("Dark Face Lift", Range(0.0, 1.0)) = 0.3
    _Unity_SpecCube ("Env Cube", Cube) = "white"
    _CubeStrength ("Env Cube Blur", Range(0.0, 5.0)) = 3.0
    _HasSpecCube ("Has Env Cube", Float) = 0.0
    _RimColor ("Fresnel Rim Color", Color) = (1.0, 0.92, 0.78, 1.0)
    _RimPower ("Fresnel Rim Power", Range(0.0, 8.0)) = 3.5
    _RimLightColor ("Directional Rim Color", Color) = (0.0, 0.0, 0.0, 1.0)
    _RimWidth ("Directional Rim Intensity", Range(0.0, 8.0)) = 1.0
    _RimShadeWidth ("Directional Rim Width", Range(0.0, 1.0)) = 0.65
    _Lightinfo ("Directional Rim Direction", Vector4) = (-0.9, 0.2, -0.5, 0.0)
    _EmissionColor ("Emission Color", Color) = (0.0, 0.0, 0.0, 1.0)
    _EmissionScale ("Emission Scale", Range(0.0, 10.0)) = 1.0
    _EmissionSpeed ("Emission Pulse Speed", Range(0.0, 5.0)) = 0.0
    _HitFlashColor ("Hit Flash Color", Color) = (1.0, 0.95, 0.88, 1.0)
    _HitFlashIntensity ("Hit Flash Intensity", Range(0.0, 3.0)) = 0.0
    _FlowColor ("Musou Flow Color", Color) = (1.0, 0.78, 0.35, 1.0)
    _FlowIntensity ("Musou Flow Intensity", Range(0.0, 3.0)) = 0.0
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
    _EmissionTex_SrgbDecode ("EmissionTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Opaque", "SkinnedInstancing" = "True" }
    Cull [_Cull]
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec3 vWorldPos;
            out vec3 vWorldNormal;
            out vec3 vWorldTangent;
            out vec3 vWorldBitangent;
            out vec4 vColor;

            void main()
            {
                gl_Position = TransformClip(vertexPosition);
                vWorldPos = TransformPosition(vertexPosition);
                vUV0 = vertexTexCoord0;
                vColor = GetInstanceColor();
                vec3 n = TransformDirection(GetMorphedNormal(vertexNormal));
            #ifdef HAS_TANGENTS
                vec3 t = TransformDirection(GetMorphedTangent(vertexTangent.xyz));
                t = normalize(t - n * dot(n, t));
                vec3 b = cross(n, t) * vertexTangent.w;
            #else
                vec3 up = abs(n.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
                vec3 t = normalize(cross(up, n));
                vec3 b = cross(n, t);
            #endif
                vWorldNormal = n;
                vWorldTangent = t;
                vWorldBitangent = b;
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
            in vec3 vWorldTangent;
            in vec3 vWorldBitangent;
            in vec4 vColor;

            uniform sampler2D _MainTex;
            uniform sampler2D _NormalTex;
            uniform sampler2D _SurfaceTex;
            uniform sampler2D _EmissionTex;
            uniform samplerCube _Unity_SpecCube;

            uniform vec4 _MainColor;
            uniform float _AlphaClip;
            uniform float _AlphaCutoff;
            uniform float _Metallic;
            uniform float _Smoothness;
            uniform float _OcclusionStrength;
            uniform float _DarkFaceIntensity;
            uniform float _CubeStrength;
            uniform float _HasSpecCube;
            uniform vec4 _RimColor;
            uniform float _RimPower;
            uniform vec4 _RimLightColor;
            uniform float _RimWidth;
            uniform float _RimShadeWidth;
            uniform vec4 _Lightinfo;
            uniform vec4 _EmissionColor;
            uniform float _EmissionScale;
            uniform float _EmissionSpeed;
            uniform vec4 _HitFlashColor;
            uniform float _HitFlashIntensity;
            uniform vec4 _FlowColor;
            uniform float _FlowIntensity;
            uniform float _MainTex_SrgbDecode;
            uniform float _EmissionTex_SrgbDecode;

            uniform vec4 _GlobalLightMapColor;
            uniform vec4 _ReflectionColor;
            uniform vec4 _GlobalCharacterRimColor;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                vec3 baseRgb = _MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb;
                vec4 albedo = vec4(baseRgb, tex.a) * _MainColor * vec4(vColor.rgb, 1.0);
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;

                vec3 surf = texture(_SurfaceTex, vUV0).rgb;
                float ao = clamp(1.0 - surf.r * _OcclusionStrength, 0.0, 1.0);
                float roughness = clamp(surf.g / max(_Smoothness, 0.25), 0.04, 1.0);
                float metallic = clamp(max(surf.b, _Metallic), 0.0, 1.0);

                vec3 tsN = texture(_NormalTex, vUV0).xyz * 2.0 - 1.0;
                vec3 N = normalize(vWorldNormal);
                if (dot(tsN.xy, tsN.xy) > 1e-4)
                    N = normalize(normalize(vWorldTangent) * tsN.x + normalize(vWorldBitangent) * tsN.y + N * max(tsN.z, 0.01));
                vec3 V = normalize(_WorldSpaceCameraPos - vWorldPos);

                vec3 gi = CalculateGI(vWorldPos, N, vec2(0.0), vUV0, vec4(1.0, 1.0, 0.0, 0.0));
                vec3 lmTint = dot(_GlobalLightMapColor.rgb, vec3(1.0)) > 0.001 ? _GlobalLightMapColor.rgb : vec3(1.0);
                vec3 diffuseGI = gi * albedo.rgb * (1.0 - metallic) * lmTint * ao;

                // jws2 RayPbrShader.cginc:231 — nlNew = lerp(_DarkFaceIntensity, 1.0, nl)
                // Scaled to XEngine's 8x directional radiance convention so shadows lift cleanly without bloom blow-out.
                vec3 mainL = _DirectionalLightEnabled != 0 ? normalize(_DirectionalLightDirection) : normalize(vec3(0.45, 0.75, 0.45));
                vec3 mainRadiance = _DirectionalLightEnabled != 0 ? _DirectionalLightColor * (_DirectionalLightIntensity * 8.0) : vec3(0.0);
                float mainNl = clamp(dot(N, mainL), 0.0, 1.0);
                float darkLift = max(mix(_DarkFaceIntensity, 1.0, mainNl) - mainNl, 0.0);
                vec3 darkFaceFill = albedo.rgb * (1.0 - metallic) * min(mainRadiance * 0.045, vec3(0.55)) * darkLift * ao;
                diffuseGI += darkFaceFill;

                vec3 f0 = mix(vec3(0.04), albedo.rgb, metallic);
                vec3 reflTint = dot(_ReflectionColor.rgb, vec3(1.0)) > 0.001 ? _ReflectionColor.rgb : vec3(1.0);
                vec3 specIBL;
                if (_HasSpecCube > 0.5)
                {
                    float cubeRough = clamp(roughness * max(_CubeStrength, 0.25) * 0.38, 0.0, 1.0);
                    cubeRough = cubeRough * (1.7 - 0.7 * cubeRough);
                    float mip = clamp(cubeRough * 6.0, 0.0, 6.0);
                    vec3 R = reflect(-V, N);
                    vec3 envRaw = max(textureLod(_Unity_SpecCube, R, mip).rgb, vec3(0.0));
                    vec3 env = envRaw / (vec3(1.0) + envRaw * 0.75);
                    float ndotvIbl = clamp(dot(N, V), 0.0, 1.0);
                    vec3 fresnelIbl = f0 + (max(vec3(1.0 - roughness), f0) - f0) * pow(1.0 - ndotvIbl, 5.0);
                    specIBL = env * fresnelIbl * mix(0.04, 0.85, metallic) * reflTint * ao;
                }
                else
                {
                    specIBL = MixIndirectSpecular(gi * 0.3, vWorldPos, N, V, f0, roughness) * reflTint * ao;
                }

                vec3 direct = CalculateForwardLightingWithShadowMask(
                    vWorldPos, N, V,
                    albedo.rgb, metallic, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, 1.0, false) * 0.38;

                float ndotv = clamp(dot(N, V), 0.0, 1.0);
                float fresnel = pow(1.0 - ndotv, max(_RimPower, 0.5));
                vec3 rimDir = normalize(length(_Lightinfo.xyz) > 0.01 ? _Lightinfo.xyz : vec3(-0.9, 0.2, -0.5));
                float dirMask = smoothstep(1.0 - clamp(_RimShadeWidth, 0.05, 1.0), 1.0, max(dot(N, rimDir), 0.0));
                vec3 globalRim = dot(_GlobalCharacterRimColor.rgb, vec3(1.0)) > 0.001 ? _GlobalCharacterRimColor.rgb : _RimLightColor.rgb;
                vec3 rim = _RimColor.rgb * fresnel * 0.28 + globalRim * fresnel * dirMask * _RimWidth * 0.55;

                vec3 emiTex = texture(_EmissionTex, vUV0).rgb;
                emiTex = _EmissionTex_SrgbDecode > 0.5 ? gammaToLinearSpace(emiTex) : emiTex;
                float pulse = _EmissionSpeed > 0.01 ? (0.65 + 0.35 * sin(_Time.y * _EmissionSpeed * 3.14159)) : 1.0;
                vec3 emission = emiTex * _EmissionColor.rgb * _EmissionScale * pulse;

                float flowWave = sin(vWorldPos.y * 6.0 - _Time.y * 5.0) * 0.5 + 0.5;
                vec3 flow = _FlowColor.rgb * pow(flowWave, 3.0) * fresnel * _FlowIntensity;

                float flash = _HitFlashIntensity + max(vColor.a - 1.0, 0.0);
                vec3 hitFlash = _HitFlashColor.rgb * flash * (0.18 + 1.15 * fresnel);

                vec3 color = diffuseGI + specIBL + direct + rim + emission + flow + hitFlash;
                color = ApplyFog(color, vWorldPos);
                fragColor = vec4(max(color, vec3(0.0)), albedo.a);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer SanguoHeroProperties : register(b2)
            {
                float4 _MainColor;
                float4 _RimColor;
                float4 _RimLightColor;
                float4 _Lightinfo;
                float4 _EmissionColor;
                float4 _HitFlashColor;
                float4 _FlowColor;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float4 _GlobalCharacterRimColor;
                float _Cull;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DarkFaceIntensity;
                float _CubeStrength;
                float _HasSpecCube;
                float _RimPower;
                float _RimWidth;
                float _RimShadeWidth;
                float _EmissionScale;
                float _EmissionSpeed;
                float _HitFlashIntensity;
                float _FlowIntensity;
                float _MainTex_SrgbDecode;
                float _EmissionTex_SrgbDecode;
                float2 _Pad0;
            };

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
            #ifdef HAS_NORMALS
                float3 vertexNormal : NORMAL;
            #endif
            #ifdef HAS_TANGENTS
                float4 vertexTangent : TANGENT;
            #endif
            #ifdef HAS_UV
                float2 vertexTexCoord0 : TEXCOORD0;
            #endif
            #ifdef HAS_BONEINDICES
                uint4 vertexBoneIndices : BLENDINDICES;
            #endif
            #ifdef HAS_BONEWEIGHTS
                float4 vertexBoneWeights : BLENDWEIGHT;
            #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float3 vWorldTangent : TEXCOORD3;
                float3 vWorldBitangent : TEXCOORD4;
                float4 vColor : COLOR0;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                float3 localPos = input.vertexPosition;
            #ifdef HAS_NORMALS
                float3 localNrm = input.vertexNormal;
            #else
                float3 localNrm = float3(0.0, 1.0, 0.0);
            #endif
            #ifdef HAS_TANGENTS
                float3 localTan = input.vertexTangent.xyz;
                float tanSign = input.vertexTangent.w;
            #else
                float3 localTan = float3(1.0, 0.0, 0.0);
                float tanSign = 1.0;
            #endif

            #if defined(SKINNED) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                localPos = XSkinPosition(localPos, input.vertexBoneIndices, input.vertexBoneWeights).xyz;
                localNrm = XSkinNormal(localNrm, input.vertexBoneIndices, input.vertexBoneWeights);
                localTan = XSkinNormal(localTan, input.vertexBoneIndices, input.vertexBoneWeights);
            #endif

                float4x4 model = XENGINE_MATRIX_M;
                float4 worldPos4 = mul(model, float4(localPos, 1.0));
                float3 n = normalize(mul((float3x3)model, localNrm));
            #ifdef HAS_TANGENTS
                float3 t = normalize(mul((float3x3)model, localTan));
                t = normalize(t - n * dot(n, t));
                float3 b = cross(n, t) * tanSign;
            #else
                float3 up = abs(n.y) < 0.99 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 t = normalize(cross(up, n));
                float3 b = cross(n, t);
            #endif

                VSOutput o;
                o.position = mul(XENGINE_MATRIX_VP, worldPos4);
            #ifdef HAS_UV
                o.vUV0 = input.vertexTexCoord0;
            #else
                o.vUV0 = float2(0.0, 0.0);
            #endif
                o.vWorldPos = worldPos4.xyz;
                o.vWorldNormal = n;
                o.vWorldTangent = t;
                o.vWorldBitangent = b;
                o.vColor = GetInstanceColor();
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"
            #include "StandardLighting"
            #include "ShaderLibrary/ImageBasedLighting"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _NormalTex : register(t1);
            SamplerState _NormalTexSampler : register(s1);
            Texture2D _SurfaceTex : register(t2);
            SamplerState _SurfaceTexSampler : register(s2);
            Texture2D _EmissionTex : register(t3);
            SamplerState _EmissionTexSampler : register(s3);
            TextureCube _Unity_SpecCube : register(t12);
            SamplerState _Unity_SpecCubeSampler : register(s12);

            cbuffer SanguoHeroProperties : register(b2)
            {
                float4 _MainColor;
                float4 _RimColor;
                float4 _RimLightColor;
                float4 _Lightinfo;
                float4 _EmissionColor;
                float4 _HitFlashColor;
                float4 _FlowColor;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float4 _GlobalCharacterRimColor;
                float _Cull;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DarkFaceIntensity;
                float _CubeStrength;
                float _HasSpecCube;
                float _RimPower;
                float _RimWidth;
                float _RimShadeWidth;
                float _EmissionScale;
                float _EmissionSpeed;
                float _HitFlashIntensity;
                float _FlowIntensity;
                float _MainTex_SrgbDecode;
                float _EmissionTex_SrgbDecode;
                float2 _Pad0;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldPos : TEXCOORD1;
                float3 vWorldNormal : TEXCOORD2;
                float3 vWorldTangent : TEXCOORD3;
                float3 vWorldBitangent : TEXCOORD4;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float4 tex = _MainTex.Sample(_MainTexSampler, input.vUV0);
                float3 baseRgb = _MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb;
                float4 albedo = float4(baseRgb, tex.a) * _MainColor * float4(input.vColor.rgb, 1.0);
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff)
                    discard;

                float3 surf = _SurfaceTex.Sample(_SurfaceTexSampler, input.vUV0).rgb;
                float ao = saturate(1.0 - surf.r * _OcclusionStrength);
                float roughness = clamp(surf.g / max(_Smoothness, 0.25), 0.04, 1.0);
                float metallic = saturate(max(surf.b, _Metallic));

                float3 tsN = _NormalTex.Sample(_NormalTexSampler, input.vUV0).xyz * 2.0 - 1.0;
                float3 N = normalize(input.vWorldNormal);
                if (dot(tsN.xy, tsN.xy) > 1e-4)
                    N = normalize(normalize(input.vWorldTangent) * tsN.x + normalize(input.vWorldBitangent) * tsN.y + N * max(tsN.z, 0.01));
                float3 V = normalize(_WorldSpaceCameraPos - input.vWorldPos);

                float3 gi = StandardCalculateGI(input.vWorldPos, N, float2(0.0, 0.0), input.vUV0, float4(1.0, 1.0, 0.0, 0.0), input.position.xy);
                float3 lmTint = dot(_GlobalLightMapColor.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? _GlobalLightMapColor.rgb : float3(1.0, 1.0, 1.0);
                float3 diffuseGI = gi * albedo.rgb * (1.0 - metallic) * lmTint * ao;

                // jws2 RayPbrShader.cginc:231 — nlNew = lerp(_DarkFaceIntensity, 1.0, nl)
                // Scaled to XEngine's 8x directional radiance convention so shadows lift cleanly without bloom blow-out.
                float3 mainL = _StandardLightFlags.x != 0 ? normalize(_StandardDirectionalDirectionIntensity.xyz) : normalize(float3(0.45, 0.75, 0.45));
                float3 mainRadiance = _StandardLightFlags.x != 0 ? _StandardDirectionalColor.rgb * (_StandardDirectionalDirectionIntensity.w * 8.0) : float3(0.0, 0.0, 0.0);
                float mainNl = saturate(dot(N, mainL));
                float darkLift = max(lerp(_DarkFaceIntensity, 1.0, mainNl) - mainNl, 0.0);
                float3 darkFaceFill = albedo.rgb * (1.0 - metallic) * min(mainRadiance * 0.045, float3(0.55, 0.55, 0.55)) * darkLift * ao;
                diffuseGI += darkFaceFill;

                float3 f0 = lerp(float3(0.04, 0.04, 0.04), albedo.rgb, metallic);
                float3 reflTint = dot(_ReflectionColor.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? _ReflectionColor.rgb : float3(1.0, 1.0, 1.0);
                float3 specIBL;
                if (_HasSpecCube > 0.5)
                {
                    float cubeRough = saturate(roughness * max(_CubeStrength, 0.25) * 0.38);
                    cubeRough = cubeRough * (1.7 - 0.7 * cubeRough);
                    float mip = clamp(cubeRough * 6.0, 0.0, 6.0);
                    float3 R = reflect(-V, N);
                    float3 envRaw = max(_Unity_SpecCube.SampleLevel(_Unity_SpecCubeSampler, R, mip).rgb, float3(0.0, 0.0, 0.0));
                    float3 env = envRaw / (float3(1.0, 1.0, 1.0) + envRaw * 0.75);
                    float ndotvIbl = saturate(dot(N, V));
                    float3 fresnelIbl = f0 + (max(float3(1.0 - roughness, 1.0 - roughness, 1.0 - roughness), f0) - f0) * pow(1.0 - ndotvIbl, 5.0);
                    specIBL = env * fresnelIbl * lerp(0.04, 0.85, metallic) * reflTint * ao;
                }
                else
                {
                    specIBL = MixIndirectSpecular(gi * 0.3, input.vWorldPos, N, V, f0, roughness) * reflTint * ao;
                }

                float3 direct = StandardCalculateLightingWithShadowMask(
                    input.vWorldPos, N, V, input.position.xy,
                    albedo.rgb, metallic, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, 1.0) * 0.38;

                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, max(_RimPower, 0.5));
                float3 rimDir = normalize(length(_Lightinfo.xyz) > 0.01 ? _Lightinfo.xyz : float3(-0.9, 0.2, -0.5));
                float dirMask = smoothstep(1.0 - clamp(_RimShadeWidth, 0.05, 1.0), 1.0, max(dot(N, rimDir), 0.0));
                float3 globalRim = dot(_GlobalCharacterRimColor.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? _GlobalCharacterRimColor.rgb : _RimLightColor.rgb;
                float3 rim = _RimColor.rgb * fresnel * 0.28 + globalRim * fresnel * dirMask * _RimWidth * 0.55;

                float3 emiTex = _EmissionTex.Sample(_EmissionTexSampler, input.vUV0).rgb;
                emiTex = _EmissionTex_SrgbDecode > 0.5 ? gammaToLinearSpace(emiTex) : emiTex;
                float pulse = _EmissionSpeed > 0.01 ? (0.65 + 0.35 * sin(_Time.y * _EmissionSpeed * 3.14159)) : 1.0;
                float3 emission = emiTex * _EmissionColor.rgb * _EmissionScale * pulse;

                float flowWave = sin(input.vWorldPos.y * 6.0 - _Time.y * 5.0) * 0.5 + 0.5;
                float3 flow = _FlowColor.rgb * pow(flowWave, 3.0) * fresnel * _FlowIntensity;

                float flash = _HitFlashIntensity + max(input.vColor.a - 1.0, 0.0);
                float3 hitFlash = _HitFlashColor.rgb * flash * (0.18 + 1.15 * fresnel);

                float3 color = diffuseGI + specIBL + direct + rim + emission + flow + hitFlash;
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, float3(0.0, 0.0, 0.0)), albedo.a);
            }
        }
    ENDSLANG
}

Pass "ShadowCaster"
{
    Tags { "LightMode" = "ShadowCaster", "SkinnedInstancing" = "True" }
    Cull [_Cull]
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;

            void main()
            {
                vUV0 = vertexTexCoord0;
                gl_Position = ApplyShadowPancakeClamp(TransformClip(vertexPosition));
            }
        }

        Fragment
        {
            #include "XEngineCG"

            in vec2 vUV0;
            uniform sampler2D _MainTex;
            uniform float _AlphaClip;
            uniform float _AlphaCutoff;

            void main()
            {
                if (_AlphaClip > 0.5 && texture(_MainTex, vUV0).a < _AlphaCutoff)
                    discard;
                gl_FragDepth = gl_FragCoord.z;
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
            #ifdef HAS_BONEINDICES
                uint4 vertexBoneIndices : BLENDINDICES;
            #endif
            #ifdef HAS_BONEWEIGHTS
                float4 vertexBoneWeights : BLENDWEIGHT;
            #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                float3 localPos = input.vertexPosition;
            #if defined(SKINNED) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                localPos = XSkinPosition(localPos, input.vertexBoneIndices, input.vertexBoneWeights).xyz;
            #endif
                VSOutput o;
                o.position = ApplyShadowPancakeClamp(mul(XENGINE_MATRIX_VP, mul(XENGINE_MATRIX_M, float4(localPos, 1.0))));
            #ifdef HAS_UV
                o.vUV0 = input.vertexTexCoord0;
            #else
                o.vUV0 = float2(0.0, 0.0);
            #endif
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer SanguoHeroShadowProperties : register(b2)
            {
                float _AlphaClip;
                float _AlphaCutoff;
                float2 _ShadowPad0;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
            };

            void main(PSInput input)
            {
                if (_AlphaClip > 0.5 && _MainTex.Sample(_MainTexSampler, input.vUV0).a < _AlphaCutoff)
                    discard;
            }
        }
    ENDSLANG
}
