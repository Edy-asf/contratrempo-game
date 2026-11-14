// Cutscene da cápsula: brilhos aditivos. _Mode 0 casca da atmosfera (borda que acende do lado do sol e contra ele,
// pôr do sol laranja no terminador), 1 anel do gigante (faixas num quad), 2 fogo de atrito da reentrada (chamas de
// plasma subindo pelo quad do lado de fora da janela, mais fortes embaixo e na borda), 3 fagulha (risco esticado).
Shader "Icaro/PodGlow"
{
    Properties
    {
        _Mode("Modo", Float) = 0
        [HDR] _Color("Cor", Color) = (1, 1, 1, 1)
        _SunDir("Direção do sol (mundo)", Vector) = (0.25, -0.02, 1, 0)
        _PodTime("Relógio", Float) = 0
        _Intensity("Intensidade", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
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
                half4 _Color;
                float4 _SunDir;
                float _PodTime;
                float _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            float3 Heat(float h)
            {
                float3 c = lerp(float3(0.5, 0.05, 0.02), float3(1.0, 0.42, 0.06), saturate(h * 2.0));
                return lerp(c, float3(1.0, 0.92, 0.75), saturate(h * 2.0 - 1.0));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 col = 0;
                if (_Mode < 0.5)
                {
                    float3 N = normalize(input.normalWS);
                    float3 toFrag = normalize(input.positionWS - _WorldSpaceCameraPos);
                    float3 L = normalize(_SunDir.xyz);
                    float facing = saturate(dot(N, -toFrag));
                    float edge = pow(1.0 - facing, 2.2) * smoothstep(0.0, 0.25, facing);
                    float ndl = dot(N, L);
                    float lit = saturate(ndl * 0.9 + 0.35);
                    float forward = pow(saturate(dot(toFrag, L)), 6.0) * 2.5;
                    float3 blue = float3(0.25, 0.6, 1.0);
                    float3 dusk = float3(1.0, 0.45, 0.15);
                    float3 tint = lerp(blue, dusk, exp(-pow(ndl * 4.0, 2.0)) * 0.8);
                    col = tint * edge * (lit + forward) * 1.4;
                }
                else if (_Mode < 1.5)
                {
                    float r = length(input.uv * 2.0 - 1.0);
                    float inside = step(0.56, r) * step(r, 0.98);
                    float bands = 0.5 + 0.5 * sin(r * 90.0) * sin(r * 37.0 + 1.3);
                    float gap = smoothstep(0.74, 0.745, r) * (1.0 - smoothstep(0.78, 0.785, r));
                    col = float3(0.55, 0.5, 0.62) * inside * bands * (1.0 - gap) * 0.35;
                }
                else if (_Mode < 2.5)
                {
                    float2 uv = input.uv;
                    float2 c = uv - 0.5;
                    float r = length(c) * 2.0;
                    float t = _PodTime;
                    float n1 = PodFbm2(float2(uv.x * 4.0, uv.y * 2.6 - t * 5.5));
                    float n2 = PodFbm2(float2(uv.x * 9.0 + 3.0, uv.y * 6.0 - t * 10.0));
                    float streak = PodFbm2(float2(uv.x * 16.0, uv.y * 1.2 - t * 8.0));
                    float flame = n1 * 0.6 + n2 * 0.4 + streak * 0.35;
                    float edge = smoothstep(0.3, 1.0, r);
                    float bottom = saturate(1.0 - uv.y * 1.15);
                    // fogo só nas bordas da janela: o meio fica limpo para a cena aparecer
                    float clear = smoothstep(0.45, 0.95, r);
                    float dens = saturate((flame - 0.62 + edge * 0.4 + bottom * 0.2) * 2.4) * clear * _Intensity;
                    float square = max(abs(c.x), abs(c.y)) * 2.0;
                    col = Heat(dens) * dens * 2.6 * (1.0 - smoothstep(0.8, 1.0, square));
                }
                else
                {
                    float2 c = input.uv * 2.0 - 1.0;
                    float stroke = saturate(1.0 - abs(c.x) * 1.6) * saturate(1.0 - abs(c.y));
                    col = _Color.rgb * stroke * stroke;
                }

                // o fogo já leva a intensidade na densidade das chamas
                float gain = (_Mode > 1.5 && _Mode < 2.5) ? 1.0 : _Intensity;
                return half4(col * _Color.a * gain, 0.0);
            }
            ENDHLSL
        }
    }
}
