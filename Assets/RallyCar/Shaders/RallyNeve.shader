Shader "RallyCar/Neve"
{
    // Neve do campo, neve batida da estrada e placas de gelo.
    // Itens 1 (ruído procedural), 2 (mapa de normais), 3 (mapa de rugosidade) e 8 (luz dentro da neve).
    Properties
    {
        [NoScaleOffset] _NeveMapa ("Neve: normal XY, altura B, brilho A", 2D) = "grey" {}
        [NoScaleOffset] _GeloMapa ("Gelo: normal XY, trinca B, rugosidade A", 2D) = "grey" {}
        _CorInterna ("Cor da luz dentro da neve", Color) = (0.45, 0.68, 1, 1)
        _Relevo ("Forca do relevo", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _CorInterna;
            half _Relevo;
        CBUFFER_END
        TEXTURE2D(_NeveMapa); SAMPLER(sampler_NeveMapa);
        TEXTURE2D(_GeloMapa); SAMPLER(sampler_GeloMapa);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ RALLY_LEVE

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                return o;
            }

            half4 frag(Saida i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half gelo = i.cor.r, ao = i.cor.g, batida = i.cor.b;
                float3 paraCamera = _WorldSpaceCameraPos - i.positionWS;
                float dist = length(paraCamera);
                half3 V = paraCamera / dist;

                // Três escalas de ruído, giradas entre si para esconder a repetição.
                half4 fino = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.31);
                half4 medio = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 0.067);
                half4 grande = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p.yx * 0.0125 + 0.37);
                half2 solta = (fino.xy - 0.5) * 1.3 + (medio.xy - 0.5) * 1.5 + (grande.xy - 0.5) * 0.7;

                // Estrada: sulcos esticados no sentido do movimento (UV = lateral, distância).
                half4 sulco = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, float2(i.uv.x * 0.42, i.uv.y * 0.034));
                half4 grao = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, i.uv * 0.9);
                half2 pisada = half2((sulco.x - 0.5) * 2.1, (sulco.y - 0.5) * 0.25) + (grao.xy - 0.5) * 0.7;
                half4 vidro = SAMPLE_TEXTURE2D(_GeloMapa, sampler_GeloMapa, p * 0.13);

                // O gelo aparece primeiro nos sulcos: a borda segue o relevo, não um degradê liso.
                half mascara = saturate((gelo - 0.5 + (sulco.b - 0.5) * 0.9) * 4.0 + 0.5) * step(0.02, gelo);
                half2 nxy = lerp(lerp(solta, pisada, batida), (vidro.xy - 0.5) * 0.35, mascara) * _Relevo;

                half3 N = normalize(i.normalWS);
                half3 T = normalize(cross(N, half3(0, 0, 1))), B = cross(T, N);
                N = normalize(N + T * nxy.x + B * nxy.y);

                half altura = fino.b * 0.45 + medio.b * 0.35 + grande.b * 0.2;
                half3 corSolta = lerp(half3(0.80, 0.85, 0.92), half3(0.95, 0.96, 0.975), altura);
                half3 corBatida = lerp(half3(0.55, 0.60, 0.67), half3(0.84, 0.87, 0.91), saturate(sulco.b * 1.25 + (grao.b - 0.5) * 0.5));
                half3 corGelo = lerp(half3(0.13, 0.21, 0.27), half3(0.55, 0.66, 0.73), saturate(vidro.b * 0.9 + 0.12));
                half3 albedo = lerp(lerp(corSolta, corBatida, batida), corGelo, mascara);

                // Rugosidade: neve fosca, estrada semi-polida, gelo espelhado.
                half liso = lerp(lerp(0.22, 0.30 + 0.28 * (1.0 - sulco.b), batida), 1.0 - vidro.a * 0.55, mascara);
                ao *= lerp(0.78 + 0.22 * altura, 1.0, mascara);

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                SurfaceData sup = MontarSuperficie(albedo, 0.0, liso, ao);
                half3 cor = UniversalFragmentPBR(dados, sup).rgb;

            #if !defined(RALLY_LEVE)
                // Espalhamento interno: a luz contorna o relevo, atravessa cristas contra o sol e azula a sombra.
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                Light sol = GetMainLight(dados.shadowCoord);
                #else
                Light sol = GetMainLight();
                #endif
                half ndl = dot(N, sol.direction), neve = 1.0 - mascara;
                half envolve = saturate((ndl + 0.42) / 1.42) - saturate(ndl);
                half contra = pow(saturate(dot(V, -normalize(sol.direction + N * 0.35))), 5.0);
                half3 dentro = _CorInterna.rgb * sol.color * neve;
                cor += dentro * albedo * (envolve * 0.34 + contra * altura * 0.5) * (0.12 + 0.88 * sol.shadowAttenuation);

                // Cristais: poucos pontos acendem conforme o ângulo da câmera.
                float2 celula = floor(p * 46.0);
                half sorte = Aleatorio(celula);
                half angulo = frac(sorte * 17.0 + dot(V, half3(3.1, 5.3, 4.1)) * 2.2);
                half brilho = step(0.965, sorte) * smoothstep(0.90, 1.0, angulo) * saturate(1.0 - dist / 16.0);
                cor += brilho * neve * sol.color * sol.shadowAttenuation * saturate(ndl + 0.3) * 1.6;
            #endif
                return half4(AplicarNevoa(cor, i.positionWS), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertSombra
            #pragma fragment FragVazio
            #include "RallyPassos.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertProfundidade
            #pragma fragment FragVazio
            #include "RallyPassos.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
