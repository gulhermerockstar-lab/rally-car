Shader "RallyCar/SombraContato"
{
    // Item 4: escurece o chão embaixo do carro (oclusão de contato barata, vale em todas as qualidades).
    Properties
    {
        _Forca ("Forca", Range(0, 1)) = 0.75
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend DstColor Zero ZWrite Off Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Forca;
            CBUFFER_END

            struct Entrada { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Saida { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv * 2.0 - 1.0;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                // Distância até o contorno do carro: escuro debaixo do assoalho, sumindo devagar para fora, e mais preto onde o pneu encosta.
                half2 q = abs(i.uv), d = max(q - half2(0.42, 0.60), 0.0) / half2(0.58, 0.40);
                half fora = saturate(1.0 - length(d)), s = fora * fora * (1.6 - 0.6 * fora);
                half2 r = (q - half2(0.58, 0.55)) / half2(0.20, 0.15);
                s = saturate(s + 0.45 * saturate(1.0 - dot(r, r)) * (1.0 - s)) * saturate(_Forca * 1.15);
                return half4(lerp(half3(1, 1, 1), half3(0.07, 0.075, 0.085), s), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
