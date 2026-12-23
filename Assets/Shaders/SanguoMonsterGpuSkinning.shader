Shader "Sanguo/MonsterGpuSkinning"

Variants
{
    Variant("GPU_INSTANCING")
    Variant("HAS_UV", "HAS_NORMALS")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_NORMALS", "HAS_BONEINDICES", "HAS_BONEWEIGHTS")
    Variant("GPU_INSTANCING", "HAS_UV", "HAS_NORMALS", "HAS_TANGENTS", "HAS_BONEINDICES", "HAS_BONEWEIGHTS")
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
    _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
    _Smoothness ("Smoothness", Range(0.0, 2.0)) = 1.0
    _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0
    _DarkFaceIntensity ("Dark Face Lift", Range(0.0, 1.0)) = 0.3
    _RimColor ("Rim Color", Color) = (0.95, 0.78, 0.45, 1.0)
    _RimPower ("Rim Power", Range(0.0, 8.0)) = 3.5
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Opaque" }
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

            uniform sampler2D _BoneTex;
            uniform sampler2D _ClipTex;

            void EvalClipFrame(int clip, float phase, float speed, out int r0, out int r1, out float blend)
            {
                vec4 clipInfo = texelFetch(_ClipTex, ivec2(0, clip), 0);
                int start = int(clipInfo.x + 0.5);
                int count = max(int(clipInfo.y + 0.5), 1);
                float len = max(clipInfo.z, 0.0001);
                float f = fract((speed > 0.0 ? (_Time.y / len * speed) : 0.0) + phase) * float(count);
                int i0 = int(f);
                blend = f - float(i0);
                int i1 = i0 + 1; if (i1 >= count) i1 = 0;
                r0 = start + i0;
                r1 = start + i1;
            }

            void SkinOneClip(vec3 pos, vec3 nrm, vec3 tan, uvec4 boneIds, vec4 boneWgts, int row0, int row1, float blend, out vec3 outPos, out vec3 outNrm, out vec3 outTan)
            {
                if (boneWgts.x + boneWgts.y + boneWgts.z + boneWgts.w < 0.01)
                {
                    outPos = pos; outNrm = nrm; outTan = tan; return;
                }
                vec3 accP = vec3(0.0); vec3 accN = vec3(0.0); vec3 accT = vec3(0.0);
                vec4 p4 = vec4(pos, 1.0);
                for (int i = 0; i < 4; i++)
                {
                    int bOne = int(boneIds[i]);
                    float w = boneWgts[i];
                    if (bOne > 0 && w > 0.0)
                    {
                        int col = (bOne - 1) * 3;
                        vec4 m0 = mix(texelFetch(_BoneTex, ivec2(col + 0, row0), 0), texelFetch(_BoneTex, ivec2(col + 0, row1), 0), blend);
                        vec4 m1 = mix(texelFetch(_BoneTex, ivec2(col + 1, row0), 0), texelFetch(_BoneTex, ivec2(col + 1, row1), 0), blend);
                        vec4 m2 = mix(texelFetch(_BoneTex, ivec2(col + 2, row0), 0), texelFetch(_BoneTex, ivec2(col + 2, row1), 0), blend);
                        accP += vec3(dot(m0, p4), dot(m1, p4), dot(m2, p4)) * w;
                        accN += vec3(dot(m0.xyz, nrm), dot(m1.xyz, nrm), dot(m2.xyz, nrm)) * w;
                        accT += vec3(dot(m0.xyz, tan), dot(m1.xyz, tan), dot(m2.xyz, tan)) * w;
                    }
                }
                outPos = accP;
                outNrm = dot(accN, accN) > 1e-6 ? normalize(accN) : nrm;
                outTan = dot(accT, accT) > 1e-6 ? normalize(accT) : tan;
            }

            void main()
            {
                vec3 animPos = vertexPosition;
                vec3 animNrm = vertexNormal;
            #ifdef HAS_TANGENTS
                vec3 animTan = vertexTangent.xyz;
            #else
                vec3 animTan = vec3(1.0, 0.0, 0.0);
            #endif

            #if defined(GPU_INSTANCING) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                int clip = int(instanceCustomData.x + 0.5);
                float phase = instanceCustomData.y;
                float speed = max(instanceCustomData.z, 0.0);
                int r0, r1; float frameBlend;
                EvalClipFrame(clip, phase, speed, r0, r1, frameBlend);
                SkinOneClip(animPos, animNrm, animTan, vertexBoneIndices, vertexBoneWeights, r0, r1, frameBlend, animPos, animNrm, animTan);
                if (instanceCustomData.w > 0.5)
                {
                    int prevClip = int(floor(instanceCustomData.w)) - 1;
                    float crossW = fract(instanceCustomData.w);
                    int pr0, pr1; float pBlend;
                    EvalClipFrame(prevClip, phase, speed, pr0, pr1, pBlend);
                    vec3 prevP, prevN, prevT;
                    SkinOneClip(vertexPosition, vertexNormal, animTan, vertexBoneIndices, vertexBoneWeights, pr0, pr1, pBlend, prevP, prevN, prevT);
                    animPos = mix(animPos, prevP, crossW);
                    vec3 nm = mix(animNrm, prevN, crossW);
                    animNrm = dot(nm, nm) > 1e-6 ? normalize(nm) : animNrm;
                }
            #endif

                mat4 model = GetModelMatrix();
                vec4 worldPos4 = model * vec4(animPos, 1.0);
                vec3 n = normalize(mat3(model) * animNrm);
            #ifdef HAS_TANGENTS
                vec3 t = normalize(mat3(model) * animTan);
                t = normalize(t - n * dot(n, t));
                vec3 b = cross(n, t) * vertexTangent.w;
            #else
                vec3 up = abs(n.y) < 0.99 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
                vec3 t = normalize(cross(up, n));
                vec3 b = cross(n, t);
            #endif
                vUV0 = vertexTexCoord0;
                vWorldPos = worldPos4.xyz;
                vWorldNormal = n;
                vWorldTangent = t;
                vWorldBitangent = b;
                vColor = GetInstanceColor();
                gl_Position = xengine_MatVP * worldPos4;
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
            uniform vec4 _MainColor;
            uniform float _AlphaClip;
            uniform float _AlphaCutoff;
            uniform float _Metallic;
            uniform float _Smoothness;
            uniform float _OcclusionStrength;
            uniform float _DarkFaceIntensity;
            uniform vec4 _RimColor;
            uniform float _RimPower;
            uniform float _MainTex_SrgbDecode;
            uniform vec4 _GlobalLightMapColor;
            uniform vec4 _ReflectionColor;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                vec3 baseRgb = _MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb;
                vec4 albedo = vec4(baseRgb, tex.a) * _MainColor * vec4(vColor.rgb, 1.0);
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff) discard;

                vec3 surf = texture(_SurfaceTex, vUV0).rgb;
                float ao = clamp(1.0 - surf.r * _OcclusionStrength, 0.0, 1.0);
                float rawRough = surf.g > 0.01 ? surf.g : 0.82;
                float roughness = clamp(rawRough / max(_Smoothness, 0.25), 0.04, 1.0);
                float metallic = clamp(max(surf.b, _Metallic), 0.0, 1.0);

                vec3 tsN = texture(_NormalTex, vUV0).xyz * 2.0 - 1.0;
                vec3 N = normalize(vWorldNormal);
                if (dot(tsN.xy, tsN.xy) > 1e-4)
                    N = normalize(normalize(vWorldTangent) * tsN.x + normalize(vWorldBitangent) * tsN.y + N * max(tsN.z, 0.01));
                vec3 V = normalize(_WorldSpaceCameraPos - vWorldPos);

                vec3 gi = CalculateGI(vWorldPos, N, vec2(0.0), vUV0, vec4(1.0, 1.0, 0.0, 0.0));
                vec3 lmTint = dot(_GlobalLightMapColor.rgb, vec3(1.0)) > 0.001 ? _GlobalLightMapColor.rgb : vec3(1.0);
                vec3 mainL = _DirectionalLightEnabled != 0 ? normalize(_DirectionalLightDirection) : normalize(vec3(0.45, 0.75, 0.45));
                vec3 mainRadiance = _DirectionalLightEnabled != 0 ? _DirectionalLightColor * (_DirectionalLightIntensity * 8.0) : vec3(0.0);
                float mainNl = clamp(dot(N, mainL), 0.0, 1.0);
                float darkLift = max(mix(_DarkFaceIntensity, 1.0, mainNl) - mainNl, 0.0);
                vec3 diffuseGI = gi * albedo.rgb * (1.0 - metallic) * lmTint * ao
                               + albedo.rgb * (1.0 - metallic) * min(mainRadiance * 0.045, vec3(0.55)) * darkLift * ao;
                vec3 f0 = mix(vec3(0.04), albedo.rgb, metallic);
                vec3 reflTint = dot(_ReflectionColor.rgb, vec3(1.0)) > 0.001 ? _ReflectionColor.rgb : vec3(1.0);
                vec3 specIBL = MixIndirectSpecular(gi * 0.25, vWorldPos, N, V, f0, roughness) * reflTint * ao;
                vec3 direct = CalculateForwardLightingWithShadowMask(
                    vWorldPos, N, V,
                    albedo.rgb, metallic, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, 1.0, false) * 0.45;

                float fresnel = pow(1.0 - clamp(dot(N, V), 0.0, 1.0), max(_RimPower, 0.5));
                vec3 rim = _RimColor.rgb * fresnel * 0.22;
                vec3 hitFlash = vec3(1.0, 0.92, 0.85) * max(vColor.a - 1.0, 0.0);

                vec3 color = diffuseGI + specIBL + direct + rim + hitFlash;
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

            Texture2D _BoneTex : register(t9);
            Texture2D _ClipTex : register(t3);

            cbuffer SanguoMonsterGpuProperties : register(b2)
            {
                float4 _MainColor;
                float4 _RimColor;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float _Cull;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DarkFaceIntensity;
                float _RimPower;
                float _MainTex_SrgbDecode;
                float3 _Pad0;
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

            void EvalClipFrame(int clip, float phase, float speed, out int r0, out int r1, out float blend)
            {
                float4 clipInfo = _ClipTex.Load(int3(0, clip, 0));
                int start = (int)(clipInfo.x + 0.5);
                int count = max((int)(clipInfo.y + 0.5), 1);
                float len = max(clipInfo.z, 0.0001);
                float f = frac((speed > 0.0 ? (_Time.y / len * speed) : 0.0) + phase) * (float)count;
                int i0 = (int)f;
                blend = f - (float)i0;
                int i1 = i0 + 1; if (i1 >= count) i1 = 0;
                r0 = start + i0;
                r1 = start + i1;
            }

            void SkinOneClip(float3 pos, float3 nrm, float3 tan, uint4 boneIds, float4 boneWgts, int row0, int row1, float blend, out float3 outPos, out float3 outNrm, out float3 outTan)
            {
                if (boneWgts.x + boneWgts.y + boneWgts.z + boneWgts.w < 0.01)
                {
                    outPos = pos; outNrm = nrm; outTan = tan; return;
                }
                float3 accP = float3(0.0, 0.0, 0.0);
                float3 accN = float3(0.0, 0.0, 0.0);
                float3 accT = float3(0.0, 0.0, 0.0);
                float4 p4 = float4(pos, 1.0);
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    int bOne = (int)boneIds[i];
                    float w = boneWgts[i];
                    if (bOne > 0 && w > 0.0)
                    {
                        int col = (bOne - 1) * 3;
                        float4 m0 = lerp(_BoneTex.Load(int3(col + 0, row0, 0)), _BoneTex.Load(int3(col + 0, row1, 0)), blend);
                        float4 m1 = lerp(_BoneTex.Load(int3(col + 1, row0, 0)), _BoneTex.Load(int3(col + 1, row1, 0)), blend);
                        float4 m2 = lerp(_BoneTex.Load(int3(col + 2, row0, 0)), _BoneTex.Load(int3(col + 2, row1, 0)), blend);
                        accP += float3(dot(m0, p4), dot(m1, p4), dot(m2, p4)) * w;
                        accN += float3(dot(m0.xyz, nrm), dot(m1.xyz, nrm), dot(m2.xyz, nrm)) * w;
                        accT += float3(dot(m0.xyz, tan), dot(m1.xyz, tan), dot(m2.xyz, tan)) * w;
                    }
                }
                outPos = accP;
                outNrm = dot(accN, accN) > 1e-6 ? normalize(accN) : nrm;
                outTan = dot(accT, accT) > 1e-6 ? normalize(accT) : tan;
            }

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                float3 basePos = input.vertexPosition;
            #ifdef HAS_NORMALS
                float3 baseNrm = input.vertexNormal;
            #else
                float3 baseNrm = float3(0.0, 1.0, 0.0);
            #endif
            #ifdef HAS_TANGENTS
                float3 baseTan = input.vertexTangent.xyz;
                float tanSign = input.vertexTangent.w;
            #else
                float3 baseTan = float3(1.0, 0.0, 0.0);
                float tanSign = 1.0;
            #endif
                float3 animPos = basePos;
                float3 animNrm = baseNrm;
                float3 animTan = baseTan;

            #if defined(GPU_INSTANCING) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                int clip = (int)(xengine_InstanceCustomData.x + 0.5);
                float phase = xengine_InstanceCustomData.y;
                float speed = max(xengine_InstanceCustomData.z, 0.0);
                int r0, r1; float frameBlend;
                EvalClipFrame(clip, phase, speed, r0, r1, frameBlend);
                SkinOneClip(basePos, baseNrm, baseTan, input.vertexBoneIndices, input.vertexBoneWeights, r0, r1, frameBlend, animPos, animNrm, animTan);
                if (xengine_InstanceCustomData.w > 0.5)
                {
                    int prevClip = (int)floor(xengine_InstanceCustomData.w) - 1;
                    float crossW = frac(xengine_InstanceCustomData.w);
                    int pr0, pr1; float pBlend;
                    EvalClipFrame(prevClip, phase, speed, pr0, pr1, pBlend);
                    float3 prevP, prevN, prevT;
                    SkinOneClip(basePos, baseNrm, baseTan, input.vertexBoneIndices, input.vertexBoneWeights, pr0, pr1, pBlend, prevP, prevN, prevT);
                    animPos = lerp(animPos, prevP, crossW);
                    float3 nm = lerp(animNrm, prevN, crossW);
                    animNrm = dot(nm, nm) > 1e-6 ? normalize(nm) : animNrm;
                }
            #endif

                float4x4 model = XENGINE_MATRIX_M;
                float4 worldPos4 = mul(model, float4(animPos, 1.0));
                float3 n = normalize(mul((float3x3)model, animNrm));
            #ifdef HAS_TANGENTS
                float3 t = normalize(mul((float3x3)model, animTan));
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

            cbuffer SanguoMonsterGpuProperties : register(b2)
            {
                float4 _MainColor;
                float4 _RimColor;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float _Cull;
                float _AlphaClip;
                float _AlphaCutoff;
                float _Metallic;
                float _Smoothness;
                float _OcclusionStrength;
                float _DarkFaceIntensity;
                float _RimPower;
                float _MainTex_SrgbDecode;
                float3 _Pad0;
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
                if (_AlphaClip > 0.5 && albedo.a < _AlphaCutoff) discard;

                float3 surf = _SurfaceTex.Sample(_SurfaceTexSampler, input.vUV0).rgb;
                float ao = saturate(1.0 - surf.r * _OcclusionStrength);
                float rawRough = surf.g > 0.01 ? surf.g : 0.82;
                float roughness = clamp(rawRough / max(_Smoothness, 0.25), 0.04, 1.0);
                float metallic = saturate(max(surf.b, _Metallic));

                float3 tsN = _NormalTex.Sample(_NormalTexSampler, input.vUV0).xyz * 2.0 - 1.0;
                float3 N = normalize(input.vWorldNormal);
                if (dot(tsN.xy, tsN.xy) > 1e-4)
                    N = normalize(normalize(input.vWorldTangent) * tsN.x + normalize(input.vWorldBitangent) * tsN.y + N * max(tsN.z, 0.01));
                float3 V = normalize(_WorldSpaceCameraPos - input.vWorldPos);

                float3 gi = StandardCalculateGI(input.vWorldPos, N, float2(0.0, 0.0), input.vUV0, float4(1.0, 1.0, 0.0, 0.0), input.position.xy);
                float3 lmTint = dot(_GlobalLightMapColor.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? _GlobalLightMapColor.rgb : float3(1.0, 1.0, 1.0);
                float3 mainL = _StandardLightFlags.x != 0 ? normalize(_StandardDirectionalDirectionIntensity.xyz) : normalize(float3(0.45, 0.75, 0.45));
                float3 mainRadiance = _StandardLightFlags.x != 0 ? _StandardDirectionalColor.rgb * (_StandardDirectionalDirectionIntensity.w * 8.0) : float3(0.0, 0.0, 0.0);
                float mainNl = saturate(dot(N, mainL));
                float darkLift = max(lerp(_DarkFaceIntensity, 1.0, mainNl) - mainNl, 0.0);
                float3 diffuseGI = gi * albedo.rgb * (1.0 - metallic) * lmTint * ao
                                 + albedo.rgb * (1.0 - metallic) * min(mainRadiance * 0.045, float3(0.55, 0.55, 0.55)) * darkLift * ao;
                float3 f0 = lerp(float3(0.04, 0.04, 0.04), albedo.rgb, metallic);
                float3 reflTint = dot(_ReflectionColor.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? _ReflectionColor.rgb : float3(1.0, 1.0, 1.0);
                float3 specIBL = MixIndirectSpecular(gi * 0.25, input.vWorldPos, N, V, f0, roughness) * reflTint * ao;
                float3 direct = StandardCalculateLightingWithShadowMask(
                    input.vWorldPos, N, V, input.position.xy,
                    albedo.rgb, metallic, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, 1.0) * 0.45;

                float fresnel = pow(1.0 - saturate(dot(N, V)), max(_RimPower, 0.5));
                float3 rim = _RimColor.rgb * fresnel * 0.22;
                float3 hitFlash = float3(1.0, 0.92, 0.85) * max(input.vColor.a - 1.0, 0.0);

                float3 color = diffuseGI + specIBL + direct + rim + hitFlash;
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, float3(0.0, 0.0, 0.0)), albedo.a);
            }
        }
    ENDSLANG
}

Pass "ShadowCaster"
{
    Tags { "LightMode" = "ShadowCaster" }
    Cull [_Cull]
    ZWrite On
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            uniform sampler2D _BoneTex;
            uniform sampler2D _ClipTex;

            void main()
            {
                vec3 animPos = vertexPosition;
            #if defined(GPU_INSTANCING) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                int clip = int(instanceCustomData.x + 0.5);
                float phase = instanceCustomData.y;
                float speed = max(instanceCustomData.z, 0.0);
                vec4 clipInfo = texelFetch(_ClipTex, ivec2(0, clip), 0);
                int start = int(clipInfo.x + 0.5);
                int count = max(int(clipInfo.y + 0.5), 1);
                float len = max(clipInfo.z, 0.0001);
                float f = fract((speed > 0.0 ? (_Time.y / len * speed) : 0.0) + phase) * float(count);
                int i0 = int(f); float blend = f - float(i0);
                int i1 = i0 + 1; if (i1 >= count) i1 = 0;
                int row0 = start + i0; int row1 = start + i1;
                if (vertexBoneWeights.x + vertexBoneWeights.y + vertexBoneWeights.z + vertexBoneWeights.w >= 0.01)
                {
                    vec3 acc = vec3(0.0);
                    vec4 p4 = vec4(vertexPosition, 1.0);
                    for (int i = 0; i < 4; i++)
                    {
                        int bOne = int(vertexBoneIndices[i]);
                        float w = vertexBoneWeights[i];
                        if (bOne > 0 && w > 0.0)
                        {
                            int col = (bOne - 1) * 3;
                            vec4 m0 = mix(texelFetch(_BoneTex, ivec2(col + 0, row0), 0), texelFetch(_BoneTex, ivec2(col + 0, row1), 0), blend);
                            vec4 m1 = mix(texelFetch(_BoneTex, ivec2(col + 1, row0), 0), texelFetch(_BoneTex, ivec2(col + 1, row1), 0), blend);
                            vec4 m2 = mix(texelFetch(_BoneTex, ivec2(col + 2, row0), 0), texelFetch(_BoneTex, ivec2(col + 2, row1), 0), blend);
                            acc += vec3(dot(m0, p4), dot(m1, p4), dot(m2, p4)) * w;
                        }
                    }
                    animPos = acc;
                }
            #endif
                gl_Position = ApplyShadowPancakeClamp(GetMVPMatrix() * vec4(animPos, 1.0));
            }
        }

        Fragment
        {
            #include "XEngineCG"

            void main()
            {
                gl_FragDepth = gl_FragCoord.z;
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            Texture2D _BoneTex : register(t9);
            Texture2D _ClipTex : register(t3);

            struct VSInput
            {
                XENGINE_INSTANCE_ATTRIBUTES
                float3 vertexPosition : POSITION;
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
            };

            VSOutput main(VSInput input)
            {
                XENGINE_SETUP_INSTANCE(input);
                float3 animPos = input.vertexPosition;
            #if defined(GPU_INSTANCING) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                int clip = (int)(xengine_InstanceCustomData.x + 0.5);
                float phase = xengine_InstanceCustomData.y;
                float speed = max(xengine_InstanceCustomData.z, 0.0);
                float4 clipInfo = _ClipTex.Load(int3(0, clip, 0));
                int start = (int)(clipInfo.x + 0.5);
                int count = max((int)(clipInfo.y + 0.5), 1);
                float len = max(clipInfo.z, 0.0001);
                float f = frac((speed > 0.0 ? (_Time.y / len * speed) : 0.0) + phase) * (float)count;
                int i0 = (int)f; float blend = f - (float)i0;
                int i1 = i0 + 1; if (i1 >= count) i1 = 0;
                int row0 = start + i0; int row1 = start + i1;
                if (input.vertexBoneWeights.x + input.vertexBoneWeights.y + input.vertexBoneWeights.z + input.vertexBoneWeights.w >= 0.01)
                {
                    float3 acc = float3(0.0, 0.0, 0.0);
                    float4 p4 = float4(input.vertexPosition, 1.0);
                    [unroll]
                    for (int i = 0; i < 4; i++)
                    {
                        int bOne = (int)input.vertexBoneIndices[i];
                        float w = input.vertexBoneWeights[i];
                        if (bOne > 0 && w > 0.0)
                        {
                            int col = (bOne - 1) * 3;
                            float4 m0 = lerp(_BoneTex.Load(int3(col + 0, row0, 0)), _BoneTex.Load(int3(col + 0, row1, 0)), blend);
                            float4 m1 = lerp(_BoneTex.Load(int3(col + 1, row0, 0)), _BoneTex.Load(int3(col + 1, row1, 0)), blend);
                            float4 m2 = lerp(_BoneTex.Load(int3(col + 2, row0, 0)), _BoneTex.Load(int3(col + 2, row1, 0)), blend);
                            acc += float3(dot(m0, p4), dot(m1, p4), dot(m2, p4)) * w;
                        }
                    }
                    animPos = acc;
                }
            #endif
                VSOutput o;
                o.position = ApplyShadowPancakeClamp(mul(XENGINE_MATRIX_VP, mul(XENGINE_MATRIX_M, float4(animPos, 1.0))));
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            struct PSInput
            {
                float4 position : SV_Position;
            };

            void main(PSInput input)
            {
            }
        }
    ENDSLANG
}
