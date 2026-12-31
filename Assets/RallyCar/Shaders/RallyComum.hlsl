#ifndef RALLY_COMUM
#define RALLY_COMUM
// Funções usadas por todos os shaders do jogo (URP, compatíveis com WebGL 2).
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Neblina própria: mais quente na direção do sol. Definida por Atmosphere.cs, sem gerar variantes extras.
half4 _NevoaCor;       // rgb = cor longe do sol, a = densidade
half4 _NevoaSolCor;    // rgb = cor na direção do sol
float4 _NevoaSolDir;   // xyz = direção para o sol

half3 AplicarNevoa(half3 cor, float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float d = length(v);
    half f = 1.0 - exp2(-pow(d * _NevoaCor.a, 1.5));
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
#endif
