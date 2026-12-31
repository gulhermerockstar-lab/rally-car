Shader "RallyCar/Carro"
{
    // Um material para o carro inteiro: UV.x = tinta da equipe, UV.y = tipo de material
    // (0 pintura, 1 vidro, 2 borracha, 3 metal, 4 farol, 5 freio, 6 tecido).
    Properties
    {
        _Cor ("Cor da equipe", Color) = (0.72, 0.03, 0.02, 1)
        _Cor2 ("Cor do adesivo", Color) = (0.9, 0.9, 0.88, 1)
        _CorRoda ("Cor das rodas", Color) = (0.55, 0.40, 0.14, 1)
        _CorFarol ("Cor dos farois", Color) = (1, 0.97, 0.9, 1)
        _CorBarro ("Neve, poeira ou lama grudada", Color) = (0.915, 0.934, 0.957, 1)
        _Adesivo ("Desenho do adesivo (0 a 6)", Float) = 0
        _Acabamento ("0 brilhante, 1 metalica, 2 fosca", Float) = 0
        [NoScaleOffset] _NeveMapa ("Ruido da neve", 2D) = "grey" {}
        _Sujeira ("Neve grudada", Range(0, 1)) = 0.6
        _Farol ("Farol", Range(0, 8)) = 4
        _Freio ("Freio", Range(0, 8)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Cor, _Cor2, _CorRoda, _CorFarol, _CorBarro;
            half _Adesivo, _Acabamento, _Sujeira, _Farol, _Freio;
        CBUFFER_END
        TEXTURE2D(_NeveMapa); SAMPLER(sampler_NeveMapa);

        // Adesivos desenhados por conta: servem em qualquer carroceria e não pedem textura. p em metros, no espaço do carro.
        half Faixa(float d, float meia) { return saturate((meia - abs(d)) / (fwidth(d) + 0.002) + 0.5); }
        half Lado(float d) { return saturate(d / (fwidth(d) + 0.002) + 0.5); }
        half Adesivo(float3 p, half cima)
        {
            half n = floor(_Adesivo + 0.5);
            float x = abs(p.x), raio = p.z * 0.8 + p.y * 1.3;
            if (n < 0.5) return 0.0;
            if (n < 1.5) return Faixa(x - 0.20, 0.10) * cima;                                         // duas faixas
            if (n < 2.5) return max(Faixa(raio - 0.62, 0.16), max(Faixa(raio - 0.28, 0.08), Faixa(raio - 0.08, 0.035))) * (1.0 - cima * 0.999); // raio lateral
            if (n < 3.5) return Lado(0.62 + 0.10 * p.z - p.y);                                        // saia e blusa
            if (n < 4.5) { float2 q = floor(float2(cima > 0.5 ? p.x : p.y, p.z) / 0.14); return frac((q.x + q.y) * 0.5) * 2.0 * Lado(-0.95 - p.z); } // quadriculado
            if (n < 5.5) return Lado(p.z - 0.55 + 0.32 * sin(p.y * 9.0) * (0.6 + 0.4 * sin(p.y * 23.0 + 1.0)) - x * 0.35 * cima); // chamas
            float2 c = floor(float2(p.z, p.y + p.x * 0.9) / 0.17);                                   // blocos
            return step(0.60, Aleatorio(c + 7.0));
        }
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
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; float3 positionOS : TEXCOORD3; half3 normalOS : TEXCOORD4; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                return o;
            }

            half4 frag(Saida i) : SV_Target
            {
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                half3 N = normalize(i.normalWS);
                half tipo = floor(i.uv.y + 0.5);
                half3 tinta = lerp(_Cor.rgb, _Cor2.rgb, Adesivo(i.positionOS, smoothstep(0.45, 0.62, abs(i.normalOS.y)))) * 1.35;
                // UV.x: 0 = cor própria da peça, 1 = pintura, 2 = cor da roda.
                half3 albedo = CorVertice(i.cor.rgb) * (i.uv.x > 1.5 ? _CorRoda.rgb : lerp(half3(1, 1, 1), tinta, i.uv.x));
                half pintura = step(tipo, 0.5), vidro = step(abs(tipo - 1.0), 0.5), metal = step(abs(tipo - 3.0), 0.5), farol = step(abs(tipo - 4.0), 0.5), freio = step(abs(tipo - 5.0), 0.5);

                // Rugosidade por material: borracha e tecido foscos, pintura e vidro polidos.
                half fosca = step(1.5, _Acabamento), metalica = step(0.5, _Acabamento) - fosca;
                half liso = 0.18 + pintura * (0.50 - 0.32 * fosca) + vidro * 0.77 + metal * 0.48 + (farol + freio) * 0.6;

                // Neve grudada: mais embaixo e atrás das rodas, com borda irregular.
                half ruido = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, i.positionOS.zy * 0.9 + i.positionOS.x * 0.3).b;
                half baixo = saturate(1.05 - i.positionOS.y * 1.45) + saturate(-i.positionOS.z - 1.55) * 0.9;
                half suja = smoothstep(0.42, 0.62, baixo * 0.62 + (ruido - 0.5) * 0.75) * _Sujeira * (1.0 - max(farol, vidro));
                albedo = lerp(albedo, _CorBarro.rgb, suja * 0.85);
                liso = lerp(liso, 0.2, suja);

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                SurfaceData sup = MontarSuperficie(albedo, (metal * 0.85 + pintura * metalica * 0.45) * (1.0 - suja), liso, i.cor.a);
                Light sol;
                half3 cor = Iluminar(dados, sup, SombraPronta(i.positionWS.xz + _NevoaSolDir.xz * 1.5), sol);

                // Verniz: segunda camada de reflexo, nítida, só na pintura e no vidro.
                half fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(N, V)), 5.0);
                half verniz = max(pintura * (1.0 - suja) * (1.0 - fosca), vidro);
                cor += GlossyEnvironmentReflection(reflect(-V, N), 0.06, i.cor.a) * fresnel * verniz;

                cor += albedo * _CorFarol.rgb * farol * _Farol * (0.35 + 0.65 * saturate(dot(N, V))) + albedo * freio * _Freio;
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
