// Cutscene da cápsula: nuvens. _Mode 0 tufo num quad virado para a câmera (borda irregular por ruído, lado de cima mais
// claro, brilho laranja do fogo da reentrada quando passa perto da janela); _Mode 1 mar de nuvens num plano grande
// (ruído pela posição no objeto, some na distância na cor da névoa, relâmpagos por baixo com _Flash).
Shader "Icaro/PodCloud"
{
    Properties
    {
        _Mode("Modo (0 tufo, 1 mar)", Float) = 0
        _Lit("Lado claro", Color) = (0.34, 0.37, 0.5, 1)
        _Shadow("Lado escuro", Color) = (0.08, 0.09, 0.13, 1)
        [HDR] _Glow("Brilho do fogo", Color) = (1, 0.45, 0.12, 1)
        _GlowAmount("Quanto do fogo", Float) = 0
        _Fog("Névoa", Color) = (0.1, 0.07, 0.15, 1)
        _FogDensity("Densidade da névoa", Float) = 0.0004
        _Seed("Semente", Float) = 0
        _Alpha("Opacidade", Float) = 1
        _Scale("Escala do mar (m)", Float) = 900
        _Cover("Cobertura do mar", Range(0, 1)) = 0.55
        _Flash("Relâmpago (xy posição, z raio, w força)", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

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
                float _Mode;
                half4 _Lit;
                half4 _Shadow;
                half4 _Glow;
                float _GlowAmount;
                half4 _Fog;
                float _FogDensity;
                float _Seed;
                float _Alpha;
                float _Scale;
                float _Cover;
                float4 _Flash;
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
                float3 positionOS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.positionOS = input.positionOS.xyz;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float dist = length(input.positionWS - _WorldSpaceCameraPos);
                float fog = 1.0 - exp(-dist * _FogDensity);
                float3 col;
                float a;
                if (_Mode < 0.5)
                {
                    float2 c = input.uv * 2.0 - 1.0;
                    float2 q = input.uv * 3.0 + _Seed * 7.13;
                    float n = PodFbm2(q) * 0.7 + PodFbm2(q * 2.7 + 4.0) * 0.3;
                    float shape = 1.0 - length(c * float2(1.0, 1.25));
                    float dens = saturate((shape + n * 0.75 - 0.55) * 2.5);
                    float top = saturate(0.5 + c.y * 0.6 + (n - 0.5));
                    col = lerp(_Shadow.rgb, _Lit.rgb, top);
                    float near = saturate(1.0 - dist / 160.0);
                    col += _Glow.rgb * _GlowAmount * near * (0.4 + 0.6 * (1.0 - top));
                    a = dens * _Alpha;
                }
                else
                {
                    float2 p = input.positionOS.xz / _Scale + _Seed;
                    float n = PodFbm2(p) * 0.65 + PodFbm2(p * 3.1 + 8.0) * 0.35;
                    float dens = saturate((n - (1.0 - _Cover)) * 3.0);
                    float top = saturate((PodFbm2(p * 3.1 + 8.2) - PodFbm2(p * 3.1 + 7.8)) * 6.0 + 0.5);
                    col = lerp(_Shadow.rgb, _Lit.rgb, top * dens);
                    float2 fp = input.positionOS.xz - _Flash.xy;
                    col += float3(0.6, 0.7, 1.0) * _Flash.w * saturate(1.0 - length(fp) / _Flash.z) * dens;
                    col += _Glow.rgb * _GlowAmount * 0.15;
                    a = saturate(dens * 1.2 + 0.25) * _Alpha;
                }

                col = lerp(col, _Fog.rgb, fog);
                a *= 1.0 - fog * 0.5;
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
}
