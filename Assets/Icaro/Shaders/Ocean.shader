// Mar do Arquipélago (pedido do usuário em 2026-11-17: bem mais realista, com movimento da brisa). Uma malha em grade
// densa perto da câmera (OceanSurface) acompanha quem desenha; aqui ela é posta na altura do objeto e deslocada por
// ondas de Gerstner (seis ondas em volta da direção do vento, a altura somem com a distância). Por pixel: as mesmas
// ondas dão a normal, mais quatro oitavas de ruído com derivadas correndo com o vento (as marolas da brisa, que somem
// quando ficam menores que um pixel). Luz: Fresnel com o reflexo do céu (as cores vêm do céu da cena pelo OceanSurface,
// sem sonda de reflexo), brilho do luar com faíscas, corpo da água mais claro no raso e nas cristas, espuma nas cristas
// e na beira de tudo que sai da água (pela profundidade da cena), transparência no raso e a névoa da cena.
// Segue o relógio do mundo (KairosClock): para com o tempo congelado. Nas zonas de água parada (OceanCalmZone: o pátio
// do Palácio Afogado e a bacia do Santuário) as ondas, as marolas, as faíscas e a espuma somem.
Shader "Icaro/Ocean"
{
    Properties
    {
        [Header(Cor)]
        _Deep("Água funda", Color) = (0.015, 0.075, 0.085, 1)
        _Shallow("Água rasa", Color) = (0.06, 0.32, 0.30, 1)
        _Scatter("Luz atravessando as cristas", Color) = (0.10, 0.45, 0.38, 1)
        _Foam("Espuma", Color) = (0.70, 0.88, 0.86, 1)
        _DepthFade("Profundidade da cor funda (m)", Float) = 6
        _ClearDepth("Profundidade transparente (m)", Float) = 2.2
        _Alpha("Opacidade no fundo", Range(0, 1)) = 0.96

        [Header(Ondas)]
        _WindAngle("Direção do vento (graus)", Float) = 35
        _WaveHeight("Altura das ondas", Range(0, 2)) = 0.6
        _WaveLength("Comprimento das ondas", Range(0.3, 3)) = 1
        _WaveSpeed("Velocidade das ondas", Range(0, 3)) = 1
        _WaveFade("Distância onde as ondas somem (m)", Float) = 450

        [Header(Marolas da brisa)]
        _RippleScale("Tamanho das marolas (m)", Float) = 2.4
        _RippleStrength("Força das marolas", Range(0, 2)) = 0.55
        _RippleSpeed("Velocidade das marolas", Range(0, 4)) = 1.2

        [Header(Luz)]
        _ReflectStrength("Reflexo do céu", Range(0, 2)) = 1
        _SkyBoost("Claridade do reflexo", Range(0, 4)) = 1.4
        _SpecPower("Brilho do luar (nitidez)", Float) = 900
        _SpecStrength("Brilho do luar (força)", Range(0, 20)) = 6
        _Sheen("Brilho largo do luar", Range(0, 2)) = 0.35
        _Sparkle("Faíscas", Range(0, 4)) = 1.2
        _AuroraReflect("Reflexo da aurora", Range(0, 2)) = 0.35

        [Header(Espuma)]
        _ShoreFoam("Espuma na beira (m)", Float) = 1.4
        _CrestFoam("Espuma nas cristas", Range(0, 2)) = 0.6

        [Header(Estilo)]
        [Toggle] _PixelSnap("Pixels do mundo (16 px por m)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Shallow, _Scatter, _Foam;
                float _DepthFade, _ClearDepth, _Alpha;
                float _WindAngle, _WaveHeight, _WaveLength, _WaveSpeed, _WaveFade;
                float _RippleScale, _RippleStrength, _RippleSpeed;
                float _ReflectStrength, _SkyBoost, _SpecPower, _SpecStrength, _Sheen, _Sparkle, _AuroraReflect;
                float _ShoreFoam, _CrestFoam, _PixelSnap;
            CBUFFER_END

            // Céu da cena (OceanSurface, a cada quadro)
            float4 _OceanSkyHorizon, _OceanSkyMid, _OceanSkyTop, _OceanAurora;
            float _OceanUseDepth;
            // Água parada (OceanCalmZone): xy centro, zw meio lado; eixo: xy direção do x local, z faixa de transição
            float4 _OceanCalm[8];
            float4 _OceanCalmAxis[8];
            float _OceanCalmCount;

            float _IcaroWorldTime;
            float _IcaroWorldClockOn;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 flat : TEXCOORD1;      // posição antes das ondas (onde a normal é calculada)
                float height : TEXCOORD2;     // altura da onda no vértice (cristas)
                float4 screen : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            float Clock() { return lerp(_Time.y, _IcaroWorldTime, _IcaroWorldClockOn); }

            // 1 dentro de uma zona de água parada, 0 longe de todas
            float Calm(float2 p)
            {
                float calm = 0;
                [loop]
                for (int k = 0; k < 8; k++)
                {
                    if (k >= (int)_OceanCalmCount)
                        break;
                    float2 d = p - _OceanCalm[k].xy;
                    float2 ax = _OceanCalmAxis[k].xy;
                    float2 local = abs(float2(dot(d, ax), dot(d, float2(-ax.y, ax.x)))) - _OceanCalm[k].zw;
                    float outside = length(max(local, 0));
                    calm = max(calm, 1 - saturate(outside / _OceanCalmAxis[k].z));
                }
                return calm;
            }

            // Uma onda de Gerstner: direção pelo ângulo em volta do vento, comprimento (m), inclinação
            void Wave(float2 p, float angle, float length, float steep, float t, float spacing, inout float3 offset,
                inout float3 tangent, inout float3 binormal)
            {
                float a = radians(_WindAngle + angle);
                float2 d = float2(cos(a), sin(a));
                length *= _WaveLength;
                float k = 6.2831853 / length;
                float c = sqrt(9.8 / k) * _WaveSpeed;
                float f = k * (dot(d, p) - c * t);
                // Some quando a grade (ou o pixel) fica grossa demais para ela: sem serrilhado nem cintilar de longe
                steep *= saturate(length / max(spacing * 5, 1e-3) - 1);
                float amp = steep / k * _WaveHeight * 0.25;
                float s = sin(f), co = cos(f);
                offset += float3(d.x * amp * co, amp * s, d.y * amp * co);
                float st = steep * _WaveHeight * 0.25;
                tangent += float3(-d.x * d.x * st * s, d.x * st * co, -d.x * d.y * st * s);
                binormal += float3(-d.x * d.y * st * s, d.y * st * co, -d.y * d.y * st * s);
            }

            void Waves(float2 p, float fade, float spacing, out float3 offset, out float3 normal)
            {
                float t = Clock();
                offset = 0;
                float3 tangent = float3(1, 0, 0), binormal = float3(0, 0, 1);
                float3 o = 0, tg = 0, bn = 0;
                Wave(p, 0, 31, 0.22, t, spacing, o, tg, bn);
                Wave(p, 28, 17.5, 0.2, t, spacing, o, tg, bn);
                Wave(p, -34, 11.3, 0.18, t, spacing, o, tg, bn);
                Wave(p, 61, 6.9, 0.15, t, spacing, o, tg, bn);
                Wave(p, -72, 4.3, 0.12, t, spacing, o, tg, bn);
                Wave(p, 12, 2.7, 0.1, t, spacing, o, tg, bn);
                offset = o * fade;
                tangent += tg * fade;
                binormal += bn * fade;
                normal = normalize(cross(binormal, tangent));
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                // A grade (anéis em volta do centro) acompanha a câmera no plano, na altura do objeto
                float level = UNITY_MATRIX_M._m13;
                float2 p = input.positionOS.xz + _WorldSpaceCameraPos.xz;
                float dist = length(input.positionOS.xz);
                float fade = saturate(1 - dist / max(_WaveFade, 1));
                float spacing = max(0.4, dist * 0.0246);   // distância entre os vértices da grade ali
                float still = 1 - Calm(p);
                float3 offset, normal;
                Waves(p, fade * fade * still, spacing, offset, normal);
                float3 world = float3(p.x, level, p.y) + offset;
                o.positionWS = world;
                o.flat = p;
                o.height = offset.y;
                o.positionCS = TransformWorldToHClip(world);
                o.screen = ComputeScreenPos(o.positionCS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Ruído de valor com derivadas (x = valor, yz = gradiente)
            float3 Noised(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                float2 u = f * f * f * (f * (f * 6 - 15) + 10);
                float2 du = 30 * f * f * (f * (f - 2) + 1);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                float k1 = b - a, k2 = c - a, k4 = a - b - c + d;
                return float3(a + k1 * u.x + k2 * u.y + k4 * u.x * u.y, du * float2(k1 + k4 * u.y, k2 + k4 * u.x));
            }

            // Marolas: quatro oitavas correndo com o vento em direções um pouco diferentes; cada uma some quando fica
            // menor que ~2 pixels (sem cintilar de longe). Devolve a inclinação (x, z) e um valor para a espuma.
            float3 Ripples(float2 p, float footprint)
            {
                float t = Clock() * _RippleSpeed;
                float a = radians(_WindAngle);
                float2 wind = float2(cos(a), sin(a));
                float2 slope = 0;
                float value = 0;
                float freq = 1 / max(_RippleScale, 0.05);
                float amp = 1;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    float r = k * 1.7 + 0.4;
                    float2x2 rot = float2x2(cos(r), -sin(r), sin(r), cos(r));
                    float2 q = mul(rot, p * freq) - mul(rot, wind) * t * (0.6 + k * 0.35) * freq * 1.6;
                    float3 n = Noised(q + k * 17.31);
                    float fade = saturate(1.6 - footprint * freq * 3);
                    slope += mul(n.yz, rot) * freq * amp * fade;
                    value += (n.x - 0.5) * amp * fade;
                    freq *= 2.03;
                    amp *= 0.52;
                }

                return float3(slope, value);
            }

            float3 Sky(float3 r)
            {
                float y = saturate(r.y);
                float3 c = lerp(_OceanSkyHorizon.rgb, _OceanSkyMid.rgb, smoothstep(0, 0.3, y));
                c = lerp(c, _OceanSkyTop.rgb, smoothstep(0.25, 0.9, y));
                c += _OceanAurora.rgb * _AuroraReflect * smoothstep(0.08, 0.45, y) * (1 - smoothstep(0.6, 1, y));
                return c * _SkyBoost;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.flat;
                if (_PixelSnap > 0.5)
                    p = (floor(p * 16) + 0.5) / 16;
                float3 view = _WorldSpaceCameraPos - i.positionWS;
                float viewDist = length(view);
                float3 V = view / max(viewDist, 1e-4);

                float fade = saturate(1 - distance(p, _WorldSpaceCameraPos.xz) / max(_WaveFade, 1));
                float footprint = max(length(fwidth(i.flat)), 1e-4);
                float still = 1 - Calm(p);
                float3 offset, waveNormal;
                Waves(p, fade * fade * still, footprint * 1.5, offset, waveNormal);
                float3 ripple = Ripples(p, footprint);
                float3 N = normalize(waveNormal + float3(-ripple.x, 0, -ripple.y) * _RippleStrength * 0.18 * still);

                // Profundidade da água atrás deste pixel (pela cena)
                float2 uv = i.screen.xy / i.screen.w;
                float waterDepth = 100;
                if (_OceanUseDepth > 0.5)
                {
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    float surfaceEye = i.screen.w;
                    waterDepth = max(0, sceneEye - surfaceEye) * max(V.y, 0.15);
                }

                // Corpo da água: raso claro, fundo escuro, cristas atravessadas pela luz
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = light.shadowAttenuation;
                float3 L = light.direction;
                float depthMix = saturate(waterDepth / max(_DepthFade, 0.01));
                float3 body = lerp(_Shallow.rgb, _Deep.rgb, sqrt(depthMix));
                float3 ambient = SampleSH(float3(0, 1, 0));
                float crest = saturate(i.height / max(_WaveHeight * 0.35, 0.01) + 0.5);
                float back = pow(saturate(dot(V, -L) * 0.5 + 0.5), 3);
                body *= ambient * 0.9 + light.color * saturate(dot(N, L)) * 0.25 * shadow + 0.15;
                body += _Scatter.rgb * crest * crest * (0.25 + back) * (ambient + light.color * 0.3);

                // Reflexo do céu (Fresnel)
                float nv = saturate(dot(N, V));
                float fresnel = 0.02 + 0.98 * pow(1 - nv, 5);
                float3 R = reflect(-V, N);
                R.y = abs(R.y);
                float3 color = lerp(body, Sky(R), saturate(fresnel * _ReflectStrength));

                // Luar: brilho nítido, brilho largo e faíscas nas marolas
                float3 H = normalize(L + V);
                float nh = saturate(dot(N, H));
                float spec = pow(nh, _SpecPower) * _SpecStrength + pow(nh, 60) * _Sheen * 0.3;
                float glint = step(0.93, Hash(floor(p * 14 + floor(Clock() * 6) * 0.37))) * pow(nh, 140) * _Sparkle * 6 *
                              still;
                color += light.color * (spec + glint) * shadow * (0.4 + fresnel);

                // Espuma: na beira de tudo que sai da água (faixas que chegam à margem) e nas cristas
                float t = Clock();
                float shore = 1 - saturate(waterDepth / max(_ShoreFoam, 0.01));
                float bands = saturate(sin(waterDepth * 7 - t * 1.8 + ripple.z * 6) * 0.5 + 0.5);
                float foamNoise = saturate(ripple.z * 2 + 0.55);
                float foam = saturate(shore * shore * (0.55 + bands * 0.6) * foamNoise * 1.6);
                foam = max(foam, saturate((crest - 0.78) * 4) * foamNoise * _CrestFoam * fade);
                foam = step(0.42, foam) * saturate(foam + 0.3) * still;
                color = lerp(color, _Foam.rgb * (ambient * 1.4 + light.color * 0.5), foam);

                float alpha = lerp(0.35, _Alpha, saturate(waterDepth / max(_ClearDepth, 0.01)));
                alpha = saturate(max(alpha, fresnel) + foam);
                color = MixFog(color, i.fog);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
