// Barreira de areia da sala da ampulheta (ArenaDome com RoomObjective.DomeStyle "Areia"; pedido do usuário em
// 2026-11-23: "uma barreira visível, como a que a gente já tem, só que diferente"). Mesma malha e mesmas propriedades
// do Icaro/ArenaDome (UV0 em metros: u ao longo da volta, v do chão para cima), mas no lugar dos hexágonos: um vidro
// lilás fraco com fios de areia âmbar caindo, em pixels de 16 px/m como as texturas do cenário. Sempre visível
// (_Always) para o jogador ver que não passa; perto dele, nas ondulações e na subida (_Reveal, _Sweep) acende mais.
// Longe, onde os pixels ficam menores que a tela, os fios viram a média (sem cintilar). _Dissolve apaga em blocos de
// 0,5 m com a borda acesa, para o estilhaço.
Shader "Icaro/SandBarrier"
{
    Properties
    {
        [HDR] _Color("Vidro", Color) = (0.55, 0.3, 1.2, 1)
        [HDR] _SandColor("Areia", Color) = (1.6, 1.0, 0.45, 1)
        _Fill("Vidro sempre aceso", Range(0, 1)) = 0.06
        _Always("Visível sempre", Range(0, 1)) = 0.55
        _StreamWidth("Largura do fio (m)", Float) = 0.25
        _StreamShare("Fios com areia", Range(0, 1)) = 0.45
        _FallSpeed("Queda (m/s)", Float) = 2.2
        _FadeStart("Começa a apagar (m)", Float) = 30
        _FadeEnd("Apagado (m)", Float) = 50
        _Reveal("Revelado", Range(0, 1)) = 0
        _Sweep("Subida", Range(0, 1.2)) = 1.2
        _RevealRadius("Raio perto do jogador (m)", Float) = 9
        _PlayerPos("Jogador", Vector) = (0, -1000, 0, 0)
        _RippleSpeed("Velocidade da ondulação", Float) = 7
        _Dissolve("Dissolver", Range(0, 1)) = 0
        _Ripple0("Ondulação 0", Vector) = (0, 0, 0, -100)
        _Ripple1("Ondulação 1", Vector) = (0, 0, 0, -100)
        _Ripple2("Ondulação 2", Vector) = (0, 0, 0, -100)
        _Ripple3("Ondulação 3", Vector) = (0, 0, 0, -100)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Barreira"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _SandColor;
                float _Fill;
                float _Always;
                float _StreamWidth;
                float _StreamShare;
                float _FallSpeed;
                float _FadeStart;
                float _FadeEnd;
                float _Reveal;
                float _Sweep;
                float _RevealRadius;
                float4 _PlayerPos;
                float _RippleSpeed;
                float _Dissolve;
                float4 _Ripple0;
                float4 _Ripple1;
                float4 _Ripple2;
                float4 _Ripple3;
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
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Ripple(float4 ripple, float3 positionWS)
            {
                float t = _Time.y - ripple.w;
                if (t < 0.0 || t > 1.2)
                    return 0.0;
                float d = distance(positionWS, ripple.xyz);
                float ring = exp(-abs(d - t * _RippleSpeed) * 2.5);
                float core = exp(-d * 1.2) * saturate(1.0 - t * 3.0) * 2.0;
                return (ring + core) * (1.0 - t / 1.2);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Pixel de 1/16 m (o centro dele), como as texturas do cenário
                float2 texel = floor(input.uv * 16.0);
                float2 q = (texel + 0.5) / 16.0;

                // Quantos pixels da tela cabem num pixel da barreira: abaixo de ~1,5 os fios viram a média
                float screen = 1.0 / max(max(fwidth(input.uv.x), fwidth(input.uv.y)) * 16.0, 1e-5);
                float legible = saturate((screen - 0.8) / 1.5);

                // Fios de areia caindo: colunas de _StreamWidth, cada uma com a própria velocidade e trechos cheios
                float column = floor(q.x / max(_StreamWidth, 0.0625));
                float h0 = Hash(float2(column, 1.7));
                float h1 = Hash(float2(column, 9.3));
                float h2 = Hash(float2(column, 23.1));
                float active = step(h0, _StreamShare);
                float speed = _FallSpeed * (0.6 + 0.9 * h1);
                float span = 1.5 + 3.5 * h2;
                float phase = frac((q.y + _Time.y * speed) / span + h1 * 7.0);
                float head = step(phase, 0.06);
                float body = step(phase, 0.32);
                float grains = active * (body * 0.55 + head * 0.9);
                // Grãos soltos entre os fios
                float sparkleCell = Hash(texel + floor(_Time.y * 6.0));
                float sparkle = step(0.992, sparkleCell);
                float sand = lerp(_StreamShare * 0.3, grains + sparkle, legible);

                // Dissolve em blocos de 0,5 m; a borda que ainda resta brilha
                float block = Hash(floor(input.uv * 2.0) + 3.1);
                if (block < _Dissolve)
                    discard;
                float dissolveEdge = saturate(1.0 - (block - _Dissolve) * 8.0) * step(0.001, _Dissolve);

                // Revelado de baixo para cima, com a faixa clara na frente da subida; sempre um pouco visível
                float height = saturate(input.uv.y / max(_FadeEnd, 0.01));
                float sweep = step(height, _Sweep);
                float front = exp(-abs(height - _Sweep) * 30.0) * step(_Sweep, 1.05);
                float visible = max(_Always * sweep, _Reveal * (sweep + front * 2.0));

                float near = saturate(1.0 - distance(input.positionWS, _PlayerPos.xyz) / max(_RevealRadius, 0.01));
                visible = max(visible, near * near * 1.4);

                visible += Ripple(_Ripple0, input.positionWS) + Ripple(_Ripple1, input.positionWS)
                         + Ripple(_Ripple2, input.positionWS) + Ripple(_Ripple3, input.positionWS);

                visible *= 1.0 - smoothstep(_FadeStart, _FadeEnd, input.uv.y);

                float3 color = _Color.rgb * (_Fill + dissolveEdge * 1.5) + _SandColor.rgb * sand * 0.6;
                return half4(color * visible, 1.0);
            }
            ENDHLSL
        }
    }
}
