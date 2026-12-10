// Morte do ÍCARO-9 (DeathSequence): a imagem da câmera (RawImage em tela cheia) com a pane do visor. Faixas
// horizontais deslocadas (_Shift, sorteadas por _Seed), RGB separado (_Split, px da tela), blocos (_Block, px da tela),
// poucos tons (_Levels), perda de cor puxando para o vermelho (_Desat, _Red), linhas de varredura e o monitor desligando
// (_Collapse: 0 a 0,5 a imagem achata numa linha, 0,5 a 1 a linha encolhe num ponto e apaga). Bordas duras, sem
// suavizar, no estilo dos sprites.
Shader "Icaro/DeathGlitch"
{
    Properties
    {
        [PerRendererData] _MainTex("Imagem", 2D) = "black" {}
        _Block("Tamanho do bloco (px da tela)", Float) = 1
        _Levels("Tons por canal (0 = todos)", Float) = 0
        _Shift("Deslocamento das faixas", Float) = 0
        _Bands("Faixas na altura", Float) = 36
        _BandChance("Parte das faixas deslocadas", Range(0, 1)) = 0.3
        _Split("RGB separado (px)", Float) = 0
        _Desat("Perda de cor", Range(0, 1)) = 0
        _Red("Tom vermelho", Range(0, 1)) = 0
        _Bright("Brilho", Float) = 1
        _Scan("Linhas de varredura", Range(0, 1)) = 0.2
        _Collapse("Monitor desligando", Range(0, 1)) = 0
        _Seed("Sorteio", Float) = 0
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
            float _Block, _Levels, _Shift, _Bands, _BandChance, _Split, _Desat, _Red, _Bright, _Scan, _Collapse, _Seed;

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

            float Hash(float n) { return frac(sin(n * 12.9898 + 4.1414) * 43758.5453); }

            float3 Sample(float2 uv)
            {
                return tex2Dlod(_MainTex, float4(saturate(uv), 0, 0)).rgb;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 size = _MainTex_TexelSize.zw;
                float2 uv = input.uv;

                // Monitor desligando: achata na vertical até uma linha, depois a linha encolhe até um ponto
                float squashY = lerp(1.0, 0.004, saturate(_Collapse * 2.0));
                float squashX = lerp(1.0, 0.003, saturate(_Collapse * 2.0 - 1.0));
                float2 c = uv - 0.5;
                if (abs(c.y) > squashY * 0.5 || abs(c.x) > squashX * 0.5)
                    return fixed4(0, 0, 0, 1) * input.color;
                uv = c / float2(squashX, squashY) + 0.5;

                // Faixas deslocadas (em degraus de 4 px, sem meio-termo)
                float band = floor(uv.y * _Bands);
                float pick = Hash(band + _Seed * 17.0);
                if (pick < _BandChance)
                {
                    float offset = (Hash(band * 7.13 + _Seed) - 0.5) * 2.0 * _Shift;
                    uv.x += floor(offset * size.x / 4.0) * 4.0 / size.x;
                }

                // Blocos
                float block = max(1.0, _Block);
                if (block > 1.0)
                {
                    float2 pixel = uv * size / block;
                    uv = (floor(pixel) + 0.5) * block / size;
                }

                // RGB separado
                float2 split = float2(floor(_Split) / size.x, 0);
                float3 color;
                color.r = Sample(uv + split).r;
                color.g = Sample(uv).g;
                color.b = Sample(uv - split).b;

                if (_Levels > 0.5)
                    color = floor(color * _Levels + 0.5) / _Levels;

                float luma = dot(color, float3(0.299, 0.587, 0.114));
                color = lerp(color, luma.xxx, _Desat);
                color = lerp(color, luma * float3(1.25, 0.32, 0.3), _Red);

                // Linhas de varredura a cada 3 px da tela
                float row = floor(input.uv.y * size.y);
                color *= (fmod(row, 3.0) < 1.0) ? (1.0 - _Scan) : 1.0;

                // A linha do monitor desligando brilha
                color = lerp(color, float3(1.0, 0.92, 0.95), saturate(_Collapse * 2.0) * 0.85);
                return fixed4(color * _Bright, 1.0) * input.color;
            }
            ENDCG
        }
    }
}
