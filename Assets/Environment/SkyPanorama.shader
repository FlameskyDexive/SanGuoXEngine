Shader "Sanguo/SkyPanorama"

Variants
{
}

Properties
{
    [MainTexture] _MainTex ("Panorama (equirectangular)", Texture2D) = "white"
    _Tint ("Tint", Color) = (1.0, 1.0, 1.0, 1.0)
    _Exposure ("Exposure", Float) = 0.1
    _Rotation ("Rotation (Degrees)", Float) = 99.0
}

Pass "SkyPanorama"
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

            out vec3 vDirection;

            void main()
            {
                gl_Position = TransformSkyboxClip(vertexPosition);
                vDirection = vertexPosition;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            layout (location = 0) out vec4 fragColor;

            in vec3 vDirection;

            uniform sampler2D _MainTex;
            uniform vec4 _Tint;
            uniform float _Exposure;
            uniform float _Rotation;

            void main()
            {
                vec3 direction = normalize(vDirection);
                float u = -atan(direction.z, direction.x) * 0.15915494 + 0.5 + _Rotation / 360.0;
                float rawV = 0.565 + asin(clamp(direction.y, -1.0, 1.0)) * 0.44;
                float v = clamp(rawV, 0.43, 1.0);
                vec3 texRgb = texture(_MainTex, vec2(fract(u), v)).rgb;
                // Convert sRGB sky panorama to linear without double-tonemapping before ACES.
                vec3 color = pow(max(texRgb, vec3(0.0)), vec3(2.2));
                color = max(color * _Tint.rgb * exp2(_Exposure), vec3(0.0));
                float belowFade = smoothstep(0.45, 0.30, rawV);
                color = mix(color, vec3(0.036, 0.020, 0.013), belowFade * 0.65);
                fragColor = vec4(color, 1.0);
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
                float3 vDirection : TEXCOORD0;
            };

            VSOutput main(VSInput input)
            {
                VSOutput output;
                output.position = TransformSkyboxClip(input.vertexPosition);
                output.vDirection = input.vertexPosition;
                return output;
            }
        }

        Fragment
        {
            #include "XEngineCG"

            Texture2D _MainTex : register(t0);
            SamplerState _MainTexSampler : register(s0);

            cbuffer SkyPanoramaProperties : register(b2)
            {
                float4 _Tint;
                float _Exposure;
                float _Rotation;
                float2 _SkyPanoramaPadding;
            };

            struct PSInput
            {
                float4 position : SV_Position;
                float3 vDirection : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target
            {
                float3 direction = normalize(input.vDirection);
                float u = -atan2(direction.z, direction.x) * 0.15915494 + 0.5 + _Rotation / 360.0;
                float rawV = 0.565 + asin(clamp(direction.y, -1.0, 1.0)) * 0.44;
                float v = clamp(rawV, 0.43, 1.0);
                float3 texRgb = _MainTex.Sample(_MainTexSampler, float2(frac(u), v)).rgb;
                float3 color = pow(max(texRgb, 0.0.xxx), 2.2.xxx);
                color = max(color * _Tint.rgb * exp2(_Exposure), 0.0.xxx);
                float belowFade = smoothstep(0.45, 0.30, rawV);
                color = lerp(color, float3(0.036, 0.020, 0.013), belowFade * 0.65);
                return float4(color, 1.0);
            }
        }
    ENDSLANG
}
