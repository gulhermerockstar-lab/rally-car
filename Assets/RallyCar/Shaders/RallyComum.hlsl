#ifndef RALLY_COMUM
#define RALLY_COMUM
// Funções usadas por todos os shaders do jogo (URP, compatíveis com WebGL 2).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Neblina própria: mais quente na direção do sol. Definida por Atmosphere.cs, sem gerar variantes extras.
half4 _NevoaCor;       // rgb = cor longe do sol, a = densidade
half4 _NevoaSolCor;    // rgb = cor na direção do sol
float4 _NevoaSolDir;   // xyz = direção para o sol

half4 _CeuTinta;       // rgb = cor que multiplica o céu, a = estrelas (hora do dia, Atmosphere.cs)
TEXTURE2D(_Quebrados);   // um ponto por peça do cenário que pode quebrar: branco = quebrada
// Peça quebrada some: todos os pontos dela vão para o mesmo lugar e nenhum triângulo sobra.
float3 Inteira(float3 p, float peca)
{
    if (peca < 0.5) return p;
    int n = (int)(peca + 0.5);
    return LOAD_TEXTURE2D_LOD(_Quebrados, int2(n & 255, n >> 8), 0).r > 0.5 ? float3(0, 0, 0) : p;
}
float4 _Noite;         // x = 0 de dia e 1 à noite, y = altura do chão da cidade

half3 AplicarNevoa(half3 cor, float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float d = length(v);
    half f = 1.0 - exp2(-pow(abs(d * _NevoaCor.a), 1.5));
    half s = saturate(dot(v / max(d, 0.001), _NevoaSolDir.xyz));
    return lerp(cor, lerp(_NevoaCor.rgb, _NevoaSolCor.rgb, s * s * s), f);
}

// Cores de vértice são gravadas em sRGB.
half3 CorVertice(half3 c) { return SRGBToLinear(c); }

float Aleatorio(float2 p)
{
    p = frac(p * float2(0.1031, 0.1030));
    p += dot(p, p.yx + 33.33);
    return frac((p.x + p.y) * p.x);
}

half3 NormalDoMapa(half2 xy) { return half3(xy, sqrt(saturate(1.0 - dot(xy, xy)))); }

// Sombra do cenário fixo, calculada uma vez no carregamento (World.cs). Vale onde a sombra em tempo real não chega.
TEXTURE2D(_SombraMapa);
float4 _SombraArea;    // xy = canto do mapa, zw = 1 / tamanho
half _SombraMista;     // 0 = em tempo real só os carros fazem sombra; 1 = as árvores próximas também

half SombraPronta(float2 xz)
{
    float2 uv = (xz - _SombraArea.xy) * _SombraArea.zw;
    return SAMPLE_TEXTURE2D(_SombraMapa, sampler_LinearClamp, uv).r;
}

// Luz de postes e letreiros, calculada no carregamento (World.cs). Só vale nos mapas noturnos, perto do chão.
TEXTURE2D(_LuzMapa);
half3 LuzPronta(float2 xz)
{
    half3 c = SAMPLE_TEXTURE2D_LOD(_LuzMapa, sampler_LinearClamp, (xz - _SombraArea.xy) * _SombraArea.zw, 0).rgb;
    return c * c * 3.2;
}

// Regiões do mundo aberto (Biomes.cs): quatro quadros lado a lado com as cores do chão. x de _Bioma: 0 = mapa de uma paisagem só.
TEXTURE2D(_BiomaMapa);
float4 _BiomaArea;
half4 _Bioma;
half4 CorBioma(float2 xz, float quadro)
{
    float2 uv = saturate((xz - _BiomaArea.xy) * _BiomaArea.zw);
    uv.x = (quadro + clamp(uv.x, _Bioma.y, 1.0 - _Bioma.y)) * 0.25;
    return SAMPLE_TEXTURE2D_LOD(_BiomaMapa, sampler_LinearClamp, uv, 0);
}

// Faróis de todos os carros por perto (HeadLights.cs). Direção: xyz = para onde aponta, w = luz de freio.
#define MAX_FAROIS 8
float4 _FarolPos[MAX_FAROIS];   // w = força
float4 _FarolDir[MAX_FAROIS];
half4 _FarolCor[MAX_FAROIS];    // a = cosseno da abertura
float _FarolQtd;

half3 Farois(float3 p, half3 N, half3 V, half3 difusa, half liso)
{
    half3 soma = 0;
    int n = (int)_FarolQtd;
    for (int k = 0; k < MAX_FAROIS; k++)
    {
        if (k >= n) break;
        float3 v = p - _FarolPos[k].xyz;
        float d2 = dot(v, v), d = sqrt(d2);
        half3 L = v / max(d, 0.05);
        half frente = dot(L, _FarolDir[k].xyz);
        // Dois lóbulos: um facho aberto perto e um miolo comprido. Acima da linha do farol a luz é cortada, como no farol baixo.
        half abre = _FarolCor[k].a, aberto = smoothstep(abre, lerp(abre, 1.0, 0.75), frente), miolo = smoothstep(0.965, 0.998, frente);
        half corte = 1.0 - 0.90 * smoothstep(0.02, 0.10, L.y - _FarolDir[k].y);
        half alcance = saturate(1.0 - d / 130.0);
        half luz = (aberto * 60.0 / (d2 + 60.0) + miolo * 1100.0 / (d2 + 1400.0)) * corte * alcance * alcance * _FarolPos[k].w;
        half ndl = saturate(dot(N, -L) * 0.75 + 0.25);
        soma += _FarolCor[k].rgb * luz * ndl * difusa * (9.0 / (1.0 + 1.8 * difusa));
        // Reflexo na pista lisa ou molhada, na direção de quem olha.
        half3 H = normalize(V - L);
        soma += _FarolCor[k].rgb * luz * liso * liso * pow(saturate(dot(N, H)), 8.0 + 90.0 * liso) * 1.6;
        // Clarão vermelho das lanternas no chão atrás do carro.
        float3 r = v + _FarolDir[k].xyz * 4.6;
        soma += half3(1.0, 0.05, 0.02) * difusa * _FarolDir[k].w * _FarolPos[k].w * saturate(1.0 - dot(r, r) / 14.0) * 0.55;
    }
    return soma;
}

InputData MontarInput(float3 positionWS, half3 normalWS, half3 viewWS, float4 positionCS)
{
    InputData i = (InputData)0;
    i.positionWS = positionWS;
    i.positionCS = positionCS;
    i.normalWS = normalWS;
    i.viewDirectionWS = viewWS;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    i.shadowCoord = TransformWorldToShadowCoord(positionWS);
#endif
    i.bakedGI = SampleSH(normalWS);
    i.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    i.shadowMask = half4(1, 1, 1, 1);
    return i;
}

SurfaceData MontarSuperficie(half3 albedo, half metal, half liso, half ao)
{
    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo;
    s.metallic = metal;
    s.smoothness = liso;
    s.occlusion = ao;
    s.alpha = 1.0;
    s.normalTS = half3(0, 0, 1);
    return s;
}

/// Iluminação do jogo: sol com sombra mista (tempo real perto, pronta longe), céu, reflexo e o farol do jogador.
/// Faz a mesma conta do UniversalFragmentPBR, sem os recursos que o jogo não usa.
half3 Iluminar(InputData d, SurfaceData s, half pronta, out Light sol)
{
    BRDFData b;
    half alfa = 1.0;
    InitializeBRDFData(s.albedo, s.metallic, s.specular, s.smoothness, alfa, b);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(d, s);
    sol = GetMainLight();
    sol.shadowAttenuation = pronta;
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    half longe = GetMainLightShadowFade(d.positionWS), real = MainLightRealtimeShadow(d.shadowCoord);
    // Com as árvores na sombra em tempo real, ela substitui a pronta; sem elas, as duas se somam.
    sol.shadowAttenuation = lerp(min(lerp(real, 1.0, longe), pronta), lerp(real, pronta, longe), _SombraMista);
#endif
    sol.color *= ao.directAmbientOcclusion;
    half3 cor = GlobalIllumination(b, d.bakedGI, ao.indirectAmbientOcclusion, d.normalWS, d.viewDirectionWS);
    cor += LightingPhysicallyBased(b, sol, d.normalWS, d.viewDirectionWS);
#if defined(_ADDITIONAL_LIGHTS)
    uint luzes = GetAdditionalLightsCount();
    for (uint k = 0u; k < luzes; k++) cor += LightingPhysicallyBased(b, GetAdditionalLight(k, d.positionWS), d.normalWS, d.viewDirectionWS);
#endif
    if (_FarolQtd > 0.0) cor += Farois(d.positionWS, d.normalWS, d.viewDirectionWS, b.diffuse, s.smoothness);
    if (_Noite.x > 0.0)
        cor += b.diffuse * LuzPronta(d.positionWS.xz + d.normalWS.xz * 1.5) * (ao.indirectAmbientOcclusion * (0.35 + 0.65 * saturate(d.normalWS.y)) * saturate((_Noite.y + 11.0 - d.positionWS.y) * 0.12)) * _Noite.x;
    return cor;
}
#endif
