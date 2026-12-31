Shader "RallyCar/Feixe"
{
    // Item 10: facho volumétrico do farol, com neve passando dentro. UV.y = 0 no farol, 1 na ponta.
    Properties
    {
        [NoScaleOffset] _NeveMapa ("Ruido", 2D) = "grey" {}
        _Cor ("Cor", Color) = (1, 0.93, 0.78, 1)
        _Forca ("Forca", Range(0, 4)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ RALLY_PROFUNDIDADE
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Cor;
            half _Forca;
            CBUFFER_END
            TEXTURE2D(_NeveMapa); SAMPLER(sampler_NeveMapa);

            #if defined(RALLY_PROFUNDIDADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif
            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                // Some nas bordas do cone: parece luz no ar, e não uma casca.
                half centro = abs(dot(normalize(i.normalWS), V));
                centro *= centro;
                half queda = (1.0 - i.uv.y);
                queda *= queda * saturate(i.uv.y * 14.0);
                half poeira = 0.55 + 0.9 * SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, i.positionWS.xz * 0.35 + float2(_Time.y * 0.21, i.positionWS.y * 0.4 + _Time.y * 0.13)).b;
                half f = centro * queda * poeira * _Forca;
            #if defined(RALLY_PROFUNDIDADE)
                float perto = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float fundo = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                f *= saturate((fundo - perto) * 1.2);
            #endif
                return half4(_Cor.rgb * f, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
