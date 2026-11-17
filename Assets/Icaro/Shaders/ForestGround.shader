// Chão orgânico do Bosque (pedido do usuário em 2026-11-15: chão variado, sem quadriculado nem trilha recortada em
// células): um material só para o capim, a trilha e a cratera. As texturas (pixel art a 16 px/m) são projetadas pelo
// mundo, sem depender da UV, e misturadas pixel a pixel por ruído medido no grão dos pixels (bordas em degraus de
// pixel, sem borrão): sobre o capim de base, manchas de capim alto, almofadas de musgo, folhas caídas e pedra
// aflorando, e o tom do capim muda em três degraus em manchas grandes. A cor do vértice (branco = nada) traz do
// gerador: R = 0 na trilha (terra batida, com a beira irregular), G = 0 na terra revirada e B = 0 no queimado (em
// volta dele o que estiver embaixo fica chamuscado). Faces íngremes viram barranco: a terra em camadas vista de lado,
// pela profundidade abaixo do chão de antes, que o gerador grava em UV0.x (metros; negativa acima dele, onde a face mostra terra revirada). Luz do URP (sol com sombras,
// luzes extras, ambiente) e névoa.
Shader "Icaro/ForestGround"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Capim (base)", 2D) = "gray" {}
        [NoScaleOffset] _TallMap("Capim alto", 2D) = "gray" {}
        [NoScaleOffset] _LitterMap("Folhas caídas", 2D) = "gray" {}
        [NoScaleOffset] _StoneMap("Pedra aflorando", 2D) = "gray" {}
        [NoScaleOffset] _TrailMap("Trilha", 2D) = "gray" {}
        [NoScaleOffset] _TurnedMap("Terra revirada", 2D) = "gray" {}
        [NoScaleOffset] _BurntMap("Terra queimada", 2D) = "black" {}
        [NoScaleOffset] _StrataMap("Barranco em camadas", 2D) = "gray" {}
        [NoScaleOffset] _CliffMap("Rocha do penhasco (UV0.y = 1)", 2D) = "gray" {}
        _TexelsPerMeter("Pixels por metro", Float) = 16

        [Header(Manchas)]
        _PatchScale("Tamanho das manchas", Float) = 1
        _TallAmount("Capim alto", Range(0, 1)) = 0.42
        _LitterAmount("Folhas caídas", Range(0, 1)) = 0.36
        _StoneAmount("Pedra aflorando", Range(0, 1)) = 0
        _ToneAmount("Variação do tom do capim", Range(0, 0.4)) = 0.14

        [Header(Trilha e cratera)]
        _TrailEdge("Recorte da beira da trilha", Range(0, 1)) = 0.5
        _Singe("Chamuscado em volta do queimado", Color) = (0.36, 0.31, 0.34, 1)
        _SteepStart("Barranco a partir de (normal Y)", Range(0, 1)) = 0.8

        [Header(Leito dos rios)]
        _WetDarken("Escurecido do molhado", Range(0, 1)) = 0.62
        _Pebbles("Cascalho no leito", Range(0, 1)) = 0.45

        // Usados pelas passagens de sombra e profundidade do Lit
        [HideInInspector] _BaseColor("Cor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Cutoff("Recorte", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                float4 _TallMap_TexelSize;
                float4 _LitterMap_TexelSize;
                float4 _StoneMap_TexelSize;
                float4 _TrailMap_TexelSize;
                float4 _TurnedMap_TexelSize;
                float4 _BurntMap_TexelSize;
                float4 _StrataMap_TexelSize;
                float4 _CliffMap_TexelSize;
                half4 _BaseColor;
                half4 _Singe;
                half _Cutoff;
                float _TexelsPerMeter;
                float _PatchScale;
                half _TallAmount;
                half _LitterAmount;
                half _StoneAmount;
                half _ToneAmount;
                half _TrailEdge;
                half _SteepStart;
                half _WetDarken;
                half _Pebbles;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TallMap);
            TEXTURE2D(_LitterMap);
            TEXTURE2D(_StoneMap);
            TEXTURE2D(_TrailMap);
            TEXTURE2D(_TurnedMap);
            TEXTURE2D(_BurntMap);
            TEXTURE2D(_StrataMap);
            TEXTURE2D(_CliffMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 depth : TEXCOORD2;   // x = profundidade abaixo do chão de antes, y = 1 no penhasco de rocha
                half fogFactor : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.depth = input.uv;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            // Sorteio fixo por ponto inteiro da grade. Repete a cada 256 pontos, para não perder a precisão longe da
            // origem (o mapa tem 2,6 km: sem isso o ruído degenerava em faixas)
            float Hash(float2 p)
            {
                p -= 256.0 * floor(p / 256.0);
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                return ValueNoise(p) * 0.55 + ValueNoise(p * 2.3 + 17.1) * 0.3 + ValueNoise(p * 5.1 + 3.7) * 0.15;
            }

            // Textura de chão pela posição em metros (cada uma no próprio tamanho, sempre a 16 px/m)
            #define GROUND(tex, uv) SAMPLE_TEXTURE2D(tex, sampler_BaseMap, (uv) * _TexelsPerMeter * tex##_TexelSize.xy).rgb

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 p = input.positionWS;
                float2 uv = p.xz;

                // Grão dos pixels: todo ruído é medido no meio do pixel da textura (bordas em degraus)
                float2 texel = floor(uv * _TexelsPerMeter);
                float2 grain = (texel + 0.5) / _TexelsPerMeter;
                float dither = Hash(texel + 37.0);
                float fine = ValueNoise(grain * 1.9 + 11.1) - 0.5;
                float s = 1 / max(_PatchScale, 0.05);

                // Capim de base, com o tom em três degraus em manchas grandes
                float big = Fbm(grain * 0.03 * s + 7.3) + (dither - 0.5) * 0.05;
                half tone = big < 0.43 ? 1 - _ToneAmount : big > 0.6 ? 1 + _ToneAmount * 0.8 : 1;
                half3 albedo = GROUND(_BaseMap, uv) * tone;

                // Capim alto
                float tall = Fbm(grain * 0.085 * s + 50.3) + fine * 0.16 + (dither - 0.5) * 0.06 - (1 - _TallAmount);
                if (tall > 0)
                    albedo = GROUND(_TallMap, uv) * tone;

                // Folhas caídas: mancha cheia no meio e folhas soltas na beira
                float litter = Fbm(grain * 0.06 * s + 12.9) + fine * 0.14 - (1 - _LitterAmount);
                if (litter > 0.03 || (litter > -0.07 && dither > 0.62))
                    albedo = GROUND(_LitterMap, uv);

                // Pedra aflorando (desligada no Bosque desde 2026-11-17, pedido do usuário: _StoneAmount 0; a textura
                // continua para o cascalho do leito)
                if (_StoneAmount > 0.001)
                {
                    float stone = Fbm(grain * 0.06 * s + 77.7) + (ValueNoise(grain * 0.6 + 2.2) - 0.5) * 0.22 - (1 - _StoneAmount);
                    if (stone > 0.02)
                        albedo = GROUND(_StoneMap, uv);
                    else if (stone > 0)
                        albedo *= 0.62;
                }

                // Trilha: terra batida onde o gerador marcou, com a beira recortada e pedrinhas soltas no capim
                float edge = Fbm(grain * 0.55 + 5.5) - 0.5;
                float trail = (1 - input.color.r) + edge * _TrailEdge + (dither - 0.5) * 0.14 - 0.5;
                if (trail > 0.05)
                    albedo = GROUND(_TrailMap, uv);
                else if (trail > 0)
                    albedo *= 0.7;
                else if (trail > -0.1 && dither > 0.8)
                    albedo = GROUND(_TrailMap, uv);

                // Terra revirada (cratera): torrões que se espalham na beira
                float clods = Fbm(grain * 0.4 + 23.4) - 0.5;
                float turned = (1 - input.color.g) + clods * 0.55 + (dither - 0.5) * 0.16 - 0.5;
                if (turned > 0.04)
                    albedo = GROUND(_TurnedMap, uv);
                else if (turned > 0)
                    albedo *= 0.66;
                else if (turned > -0.14 && dither > 0.7)
                    albedo = GROUND(_TurnedMap, uv);

                // Leito dos rios (alfa da cor do vértice: 0 no leito, 0,5 na beira da água): lama e cascalho, e o
                // chão escurece em degraus onde está molhado
                float wet = 1 - input.color.a;
                if (wet > 0.01)
                {
                    float bed = wet + (Fbm(grain * 0.45 + 91.3) - 0.5) * 0.6 + (dither - 0.5) * 0.12 - 0.62;
                    if (bed > 0)
                    {
                        float pebbles = Fbm(grain * 0.3 + 17.1) + fine * 0.3 - (1 - _Pebbles);
                        albedo = pebbles > 0 ? GROUND(_StoneMap, uv) : GROUND(_TurnedMap, uv);
                    }
                    float soak = wet + (Fbm(grain * 0.8 + 44.4) - 0.5) * 0.3 + (dither - 0.5) * 0.08;
                    albedo *= soak > 0.65 ? _WetDarken : soak > 0.3 ? lerp(1, _WetDarken, 0.55) : 1;
                }

                // Barranco: faces íngremes mostram a terra em camadas, pela profundidade abaixo do chão de antes
                float burnt = (1 - input.color.b) + (Fbm(grain * 0.5 + 61.7) - 0.5) * 0.5 + (dither - 0.5) * 0.14 - 0.5;
                float steep = _SteepStart - n.y + (ValueNoise(grain * 1.3 + 8.8) - 0.5) * 0.1;
                if (steep > 0)
                {
                    float along = abs(n.x) >= abs(n.z) ? p.z : p.x;
                    // Acima do chão de antes (a crista, a terra jogada) é terra revirada, vista de lado
                    if (input.depth.y > 0.5)
                        albedo = GROUND(_CliffMap, float2(along, p.y)) * (0.82 + 0.3 * step(0.5, Fbm(float2(along, p.y) * 0.11 + 3.1)));
                    else if (input.depth.x < 0.05)
                        albedo = GROUND(_TurnedMap, float2(along, p.y));
                    else
                        albedo = GROUND(_StrataMap, float2(along, 4 - input.depth.x));
                    if (steep < 0.035)
                        albedo *= 0.7;
                    if (burnt > -0.1)
                        albedo *= _Singe.rgb * 1.5;
                }
                // Queimado: carvão e terra vitrificada; em volta, o que estiver embaixo fica chamuscado
                else if (burnt > 0.05)
                    albedo = GROUND(_BurntMap, uv);
                else if (burnt > -0.16)
                    albedo *= _Singe.rgb;

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.alpha = 1;
                surface.occlusion = 1;
                surface.specular = 0;
                surface.smoothness = 0;

                half4 color = UniversalFragmentBlinnPhong(inputData, surface);
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}
