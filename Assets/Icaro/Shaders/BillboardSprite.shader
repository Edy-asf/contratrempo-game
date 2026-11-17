// Sprite que olha para a câmera girando só no eixo vertical (estilo Doom), calculado na placa de vídeo: cada vértice
// guarda o pé do sprite (TEXCOORD2, espaço do objeto) e o canto em relação a ele (TEXCOORD1: x na horizontal, já com
// o tamanho e o espelhamento; y na altura). Assim milhares de sprites viram uma malha por bloco, sem girar objetos no
// processador. A luz é a mesma do Lit dos sprites (sem brilho especular nem reflexos, recorte por alfa, emissão
// opcional, névoa, sombras recebidas); não projeta sombra (como antes).
// Animação opcional (_Frames > 1): a textura é uma tira de quadros lado a lado; cada sprite começa num quadro sorteado
// pelo próprio pé e troca de quadro a _FrameRate por segundo. Com _TimeFollow 1, o relógio também anda com o
// multiplicador de tempo (soma o relógio das nuvens, _IcaroCloudTime, que anda multiplicador - 1 por segundo).
// Vento opcional (_Wind > 0): o alto do sprite balança para os lados (fração da altura, em rajadas que variam de um
// sprite para o outro), no relógio do mundo: com o tempo congelado, as plantas param inclinadas onde estavam.
Shader "Icaro/BillboardSprite"
{
    Properties
    {
        [MainTexture] _BaseMap("Textura", 2D) = "white" {}
        [MainColor] _BaseColor("Cor", Color) = (1, 1, 1, 1)
        _Cutoff("Recorte", Range(0, 1)) = 0.5
        _EmissionMap("Brilho", 2D) = "black" {}
        [HDR] _EmissionColor("Cor do brilho", Color) = (0, 0, 0, 1)
        _Frames("Quadros da animação", Float) = 1
        _FrameRate("Quadros por segundo", Float) = 8
        _TimeFollow("Segue o multiplicador (0 a 1)", Range(0, 1)) = 0
        _Wind("Vento (balanço do alto, fração da altura)", Range(0, 0.3)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half4 _EmissionColor;
            float _Frames;
            float _FrameRate;
            float _TimeFollow;
            float _Wind;
        CBUFFER_END

        float _IcaroCloudTime;
        // Relógio do mundo (KairosClock): parado fora de combate; sem ele (_IcaroWorldClockOn 0), o relógio normal
        float _IcaroWorldTime;
        float _IcaroWorldClockOn;

        // Quadro da animação deste sprite (tira horizontal de _Frames quadros)
        float2 AnimatedUV(float2 uv, float3 pivot)
        {
            float frames = max(_Frames, 1.0);
            if (frames < 1.5)
                return uv;
            float seed = frac(sin(dot(pivot, float3(12.9898, 78.233, 37.719))) * 43758.5453);
            float clock = lerp(_Time.y, _IcaroWorldTime, _IcaroWorldClockOn) + _IcaroCloudTime * _TimeFollow;
            float frame = floor(fmod(clock * _FrameRate + seed * frames, frames));
            return float2((uv.x + frame) / frames, uv.y);
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            float2 corner : TEXCOORD1;
            float3 pivot : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // Posição e normal no mundo do canto deste vértice, com o sprite virado para a câmera
        void Billboard(Attributes input, out float3 positionWS, out half3 normalWS)
        {
            float3 pivotWS = TransformObjectToWorld(input.pivot);
            float3 away = pivotWS - _WorldSpaceCameraPos;
            away.y = 0;
            away = dot(away, away) > 1e-6 ? normalize(away) : float3(0, 0, 1);
            float3 right = normalize(cross(float3(0, 1, 0), away));
            positionWS = pivotWS + right * input.corner.x + float3(0, input.corner.y, 0);
            if (_Wind > 0)
            {
                // Rajada que anda pelo mundo (ondas do vento passando) e um tremor próprio de cada sprite
                float clock = lerp(_Time.y, _IcaroWorldTime, _IcaroWorldClockOn);
                float seed = frac(sin(dot(pivotWS.xz, float2(12.9898, 78.233))) * 43758.5453);
                float gust = sin(clock * 0.9 - dot(pivotWS.xz, float2(0.045, 0.03))) * 0.5 + 0.5;
                float sway = sin(clock * (1.6 + seed) + seed * 6.2832) * (0.35 + 0.65 * gust) + gust * 0.6;
                float bend = input.corner.y * input.corner.y / max(input.corner.y, 0.5);
                positionWS.xz += float2(0.8, 0.6) * (_Wind * bend * sway);
            }
            normalWS = (half3)(-away);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _EMISSION
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #define _ALPHATEST_ON 1
            #define _SPECULARHIGHLIGHTS_OFF 1
            #define _ENVIRONMENTREFLECTIONS_OFF 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS;
                half3 normalWS;
                Billboard(input, positionWS, normalWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(AnimatedUV(input.uv, input.pivot), _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                clip(albedo.a - _Cutoff);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo.rgb;
                surface.alpha = 1;
                surface.metallic = 0;
                surface.smoothness = 0;
                surface.occlusion = 1;
                surface.specular = 0;
            #if defined(_EMISSION)
                surface.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;
            #endif

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS;
                half3 normalWS;
                Billboard(input, positionWS, normalWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(AnimatedUV(input.uv, input.pivot), _BaseMap);
                return output;
            }

            half Frag(Varyings input) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
