// Cutscene da cápsula: a floresta de Kairós vista de cima, chegando. Copas em células de Voronoi (domo claro no meio,
// vão escuro entre elas), variação de tom por copa e manchas grandes de clareira e rio, pontos de bioluminescência
// ciano e âmbar no meio de algumas copas e miúdos entre elas, luar e névoa pela distância. Longe (copas menores que
// um pixel), o detalhe vira a cor média, para não cintilar.
Shader "Icaro/PodGround"
{
    Properties
    {
        _CrownSize("Tamanho da copa (m)", Float) = 7
        _MoonDir("Direção do luar (objeto)", Vector) = (0.3, 0.8, 0.4, 0)
        _Fog("Névoa", Color) = (0.08, 0.06, 0.13, 1)
        _FogDensity("Densidade da névoa", Float) = 0.0009
        _Brightness("Brilho", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PodNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _CrownSize;
                float4 _MoonDir;
                half4 _Fog;
                float _FogDensity;
                float _Brightness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionOS.xz;
                float2 g = p / _CrownSize;
                float2 i = floor(g), f = frac(g);
                float d1 = 8.0, d2 = 8.0;
                float2 id = 0, toCenter = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 r = o + 0.1 + 0.8 * PodHash22(i + o) - f;
                    float d = dot(r, r);
                    if (d < d1) { d2 = d1; d1 = d; id = i + o; toCenter = r; }
                    else if (d < d2) d2 = d;
                }

                float crown = sqrt(d1);
                float gap = sqrt(d2) - crown;
                float h = PodHash12(id);
                float3 base = lerp(float3(0.02, 0.065, 0.065), float3(0.07, 0.15, 0.11), h);
                base = lerp(base, float3(0.05, 0.07, 0.12), step(0.85, PodHash12(id + 3.0)) * 0.6);
                // domo da copa iluminado pelo luar: normal falsa a partir do centro
                float3 n = normalize(float3(-toCenter.x, 1.2 - crown, -toCenter.y));
                float moon = saturate(dot(n, normalize(_MoonDir.xyz)));
                float3 col = base * (0.35 + 1.1 * moon) * (0.4 + 0.6 * saturate(1.0 - crown * 1.1));
                col *= lerp(0.2, 1.0, smoothstep(0.02, 0.12, gap));

                // bioluminescência
                float glow = step(0.9, h) * saturate(1.0 - crown / 0.28);
                float3 bio = lerp(float3(0.25, 0.95, 1.0), float3(1.0, 0.66, 0.2), step(0.96, h));
                col += bio * glow * 1.6;
                float2 sg = p / 1.7;
                float2 sc = floor(sg);
                float speck = step(0.985, PodHash12(sc)) * saturate(1.0 - length(frac(sg) - 0.5) * 3.0);
                col += float3(0.3, 0.9, 1.0) * speck * 0.8;

                // escala grande: clareiras e rios
                float big = PodFbm2(p / 260.0);
                col *= lerp(0.55, 1.15, big);
                float river = abs(PodFbm2(p / 520.0 + 11.0) - 0.5);
                float water = 1.0 - smoothstep(0.012, 0.022, river);
                col = lerp(col, float3(0.02, 0.04, 0.07) + float3(0.1, 0.14, 0.2) * moon * 0.3, water);

                // longe, a média (sem cintilar)
                float px = fwidth(g.x) + fwidth(g.y);
                float3 average = float3(0.035, 0.08, 0.075) * lerp(0.55, 1.15, big);
                col = lerp(col, average, saturate((px - 0.35) * 2.0));

                float dist = length(input.positionWS - _WorldSpaceCameraPos);
                float fog = 1.0 - exp(-dist * _FogDensity);
                col = lerp(col * _Brightness, _Fog.rgb, fog);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
