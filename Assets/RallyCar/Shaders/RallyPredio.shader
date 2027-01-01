Shader "RallyCar/Predio"
{
    // Cidade: paredes com janelas calculadas (sem textura), calçadas, postes e casas em uma malha só.
    // UV.x = janelas ao longo da parede, UV.y = andares; UV negativo = superfície lisa.
    Properties
    {
        [NoScaleOffset] _Parede ("Foto de parede: relevo e manchas", 2D) = "grey" {}
        _Liso ("Lisura", Range(0, 1)) = 0.15
        _Realce ("Brilho da luz própria", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _Liso, _Realce;
        CBUFFER_END
        TEXTURE2D(_Parede); SAMPLER(sampler_Parede);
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

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 peca : TEXCOORD1; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(Inteira(v.positionOS.xyz, v.peca.x));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                return o;
            }

            // Retângulo dentro da célula, com borda da largura de um ponto da tela.
            half Caixa(float2 f, float2 meio, float2 metade, float2 w)
            {
                float2 d = (metade - abs(f - meio)) / w + 0.5;
                return saturate(d.x) * saturate(d.y);
            }

            // Ruído suave para manchas de chuva e reboco.
            half Mancha(float2 p)
            {
                float2 c = floor(p), f = p - c;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Aleatorio(c), Aleatorio(c + float2(1, 0)), f.x), lerp(Aleatorio(c + float2(0, 1)), Aleatorio(c + 1.0), f.x), f.y);
            }

            half4 frag(Saida i) : SV_Target
            {
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS), N = normalize(i.normalWS);
                half3 albedo = CorVertice(i.cor.rgb);
                float2 celula = floor(i.uv), f = i.uv - celula, w = fwidth(i.uv) + 0.001;
                half proprio = step(i.uv.x, -1.5), parede = step(-0.5, i.uv.x), terreo = step(i.uv.y, 1.0);
                // Longe as janelas viram uma média: nada de cintilar.
                half perto = saturate(1.6 - max(w.x, w.y) * 2.2);
                half vao = lerp(Caixa(f, float2(0.5, 0.52), float2(0.31, 0.27), w), Caixa(f, float2(0.5, 0.40), float2(0.44, 0.36), w), terreo);
                half vidro = lerp(0.33, vao, perto) * parede;
                half moldura = lerp(0.0, lerp(Caixa(f, float2(0.5, 0.52), float2(0.36, 0.32), w), Caixa(f, float2(0.5, 0.82), float2(0.5, 0.07), w), terreo), perto) * parede;
                half laje = Caixa(float2(0.5, f.y), float2(0.5, 0.02), float2(0.6, 0.035), w) * parede * perto;
                half sorte = Aleatorio(celula + 3.0);
                albedo = lerp(albedo, lerp(albedo * 1.25, half3(0.45, 0.10, 0.06) * (0.6 + sorte), terreo), moldura);
                albedo *= 1.0 - 0.35 * laje;
                // Parede de verdade não é lisa: escorridos embaixo das janelas, reboco manchado e base suja.
                float2 q = float2(i.positionWS.x + i.positionWS.z, i.positionWS.y);
                half escorre = Mancha(float2(q.x * 2.3, q.y * 0.22)), reboco = Mancha(q * 0.55);
                half3 muro = SAMPLE_TEXTURE2D(_Parede, sampler_Parede, q * 0.19).rgb;
                albedo *= lerp(1.0, (0.80 + 0.24 * reboco) * lerp(1.0, muro.b * 2.0, 0.75) * (0.84 + 0.22 * escorre) * (0.72 + 0.28 * saturate(i.uv.y * 1.6)), parede);
                // Janela funda: a sombra do vão cai no alto e de um lado do vidro. Cortina em parte delas e uma travessa no meio.
                half2 dentro = lerp((f - float2(0.5, 0.52)) / float2(0.31, 0.27), (f - float2(0.5, 0.40)) / float2(0.44, 0.36), terreo);
                half recuo = (1.0 - smoothstep(0.62, 0.95, dentro.y)) * (0.55 + 0.45 * smoothstep(-1.0, -0.72, dentro.x));
                half sorte2 = Aleatorio(celula + 11.0), cortina = step(0.45, sorte2) * (1.0 - terreo) * step(0.25 + 0.75 * (sorte2 - 0.45), abs(dentro.x));
                half dobra = 0.75 + 0.25 * sin(dentro.x * 42.0);
                half3 fundo = lerp(half3(0.018, 0.024, 0.032), half3(0.30, 0.28, 0.25) * dobra * (0.5 + 0.5 * sorte), cortina * perto) * lerp(1.0, recuo, perto);
                half travessa = perto * vidro * (1.0 - terreo) * saturate((0.055 - min(abs(dentro.x), abs(dentro.y - 0.35))) / max(w.x * 3.2, 0.02) + 0.5);
                albedo = lerp(albedo, lerp(fundo, half3(0.34, 0.34, 0.33), travessa), vidro);
                vidro *= 1.0 - travessa;
                N = normalize(N + (half3(N.z, 0.0, -N.x) * (muro.x - 0.5) + half3(0.0, 1.0, 0.0) * (muro.y - 0.5)) * parede * (1.0 - vidro) * 0.9);

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                Light sol;
                // Só o chão usa a sombra pronta; nas paredes ela não corresponde à altura.
                half pronta = lerp(1.0, SombraPronta(i.positionWS.xz), step(0.9, N.y) * (1.0 - parede));
                half3 cor = Iluminar(dados, MontarSuperficie(albedo * (1.0 - 0.28 * _Chuva * (1.0 - vidro)), 0.0, lerp(lerp(_Liso, 0.30 + 0.45 * saturate(N.y), _Chuva), 0.75, vidro), i.cor.a), pronta, sol);
                half fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(N, V)), 5.0);
                cor += GlossyEnvironmentReflection(reflect(-V, N), 0.08, i.cor.a) * fresnel * vidro * lerp(1.0, 0.35 + 0.65 * recuo, perto);
                // Algumas luzes já acesas no fim da tarde.
                // À noite, bem mais delas, e algumas com cor de televisão ou de letreiro.
                half3 lampada = lerp(half3(1.0, 0.62, 0.28), sorte2 < 0.2 ? half3(0.35, 0.65, 1.0) : sorte2 > 0.92 ? half3(1.0, 0.25, 0.65) : half3(1.0, 0.70, 0.40), _Noite.x * 0.9);
                cor += lampada * (1.0 + _Noite.x * 0.35) * vidro * step(0.80 - 0.35 * terreo - 0.30 * _Noite.x, lerp(sorte, Aleatorio(celula + 23.0), _Noite.x)) * lerp(0.55, (0.35 + 0.65 * saturate(0.6 - dentro.y * 0.5)) * recuo * (1.0 - 0.5 * cortina), perto);
                cor += (i.uv.y > 8.0 ? half3(2.2, 1.25, 0.55) : albedo * i.uv.y) * proprio * _Realce * lerp(1.0, _Noite.x, step(i.uv.x, -2.5)); // -3 = só à noite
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
            #define RALLY_QUEBRA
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
            #define RALLY_QUEBRA
            #include "RallyPassos.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
