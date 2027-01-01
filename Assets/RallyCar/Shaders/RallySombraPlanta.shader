Shader "RallyCar/SombraPlanta"
{
    // Sombra de contato no pé de árvores e moitas: um disco macio que escurece o chão, desenhado em lote (Meadow.cs). Só em Média e Alta.
    Properties
    {
        _Forca ("Forca", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-30" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend DstColor Zero ZWrite Off Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options nolightprobe nolightmap
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Forca;
            CBUFFER_END

            struct Entrada { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; half3 uv : TEXCOORD0; };
            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                // Some aos poucos antes do alcance do lote.
                o.uv = half3(v.uv * 2.0 - 1.0, _Forca * saturate(2.5 - distance(p, _WorldSpaceCameraPos) / 18.0));
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                half k = saturate(1.0 - dot(i.uv.xy, i.uv.xy));
                return half4(lerp(half3(1, 1, 1), half3(0.10, 0.11, 0.12), k * k * i.uv.z), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
