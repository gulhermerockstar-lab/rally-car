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
            #pragma multi_compile _ RALLY_EXTREMO
            #pragma multi_compile_vertex _ _MAIN_LIGHT_SHADOWS_CASCADE
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Suave;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            #if defined(RALLY_PROFUNDIDADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif
            struct Entrada { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            struct Saida { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR;
            #if defined(RALLY_EXTREMO)
                half3 sol : TEXCOORD1; half3 rumo : TEXCOORD2;
            #endif
            };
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
            #if defined(RALLY_EXTREMO)
                // No Extremo a nuvem tem volume: a sombra em tempo real chega nela e o lado do sol acende por ponto.
                half clara = 1.0;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                clara = lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(p)), 1.0, GetMainLightShadowFade(p));
                #endif
                sol *= clara;
                o.sol = sol * (0.25 + 0.55 * contra);
                o.rumo = mul((float3x3)UNITY_MATRIX_V, _MainLightPosition.xyz);
                half3 luz = SampleSH(half3(0, 1, 0)) * 0.80 + sol * (0.16 + contra * 0.9);
            #else
                half3 luz = SampleSH(half3(0, 1, 0)) * 0.95 + sol * (0.30 + contra * 0.9);
            #endif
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
            #if defined(RALLY_EXTREMO)
                if (_Suave > 0.3)
                {
                    // Cada bolota é tratada como uma esfera macia: descobre o lado de cima da tela pelas derivadas, pois ela gira.
                    float2 c = i.uv * 2.0 - 1.0, gx = ddx(i.uv), gy = ddy(i.uv) * -_ProjectionParams.x;
                    half3 n = half3(dot(c, gx) / max(length(gx), 1e-6), dot(c, gy) / max(length(gy), 1e-6), 0.0);
                    n.z = sqrt(saturate(1.0 - dot(n.xy, n.xy)));
                    half lado = saturate(dot(n, normalize(i.rumo)) * 0.5 + 0.5);
                    i.cor.rgb *= 0.62 + 0.38 * saturate(n.y * 0.6 + 0.6) ;
                    i.cor.rgb += i.sol * lado * lado * 1.5 * i.cor.rgb / max(dot(i.cor.rgb, half3(0.3, 0.59, 0.11)), 0.05) * 0.35;
                }
            #endif
                return half4(i.cor.rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
