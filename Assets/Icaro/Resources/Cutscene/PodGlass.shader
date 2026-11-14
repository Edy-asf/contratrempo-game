// Cutscene da cápsula: o vidro da janela (disco com UV de 0 a 1). Quase transparente: poeira e riscos finos, borda mais
// escura junto da moldura, reflexo da luz de dentro (_Reflect, a luz vermelha da sirene) e a rachadura que cresce do
// ponto de impacto com _Crack (raios tortos e anéis partidos).
Shader "Icaro/PodGlass"
{
    Properties
    {
        [HDR] _Reflect("Reflexo de dentro", Color) = (0, 0, 0, 0)
        [HDR] _Heat("Brilho da borda quente", Color) = (0, 0, 0, 0)
        _Crack("Rachadura", Range(0, 1)) = 0
        _CrackPoint("Ponto da rachadura (UV)", Vector) = (0.32, 0.36, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PodNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Reflect;
                half4 _Heat;
                float _Crack;
                float4 _CrackPoint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float r = length(uv * 2.0 - 1.0);
                float dust = smoothstep(0.55, 0.85, PodFbm2(uv * 9.0)) * 0.12;
                float scratch = step(0.993, PodHash12(floor(float2(uv.x * 140.0 + uv.y * 30.0, uv.y * 3.0)))) * 0.15;
                float edge = smoothstep(0.75, 1.0, r);
                float a = 0.04 + dust + scratch + edge * 0.35;
                float3 col = float3(0.55, 0.62, 0.7) * (dust + scratch) + _Reflect.rgb * (0.08 + dust * 2.0 + edge * 0.5);
                col += _Heat.rgb * edge * edge;

                if (_Crack > 0.001)
                {
                    float2 d = uv - _CrackPoint.xy;
                    float len = length(d);
                    float ang = atan2(d.y, d.x);
                    float crack = 0.0;
                    // raios: setores de ângulo sorteado com a linha torta pelo ruído
                    float sectors = 11.0;
                    float s = floor((ang / 6.2832 + 0.5) * sectors);
                    float center = (s + 0.5 + (PodHash12(float2(s, 1.0)) - 0.5) * 0.6) / sectors;
                    float wobble = (PodNoise2(float2(len * 18.0, s * 3.0)) - 0.5) * 0.06;
                    float delta = abs(frac((ang / 6.2832 + 0.5) - center + 0.5) - 0.5) - wobble;
                    float reach = _Crack * (0.35 + 0.45 * PodHash12(float2(s, 7.0)));
                    float width = 0.0016 / max(len, 0.02);
                    crack += step(abs(delta), width) * step(len, reach);
                    // anéis partidos
                    float ring = abs(frac(len * 14.0 + PodNoise2(float2(ang * 3.0, 2.0)) * 0.4) - 0.5);
                    crack += step(ring, 0.03) * step(len, _Crack * 0.22) * step(0.4, PodHash12(float2(s, floor(len * 14.0))));
                    crack = saturate(crack);
                    col += float3(0.8, 0.85, 0.9) * crack * 0.9;
                    a = max(a, crack * 0.8);
                    float frost = saturate(1.0 - len / max(0.001, _Crack * 0.08));
                    col += float3(0.6, 0.65, 0.7) * frost * 0.5;
                    a = max(a, frost * 0.6);
                }

                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
