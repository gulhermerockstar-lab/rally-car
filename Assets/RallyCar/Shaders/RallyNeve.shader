Shader "RallyCar/Neve"
{
    // Chão de todos os mapas: neve, terra, grama, cascalho, lama e asfalto. As cores vêm da ficha do mapa (MapInfo.cs).
    // Itens 1 (ruído procedural), 2 (mapa de normais), 3 (mapa de rugosidade) e 8 (luz dentro da neve).
    Properties
    {
        [NoScaleOffset] _NeveMapa ("Neve: normal XY, altura B, brilho A", 2D) = "grey" {}
        [NoScaleOffset] _GeloMapa ("Gelo: normal XY, trinca B, rugosidade A", 2D) = "grey" {}
        _CorInterna ("Cor da luz dentro da neve", Color) = (0.45, 0.68, 1, 1)
        _Relevo ("Forca do relevo", Range(0, 2)) = 1
        _SoltaA ("Chao solto, fundo", Color) = (0.906, 0.930, 0.963, 1)
        _SoltaB ("Chao solto, topo", Color) = (0.978, 0.982, 0.989, 1)
        _SoltaC ("Segundo chao, fundo", Color) = (0.6, 0.5, 0.4, 1)
        _SoltaD ("Segundo chao, topo", Color) = (0.7, 0.6, 0.5, 1)
        _Camadas ("Camadas nas encostas", Range(0, 1)) = 0
        [NoScaleOffset] _GramaCor ("Grama: foto da cor", 2D) = "grey" {}
        [NoScaleOffset] _GramaRelevo ("Grama: foto do relevo", 2D) = "grey" {}
        [NoScaleOffset] _TerraCor ("Terra: foto da cor", 2D) = "grey" {}
        [NoScaleOffset] _TerraRelevo ("Terra: foto do relevo", 2D) = "grey" {}
        [NoScaleOffset] _AsfaltoCor ("Asfalto: foto da cor", 2D) = "grey" {}
        [NoScaleOffset] _AsfaltoRelevo ("Asfalto: foto do relevo", 2D) = "grey" {}
        [NoScaleOffset] _RochaMapa ("Rocha: normal XY, altura B", 2D) = "grey" {}
        _Molhado ("Asfalto molhado", Range(0, 1)) = 0
        _BatidaA ("Pista, sulco", Color) = (0.765, 0.797, 0.839, 1)
        _BatidaB ("Pista, topo", Color) = (0.925, 0.940, 0.958, 1)
        _PlacaA ("Gelo ou lama, fundo", Color) = (0.397, 0.496, 0.557, 1)
        _PlacaB ("Gelo ou lama, claro", Color) = (0.767, 0.832, 0.872, 1)
        _Neve ("1 = neve e gelo, 0 = terra e lama", Range(0, 1)) = 1
        _Asfalto ("1 = asfalto com faixas, 2 = rodovia", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _CorInterna, _SoltaA, _SoltaB, _SoltaC, _SoltaD, _BatidaA, _BatidaB, _PlacaA, _PlacaB;
            half _Relevo, _Neve, _Asfalto, _Camadas, _Molhado;
        CBUFFER_END
        TEXTURE2D(_NeveMapa); SAMPLER(sampler_NeveMapa);
        TEXTURE2D(_GeloMapa); SAMPLER(sampler_GeloMapa);
        // Fotos de chão de verdade. A cor vem dividida pela média da foto: quem dá o tom é o mapa, e a foto dá o detalhe.
        TEXTURE2D(_GramaCor); TEXTURE2D(_TerraCor); TEXTURE2D(_AsfaltoCor); SAMPLER(sampler_GramaCor);
        TEXTURE2D(_GramaRelevo); TEXTURE2D(_TerraRelevo); TEXTURE2D(_AsfaltoRelevo);
        #if defined(RALLY_EXTREMO)
        // As mesmas fotos em 4096 pontos (GraphicsQuality.cs liga as texturas para todos os chãos de uma vez).
        TEXTURE2D(_GramaCor4K); TEXTURE2D(_TerraCor4K); TEXTURE2D(_AsfaltoCor4K); SAMPLER(sampler_GramaCor4K);
        TEXTURE2D(_GramaRelevo4K); TEXTURE2D(_TerraRelevo4K); TEXTURE2D(_AsfaltoRelevo4K); TEXTURE2D(_RochaMapa4K);
        #define _GramaCor _GramaCor4K
        #define _TerraCor _TerraCor4K
        #define _AsfaltoCor _AsfaltoCor4K
        #define _GramaRelevo _GramaRelevo4K
        #define _TerraRelevo _TerraRelevo4K
        #define _AsfaltoRelevo _AsfaltoRelevo4K
        #define _RochaMapa _RochaMapa4K
        #define sampler_GramaCor sampler_GramaCor4K
        #endif
        // Dois tamanhos girados entre si escondem a repetição.
        #if defined(RALLY_LEVE)
        #define FOTO(t, p) (SAMPLE_TEXTURE2D(t, sampler_GramaCor, (p) * 0.42).rgb * 4.0)
        #else
        #if !defined(RALLY_EXTREMO)
        TEXTURE2D(_RochaMapa);
        #endif
        // Cada região do chão lê a foto a partir de outro canto, e as vizinhas se misturam: o desenho não se repete em fileiras.
        // As derivadas vêm de fora para a leitura poder ficar dentro de "if": só a foto que aparece é lida.
        struct Recorte { float2 uv, dx, dy, deA, deB; float mix; };
        Recorte Recortar(float2 p, half regiao)
        {
            Recorte c;
            c.uv = p * 0.42; c.dx = ddx(c.uv); c.dy = ddy(c.uv);
            float n = regiao * 9.0, k = floor(n);
            c.mix = smoothstep(0.25, 0.75, n - k);
            c.deA = frac(sin(float2(3.0, 7.0) * k) * 17.13);
            c.deB = frac(sin(float2(3.0, 7.0) * (k + 1.0)) * 17.13);
            return c;
        }
        half3 Ler(TEXTURE2D_PARAM(t, s), Recorte c)
        {
            return lerp(SAMPLE_TEXTURE2D_GRAD(t, s, c.uv + c.deA, c.dx, c.dy).rgb, SAMPLE_TEXTURE2D_GRAD(t, s, c.uv + c.deB, c.dx, c.dy).rgb, c.mix);
        }
        float2 Girar(float2 v) { return float2(v.x * 0.28 + v.y * 0.96, v.y * 0.28 - v.x * 0.96) * 0.169; }
        half3 Foto(TEXTURE2D_PARAM(t, s), Recorte c)
        {
            return Ler(TEXTURE2D_ARGS(t, s), c) * 4.0 * lerp(1.0, SAMPLE_TEXTURE2D_GRAD(t, s, Girar(c.uv), Girar(c.dx), Girar(c.dy)).rgb * 4.0, 0.55);
        }
        #endif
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
            #pragma multi_compile_fragment _ RALLY_LEVE RALLY_EXTREMO

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; half4 soltaA : TEXCOORD3; half4 soltaB : TEXCOORD4; half3 soltaC : TEXCOORD5; half3 soltaD : TEXCOORD6; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                // Cores do chão: as do material ou, no mundo aberto, as da região deste ponto.
                o.soltaA = half4(_SoltaA.rgb, _Neve);
                o.soltaB = half4(_SoltaB.rgb, _Camadas);
                o.soltaC = _SoltaC.rgb;
                o.soltaD = _SoltaD.rgb;
                if (_Bioma.x > 0.0)
                {
                    o.soltaA = CorBioma(o.positionWS.xz, 0.0);
                    o.soltaB = CorBioma(o.positionWS.xz, 1.0);
                    o.soltaC = CorBioma(o.positionWS.xz, 2.0).rgb;
                    o.soltaD = CorBioma(o.positionWS.xz, 3.0).rgb;
                    // Areia da praia vale em qualquer região encostada no mar.
                    half praia = 1.0 - smoothstep(_Bioma.z, _Bioma.z + 90.0, o.positionWS.x);
                    o.soltaC = lerp(o.soltaC, half3(0.604, 0.448, 0.232), praia);
                    o.soltaD = lerp(o.soltaD, half3(0.846, 0.710, 0.448), praia);
                }
                return o;
            }

            half4 frag(Saida i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                half asfalto = saturate(_Asfalto);
                half gelo = i.cor.r, ao = i.cor.g, batida = i.cor.b;
                // Asfalto é asfalto mesmo cercado de neve.
                half camadas = i.soltaB.a;
                float3 paraCamera = _WorldSpaceCameraPos - i.positionWS;
                float dist = length(paraCamera);
                half3 V = paraCamera / dist;

                // Três escalas de ruído, giradas entre si para esconder a repetição.
                half4 fino = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.31);
                half4 medio = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 0.067);
                half4 grande = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p.yx * 0.0125 + 0.37);
                // Beirada da pista: o asfalto quebra em lascas e a terra invade em línguas, em vez de um degradê liso.
            #if defined(RALLY_LEVE)
                if (_Asfalto > 0.0)
            #endif
                {
                half orla = batida * (1.0 - batida) * 4.0;
                batida = saturate((batida - 0.5 + orla * ((fino.b - 0.5) * 0.5 + (medio.b - 0.5) * 0.5)) * (1.0 + asfalto * 6.0 + orla) + 0.5);
                }
                half nevado = i.soltaA.a * (1.0 - asfalto * batida);
                half3 chao = normalize(i.normalWS);
                half2 solta = (fino.xy - 0.5) * 1.3 + (medio.xy - 0.5) * 1.5 + (grande.xy - 0.5) * 0.7;

                // Estrada: sulcos esticados no sentido do movimento (UV = lateral, distância).
                half4 sulco = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, float2(i.uv.x * 0.42, i.uv.y * 0.034));
                half4 grao = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, i.uv * 0.9);
                half2 pisada = half2((sulco.x - 0.5) * 2.1, (sulco.y - 0.5) * 0.25) + (grao.xy - 0.5) * 0.7;
            #if defined(RALLY_LEVE)
                half4 vidro = 0.5; // sem gelo no mapa, uma leitura a menos
                if (_Neve > 0.0 || _Bioma.x > 0.0) vidro = SAMPLE_TEXTURE2D(_GeloMapa, sampler_GeloMapa, p * 0.13);
            #else
                half4 vidro = SAMPLE_TEXTURE2D(_GeloMapa, sampler_GeloMapa, p * 0.13);
            #endif

                // O gelo aparece primeiro nos sulcos: a borda segue o relevo, não um degradê liso.
                half mascara = saturate((gelo - 0.5 + (sulco.b - 0.5) * 0.9) * 4.0 + 0.5) * step(0.02, gelo);
                half2 poca = lerp((medio.xy - 0.5) * 0.5, (vidro.xy - 0.5) * 0.35, nevado);
                pisada = lerp(pisada, (grao.xy - 0.5) * 0.55, asfalto);
                half2 nxy = lerp(lerp(solta, pisada, batida), poca, mascara) * _Relevo;
                half miudo = 0.5, pedra = 0.0;
            #if !defined(RALLY_LEVE)
                // Inclinação: no barranco a grama rala e mostra a terra; no paredão sobra a rocha, com a foto projetada de lado.
                half tombo = 1.0 - chao.y + (medio.b - 0.5) * 0.16 + (grande.b - 0.5) * 0.14;
                half solo = smoothstep(0.045, 0.15, tombo) * (1.0 - nevado) * (1.0 - batida) * (1.0 - camadas);
                // O barranco da estrada (UV = lateral e distância, diferente do lugar no mapa) é terra empurrada, não pedra.
                half penha = smoothstep(0.17, 0.33, tombo) * (1.0 - batida) * step(abs(i.uv.x - p.x) + abs(i.uv.y - p.y), 0.05);
                // Acostamento: faixa de cascalho e terra pisada entre o asfalto e o mato.
                half acosta = asfalto * (1.0 - batida) * (1.0 - nevado) * saturate((i.cor.b - 0.10 + (medio.b - 0.5) * 0.7 + (fino.b - 0.5) * 0.5) * 5.0) * step(0.004, i.cor.b);
                half3 lasca = 0.5, desvio = 0.0;
                float3 rx = ddx(i.positionWS) * 0.21, ry = ddy(i.positionWS) * 0.21;
                if (penha > 0.01)
                {
                    float3 q = i.positionWS * 0.21;
                    half2 lado = chao.xz * chao.xz + 0.001;
                    lado /= lado.x + lado.y;
                    half3 a = SAMPLE_TEXTURE2D_GRAD(_RochaMapa, sampler_GramaCor, q.zy, rx.zy, ry.zy).rgb, b = SAMPLE_TEXTURE2D_GRAD(_RochaMapa, sampler_GramaCor, q.xy, rx.xy, ry.xy).rgb;
                    half3 larga = SAMPLE_TEXTURE2D_GRAD(_RochaMapa, sampler_GramaCor, float2(q.x + q.z, q.y) * 0.23, float2(rx.x + rx.z, rx.y) * 0.23, float2(ry.x + ry.z, ry.y) * 0.23).rgb;
                    lasca = (a * lado.x + b * lado.y) * 0.6 + larga * 0.4;
                    desvio = (half3(0, a.y - 0.5, a.x - 0.5) * lado.x + half3(b.x - 0.5, b.y - 0.5, 0) * lado.y) * 2.2 * penha;
                }
            #endif
                // Foto do chão: grama onde a cor é verde, terra no resto e asfalto na pista. Na neve não entra.
                half3 foto = 1.0;
                half fotoAltura = 0.5;
                bool temFoto = _Neve < 0.99 || _Asfalto > 0.0 || _Bioma.x > 0.0;
                if (temFoto)
                {
                    half verde = saturate((i.soltaA.g + i.soltaB.g) / max(i.soltaA.r + i.soltaB.r, 0.01) * 5.0 - 4.7) * (1.0 - batida) * step(0.02, i.cor.a);
                #if !defined(RALLY_LEVE)
                    verde *= (1.0 - solo) * (1.0 - acosta);
                #endif
                    half manto = saturate((fino.b - 0.5) * 1.6 + verde * 2.0 - 0.5) * step(0.01, verde) * i.cor.a;
                    half pista = asfalto * batida;
                #if defined(RALLY_LEVE)
                    foto = lerp(FOTO(_TerraCor, p), FOTO(_GramaCor, p), manto);
                    foto = lerp(dot(foto, half3(0.3, 0.59, 0.11)).xxx, foto, 0.55);
                    if (_Asfalto > 0.0) foto = lerp(foto, FOTO(_AsfaltoCor, p), pista);
                #else
                    Recorte rec = Recortar(p, grande.b);
                #if defined(RALLY_EXTREMO)
                    // Paralaxe com oclusão: o olhar desce pelo relevo da foto até bater nele; pedra e torrão ganham volume e escondem o que está atrás.
                    half firmeza = abs(rec.mix - 0.5) * 2.0, seco0 = (1.0 - nevado) * (1.0 - mascara) * (1.0 - penha);
                    half prof = lerp(lerp(0.050, 0.034, manto), 0.011, pista) * saturate(1.45 - dist / 26.0) * seco0 * smoothstep(0.02, 0.30, firmeza);
                    if (prof > 0.001)
                    {
                        float2 de = rec.uv + (rec.mix < 0.5 ? rec.deA : rec.deB), desce = V.xz / max(dot(V, chao), 0.20) * (prof * 0.42);
                        #define ALTURA(u) (pista > 0.5 ? SAMPLE_TEXTURE2D_GRAD(_AsfaltoRelevo, sampler_GramaCor, u, rec.dx, rec.dy).b : manto > 0.5 ? SAMPLE_TEXTURE2D_GRAD(_GramaRelevo, sampler_GramaCor, u, rec.dx, rec.dy).b : SAMPLE_TEXTURE2D_GRAD(_TerraRelevo, sampler_GramaCor, u, rec.dx, rec.dy).b)
                        int camadasP = (int)lerp(18.0, 9.0, saturate(dot(V, chao)));
                        float fatia = 1.0 / camadasP, nivelP = 1.0, h1 = 1.0, h0 = 1.0;
                        float2 u = de;
                        [loop] for (int c0 = 0; c0 < camadasP; c0++)
                        {
                            h1 = ALTURA(u);
                            if (h1 >= nivelP) break;
                            h0 = h1;
                            nivelP -= fatia;
                            u -= desce * fatia;
                        }
                        // Entre as duas últimas fatias, o cruzamento exato.
                        float passou = h1 - nivelP, faltou = nivelP + fatia - h0;
                        float volta = saturate(passou / max(passou + faltou, 1e-4));
                        u += desce * fatia * volta;
                        nivelP += fatia * volta;
                        rec.uv += u - de;
                        // E a luz faz o mesmo caminho: cada pedra joga sombra nas vizinhas.
                        float3 paraSol = _MainLightPosition.xyz;
                        float2 sobe = paraSol.xz / max(dot(paraSol, chao), 0.22) * (prof * 0.42);
                        float tampa = 0.0;
                        for (int c1 = 1; c1 <= 6; c1++)
                        {
                            float k = c1 / 6.0;
                            k *= k;
                            tampa = max(tampa, ALTURA(u + sobe * (k * (1.0 - nivelP))) - lerp(nivelP, 1.0, k) - 0.02);
                        }
                        SombraFina = 1.0 - saturate(tampa * 7.0) * 0.85 * saturate(1.3 - dist / 20.0);
                    }
                #endif
                    half3 rel = half3(0.5, 0.5, 0.5);
                    if (pista < 0.99)
                    {
                        half3 f0 = 0.0, r0 = 0.0;
                        if (manto < 0.99) { f0 = Foto(TEXTURE2D_ARGS(_TerraCor, sampler_GramaCor), rec) * (1.0 - manto); r0 = Ler(TEXTURE2D_ARGS(_TerraRelevo, sampler_GramaCor), rec) * (1.0 - manto); }
                        if (manto > 0.01) { f0 += Foto(TEXTURE2D_ARGS(_GramaCor, sampler_GramaCor), rec) * manto; r0 += Ler(TEXTURE2D_ARGS(_GramaRelevo, sampler_GramaCor), rec) * manto; }
                        foto = lerp(dot(f0, half3(0.3, 0.59, 0.11)).xxx, f0, 0.55);
                        rel = r0;
                    }
                    if (pista > 0.01) { foto = lerp(foto, Foto(TEXTURE2D_ARGS(_AsfaltoCor, sampler_GramaCor), rec), pista); rel = lerp(rel, Ler(TEXTURE2D_ARGS(_AsfaltoRelevo, sampler_GramaCor), rec), pista); }
                    half firme = (1.0 - nevado) * (1.0 - mascara);
                    // No paredão a foto de cima sairia esticada: lá quem manda é a rocha.
                    foto = lerp(foto, half3(1, 1, 1), penha);
                    rel = lerp(rel, half3(0.5, 0.5, 0.5), penha);
                    nxy = lerp(nxy, nxy * 0.45 + (rel.xy - 0.5) * lerp(1.9, 1.3, pista), firme);
                    fotoAltura = lerp(0.5, rel.b, firme);
                #endif
                    foto = lerp(half3(1, 1, 1), foto, (1.0 - nevado) * (1.0 - mascara * 0.8 * (1.0 - pista)));
                }
            #if !defined(RALLY_LEVE)
                // Perto da câmera: grão miúdo e, fora da neve, pedrinhas soltas com volume.
                half junto = saturate(1.35 - dist / 26.0);
                half4 detalhe = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, float2(p.x * 0.8 + p.y * 0.6, p.y * 0.8 - p.x * 0.6) * 1.35);
                miudo = lerp(0.5, detalhe.b, junto);
                nxy += (detalhe.xy - 0.5) * junto * lerp(1.1, 0.5, max(nevado, asfalto * batida)) * (1.0 - mascara);
                float2 gp = p * 5.5, gc = floor(gp);
                half gs = Aleatorio(gc + 31.0);
                float2 gd = gp - gc - 0.3 - 0.4 * float2(gs, frac(gs * 7.3));
                half gr = 0.07 + 0.15 * frac(gs * 3.7);
                pedra = saturate((gr - length(gd)) / 0.035) * step(0.86, gs) * junto * (1.0 - nevado) * (1.0 - asfalto * batida) * (1.0 - mascara);
                nxy += gd / gr * pedra * 0.8;
                nxy *= 1.0 - 0.7 * penha;
            #endif

                half3 N = chao;
                half3 T = normalize(cross(N, half3(0, 0, 1))), B = cross(T, N);
            #if !defined(RALLY_LEVE)
                // Areia e pó: marolas do vento, só onde o segundo chão é claro e amarelado.
                half duna = saturate((i.soltaC.r + i.soltaC.g - 0.62) * 5.0) * saturate((i.soltaC.r - i.soltaC.b * 1.4) * 6.0) * smoothstep(0.35, 0.75, 1.0 - i.cor.a) * (1.0 - batida) * (1.0 - penha) * saturate(1.4 - dist / 45.0);
                half marola = 0.0;
                if (duna > 0.01)
                {
                    float fase = p.x * 7.1 + p.y * 4.3 + medio.b * 9.0 + grande.b * 30.0;
                    marola = sin(fase) * duna;
                    nxy += half2(0.34, 0.20) * cos(fase) * duna;
                }
                N += desvio;
            #endif
                N = normalize(N + T * nxy.x + B * nxy.y);

                half altura = fino.b * 0.45 + medio.b * 0.35 + grande.b * 0.2;
                half3 corSolta = lerp(i.soltaA.rgb, i.soltaB.rgb, saturate(altura + (grande.b - 0.5) * 0.9 * (1.0 - nevado)));
                // Manchas de dezenas de metros: mato mais seco aqui, mais fechado ali.
                half vasto = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p * 0.0031 + 0.61).b;
                half seco = smoothstep(0.44, 0.66, vasto * 0.6 + grande.b * 0.4) * (1.0 - nevado);
                corSolta = lerp(corSolta, Natural(corSolta) * lerp(half3(0.92, 0.96, 0.95), half3(1.22, 1.06, 0.92), seco), 1.0 - nevado);
                // Segundo chão do mapa: areia, rocha ou folhas caídas. A borda segue o relevo.
                half outro = saturate((1.0 - i.cor.a - 0.5 + (fino.b - 0.5) * 0.7 + (grande.b - 0.5) * 0.5) * 3.5 + 0.5) * step(0.004, 1.0 - i.cor.a);
                half3 corOutra = lerp(i.soltaC, i.soltaD, saturate(altura + (medio.b - 0.5) * 0.9));
                // Paredão: camadas horizontais de rocha, um pouco tortas.
                half faixa = sin(i.positionWS.y * 1.55 + (grande.b - 0.5) * 5.0) * 0.5 + sin(i.positionWS.y * 3.9 + 1.0 + (medio.b - 0.5) * 3.0) * 0.3;
                corOutra *= 1.0 + camadas * faixa * 0.55;
                corOutra = Natural(corOutra);
                corSolta = lerp(corSolta, corOutra, outro);
            #if !defined(RALLY_LEVE)
                // Campos de centenas de metros: um mais seco, outro mais fechado. De longe é isto que quebra o tapete igual.
                half campo = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, float2(p.y + p.x * 0.4, p.x - p.y * 0.4) * 0.00083 + 0.23).b;
                corSolta *= lerp(half3(1, 1, 1), lerp(half3(0.74, 0.84, 0.76), half3(1.24, 1.12, 0.94), smoothstep(0.34, 0.66, campo * 0.7 + vasto * 0.3)), (1.0 - nevado) * (1.0 - 0.6 * camadas));
                corSolta *= 1.0 + 0.10 * marola;
                // Neve: crosta soprada pelo vento em algumas áreas e, na beira da pista, a sujeira que o pneu joga.
                corSolta *= 1.0 - nevado * (0.16 * smoothstep(0.44, 0.60, campo * 0.5 + grande.b * 0.5) + 0.10 * (1.0 - altura));
                corSolta = lerp(corSolta, half3(0.40, 0.36, 0.31), nevado * i.cor.b * (1.0 - i.cor.b) * 4.0 * smoothstep(0.42, 0.62, fino.b * 0.6 + medio.b * 0.4) * 0.55);
                half3 corSolo = lerp(half3(0.215, 0.150, 0.092), i.soltaC * 0.75, 0.35) * (0.62 + 0.76 * altura);
                corSolta = lerp(corSolta, corSolo, solo * (1.0 - 0.6 * outro));
                corSolta = lerp(corSolta, half3(0.270, 0.232, 0.186) * (0.55 + 0.9 * fino.b), acosta * 0.9);
                half3 corRocha = lerp(half3(0.190, 0.182, 0.172), Natural(i.soltaC), 0.25 + 0.75 * camadas) * (1.0 + (0.30 + 0.25 * camadas) * faixa);
                corSolta = lerp(corSolta, lerp(corRocha, corSolta, camadas * 0.3) * (0.42 + 1.15 * lasca.b), penha * (1.0 - nevado));
            #endif
                // Neve não para em encosta íngreme: aparece a rocha, em faixas que seguem o relevo.
                half rocha = smoothstep(0.10, 0.30, 1.0 - chao.y + (grande.b - 0.5) * 0.34 + (medio.b - 0.5) * 0.20) * nevado * (1.0 - batida);
                corSolta = lerp(corSolta, half3(0.150, 0.145, 0.142) * (0.55 + 0.9 * medio.b) * (1.0 + 0.35 * faixa)
                #if !defined(RALLY_LEVE)
                    * lerp(1.0, 0.5 + lasca.b, penha)
                #endif
                    , rocha * 0.92);
                half trilha = lerp(saturate(sulco.b * 1.25 + (grao.b - 0.5) * 0.5), grao.b, asfalto);
                half3 corBatida = lerp(_BatidaA.rgb, _BatidaB.rgb, trilha);
                half3 corPlaca = lerp(_PlacaA.rgb, _PlacaB.rgb, lerp(medio.b, saturate(vidro.b * 0.9 + 0.12), nevado));
                half piche = asfalto * batida;
                // No asfalto, a mancha é barro fino espalhado pelos pneus: escura, rala e da cor da pista.
                corPlaca = lerp(corPlaca, lerp(corBatida * 0.50, Natural(corPlaca) * 0.55, 0.45), piche);
                half3 albedo = lerp(lerp(corSolta, corBatida, batida), corPlaca, mascara * (1.0 - 0.35 * piche));
                half remendo = 0.0;
                if (piche > 0.01)
                {
                #if !defined(RALLY_LEVE)
                    // Recapeamentos: retângulos de uma faixa de largura, de tom diferente e com emenda de piche.
                    float2 c = float2(i.uv.x / 2.675, i.uv.y / 17.0);
                    c.y += Aleatorio(float2(floor(c.x), 3.0)) * 5.0;
                    float2 cc = floor(c), cf = c - cc;
                    half sorte2 = Aleatorio(cc + 11.0), fim = 0.25 + 0.7 * frac(sorte2 * 29.0);
                    float2 m = float2(min(cf.x, 1.0 - cf.x) * 2.675, min(cf.y, fim - cf.y) * 17.0), fw = fwidth(i.uv) + 0.01;
                    half ha = step(0.80, sorte2) * step(abs(i.uv.x), 5.3) * piche;
                    half dentroR = saturate(min(m.x / fw.x, m.y / fw.y) + 0.5), emenda = dentroR * (1.0 - saturate(min((m.x - 0.05) / fw.x, (m.y - 0.05) / fw.y) + 0.5));
                    remendo = dentroR * ha;
                    albedo *= 1.0 - remendo * (frac(sorte2 * 71.0) > 0.35 ? 0.24 : -0.14);
                    albedo *= 1.0 - 0.5 * emenda * ha;
                    // Trincas: cobras de piche onde a prefeitura selou, e couro de jacaré nas trilhas de roda dos trechos mais gastos.
                    half longe = saturate(1.25 - dist / 70.0), gasto = smoothstep(0.47, 0.60, vasto * 0.55 + grande.b * 0.45);
                    if (longe > 0.01)
                    {
                        half veio = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, float2(i.uv.x * 0.040, i.uv.y * 0.017) + 0.19).b;
                        half grossura = max(fwidth(veio), 0.0016);
                        half cobra = saturate((0.0045 - abs(veio - 0.5)) / grossura + 0.5) * longe * (1.0 - gasto * 0.5) * (1.0 - remendo);
                        half jacare = SAMPLE_TEXTURE2D(_GeloMapa, sampler_GeloMapa, p * 0.47 + 0.3).b;
                        half trilhaR = 1.0 - smoothstep(0.3, 1.15, abs(abs(abs(i.uv.x) - 2.7) - 0.8));
                        jacare = smoothstep(0.25, 0.7, jacare) * trilhaR * gasto * longe * (1.0 - remendo);
                        albedo *= 1.0 - piche * max(cobra * 0.62, jacare * 0.50);
                    }
                    // Poeira e cascalho trazidos do acostamento se juntam na beira, onde ninguém passa.
                    half beirada = smoothstep(4.7, 6.1, abs(i.uv.x) + (medio.b - 0.5) * 1.6) * piche * saturate(i.cor.b < 0.999 || abs(i.uv.x) < 6.0 ? 1.0 : 0.0) * (1.0 - nevado);
                    albedo = lerp(albedo, half3(0.20, 0.175, 0.145), beirada * (0.15 + 0.5 * fino.b));
                #endif
                    // Mancha de óleo no meio de cada faixa, entre as rodas; e a pista mais clara onde quase ninguém passa.
                    half miolo = 1.0 - smoothstep(0.10, 0.55, abs(abs(i.uv.x) - 2.7));
                    albedo *= 1.0 - piche * miolo * 0.22 * saturate(sulco.b * 1.6 - 0.3);
                    albedo *= 1.0 + piche * ((vasto - 0.5) * 0.45 + (grande.b - 0.5) * 0.25);
                }
                // Terra, grama e asfalto variam mais que a neve: torrões escuros, marcas de roda nas duas faixas e remendos.
                half terra = 1.0 - nevado;
                albedo *= foto * (1.0 + terra * ((miudo - 0.5) * 0.35 + (fino.b - 0.5) * 0.25 + (grande.b - 0.5) * 0.35));
                half roda = 1.0 - smoothstep(0.25, 0.95, abs(abs(abs(i.uv.x) - 2.7) - 0.8));
                albedo *= 1.0 - batida * roda * (0.10 + 0.14 * terra) * (0.6 + 0.4 * medio.b);
                albedo = lerp(albedo, dot(albedo, half3(0.33, 0.4, 0.27)) * half3(1.35, 1.28, 1.2) * (0.7 + 0.6 * frac(altura * 13.0)), pedra);

                // Rugosidade: neve fosca, estrada semi-polida, gelo espelhado, lama molhada, terra seca sem brilho.
                half liso = lerp(lerp(0.22, 0.30 + 0.28 * (1.0 - sulco.b), batida), 1.0 - vidro.a * 0.55, mascara);
                liso = lerp(lerp(lerp(0.08, 0.14 + (0.14 + 0.12 * roda) * asfalto, batida), lerp(0.62 + 0.2 * (1.0 - medio.b), 0.46, piche), mascara), liso, nevado);
                // Chuva e água parada. _Chuva molha na hora; _Pocas é a água que já juntou, e enche a partir das baixadas.
                half agua = max(max(_Molhado, _Pocas), _Chuva * 0.35), umido = max(_Chuva, saturate(_Pocas * 1.6));
                half molhado = max(_Molhado, umido), barro = umido * (1.0 - nevado) * (1.0 - piche);
                half baixada = grande.b * 0.62 + medio.b * 0.26 + sulco.b * 0.12 + roda * 0.05, nivel = lerp(0.74, 0.495, agua);
                // Beirada da poça: primeiro o chão encharcado, escuro; dentro, a lâmina lisa.
                half funda = smoothstep(nivel, nivel + 0.05, baixada) * step(0.02, agua), beira = smoothstep(nivel - 0.10, nivel + 0.02, baixada) * step(0.02, agua);
                half poca2 = piche * funda;
                liso = lerp(liso, lerp(lerp(0.52, 0.72, beira), 0.96, poca2), molhado * piche);
                albedo *= 1.0 - (0.34 + 0.14 * beira) * molhado * piche;
                // Terra e grama: mais escuras, com lâminas de água barrenta nas baixadas da estrada.
                half lamina = (1.0 - nevado) * (1.0 - piche) * funda * saturate(batida * 1.1 + 0.12 * step(0.99, chao.y) * (1.0 - batida));
                albedo *= 1.0 - barro * (0.28 + 0.12 * batida + 0.12 * beira * batida);
                liso = lerp(liso, lerp(lerp(0.34, 0.58, beira), 0.94, lamina), barro * (0.50 + 0.50 * batida));
                albedo *= 1.0 - 0.12 * _Chuva * nevado;
                // Neve de verdade devolve uns 75% da luz: mais que isso o sol estoura e o relevo some.
                albedo *= 1.0 - nevado * (0.33 - 0.18 * altura);
                poca2 = max(poca2, lamina * barro);
                // Água funda engole o grão do chão.
                albedo *= 1.0 - 0.45 * poca2;
                N = normalize(lerp(N, chao, poca2 * 0.97));
            #if !defined(RALLY_LEVE)
                // Anéis das gotas batendo na água.
                if (_Chuva > 0.05 && poca2 > 0.05 && dist < 24.0)
                {
                    half2 onda = 0.0;
                    for (int g = 0; g < 2; g++)
                    {
                        float2 q = p * (3.1 + 1.7 * g) + 17.0 * g, gc2 = floor(q);
                        float sorte = Aleatorio(gc2 + 3.0), tempo = frac(_Time.y * 1.35 + sorte * 7.0);
                        float2 v2 = q - gc2 - 0.3 - 0.4 * float2(frac(sorte * 57.0), frac(sorte * 131.0));
                        float r2 = length(v2);
                        onda += v2 / max(r2, 0.01) * sin((r2 - tempo * 0.30) * 60.0) * smoothstep(0.07, 0.0, abs(r2 - tempo * 0.30)) * (1.0 - tempo);
                    }
                    N = normalize(N + half3(onda.x, 0.0, onda.y) * 0.16 * poca2 * _Chuva * saturate(1.6 - dist / 15.0));
                }
            #endif
                ao *= saturate(0.62 + 0.76 * fotoAltura);
                ao *= lerp(0.78 + 0.22 * altura, 1.0, mascara) * lerp(1.0, 0.70 + 0.60 * miudo, terra);

                // Faixas pintadas, com borda suavizada pelo tamanho do ponto na tela.
                float2 w = fwidth(i.uv) + 0.004;
                half eixo = saturate((0.09 - abs(i.uv.x)) / w.x + 0.5) * saturate((0.22 - abs(frac(i.uv.y / 9.0) - 0.5)) * 9.0 / w.y + 0.5);
                half borda = saturate((0.08 - abs(abs(i.uv.x) - 5.35)) / w.x + 0.5);
                // Rodovia (_Asfalto = 2): duas linhas amarelas no meio e faixas brancas tracejadas entre as pistas de cada mão.
                half rodovia = saturate(_Asfalto - 1.0);
                half meio = saturate((0.045 - abs(abs(i.uv.x) - 0.12)) / w.x + 0.5);
                half faixas = saturate((0.05 - abs(abs(i.uv.x) - 2.72)) / w.x + 0.5) * saturate((0.17 - abs(frac(i.uv.y / 12.0) - 0.5)) * 12.0 / w.y + 0.5);
                eixo = lerp(eixo, meio, rodovia);
                borda = max(borda, faixas * rodovia);
                half tinta = asfalto * step(0.9, batida) * smoothstep(0.16, 0.34, grao.b * 0.55 + fotoAltura * 0.45) * (0.72 + 0.28 * medio.b) * saturate(1.0 - dist / 420.0);
                albedo = lerp(albedo, lerp(half3(0.62, 0.62, 0.60), half3(0.75, 0.45, 0.06), eixo), max(eixo, borda) * tinta * (1.0 - 0.55 * poca2) * (1.0 - 0.75 * remendo));

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                SurfaceData sup = MontarSuperficie(albedo, 0.0, liso, ao);
                Light sol;
                half3 cor = Iluminar(dados, sup, SombraPronta(p), sol);
                // Água parada e pista encharcada espelham o céu: quase nada olhando de cima, muito olhando rasante.
                half lago = max(poca2, 0.45 * beira * molhado * piche);
            #if defined(RALLY_EXTREMO)
                lago = max(lago, 0.34 * molhado * piche); // a película de água do asfalto inteiro
            #endif
                if (lago > 0.02)
                {
                    half deLado = 1.0 - saturate(dot(N, V));
                    half3 espelho = GlossyEnvironmentReflection(reflect(-V, N), lerp(0.42, 0.05, poca2), 1.0) * max(1.0, _CeuTinta.g) * 1.25;
                #if defined(RALLY_EXTREMO)
                    // O cenário, os carros e as lanternas aparecem de cabeça para baixo na água.
                    half3 Na = normalize(lerp(lerp(N, chao, 0.80), N, poca2));
                    half4 visto = Tela(i.positionWS, reflect(-V, Na), lerp(0.030, 0.0, smoothstep(0.1, 0.7, poca2)));
                    espelho = lerp(espelho, visto.rgb, visto.a);
                    deLado = saturate(deLado * 1.08);
                #endif
                    cor = lerp(cor, espelho, lago * saturate(0.06 + 0.92 * deLado * deLado));
                }
            #if defined(RALLY_EXTREMO)
                // Gelo polido também espelha.
                else if (mascara * nevado > 0.05)
                {
                    half rasa = 1.0 - saturate(dot(N, V));
                    half4 visto = Tela(i.positionWS, reflect(-V, normalize(lerp(N, chao, 0.7))), 0.012);
                    cor = lerp(cor, visto.rgb, visto.a * mascara * nevado * saturate(0.03 + 0.55 * rasa * rasa * rasa));
                }
            #endif

                if (molhado * asfalto > 0.0 && _Noite.x > 0.0)
                {
                    // Reflexo comprido das luzes na pista: procura no mapa de luz na direção do olhar.
                    half3 r = reflect(-V, N);
                    float2 passo = normalize(r.xz + 0.0001) * 7.0;
                    half3 brilhos = LuzPronta(p + passo) * 0.5 + LuzPronta(p + passo * 2.1) * 0.35 + LuzPronta(p + passo * 3.4) * 0.25;
                    half rasante = pow(1.0 - saturate(dot(N, V)), 3.0);
                    cor += brilhos * batida * molhado * (0.03 + 0.55 * rasante) * (0.30 + 0.20 * beira + 0.35 * poca2) * (0.75 + 0.5 * grao.b);
                }

            #if !defined(RALLY_LEVE)
                // Espalhamento interno: a luz contorna o relevo, atravessa cristas contra o sol e azula a sombra.
                half ndl = dot(N, sol.direction), neve = (1.0 - mascara) * nevado;
                half envolve = saturate((ndl + 0.42) / 1.42) - saturate(ndl);
                half contra = pow(saturate(dot(V, -normalize(sol.direction + N * 0.35))), 5.0);
                half3 dentro = _CorInterna.rgb * sol.color * neve;
                cor += dentro * albedo * (envolve * 0.34 + contra * altura * 0.5) * (0.12 + 0.88 * sol.shadowAttenuation);

                // Cristais: poucos pontos acendem conforme o ângulo da câmera.
                float2 celula = floor(p * 46.0);
                half sorte = Aleatorio(celula);
                half angulo = frac(sorte * 17.0 + dot(V, half3(3.1, 5.3, 4.1)) * 2.2);
                half brilho = step(0.965, sorte) * smoothstep(0.90, 1.0, angulo) * saturate(1.0 - dist / 16.0);
                cor += brilho * neve * sol.color * sol.shadowAttenuation * saturate(ndl + 0.3) * 1.6;
            #endif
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
            #include "RallyPassos.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
