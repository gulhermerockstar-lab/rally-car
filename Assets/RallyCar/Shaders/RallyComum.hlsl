#ifndef RALLY_COMUM
#define RALLY_COMUM
// Funções usadas por todos os shaders do jogo (URP, compatíveis com WebGL 2).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(RALLY_EXTREMO)
#include "RallyTela.hlsl"
static half SombraFina = 1.0; // sombra que o relevo do chão faz nele mesmo (paralaxe)
#endif

// Neblina própria: mais quente na direção do sol. Definida por Atmosphere.cs, sem gerar variantes extras.
half4 _NevoaCor;       // rgb = cor longe do sol, a = densidade
half4 _NevoaSolCor;    // rgb = cor na direção do sol
float4 _NevoaSolDir;   // xyz = direção para o sol, w = 1 / comprimento dela no chão (0 = não informado)
half4 _NevoaJeito;     // x = quanto a neblina rareia com a altura, y = quanto ela cobre o céu junto do horizonte

half4 _CeuTinta;       // rgb = cor que multiplica o céu, a = estrelas (hora do dia, Atmosphere.cs)
TEXTURE2D(_Quebrados);   // um ponto por peça do cenário que pode quebrar: branco = quebrada
// Peça quebrada some: todos os pontos dela vão para o mesmo lugar e nenhum triângulo sobra.
float3 Inteira(float3 p, float peca)
{
    if (peca < 0.5) return p;
    int n = (int)(peca + 0.5);
    return LOAD_TEXTURE2D_LOD(_Quebrados, int2(n & 255, n >> 8), 0).r > 0.5 ? float3(0, 0, 0) : p;
}
half _Chuva;           // chão molhado pela chuva, de 0 a 1 (Weather.cs)
half _Pocas;           // água acumulada no chão, de 0 a 1: enche e seca devagar (Weather.cs)
float4 _Noite;         // x = 0 de dia e 1 à noite, y = altura do chão da cidade

/// Cor do ar na direção v: a mesma do céu junto do horizonte daquele lado, medida nas fotos. Conta só o rumo do sol, não a altura dele.
half3 CorNevoa(float3 v, float d)
{
    half s = saturate(dot(v.xz, _NevoaSolDir.xz) * max(_NevoaSolDir.w, 1.0) / max(d, 0.001));
    return lerp(_NevoaCor.rgb, _NevoaSolCor.rgb, s * s);
}

half3 AplicarNevoa(half3 cor, float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float d = length(v);
    // Mais rala no alto e mais grossa nos vales: a densidade no meio do caminho vale pelo caminho todo.
    float x = d * _NevoaCor.a * exp2(-clamp(v.y * _NevoaJeito.x, -1.0, 5.0));
    x *= sqrt(x);
#if defined(RALLY_LEVE)
    half f = 1.0 - exp2(-x);
#else
    half3 f = 1.0 - exp2(-x * half3(0.86, 1.0, 1.18)); // o azul se espalha primeiro: longe fica azulado antes de sumir
#endif
    return lerp(cor, CorNevoa(v, d), f);
}

// Cores de vértice são gravadas em sRGB.
half3 CorVertice(half3 c) { return SRGBToLinear(c); }

// Tira o ar de desenho das cores do cenário: menos saturação em tudo e verde puxado para o oliva, como mato de verdade.
half3 Natural(half3 c)
{
    half claro = dot(c, half3(0.30, 0.59, 0.11)), verde = saturate((c.g - max(c.r, c.b)) / max(c.g, 0.01) * 3.5);
    return lerp(claro.xxx, c, 0.80 - 0.16 * verde) * lerp(half3(1, 1, 1), half3(0.80, 0.72, 0.60), verde);
}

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

/// Iluminação do jogo: sol com sombra mista (tempo real perto, pronta longe), céu e reflexo.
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
#if defined(RALLY_EXTREMO)
    sol.shadowAttenuation *= SombraFina;
#endif
    sol.color *= ao.directAmbientOcclusion;
    half3 cor = GlobalIllumination(b, d.bakedGI, ao.indirectAmbientOcclusion, d.normalWS, d.viewDirectionWS);
    cor += LightingPhysicallyBased(b, sol, d.normalWS, d.viewDirectionWS);
#if defined(_ADDITIONAL_LIGHTS)
    uint luzes = GetAdditionalLightsCount();
    for (uint k = 0u; k < luzes; k++) cor += LightingPhysicallyBased(b, GetAdditionalLight(k, d.positionWS), d.normalWS, d.viewDirectionWS);
#endif
    if (_Noite.x > 0.0)
        cor += b.diffuse * LuzPronta(d.positionWS.xz + d.normalWS.xz * 1.5) * (ao.indirectAmbientOcclusion * (0.35 + 0.65 * saturate(d.normalWS.y)) * saturate((_Noite.y + 11.0 - d.positionWS.y) * 0.12)) * _Noite.x;
    return cor;
}
#endif
