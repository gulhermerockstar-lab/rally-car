Shader "RallyCar/Predio"
{
    // Cidade: paredes com janelas calculadas (sem textura), calçadas, postes e casas em uma malha só.
    // UV.x = janelas ao longo da parede, UV.y = andares; UV negativo = superfície lisa.
    // Na superfície lisa (UV.x = -1), UV.y de -1 a -2 é o polimento (vidro, lataria) e -3 é telhado de telhas.
    Properties
    {
        [NoScaleOffset] _Parede ("Foto de parede: relevo e manchas", 2D) = "grey" {}
        _Liso ("Lisura", Range(0, 1)) = 0.15
        _Realce ("Brilho da luz própria", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _Liso, _Realce;
        CBUFFER_END
        TEXTURE2D(_Parede); SAMPLER(sampler_Parede);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ RALLY_LEVE

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 peca : TEXCOORD1; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; nointerpolation half jeito : TEXCOORD3; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(Inteira(v.positionOS.xyz, v.peca.x));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                half3 cor255 = floor(v.cor.rgb * 255.0 + 0.5);
                o.jeito = Aleatorio(cor255.rg + cor255.b * 3.0);
                return o;
            }

            // Retângulo dentro da célula, com borda da largura de um ponto da tela.
            half Caixa(float2 f, float2 meio, float2 metade, float2 w)
            {
                float2 d = (metade - abs(f - meio)) / w + 0.5;
                return saturate(d.x) * saturate(d.y);
            }

            // Ruído suave para manchas de chuva e reboco.
            half Mancha(float2 p)
            {
                float2 c = floor(p), f = p - c;
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Aleatorio(c), Aleatorio(c + float2(1, 0)), f.x), lerp(Aleatorio(c + float2(0, 1)), Aleatorio(c + 1.0), f.x), f.y);
            }

            // Cômodo atrás do vidro, sem malha: o olhar entra pela janela e bate em uma das paredes, no piso ou no teto de uma caixa.
            // p = ponto no vidro e sala = largura, altura e fundo, em metros; d.z cresce para dentro. Devolve a cor e, em a, a luz da lâmpada do teto ali.
            half4 Comodo(float2 p, float3 d, float3 sala, half s1, half s2, half loja)
            {
                float3 ate = float3(d.x > 0.0 ? sala.x : 0.0, d.y > 0.0 ? sala.y : 0.0, sala.z);
                float3 t = (ate - float3(p, 0.0)) / (abs(d) < 0.0005 ? 0.0005 : d);
                float perto = min(t.x, min(t.y, t.z));
                float3 h = float3(p, 0.0) + d * perto;
                half3 tom = lerp(half3(0.62, 0.58, 0.52), half3(0.50, 0.54, 0.56), s1) * (0.75 + 0.35 * s2), c = tom;
                if (perto == t.z || (loja > 0.5 && perto == t.x))
                {
                    // Parede com armários e quadros em casa; na loja, prateleiras cheias de coisas miúdas.
                    float2 o = float2(perto == t.z ? h.x : h.z, h.y);
                    if (loja > 0.5 && s1 > 0.72)
                    {
                        // Café ou padaria: azulejo até meia altura, lousa com o cardápio e prateleira de garrafas.
                        float2 g = float2(o.x / 0.2, o.y / 0.1), k = floor(g), e = g - k;
                        c = lerp(half3(0.60, 0.58, 0.52), half3(0.16, 0.26, 0.24), step(0.5, s2)) * (0.82 + 0.18 * step(0.07, e.x) * step(0.1, e.y));
                        float2 b = float2(o.x / 1.7 + s2 * 5.0, o.y), d = float2(frac(b.x), b.y);
                        half lousa = step(0.10, d.x) * step(d.x, 0.70) * step(0.45, Aleatorio(float2(floor(b.x), 3.0 + floor(s2 * 50.0)))) * step(1.5, d.y) * step(d.y, 2.25);
                        half giz = step(frac(d.y * 9.0), 0.35) * step(0.2, d.x) * step(d.x, 0.35 + 0.28 * Aleatorio(float2(floor(d.y * 9.0), floor(b.x))));
                        c = lerp(lerp(half3(0.34, 0.20, 0.11), c, step(0.9, o.y)), lerp(half3(0.035, 0.04, 0.04), half3(0.6, 0.6, 0.56), giz * 0.7), lousa);
                    }
                    else if (loja > 0.5 && s1 > 0.50)
                    {
                        // Roupas: cabides em araras, de alturas diferentes, sobre parede clara.
                        float2 g = float2(o.x / 0.11 + s1 * 7.0, o.y / 1.15), k = floor(g), e = g - k;
                        half n = Aleatorio(k + floor(s2 * 91.0));
                        half3 pano = lerp(half3(0.10, 0.10, 0.12), half3(0.55, 0.50, 0.44), n) * lerp(1.0, half3(1.2, 0.75, 0.65), step(0.7, frac(n * 9.0)));
                        c = lerp(half3(0.62, 0.60, 0.57), pano, step(0.10, e.x) * step(0.95 - 0.35 - 0.35 * frac(n * 5.0), e.y) * step(e.y, 0.88) * step(o.y, 2.2));
                        c = lerp(c, half3(0.25, 0.25, 0.26), step(abs(e.y - 0.90), 0.012) * step(o.y, 2.2));
                    }
                    else if (loja > 0.5)
                    {
                        float2 g = float2(o.x / 0.15 + s1 * 7.0, o.y / 0.44), k = floor(g), e = g - k;
                        half n = Aleatorio(k + floor(s2 * 91.0)), n2 = frac(n * 17.0);
                        half3 coisa = lerp(half3(0.34, 0.29, 0.23) * (0.5 + n2), 0.08 + 0.34 * saturate(abs(frac(n * 5.0 + half3(0.0, 0.33, 0.67)) * 2.0 - 1.0)), 0.35);
                        c = lerp(tom * 0.34, coisa, step(0.10, e.x) * step(0.10, e.y) * step(e.y, 0.45 + 0.45 * n2));
                        c = lerp(c, half3(0.22, 0.20, 0.17), step(e.y, 0.07));
                        c = lerp(c, tom * 0.75, step(2.2, o.y));
                    }
                    else
                    {
                        float2 g = o / float2(0.9, 1.1) + s1 * 7.0, k = floor(g);
                        half n = Aleatorio(k + floor(s2 * 91.0));
                        c = lerp(tom * 0.85, lerp(half3(0.26, 0.17, 0.10), half3(0.5, 0.47, 0.42), n), step(0.10, frac(g.x)) * step(0.14, frac(g.y)) * step(o.y, 1.5 + s1) * step(0.35, frac(n * 13.0)));
                    }
                }
                else if (perto == t.y) c = d.y > 0.0 ? half3(0.72, 0.72, 0.70) : half3(0.24, 0.17, 0.11) + 0.12 * s1;
                half3 l = h - float3(sala.x * 0.5, sala.y - 0.25, sala.z * 0.45);
                return half4(c, 1.5 / (1.0 + dot(l, l) * 0.55));
            }

            half4 frag(Saida i) : SV_Target
            {
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS), N0 = normalize(i.normalWS), N = N0;
                half3 albedo = CorVertice(i.cor.rgb);
                float2 celula = floor(i.uv), f = i.uv - celula, w = fwidth(i.uv) + 0.001;
                half proprio = step(i.uv.x, -1.5), parede = step(-0.5, i.uv.x), terreo = step(i.uv.y, 1.0) * step(i.positionWS.y, _Noite.y + 4.2); // torre recuada não tem loja no alto
                half oclusao = i.cor.a, liso = _Liso;
                half3 corVidro = 0.0;
                half vidro = 0.0;
                float2 q = float2(i.positionWS.x + i.positionWS.z, i.positionWS.y);
                half3 muro = SAMPLE_TEXTURE2D(_Parede, sampler_Parede, (abs(N0.y) > 0.7 ? i.positionWS.xz : q) * 0.19).rgb;
                half3 Lt = half3(dot(_NevoaSolDir.xyz, half3(-N0.z, 0.0, N0.x)), _NevoaSolDir.y, dot(_NevoaSolDir.xyz, N0)); // sol visto da parede
                half sombra = 1.0;

                if (parede > 0.5)
                {
                    const float2 E = float2(2.6, 3.2); // tamanho de uma célula em metros
                    // Cada prédio tem o seu jeito de janela: recortada, em fita ou alta. Quem decide é a cor dele.
                    half jeito = i.jeito, fita = step(0.72, jeito), alta = step(jeito, 0.34);
                    half s1 = Aleatorio(celula + 3.0), s2 = Aleatorio(celula + 11.0), s3 = Aleatorio(celula + 23.0);
                    half aberta = terreo * step(0.24, s1); // loja com vitrine; as outras estão de porta de aço fechada
                    // Longe as janelas viram uma média: nada de cintilar.
                    half perto = saturate(1.6 - max(w.x, w.y) * 2.2);
                    float2 meio = lerp(lerp(float2(0.5, 0.54), float2(0.5, 0.50), alta), float2(0.5, 0.56), fita), metade = lerp(lerp(float2(0.27, 0.25), float2(0.20, 0.36), alta), float2(0.52, 0.24), fita);
                    meio = lerp(meio, float2(0.5, 0.42), terreo); metade = lerp(metade, float2(0.455, 0.33), terreo);
                    half vao = lerp(0.30, Caixa(f, meio, metade, w), perto);

                    // ---- parede
                    half tijolo = step(albedo.g * 1.9, albedo.r) * (1.0 - terreo), grao = saturate(1.5 - length(w * E) * 32.0);
                    half manchaG = Mancha(q * 0.35), escorre = Mancha(float2(q.x * 2.3, q.y * 0.22)), reboco = Mancha(q * 0.9);
                    half2 junta = 0.0;
                    if (tijolo * grao > 0.0)
                    {
                        float2 g = q / float2(0.25, 0.082); g.x += 0.5 * frac(floor(g.y) * 0.5) * 2.0;
                        float2 k = floor(g), r = g - k, wg = fwidth(q) / float2(0.25, 0.082) + 0.02;
                        half massa = 1.0 - saturate((r.x - 0.05) / wg.x + 0.5) * saturate((r.y - 0.13) / wg.y + 0.5);
                        albedo *= lerp(1.0, lerp(0.72 + 0.56 * Aleatorio(k), 1.25, massa), grao * 0.8);
                        junta = half2(massa * 0.25 * (r.x < 0.5 ? -1.0 : 1.0), massa * 0.5) * grao;
                    }
                    else
                    {
                        // Placas de concreto: junta fina no meio de cada andar e entre as janelas.
                        half2 d = abs(half2(f.x, f.y - 0.06)) * E, linha = saturate((0.012 - d) / (w * E) + 0.5) * saturate(0.03 / (w * E));
                        albedo *= 1.0 - 0.45 * max(linha.x * alta, linha.y) * perto;
                    }
                    half claro = dot(albedo, half3(0.3, 0.55, 0.15));
                    albedo = lerp(claro.xxx, albedo, 0.78); // tinta de fachada desbota no sol
                    albedo = lerp(albedo + (0.10 + 0.20 * saturate(0.25 - claro)) * half3(1.0, 0.97, 0.90) * (1.0 - claro), albedo, tijolo);
                    // Moldura de reboco em volta das janelas recortadas e altas, com peitoril mais largo.
                    half moldura = (1.0 - fita) * (1.0 - terreo) * perto * (Caixa(f, meio, metade + float2(0.045, 0.034), w) + Caixa(f, float2(0.5, meio.y - metade.y - 0.026), float2(metade.x + 0.085, 0.018), w));
                    albedo = lerp(albedo, half3(0.50, 0.48, 0.44), saturate(moldura) * 0.85);
                    half gasto = saturate(1.0 - i.uv.y * 1.3);
                    albedo *= (0.80 + 0.30 * manchaG) * lerp(1.0, muro.b * 2.0, 0.75) * lerp(1.0, 0.78 + 0.30 * escorre, 0.5 + 0.5 * gasto);
                    albedo = lerp(albedo, albedo * half3(0.42, 0.39, 0.35), gasto * gasto * (0.35 + 0.65 * reboco));
                    // Escorrido de chuva nos cantos de baixo das janelas.
                    half abaixo = saturate((meio.y - metade.y - f.y) * 5.0) * (1.0 - terreo), canto = saturate(1.0 - abs(abs(f.x - 0.5) - metade.x) * 14.0);
                    albedo *= 1.0 - 0.30 * canto * step(0.0, meio.y - metade.y - f.y) * (1.0 - abaixo) * escorre * perto;
                    // Faixa saliente entre os andares: pega sol em cima e faz sombra embaixo.
                    half faixa = Caixa(float2(0.5, f.y), float2(0.5, 0.965), float2(0.6, 0.035), w) * perto * (1.0 - tijolo * (1.0 - terreo));
                    albedo = lerp(albedo, albedo * 1.22 + 0.01, faixa);
                    half salto = 0.10 * Lt.y / max(Lt.z, 0.12) / E.y; // altura da sombra dela, em andares
                    half sob = (0.93 - f.y) / max(w.y, 0.012);
                    sombra = lerp(1.0, saturate(1.0 - saturate(sob + 0.5) * saturate((salto - (0.93 - f.y)) / max(w.y, 0.02) + 0.5)), perto * (1.0 - tijolo));
                    oclusao *= lerp(1.0, 0.72 + 0.28 * saturate(sob * w.y * 6.0), perto);
                    N = normalize(N + (half3(-N0.z, 0.0, N0.x) * (muro.x - 0.5 + junta.x) + half3(0.0, 1.0, 0.0) * (muro.y - 0.5 + junta.y)) * 0.9);

                    // Letreiro da loja: cada uma tem a sua cor.
                    half letreiro = terreo * Caixa(f, float2(0.5, 0.845), float2(0.47, 0.065), w) * perto;
                    half3 corLoja = lerp(half3(0.09, 0.10, 0.11), 0.05 + saturate(abs(frac(s2 + half3(0.0, 0.33, 0.67)) * 2.0 - 1.0) * 0.30), step(0.45, s3)) * (0.5 + 0.5 * s1);
                    albedo = lerp(albedo, corLoja, letreiro);
                    liso = lerp(liso, 0.5, letreiro);

                    // ---- vão da janela: vidro recuado, com o lado de dentro da parede aparecendo
                    half3 D = half3(dot(-V, half3(-N0.z, 0.0, N0.x)), -V.y, max(dot(V, N0), 0.10));
                    // Cada prédio tem mais ou menos gente em casa; nos escritórios (fita) acende o andar quase todo.
                    half gente = Aleatorio(float2(floor(i.uv.x / 16.0), 7.0)), andar = Aleatorio(float2(floor(i.uv.x / 16.0), celula.y + 31.0));
                    half limiar = lerp(0.80 - 0.45 * gente, lerp(0.90, 0.22, step(0.62, andar)), fita);
                    half acesa = step(lerp(0.93, limiar, _Noite.x), s3), porta = terreo * (1.0 - aberta);
                    acesa = lerp(acesa, step(lerp(0.35, 0.22, _Noite.x), s3), terreo);
                    half3 lampada = fita > 0.5 && terreo < 0.5 ? half3(0.86, 0.94, 1.0) : s2 < 0.12 ? half3(0.42, 0.62, 1.0) * (0.55 + 0.25 * sin(_Time.y * 2.3 + s1 * 40.0) + 0.2 * sin(_Time.y * 5.1 + s3 * 90.0)) : s2 > 0.96 ? half3(1.0, 0.48, 0.38) : lerp(half3(1.0, 0.62, 0.30), half3(1.0, 0.80, 0.58), frac(s2 * 7.0));
                    lampada = lerp(lampada, lerp(half3(1.0, 0.90, 0.76), half3(0.80, 0.90, 1.0), step(0.6, s2)), terreo);
                    lampada *= 0.55 + 0.75 * frac(s1 * 13.0 + s3 * 5.0); // nem toda lâmpada tem a mesma força
                    half media = lerp(0.07, 0.45, _Noite.x); // de longe, a parte que está acesa
                #if defined(RALLY_LEVE)
                    half2 dentro = (f - meio) / metade;
                    half recuo = (1.0 - smoothstep(0.62, 0.95, dentro.y)) * (0.55 + 0.45 * smoothstep(-1.0, -0.72, dentro.x));
                    half3 visto = half3(0.020, 0.024, 0.028) + lampada * lerp(media, acesa, perto) * lerp(0.16 + 0.05 * terreo, 0.55, _Noite.x) * (0.5 + 0.5 * recuo);
                    half travessa = perto * (1.0 - terreo) * saturate((0.05 - abs(dentro.x)) / max(w.x * 3.2, 0.02) + 0.5);
                    half raso = lerp(1.0, recuo, perto);
                    vidro = vao * (1.0 - travessa) * (1.0 - porta);
                    albedo = lerp(albedo, half3(0.30, 0.30, 0.29), vao * (1.0 - vidro));
                #else
                    const float fundura = 0.24;
                    float2 g = f + D.xy / D.z * (fundura / E) * perto, r = (metade - abs(g - meio)) / w + 0.5;
                    half noVidro = saturate(r.x) * saturate(r.y), lateral = step(r.x, r.y);
                    // Lado do vão: peitoril claro embaixo, teto escuro em cima.
                    half3 Nv = lateral > 0.5 ? half3(-N0.z, 0.0, N0.x) * (g.x > meio.x ? -1.0 : 1.0) : half3(0.0, g.y > meio.y ? -1.0 : 1.0, 0.0);
                    half borda = vao * (1.0 - noVidro) * perto;
                    N = normalize(lerp(N, Nv, borda));
                    albedo = lerp(albedo, lerp(albedo * 0.9, half3(0.42, 0.41, 0.39), (1.0 - lateral) * step(g.y, meio.y) * (1.0 - terreo)), borda);
                    oclusao *= 1.0 - 0.40 * borda;
                    // Sombra do próprio vão sobre o vidro, a cortina e a esquadria.
                    float2 gs = g + Lt.xy / max(Lt.z, 0.05) * (fundura / E), rs = (metade - abs(gs - meio)) / max(w, 0.02) + 0.5;
                    half solDentro = saturate(rs.x) * saturate(rs.y) * step(0.0, Lt.z);
                    sombra = lerp(sombra, solDentro, vao * perto);

                    float2 dentro = (g - meio) / metade, wd = w / metade;
                    // Esquadria: aro e divisões finas, com espessura.
                    half aro = 1.0 - saturate((1.0 - abs(dentro.x) - 0.05 / (metade.x * E.x)) / wd.x + 0.5) * saturate((1.0 - abs(dentro.y) - 0.05 / (metade.y * E.y)) / wd.y + 0.5);
                    half x1 = terreo > 0.5 ? abs(abs(dentro.x) - 0.36) : fita > 0.5 ? abs(abs(dentro.x) - 0.48) : abs(dentro.x);
                    half y1 = terreo > 0.5 ? abs(dentro.y - 0.62) : alta > 0.5 ? abs(dentro.y - 0.45) : 9.0;
                    half divisao = max(saturate((0.028 / (metade.x * E.x) - x1) / wd.x + 0.5), saturate((0.028 / (metade.y * E.y) - y1) / wd.y + 0.5));
                    half esquadria = max(aro, divisao) * noVidro * perto * (1.0 - porta);
                    half3 corAro = lerp(jeito < 0.5 ? half3(0.52, 0.52, 0.50) : half3(0.035, 0.035, 0.04), half3(0.05, 0.05, 0.055), terreo);
                    albedo = lerp(albedo, corAro, esquadria);
                    liso = lerp(liso, 0.55, esquadria);
                    // Porta de aço ondulada das lojas fechadas.
                    half onda = frac(g.y * 34.0), nitida = saturate(1.3 - w.y * 60.0);
                    albedo = lerp(albedo, lerp(half3(0.30, 0.31, 0.32), half3(0.20, 0.24, 0.26), step(0.12, s1)) * lerp(0.85, 0.55 + 0.6 * smoothstep(0.0, 0.35, onda), nitida) * (0.65 + 0.5 * manchaG), porta * noVidro);
                    N = normalize(N + half3(0.0, (onda - 0.5) * 0.8 * nitida, 0.0) * porta * noVidro);
                    liso = lerp(liso, 0.42, porta * noVidro);
                    vidro = vao * lerp(1.0, noVidro * (1.0 - esquadria), perto) * (1.0 - porta);

                    half3 luzSala = SampleSH(N0) * lerp(0.16, 0.10, terreo) + 0.004;
                    half3 visto = 0.10 * luzSala + lampada * media * 0.30;
                    half raso = 1.0;
                    if (perto > 0.0 && vidro > 0.0)
                    {
                        float3 sala = float3(E, lerp(3.4, 4.4, terreo));
                        half4 comodo = Comodo(g * E, D, sala, s1, s2, terreo);
                        half3 perto3 = comodo.rgb * (luzSala * (0.6 + 1.2 / (1.0 + max(0.0, comodo.a))) + lampada * acesa * comodo.a * lerp(lerp(0.30, 0.62, terreo), lerp(0.85, 1.35, terreo), _Noite.x));
                        // Cortina ou persiana logo atrás do vidro, aberta até onde o sorteio mandar.
                        float2 gc = g + D.xy / D.z * (0.12 / E);
                        float2 dc = (gc - meio) / metade;
                        half persiana = step(0.62, s2), abre = 0.15 + 0.85 * frac(s2 * 9.0);
                        half pano = (persiana > 0.5 ? saturate((dc.y - 1.0 + 1.6 * abre * abre) / wd.y + 0.5) : saturate((abs(dc.x) - abre) / wd.x + 0.5)) * step(0.30, s2) * (1.0 - terreo);
                        half dobra = persiana > 0.5 ? lerp(0.8, 0.62 + 0.5 * frac(gc.y * 52.0), saturate(1.2 - w.y * 80.0)) : lerp(0.82, 0.72 + 0.28 * sin(gc.x * 90.0 + sin(gc.y * 9.0)), saturate(1.2 - w.x * 30.0));
                        half3 tecido = lerp(half3(0.62, 0.59, 0.53), half3(0.36, 0.38, 0.40), step(0.8, s1)) * dobra;
                        half3 noPano = tecido * (SampleSH(N0) * 0.55 + _MainLightColor.rgb * (saturate(Lt.z) * solDentro * 0.28) + lampada * acesa * (0.10 + 0.45 * _Noite.x));
                        visto = lerp(visto, lerp(perto3, noPano, pano), perto);
                        raso = 0.7 + 0.3 * solDentro;
                    }
                #endif
                    // Vidro: reflexo do céu em cima e da rua embaixo. Cada folha fica um fio torta, e o reflexo quebra de janela em janela.
                    half3 Ng = normalize(N0 + half3(-N0.z, 0.0, N0.x) * ((s1 - 0.5) * 0.035 + 0.012 * sin(f.y * 5.0 + s2 * 6.0)) + half3(0.0, (s3 - 0.5) * 0.045, 0.0));
                    half3 R = reflect(-V, Ng);
                    half fresnel = 0.075 + 0.925 * pow(1.0 - saturate(dot(Ng, V)), 5.0), rua = smoothstep(-0.05, 0.28, R.y + (Mancha(R.xz * 9.0 + celula.yy * 0.3) - 0.5) * 0.16);
                    half3 espelho = GlossyEnvironmentReflection(half3(R.x, abs(R.y) + 0.02, R.z), 0.06, 1.0) * lerp(0.16, 1.0, rua);
                    corVidro = visto * (1.0 - fresnel) + espelho * fresnel * raso;
                }
                else if (proprio < 0.5)
                {
                    // Superfície lisa: calçada com placas e concreto com grão. Nada na rua é de uma cor só.
                    half junto = saturate(1.4 - length(_WorldSpaceCameraPos - i.positionWS) * 0.012);
                    half telha = step(i.uv.y, -2.5), brilho = saturate(-1.0 - i.uv.y) * (1.0 - telha);
                    liso = lerp(liso, 0.90, brilho);
                    if (telha > 0.5)
                    {
                        // Telhas de barro: canais que descem a água e fiadas que fazem sombra uma na outra.
                        half3 desce = normalize(half3(N0.x, 0.0, N0.z) + 1e-4);
                        float2 g = float2(dot(i.positionWS.xz, float2(-desce.z, desce.x)) / 0.24, dot(i.positionWS.xz, desce.xz) / 0.34), k = floor(g), e = g - k, wg = fwidth(g);
                        half nitida = saturate(1.5 - max(wg.x, wg.y) * 2.2), onda = sin(e.x * 6.2832);
                        albedo *= lerp(0.86, (0.66 + 0.30 * Aleatorio(k) + 0.22 * onda) * lerp(0.45, 1.0, smoothstep(0.0, 0.16, e.y)), nitida) * (0.75 + 0.5 * Mancha(i.positionWS.xz * 0.7));
                        N = normalize(N + half3(-desce.z, 0.0, desce.x) * (cos(e.x * 6.2832) * -0.55 * nitida));
                    }
                    half passeio = step(0.95, N0.y) * step(abs(i.cor.r - 0.55) + abs(i.cor.g - 0.54) + abs(i.cor.b - 0.52), 0.02);
                    albedo *= lerp(1.0, muro.b * 2.0, (0.35 + 0.45 * passeio) * (1.0 - brilho)) * (0.90 + 0.20 * Mancha(q * 0.5 + i.positionWS.z * 0.37));
                    if (passeio > 0.5)
                    {
                        float2 g = i.positionWS.xz / 1.2, k = floor(g), r = abs(g - k - 0.5), wg = fwidth(g) + 0.004;
                        half junta = max(saturate((r.x - 0.488) / wg.x + 0.5) * saturate(0.03 / wg.x), saturate((r.y - 0.488) / wg.y + 0.5) * saturate(0.03 / wg.y));
                        albedo *= (0.90 + 0.18 * Aleatorio(k)) * (1.0 - 0.5 * junta) * (0.78 + 0.34 * Mancha(i.positionWS.xz * 0.8));
                        N = normalize(N + half3(muro.x - 0.5, 0.0, muro.y - 0.5) * 0.5 * junto);
                    }
                }

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                Light sol;
                // Só o chão usa a sombra pronta; nas paredes ela não corresponde à altura.
                half pronta = lerp(1.0, SombraPronta(i.positionWS.xz), step(0.9, N.y) * (1.0 - parede)) * sombra;
                half poca = _Chuva * saturate(N0.y * 4.0 - 3.0) * smoothstep(0.45, 0.62, Mancha(i.positionWS.xz * 0.45)) * (1.0 - parede);
                half3 cor = Iluminar(dados, MontarSuperficie(albedo * (1.0 - 0.28 * _Chuva), 0.0, lerp(lerp(liso, 0.30 + 0.45 * saturate(N.y), _Chuva), 0.9, poca), oclusao), pronta, sol);
                if (vidro > 0.0)
                {
                    half3 H = normalize(V + sol.direction);
                    corVidro += sol.color * sol.shadowAttenuation * pow(saturate(dot(N0, H)), 900.0) * 5.0;
                    cor = lerp(cor, corVidro, vidro);
                }
                cor += (i.uv.y > 8.0 ? half3(2.2, 1.25, 0.55) : albedo * i.uv.y) * proprio * _Realce * lerp(1.0, _Noite.x, step(i.uv.x, -2.5)); // -3 = só à noite
                return half4(AplicarNevoa(cor, i.positionWS), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertSombra
            #pragma fragment FragVazio
            #define RALLY_QUEBRA
            #include "RallyPassos.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertProfundidade
            #pragma fragment FragVazio
            #define RALLY_QUEBRA
            #include "RallyPassos.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
