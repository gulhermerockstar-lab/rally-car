Shader "RallyCar/Particula"
{
    // Item 9: nuvem de neve das rodas e flocos. Pega a cor do sol e do céu.
    Properties
    {
        [NoScaleOffset] _BaseMap ("Textura (A = forma)", 2D) = "white" {}
        _Suave ("Suavizar no chao (m)", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ RALLY_PROFUNDIDADE
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Suave;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            #if defined(RALLY_PROFUNDIDADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif
            struct Entrada { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            struct Saida { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 cor : COLOR; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.cor = v.cor;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * i.cor.a;
                Light sol = GetMainLight();
                sol.color *= 0.35 + 0.65 * SombraPronta(i.positionWS.xz);
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                // Contra o sol a nuvem de neve acende.
                half contra = pow(saturate(dot(-V, sol.direction)), 4.0);
                half3 cor = i.cor.rgb * (SampleSH(half3(0, 1, 0)) * 0.95 + sol.color * (0.30 + contra * 0.9));
                float perto = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                a *= saturate((perto - 0.35) * 1.6);
            #if defined(RALLY_PROFUNDIDADE)
                float fundo = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                a *= saturate((fundo - perto) / _Suave);
            #endif
                return half4(AplicarNevoa(cor, i.positionWS), a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
