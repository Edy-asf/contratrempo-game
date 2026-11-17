// Cachoeira em pixel art: fios de água claros e escuros descendo pela malha (UV em metros: x na largura, y ao longo
// da queda), espuma em pontos, beiras recortadas. Sem luz (brilha de leve no escuro do Bosque), com a névoa da cena.
// Segue o relógio do mundo (KairosClock): para com o tempo congelado.
Shader "Icaro/Waterfall"
{
    Properties
    {
        _Deep("Água funda", Color) = (0.10, 0.30, 0.42, 1)
        _Mid("Água", Color) = (0.22, 0.52, 0.62, 1)
        _Light("Fio claro", Color) = (0.62, 0.88, 0.92, 1)
        _Foam("Espuma", Color) = (0.92, 1, 1, 1)
        _Speed("Velocidade (m/s)", Float) = 7
        _PixelsPerMeter("Pixels por metro", Float) = 16
        _Width("Largura da malha (m)", Float) = 5
        _Brightness("Brilho", Float) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Deep;
                float4 _Mid;
                float4 _Light;
                float4 _Foam;
                float _Speed;
                float _PixelsPerMeter;
                float _Width;
                float _Brightness;
            CBUFFER_END

            float _IcaroWorldTime;
            float _IcaroWorldClockOn;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            float Hash(float2 p)
            {
                p = fmod(abs(p), 256.0);
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float clock = lerp(_Time.y, _IcaroWorldTime, _IcaroWorldClockOn);
                float2 px = floor(input.uv * _PixelsPerMeter);
                float columns = _Width * _PixelsPerMeter;

                // Beira recortada (2 a 5 pixels, mudando a cada meio metro)
                float edge = min(px.x, columns - 1.0 - px.x);
                float ragged = 1.0 + floor(Hash(float2(floor(px.y / 8.0), step(columns * 0.5, px.x) + 7.0)) * 4.0);
                clip(edge - ragged);

                // Cada coluna de pixels desce na sua velocidade; os fios são trechos compridos da coluna
                float column = Hash(float2(px.x, 3.0));
                float fall = px.y - floor(clock * _Speed * _PixelsPerMeter * (0.75 + 0.5 * column));
                float strand = Hash(float2(px.x, floor(fall / (10.0 + floor(column * 14.0)))));
                float wide = Hash(float2(floor(px.x / 3.0), floor((px.y - floor(clock * _Speed * _PixelsPerMeter * 0.8)) / 24.0)));
                float3 color = _Mid.rgb;
                if (strand < 0.3)
                    color = _Deep.rgb;
                else if (strand > 0.72)
                    color = _Light.rgb;
                if (wide > 0.8)
                    color = lerp(color, _Light.rgb, 0.6);
                if (Hash(float2(px.x, floor(fall / 2.0))) > 0.94)
                    color = _Foam.rgb;
                if (edge < ragged + 1.0)
                    color = _Foam.rgb;

                color *= _Brightness;
                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
