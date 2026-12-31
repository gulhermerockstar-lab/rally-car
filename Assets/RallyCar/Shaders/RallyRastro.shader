Shader "RallyCar/Rastro"
{
    // Item 2: rastro do pneu com mapa de normais. UV.x = largura, UV.y = metros; alfa = força.
    Properties
    {
        [NoScaleOffset] _RastroMapa ("Banda: normal XY, profundidade B", 2D) = "grey" {}
        _Forca ("Forca", Range(0, 1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Offset -1, -2
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "RallyComum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half _Forca;
            CBUFFER_END
            TEXTURE2D(_RastroMapa); SAMPLER(sampler_RastroMapa);

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 N : TEXCOORD1; half3 T : TEXCOORD2; float2 uv : TEXCOORD3; half4 cor : COLOR; };
            Saida vert(Entrada v)
            {
                Saida o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.N = TransformObjectToWorldNormal(v.normalOS);
                o.T = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.uv = v.uv;
                o.cor = v.cor;
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D(_RastroMapa, sampler_RastroMapa, i.uv);
                half3 N = normalize(i.N), T = normalize(i.T), B = cross(N, T);
                half2 xy = (m.xy - 0.5) * 2.2;
                N = normalize(N + T * xy.x + B * xy.y);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                Light sol = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                #else
                Light sol = GetMainLight();
                #endif
                sol.shadowAttenuation = min(sol.shadowAttenuation, SombraPronta(i.positionWS.xz));
                // A cor do chão marcado vem no vértice, já em espaço linear; o fundo do sulco é mais escuro.
                half3 albedo = lerp(half3(0.53, 0.58, 0.65), half3(1, 1, 1), m.b) * i.cor.rgb;
                half3 cor = albedo * (SampleSH(N) * (0.55 + 0.45 * m.b) + sol.color * sol.shadowAttenuation * saturate(dot(N, sol.direction)));
                half borda = smoothstep(0.0, 0.10, i.uv.x) * smoothstep(1.0, 0.90, i.uv.x);
                return half4(AplicarNevoa(cor, i.positionWS), i.cor.a * _Forca * borda * (0.55 + 0.45 * (1.0 - m.b)));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
