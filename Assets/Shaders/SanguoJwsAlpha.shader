// Faithful port of jws2 Effects/Scenes/S_Alpha, Effects/Scenes/S_Smoke_01, Effects/S_Distort_alpha,
// and Mobile/Particles/Alpha Blended. Blend SrcAlpha OneMinusSrcAlpha + GPU_INSTANCING + PARTICLE_MESH.
Shader "Sanguo/JwsAlpha"

Variants
{
    Variant("GPU_INSTANCING")
    Variant("PARTICLE_MESH")
}

Properties
{
    [MainTexture] _MainTex ("Main Texture", Texture2D) = "white"
    _DetailTex ("Detail / Tex2", Texture2D) = "white"
    _NoiseTex ("Noise Texture", Texture2D) = "black"
    _MaskTex ("Mask Texture", Texture2D) = "white"
    _MainST ("Main ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _DetailST ("Detail ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _NoiseST ("Noise ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _MaskST ("Mask ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _Color ("Tint Color (HDR Linear)", Color) = (1.0, 1.0, 1.0, 1.0)
    _ScrollParams ("MainU MainV DetailU DetailV", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _NoiseParams ("NoiseU NoiseV Strength UseNoise", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _MiscParams ("Glow Alpha RorA UseMask", Vector4) = (1.0, 1.0, 1.0, 0.0)
    _ModeParams ("UseDetail Dissolve EdgeWidth CustomDissolve", Vector4) = (0.0, 0.0, 0.1, 0.0)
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
            uniform sampler2D _NoiseTex;
            uniform sampler2D _MaskTex;
            uniform vec4 _MainST;
            uniform vec4 _DetailST;
            uniform vec4 _NoiseST;
            uniform vec4 _MaskST;
            uniform vec4 _Color;
            uniform vec4 _ScrollParams;
            uniform vec4 _NoiseParams;
            uniform vec4 _MiscParams;
            uniform vec4 _ModeParams;

            void main()
            {
                float t = _Time.y;
                float nOff = 0.0;
                if (_NoiseParams.w > 0.5 && abs(_NoiseParams.z) > 0.0001)
                {
                    vec2 nUv = (vUV0 + t * _NoiseParams.xy) * _NoiseST.xy + _NoiseST.zw;
                    nOff = texture(_NoiseTex, nUv).r * _NoiseParams.z;
                }
                vec2 mUv = (vUV0 + t * _ScrollParams.xy + vec2(nOff)) * _MainST.xy + _MainST.zw;
                vec4 tex = texture(_MainTex, mUv);
                vec3 rgbLin = XEngineToWorkingSpace(tex.rgb);

                if (_ModeParams.x > 0.5)
                {
                    vec2 dUv = (vUV0 + t * _ScrollParams.zw) * _DetailST.xy + _DetailST.zw;
                    vec3 detLin = XEngineToWorkingSpace(texture(_DetailTex, dUv).rgb);
                    rgbLin *= detLin;
                }

                float mask = _MiscParams.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                float diss = _ModeParams.y + (_ModeParams.w > 0.5 ? vCustom.z : 0.0);
                if (diss > 0.001 && _MiscParams.w > 0.5 && mask < diss) discard;

                vec3 vcLin = XEngineToWorkingSpace(vColor.rgb);
                float srcAlpha = mix(tex.r, tex.a, _MiscParams.z);
                float outAlpha = clamp(srcAlpha * vColor.a * _Color.a * _MiscParams.y * mask, 0.0, 1.0);
                if (outAlpha < 0.004) discard;
                vec3 finalCol = rgbLin * vcLin * (_Color.rgb * _MiscParams.x);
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
            Texture2D _NoiseTex : register(t2);
            SamplerState _NoiseTexSampler : register(s2);
            Texture2D _MaskTex : register(t3);
            SamplerState _MaskTexSampler : register(s3);

            cbuffer JwsAlphaProperties : register(b2)
            {
                float4 _MainST;
                float4 _DetailST;
                float4 _NoiseST;
                float4 _MaskST;
                float4 _Color;
                float4 _ScrollParams;
                float4 _NoiseParams;
                float4 _MiscParams;
                float4 _ModeParams;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float4 vColor : COLOR0;
                float4 vCustom : TEXCOORD1;
            };

            float4 main(PSInput input) : SV_Target
            {
                float t = _Time.y;
                float nOff = 0.0;
                if (_NoiseParams.w > 0.5 && abs(_NoiseParams.z) > 0.0001)
                {
                    float2 nUv = (input.vUV0 + t * _NoiseParams.xy) * _NoiseST.xy + _NoiseST.zw;
                    nOff = _NoiseTex.Sample(_NoiseTexSampler, nUv).r * _NoiseParams.z;
                }
                float2 mUv = (input.vUV0 + t * _ScrollParams.xy + float2(nOff, nOff)) * _MainST.xy + _MainST.zw;
                float4 tex = _MainTex.Sample(_MainTexSampler, mUv);
                float3 rgbLin = XEngineToWorkingSpace(tex.rgb);

                if (_ModeParams.x > 0.5)
                {
                    float2 dUv = (input.vUV0 + t * _ScrollParams.zw) * _DetailST.xy + _DetailST.zw;
                    float3 detLin = XEngineToWorkingSpace(_DetailTex.Sample(_DetailTexSampler, dUv).rgb);
                    rgbLin *= detLin;
                }

                float mask = _MiscParams.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                float diss = _ModeParams.y + (_ModeParams.w > 0.5 ? input.vCustom.z : 0.0);
                if (diss > 0.001 && _MiscParams.w > 0.5 && mask < diss) discard;

                float3 vcLin = XEngineToWorkingSpace(input.vColor.rgb);
                float srcAlpha = lerp(tex.r, tex.a, _MiscParams.z);
                float outAlpha = saturate(srcAlpha * input.vColor.a * _Color.a * _MiscParams.y * mask);
                if (outAlpha < 0.004) discard;
                float3 finalCol = rgbLin * vcLin * (_Color.rgb * _MiscParams.x);
                return float4(max(finalCol, float3(0.0, 0.0, 0.0)), outAlpha);
            }
        }
    ENDSLANG
}
