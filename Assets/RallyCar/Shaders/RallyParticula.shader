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
            struct Saida { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            // A luz é calculada nos cantos: cada partícula é pequena e há centenas delas umas sobre as outras.
            Saida vert(Entrada v)
            {
                Saida o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                half3 sol = _MainLightColor.rgb * (0.35 + 0.65 * SAMPLE_TEXTURE2D_LOD(_SombraMapa, sampler_LinearClamp, (p.xz - _SombraArea.xy) * _SombraArea.zw, 0).r);
                // Contra o sol a nuvem de neve, a chuva e a poeira acendem.
                half contra = pow(saturate(dot(normalize(p - _WorldSpaceCameraPos), _MainLightPosition.xyz)), 4.0);
                half3 luz = SampleSH(half3(0, 1, 0)) * 0.95 + sol * (0.30 + contra * 0.9);
                // À noite, postes e letreiros iluminam o que cai perto deles.
                if (_Noite.x > 0.0) luz += LuzPronta(p.xz) * (0.8 * _Noite.x * saturate((_Noite.y + 11.0 - p.y) * 0.12));
                o.cor = half4(AplicarNevoa(v.cor.rgb * luz, p), v.cor.a);
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * i.cor.a;
                float perto = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                a *= saturate((perto - 0.35) * 1.6);
            #if defined(RALLY_PROFUNDIDADE)
                float fundo = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS)), _ZBufferParams);
                a *= saturate((fundo - perto) / _Suave);
            #endif
                return half4(i.cor.rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
