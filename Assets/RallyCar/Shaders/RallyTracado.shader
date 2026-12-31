Shader "RallyCar/Tracado"
{
    // Traçado ideal pintado no chão, só alguns metros à frente do carro. As setas apontam o sentido da pista.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off Offset -2, -2
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "RallyComum.hlsl"
            float4 _TracadoCarro;   // distância, velocidade, tamanho da pista, modo
            float4 _TracadoAjuste;  // velocidade que vale 1 na cor

            struct Entrada { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 cor : COLOR; };
            struct Saida { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float2 dado : TEXCOORD1; };
            Saida vert(Entrada v)
            {
                Saida o;
                float frente = v.uv.y - _TracadoCarro.x, volta = max(_TracadoCarro.z, 1.0);
                frente -= floor(frente / volta + 0.05) * volta;
                float3 p = TransformObjectToWorld(v.positionOS.xyz), olho = _WorldSpaceCameraPos - p;
                // Puxa a fita na direção da câmera: fica no mesmo lugar da tela e a neve do chão não a cobre.
                p += olho * min(0.06, 1.8 / max(length(olho), 0.1));
                o.positionCS = TransformWorldToHClip(p);
                // Fora do alcance a fita some já aqui, sem gastar pixels.
                if (frente < 0.0 || frente > 125.0) o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                o.uv = float3(v.uv.x, v.uv.y, frente);
                o.dado = float2(_TracadoCarro.y / max(v.cor.r * _TracadoAjuste.x, 1.0), 0.0);
                return o;
            }
            half4 frag(Saida i) : SV_Target
            {
                half excesso = i.dado.x;
                half3 cor = lerp(half3(0.02, 0.62, 0.16), half3(1.0, 0.58, 0.02), smoothstep(0.90, 1.0, excesso));
                cor = lerp(cor, half3(0.95, 0.03, 0.02), smoothstep(1.04, 1.14, excesso));
                half lado = abs(i.uv.x - 0.5) * 2.0, w = fwidth(lado) + 0.01;
                float s = frac(i.uv.y / 2.2 + lado * 0.24);
                half longe = saturate(i.uv.z * 0.018);
                half seta = lerp(smoothstep(0.02, 0.08, s) * (1.0 - smoothstep(0.56, 0.62, s)), 0.55, longe);
                half a = seta * saturate((1.0 - lado) / (w * 1.5)) * smoothstep(2.0, 5.0, i.uv.z) * (1.0 - smoothstep(80.0, 120.0, i.uv.z)) * 0.86;
                if (_TracadoCarro.w < 1.5) a *= smoothstep(0.90, 1.0, excesso);
                return half4(cor, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
