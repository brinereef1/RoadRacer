Shader "RoadRacer/TirePlume"
{
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float lower = lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x);
                float upper = lerp(Hash(cell + float2(0, 1)),
                                   Hash(cell + float2(1, 1)), f.x);
                return lerp(lower, upper, f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float radius = length(p);
                float2 drift = float2(0.11, -0.17) * _Time.y;
                float broad = Noise(p * 2.8 + drift);
                float detail = Noise(p * 6.0 - drift);

                float edge = 1.0 - smoothstep(0.25, 0.96,
                    radius + (broad - 0.5) * 0.22);
                float density = edge * lerp(0.36, 1.0, broad * 0.65 + detail * 0.35);

                return half4(input.color.rgb, input.color.a * density);
            }
            ENDHLSL
        }
    }
}