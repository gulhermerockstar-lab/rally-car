Shader "RallyCar/Lago"
{
    // Item 7: lago congelado que espelha a paisagem (câmera refletida, ver LakeReflection.cs).
    Properties
    {
        [NoScaleOffset] _GeloMapa ("Gelo: normal XY, trinca B, rugosidade A", 2D) = "grey" {}
        [NoScaleOffset] _NeveMapa ("Neve", 2D) = "grey" {}
        _Fundo ("Cor funda", Color) = (0.02, 0.07, 0.09, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Fundo;
        CBUFFER_END
        TEXTURE2D(_GeloMapa); SAMPLER(sampler_GeloMapa);
        TEXTURE2D(_NeveMapa); SAMPLER(sampler_NeveMapa);
        TEXTURE2D(_ReflexoLago); SAMPLER(sampler_ReflexoLago);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ RALLY_REFLEXO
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
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                half4 a = SAMPLE_TEXTURE2D(_GeloMapa, sampler_GeloMapa, p * 0.055);
                // Trincas mais fundas deslocam com o olhar (paralaxe), dando espessura ao gelo.
                half4 b = SAMPLE_TEXTURE2D(_GeloMapa, sampler_GeloMapa, (p - V.xz / max(V.y, 0.15) * 0.35) * 0.031 + 0.4);
                half4 sopro = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.021 + 0.2);
                half4 fina = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.24);

                half neve = smoothstep(0.52, 0.72, i.cor.r * 0.9 + (sopro.b - 0.5) * 0.95 + (fina.b - 0.5) * 0.35);
                half2 nxy = lerp((a.xy - 0.5) * 0.10, (fina.xy - 0.5) * 1.1, neve);
                half3 N = normalize(half3(nxy.x, 1.0, nxy.y));

                half trinca = saturate(a.b * 0.9 + b.b * 0.55);
                half3 albedo = lerp(lerp(_Fundo.rgb, half3(0.42, 0.56, 0.62), trinca * 0.75), half3(0.88, 0.91, 0.95), neve);
                half rugoso = lerp(a.a * 0.5, 0.85, neve);

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                Light sol;
                half3 cor = Iluminar(dados, MontarSuperficie(albedo, 0.0, lerp(0.35, 0.2, neve), 1.0), SombraPronta(p), sol);

                half fresnel = 0.05 + 0.95 * pow(1.0 - saturate(dot(N, V)), 5.0);
                half3 espelho;
            #if defined(RALLY_REFLEXO)
                // A câmera refletida desenha com X invertido (assim não precisa inverter as faces).
                float2 uv = dados.normalizedScreenSpaceUV + nxy * 0.35;
                uv.x = 1.0 - uv.x;
                espelho = SAMPLE_TEXTURE2D(_ReflexoLago, sampler_ReflexoLago, uv).rgb;
            #else
                espelho = GlossyEnvironmentReflection(reflect(-V, N), rugoso * 0.6, 1.0);
            #endif
                cor = lerp(cor, espelho, saturate(fresnel * 1.15 + 0.10) * (1.0 - neve) * (1.0 - trinca * 0.35));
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
