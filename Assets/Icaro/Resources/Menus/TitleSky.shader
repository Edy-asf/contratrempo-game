// Fundo da tela de início (pedido do usuário em 2026-11-18): céu em pixels grandes como na cutscene da cápsula,
// com nebulosa escura pontilhada, estrelas cintilando, o sol eclipsado (disco preto e coroa respirando, alinhado ao
// último O do título) e Kairós na lateral esquerda, iluminado por trás e girando devagar. Tudo calculado por célula
// de pixel (a tela dividida em ~270 linhas), com paleta em degraus e pontilhado Bayer; só o disco do eclipse é feito
// na resolução cheia, para encaixar no anel da letra. Usado numa RawImage em tela cheia (TitleSkyBackdrop), que
// passa o tamanho da tela, o eclipse (centro em pixels com y para cima e raio do anel) e o relógio sem escala.
Shader "Icaro/TitleSky"
{
    Properties
    {
        [PerRendererData] _MainTex ("Textura", 2D) = "white" {}
        _Screen ("Tela (px)", Vector) = (1920, 1080, 0, 0)
        _Eclipse ("Eclipse (x, y, raio do anel)", Vector) = (1500, 540, 52, 0)
        _T ("Relógio", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            float4 _Screen;
            float4 _Eclipse;
            float _T;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            static const float k_Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            static const float3 k_Sky[5] = { float3(4, 5, 12), float3(8, 8, 20), float3(14, 11, 30), float3(24, 14, 40), float3(38, 18, 48) };
            static const float3 k_Corona[7] = { float3(0, 0, 0), float3(46, 14, 50), float3(110, 26, 52), float3(196, 72, 44),
                                               float3(250, 150, 88), float3(255, 222, 180), float3(255, 248, 236) };
            static const float3 k_Planet[8] = { float3(6, 9, 14), float3(11, 18, 25), float3(17, 29, 38), float3(26, 42, 54),
                                               float3(52, 58, 70), float3(130, 86, 74), float3(214, 136, 88), float3(250, 196, 140) };
            static const float3 k_Atmo[5] = { float3(0, 0, 0), float3(18, 34, 56), float3(40, 70, 100), float3(90, 70, 80), float3(200, 120, 80) };

            // Sorteio por inteiro (pcg2d), sem período visível; o anterior (frac de p * constantes) repetia a cada 50
            // colunas e 100 linhas e duplicava as estrelas pela tela. Entradas com fração (p + 17.1) viram outro inteiro.
            float Hash(float2 p)
            {
                uint2 v = uint2(int2(floor(p * 16 + 0.5)) + 1048576);
                v = v * 1664525u + 1013904223u;
                v.x += v.y * 1664525u;
                v.y += v.x * 1664525u;
                v ^= v >> 16u;
                v.x += v.y * 1664525u;
                v.y += v.x * 1664525u;
                v ^= v >> 16u;
                return (v.x & 0xFFFFFFu) / 16777216.0;
            }

            float Noise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 x)
            {
                float t = 0, amp = 1, total = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    t += Noise(x) * amp;
                    total += amp;
                    amp *= 0.5;
                    x = x * 2.03 + 17.1;
                }
                return t / total;
            }

            float Dither(float2 cell)
            {
                int ix = (int)fmod(cell.x, 4), iy = (int)fmod(cell.y, 4);
                return k_Bayer[ix + iy * 4] / 16.0 - 0.5;
            }

            float3 RampSky(float v, float d) { int i = clamp((int)round(saturate(v) * 4 + d * 0.9), 0, 4); return k_Sky[i]; }
            float3 RampCorona(float v, float d) { int i = clamp((int)round(saturate(v) * 6 + d * 0.9), 0, 6); return k_Corona[i]; }
            float3 RampPlanet(float v, float d) { int i = clamp((int)round(saturate(v) * 7 + d * 0.9), 0, 7); return k_Planet[i]; }
            float3 RampAtmo(float v, float d) { int i = clamp((int)round(saturate(v) * 4 + d * 0.9), 0, 4); return k_Atmo[i]; }

            // Estrela da célula: cor x brilho em rgb, brilho bruto em a (0 = sem estrela)
            float4 Star(float2 cell)
            {
                float h = Hash(cell + 17.1);
                if (h < 0.996)
                    return 0;
                float b = pow(Hash(cell + 3.7), 3);
                float pick = Hash(cell + 9.3);
                float3 col = pick < 0.55 ? float3(235, 238, 255) : pick < 0.80 ? float3(170, 195, 255) :
                             pick < 0.92 ? float3(255, 215, 170) : float3(160, 240, 240);
                float rate = Hash(cell + 5.5);
                float twinkle = 0.7 + 0.3 * sin(_T * (0.8 + 2.6 * rate) + rate * 40);
                return float4(col * (0.25 + 0.75 * b) * twinkle, b);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 px = i.uv * _Screen.xy;
                float s = max(1, round(_Screen.y / 270));
                float2 cell = floor(px / s);
                float2 p = cell + 0.5;
                float k = _Screen.y / s / 270;
                float dither = Dither(cell);

                float2 e = _Eclipse.xy / s;
                float rd = max(_Eclipse.z, 1) / s;

                // Nebulosa escura, mais quente perto do sol
                float neb = Fbm(p / 64), neb2 = Fbm(p / 24 + 40);
                float dE = length(p - e);
                float baseV = 0.10 + 0.55 * neb * (0.4 + 0.6 * neb2) + 0.35 * exp(-dE / (110 * k));
                float3 col = RampSky(baseV * 0.55, dither);

                // Estrelas (as fortes com uma cruz)
                float4 star = Star(cell);
                col = max(col, star.rgb);
                float4 n0 = Star(cell + float2(1, 0)), n1 = Star(cell - float2(1, 0));
                float4 n2 = Star(cell + float2(0, 1)), n3 = Star(cell - float2(0, 1));
                if (n0.a > 0.82) col = max(col, n0.rgb * 0.35);
                if (n1.a > 0.82) col = max(col, n1.rgb * 0.35);
                if (n2.a > 0.82) col = max(col, n2.rgb * 0.35);
                if (n3.a > 0.82) col = max(col, n3.rgb * 0.35);

                // Coroa do eclipse: raios girando bem devagar e respirando
                if (_Eclipse.z > 0)
                {
                    float ang = atan2(p.y - e.y, p.x - e.x) + _T * 0.004;
                    float rays = 0.5 * sin(ang * 5 + 1.3) + 0.8 * sin(ang * 9 + 4.1) + 0.6 * sin(ang * 14 + 2.2) +
                                 0.45 * sin(ang * 23 + 5.0) + 0.35 * sin(ang * 37 + 0.7) + 0.25 * sin(ang * 61 + 3.3);
                    rays = pow(saturate(rays / 2.95 * 0.8 + 0.5), 2.2);
                    float breath = 1 + 0.05 * sin(_T * 0.6);
                    float fine = Fbm(p / 6 + float2(_T * 0.05, 0));
                    float outD = max(dE - rd, 0);
                    float corona = exp(-outD / (rd * 0.18 * breath)) * 0.95 +
                                   exp(-outD / (rd * (0.35 + 1.5 * rays) * (0.8 + 0.4 * fine) * breath)) * 0.55 +
                                   exp(-outD / (rd * 3.0)) * 0.12;
                    corona *= dE > rd * 0.95 ? 1 : 0;
                    col = max(col, RampCorona(corona, dither));
                }

                // Kairós, à esquerda, iluminado por trás pelo eclipse
                float pr = 320 * k;
                float2 pc = float2(-220, -50) * k;
                float2 nq = (p - pc) / pr;
                float rr = dot(nq, nq);
                float3 lv = normalize(float3(e - pc, -1.9 * pr));
                float edge = sqrt(rr);
                if (rr < 1)
                {
                    float nz = sqrt(1 - rr);
                    float dif = saturate(dot(float3(nq, nz), lv));
                    float lon = atan2(nq.x, nz) - _T * 0.012;
                    float lat = asin(clamp(nq.y, -1, 1));
                    float2 q = float2(lon, lat) * pr;
                    float bands = Fbm(q / 40) * 0.6 + 0.4 * (0.5 + 0.5 * sin((lat + 0.15 * sin(lon * 2)) * pr / 8.4 + Fbm(q / 18) * 6));
                    float surf = 0.22 + 0.42 * bands + 1.9 * pow(dif, 1.8);
                    col = RampPlanet(surf / 1.6, dither);
                    if (Hash(floor(q) + 71.3) > 0.993 && dif < 0.05 && bands > 0.45)
                        col = float3(150, 105, 220);
                    float rimDir = saturate(dot(normalize(nq), normalize(lv.xy)));
                    if (edge > 1 - 2.5 / pr)
                        col = max(col, float3(40, 60, 80) * (0.3 + 1.2 * rimDir * rimDir));
                }
                else if (edge < 1 + 7 / pr)
                {
                    float rimDir = saturate(dot(normalize(nq), normalize(lv.xy)));
                    float a = exp(-(edge - 1) * pr / 2.2);
                    col = max(col, RampAtmo(a * (0.35 + 0.65 * rimDir * rimDir), dither));
                }

                // Disco do eclipse em resolução cheia, dentro do anel do O
                if (_Eclipse.z > 0 && length(px - _Eclipse.xy) < _Eclipse.z - 1)
                    col = float3(3, 3, 7);

                col /= 255;
                #ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
                #endif
                return fixed4(col * i.color.rgb, i.color.a);
            }
            ENDCG
        }
    }
}
