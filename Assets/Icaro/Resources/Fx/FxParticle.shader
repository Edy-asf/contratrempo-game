// Partículas e malhas dos efeitos (Fx): textura em pixel art (filtro Point), cor HDR (o Bloom faz o brilho), cor do
// vértice (partículas) e alfa em degraus (_AlphaSteps: o desvanecer é em saltos, como os sprites do jogo, sem
// gradiente liso). Aditivo (_DstBlend = One) ou mistura normal (_DstBlend = OneMinusSrcAlpha). Névoa da cena.
Shader "Icaro/FxParticle"
{
    Properties
    {
        [MainTexture] _BaseMap("Textura", 2D) = "white" {}
        [HDR][MainColor] _BaseColor("Cor", Color) = (1, 1, 1, 1)
        _AlphaSteps("Degraus do alfa (0 = liso)", Float) = 4
        _Cutoff("Corte do alfa", Range(0, 1)) = 0.02
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Origem", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destino", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Faces", Float) = 0
        _FogAdditive("Névoa apaga (aditivo)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Fx"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _AlphaSteps;
                half _Cutoff;
                half _FogAdditive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 color = tex * _BaseColor * input.color;
                if (_AlphaSteps > 0.5)
                    color.a = ceil(color.a * _AlphaSteps - 0.15) / _AlphaSteps;
                clip(color.a - _Cutoff);
                // Aditivo: a névoa apaga (vai para preto); mistura normal: puxa para a cor da névoa
                if (_FogAdditive > 0.5)
                    color.rgb = MixFogColor(color.rgb, half3(0, 0, 0), input.fog);
                else
                    color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
    }
}
