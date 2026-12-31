Shader "RallyCar/Fogo"
{
    // Fogo do escapamento: a cor sai do calor (vermelho, laranja, amarelo) e a chama cobre o fundo; só somar luz sumia na neve clara.
    // Cor da partícula: R = calor, G = quanto cobre o fundo, B = azul da saída do cano, A = força.
    Properties { [NoScaleOffset] _BaseMap ("Textura (A = forma)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RallyComum.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Entrada { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            struct Saida { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                o.uv = v.uv;
                o.cor = v.cor;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                half forma = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;
                half2 c = i.uv * 2.0 - 1.0;
                forma = saturate(forma * 1.25) * saturate(1.0 - dot(c, c));
                half calor = forma * i.cor.r * 1.2;
                half3 cor = lerp(half3(0.9, 0.05, 0.005), half3(2.6, 0.62, 0.03), smoothstep(0.08, 0.45, calor));
                cor = lerp(cor, half3(4.2, 2.5, 0.7), smoothstep(0.55, 1.05, calor));
                cor = lerp(cor, half3(0.5, 0.9, 3.0), i.cor.b);
                half a = smoothstep(0.03, 0.55, forma) * i.cor.a;
                return half4(cor * a, a * i.cor.g * 0.85);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
