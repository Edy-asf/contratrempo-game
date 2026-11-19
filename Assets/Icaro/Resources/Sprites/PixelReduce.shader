// Reduz uma imagem pintada para pixel art (WeaponPixelator, pedido do usuário em 2026-11-18): cada pixel da saída é a
// média dos texels do bloco da imagem original que ele cobre, com a cor pesada pela transparência. Nas beiras de
// peças sólidas a transparência vira 0 ou 1 (contorno duro de pixel art); em brilhos e fumaça fica em 4 degraus.
Shader "Hidden/Icaro/PixelReduce"
{
    Properties
    {
        _MainTex ("Imagem", 2D) = "white" {}
        _OutSize ("Tamanho da saída", Vector) = (64, 64, 0, 0)
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _OutSize;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 source = _MainTex_TexelSize.zw;
                float2 block = source / max(_OutSize.xy, 1);           // texels da original por pixel da saída
                float2 start = floor(i.uv * _OutSize.xy) * block;
                int nx = clamp((int)ceil(block.x), 1, 16);
                int ny = clamp((int)ceil(block.y), 1, 16);
                float2 stepSize = block / float2(nx, ny);

                float4 sum = 0;
                float maxAlpha = 0;
                [loop] for (int y = 0; y < ny; y++)
                {
                    [loop] for (int x = 0; x < nx; x++)
                    {
                        float2 t = start + (float2(x, y) + 0.5) * stepSize;
                        float4 c = tex2Dlod(_MainTex, float4(t / source, 0, 0));
                        sum += float4(c.rgb * c.a, c.a);
                        maxAlpha = max(maxAlpha, c.a);
                    }
                }

                float alpha = sum.a / (nx * ny);
                float3 color = sum.rgb / max(sum.a, 1e-4);
                alpha = maxAlpha > 0.95 ? step(0.5, alpha) : round(alpha * 4) / 4;
                return float4(color, alpha);
            }
            ENDCG
        }
    }
}
