// Fundo da tela de início (pedido do usuário em 2026-11-18): céu preto em pixels grandes como na cutscene da cápsula,
// com estrelas em três camadas que deslizam devagar e cintilam, estrelas cadentes, um cometa de tempos em tempos, o sol
// eclipsado (disco preto, coroa respirando com o vento solar correndo para fora e erupções subindo da borda, alinhado
// ao último O do título) e Kairós na lateral esquerda, iluminado por trás, girando devagar, com nuvens soltas,
// relâmpagos lilases no lado escuro e uma lua pequena que passa na frente dele. Tudo calculado por célula de pixel (a
// tela dividida em ~270 linhas), com paleta em degraus e pontilhado Bayer, sem estado: cada coisa é função do relógio.
// Só o disco do eclipse é feito na resolução cheia, para encaixar no anel da letra. Usado numa RawImage em tela cheia
// (TitleSkyBackdrop), que passa o tamanho da tela, o eclipse (centro em pixels com y para cima e raio do anel) e o
// relógio sem escala. Prévia fora do Unity: scratchpad titulo/anim.py (mesmas funções).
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
            static const float3 k_Meteor[4] = { float3(0, 0, 0), float3(60, 70, 110), float3(150, 170, 220), float3(240, 245, 255) };
            static const float3 k_Comet[5] = { float3(0, 0, 0), float3(20, 40, 60), float3(60, 110, 140), float3(140, 200, 220), float3(230, 250, 255) };
            static const float3 k_Bolt[4] = { float3(0, 0, 0), float3(60, 50, 110), float3(150, 120, 230), float3(230, 220, 255) };
            static const float3 k_Moon[6] = { float3(10, 10, 14), float3(24, 22, 28), float3(46, 42, 48), float3(110, 90, 84),
                                             float3(220, 170, 130), float3(250, 220, 190) };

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

            int Step(float v, float d, int n) { return clamp((int)round(saturate(v) * n + d * 0.9), 0, n); }

            float SegDist(float2 q, float2 a, float2 b, out float t)
            {
                float2 v = b - a;
                t = saturate(dot(q - a, v) / max(dot(v, v), 1e-6));
                return length(q - (a + t * v));
            }

            // Uma camada de estrelas: o campo desliza para a esquerda e um pouco para cima, de pixel em pixel
            float3 Stars(float2 cell, float seed, float speed, float density, float dim)
            {
                float2 s = floor(cell + float2(_T * speed, -_T * speed * 0.18));
                float3 result = 0;
                [unroll] for (int n = 0; n < 5; n++)
                {
                    float2 o = n == 0 ? float2(0, 0) : n == 1 ? float2(1, 0) : n == 2 ? float2(-1, 0) : n == 3 ? float2(0, 1) : float2(0, -1);
                    float2 q = s + o;
                    if (Hash(q + float2(seed, 17.1)) <= 1 - density)
                        continue;
                    float b = pow(Hash(q + float2(seed + 3.7, 0)), 3);
                    if (n > 0 && b <= 0.82)
                        continue;
                    float pick = Hash(q + float2(seed + 9.3, 0));
                    float3 col = pick < 0.55 ? float3(235, 238, 255) : pick < 0.80 ? float3(170, 195, 255) :
                                 pick < 0.92 ? float3(255, 215, 170) : float3(160, 240, 240);
                    float rate = Hash(q + float2(seed + 5.5, 0));
                    float twinkle = 0.7 + 0.3 * sin(_T * (0.8 + 2.6 * rate) + rate * 40);
                    result = max(result, col * (0.25 + 0.75 * b) * twinkle * dim * (n == 0 ? 1 : 0.35));
                }
                return result;
            }

            // Estrela cadente: um evento por janela de tempo, sorteado pela janela
            float Meteor(float2 p, float chan, float k, float2 sky)
            {
                float period = chan < 0.5 ? 4.1 : 6.7, dur = chan < 0.5 ? 0.8 : 0.65;
                float tt = _T + chan * 1.9;
                float slot = floor(tt / period);
                float u = (tt - slot * period) / dur;
                if (u > 1 || Hash(float2(slot, 50 + chan)) < 0.25)
                    return 0;
                float2 start = float2((0.15 + 0.7 * Hash(float2(slot, 1 + chan * 7))) * sky.x,
                                      (0.55 + 0.4 * Hash(float2(slot, 2 + chan * 7))) * sky.y);
                float ang = radians(200 + 50 * Hash(float2(slot, 3 + chan * 7)));
                float len = (60 + 60 * Hash(float2(slot, 4 + chan * 7))) * k;
                float2 dir = float2(cos(ang), sin(ang));
                float2 head = start + dir * len * u * 1.6;
                float2 tail = head - dir * len * 0.35 * min(1, u * 4);
                float t;
                float d = SegDist(p, tail, head, t);
                return d < 0.75 ? pow(t, 1.5) * pow(1 - u, 0.7) : 0;
            }

            // Cometa: cruza a tela a cada 38 s, com a cauda para longe do sol
            float Comet(float2 p, float2 e, float k, float2 sky)
            {
                float period = 38;
                float slot = floor(_T / period);
                float u = (_T - slot * period) / period;
                if (u > 0.75)
                    return 0;
                u /= 0.75;
                float2 head = float2((1.05 - 1.2 * u) * sky.x, (0.70 + 0.2 * Hash(float2(slot, 80))) * sky.y - 0.08 * sky.y * u);
                float2 td = normalize(head - e);
                float2 v = p - head;
                float along = dot(v, td);
                float perp = abs(dot(v, float2(-td.y, td.x)));
                float L = 70 * k;
                float width = 0.8 + along / L * 6;
                float tailV = along > 0 && along < L ? saturate(1 - perp / width) * pow(saturate(1 - along / L), 1.3) : 0;
                tailV *= 0.55 + 0.45 * Noise(float2(along / 6 - _T * 2, perp / 3));
                float headV = saturate(1.6 - length(v) / 1.4);
                return max(tailV * 0.8, headV);
            }

            // Erupções: arcos que sobem da borda do sol e se desfazem, em dois ritmos
            float Prominences(float dE, float ang, float rd)
            {
                float best = 0;
                [unroll] for (int c = 0; c < 2; c++)
                {
                    float period = c == 0 ? 5.3 : 8.9;
                    float tt = _T + c * 2.4;
                    float slot = floor(tt / period);
                    float u = (tt - slot * period) / (period * 0.8);
                    if (u > 1)
                        continue;
                    float a = Hash(float2(slot, 120 + c)) * 6.2831853;
                    float w = 0.18 + 0.14 * Hash(float2(slot, 130 + c));
                    float hmax = rd * (0.55 + 0.6 * Hash(float2(slot, 140 + c)));
                    float grow = min(1, u / 0.45), fade = 1 - max(0, (u - 0.55) / 0.45);
                    float da = atan2(sin(ang - a), cos(ang - a));
                    float x = da / w;
                    if (abs(x) >= 1)
                        continue;
                    float height = hmax * grow * sqrt(saturate(1 - x * x));
                    float r = dE - rd;
                    float thick = 0.9 + 0.6 * (1 - abs(x));
                    if (abs(r - height) < thick && r > -0.5)
                        best = max(best, 0.9 * fade);
                    else if (r > 0 && r < height)
                        best = max(best, 0.35 * fade);
                }
                return best;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 px = i.uv * _Screen.xy;
                float s = max(1, round(_Screen.y / 270));
                float2 cell = floor(px / s);
                float2 p = cell + 0.5;
                float2 sky = _Screen.xy / s;
                float k = sky.y / 270;
                float dither = Dither(cell);

                float2 e = _Eclipse.xy / s;
                float rd = max(_Eclipse.z, 1) / s;

                // Fundo quase preto, um pouco mais quente perto do sol
                float neb = Fbm(p / 64), neb2 = Fbm(p / 24 + 40);
                float dE = length(p - e);
                float baseV = 0.10 + 0.55 * neb * (0.4 + 0.6 * neb2) + 0.35 * exp(-dE / (110 * k));
                float3 col = k_Sky[Step(baseV * 0.55, dither, 4)];

                // Estrelas em três camadas (as de longe fracas e lentas)
                col = max(col, Stars(cell, 0, 0.35 * k, 0.0022, 0.55));
                col = max(col, Stars(cell, 311, 0.8 * k, 0.0016, 0.8));
                col = max(col, Stars(cell, 733, 1.6 * k, 0.0009, 1.0));

                float comet = Comet(p, e, k, sky);
                if (comet > 0.04)
                    col = max(col, k_Comet[Step(comet, dither, 4)]);
                float meteor = max(Meteor(p, 0, k, sky), Meteor(p, 1, k, sky));
                if (meteor > 0.03)
                    col = max(col, k_Meteor[Step(meteor, dither, 3)]);

                // Coroa: raios girando bem devagar, respirando, com manchas correndo para fora; e as erupções
                if (_Eclipse.z > 0)
                {
                    float angRaw = atan2(p.y - e.y, p.x - e.x);
                    float ang = angRaw + _T * 0.004;
                    float rays = 0.5 * sin(ang * 5 + 1.3) + 0.8 * sin(ang * 9 + 4.1) + 0.6 * sin(ang * 14 + 2.2) +
                                 0.45 * sin(ang * 23 + 5.0) + 0.35 * sin(ang * 37 + 0.7) + 0.25 * sin(ang * 61 + 3.3);
                    rays = pow(saturate(rays / 2.95 * 0.8 + 0.5), 2.2);
                    float breath = 1 + 0.05 * sin(_T * 0.6);
                    float outD = max(dE - rd, 0);
                    float flow = Fbm(float2(ang * 9, outD / rd * 2.2 - _T * 0.9));
                    float corona = exp(-outD / (rd * 0.18 * breath)) * 0.95 +
                                   exp(-outD / (rd * (0.35 + 1.5 * rays) * (0.7 + 0.6 * flow) * breath)) * 0.55 +
                                   exp(-outD / (rd * 3.0)) * 0.12;
                    corona = max(corona, Prominences(dE, angRaw, rd));
                    corona *= dE > rd * 0.95 ? 1 : 0;
                    col = max(col, k_Corona[Step(corona, dither, 6)]);
                }

                // Kairós, à esquerda, iluminado por trás pelo eclipse
                float pr = 320 * k;
                float2 pc = float2(-220, -50) * k;
                float2 nq = (p - pc) / pr;
                float rr = dot(nq, nq);
                float3 lv = normalize(float3(e - pc, -1.9 * pr));
                float edge = sqrt(rr);
                bool inside = rr < 1;
                bool atmo = !inside && edge < 1 + 7 / pr;
                if (inside)
                {
                    float nz = sqrt(1 - rr);
                    float dif = saturate(dot(float3(nq, nz), lv));
                    float lon = atan2(nq.x, max(nz, 1e-4)) - _T * 0.012;
                    float lat = asin(clamp(nq.y, -1, 1));
                    float2 q = float2(lon, lat) * pr;
                    float bands = Fbm(q / 40) * 0.6 + 0.4 * (0.5 + 0.5 * sin((lat + 0.15 * sin(lon * 2)) * pr / 8.4 + Fbm(q / 18) * 6));
                    // nuvens soltas, mais rápidas que o giro
                    float cl = Fbm(float2((q.x - _T * 0.035 * pr) / 26, q.y / 16));
                    float clouds = saturate((cl - 0.52) * 3.0);
                    float surf = 0.22 + 0.42 * bands + 0.16 * clouds + 1.9 * pow(dif, 1.8) * (1 + 0.35 * clouds);
                    col = k_Planet[Step(surf / 1.6, dither, 7)];
                    if (Hash(floor(q) + 71.3) > 0.993 && dif < 0.05 && bands > 0.45 && clouds < 0.3)
                        col = float3(150, 105, 220);
                    // relâmpagos: regiões do lado escuro que piscam em instantes sorteados
                    float2 rc = floor(q / 14);
                    float rate = Hash(rc + float2(5.1, 0));
                    float slot = floor(_T * 3 + rate * 10);
                    if (Hash(rc + float2(slot * 7.0, 2.3)) > 0.975 && dif < 0.15)
                    {
                        float2 f = q / 14 - rc - 0.5;
                        float bolt = saturate(1 - length(f) * 2.6) * (0.6 + 0.4 * cl) * (0.5 + 0.5 * sin(_T * 60 + rate * 30));
                        if (bolt > 0.05)
                            col = max(col, k_Bolt[Step(bolt, dither, 3)]);
                    }
                    float rimDir = saturate(dot(normalize(nq), normalize(lv.xy)));
                    if (edge > 1 - 2.5 / pr)
                        col = max(col, float3(40, 60, 80) * (0.3 + 1.2 * rimDir * rimDir));
                }
                else if (atmo)
                {
                    float rimDir = saturate(dot(normalize(nq), normalize(lv.xy)));
                    float a = exp(-(edge - 1) * pr / 2.2);
                    col = max(col, k_Atmo[Step(a * (0.35 + 0.65 * rimDir * rimDir), dither, 4)]);
                }

                // Lua pequena em órbita inclinada; na metade de trás some atrás do planeta
                float th = _T * (6.2831853 / 45.0) - 0.9;
                float orb = 1.25 * pr;
                float2 axis = float2(0.94, 0.34);
                float2 moonC = pc + orb * cos(th) * axis + orb * sin(th) * 0.12 * float2(-axis.y, axis.x);
                float mr = 7.5 * k;
                float2 dm = (p - moonC) / mr;
                float mrr = dot(dm, dm);
                if (mrr < 1 && (sin(th) > 0 || !(inside || atmo)))
                {
                    float mz = sqrt(1 - mrr);
                    float3 ml = normalize(float3(e - moonC, -1.2 * pr));
                    float md = saturate(dot(float3(dm, mz), ml));
                    float crater = Fbm(dm * 2 + float2(9, 0));
                    col = k_Moon[Step(0.22 + 0.30 * crater + 1.6 * pow(md, 1.3), dither, 5)];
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
