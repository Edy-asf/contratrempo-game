// Cutscene da cápsula: Kairós visto da órbita (_Mode 0) e o gigante gasoso do fundo (_Mode 1). Tudo procedural pela
// normal da esfera: oceanos e matas escuras, nuvens girando mais rápido que o chão, o lado do sol aceso com a faixa do
// terminador quente, e o lado da noite com os pontos de bioluminescência (ciano e âmbar) e relâmpagos nas nuvens.
Shader "Icaro/PodPlanet"
{
    Properties
    {
        _Mode("Modo (0 Kairós, 1 gigante)", Float) = 0
        _SunDir("Direção do sol (mundo)", Vector) = (0.25, -0.02, 1, 0)
        _Spin("Giro (rad)", Float) = 0
        _PodTime("Relógio", Float) = 0
        _Brightness("Brilho", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "PodNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float4 _SunDir;
                float _Spin;
                float _PodTime;
                float _Brightness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalOS = input.normalOS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float3 Spin(float3 n, float a)
            {
                float s = sin(a), c = cos(a);
                return float3(c * n.x + s * n.z, n.y, -s * n.x + c * n.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalOS);
                float3 N = normalize(input.normalWS);
                float3 V = normalize(_WorldSpaceCameraPos - input.positionWS);
                float3 L = normalize(_SunDir.xyz);
                float ndl = dot(N, L);
                float day = saturate(ndl * 1.6 + 0.12);
                float rim = pow(1.0 - saturate(dot(N, V)), 3.0);
                float3 col;

                if (_Mode < 0.5)
                {
                    float3 p = Spin(n, _Spin);
                    float land = smoothstep(0.47, 0.55, PodFbm3(p * 2.6 + 4.0));
                    float detail = PodFbm3(p * 13.0);
                    float3 ocean = lerp(float3(0.012, 0.035, 0.07), float3(0.02, 0.09, 0.11), PodFbm3(p * 6.0));
                    float3 forest = lerp(float3(0.025, 0.075, 0.055), float3(0.075, 0.13, 0.07), detail);
                    float3 surface = lerp(ocean, forest, land);

                    // nuvens: giram mais rápido, torcidas por um ruído baixo
                    float3 pc = Spin(n, _Spin * 1.35 + 0.4);
                    pc += 0.18 * float3(PodNoise3(n * 3.0), PodNoise3(n * 3.0 + 9.0), PodNoise3(n * 3.0 + 19.0));
                    float cloud = smoothstep(0.5, 0.74, PodFbm3(pc * 4.5 + 3.0));
                    float3 albedo = lerp(surface, float3(0.72, 0.76, 0.84), cloud * 0.92);

                    col = albedo * day * float3(1.0, 0.95, 0.9) * 1.5;
                    float terminator = exp(-pow(ndl * 5.0, 2.0));
                    col += albedo * terminator * float3(0.95, 0.38, 0.12) * 0.8;

                    // noite: bioluminescência nas matas e relâmpagos nas nuvens
                    float night = saturate(-ndl * 3.0 + 0.25);
                    float3 g = p * 150.0;
                    float3 cell = floor(g);
                    float h = PodHash13(cell);
                    float dist = length(frac(g) - (0.2 + 0.6 * PodHash33(cell)));
                    float px = max(fwidth(g.x), 0.02) * 1.4;
                    float dots = step(0.9, h) * saturate(1.0 - dist / max(0.2, px)) * land * (1.0 - cloud * 0.85);
                    float3 bio = lerp(float3(0.25, 0.95, 1.0), float3(1.0, 0.68, 0.22), step(0.965, h));
                    col += bio * dots * night * 1.6;
                    col += float3(0.01, 0.05, 0.055) * land * night * smoothstep(0.45, 0.75, PodFbm3(p * 7.0));

                    float3 lc = floor(p * 9.0);
                    float slot = floor(_PodTime * 5.0 + PodHash13(lc) * 13.0);
                    float bolt = step(0.985, PodHash13(lc + slot * 1.71));
                    float spot = saturate(1.0 - length(frac(p * 9.0) - 0.5) * 2.2);
                    col += float3(0.55, 0.65, 1.0) * bolt * spot * cloud * night * 2.5;

                    col += rim * lerp(float3(0.03, 0.1, 0.25), float3(0.45, 0.72, 1.0), day) * 1.3;
                }
                else
                {
                    float3 p = Spin(n, _Spin * 0.3);
                    float warp = PodFbm3(p * 3.0) * 3.0;
                    float band = sin(p.y * 26.0 + warp) * 0.5 + 0.5;
                    float band2 = sin(p.y * 61.0 + warp * 2.0) * 0.5 + 0.5;
                    float3 albedo = lerp(float3(0.34, 0.26, 0.42), float3(0.62, 0.55, 0.7), band);
                    albedo = lerp(albedo, float3(0.25, 0.42, 0.48), band2 * 0.35);
                    col = albedo * day * 1.3 + rim * float3(0.4, 0.35, 0.6) * day;
                    col += albedo * 0.02;
                }

                return half4(col * _Brightness, 1.0);
            }
            ENDHLSL
        }
    }
}
