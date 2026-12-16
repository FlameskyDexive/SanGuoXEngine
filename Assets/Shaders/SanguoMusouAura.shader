Shader "Sanguo/MusouAura"

Variants
{
    Variant("HAS_UV", "HAS_NORMALS")
    Variant("HAS_UV", "HAS_NORMALS", "HAS_COLORS")
}

Properties
{
    [MainTexture] _MainTex ("Aura Pattern", Texture2D) = "white"
    _AuraColor ("Aura Color", Color) = (1.0, 0.72, 0.16, 1.0)
    _RimColor ("Fresnel Rim Color", Color) = (1.0, 0.92, 0.55, 1.0)
    _Intensity ("HDR Intensity", Float) = 2.4
    _FresnelPower ("Fresnel Power", Float) = 2.6
    _ScrollSpeed ("Vertical Scroll Speed", Float) = 1.6
}

Pass "Forward"
{
    Tags { "RenderOrder" = "Transparent" }
    Cull None
    Blend SrcAlpha One
    ZWrite Off
    ZTest LEqual

    GLSLPROGRAM
        Vertex
        {
            #include "XEngineCG"
            #include "VertexAttributes"

            out vec2 vUV0;
            out vec3 vWorldNormal;
            out vec3 vWorldPos;
            out vec4 vColor;

            void main()
            {
                vec4 worldPos = xengine_ObjectToWorld * vec4(vertexPosition, 1.0);
                vWorldPos = worldPos.xyz;
                gl_Position = xengine_MatVP * worldPos;
                vUV0 = vertexTexCoord0;
                #ifdef HAS_NORMALS
                    vWorldNormal = normalize(mat3(xengine_ObjectToWorld) * vertexNormal);
                #else
                    vWorldNormal = vec3(0.0, 1.0, 0.0);
                #endif
                #ifdef HAS_COLORS
                    vColor = vertexColor;
                #else
                    vColor = vec4(1.0);
                #endif
            }
        }

        Fragment
        {
            #include "XEngineCG"

            layout (location = 0) out vec4 fragColor;

            in vec2 vUV0;
            in vec3 vWorldNormal;
            in vec3 vWorldPos;
            in vec4 vColor;

            uniform sampler2D _MainTex;
            uniform vec4 _AuraColor;
            uniform vec4 _RimColor;
            uniform float _Intensity;
            uniform float _FresnelPower;
            uniform float _ScrollSpeed;

            void main()
            {
                vec3 N = normalize(vWorldNormal);
                vec3 V = normalize(_WorldSpaceCameraPos - vWorldPos);
                float fresnel = pow(1.0 - abs(dot(N, V)), max(_FresnelPower, 0.5));

                vec2 uv = vec2(vUV0.x, vUV0.y - _Time.y * _ScrollSpeed);
                vec4 tex = texture(_MainTex, uv);
                float band = 0.65 + 0.35 * sin((vUV0.y * 8.0 - _Time.y * _ScrollSpeed * 4.0) * 3.14159265);
                float vFade = smoothstep(0.0, 0.15, vUV0.y) * smoothstep(1.0, 0.78, vUV0.y);

                vec3 col = mix(_AuraColor.rgb, _RimColor.rgb, fresnel) * tex.rgb * vColor.rgb * _Intensity * band;
                float alpha = clamp((0.25 + 0.75 * fresnel) * vFade * tex.a * _AuraColor.a * vColor.a, 0.0, 1.0);
                fragColor = vec4(max(col, vec3(0.0)), alpha);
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
                #ifdef HAS_NORMALS
                    float3 vertexNormal : NORMAL;
                #endif
                #ifdef HAS_UV
                    float2 vertexTexCoord0 : TEXCOORD0;
                #endif
                #ifdef HAS_COLORS
                    float4 vertexColor : COLOR0;
                #endif
            };

            struct VSOutput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldNormal : TEXCOORD1;
                float3 vWorldPos : TEXCOORD2;
                float4 vColor : COLOR0;
            };

            VSOutput main(VSInput input)
            {
                VSOutput o;
                float4 worldPos = mul(xengine_ObjectToWorld, float4(input.vertexPosition, 1.0));
                o.vWorldPos = worldPos.xyz;
                o.position = mul(xengine_MatVP, worldPos);
                #ifdef HAS_UV
                    o.vUV0 = input.vertexTexCoord0;
                #else
                    o.vUV0 = float2(0.5, 0.5);
                #endif
                #ifdef HAS_NORMALS
                    o.vWorldNormal = normalize(mul((float3x3)xengine_ObjectToWorld, input.vertexNormal));
                #else
                    o.vWorldNormal = float3(0.0, 1.0, 0.0);
                #endif
                #ifdef HAS_COLORS
                    o.vColor = input.vertexColor;
                #else
                    o.vColor = float4(1.0, 1.0, 1.0, 1.0);
                #endif
                return o;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer MusouAuraProperties : register(b2)
            {
                float4 _AuraColor;
                float4 _RimColor;
                float _Intensity;
                float _FresnelPower;
                float _ScrollSpeed;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float2 vUV0 : TEXCOORD0;
                float3 vWorldNormal : TEXCOORD1;
                float3 vWorldPos : TEXCOORD2;
                float4 vColor : COLOR0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float3 N = normalize(input.vWorldNormal);
                float3 V = normalize(_WorldSpaceCameraPos - input.vWorldPos);
                float fresnel = pow(1.0 - abs(dot(N, V)), max(_FresnelPower, 0.5));

                float2 uv = float2(input.vUV0.x, input.vUV0.y - _Time.y * _ScrollSpeed);
                float4 tex = _MainTex.Sample(_MainTexSampler, uv);
                float band = 0.65 + 0.35 * sin((input.vUV0.y * 8.0 - _Time.y * _ScrollSpeed * 4.0) * 3.14159265);
                float vFade = smoothstep(0.0, 0.15, input.vUV0.y) * smoothstep(1.0, 0.78, input.vUV0.y);

                float3 col = lerp(_AuraColor.rgb, _RimColor.rgb, fresnel) * tex.rgb * input.vColor.rgb * _Intensity * band;
                float alpha = clamp((0.25 + 0.75 * fresnel) * vFade * tex.a * _AuraColor.a * input.vColor.a, 0.0, 1.0);
                return float4(max(col, float3(0.0, 0.0, 0.0)), alpha);
            }
        }
    ENDSLANG
}
