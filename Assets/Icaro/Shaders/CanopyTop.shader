// Copas das árvores vistas de cima (planta v3 do Bosque, etapa 4, pedido do usuário em 2026-11-21): do alto do paredão
// a mata 100 m abaixo é vista de cima, e os sprites das árvores (em pé, girando só no eixo vertical) viram riscos.
// Cada árvore de baixo ganha um disco deitado na altura da copa, em pixel art vista de cima; o disco só aparece para
// quem olha de cima (a câmera acima dele num ângulo de pelo menos _ShowFrom), e entre _HideBelow e _ShowFrom se desfaz
// num pontilhado: da trilha de baixo ele não existe. Cor do vértice = tom da árvore. Luz da cena (difusa com a sombra,
// ambiente) e a névoa, como os sprites.
Shader "Icaro/CanopyTop"
{
    Properties
    {
        _BaseMap("Copas", 2D) = "white" {}
        _Cutoff("Recorte", Range(0, 1)) = 0.5
        _HideBelow("Some abaixo deste ângulo (seno)", Range(0, 1)) = 0.06
        _ShowFrom("Inteiro a partir deste ângulo (seno)", Range(0, 1)) = 0.16
        _Ambient("Luz ambiente", Range(0, 3)) = 1.1
        _Sun("Luz direta", Range(0, 3)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Cutoff, _HideBelow, _ShowFrom, _Ambient, _Sun;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 color : TEXCOORD2;
                float fog : TEXCOORD3;
                float3 normalWS : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionWS = world;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.color = input.color;
                o.positionCS = TransformWorldToHClip(world);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Pontilhado 4x4 (Bayer) para a passagem entre some e aparece, no grão da tela
            float Bayer(float2 p)
            {
                const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                int2 i = int2(fmod(p, 4));
                return (m[i.y * 4 + i.x] + 0.5) / 16;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 toCamera = _WorldSpaceCameraPos - i.positionWS;
                float elevation = toCamera.y / max(length(toCamera), 1e-4);
                float show = saturate((elevation - _HideBelow) / max(_ShowFrom - _HideBelow, 1e-4));
                clip(show - Bayer(i.positionCS.xy));

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(tex.a - _Cutoff);

                float3 N = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 lit = SampleSH(N) * _Ambient + light.color * saturate(dot(N, light.direction)) *
                             light.shadowAttenuation * _Sun;
                float3 color = tex.rgb * i.color.rgb * lit;
                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
