Shader "Hidden/RallyCar/Extremo"
{
    // Modo Photorealistic Extreme: passes de tela inteira desenhados por ExtremeRendererFeature.cs.
    // 0 = ar (luz volumétrica, nuvens e luz rebatida, em meia resolução), 1 = acumula no tempo, 2 = junta à imagem,
    // 3 = guarda o quadro para os reflexos, 4 = velocidade de cada ponto, 5 = borrão de movimento.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "RallyComum.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "RallyTela.hlsl"
        TEXTURE3D(_Ruido3D); SAMPLER(sampler_Ruido3D); // r = nuvens, g = detalhe
        TEXTURE2D(_ArAntes);
        TEXTURE2D(_ArAgora);
        TEXTURE2D(_Veloz);
        float4 _Ar;            // x = densidade da poeira no ar, y = quanto rareia com a altura, z = força da luz rebatida, w = altura do chão
        float4 _Nuvens;        // x = cobertura, y = peso (0 branca, 1 de chuva), z = quanto andaram, w = 0 desliga
        float4 _Quadro;        // x = número do quadro, y = 1 se o acumulado vale, z = abertura do obturador, w = altura/largura
        float4x4 _CarroVolta[6]; // leva um ponto de dentro do carro para onde ele estava no quadro anterior
        float4x4 _CarroCaixa[6]; // mundo -> caixa do carro, de -1 a 1
        int _Carros;

        float Trama(float2 px) { px += 5.588238 * _Quadro.x; return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }
        float Cru(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r; }
        float3 Lugar(float2 uv, float cru)
        {
        #if !UNITY_REVERSED_Z
            cru = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, cru);
        #endif
            return ComputeWorldSpacePosition(uv, cru, UNITY_MATRIX_I_VP);
        }
        float Fundo(float cru) { return LinearEyeDepth(cru, _ZBufferParams); }
        bool EhCeu(float fundo) { return fundo > _ProjectionParams.z * 0.9; }
        ENDHLSL

        Pass
        {
            Name "Ar"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragAr
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            float Fase(float c, float g) { float k = 1.0 + g * g - 2.0 * g * c; return (1.0 - g * g) / (12.566 * k * sqrt(k)); }

            // ---- nuvens: uma camada de 900 a 2100 m, varrida pelo olhar
            float Densa(float3 p, float alto, bool fina)
            {
                float2 q = SAMPLE_TEXTURE3D_LOD(_Ruido3D, sampler_Ruido3D, float3(p.x + _Nuvens.z, p.y * 1.4, p.z) / 5200.0, 0).rg;
                float manta = SAMPLE_TEXTURE3D_LOD(_Ruido3D, sampler_Ruido3D, float3(p.x + _Nuvens.z * 0.7, 9000.0, p.z) / 21000.0, 0).r;
                // Base reta e topo redondo; a de chuva enche a camada inteira.
                float perfil = smoothstep(0.0, 0.10, alto) * smoothstep(1.0, lerp(0.35, 0.80, _Nuvens.y), alto);
                float d = (q.r * 0.65 + manta * 0.55) * perfil - (1.0 - _Nuvens.x);
                if (d <= 0.0 || !fina) return max(d, 0.0) * 3.0;
                float f = SAMPLE_TEXTURE3D_LOD(_Ruido3D, sampler_Ruido3D, float3(p.x + _Nuvens.z * 1.5, p.y, p.z) / 1150.0, 0).g;
                return max(d - (1.0 - f) * 0.20 * (1.0 - 0.5 * _Nuvens.y), 0.0) * 3.0;
            }
            half4 Ceu(float3 v, float trama)
            {
                if (_Nuvens.w < 0.5 || v.y < 0.035) return half4(0, 0, 0, 1);
                const float base = 900.0, topo = 2100.0;
                float a = base / v.y, b = min(topo / v.y, a + 9000.0), passo = (b - a) / 26.0, t = a + passo * trama;
                float3 sol = _MainLightPosition.xyz;
                float c = dot(v, sol), fase = lerp(Fase(c, 0.62), Fase(c, -0.18), 0.45) * 9.0;
                half3 luz = _MainLightColor.rgb, ceu = _GlossyEnvironmentColor.rgb * lerp(1.15, 0.62, _Nuvens.y);
                float resta = 1.0;
                half3 soma = 0.0;
                for (int i = 0; i < 26; i++, t += passo)
                {
                    float3 p = v * t;
                    float alto = (p.y - base) / (topo - base), d = Densa(p, alto, true);
                    if (d > 0.001)
                    {
                        float sombra = 0.0;
                        for (int k = 1; k <= 4; k++) { float3 s = p + sol * (60.0 * k * k); sombra += Densa(s, (s.y - base) / (topo - base), false) * (60.0 * (2.0 * k - 1.0)); }
                        float od = sombra * 0.011;
                        // Luz que entra direto mais a que quica lá dentro: sem ela a nuvem fica cinza-chumbo.
                        half3 brilho = luz * (exp(-od) * fase + exp(-od * 0.25) * 0.30 * (1.0 - exp(-d * 9.0))) * lerp(1.0, 0.45, _Nuvens.y) + ceu * (0.45 + 0.55 * saturate(alto));
                        float passa = exp(-d * passo * 0.011);
                        soma += brilho * resta * (1.0 - passa);
                        resta *= passa;
                        if (resta < 0.02) break;
                    }
                }
                // Ao longe a nuvem some na cor do ar.
                float longe = smoothstep(0.035, 0.22, v.y);
                half cobre = (1.0 - resta) * longe;
                half3 media = soma / max(1.0 - resta, 0.001);
                media = lerp(CorNevoa(v, 1.0), media, smoothstep(0.05, 0.42, v.y));
                return half4(media * cobre, 1.0 - cobre);
            }

            half4 FragAr(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float cru = Cru(uv), fundo = Fundo(cru), trama = Trama(i.positionCS.xy);
                float3 p = Lugar(uv, cru), v = p - _WorldSpaceCameraPos;
                float d = length(v);
                v /= d;
                bool ceu = EhCeu(fundo);
                half4 sai = ceu ? Ceu(v, trama) : half4(0, 0, 0, 1);

                // ---- luz do sol no ar: fachos entre árvores, prédios e poeira
                if (_Ar.x > 0.0)
                {
                    float fim = min(d, 130.0), passo = fim / 22.0, t = passo * trama, resta = 1.0;
                    float3 sol = _MainLightPosition.xyz;
                    float c = dot(v, sol), fase = Fase(c, 0.72) * 0.8 + Fase(c, 0.15) * 0.5;
                    half3 soma = 0.0;
                    for (int n = 0; n < 22; n++, t += passo)
                    {
                        float3 q = _WorldSpaceCameraPos + v * t;
                        float e = SAMPLE_TEXTURE3D_LOD(_Ruido3D, sampler_Ruido3D, q * float3(0.018, 0.03, 0.018) + _Time.y * float3(0.010, 0.002, 0.006), 0).r;
                        float densa = _Ar.x * exp2(-max(q.y - _Ar.w, 0.0) * _Ar.y) * (0.25 + 1.5 * e);
                        half clara = 1.0;
                    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                        clara = lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(q)), 1.0, GetMainLightShadowFade(q));
                    #endif
                        half3 luz = _MainLightColor.rgb * (fase * clara);
                        if (_Noite.x > 0.0) luz += LuzPronta(q.xz) * (_Noite.x * 0.10 * saturate((_Noite.y + 11.0 - q.y) * 0.12));
                        float passa = exp(-densa * passo);
                        soma += luz * resta * (1.0 - passa);
                        resta *= passa;
                    }
                    sai.rgb = sai.rgb * resta + soma;
                    sai.a *= resta;
                }

                // ---- luz rebatida: o que está iluminado em volta tinge este ponto
                if (!ceu && _Ar.z > 0.0 && d < 160.0)
                {
                    float2 px = _BlitTexture_TexelSize.xy;
                    // Normal pelo vizinho mais parecido, para não errar nas bordas.
                    float ca = Cru(uv + float2(px.x, 0)), cb = Cru(uv - float2(px.x, 0)), cc = Cru(uv + float2(0, px.y)), cd = Cru(uv - float2(0, px.y));
                    float3 dx = abs(Fundo(ca) - fundo) < abs(Fundo(cb) - fundo) ? Lugar(uv + float2(px.x, 0), ca) - p : p - Lugar(uv - float2(px.x, 0), cb);
                    float3 dy = abs(Fundo(cc) - fundo) < abs(Fundo(cd) - fundo) ? Lugar(uv + float2(0, px.y), cc) - p : p - Lugar(uv - float2(0, px.y), cd);
                    float3 n = normalize(cross(dy, dx));
                    if (dot(n, v) > 0.0) n = -n;
                    float raio = min(2.6 * abs(UNITY_MATRIX_P[1][1]) * 0.5 / fundo, 0.30), giro = trama * 6.2831;
                    half3 soma = 0.0;
                    for (int k = 0; k < 12; k++)
                    {
                        float a = giro + k * 2.39996, r = raio * sqrt((k + 0.5) / 12.0);
                        float2 u = uv + float2(cos(a) * _Quadro.w, sin(a)) * r;
                        if (any(abs(u - 0.5) > 0.5)) continue;
                        float cu = Cru(u);
                        if (EhCeu(Fundo(cu))) continue;
                        float3 l = Lugar(u, cu) - p;
                        float d2 = dot(l, l);
                        half recebe = saturate(dot(n, l) / sqrt(d2 + 1e-4) - 0.08);
                        if (recebe > 0.0) soma += min(SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, u, 0).rgb, 6.0) * (recebe / (1.0 + d2 * 0.55));
                    }
                    half3 propria = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                    half claro = dot(propria, half3(0.3, 0.59, 0.11));
                    sai.rgb += soma * (_Ar.z / 12.0) * clamp(propria / max(claro, 0.02), 0.25, 2.0) * sai.a;
                }
                return half4(min(sai.rgb, 60.0), sai.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Acumula"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragAcumula
            half4 FragAcumula(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord, px = _BlitTexture_TexelSize.xy;
                float4 c = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_PointClamp, uv, 0), m1 = c, m2 = c * c;
                for (int k = 0; k < 8; k++)
                {
                    float2 o = k < 4 ? float2(k < 2 ? -1 : 1, (k & 1) * 2 - 1) : k < 6 ? float2(k * 2 - 9, 0) : float2(0, k * 2 - 13);
                    float4 s = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_PointClamp, uv + o * px, 0);
                    m1 += s; m2 += s * s;
                }
                m1 /= 9.0;
                float4 desvio = sqrt(max(m2 / 9.0 - m1 * m1, 0.0));
                if (_Quadro.y < 0.5) return m1;
                float cru = Cru(uv);
                float3 p = Lugar(uv, cru);
                if (EhCeu(Fundo(cru))) p = _WorldSpaceCameraPos + normalize(p - _WorldSpaceCameraPos) * 30000.0;
                float4 v = mul(_VPAntes, float4(p, 1.0));
                float2 q = NaTela(v);
                if (v.w < 0.1 || any(abs(q - 0.5) > 0.5)) return m1;
                float4 velho = SAMPLE_TEXTURE2D_LOD(_ArAntes, sampler_LinearClamp, q, 0);
                velho = clamp(velho, m1 - desvio * 1.6, m1 + desvio * 1.6);
                return lerp(velho, m1, 0.10);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Junta"
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragJunta
            half4 FragJunta(Varyings i) : SV_Target
            {
                // Dos quatro pontos vizinhos da imagem pequena, valem os que estão na mesma distância.
                float2 px = _BlitTexture_TexelSize.xy, t = _BlitTexture_TexelSize.zw, u = i.texcoord * t - 0.5, f = frac(u);
                u = (floor(u) + 0.5) * px;
                float fundo = Fundo(Cru(i.texcoord));
                float4 soma = 0.0;
                float peso = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float2 o = float2(k & 1, k >> 1), q = u + o * px;
                    float w = (o.x > 0.5 ? f.x : 1.0 - f.x) * (o.y > 0.5 ? f.y : 1.0 - f.y) + 0.002;
                    w /= 0.02 + abs(Fundo(Cru(q)) - fundo) / fundo;
                    soma += SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_PointClamp, q, 0) * w;
                    peso += w;
                }
                return soma / peso;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Guarda"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragGuarda
            half4 FragGuarda(Varyings i) : SV_Target { return half4(min(SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0).rgb, 60.0), 1.0); }
            ENDHLSL
        }

        Pass
        {
            Name "Velocidade"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragVelocidade
            half4 FragVelocidade(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float3 p = Lugar(uv, Cru(uv));
                // Cada carro tem o próprio movimento: o do jogador fica nítido e o mundo é que corre.
                for (int k = 0; k < _Carros; k++)
                {
                    float3 c = abs(mul(_CarroCaixa[k], float4(p, 1.0)).xyz);
                    if (max(c.x, max(c.y, c.z)) < 1.0) { p = mul(_CarroVolta[k], float4(p, 1.0)).xyz; break; }
                }
                float4 v = mul(_VPAntes, float4(p, 1.0));
                if (v.w < 0.1) return 0.0;
                float2 d = (uv - NaTela(v)) * _Quadro.z;
                float l = length(d * float2(1.0, _Quadro.w));
                return half4(d * min(1.0, 0.035 / max(l, 1e-5)), 0, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Borrao"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBorrao
            half4 FragBorrao(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord, v = SAMPLE_TEXTURE2D_LOD(_Veloz, sampler_LinearClamp, uv, 0).xy;
                half4 c = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                float l = length(v * _BlitTexture_TexelSize.zw);
                if (l < 0.8) return c;
                float trama = Trama(i.positionCS.xy) - 0.5;
                half4 soma = c;
                float peso = 1.0;
                for (int k = -5; k <= 5; k++)
                {
                    float2 q = uv + v * ((k + trama) / 11.0);
                    // O que está parado na tela não escorre para cima do que corre.
                    float w = saturate(length(SAMPLE_TEXTURE2D_LOD(_Veloz, sampler_PointClamp, q, 0).xy * _BlitTexture_TexelSize.zw) / l * 1.6 - 0.25);
                    soma += SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, q, 0) * w;
                    peso += w;
                }
                return soma / peso;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
