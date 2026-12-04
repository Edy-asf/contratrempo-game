// Esferas e cascas de energia dos efeitos (Fx): borda brilhante (Fresnel) em faixas (_Bands: degraus, no estilo
// em pixel do jogo) e miolo com outra cor; malhas facetadas deixam as faces legíveis. Cor do vértice multiplica
// (partículas em malha). Aditivo por padrão. _Scroll move uma textura de faixas pela superfície (o horizonte da
// Singularidade, o escudo da Égide).
Shader "Icaro/FxFresnel"
{
    Properties
    {
        [HDR] _RimColor("Borda", Color) = (0.4, 1.6, 2, 1)
        [HDR] _CoreColor("Miolo", Color) = (0, 0, 0, 1)
        _Power("Dureza da borda", Range(0.5, 8)) = 2.5
        _Bands("Faixas (0 = liso)", Float) = 4
        _Pattern("Desenho (faixas/hexágonos)", 2D) = "white" {}
        _PatternStrength("Força do desenho", Range(0, 1)) = 0
        _Scroll("Rolagem do desenho (x, y)", Vector) = (0, 0.3, 0, 0)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Origem", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destino", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Faces", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Fresnel"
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

            TEXTURE2D(_Pattern);
            SAMPLER(sampler_Pattern);

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _CoreColor;
                half _Power;
                half _Bands;
                float4 _Pattern_ST;
                half _PatternStrength;
                float4 _Scroll;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 color : COLOR;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = p.positionCS;
                output.positionWS = p.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uv = TRANSFORM_TEX(input.uv, _Pattern) + _Scroll.xy * _Time.y;
                output.fog = ComputeFogFactor(p.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, half facing : VFACE) : SV_Target
            {
                float3 n = normalize(input.normalWS) * (facing > 0 ? 1 : -1);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0 - saturate(abs(dot(n, v))), _Power);
                if (_Bands > 0.5)
                    rim = ceil(rim * _Bands) / _Bands;
                half pattern = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, input.uv).r;
                rim = saturate(rim + pattern * _PatternStrength * (0.35 + rim));
                half4 color = lerp(_CoreColor, _RimColor, rim) * input.color;
                color.rgb = MixFogColor(color.rgb, half3(0, 0, 0), input.fog);
                return color;
            }
            ENDHLSL
        }
    }
}
