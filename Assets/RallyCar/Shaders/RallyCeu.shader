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
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Exposicao;
            CBUFFER_END
            TEXTURE2D(_CeuReserva); SAMPLER(sampler_CeuReserva);
            TEXTURE2D(_CeuMapa); TEXTURE2D(_CeuMapa2);
            half _CeuMistura, _CeuPronto, _CeuSol; // _CeuSol: 0 com o céu fechado

            struct Entrada { float4 positionOS : POSITION; };
            struct Saida { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 uv = float2(atan2(d.x, d.z) * 0.15915494 + 0.5, asin(saturate(d.y)) * 0.63661977);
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
                float perto = dot(d, _NevoaSolDir.xyz);
                half3 lua = half3(1.5, 1.6, 1.75) * smoothstep(0.99955, 0.99965, perto) + half3(0.05, 0.07, 0.11) * pow(saturate(perto), 220.0);
                cor += lerp(half3(42.0, 32.0, 20.0) * smoothstep(0.99970, 0.99990, perto) * _CeuTinta.g, lua, _CeuTinta.a) * _CeuSol;
                return half4(cor * _Exposicao, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
