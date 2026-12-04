// Névoa dentro da fenda do Bosque (pedido do usuário em 2026-11-21: a fenda da passagem da sala 2 para a 3 tão funda
// que não se vê o fundo, com névoa embaixo). Camadas deitadas empilhadas dentro da fenda, na cor da névoa da cena
// (unity_FogColor, então acompanha o bioma e as transições), cada uma com manchas de ruído que derivam devagar e a beira
// sumindo perto das paredes (UV0.x = 0 numa parede e 1 na outra); as de baixo mais densas, a última opaca. Para com o
// relógio do mundo (o tempo congelado).
Shader "Icaro/ChasmMist"
{
    Properties
    {
        _Density("Densidade", Range(0, 1)) = 0.35
        _Patchy("Manchas", Range(0, 1)) = 0.5
        _Scale("Tamanho das manchas (m)", Float) = 24
        _Drift("Deriva (m/s)", Float) = 0.6
        _Tint("Tom sobre a cor da névoa", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Density, _Patchy, _Scale, _Drift;
                float4 _Tint;
            CBUFFER_END

            float _IcaroWorldTime;
            float _IcaroWorldClockOn;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float density : TEXCOORD2;
            };

            float Clock() { return lerp(_Time.y, _IcaroWorldTime, _IcaroWorldClockOn); }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.density = input.color.a;   // densidade da camada (a de baixo, 1)
                return o;
            }

            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = Clock();
                float2 p = i.positionWS.xz / max(_Scale, 0.5);
                float2 drift = float2(0.8, 0.6) * t * _Drift / max(_Scale, 0.5);
                float n = Noise(p + drift) * 0.6 + Noise(p * 2.3 - drift * 1.7 + 9.1) * 0.4;
                float edge = smoothstep(0, 0.18, i.uv.x) * smoothstep(0, 0.18, 1 - i.uv.x);
                float alpha = i.density >= 0.999
                    ? 1
                    : saturate(i.density * _Density * 2.2 * lerp(1, n * 1.6, _Patchy)) * edge;
                return half4(unity_FogColor.rgb * _Tint.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
