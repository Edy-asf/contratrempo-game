// Abertura: a câmera do ÍCARO-9 ligando. Recebe a imagem da câmera principal (RawImage em tela cheia) e a mostra
// em blocos de _Block pixels da tela, com as cores reduzidas a _Levels tons por canal; o código diminui os blocos em
// degraus até a imagem ficar nítida.
Shader "Icaro/PixelBoot"
{
    Properties
    {
        [PerRendererData] _MainTex("Imagem", 2D) = "black" {}
        _Block("Tamanho do bloco (px da tela)", Float) = 1
        _Levels("Tons por canal (0 = todos)", Float) = 0
        _Tint("Tom frio (0 a 1)", Range(0, 1)) = 0
        _Bright("Brilho", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One Zero

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Block;
            float _Levels;
            float _Tint;
            float _Bright;

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                // blocos centrados na tela, para a imagem "crescer" do meio
                float2 size = _MainTex_TexelSize.zw;
                float block = max(1.0, _Block);
                float2 pixel = (input.uv - 0.5) * size / block;
                float2 uv = (floor(pixel) + 0.5) * block / size + 0.5;
                float3 color = tex2Dlod(_MainTex, float4(saturate(uv), 0, 0)).rgb;

                // poucos tons com os blocos grandes (a câmera ainda sem profundidade de cor)
                if (_Levels > 0.5)
                    color = floor(color * _Levels + 0.5) / _Levels;

                float luma = dot(color, float3(0.299, 0.587, 0.114));
                color = lerp(color, luma * float3(0.55, 0.95, 1.1), _Tint) * _Bright;
                return fixed4(color, 1.0) * input.color;
            }
            ENDCG
        }
    }
}
