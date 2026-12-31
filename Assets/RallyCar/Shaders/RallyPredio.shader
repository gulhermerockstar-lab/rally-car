Shader "RallyCar/Predio"
{
    // Cidade: paredes com janelas calculadas (sem textura), calçadas, postes e casas em uma malha só.
    // UV.x = janelas ao longo da parede, UV.y = andares; UV negativo = superfície lisa.
    Properties
    {
        _Liso ("Lisura", Range(0, 1)) = 0.15
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _Liso;
        CBUFFER_END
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

            // Retângulo dentro da célula, com borda da largura de um ponto da tela.
            half Caixa(float2 f, float2 meio, float2 metade, float2 w)
            {
                float2 d = (metade - abs(f - meio)) / w + 0.5;
                return saturate(d.x) * saturate(d.y);
            }

            half4 frag(Saida i) : SV_Target
            {
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS), N = normalize(i.normalWS);
                half3 albedo = CorVertice(i.cor.rgb);
                float2 celula = floor(i.uv), f = i.uv - celula, w = fwidth(i.uv) + 0.001;
                half parede = step(-0.5, i.uv.x), terreo = step(i.uv.y, 1.0);
                // Longe as janelas viram uma média: nada de cintilar.
                half perto = saturate(1.6 - max(w.x, w.y) * 2.2);
                half vao = lerp(Caixa(f, float2(0.5, 0.52), float2(0.31, 0.27), w), Caixa(f, float2(0.5, 0.40), float2(0.44, 0.36), w), terreo);
                half vidro = lerp(0.33, vao, perto) * parede;
                half moldura = lerp(0.0, lerp(Caixa(f, float2(0.5, 0.52), float2(0.36, 0.32), w), Caixa(f, float2(0.5, 0.82), float2(0.5, 0.07), w), terreo), perto) * parede;
                half laje = Caixa(float2(0.5, f.y), float2(0.5, 0.02), float2(0.6, 0.035), w) * parede * perto;
                half sorte = Aleatorio(celula + 3.0);
                albedo = lerp(albedo, lerp(albedo * 1.25, half3(0.45, 0.10, 0.06) * (0.6 + sorte), terreo), moldura);
                albedo *= 1.0 - 0.35 * laje;
                albedo = lerp(albedo, half3(0.018, 0.024, 0.032), vidro);

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                Light sol;
                // Só o chão usa a sombra pronta; nas paredes ela não corresponde à altura.
                half pronta = lerp(1.0, SombraPronta(i.positionWS.xz), step(0.9, N.y) * (1.0 - parede));
                half3 cor = Iluminar(dados, MontarSuperficie(albedo, 0.0, lerp(_Liso, 0.75, vidro), i.cor.a), pronta, sol);
                half fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(N, V)), 5.0);
                cor += GlossyEnvironmentReflection(reflect(-V, N), 0.08, i.cor.a) * fresnel * vidro;
                // Algumas luzes já acesas no fim da tarde.
                cor += half3(1.0, 0.62, 0.28) * vidro * step(0.80 - 0.35 * terreo, sorte) * 0.75;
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
