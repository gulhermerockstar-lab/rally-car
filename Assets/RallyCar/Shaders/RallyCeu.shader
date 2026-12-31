Shader "RallyCar/Ceu"
{
    // Item 5: céu HDR de fim de tarde (panorama gerado em SkyModel.cs).
    Properties
    {
        [NoScaleOffset] _CeuMapa ("Panorama HDR", 2D) = "grey" {}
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
            TEXTURE2D(_CeuMapa); SAMPLER(sampler_CeuMapa);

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
                float2 uv = float2(atan2(d.x, d.z) * 0.15915494 + 0.5, asin(clamp(d.y, -1.0, 1.0)) * 0.31830989 + 0.5);
                // LOD 0 evita a emenda vertical que as derivadas criariam em u = 0/1.
                half3 c = SAMPLE_TEXTURE2D_LOD(_CeuMapa, sampler_CeuMapa, uv, 0).rgb;
                // O panorama é gravado como raiz de c / (1 + c), para caber em textura comprimida comum; aqui volta a ser HDR.
                c *= c;
                half3 cor = c / max(1.0 - c, 0.02);
                // O disco do sol é somado aqui: na textura ele perderia o brilho.
                cor += half3(46.0, 30.0, 17.0) * smoothstep(0.99975, 0.99990, dot(d, _NevoaSolDir.xyz));
                return half4(cor * _Exposicao, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
