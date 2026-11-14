// Cutscene da cápsula: o céu numa esfera vista por dentro, pela direção do vértice no espaço do objeto (gira junto com
// o mundo de fora). Estrelas em duas camadas (com no mínimo um pixel, pelo fwidth), uma faixa de nebulosa e, com
// _Atmos, o degradê do céu da noite dentro da atmosfera (índigo em cima, névoa lilás no horizonte).
Shader "Icaro/PodSky"
{
    Properties
    {
        _Atmos("Dentro da atmosfera (0 espaço, 1 céu)", Range(0, 1)) = 0
        _Brightness("Brilho", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PodNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Atmos;
                float _Brightness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            float Stars(float3 d, float scale, float density)
            {
                float3 g = d * scale;
                float3 cell = floor(g);
                float h = PodHash13(cell + 7.1);
                float dist = length(g - (cell + 0.2 + 0.6 * PodHash33(cell)));
                float px = max(fwidth(g.x) + fwidth(g.y), 0.02);
                float star = step(1.0 - density, h) * saturate(1.0 - dist / max(0.06, px * 0.8));
                return star * (0.35 + 0.65 * pow(PodHash13(cell + 3.3), 3.0));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float s = Stars(d, 170.0, 0.12) * 1.6 + Stars(d, 420.0, 0.1) * 0.7;
                float3 tint = lerp(float3(0.8, 0.88, 1.0), float3(1.0, 0.85, 0.7), PodHash13(floor(d * 170.0)));
                float3 space = s * tint;

                float band = exp(-pow(dot(d, normalize(float3(0.35, 0.8, 0.45))) * 3.2, 2.0));
                float neb = PodFbm3(d * 3.5) * band;
                space += lerp(float3(0.06, 0.02, 0.1), float3(0.02, 0.08, 0.1), PodFbm3(d * 2.0 + 5.0)) * neb * 1.4;

                float y = d.y;
                float3 sky = lerp(float3(0.1, 0.06, 0.16), float3(0.008, 0.012, 0.045), saturate(y * 2.2));
                sky = lerp(sky, float3(0.03, 0.035, 0.055), saturate(-y * 3.0));
                float3 col = space * (1.0 - _Atmos * 0.75) + sky * _Atmos;
                return half4(col * _Brightness, 1.0);
            }
            ENDHLSL
        }
    }
}
