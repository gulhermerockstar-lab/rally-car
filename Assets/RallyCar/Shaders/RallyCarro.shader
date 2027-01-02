Shader "RallyCar/Carro"
{
    // Um material para o carro inteiro: UV.x = tinta da equipe, UV.y = tipo de material
    // (0 pintura, 1 vidro, 2 borracha, 3 metal, 4 farol, 5 lanterna, 6 tecido, 7 grade, 8 cabine).
    // Por dentro (CarInteriorMesh.cs): 9 forro com janelas recortadas, 10 mostradores, 11 espelho, 12 tela, 13 couro.
    // Vidros, colunas, vãos das portas, faróis e grade são desenhados aqui, ponto a ponto: a borda fica lisa em qualquer distância.
    Properties
    {
        _Cor ("Cor da equipe", Color) = (0.72, 0.03, 0.02, 1)
        _Cor2 ("Cor do adesivo", Color) = (0.9, 0.9, 0.88, 1)
        _CorRoda ("Cor das rodas", Color) = (0.55, 0.40, 0.14, 1)
        _CorFarol ("Cor dos farois", Color) = (1, 0.97, 0.9, 1)
        _CorBarro ("Neve, poeira ou lama grudada", Color) = (0.915, 0.934, 0.957, 1)
        _Adesivo ("Desenho do adesivo (0 a 6)", Float) = 0
        _Acabamento ("0 brilhante, 1 metalica, 2 fosca, 3 perolada, 4 cromada", Float) = 0
        [NoScaleOffset] _NeveMapa ("Ruido da neve", 2D) = "grey" {}
        _Sujeira ("Neve grudada", Range(0, 1)) = 0.6
        _Farol ("Farol", Range(0, 8)) = 4
        _Freio ("Freio", Range(0, 8)) = 0.3
        _Cabine0 ("Cabine embaixo: frente, tras, meia largura, altura", Vector) = (1, -2, 0.76, 0.9)
        _Cabine1 ("Cabine em cima: frente, tras, meia largura, altura", Vector) = (0.2, -1.6, 0.57, 1.42)
        _Colunas ("Janela de tras, coluna do meio, segunda coluna, canto", Vector) = (0.36, -0.4, -99, 0.04)
        _Portas ("Porta: frente, coluna, fim da de tras, soleira", Vector) = (0.8, -0.4, -99, 0.34)
        _Tampas ("Capo: frente e tras; porta-malas; meia largura", Vector) = (2, 1, -99, 0.7)
        _Modo ("0 carro, 1 janelas abertas, 2 so o vidro, 3 interior, 4 interior sem teto", Float) = 0
        _Painel ("Giro e velocidade de 0 a 1, marcha, km/h", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Origem ("", Float) = 1
        [HideInInspector] _Destino ("", Float) = 0
        [HideInInspector] _Grava ("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Cor, _Cor2, _CorRoda, _CorFarol, _CorBarro;
            float4 _Cabine0, _Cabine1, _Colunas, _Portas, _Tampas, _Painel;
            half _Adesivo, _Acabamento, _Sujeira, _Farol, _Freio, _Modo;
        CBUFFER_END
        TEXTURE2D(_NeveMapa); SAMPLER(sampler_NeveMapa);

        // Adesivos desenhados por conta: servem em qualquer carroceria e não pedem textura. p em metros, no espaço do carro.
        half Faixa(float d, float meia) { return saturate((meia - abs(d)) / (fwidth(d) + 0.002) + 0.5); }
        half Lado(float d) { return saturate(d / (fwidth(d) + 0.002) + 0.5); }
        half Adesivo(float3 p, half cima)
        {
            half n = floor(_Adesivo + 0.5);
            float x = abs(p.x), raio = p.z * 0.8 + p.y * 1.3;
            if (n < 0.5) return 0.0;
            if (n < 1.5) return Faixa(x - 0.20, 0.10) * cima;                                         // duas faixas
            if (n < 2.5) return max(Faixa(raio - 0.62, 0.16), max(Faixa(raio - 0.28, 0.08), Faixa(raio - 0.08, 0.035))) * (1.0 - cima * 0.999); // raio lateral
            if (n < 3.5) return Lado(0.62 + 0.10 * p.z - p.y);                                        // saia e blusa
            if (n < 4.5) { float2 q = floor(float2(cima > 0.5 ? p.x : p.y, p.z) / 0.14); return frac((q.x + q.y) * 0.5) * 2.0 * Lado(-0.95 - p.z); } // quadriculado
            if (n < 5.5)
            {
                // Chamas: línguas de ponta fina que nascem na frente e correm para trás.
                float c1 = lerp(p.y * 11.0, x * 9.0 + 0.6, cima > 0.5) + 0.55 * sin(p.z * 4.2);
                float lingua = 1.0 - abs(sin(c1)), menor = 1.0 - abs(sin(c1 * 2.0 + 0.9));
                return Lado(p.z - 1.55 + 1.30 * lingua * lingua * (0.75 + 0.25 * sin(c1 * 0.63 + 1.0)) + 0.35 * menor * menor);
            }
            float2 c = floor(float2(p.z, p.y + p.x * 0.9) / 0.17);                                   // blocos
            return step(0.60, Aleatorio(c + 7.0));
        }

        // Distância até um retângulo de cantos redondos: positiva dentro.
        float Janela(float2 p, float2 de, float2 ate, float r)
        {
            float2 q = abs(p - (de + ate) * 0.5) - (ate - de) * 0.5 + r;
            return r - length(max(q, 0.0)) - min(max(q.x, q.y), 0.0);
        }

        // Cabine: x = vidro (positivo dentro), y = moldura preta em volta e entre as janelas.
        float2 Vidros(float3 p)
        {
            float t = saturate((p.y - _Cabine0.w) / (_Cabine1.w - _Cabine0.w)), x = abs(p.x);
            float frente = lerp(_Cabine0.x, _Cabine1.x, t * (0.72 + 0.28 * t)), tras = lerp(_Cabine0.y, _Cabine1.y, t * sqrt(t)), largura = lerp(_Cabine0.z, _Cabine1.z, pow(t, 1.25));
            float baixo = _Cabine0.w + 0.060, alto = _Cabine1.w - 0.055, r = _Colunas.w;
            float meio = (frente + tras) * 0.5;
            // Para-brisa e vidro de trás.
            float2 v;
            v.x = Janela(float2(x, p.y), float2(-1.0, baixo - (p.z > meio ? 0.03 : 0.0)), float2(largura * (p.z > meio ? 0.885 : 0.84), alto + 0.01), r);
            v.y = v.x + 0.022;
            if (x > largura * 0.90 && p.z < frente - 0.05 && p.z > tras + 0.05)
            {
                float zf = frente - 0.15, zt = tras + _Colunas.x, a = _Colunas.y;
                float lado = max(Janela(p.zy, float2(a + 0.030, baixo), float2(zf, alto), r), Janela(p.zy, float2(zt, baixo), float2(a - 0.030, alto), r));
                if (_Colunas.z > -50.0) lado = max(min(lado, abs(p.z - _Colunas.z) - 0.035), -1.0);
                v = float2(lado, Janela(p.zy, float2(zt - 0.02, baixo - 0.02), float2(zf + 0.02, alto + 0.02), r + 0.02));
            }
            return v;
        }

        // Modelo pronto (sem vãos de porta nas medidas): os vidros são peças próprias, e não janelas da cabine.
        half VidroDeVerdade(half tipo, float3 p) { return step(abs(tipo - 1.0), 0.5) * step(_Portas.w, 0.05) * step(_Cabine0.w - 0.03, p.y) * step(p.z, _Cabine0.x + 0.12); }

        // Vãos entre as chapas: 1 em cima da linha. Longe eles somem aos poucos em vez de cintilar.
        half Vao(float d)
        {
            float w = fwidth(d) + 0.0004;
            return saturate((0.0030 - abs(d)) / w + 0.5) * saturate(0.0075 / w);
        }
        half Vaos(float3 p, half3 n)
        {
            float x = abs(p.x), inclina = (p.y - _Cabine0.w) * 0.10;
            half lado = step(0.55, abs(n.x)), cima = step(0.60, n.y) * step(p.y, _Cabine0.w + 0.10), v = 0.0;
            // Portas.
            half altura = step(_Portas.w, p.y);
            float zf = p.z - _Portas.x - inclina, zc = p.z - _Portas.y, zt = p.z - _Portas.z;
            v = max(v, lado * altura * max(Vao(zf), Vao(zc)));
            if (_Portas.z > -50.0) v = max(v, lado * altura * Vao(zt - 0.25 * max(0.0, p.y - _Cabine0.w + 0.25)));
            float fim = max(_Portas.z, -50.0) > -50.0 ? zt : zc;
            v = max(v, lado * step(0.0, fim) * step(zf, 0.0) * Vao(p.y - _Portas.w));
            // Capô e tampa traseira.
            float meia = _Tampas.w - 0.10 * saturate((p.z - _Tampas.y) / (_Tampas.x - _Tampas.y));
            v = max(v, cima * step(_Tampas.y, p.z) * step(p.z, _Tampas.x) * Vao(x - meia));
            v = max(v, step(0.2, n.y) * step(x, meia) * Vao(p.z - _Tampas.x + 0.10 * x * x));
            v = max(v, cima * step(p.z, _Tampas.z) * Vao(x - _Tampas.w * 0.90));
            // Emenda dos para-choques.
            v = max(v, lado * step(_Tampas.x - 0.42, p.z) * step(p.y, _Cabine0.w - 0.20) * Vao(p.z - _Tampas.x + 0.30 - 0.35 * (p.y - 0.5)));
            // Tampa do tanque.
            v = max(v, step(0.1, _Portas.w) * step(0.55, n.x) * Vao(length(float2(p.z - _Cabine0.y - 0.32, p.y - _Cabine0.w + 0.14)) - 0.065));
            return v;
        }

        half _ChaoBrilho;   // 0 = chão escuro, 1 = neve
        // Reflexo com linha do horizonte nítida: o céu do cubo em cima, o chão do mapa embaixo e a mata no meio.
        // Reflection Probes que seguem o carro (CarProbe.cs). x = presença, y = passagem da foto A para a B.
        TEXTURECUBE(_SondaA); TEXTURECUBE(_SondaB); SAMPLER(sampler_SondaA);
        half4 _Sonda;
        half3 Sonda(float3 r, half aspero)
        {
            half mip = PerceptualRoughnessToMipmapLevel(aspero);
            half3 a = SAMPLE_TEXTURECUBE_LOD(_SondaA, sampler_SondaA, r, mip).rgb, b = SAMPLE_TEXTURECUBE_LOD(_SondaB, sampler_SondaA, r, mip).rgb;
            return min(lerp(a, b, _Sonda.y), 12.0);
        }
        half3 EntornoCeu(float3 r, half aspero, half ao)
        {
            half3 ceu = GlossyEnvironmentReflection(r, aspero, ao);
        #if defined(RALLY_LEVE)
            return ceu * lerp(0.35 + 0.4 * _ChaoBrilho, 1.0, saturate(r.y * 6.0 + 0.5));
        #else
            float a = atan2(r.x, r.z);
            half mata = 0.045 + 0.030 * sin(a * 9.0) * sin(a * 23.0 + 1.0) + 0.018 * sin(a * 61.0), f = 0.015 + aspero * 0.5;
            half3 chao = ceu * (0.16 + 0.55 * _ChaoBrilho) + half3(0.02, 0.018, 0.016);
            return lerp(lerp(chao, ceu * 0.10, smoothstep(-0.02 - f, 0.0 + f, r.y)), ceu, smoothstep(mata - f, mata + f, r.y));
        #endif
        }
        half3 Entorno(float3 r, half aspero, half ao)
        {
        #if defined(RALLY_LEVE)
            return EntornoCeu(r, aspero, ao);
        #else
            if (_Sonda.x <= 0.0) return EntornoCeu(r, aspero, ao);
            half3 real = Sonda(r, aspero) * ao;
            return _Sonda.x >= 1.0 ? real : lerp(EntornoCeu(r, aspero, ao), real, _Sonda.x);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            // Só o vidro (_Modo 2, CarInterior.cs) entra somando por cima do que está atrás; o resto do carro é opaco.
            Blend [_Origem] [_Destino]
            ZWrite [_Grava]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ RALLY_LEVE RALLY_EXTREMO

            // origem: posição de fábrica e 2 + estrago, só nos carros amassados (sem ela, w fica abaixo de 2).
            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 origem : TEXCOORD1; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; float3 positionOS : TEXCOORD3; half dano : TEXCOORD5; half3 normalOS : TEXCOORD4; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                // Amassadas, as peças finas coladas na lataria (grade, placa, farol) chegam um pouco para perto do olho: a chapa não atravessa.
                float solta = v.origem.w > 1.5 && v.uv.x < 0.5 ? 0.045 * saturate((v.origem.w - 2.0) * 5.0) : 0.0;
                o.positionCS = TransformWorldToHClip(o.positionWS + normalize(_WorldSpaceCameraPos - o.positionWS) * solta);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                o.positionOS = v.origem.w > 1.5 ? v.origem.xyz : v.positionOS.xyz;
                o.dano = saturate(v.origem.w - 2.0);
                o.normalOS = v.normalOS;
                return o;
            }

            // ------------------------------------------------------------ interior
            // Sol que entra pelas janelas: segue o raio até a casca da cabine e vê se ele sai por um vidro. Borda macia, sem serrilhado de sombra.
            half SolNaCabine(float3 p, float3 L)
            {
                float h = _Cabine1.w - _Cabine0.w, y = p.y - _Cabine0.w, t = 9.0;
                float3 lado = float3(sign(L.x), (_Cabine0.z - _Cabine1.z) / h, 0.0), frente = float3(0.0, (_Cabine0.x - _Cabine1.x) / h, 1.0), tras = float3(0.0, (_Cabine1.y - _Cabine0.y) / h, -1.0), q = float3(p.x, y, p.z);
                float a = dot(lado, L);  if (a > 0.001) t = min(t, max(0.0, (_Cabine0.z - dot(lado, q)) / a));
                a = dot(frente, L);      if (a > 0.001) t = min(t, max(0.0, (_Cabine0.x - dot(frente, q)) / a));
                a = dot(tras, L);        if (a > 0.001) t = min(t, max(0.0, (-_Cabine0.y - dot(tras, q)) / a));
                if (L.y > 0.001) t = min(t, max(0.0, (_Cabine1.w - p.y) / L.y));
                q = p + L * t;
                return smoothstep(-0.012, 0.02 + 0.02 * t, Vidros(q).x) * step(_Cabine0.w, q.y);
            }

            // Algarismo de sete traços dentro de um retângulo de 0 a 1.
            half Traco(float2 p, float2 a, float2 b, float w) { float2 d = b - a; return saturate((0.075 - length(p - a - d * saturate(dot(p - a, d) / dot(d, d)))) / w + 0.5); }
            half Algarismo(float2 p, float n, float w)
            {
                if (abs(p.x - 0.5) > 0.7 || abs(p.y - 0.5) > 0.7) return 0.0;
                p.x -= (p.y - 0.5) * 0.10;
                n = floor(n + 0.5);
                half um = step(abs(n - 1.0), 0.5), dois = step(abs(n - 2.0), 0.5), tres = step(abs(n - 3.0), 0.5), quatro = step(abs(n - 4.0), 0.5), cinco = step(abs(n - 5.0), 0.5), seis = step(abs(n - 6.0), 0.5), sete = step(abs(n - 7.0), 0.5), nove = step(abs(n - 9.0), 0.5), zero = step(abs(n), 0.5);
                half v = 0.0;
                v = max(v, Traco(p, float2(0.12, 0.95), float2(0.88, 0.95), w) * (1.0 - um - quatro));
                v = max(v, Traco(p, float2(0.90, 0.90), float2(0.90, 0.55), w) * (1.0 - cinco - seis));
                v = max(v, Traco(p, float2(0.90, 0.45), float2(0.90, 0.10), w) * (1.0 - dois));
                v = max(v, Traco(p, float2(0.12, 0.05), float2(0.88, 0.05), w) * (1.0 - um - quatro - sete));
                v = max(v, Traco(p, float2(0.10, 0.45), float2(0.10, 0.10), w) * (1.0 - um - tres - quatro - cinco - sete - nove));
                v = max(v, Traco(p, float2(0.10, 0.90), float2(0.10, 0.55), w) * (1.0 - um - dois - tres - sete));
                return max(v, Traco(p, float2(0.14, 0.50), float2(0.86, 0.50), w) * (1.0 - um - sete - zero));
            }

            // Mostrador redondo: riscos, faixa vermelha e ponteiro. c em raios, com o centro em zero; valor de 0 a 1.
            half3 Mostrador(float2 c, half valor, float riscos, half limite, half estilo, out half luz)
            {
                float r = length(c), ang = atan2(c.x, c.y) / 2.27, w = fwidth(c.y) + 0.004, t = ang * 0.5 + 0.5; // de -130 a +130 graus
                half vivo = step(abs(ang), 1.03);
                float g = t * riscos, m = g * 5.0;
                half grosso = saturate((0.045 - abs(frac(g + 0.5) - 0.5) / riscos * 4.54 * r) / w * 0.5 + 0.5) * step(0.72, r), fino = saturate((0.018 - abs(frac(m + 0.5) - 0.5) / (riscos * 5.0) * 4.54 * r) / w * 0.5 + 0.5) * step(0.82, r);
                half traco = max(grosso, fino * 0.7) * step(r, 0.93) * vivo, vermelho = step(limite, t) * vivo;
                half3 fundo = lerp(half3(0.80, 0.77, 0.68), half3(0.012, 0.013, 0.016), step(0.25, estilo)), tinta = lerp(half3(0.02, 0.02, 0.02), half3(0.95, 0.96, 1.0), step(0.25, estilo));
                half3 cor = lerp(fundo, lerp(tinta, half3(0.95, 0.05, 0.03), vermelho), traco);
                cor = lerp(cor, half3(0.85, 0.04, 0.02), vermelho * step(0.93, r) * step(r, 0.99));
                // Ponteiro com contrapeso e tampa no eixo.
                float a = (valor * 2.0 - 1.0) * 2.27, s = sin(a), k = cos(a), ao = c.x * s + c.y * k, lado = abs(c.x * k - c.y * s);
                half agulha = saturate((0.034 - 0.018 * saturate(ao) - lado) / w + 0.5) * step(-0.20, ao) * step(ao, 0.84), tampa = saturate((0.13 - r) / w + 0.5);
                cor = lerp(cor, lerp(half3(0.75, 0.05, 0.02), half3(1.0, 0.20, 0.06), step(0.25, estilo)), agulha);
                cor = lerp(cor, half3(0.03, 0.03, 0.034), tampa);
                half aro = saturate((1.0 - r) / w + 0.5);
                luz = aro * step(0.25, estilo) * max(traco * 0.8, agulha) * (1.0 - tampa);
                return lerp(half3(0.02, 0.02, 0.022), cor, aro);
            }

            half3 Quadro(float2 q, half estilo, out half luz)
            {
                half3 cor = half3(0.012, 0.012, 0.014);
                float km = floor(_Painel.w + 0.5), w;
                luz = 0.0;
                if (estilo > 0.75)
                {
                    // Tela digital: barra de giro em arco, marcha grande e velocidade.
                    float2 p = float2((q.x - 0.5) * 2.7, q.y);
                    w = fwidth(p.y) * 1.2 + 0.004;
                    float barra = (p.x + 1.18) / 2.36, alto = 0.78 + 0.10 * (1.0 - p.x * p.x);
                    half faixa = saturate((0.065 - abs(p.y - alto)) / w + 0.5) * step(0.0, barra) * step(barra, 1.0) * step(0.14, frac(barra * 24.0));
                    half3 tom = barra > 0.86 ? half3(1.0, 0.05, 0.03) : barra > 0.68 ? half3(1.0, 0.55, 0.05) : half3(0.15, 0.75, 1.0);
                    half aceso = faixa * lerp(0.10, 1.0, step(barra, _Painel.x));
                    half piscar = step(0.93, _Painel.x) * step(0.5, frac(_Time.y * 7.0));
                    cor = lerp(cor, tom, aceso);
                    half marcha = _Painel.z < -0.5 ? max(Traco(float2((p.x + 0.14) / 0.28, (p.y - 0.14) / 0.46), float2(0.1, 0.05), float2(0.1, 0.62), w * 3.0), Traco(float2((p.x + 0.14) / 0.28, (p.y - 0.14) / 0.46), float2(0.15, 0.62), float2(0.8, 0.58), w * 3.0)) : Algarismo(float2((p.x + 0.14) / 0.28, (p.y - 0.14) / 0.46), _Painel.z, w * 3.0);
                    half3 branco = half3(0.95, 0.97, 1.0);
                    cor = lerp(cor, piscar > 0.5 ? half3(1.0, 0.1, 0.05) : half3(1.0, 0.72, 0.15), marcha);
                    half numero = 0.0;
                    float2 v = float2((p.x - 0.52) / 0.15, (p.y - 0.20) / 0.27);
                    if (km > 99.5) numero = Algarismo(v, floor(km / 100.0), w * 5.0);
                    if (km > 9.5) numero = max(numero, Algarismo(v - float2(1.42, 0.0), fmod(floor(km / 10.0), 10.0), w * 5.0));
                    numero = max(numero, Algarismo(v - float2(2.84, 0.0), fmod(km, 10.0), w * 5.0));
                    cor = lerp(cor, branco, numero);
                    // Barrinhas de temperatura e combustível à esquerda.
                    float2 b = float2(p.x + 1.10, p.y);
                    half nivel = (step(abs(b.y - 0.44), 0.035) * lerp(0.15, 1.0, step(b.x, 0.38)) + step(abs(b.y - 0.27), 0.035) * lerp(0.15, 1.0, step(b.x, 0.50))) * step(0.0, b.x) * step(b.x, 0.62) * step(0.2, frac(b.x * 16.0));
                    cor = lerp(cor, half3(0.25, 0.85, 0.45), nivel);
                    luz = max(max(aceso, marcha), max(numero, nivel));
                    return cor;
                }
                float2 p = float2(q.x * 2.627, q.y) - float2(0.0, 0.5);
                half a, b;
                half3 giro = Mostrador((p - float2(0.60, 0.0)) / 0.47, _Painel.x, 8.0, 0.82, estilo, a), veloz = Mostrador((p - float2(2.027, 0.0)) / 0.47, _Painel.y, 8.0, 2.0, estilo, b);
                cor = p.x < 1.3135 ? giro : veloz;
                luz = p.x < 1.3135 ? a : b;
                // Entre os dois: marcha em cima e velocidade embaixo.
                w = fwidth(p.y) * 1.2 + 0.004;
                float2 c = float2(p.x - 1.3135, p.y);
                if (abs(c.x) < 0.22)
                {
                    half meio = Algarismo(float2(c.x / 0.15 + 0.5, (c.y - 0.06) / 0.25), max(_Painel.z, 0.0), w * 5.0), n = 0.0;
                    float2 v = float2(c.x / 0.085 + 2.2, (c.y + 0.24) / 0.15);
                    if (km > 99.5) n = Algarismo(v, floor(km / 100.0), w * 8.0);
                    if (km > 9.5) n = max(n, Algarismo(v - float2(1.45, 0.0), fmod(floor(km / 10.0), 10.0), w * 8.0));
                    n = max(n, Algarismo(v - float2(2.90, 0.0), fmod(km, 10.0), w * 8.0));
                    half tudo = max(meio, n) * step(length((p - float2(0.60, 0.0)) / 0.47), 99.0);
                    cor = lerp(cor, lerp(half3(0.95, 0.97, 1.0), half3(1.0, 0.62, 0.12), step(c.y, 0.0)), tudo);
                    luz = max(luz, tudo);
                }
                return cor;
            }

            // Tela do painel: mapa com a rota (moderna) ou visor do rádio (clássico).
            half3 Tela(float2 q, half tipo)
            {
                if (tipo < 0.5) return half3(0.9, 0.55, 0.12) * (0.25 + 0.75 * step(0.35, frac(q.x * 9.0)) * step(abs(q.y - 0.5), 0.25) * step(Aleatorio(floor(float2(q.x * 9.0, 3.0))), 0.8));
                float2 p = float2(q.x * 2.2, q.y);
                float w = fwidth(p.y) + 0.005, lado = 0.55;
                half3 cor = half3(0.020, 0.030, 0.055);
                // Ruas andando com a velocidade e a rota em destaque.
                float2 g = (p - float2(1.4, 0.0)) * 3.2 + float2(0.0, 0.0);
                half rua = max(saturate((0.045 - abs(frac(g.x + 0.35 * g.y) - 0.5)) / (w * 3.2) + 0.5), saturate((0.045 - abs(frac(g.y - 0.15 * g.x) - 0.5)) / (w * 3.2) + 0.5));
                cor = lerp(cor, half3(0.09, 0.12, 0.18), rua);
                float rota = abs(p.x - 1.4 - 0.16 * sin(p.y * 5.0 - 0.9) * saturate(p.y * 2.0 - 0.5));
                cor = lerp(cor, half3(0.10, 0.45, 1.0), saturate((0.028 - rota) / w + 0.5));
                float2 s = p - float2(1.4, 0.22);
                cor = lerp(cor, half3(1.0, 1.0, 1.0), saturate((0.060 - abs(s.x) * 1.6 - abs(s.y)) / w + 0.5));
                // Coluna de ícones à esquerda.
                float2 i = float2(p.x - 0.28, frac(q.y * 3.0) - 0.5);
                half bloco = saturate((0.17 - max(abs(i.x), abs(i.y) * 0.52)) / w + 0.5);
                half3 tom = q.y > 0.667 ? half3(0.85, 0.12, 0.08) : q.y > 0.333 ? half3(0.95, 0.60, 0.08) : half3(0.12, 0.62, 0.30);
                cor = lerp(lerp(cor, half3(0.030, 0.036, 0.050), step(p.x, lado)), tom * 0.7, bloco * step(p.x, lado));
                float2 m = min(q * float2(2.2, 1.0), (1.0 - q) * float2(2.2, 1.0));
                return cor * saturate((min(m.x, m.y) - 0.025) / w);
            }

            half4 Dentro(Saida i, half3 V, half3 N, half tipo)
            {
                float3 p = i.positionOS;
                half aberto = step(3.5, _Modo), luzes = 0.0;
                if (abs(tipo - 9.0) < 0.5 && aberto < 0.5) clip(-Vidros(p).x);
                half3 albedo = CorVertice(i.cor.rgb) * lerp(half3(1, 1, 1), _Cor.rgb * 1.15, saturate(i.uv.x)), emite = half3(0, 0, 0);
                half liso = 0.12, metal = 0.0, tecido = 0.0;
                if (tipo < 0.5) liso = 0.55;
                else if (tipo < 1.5) liso = 0.92;
                else if (tipo < 2.5) liso = 0.38;
                else if (tipo < 3.5) { liso = 0.72; metal = 0.85; }
                else if (tipo < 6.5) tecido = 1.0;
                else if (tipo < 9.5)
                {
                    // Borracha preta em volta dos vidros.
                    tecido = 0.6;
                    albedo = lerp(albedo, half3(0.02, 0.02, 0.022), smoothstep(-0.026, -0.020, Vidros(p).x));
                }
                else if (tipo < 10.5) { albedo = Quadro(i.cor.rg, i.cor.b, luzes); emite = albedo * luzes * 0.85; liso = 0.85; }
                else if (tipo < 11.5) { albedo = half3(0.02, 0.02, 0.022); liso = 0.95; }
                else if (tipo < 12.5) { albedo = half3(0.01, 0.01, 0.012); emite = Tela(i.cor.rg, i.cor.b) * 0.75; liso = 0.85; }
                else
                {
                    // Couro e plástico macio: grão fino que só aparece de perto.
                    liso = 0.34;
                    float2 g = (abs(i.normalOS.y) > 0.6 ? p.xz : abs(i.normalOS.x) > 0.6 ? p.zy : p.xy) * 260.0;
                    half perto = saturate(1.4 - max(fwidth(g.x), fwidth(g.y)) * 1.2);
                    albedo *= 1.0 + (Aleatorio(floor(g)) - 0.5) * 0.16 * perto;
                }
                if (tecido > 0.0)
                {
                    float2 g = (abs(i.normalOS.y) > 0.6 ? p.xz : abs(i.normalOS.x) > 0.6 ? p.zy : p.xy) * 420.0;
                    half perto = saturate(1.4 - max(fwidth(g.x), fwidth(g.y)) * 2.2);
                    albedo *= 1.0 + tecido * (sin(g.x * 3.1416) * sin(g.y * 3.1416)) * 0.10 * perto;
                }

                // A claridade entra pelas janelas: mais em cima, pouca no piso.
                float3 L = _MainLightPosition.xyz;
                half alto = saturate((p.y - 0.30) / max(0.2, _Cabine0.w - 0.30)), ao = i.cor.a * lerp(lerp(0.34, 1.0, alto * alto), 1.0, aberto);
                half pronta = SombraPronta(i.positionWS.xz), sol = pronta;
                if (aberto < 0.5) sol *= SolNaCabine(p, normalize(TransformWorldToObjectDir(L)));
                half3 ceu = SampleSH(N), claro = _MainLightColor.rgb * sol;
                // Um pouco do sol que bate no piso e nos bancos volta e clareia o teto.
                half3 cor = albedo * (1.0 - metal) * (ceu * ao + claro * saturate(dot(N, L)) + _MainLightColor.rgb * pronta * ao * (0.09 + 0.09 * saturate(-N.y)));
                half3 H = normalize(V + L);
                half aspero = 1.0 - liso, ndh = saturate(dot(N, H)), forca = exp2(liso * 10.0 + 1.0), ndv = saturate(dot(N, V));
                half3 f0 = lerp(half3(0.04, 0.04, 0.04), albedo, metal), fresnel = f0 + (max(1.0 - aspero, f0) - f0) * pow(1.0 - ndv, 5.0);
                cor += f0 * claro * pow(ndh, forca) * (forca + 8.0) * 0.04 * saturate(dot(N, L) * 4.0);
                // O reflexo de dentro é o céu visto pelo vidro, apagado onde a cabine tapa.
                float3 R = reflect(-V, N);
                if (abs(tipo - 11.0) < 0.5) cor = Entorno(R, 0.02, 1.0) * 0.80;
                else cor += Entorno(R, aspero, 1.0) * fresnel * ao * lerp(0.45, 1.0, aberto) * saturate(liso * 1.4);
            #if defined(_ADDITIONAL_LIGHTS)
                uint luzesPerto = GetAdditionalLightsCount();
                for (uint k = 0u; k < luzesPerto; k++) { Light l = GetAdditionalLight(k, i.positionWS); cor += albedo * l.color * (l.distanceAttenuation * (0.2 + 0.4 * saturate(dot(N, l.direction))) * ao); }
            #endif
                if (_Noite.x > 0.0) cor += albedo * LuzPronta(i.positionWS.xz) * (ao * 0.5 * _Noite.x);
                return half4(cor + emite, 1.0);
            }

            half4 frag(Saida i) : SV_Target
            {
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                half3 N = normalize(i.normalWS);
                half tipo = floor(i.uv.y + 0.5);
                if (_Modo > 2.5) return Dentro(i, V, N, tipo);
                half pintura = step(tipo, 0.5), vidro = step(abs(tipo - 1.0), 0.5), metal = step(abs(tipo - 3.0), 0.5), farol = step(abs(tipo - 4.0), 0.5), freio = step(abs(tipo - 5.0), 0.5), grade = step(abs(tipo - 7.0), 0.5);
                float3 p = i.positionOS;
                half3 tinta = lerp(_Cor.rgb, _Cor2.rgb, Adesivo(p, smoothstep(0.45, 0.62, abs(i.normalOS.y)))) * 1.15;
                // UV.x: 0 = cor própria da peça, 1 = pintura, 2 = cor da roda.
                half3 albedo = CorVertice(i.cor.rgb) * (i.uv.x > 1.5 ? _CorRoda.rgb : lerp(half3(1, 1, 1), tinta, i.uv.x));
                half3 luz = half3(0, 0, 0);
                half vao = 0.0, transparente = 0.0;

                if (abs(tipo - 8.0) < 0.5)
                {
                    // Cabine: chapa pintada com janelas recortadas.
                    float2 v = Vidros(p);
                    vidro = saturate(v.x / (fwidth(v.x) + 0.0005) + 0.5);
                    half moldura = saturate(v.y / (fwidth(v.y) + 0.0005) + 0.5) * (1.0 - vidro);
                    pintura = 1.0 - max(vidro, moldura);
                    albedo = lerp(albedo, half3(0.012, 0.012, 0.013), moldura);
                    // Colunas da frente em preto brilhante: o teto parece flutuar.
                    half coluna = Lado(p.z - _Colunas.y) * Lado(_Cabine1.w - 0.040 - p.y) * step(_Colunas.w, 0.05) * step(0.0, _Portas.w - 0.1);
                    albedo = lerp(albedo, half3(0.010, 0.010, 0.012), coluna * pintura);
                    transparente = vidro;
                }
                else if (_Modo > 0.5 && vidro > 0.5) transparente = VidroDeVerdade(tipo, p);
                else if (farol + freio + grade > 0.5)
                {
                    float2 q = i.cor.rg;
                    if (grade > 0.5)
                    {
                        // Colmeia: distância até a parede do hexágono mais próximo.
                        float2 g = p.xy * float2(38.0, 38.0), a = float2(1.0, 1.732), h = a * 0.5;
                        float2 c1 = frac(g / a) * a - h, c2 = frac((g - h) / a) * a - h, c = dot(c1, c1) < dot(c2, c2) ? c1 : c2;
                        c = abs(c);
                        float borda = 0.5 - max(dot(c, h), c.x), w = fwidth(g.x) + 0.02;
                        half fio = lerp(0.35, 1.0 - saturate((borda - 0.07) / w + 0.5), saturate(1.2 - w * 1.2));
                        float2 m = min(q, 1.0 - q);
                        half aro = 1.0 - saturate((min(m.x * 6.0, m.y) - 0.07) / 0.04);
                        albedo = lerp(half3(0.004, 0.004, 0.005), half3(0.05, 0.05, 0.055), max(fio, aro));
                        metal = aro * 0.6;
                    }
                    else if (farol > 0.5 && i.uv.x > 0.5)
                    {
                        // Lente redonda: refletor facetado e lâmpada no centro.
                        float2 c = q * 2.0 - 1.0;
                        float r = length(c);
                        half faceta = 0.5 + 0.5 * sin(atan2(c.y, c.x) * 14.0);
                        albedo = lerp(half3(0.32, 0.33, 0.35) * (0.6 + 0.5 * faceta * step(r, 0.88)), half3(0.10, 0.10, 0.11), step(0.90, r));
                        luz = _CorFarol.rgb * _Farol * (1.5 * exp(-r * r * 14.0) + 0.22 * (1.0 - r));
                        metal = 0.7;
                    }
                    else if (farol > 0.5)
                    {
                        // Farol moderno: dois projetores sobre fundo escuro e uma linha de LED embaixo.
                        float2 c = float2(q.x * 3.6, q.y);
                        float r1 = length(c - float2(2.05, 0.54)), r2 = length(c - float2(1.20, 0.60)) * 1.18, r = min(r1, r2), w = fwidth(q.y) + 0.01;
                        half anel = saturate((0.035 - abs(r - 0.31)) / w + 0.5), lente = saturate((0.29 - r) / w + 0.5);
                        half led = saturate((0.050 - abs(q.y - 0.11)) / w + 0.5) * saturate((q.x - 0.06) * 14.0) * saturate((0.97 - q.x) * 20.0);
                        albedo = lerp(half3(0.03, 0.03, 0.034) + 0.03 * step(0.5, frac(q.y * 9.0)), half3(0.45, 0.46, 0.48), anel);
                        luz = _CorFarol.rgb * _Farol * (lente * (0.10 + 1.7 * exp(-r * r * 22.0)) + led * 0.95);
                        metal = 0.5 * anel;
                    }
                    else
                    {
                        // Lanterna: contorno de LED aceso e miolo que acende forte ao frear; a ponta de dentro é a luz de ré.
                        float2 m = min(q, 1.0 - q);
                        float e = min(m.x * 3.2, m.y), w = fwidth(e) + 0.01;
                        half linha = saturate((0.055 - abs(e - 0.17)) / w + 0.5), miolo = saturate((e - 0.30) / w + 0.5);
                        half re = miolo * step(q.x, 0.24), barra = 0.55 + 0.45 * step(0.28, frac(q.x * 16.0));
                        albedo = lerp(half3(0.16, 0.006, 0.006), half3(0.45, 0.45, 0.46), re);
                        luz = half3(1.0, 0.035, 0.02) * (linha * (0.55 + _Freio * 0.55) + miolo * (1.0 - re) * barra * _Freio * 0.55);
                    }
                    transparente = farol + freio;
                    luz *= 1.0 - smoothstep(0.35, 0.55, i.dano); // lâmpada quebrada
                }
                else if (tipo > 10.5) { albedo = half3(0.55, 0.56, 0.58); metal = 1.1; } // espelho de fora
                else if (pintura * i.uv.x > 0.5) vao = Vaos(p, i.normalOS);
                // Janelas abertas: no carro de perto o vidro é outro desenho, transparente, e o interior aparece atrás dele.
                half janela = _Modo > 0.5 && tipo > 0.5 ? vidro * step(0.5, transparente) : 0.0;
                if (_Modo > 0.5) clip(_Modo > 1.5 ? janela - 0.5 : 0.5 - janela);
                // Saia preta fosca embaixo da carroceria.
                half saia = pintura * step(0.5, i.uv.x) * step(tipo, 0.5) * step(i.uv.x, 1.5) * step(0.1, _Portas.w) * Lado(_Portas.w - 0.004 - p.y);
                albedo = lerp(albedo, half3(0.012, 0.012, 0.014), saia);
                albedo *= 1.0 - 0.93 * vao;

                // Rugosidade por material: borracha e tecido foscos, pintura e vidro polidos.
                half fosca = step(abs(_Acabamento - 2.0), 0.5), metalica = step(abs(_Acabamento - 1.0), 0.5), perola = step(abs(_Acabamento - 3.0), 0.5), cromo = step(3.5, _Acabamento) * i.uv.x * pintura * (1.0 - saia);
                half liso = 0.18 + pintura * (0.14 + 0.28 * saturate(metalica + perola) - 0.02 * fosca) * (1.0 - saia) + vidro * 0.42 + metal * (tipo > 10.5 ? 0.72 : 0.50) + (farol + freio) * 0.45;

                // Neve grudada: mais embaixo e atrás das rodas, com borda irregular.
                half ruido = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, p.zy * 0.9 + p.x * 0.3).b;
                half baixo = saturate(1.05 - p.y * 1.45) + saturate(-p.z - 1.55) * 0.9;
                half suja = smoothstep(0.42, 0.62, baixo * 0.62 + (ruido - 0.5) * 0.75) * _Sujeira * (1.0 - max(max(farol, freio), vidro));
                albedo = lerp(albedo, _CorBarro.rgb, suja * 0.85);
                liso = lerp(liso, 0.2, suja);
                half gasta = 0.0, trinca = 0.0;
                if (i.dano > 0.02)
                {
                    // Batido: tinta arranhada até o metal nas dobras e vidro trincado em estilhaços.
                    half aspero = Aleatorio(floor(p.zy * 90.0 + p.x * 31.0)), risca = Aleatorio(floor(float2(p.y * 160.0 + p.z * 12.0, p.x * 9.0 + p.z * 5.0)));
                    half fino = saturate(1.6 - fwidth(p.y) * 130.0);
                    aspero = lerp(0.5, aspero, fino); risca = lerp(0.5, risca, fino);
                    gasta = smoothstep(0.35, 0.75, i.dano * 0.85 + (risca - 0.5) * 0.55 + (aspero - 0.5) * 0.25) * pintura;
                    albedo = lerp(albedo, lerp(half3(0.05, 0.05, 0.055), half3(0.30, 0.30, 0.31), aspero), gasta * 0.8);
                    albedo *= 1.0 - 0.35 * i.dano * pintura;
                    liso = lerp(liso, 0.25, gasta);
                    if (vidro > 0.5)
                    {
                        float2 g = float2(p.z + p.x, p.y) * 9.0, c = floor(g);
                        float d1 = 9.0, d2 = 9.0;
                        for (int a = -1; a <= 1; a++)
                            for (int b = -1; b <= 1; b++)
                            {
                                float2 q = c + float2(a, b), s = q + float2(Aleatorio(q + 1.7), Aleatorio(q + 9.1)) - g;
                                float d = dot(s, s);
                                if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                            }
                        trinca = (1.0 - smoothstep(0.02, 0.07, sqrt(d2) - sqrt(d1))) * smoothstep(0.10, 0.45, i.dano);
                    }
                }
            #if defined(RALLY_EXTREMO)
                // ---- camadas do modo Extremo. Nv é a normal do verniz; N continua sendo a da tinta embaixo dele.
                half3 Nv = N;
                half lataria = pintura * i.uv.x * (1.0 - saia) * (1.0 - vao);
                float pertoC = distance(_WorldSpaceCameraPos, i.positionWS);
                half nitido = saturate(1.6 - pertoC / 9.0);
                float2 face = abs(i.normalOS.y) > 0.6 ? p.xz : abs(i.normalOS.z) > 0.7 ? p.xy : p.zy;
                half3 eixoU = TransformObjectToWorldDir(abs(i.normalOS.y) > 0.6 ? float3(1, 0, 0) : abs(i.normalOS.z) > 0.7 ? float3(1, 0, 0) : float3(0, 0, 1)), eixoV = TransformObjectToWorldDir(abs(i.normalOS.y) > 0.6 ? float3(0, 0, 1) : float3(0, 1, 0));
                if (nitido > 0.01)
                {
                    // Casca de laranja: o verniz nunca é um espelho perfeito.
                    half2 onda = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, face * 9.0).xy - 0.5;
                    Nv += (eixoU * onda.x + eixoV * onda.y) * (0.018 * lataria * nitido);
                    // Barro com espessura: torrões e respingos que pegam luz de lado.
                    half4 lama = SAMPLE_TEXTURE2D(_NeveMapa, sampler_NeveMapa, face * 5.5 + 0.37);
                    N += (eixoU * (lama.x - 0.5) + eixoV * (lama.y - 0.5)) * (1.5 * suja * nitido);
                    albedo *= 1.0 - 0.45 * suja * nitido * saturate(0.9 - lama.b * 1.2);
                    half pingo = smoothstep(0.74, 0.80, lama.b + baixo * 0.10) * _Sujeira * lataria * (1.0 - suja) * nitido;
                    albedo = lerp(albedo, _CorBarro.rgb * 0.8, pingo);
                    suja = max(suja, pingo);
                    liso = lerp(liso, 0.45, suja * _Chuva); // barro molhado brilha
                    N = normalize(N);
                }
                // Gotas de chuva: paradas em cima, escorrendo nas laterais e nos vidros. Cada uma é uma lente redonda.
                half gotaAlbedo = 0.0;
                if (_Chuva > 0.05 && nitido > 0.02 && (lataria + vidro) > 0.1)
                {
                    for (int g = 0; g < 2; g++)
                    {
                        float escala = g == 0 ? 62.0 : 115.0;
                        float2 q = face * escala;
                        float coluna = floor(q.x);
                        bool deitada = abs(i.normalOS.y) > 0.6;
                        if (!deitada) q.y += _Time.y * (0.6 + 2.2 * frac(Aleatorio(float2(coluna, 7.0 + g)) * 13.0)) * step(0.62, Aleatorio(float2(coluna, 3.0 + g)));
                        float2 c = floor(q);
                        float sorte = Aleatorio(c + 19.0 * g), raio = (0.14 + 0.26 * frac(sorte * 17.0)) * step(1.0 - 0.72 * _Chuva, frac(sorte * 5.3));
                        float2 o = q - c - 0.5 - (float2(frac(sorte * 31.0), frac(sorte * 73.0)) - 0.5) * (1.0 - 2.0 * raio);
                        float rr = length(o * (deitada ? float2(1, 1) : float2(1.25, 0.85)));
                        half dentroG = raio > 0.01 ? saturate((raio - rr) * 9.0) * saturate(1.5 - max(fwidth(q.x), fwidth(q.y)) * 1.4) : 0.0;
                        Nv += (eixoU * o.x + eixoV * o.y) / max(raio, 0.05) * (0.85 * dentroG);
                        gotaAlbedo = max(gotaAlbedo, dentroG * smoothstep(0.4, 1.0, rr / max(raio, 0.01)));
                    }
                    albedo *= 1.0 - 0.35 * gotaAlbedo * lataria;
                }
                Nv = normalize(Nv);
            #else
                #define Nv N
            #endif
                half verniz = (max(pintura * (1.0 - fosca) * i.uv.x, 0.0) * (1.0 - suja) + max(vidro, transparente)) * (1.0 - vao) * (1.0 - saia);
                verniz = saturate(verniz) * (1.0 - 0.85 * gasta);

                half ndv = saturate(dot(N, V)), casca = pintura * i.uv.x * (1.0 - saia) * (1.0 - suja), escurece = i.cor.a * (tipo > 3.5 && tipo < 5.5 ? 1.0 : 0.55 + 0.45 * saturate(p.y * 1.6 + i.normalOS.y * 0.4));
                float3 R = reflect(-V, Nv);
                // Tinta com profundidade: cheia de frente e mais escura e saturada de lado.
                albedo *= lerp(1.0, lerp(0.62, 1.10, ndv), casca);
                // Perolada: a cor vira conforme o ângulo.
                half3 virada = albedo * 0.45 + albedo.gbr * 0.30 + half3(0.10, 0.05, 0.16) * (0.20 + dot(albedo, half3(0.3, 0.6, 0.1)));
                albedo = lerp(albedo, virada, perola * casca * smoothstep(0.85, 0.25, ndv) * 0.6);
                albedo = lerp(albedo, albedo * 0.55 + 0.42, cromo);
            #if !defined(RALLY_LEVE)
                // Pintura metálica: grãos que piscam conforme o ângulo, só de perto.
                float longe = length(_WorldSpaceCameraPos - i.positionWS);
                float2 gq = (abs(i.normalOS.y) > 0.6 ? p.xz : p.zy) * 620.0;
                half grao = Aleatorio(floor(gq)), lamina = pintura * i.uv.x * saturate(metalica + perola * 0.7), perto = saturate(1.5 - max(fwidth(gq.x), fwidth(gq.y)) * 0.55);
                albedo *= 1.0 + lamina * ((grao - 0.5) * 0.30 * perto + 0.30 * ndv);

                if (vidro > 0.01 && _Modo < 0.5)
                {
                    // Vidro com fundo: o olhar atravessa a cabine e vê os bancos contra a luz do outro lado.
                    float3 o = TransformWorldToObject(_WorldSpaceCameraPos), d = normalize(p - o);
                    float saida = p.y + d.y * 1.25;
                    half claro = smoothstep(_Cabine0.w + 0.02, _Cabine0.w + 0.12, saida) * smoothstep(_Cabine1.w + 0.02, _Cabine1.w - 0.10, saida);
                    half3 dentro = lerp(half3(0.006, 0.007, 0.008), GlossyEnvironmentReflection(TransformObjectToWorldDir(d), 0.35, 1.0) * half3(0.20, 0.23, 0.23), claro);
                    float zb = _Colunas.y + 0.06, k = abs(d.z) > 0.15 ? (zb - p.z) / d.z : -1.0;
                    if (k > 0.0)
                    {
                        float2 b = p.xy + d.xy * k;
                        b.x = abs(b.x) - 0.35;
                        float banco = max(Janela(b, float2(-0.21, 0.2), float2(0.21, _Cabine0.w + 0.13), 0.08), Janela(b, float2(-0.11, 0.2), float2(0.11, _Cabine0.w + 0.31), 0.06));
                        dentro *= 1.0 - 0.9 * saturate(banco / 0.012 + 0.5);
                    }
                    luz += dentro * vidro * (1.0 - 0.6 * (1.0 - ndv));
                }
            #endif
                albedo = lerp(albedo, half3(0.006, 0.008, 0.010), vidro);
                albedo = lerp(albedo, half3(0.55, 0.60, 0.62), trinca * vidro);

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                SurfaceData sup = MontarSuperficie(albedo, saturate(metal * 0.85 + casca * (metalica * 0.45 + perola * 0.30) + cromo) * (1.0 - suja), lerp(liso, 0.93, cromo * (1.0 - suja)), escurece);
                Light sol;
                half3 cor = Iluminar(dados, sup, SombraPronta(i.positionWS.xz + _NevoaSolDir.xz * 1.5), sol) + luz * (0.35 + 0.65 * ndv);

            #if !defined(RALLY_LEVE)
                // Cromado, metal e pintura metálica também refletem o cenário: troca o céu da conta padrão pelo da sonda.
                if (_Sonda.x > 0.0 && sup.metallic > 0.05)
                {
                    half fosco = 1.0 - sup.smoothness;
                    cor += (Sonda(R, fosco) - GlossyEnvironmentReflection(R, fosco, 1.0)) * albedo * (sup.metallic * escurece * _Sonda.x / (1.0 + fosco * fosco * fosco * fosco));
                }
            #endif
                // Verniz: segunda camada de reflexo, nítida, só na pintura, no vidro e nas lentes; e o brilho do sol nela.
                half fresnel = 0.042 + 0.012 * casca + 0.94 * pow(1.0 - ndv, 5.0);
                half3 H = normalize(V + sol.direction);
                half brilho = pow(saturate(dot(Nv, H)), 1800.0) * 16.0 + pow(saturate(dot(Nv, H)), 220.0) * 0.9 + pow(saturate(dot(Nv, H)), 28.0) * 0.05;
                half3 entorno = Entorno(R, 0.03, escurece);
            #if defined(RALLY_EXTREMO)
                // O que está na tela reflete direto dela, nítido: a pista, o público, o carro do lado. O resto vem da sonda.
                if (verniz + cromo + metal > 0.05 && fresnel > 0.03)
                {
                    half4 visto = Tela(i.positionWS + N * 0.03, R, 0.0);
                    entorno = lerp(entorno, visto.rgb, visto.a * 0.9);
                }
            #endif
            #if !defined(RALLY_LEVE)
                // Lâminas de alumínio dentro da tinta: cada uma virada para um lado, acendem em volta do brilho do sol.
                half3 giro = normalize(N + (half3(grao, frac(grao * 57.0), frac(grao * 131.0)) - 0.5) * 0.55);
                cor += sol.color * sol.shadowAttenuation * lamina * perto * casca * pow(saturate(dot(giro, H)), 90.0) * albedo * 1.6;
            #endif
                cor = cor * (1.0 - fresnel * verniz * 0.8) + (entorno * fresnel * 1.25 + sol.color * sol.shadowAttenuation * brilho * (0.3 + 0.7 * saturate(dot(N, sol.direction) * 4.0)) * 0.35) * verniz;
                if (_Modo > 1.5 && _Modo < 2.5)
                {
                    // Vidro de verdade: fumê leve, mais escuro atrás das colunas do meio; o reflexo cobre o que está dentro conforme o ângulo.
                    half fume = (p.z < _Colunas.y ? 0.46 : 0.20) + 0.10 * (1.0 - ndv), cobre = saturate(max(fume + fresnel * 0.9, trinca * 0.75));
                    half3 reflexo = Entorno(R, 0.02, 1.0) * fresnel * 1.15 + sol.color * sol.shadowAttenuation * brilho * 0.35;
                    cor = reflexo + half3(0.004, 0.007, 0.007) * fume + half3(0.50, 0.55, 0.57) * (SampleSH(N) + sol.color * sol.shadowAttenuation * 0.25) * trinca * 0.75;
                    return half4(AplicarNevoa(cor, i.positionWS), cobre);
                }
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
            #pragma vertex VertFundo
            #pragma fragment FragFundo
            // Igual ao passo comum (RallyPassos.hlsl), mas com as janelas abertas quando o interior aparece.
            struct EntradaFundo { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 origem : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct SaidaFundo { float4 positionCS : SV_POSITION; float4 lugar : TEXCOORD0; };
            SaidaFundo VertFundo(EntradaFundo v)
            {
                SaidaFundo o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.lugar = float4(v.origem.w > 1.5 ? v.origem.xyz : v.positionOS.xyz, v.uv.y);
                return o;
            }
            half4 FragFundo(SaidaFundo i) : SV_Target
            {
                half tipo = floor(i.lugar.w + 0.5);
                if (_Modo > 0.5 && _Modo < 3.5)
                {
                    if (abs(tipo - 8.0) < 0.5 || abs(tipo - 9.0) < 0.5) clip(-Vidros(i.lugar.xyz).x);
                    else clip(0.5 - VidroDeVerdade(tipo, i.lugar.xyz));
                }
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
