// Faithful port of jws2 Effects/S_Knife_A01 (primary alpha-cutout slash/fire/shockwave shader),
// plus S_YanShi5 (_ShaderMode=1) and S_dihen02 (_ShaderMode=2). Full GPU_INSTANCING + PARTICLE_MESH support.
Shader "Sanguo/JwsKnife"

Variants
{
    Variant("GPU_INSTANCING")
    Variant("PARTICLE_MESH")
}

Properties
{
    [MainTexture] _MainTex ("TexKnife / MainTex", Texture2D) = "white"
    _DetailTex ("TexDetails / Wenli", Texture2D) = "white"
    _MaskTex ("TexMask / DissolveMask", Texture2D) = "white"
    _NoiseTex ("TexNoise", Texture2D) = "black"
    _MainST ("Main ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _DetailST ("Detail ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _MaskST ("Mask ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _NoiseST ("Noise ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _Color ("Color (HDR Linear)", Color) = (1.0, 1.0, 1.0, 1.0)
    _EdgeColor ("Edge Color (HDR Linear)", Color) = (1.0, 0.7, 0.2, 1.0)
    _Color2 ("Color2 (HDR Linear)", Color) = (0.5, 0.5, 0.5, 1.0)
    _Color3 ("Color3 (Linear)", Color) = (1.0, 1.0, 1.0, 1.0)
    _MainScrollRot ("Main U V Rot UseDetail", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _DetailScrollRot ("Detail U V Rot UseMask", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _NoiseParams ("Noise U V Strength UseNoise", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _DissolveParams ("Dissolve EdgeLight RorA CustomDissolve", Vector4) = (0.0, 0.05, 0.0, 0.0)
    _MiscParams ("Alpha Glow ShaderMode CustomUV", Vector4) = (1.0, 1.0, 0.0, 0.0)
}

Pass "Particle"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull Off
    ZWrite Off
    Blend Alpha

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec4 vColor;
            out vec4 vCustom;

            void main()
            {
#ifdef GPU_INSTANCING
                vec3 particlePosition = instanceModelRow3.xyz;
                float scaleX = length(instanceModelRow0.xyz);
                float scaleY = length(instanceModelRow1.xyz);
#ifdef PARTICLE_MESH
                vec3 worldPosition = instanceModelRow0.xyz * vertexPosition.x
                    + instanceModelRow1.xyz * vertexPosition.y
                    + instanceModelRow2.xyz * vertexPosition.z
                    + instanceModelRow3.xyz;
#else
                vec3 matrixRight = instanceModelRow0.xyz / max(scaleX, 0.0001);
                float rotationAngle = atan(matrixRight.y, matrixRight.x);
                vec3 cameraRight = vec3(XENGINE_MATRIX_V[0][0], XENGINE_MATRIX_V[1][0], XENGINE_MATRIX_V[2][0]);
                vec3 cameraUp = vec3(XENGINE_MATRIX_V[0][1], XENGINE_MATRIX_V[1][1], XENGINE_MATRIX_V[2][1]);
                float cosRot = cos(rotationAngle);
                float sinRot = sin(rotationAngle);
                vec2 rotated = vec2(
                    vertexPosition.x * cosRot - vertexPosition.y * sinRot,
                    vertexPosition.x * sinRot + vertexPosition.y * cosRot);
                vec3 worldPosition = particlePosition
                    + cameraRight * rotated.x * scaleX
                    + cameraUp * rotated.y * scaleY;
                if (instanceModelRow2.w > 0.5)
                {
                    vec3 velocity = instanceModelRow2.xyz;
                    float speed = length(velocity);
                    vec3 velocityDir = speed > 0.0001 ? velocity / speed : vec3(0.0);
                    vec3 projectedSide = cross(_WorldSpaceCameraPos.xyz - particlePosition, velocity);
                    vec2 sideInView = vec2(dot(projectedSide, cameraRight), dot(projectedSide, cameraUp));
                    float sideLength = length(sideInView);
                    vec3 side = sideLength > 0.0001
                        ? (cameraRight * sideInView.x + cameraUp * sideInView.y) / sideLength : cameraRight;
                    float stretchLength = max(instanceModelRow2.w - 1.0, 0.0);
                    worldPosition = particlePosition + side * vertexPosition.y * scaleY
                        - velocityDir * (vertexPosition.x + 0.5) * stretchLength;
                }
#endif
                gl_Position = XENGINE_MATRIX_VP * vec4(worldPosition, 1.0);
                vUV0 = vertexTexCoord0 * vec2(instanceCustomData.w, instanceCustomData.w * instanceModelRow3.w) + instanceCustomData.yz;
                vColor = instanceColor;
                vCustom = vec4(instanceModelRow0.w, instanceModelRow1.w, instanceModelRow2.w, instanceCustomData.x);
#else
                vec4 worldPos = XENGINE_MATRIX_M * vec4(vertexPosition, 1.0);
                gl_Position = XENGINE_MATRIX_VP * worldPos;
                vUV0 = vertexTexCoord0;
                vColor = vec4(1.0);
                vCustom = vec4(0.0);
#endif
            }
        }

        Fragment
        {
            #include "XEngineCG"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec4 vColor;
            in vec4 vCustom;

            uniform sampler2D _MainTex;
            uniform sampler2D _DetailTex;
            uniform sampler2D _MaskTex;
            uniform sampler2D _NoiseTex;
            uniform vec4 _MainST;
            uniform vec4 _DetailST;
            uniform vec4 _MaskST;
            uniform vec4 _NoiseST;
            uniform vec4 _Color;
            uniform vec4 _EdgeColor;
            uniform vec4 _Color2;
            uniform vec4 _Color3;
            uniform vec4 _MainScrollRot;
            uniform vec4 _DetailScrollRot;
            uniform vec4 _NoiseParams;
            uniform vec4 _DissolveParams;
            uniform vec4 _MiscParams;

            vec2 JwsRotate(vec2 uv, float turns)
            {
                float ang = turns * 3.14159265;
                float c = cos(ang);
                float s = sin(ang);
                vec2 p = uv - vec2(0.5);
                return vec2(p.x * c - p.y * s, p.x * s + p.y * c) + vec2(0.5);
            }

            void main()
            {
                float t = _Time.y;
                vec3 vcLin = XEngineToWorkingSpace(vColor.rgb);
                float mode = _MiscParams.z;

                if (mode > 2.5)
                {
                    // Effects/dihen (S_dihen.shader): dual scrolling MainTex masked by Mask.a radial falloff
                    float m = _DetailScrollRot.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).a : 1.0;
                    m = clamp(m - _DissolveParams.x, 0.0, 1.0);
                    float spd = abs(_MainScrollRot.x) + abs(_MainScrollRot.y) > 0.001 ? _MainScrollRot.x : 0.35;
                    vec2 uv1 = (vUV0 + vec2(t * spd * 0.25)) * _MainST.xy + _MainST.zw;
                    vec2 uv2 = (vUV0 - vec2(t * spd * 0.35) + vec2(0.4, 0.6)) * _MainST.xy + _MainST.zw;
                    vec4 t1 = texture(_MainTex, uv1);
                    vec4 t2 = texture(_MainTex, uv2);
                    vec3 texLin = XEngineToWorkingSpace(t1.rgb) * XEngineToWorkingSpace(t2.rgb);
                    float alpha = clamp(vColor.a * m * t1.a * t2.a * _MiscParams.x, 0.0, 1.0);
                    if (alpha < 0.004) discard;
                    vec3 col = vcLin * _Color.rgb * 2.0 * texLin;
                    fragColor = vec4(max(col, vec3(0.0)), alpha);
                    return;
                }

                if (mode > 1.5)
                {
                    // S_dihen02: ground crack with glowing animated Wenli fissures + MainTex cracks
                    vec2 uvMain = vUV0 * _MainST.xy + _MainST.zw;
                    vec4 mainT = texture(_MainTex, uvMain);
                    mainT.rgb = XEngineToWorkingSpace(mainT.rgb);
                    float w1 = 0.0;
                    float w2 = 0.0;
                    if (_MainScrollRot.w > 0.5)
                    {
                        vec2 wUv1 = (vUV0 + t * vec2(0.1, 0.05)) * _DetailST.xy + _DetailST.zw;
                        vec2 wUv2 = JwsRotate(vUV0, t * 0.16) * _DetailST.xy + _DetailST.zw;
                        w1 = texture(_DetailTex, wUv1).r;
                        w2 = texture(_DetailTex, wUv2).r;
                    }
                    float m = _DetailScrollRot.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).r : 0.0;
                    // Constrain fissure glow to authored crack alpha so S_dihen02 never paints a solid opaque disc
                    float fissure = m * mainT.a;
                    vec3 col = (w1 * w2 * 2.8 * _Color.rgb * fissure) + (vcLin * mainT.rgb);
                    float a = clamp(vColor.a * mainT.a * mainT.a * _MiscParams.x, 0.0, 1.0);
                    if (a < 0.004) discard;
                    fragColor = vec4(max(col, vec3(0.0)), a);
                    return;
                }

                if (mode > 0.5)
                {
                    // S_YanShi5: rocky / lava shard with scrolling wenli + pulsing Color/Color2 + dissolve border
                    vec4 mainT = texture(_MainTex, vUV0 * _MainST.xy + _MainST.zw);
                    vec3 mainLin = XEngineToWorkingSpace(mainT.rgb) * _Color3.rgb;
                    vec2 wUv = (vUV0 + t * _DetailScrollRot.y * vec2(0.1, 1.0)) * _DetailST.xy + _DetailST.zw;
                    vec3 wLin = XEngineToWorkingSpace(texture(_DetailTex, wUv).rgb);
                    vec4 mT = _DetailScrollRot.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw) : vec4(1.0);
                    vec3 osc = mix(_Color.rgb, _Color2.rgb, sin(t * 3.0) * 0.5 + 0.5);
                    vec3 emissive = mainLin + (wLin * osc * XEngineToWorkingSpace(mT.rgb) * mainT.r);
                    float diss = _DissolveParams.w > 0.5 ? vCustom.z : 0.0;
                    if (diss > 0.001 && mT.r < diss) discard;
                    float edge = (diss > 0.001 && mT.r < diss + _DissolveParams.x) ? 1.0 : 0.0;
                    vec3 finalCol = mix(emissive, _EdgeColor.rgb, edge) * vcLin;
                    float a = clamp(vColor.a * _MiscParams.x, 0.0, 1.0);
                    fragColor = vec4(max(finalCol, vec3(0.0)), a);
                    return;
                }

                // Primary: S_Knife_A01 (AlphaBlend solid slash / flame wave / shockwave)
                float noiseVal = 0.0;
                if (_NoiseParams.w > 0.5 && abs(_NoiseParams.z) > 0.0001)
                {
                    vec2 nUv = (vUV0 + t * _NoiseParams.xy) * _NoiseST.xy + _NoiseST.zw;
                    noiseVal = texture(_NoiseTex, nUv).r * _NoiseParams.z;
                }

                vec2 knifeBase = vUV0 + (_MiscParams.w > 0.5 ? vCustom.xy : (t * _MainScrollRot.xy));
                vec2 knifeUv = JwsRotate(knifeBase + vec2(noiseVal), _MainScrollRot.z) * _MainST.xy + _MainST.zw;
                vec4 knifeTex = texture(_MainTex, knifeUv);

                vec3 detRgb = XEngineToWorkingSpace(knifeTex.rgb);
                float detMask = 1.0;
                if (_MainScrollRot.w > 0.5)
                {
                    vec2 detBase = vUV0 + t * _DetailScrollRot.xy;
                    vec2 detUv = JwsRotate(detBase + vec2(noiseVal), _DetailScrollRot.z) * _DetailST.xy + _DetailST.zw;
                    vec4 detTex = texture(_DetailTex, detUv);
                    detRgb = XEngineToWorkingSpace(detTex.rgb);
                    detMask = mix(detTex.r, detTex.a, _DissolveParams.z);
                }

                float maskVal = _DetailScrollRot.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                float fxrj = detMask * knifeTex.r;
                float rawDiss = _DissolveParams.x + (_DissolveParams.w > 0.5 ? vCustom.z : 0.0);
                float edgeBand = 0.0;
                if (rawDiss > 0.001)
                {
                    float n3980 = clamp(rawDiss, 0.0, 1.0) * 2.0;
                    float lo = clamp(n3980 - 1.0, 0.0, 1.0);
                    float hi = clamp(n3980, 0.0, 1.0);
                    float remap = clamp((fxrj - lo) / max(hi - lo, 0.001), 0.0, 1.0);
                    float edgeThresh = 0.5 - clamp(_DissolveParams.y, 0.0, 1.0) * 0.5;
                    if (remap < edgeThresh) discard;
                    edgeBand = 1.0 - step(0.5, remap);
                }

                vec3 baseCol = _Color.rgb * detRgb * _MiscParams.y;
                vec3 finalCol = mix(baseCol, _EdgeColor.rgb * edgeBand, edgeBand) * vcLin;
                float outAlpha = clamp((((_Color.a * detMask * _MiscParams.x) * knifeTex.r) + edgeBand) * maskVal, 0.0, 1.0) * vColor.a;
                if (outAlpha < 0.004) discard;
                fragColor = vec4(max(finalCol, vec3(0.0)), outAlpha);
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
                float2 vertexTexCoord0 : TEXCOORD0;
#ifdef GPU_INSTANCING
                float4 instanceModelRow0 : TEXCOORD8;
                float4 instanceModelRow1 : TEXCOORD9;
                float4 instanceModelRow2 : TEXCOORD10;
                float4 instanceModelRow3 : TEXCOORD11;
                float4 instanceColor : TEXCOORD12;
                float4 instanceCustomData : TEXCOORD13;
#endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
                float4 vCustom : TEXCOORD1;
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
#ifdef GPU_INSTANCING
                float3 particlePosition = input.instanceModelRow3.xyz;
                float scaleX = length(input.instanceModelRow0.xyz);
                float scaleY = length(input.instanceModelRow1.xyz);
#ifdef PARTICLE_MESH
                float3 worldPosition = input.instanceModelRow0.xyz * input.vertexPosition.x
                    + input.instanceModelRow1.xyz * input.vertexPosition.y
                    + input.instanceModelRow2.xyz * input.vertexPosition.z
                    + input.instanceModelRow3.xyz;
#else
                float3 matrixRight = input.instanceModelRow0.xyz / max(scaleX, 0.0001);
                float rotationAngle = atan2(matrixRight.y, matrixRight.x);
                float3 cameraRight = float3(XENGINE_MATRIX_V[0][0], XENGINE_MATRIX_V[0][1], XENGINE_MATRIX_V[0][2]);
                float3 cameraUp = float3(XENGINE_MATRIX_V[1][0], XENGINE_MATRIX_V[1][1], XENGINE_MATRIX_V[1][2]);
                float cosRot = cos(rotationAngle);
                float sinRot = sin(rotationAngle);
                float2 rotated = float2(
                    input.vertexPosition.x * cosRot - input.vertexPosition.y * sinRot,
                    input.vertexPosition.x * sinRot + input.vertexPosition.y * cosRot);
                float3 worldPosition = particlePosition
                    + cameraRight * rotated.x * scaleX
                    + cameraUp * rotated.y * scaleY;
                if (input.instanceModelRow2.w > 0.5)
                {
                    float3 velocity = input.instanceModelRow2.xyz;
                    float speed = length(velocity);
                    float3 velocityDir = speed > 0.0001 ? velocity / speed : float3(0.0, 0.0, 0.0);
                    float3 projectedSide = cross(_WorldSpaceCameraPos.xyz - particlePosition, velocity);
                    float2 sideInView = float2(dot(projectedSide, cameraRight), dot(projectedSide, cameraUp));
                    float sideLength = length(sideInView);
                    float3 side = sideLength > 0.0001
                        ? (cameraRight * sideInView.x + cameraUp * sideInView.y) / sideLength : cameraRight;
                    float stretchLength = max(input.instanceModelRow2.w - 1.0, 0.0);
                    worldPosition = particlePosition + side * input.vertexPosition.y * scaleY
                        - velocityDir * (input.vertexPosition.x + 0.5) * stretchLength;
                }
#endif
                o.position = mul(XENGINE_MATRIX_VP, float4(worldPosition, 1.0));
                o.vUV0 = input.vertexTexCoord0 * float2(input.instanceCustomData.w, input.instanceCustomData.w * input.instanceModelRow3.w) + input.instanceCustomData.yz;
                o.vColor = input.instanceColor;
                o.vCustom = float4(input.instanceModelRow0.w, input.instanceModelRow1.w, input.instanceModelRow2.w, input.instanceCustomData.x);
#else
                float4 worldPos = mul(XENGINE_MATRIX_M, float4(input.vertexPosition, 1.0));
                o.position = mul(XENGINE_MATRIX_VP, worldPos);
                o.vUV0 = input.vertexTexCoord0;
                o.vColor = float4(1.0, 1.0, 1.0, 1.0);
                o.vCustom = float4(0.0, 0.0, 0.0, 0.0);
#endif
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);
            Texture2D _DetailTex : register(t1);
            SamplerState _DetailTexSampler : register(s1);
            Texture2D _MaskTex : register(t2);
            SamplerState _MaskTexSampler : register(s2);
            Texture2D _NoiseTex : register(t3);
            SamplerState _NoiseTexSampler : register(s3);

            cbuffer JwsKnifeProperties : register(b2)
            {
                float4 _MainST;
                float4 _DetailST;
                float4 _MaskST;
                float4 _NoiseST;
                float4 _Color;
                float4 _EdgeColor;
                float4 _Color2;
                float4 _Color3;
                float4 _MainScrollRot;
                float4 _DetailScrollRot;
                float4 _NoiseParams;
                float4 _DissolveParams;
                float4 _MiscParams;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
                float4 vCustom : TEXCOORD1;
            };

            float2 JwsRotate(float2 uv, float turns)
            {
                float ang = turns * 3.14159265;
                float c = cos(ang);
                float s = sin(ang);
                float2 p = uv - float2(0.5, 0.5);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c) + float2(0.5, 0.5);
            }

            float4 main(PSInput input) : SV_Target
            {
                float t = _Time.y;
                float3 vcLin = XEngineToWorkingSpace(input.vColor.rgb);
                float mode = _MiscParams.z;

                if (mode > 2.5)
                {
                    float m = _DetailScrollRot.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).a : 1.0;
                    m = saturate(m - _DissolveParams.x);
                    float spd = abs(_MainScrollRot.x) + abs(_MainScrollRot.y) > 0.001 ? _MainScrollRot.x : 0.35;
                    float2 uv1 = (input.vUV0 + float2(t * spd * 0.25, t * spd * 0.25)) * _MainST.xy + _MainST.zw;
                    float2 uv2 = (input.vUV0 - float2(t * spd * 0.35, t * spd * 0.35) + float2(0.4, 0.6)) * _MainST.xy + _MainST.zw;
                    float4 t1 = _MainTex.Sample(_MainTexSampler, uv1);
                    float4 t2 = _MainTex.Sample(_MainTexSampler, uv2);
                    float3 texLin = XEngineToWorkingSpace(t1.rgb) * XEngineToWorkingSpace(t2.rgb);
                    float alpha = saturate(input.vColor.a * m * t1.a * t2.a * _MiscParams.x);
                    if (alpha < 0.004) discard;
                    float3 col = vcLin * _Color.rgb * 2.0 * texLin;
                    return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
                }

                if (mode > 1.5)
                {
                    float2 uvMain = input.vUV0 * _MainST.xy + _MainST.zw;
                    float4 mainT = _MainTex.Sample(_MainTexSampler, uvMain);
                    mainT.rgb = XEngineToWorkingSpace(mainT.rgb);
                    float w1 = 0.0;
                    float w2 = 0.0;
                    if (_MainScrollRot.w > 0.5)
                    {
                        float2 wUv1 = (input.vUV0 + t * float2(0.1, 0.05)) * _DetailST.xy + _DetailST.zw;
                        float2 wUv2 = JwsRotate(input.vUV0, t * 0.16) * _DetailST.xy + _DetailST.zw;
                        w1 = _DetailTex.Sample(_DetailTexSampler, wUv1).r;
                        w2 = _DetailTex.Sample(_DetailTexSampler, wUv2).r;
                    }
                    float m = _DetailScrollRot.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).r : 0.0;
                    float fissure = m * mainT.a;
                    float3 col = (w1 * w2 * 2.8 * _Color.rgb * fissure) + (vcLin * mainT.rgb);
                    float a = saturate(input.vColor.a * mainT.a * mainT.a * _MiscParams.x);
                    if (a < 0.004) discard;
                    return float4(max(col, float3(0.0, 0.0, 0.0)), a);
                }

                if (mode > 0.5)
                {
                    float4 mainT = _MainTex.Sample(_MainTexSampler, input.vUV0 * _MainST.xy + _MainST.zw);
                    float3 mainLin = XEngineToWorkingSpace(mainT.rgb) * _Color3.rgb;
                    float2 wUv = (input.vUV0 + t * _DetailScrollRot.y * float2(0.1, 1.0)) * _DetailST.xy + _DetailST.zw;
                    float3 wLin = XEngineToWorkingSpace(_DetailTex.Sample(_DetailTexSampler, wUv).rgb);
                    float4 mT = _DetailScrollRot.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw) : float4(1.0, 1.0, 1.0, 1.0);
                    float3 osc = lerp(_Color.rgb, _Color2.rgb, sin(t * 3.0) * 0.5 + 0.5);
                    float3 emissive = mainLin + (wLin * osc * XEngineToWorkingSpace(mT.rgb) * mainT.r);
                    float diss = _DissolveParams.w > 0.5 ? input.vCustom.z : 0.0;
                    if (diss > 0.001 && mT.r < diss) discard;
                    float edge = (diss > 0.001 && mT.r < diss + _DissolveParams.x) ? 1.0 : 0.0;
                    float3 finalCol = lerp(emissive, _EdgeColor.rgb, edge) * vcLin;
                    float a = saturate(input.vColor.a * _MiscParams.x);
                    return float4(max(finalCol, float3(0.0, 0.0, 0.0)), a);
                }

                float noiseVal = 0.0;
                if (_NoiseParams.w > 0.5 && abs(_NoiseParams.z) > 0.0001)
                {
                    float2 nUv = (input.vUV0 + t * _NoiseParams.xy) * _NoiseST.xy + _NoiseST.zw;
                    noiseVal = _NoiseTex.Sample(_NoiseTexSampler, nUv).r * _NoiseParams.z;
                }

                float2 knifeBase = input.vUV0 + (_MiscParams.w > 0.5 ? input.vCustom.xy : (t * _MainScrollRot.xy));
                float2 knifeUv = JwsRotate(knifeBase + float2(noiseVal, noiseVal), _MainScrollRot.z) * _MainST.xy + _MainST.zw;
                float4 knifeTex = _MainTex.Sample(_MainTexSampler, knifeUv);

                float3 detRgb = XEngineToWorkingSpace(knifeTex.rgb);
                float detMask = 1.0;
                if (_MainScrollRot.w > 0.5)
                {
                    float2 detBase = input.vUV0 + t * _DetailScrollRot.xy;
                    float2 detUv = JwsRotate(detBase + float2(noiseVal, noiseVal), _DetailScrollRot.z) * _DetailST.xy + _DetailST.zw;
                    float4 detTex = _DetailTex.Sample(_DetailTexSampler, detUv);
                    detRgb = XEngineToWorkingSpace(detTex.rgb);
                    detMask = lerp(detTex.r, detTex.a, _DissolveParams.z);
                }

                float maskVal = _DetailScrollRot.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                float fxrj = detMask * knifeTex.r;
                float rawDiss = _DissolveParams.x + (_DissolveParams.w > 0.5 ? input.vCustom.z : 0.0);
                float edgeBand = 0.0;
                if (rawDiss > 0.001)
                {
                    float n3980 = saturate(rawDiss) * 2.0;
                    float lo = saturate(n3980 - 1.0);
                    float hi = saturate(n3980);
                    float remap = saturate((fxrj - lo) / max(hi - lo, 0.001));
                    float edgeThresh = 0.5 - saturate(_DissolveParams.y) * 0.5;
                    if (remap < edgeThresh) discard;
                    edgeBand = 1.0 - step(0.5, remap);
                }

                float3 baseCol = _Color.rgb * detRgb * _MiscParams.y;
                float3 finalCol = lerp(baseCol, _EdgeColor.rgb * edgeBand, edgeBand) * vcLin;
                float outAlpha = saturate((((_Color.a * detMask * _MiscParams.x) * knifeTex.r) + edgeBand) * maskVal) * input.vColor.a;
                if (outAlpha < 0.004) discard;
                return float4(max(finalCol, float3(0.0, 0.0, 0.0)), outAlpha);
            }
        }
    ENDSLANG
}
