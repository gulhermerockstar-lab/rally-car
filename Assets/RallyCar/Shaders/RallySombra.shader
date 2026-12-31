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
                half2 q = saturate(1.0 - abs(i.uv));
                half s = smoothstep(0.0, 0.55, q.x) * smoothstep(0.0, 0.35, q.y) * _Forca;
                return half4(lerp(half3(1, 1, 1), half3(0.16, 0.20, 0.27), s), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
