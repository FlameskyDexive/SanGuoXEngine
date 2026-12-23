Shader "Sanguo/Skin"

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
    [MainTexture] _MainTex ("Albedo", Texture2D) = "white"
    [MainColor] _MainColor ("Color", Color) = (1.0, 1.0, 1.0, 1.0)
    [Normal][NoScaleOffset] _NormalTex ("Normal Map", Texture2D) = "normal"
    [NoScaleOffset] _SurfaceTex ("Surface Map (R AO, G Roughness, B Specular)", Texture2D) = "surface"
    [NoScaleOffset] _SSSLUT ("Pre-Integrated SSS LUT", Texture2D) = "white"
    _SkinLightScale ("Skin Light Scale", Range(0.0, 2.0)) = 1.0
    _SkinNl ("Skin Shadow Wrap", Range(0.0, 1.0)) = 0.25
    _BackColor ("Shadow Subsurface Tint", Color) = (0.38, 0.14, 0.08, 1.0)
    _RimColor ("Fresnel Rim Color", Color) = (1.0, 0.88, 0.78, 1.0)
    _RimPower ("Fresnel Rim Power", Range(0.0, 8.0)) = 4.0
    _HitFlashColor ("Hit Flash Color", Color) = (1.0, 0.95, 0.88, 1.0)
    _HitFlashIntensity ("Hit Flash Intensity", Range(0.0, 3.0)) = 0.0
    _MainTex_SrgbDecode ("MainTex sRGB Decode", Float) = 1.0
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
            uniform sampler2D _SSSLUT;

            uniform vec4 _MainColor;
            uniform float _SkinLightScale;
            uniform float _SkinNl;
            uniform vec4 _BackColor;
            uniform vec4 _RimColor;
            uniform float _RimPower;
            uniform vec4 _HitFlashColor;
            uniform float _HitFlashIntensity;
            uniform float _MainTex_SrgbDecode;

            uniform vec4 _GlobalLightMapColor;
            uniform vec4 _ReflectionColor;
            uniform vec4 _SunDirection;

            void main()
            {
                vec4 tex = texture(_MainTex, vUV0);
                vec3 baseRgb = _MainTex_SrgbDecode > 0.5 ? gammaToLinearSpace(tex.rgb) : tex.rgb;
                vec3 albedo = baseRgb * _MainColor.rgb * vColor.rgb;

                vec3 surf = texture(_SurfaceTex, vUV0).rgb;
                float ao = clamp(1.0 - surf.r, 0.25, 1.0);
                float roughness = clamp(max(surf.g, 0.35), 0.18, 0.92);

                vec3 tsN = texture(_NormalTex, vUV0).xyz * 2.0 - 1.0;
                vec3 N = normalize(vWorldNormal);
                if (dot(tsN.xy, tsN.xy) > 1e-4)
                    N = normalize(normalize(vWorldTangent) * tsN.x + normalize(vWorldBitangent) * tsN.y + N * max(tsN.z, 0.01));
                vec3 V = normalize(_WorldSpaceCameraPos - vWorldPos);

                // jws2 RayPbrShader.cginc:222,229 — sample _SSSLUT at v=1.0, nlNew = lerp(_BackColor, 1, lut)
                vec3 sunDir = _DirectionalLightEnabled != 0
                    ? normalize(_DirectionalLightDirection)
                    : normalize(length(_SunDirection.xyz) > 0.01 ? _SunDirection.xyz : vec3(0.45, 0.75, 0.45));
                vec3 mainRadiance = _DirectionalLightEnabled != 0
                    ? _DirectionalLightColor * (_DirectionalLightIntensity * 8.0)
                    : vec3(2.2);
                float ndotl = dot(N, sunDir) + _SkinNl;
                float nl = clamp(ndotl, 0.0, 1.0);
                float wrapU = clamp(ndotl * 0.5 + 0.5, 0.01, 0.99);
                vec3 lutSample = texture(_SSSLUT, vec2(wrapU, 0.99)).rgb;
                vec3 backLin = gammaToLinearSpace(_BackColor.rgb);
                vec3 nlNew = mix(backLin, vec3(1.0), lutSample);
                vec3 sssWrap = max(nlNew - vec3(nl), vec3(0.0)) * albedo * min(mainRadiance * 0.045, vec3(0.45)) * _SkinLightScale * ao;

                vec3 gi = CalculateGI(vWorldPos, N, vec2(0.0), vUV0, vec4(1.0, 1.0, 0.0, 0.0));
                vec3 lmTint = dot(_GlobalLightMapColor.rgb, vec3(1.0)) > 0.001 ? _GlobalLightMapColor.rgb : vec3(1.0);
                vec3 diffuseGI = gi * albedo * lmTint * ao;

                vec3 f0 = vec3(0.028);
                vec3 reflTint = dot(_ReflectionColor.rgb, vec3(1.0)) > 0.001 ? _ReflectionColor.rgb : vec3(1.0);
                vec3 specIBL = MixIndirectSpecular(gi * 0.2, vWorldPos, N, V, f0, roughness) * reflTint * ao;

                vec3 direct = CalculateForwardLightingWithShadowMask(
                    vWorldPos, N, V,
                    albedo, 0.0, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, 1.0, false) * (_SkinLightScale * 0.38);

                float fresnel = pow(1.0 - clamp(dot(N, V), 0.0, 1.0), max(_RimPower, 0.5));
                vec3 rim = _RimColor.rgb * fresnel * 0.14;
                vec3 hitFlash = _HitFlashColor.rgb * (_HitFlashIntensity + max(vColor.a - 1.0, 0.0));

                vec3 color = diffuseGI + specIBL + direct + sssWrap + rim + hitFlash;
                color = ApplyFog(color, vWorldPos);
                fragColor = vec4(max(color, vec3(0.0)), tex.a * _MainColor.a);
            }
        }
    ENDGLSL

    SLANGPROGRAM
        Vertex
        {
            #define XENGINE_STANDARD_INSTANCE_VERTEX
            #include "XEngineCG"

            cbuffer SanguoSkinProperties : register(b2)
            {
                float4 _MainColor;
                float4 _BackColor;
                float4 _RimColor;
                float4 _HitFlashColor;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float4 _SunDirection;
                float _Cull;
                float _SkinLightScale;
                float _SkinNl;
                float _RimPower;
                float _HitFlashIntensity;
                float _MainTex_SrgbDecode;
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
            Texture2D _SSSLUT : register(t3);
            SamplerState _SSSLUTSampler : register(s3);

            cbuffer SanguoSkinProperties : register(b2)
            {
                float4 _MainColor;
                float4 _BackColor;
                float4 _RimColor;
                float4 _HitFlashColor;
                float4 _GlobalLightMapColor;
                float4 _ReflectionColor;
                float4 _SunDirection;
                float _Cull;
                float _SkinLightScale;
                float _SkinNl;
                float _RimPower;
                float _HitFlashIntensity;
                float _MainTex_SrgbDecode;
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
                float3 albedo = baseRgb * _MainColor.rgb * input.vColor.rgb;

                float3 surf = _SurfaceTex.Sample(_SurfaceTexSampler, input.vUV0).rgb;
                float ao = clamp(1.0 - surf.r, 0.25, 1.0);
                float roughness = clamp(max(surf.g, 0.35), 0.18, 0.92);

                float3 tsN = _NormalTex.Sample(_NormalTexSampler, input.vUV0).xyz * 2.0 - 1.0;
                float3 N = normalize(input.vWorldNormal);
                if (dot(tsN.xy, tsN.xy) > 1e-4)
                    N = normalize(normalize(input.vWorldTangent) * tsN.x + normalize(input.vWorldBitangent) * tsN.y + N * max(tsN.z, 0.01));
                float3 V = normalize(_WorldSpaceCameraPos - input.vWorldPos);

                // jws2 RayPbrShader.cginc:222,229 — sample _SSSLUT at v=1.0, nlNew = lerp(_BackColor, 1, lut)
                float3 sunDir = _StandardLightFlags.x != 0
                    ? normalize(_StandardDirectionalDirectionIntensity.xyz)
                    : normalize(length(_SunDirection.xyz) > 0.01 ? _SunDirection.xyz : float3(0.45, 0.75, 0.45));
                float3 mainRadiance = _StandardLightFlags.x != 0
                    ? _StandardDirectionalColor.rgb * (_StandardDirectionalDirectionIntensity.w * 8.0)
                    : float3(2.2, 2.2, 2.2);
                float ndotl = dot(N, sunDir) + _SkinNl;
                float nl = saturate(ndotl);
                float wrapU = clamp(ndotl * 0.5 + 0.5, 0.01, 0.99);
                float3 lutSample = _SSSLUT.Sample(_SSSLUTSampler, float2(wrapU, 0.99)).rgb;
                float3 backLin = gammaToLinearSpace(_BackColor.rgb);
                float3 nlNew = lerp(backLin, float3(1.0, 1.0, 1.0), lutSample);
                float3 sssWrap = max(nlNew - float3(nl, nl, nl), float3(0.0, 0.0, 0.0)) * albedo * min(mainRadiance * 0.045, float3(0.45, 0.45, 0.45)) * _SkinLightScale * ao;

                float3 gi = StandardCalculateGI(input.vWorldPos, N, float2(0.0, 0.0), input.vUV0, float4(1.0, 1.0, 0.0, 0.0), input.position.xy);
                float3 lmTint = dot(_GlobalLightMapColor.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? _GlobalLightMapColor.rgb : float3(1.0, 1.0, 1.0);
                float3 diffuseGI = gi * albedo * lmTint * ao;

                float3 f0 = float3(0.028, 0.028, 0.028);
                float3 reflTint = dot(_ReflectionColor.rgb, float3(1.0, 1.0, 1.0)) > 0.001 ? _ReflectionColor.rgb : float3(1.0, 1.0, 1.0);
                float3 specIBL = MixIndirectSpecular(gi * 0.2, input.vWorldPos, N, V, f0, roughness) * reflTint * ao;

                float3 direct = StandardCalculateLightingWithShadowMask(
                    input.vWorldPos, N, V, input.position.xy,
                    albedo, 0.0, roughness, ao,
                    0.0, 1.0, 0.0, 0.0, 1.0) * (_SkinLightScale * 0.38);

                float fresnel = pow(1.0 - saturate(dot(N, V)), max(_RimPower, 0.5));
                float3 rim = _RimColor.rgb * fresnel * 0.14;
                float3 hitFlash = _HitFlashColor.rgb * (_HitFlashIntensity + max(input.vColor.a - 1.0, 0.0));

                float3 color = diffuseGI + specIBL + direct + sssWrap + rim + hitFlash;
                color = StandardApplyFog(color, input.vWorldPos);
                return float4(max(color, float3(0.0, 0.0, 0.0)), tex.a * _MainColor.a);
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

            void main()
            {
                gl_Position = ApplyShadowPancakeClamp(TransformClip(vertexPosition));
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
                float3 localPos = input.vertexPosition;
            #if defined(SKINNED) && defined(HAS_BONEINDICES) && defined(HAS_BONEWEIGHTS)
                localPos = XSkinPosition(localPos, input.vertexBoneIndices, input.vertexBoneWeights).xyz;
            #endif
                VSOutput o;
                o.position = ApplyShadowPancakeClamp(mul(XENGINE_MATRIX_VP, mul(XENGINE_MATRIX_M, float4(localPos, 1.0))));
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
