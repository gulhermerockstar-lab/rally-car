Shader "RallyCar/Lago"
{
    // Item 7: lago congelado que espelha a paisagem (câmera refletida, ver LakeReflection.cs).
    Properties
    {
        [NoScaleOffset] _GeloMapa ("Gelo: normal XY, trinca B, rugosidade A", 2D) = "grey" {}
        [NoScaleOffset] _NeveMapa ("Neve", 2D) = "grey" {}
        _Fundo ("Cor funda", Color) = (0.02, 0.07, 0.09, 1)
        _Raso ("Cor da agua rasa", Color) = (0.1, 0.4, 0.4, 1)
        _Agua ("0 = gelo; acima disso, agua com ondas deste tamanho", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest+40" } // depois do chão, que aparece através da água rasa
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Fundo, _Raso;
            half _Agua;
        CBUFFER_END
        TEXTURE2D(_GeloMapa); SAMPLER(sampler_GeloMapa);
        TEXTURE2D(_NeveMapa); SAMPLER(sampler_NeveMapa);
        half _CeuSol; // 0 com o céu fechado (Atmosphere.cs)
        TEXTURE2D(_ReflexoLago); SAMPLER(sampler_ReflexoLago);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One Zero
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ RALLY_REFLEXO
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ RALLY_LEVE RALLY_EXTREMO

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                // A água sobe e desce um palmo: na praia rasa, a linha da beira avança e recua.
                o.positionWS.y += _Agua * 0.07 * sin(_Time.y * 0.55 + (o.positionWS.x + o.positionWS.z) * 0.02);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                // A malha guarda o raso como uma curva suave; desfeita a curva, sobra a distância até a beira.
                o.cor.g = 0.5 + sin(asin(clamp(1.0 - 2.0 * v.cor.r, -1.0, 1.0)) * 0.33333333);
                return o;
            }

            /// Mar e lago: fundo que aparece no raso, ondas que se cruzam, arrebentação que corre para a praia e espuma rendada na beira.
            half4 Mar(Saida i, half3 V)
            {
                float2 p = i.positionWS.xz;
                float t = _Time.y, longe = length(_WorldSpaceCameraPos - i.positionWS);
                half mar = saturate(_Agua * 2.0 - 1.0); // 0 no lago: sem arrebentação
                half2 o1 = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.045 + float2(0.020, 0.013) * t).xy - 0.5;
                half2 o2 = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p.yx * 0.017 - float2(0.007, 0.011) * t).xy - 0.5;
                half2 onda = o1 * 1.1 + o2 * 1.2;
            #if !defined(RALLY_LEVE)
                onda += (SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.17 + float2(-0.031, 0.022) * t).xy - 0.5) * 0.8;
                // Pingos da chuva arrepiam a água de perto.
                if (_Chuva > 0.02) onda += (SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.9 + float2(0.37, -0.29) * t).xy - 0.5) * (1.6 * _Chuva * saturate(1.5 - longe / 30.0));
            #endif
                onda *= _Agua * lerp(0.55, 0.20, saturate(longe / 420.0)) * (1.0 + 0.5 * _Chuva);
                half3 n = normalize(half3(onda.x, 1.0, onda.y));

                half fora = i.cor.g; // 0 na beira, 1 onde já não dá pé
                half4 bolha = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.11 + onda * 0.4 + float2(0.006, -0.004) * t);
                half renda = smoothstep(0.40, 0.66, bolha.b);

                // Linhas de onda: frente marcada do lado da praia e espuma que se desfaz atrás.
                half fase = frac((1.0 - fora) * 4.2 - t * 0.085 + (o2.x + o2.y) * 1.3 + bolha.b * 0.10);
                half crista = smoothstep(0.50, 0.97, fase) * (1.0 - smoothstep(0.97, 1.0, fase)) * mar * smoothstep(0.62, 0.22, fora);
                half beira = smoothstep(0.10, 0.0, fora + (bolha.b - 0.5) * 0.10 + 0.02 * sin(t * 0.55 + p.y * 0.07));
                half espuma = saturate(crista * (0.25 + renda) + beira * (0.35 + 0.65 * renda) * lerp(0.45, 1.0, mar));
            #if !defined(RALLY_LEVE)
                // Mar mexido na tempestade: carneirinhos ao longe.
                espuma = saturate(espuma + mar * _Chuva * 0.7 * smoothstep(0.16, 0.30, o1.x + o2.y) * renda);
            #endif

                // Quanto mais fundo, menos se vê o chão e mais se vê a cor da água.
                half fundo = 1.0 - exp2(-fora * lerp(8.0, 11.0, mar));
                // O turquesa é o sol entrando na água: some com o céu fechado e à noite.
                half3 clara = lerp(dot(_Raso.rgb, half3(0.3, 0.4, 0.3)) * half3(0.62, 0.86, 0.84), _Raso.rgb * 0.85, 0.15 + 0.85 * _CeuSol * (1.0 - _Noite.x));
                half3 corpo = lerp(clara, _Fundo.rgb, smoothstep(0.06, 0.80, fora)) * (1.0 + 0.5 * crista);
                corpo = lerp(corpo, half3(0.60, 0.64, 0.66), espuma);

                InputData da = MontarInput(i.positionWS, n, V, i.positionCS);
                Light astro;
                half3 cor = Iluminar(da, MontarSuperficie(corpo, 0.0, 0.1, 1.0), 1.0, astro);
                // De longe as ondas escondem o rasante: a água nunca vira um espelho perfeito no horizonte.
                half vista = 0.02 + 0.98 * pow(0.95 - 0.95 * saturate(dot(n, V)), 5.0);
                half3 ceu;
            #if defined(RALLY_REFLEXO)
                if (mar < 0.5) // a câmera espelhada está na altura do lago; no mar ela mostraria a paisagem errada
                {
                    float2 tela = da.normalizedScreenSpaceUV + onda * 0.18;
                    tela.x = 1.0 - tela.x;
                    ceu = SAMPLE_TEXTURE2D_LOD(_ReflexoLago, sampler_ReflexoLago, tela, 0).rgb;
                }
                else
            #endif
                {
                    half3 volta = reflect(-V, n);
                    volta.y = abs(volta.y) + 0.06;
                    ceu = GlossyEnvironmentReflection(normalize(volta), 0.16, 1.0);
                #if defined(RALLY_EXTREMO)
                    half4 visto = Tela(i.positionWS, normalize(volta), 0.010);
                    ceu = lerp(ceu, visto.rgb, visto.a);
                #endif
                }
                half limpa = 1.0 - espuma;
                cor = lerp(cor, ceu, vista * limpa);
                // Caminho do sol: um brilho largo e fraco com faíscas por cima.
                half brilho = saturate(dot(n, normalize(V + astro.direction)));
                cor += astro.color * ((pow(brilho, 90.0) * 0.16 + pow(brilho, 700.0) * 2.2) * limpa);
                half alfa = saturate(max(max(fundo, espuma), vista) + 0.06);
                return half4(AplicarNevoa(cor, i.positionWS), alfa);
            }

            half4 frag(Saida i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                if (_Agua > 0.0) return Mar(i, V);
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
