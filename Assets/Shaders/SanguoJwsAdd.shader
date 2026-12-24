// Faithful port of jws2 Effects/S_Add, Particles/Additive, Mobile/Additive, Effects/S_UV_Liu,
// and Effects/TexturCoord_ss (Additive). Pure Blend One One with full GPU_INSTANCING + PARTICLE_MESH.
Shader "Sanguo/JwsAdd"

Variants
{
    Variant("GPU_INSTANCING")
    Variant("PARTICLE_MESH")
}

Properties
{
    [MainTexture] _MainTex ("Main Texture", Texture2D) = "white"
    _MaskTex ("Mask / Dissolve Texture", Texture2D) = "white"
    _MainST ("Main ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _MaskST ("Mask ST", Vector4) = (1.0, 1.0, 0.0, 0.0)
    _Color ("Tint Color (HDR Linear)", Color) = (1.0, 1.0, 1.0, 1.0)
    _EdgeColor ("Dissolve Edge Color (HDR Linear)", Color) = (1.0, 0.8, 0.3, 1.0)
    _ScrollRot ("U V Rot UseMask", Vector4) = (0.0, 0.0, 0.0, 0.0)
    _Params ("Glow Alpha UseTexAlpha UvLiuMode", Vector4) = (1.0, 1.0, 1.0, 0.0)
    _DissolveParams ("Dissolve EdgeWidth Tile CustomDissolve", Vector4) = (0.0, 0.1, 1.0, 0.0)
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
            uniform sampler2D _MaskTex;
            uniform vec4 _MainST;
            uniform vec4 _MaskST;
            uniform vec4 _Color;
            uniform vec4 _EdgeColor;
            uniform vec4 _ScrollRot;
            uniform vec4 _Params;
            uniform vec4 _DissolveParams;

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
                vec2 uv;
                if (_Params.w > 0.5)
                {
                    // S_UV_Liu
                    uv = vec2((_ScrollRot.x * vUV0.x) + vUV0.x, vUV0.y + t * _ScrollRot.y);
                }
                else
                {
                    uv = JwsRotate(vUV0 + t * _ScrollRot.xy, _ScrollRot.z);
                }
                vec4 tex = texture(_MainTex, uv * _MainST.xy + _MainST.zw);
                vec3 texLin = XEngineToWorkingSpace(tex.rgb);
                vec3 vcLin = XEngineToWorkingSpace(vColor.rgb);

                float mask = _ScrollRot.w > 0.5 ? texture(_MaskTex, vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                float dissolve = _DissolveParams.x + (_DissolveParams.w > 0.5 ? vCustom.z : 0.0);
                vec3 colTint = _Color.rgb * _Params.x;
                if (dissolve > 0.001 && _ScrollRot.w > 0.5)
                {
                    float remain = mask / max(_DissolveParams.z, 0.01) - dissolve;
                    if (remain < -0.05) discard;
                    float edge = 1.0 - smoothstep(0.0, max(_DissolveParams.y, 0.03), max(remain, 0.0));
                    colTint = mix(colTint, _EdgeColor.rgb * _Params.x, edge);
                    mask = 1.0;
                }

                float texAlpha = _Params.z > 0.5 ? tex.a : 1.0;
                float factor = texAlpha * vColor.a * _Color.a * _Params.y * mask;
                vec3 finalCol = texLin * vcLin * colTint * factor;
                fragColor = vec4(max(finalCol, vec3(0.0)), 1.0);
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
            Texture2D _MaskTex : register(t1);
            SamplerState _MaskTexSampler : register(s1);

            cbuffer JwsAddProperties : register(b2)
            {
                float4 _MainST;
                float4 _MaskST;
                float4 _Color;
                float4 _EdgeColor;
                float4 _ScrollRot;
                float4 _Params;
                float4 _DissolveParams;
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
                float2 uv;
                if (_Params.w > 0.5)
                {
                    uv = float2((_ScrollRot.x * input.vUV0.x) + input.vUV0.x, input.vUV0.y + t * _ScrollRot.y);
                }
                else
                {
                    uv = JwsRotate(input.vUV0 + t * _ScrollRot.xy, _ScrollRot.z);
                }
                float4 tex = _MainTex.Sample(_MainTexSampler, uv * _MainST.xy + _MainST.zw);
                float3 texLin = XEngineToWorkingSpace(tex.rgb);
                float3 vcLin = XEngineToWorkingSpace(input.vColor.rgb);

                float mask = _ScrollRot.w > 0.5 ? _MaskTex.Sample(_MaskTexSampler, input.vUV0 * _MaskST.xy + _MaskST.zw).r : 1.0;
                float dissolve = _DissolveParams.x + (_DissolveParams.w > 0.5 ? input.vCustom.z : 0.0);
                float3 colTint = _Color.rgb * _Params.x;
                if (dissolve > 0.001 && _ScrollRot.w > 0.5)
                {
                    float remain = mask / max(_DissolveParams.z, 0.01) - dissolve;
                    if (remain < -0.05) discard;
                    float edge = 1.0 - smoothstep(0.0, max(_DissolveParams.y, 0.03), max(remain, 0.0));
                    colTint = lerp(colTint, _EdgeColor.rgb * _Params.x, edge);
                    mask = 1.0;
                }

                float texAlpha = _Params.z > 0.5 ? tex.a : 1.0;
                float factor = texAlpha * input.vColor.a * _Color.a * _Params.y * mask;
                float3 finalCol = texLin * vcLin * colTint * factor;
                return float4(max(finalCol, float3(0.0, 0.0, 0.0)), 1.0);
            }
        }
    ENDSLANG
}
