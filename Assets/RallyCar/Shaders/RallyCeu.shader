Shader "RallyCar/Ceu"
{
    // Fotos de céus de verdade, do horizonte para cima (Atmosphere.cs); duas ao mesmo tempo durante a passagem de uma hora para outra.
    Properties
    {
        [NoScaleOffset] _CeuReserva ("Panorama de reserva", 2D) = "grey" {}
        _Exposicao ("Exposicao", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ RALLY_LEVE
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Exposicao;
            CBUFFER_END
            TEXTURE2D(_CeuReserva); SAMPLER(sampler_CeuReserva);
            TEXTURE2D(_CeuMapa); TEXTURE2D(_CeuMapa2);
            half _CeuMistura, _CeuPronto, _CeuSol; // _CeuSol: 0 com o céu fechado
            float4 _CeuDisco; // onde o sol está na foto (ou a lua): um pouco abaixo de onde vem a luz

            struct Entrada { float4 positionOS : POSITION; };
            struct Saida { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }
            // Estrelas nítidas: um ponto por casa de uma grade, com brilho e cor sorteados.
            half3 Estrelas(float3 d)
            {
                float2 p = d.xz / (1.0 + d.y) * 118.0, casa = floor(p), q = p - casa - 0.5;
                float a = Aleatorio(casa + 17.0), b = Aleatorio(casa + 71.0);
                q -= (float2(a, b) - 0.5) * 0.7;
                half forca = saturate(frac(a * 57.31 + b * 91.7) * 8.0 - 7.0); // uma casa em cada oito
                return lerp(half3(1.0, 0.82, 0.62), half3(0.72, 0.85, 1.0), a) * ((0.10 + 2.6 * forca * forca * forca) * step(0.001, forca) * smoothstep(0.15, 0.03, length(q)) * smoothstep(0.03, 0.30, d.y));
            }
            half4 frag(Saida i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 uv = float2(atan2(d.x, d.z) * 0.15915494 + 0.5, asin(saturate(d.y)) * 0.63661977);
                float perto = dot(d, _CeuDisco.xyz);
                // As nuvens andam devagar (até 5 graus para cada lado, em uns dez minutos); o sol da foto fica parado.
                uv.x += 0.014 * sin(_Time.y * 0.0105) * saturate((1.0 - perto) * 2.5) * saturate(d.y * 9.0);
            #if !defined(RALLY_LEVE)
                // À noite a foto é quase preta e os quadradinhos do JPEG apareciam: um tremor de poucos pontos os desmancha.
                uv += (float2(Aleatorio(i.positionCS.xy), Aleatorio(i.positionCS.yx + 31.0)) - 0.5) * float2(0.0030, 0.0110) * _CeuTinta.a;
            #endif
                // LOD 0 evita a emenda vertical que as derivadas criariam em u = 0/1.
                half3 c;
                if (_CeuPronto > 0.5)
                {
                    c = SAMPLE_TEXTURE2D_LOD(_CeuMapa2, sampler_CeuReserva, uv, 0).rgb;
                    if (_CeuMistura < 1.0) c = lerp(SAMPLE_TEXTURE2D_LOD(_CeuMapa, sampler_CeuReserva, uv, 0).rgb, c, _CeuMistura);
                }
                else c = SAMPLE_TEXTURE2D_LOD(_CeuReserva, sampler_CeuReserva, uv, 0).rgb;
                // O panorama é gravado como raiz de c / (1 + c), para caber em imagem comum; aqui volta a ser HDR.
                c *= c;
                half3 cor = c / max(1.0 - c, 0.02);
                cor *= _CeuTinta.rgb;
                // A foto perde o brilho do disco do sol, e a lua não aparece nela: os dois são somados aqui.
                half3 lua = half3(1.5, 1.6, 1.75) * smoothstep(0.99970, 0.99977, perto);
            #if !defined(RALLY_LEVE)
                if (_CeuTinta.a > 0.01)
                {
                    // Mares da lua, e estrelas só onde o céu está escuro e sem nuvem.
                    float3 m = (d - _CeuDisco.xyz) * 95.0;
                    lua *= 1.0 - 0.38 * smoothstep(0.1, 0.9, sin(m.x * 2.3 + m.y) * sin(m.y * 2.9 - m.z * 1.7) + 0.35);
                    cor += Estrelas(d) * (_CeuTinta.a * _CeuSol * saturate(1.0 - dot(cor, half3(4.0, 4.0, 4.0))) * step(perto, 0.9996));
                }
            #endif
                lua += half3(0.05, 0.07, 0.11) * pow(saturate(perto), 220.0);
                // Disco do tamanho certo, com um halo curto: o clarão largo já está na foto.
                half3 disco = half3(40.0, 31.0, 20.0) * smoothstep(0.99986, 0.99993, perto) + half3(0.9, 0.62, 0.34) * pow(saturate(perto), 1400.0);
                cor += lerp(disco * _CeuTinta.g, lua, _CeuTinta.a) * _CeuSol;
                // Chuva, neve e neblina apagam o pé do céu na mesma cor em que o cenário some.
                cor = lerp(cor, CorNevoa(d, 1.0), _NevoaJeito.y * exp2(-max(d.y, 0.0) * 9.0));
            #if !defined(RALLY_LEVE)
                cor *= 0.985 + 0.03 * Aleatorio(i.positionCS.xy); // sem degraus no céu escuro
            #endif
                return half4(cor * _Exposicao, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
