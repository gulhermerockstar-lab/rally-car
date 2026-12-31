Shader "RallyCar/Fogo"
{
    // Fogo do escapamento: soma luz por cima da imagem, com o miolo claro e a borda na cor da partícula.
    Properties { [NoScaleOffset] _BaseMap ("Textura (A = forma)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One ZWrite Off Cull Off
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
                half miolo = saturate(1.0 - dot(c, c));
                half a = forma * miolo * i.cor.a;
                half3 cor = i.cor.rgb * a * 2.6 + half3(1.0, 0.85, 0.6) * pow(a, 3.0) * 2.2;
                return half4(cor, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
