// Faithful port of jws2 Effects/S_Distort_add (_ShaderMode=0), Effects/S_Cj_Fire_01 (_ShaderMode=1),
// and Effects/S_01_flowlight01 (_ShaderMode=2). Blend One One + full GPU_INSTANCING + PARTICLE_MESH.
Shader "Sanguo/JwsDistortAdd"

Variants
{
    Variant("GPU_INSTANCING")
    Variant("PARTICLE_MESH")
}

Properties
{
    [MainTexture] _MainTex ("MainTex / Tex1 / Wenli01", Texture2D) = "white"
    _DetailTex ("Tex2 / Wenli02", Texture2D) = "white"
    _NoiseTex ("NiuquTex / TexNoise / Distort", Texture2D) = "white"
    _MaskTex ("Mask", Texture2D) = "white"
    _MainST ("Main ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _DetailST ("Detail ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _NoiseST ("Noise ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _MaskST ("Mask ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _Color ("Tint Color (HDR Linear)", Color) = (1.0, 1.0, 1.0, 1.0)
    _MainScrollRot ("Main U V Rot UseDetail", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _DetailScrollRot ("Detail U V Rot UseMask", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _NoiseParams ("Noise U V QD AddToggle", Vector4) = (0.0, 0.2, 0.2, 0.0)
    _MiscParams ("Glow Desaturate ShaderMode CustomUV", Vector4) = (1.0, 0.5, 0.0, 0.0)
}

Pass "Particle"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull Off
    ZWrite Off
    ColorMask RGB
    Blend {
        Src One
        Dst One
        SrcAlpha One
        DstAlpha One
        Mode Add
    }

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
            uniform sampler2D _NoiseTex;
            uniform sampler2D _MaskTex;
            uniform vec4 _MainST;
            uniform vec4 _DetailST;
            uniform vec4 _NoiseST;
            uniform vec4 _MaskST;
            uniform vec4 _Color;
            uniform vec4 _MainScrollRot;
            uniform vec4 _DetailScrollRot;
            uniform vec4 _NoiseParams;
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

                if (mode > 1.5)
                {
                    // S_01_flowlight01
                    float maskA = _DetailScrollRot.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).a : 1.0;
                    vec2 dUv = (vUV0 + t * _NoiseParams.z * vec2(0.1, 0.1)) * _NoiseST.xy + _NoiseST.zw;
                    float distR = texture(_NoiseTex, dUv).r * 0.3;
                    vec2 w1Uv = JwsRotate(vUV0 + vec2(distR), t * 0.16) * _MainST.xy + _MainST.zw;
                    vec3 w1 = XEngineToWorkingSpace(texture(_MainTex, w1Uv).rgb);
                    vec2 w2Uv = (vUV0 + vec2(distR) + vec2(_DetailScrollRot.x * t + vUV0.x, vUV0.y + t * _DetailScrollRot.y)) * _DetailST.xy + _DetailST.zw;
                    float w2 = texture(_DetailTex, w2Uv).r;
                    vec3 col = maskA * vcLin * (w1 * w2 * w2 * _MiscParams.x) * vColor.a;
                    fragColor = vec4(max(col, vec3(0.0)), 1.0);
                    return;
                }

                if (mode > 0.5)
                {
                    // S_Cj_Fire_01
                    vec2 nUv = (vUV0 + t * _NoiseParams.xy) * _NoiseST.xy + _NoiseST.zw;
                    float nVal = texture(_NoiseTex, nUv).r * _NoiseParams.z;
                    vec2 uv1 = (JwsRotate(vUV0 + t * _MainScrollRot.xy, _MainScrollRot.z) + vec2(nVal)) * _MainST.xy + _MainST.zw;
                    vec3 t1 = XEngineToWorkingSpace(texture(_MainTex, uv1).rgb);
                    vec3 t2 = vec3(1.0);
                    if (_MainScrollRot.w > 0.5)
                    {
                        vec2 uv2 = JwsRotate(vUV0 + t * _DetailScrollRot.xy, _DetailScrollRot.z) * _DetailST.xy + _DetailST.zw;
                        t2 = XEngineToWorkingSpace(texture(_DetailTex, uv2).rgb);
                    }
                    vec3 prod = t1 * t2;
                    float luma = dot(prod, vec3(0.3, 0.59, 0.11));
                    vec3 desat = mix(prod, vec3(luma), _MiscParams.y);
                    float m = _DetailScrollRot.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                    vec3 col = vcLin * ((_Color.rgb * desat) * m) * vColor.a * _Color.a;
                    fragColor = vec4(max(col, vec3(0.0)), 1.0);
                    return;
                }

                // Primary: S_Distort_add
                vec2 nUvBase = _MiscParams.w > 0.5
                    ? (vec2(vCustom.x * _NoiseParams.x, vCustom.x * _NoiseParams.y) + vUV0)
                    : (vec2(_NoiseParams.x * t, _NoiseParams.y * t) + vUV0);
                vec4 niuqu = texture(_NoiseTex, nUvBase * _NoiseST.xy + _NoiseST.zw);
                vec3 niuquLin = XEngineToWorkingSpace(niuqu.rgb);
                vec2 mainUv = (vUV0 + vec2(niuqu.r * _NoiseParams.z)) * _MainST.xy + _MainST.zw;
                vec4 mainT = texture(_MainTex, mainUv);
                vec3 mainLin = XEngineToWorkingSpace(mainT.rgb);

                vec3 core = mainLin * vcLin * (_Color.rgb * _MiscParams.x * _Color.a) * mainT.a * vColor.a;
                vec3 col;
                if (_NoiseParams.w > 0.5)
                    col = (2.0 * niuquLin * mainLin) * 0.4 + core;
                else
                    col = (2.0 * niuquLin * mainLin) * core;
                fragColor = vec4(max(col, vec3(0.0)), 1.0);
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
            Texture2D _NoiseTex : register(t2);
            SamplerState _NoiseTexSampler : register(s2);
            Texture2D _MaskTex : register(t3);
            SamplerState _MaskTexSampler : register(s3);

            cbuffer JwsDistortAddProperties : register(b2)
            {
                float4 _MainST;
                float4 _DetailST;
                float4 _NoiseST;
                float4 _MaskST;
                float4 _Color;
                float4 _MainScrollRot;
                float4 _DetailScrollRot;
                float4 _NoiseParams;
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

                if (mode > 1.5)
                {
                    float maskA = _DetailScrollRot.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).a : 1.0;
                    float2 dUv = (input.vUV0 + t * _NoiseParams.z * float2(0.1, 0.1)) * _NoiseST.xy + _NoiseST.zw;
                    float distR = _NoiseTex.Sample(_NoiseTexSampler, dUv).r * 0.3;
                    float2 w1Uv = JwsRotate(input.vUV0 + float2(distR, distR), t * 0.16) * _MainST.xy + _MainST.zw;
                    float3 w1 = XEngineToWorkingSpace(_MainTex.Sample(_MainTexSampler, w1Uv).rgb);
                    float2 w2Uv = (input.vUV0 + float2(distR, distR) + float2(_DetailScrollRot.x * t + input.vUV0.x, input.vUV0.y + t * _DetailScrollRot.y)) * _DetailST.xy + _DetailST.zw;
                    float w2 = _DetailTex.Sample(_DetailTexSampler, w2Uv).r;
                    float3 col = maskA * vcLin * (w1 * w2 * w2 * _MiscParams.x) * input.vColor.a;
                    return float4(max(col, float3(0.0, 0.0, 0.0)), 1.0);
                }

                if (mode > 0.5)
                {
                    float2 nUv = (input.vUV0 + t * _NoiseParams.xy) * _NoiseST.xy + _NoiseST.zw;
                    float nVal = _NoiseTex.Sample(_NoiseTexSampler, nUv).r * _NoiseParams.z;
                    float2 uv1 = (JwsRotate(input.vUV0 + t * _MainScrollRot.xy, _MainScrollRot.z) + float2(nVal, nVal)) * _MainST.xy + _MainST.zw;
                    float3 t1 = XEngineToWorkingSpace(_MainTex.Sample(_MainTexSampler, uv1).rgb);
                    float3 t2 = float3(1.0, 1.0, 1.0);
                    if (_MainScrollRot.w > 0.5)
                    {
                        float2 uv2 = JwsRotate(input.vUV0 + t * _DetailScrollRot.xy, _DetailScrollRot.z) * _DetailST.xy + _DetailST.zw;
                        t2 = XEngineToWorkingSpace(_DetailTex.Sample(_DetailTexSampler, uv2).rgb);
                    }
                    float3 prod = t1 * t2;
                    float luma = dot(prod, float3(0.3, 0.59, 0.11));
                    float3 desat = lerp(prod, float3(luma, luma, luma), _MiscParams.y);
                    float m = _DetailScrollRot.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                    float3 col = vcLin * ((_Color.rgb * desat) * m) * input.vColor.a * _Color.a;
                    return float4(max(col, float3(0.0, 0.0, 0.0)), 1.0);
                }

                float2 nUvBase = _MiscParams.w > 0.5
                    ? (float2(input.vCustom.x * _NoiseParams.x, input.vCustom.x * _NoiseParams.y) + input.vUV0)
                    : (float2(_NoiseParams.x * t, _NoiseParams.y * t) + input.vUV0);
                float4 niuqu = _NoiseTex.Sample(_NoiseTexSampler, nUvBase * _NoiseST.xy + _NoiseST.zw);
                float3 niuquLin = XEngineToWorkingSpace(niuqu.rgb);
                float2 mainUv = (input.vUV0 + float2(niuqu.r * _NoiseParams.z, niuqu.r * _NoiseParams.z)) * _MainST.xy + _MainST.zw;
                float4 mainT = _MainTex.Sample(_MainTexSampler, mainUv);
                float3 mainLin = XEngineToWorkingSpace(mainT.rgb);

                float3 core = mainLin * vcLin * (_Color.rgb * _MiscParams.x * _Color.a) * mainT.a * input.vColor.a;
                float3 col;
                if (_NoiseParams.w > 0.5)
                    col = (2.0 * niuquLin * mainLin) * 0.4 + core;
                else
                    col = (2.0 * niuquLin * mainLin) * core;
                return float4(max(col, float3(0.0, 0.0, 0.0)), 1.0);
            }
        }
    ENDSLANG
}
