#ifndef RALLY_PASSOS
#define RALLY_PASSOS
// Passos de sombra e de profundidade, comuns aos objetos sólidos.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;

struct EntradaPasso
{
    float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0;
#if defined(RALLY_QUEBRA)
    float2 peca : TEXCOORD1;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
#if defined(RALLY_QUEBRA)
    #define LUGAR(v) Inteira(v.positionOS.xyz, v.peca.x)
#else
    #define LUGAR(v) v.positionOS.xyz
#endif
struct SaidaPasso { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

SaidaPasso VertSombra(EntradaPasso v)
{
    SaidaPasso o;
    UNITY_SETUP_INSTANCE_ID(v);
    float3 p = TransformObjectToWorld(LUGAR(v));
    float3 n = TransformObjectToWorldNormal(v.normalOS);
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)));
    o.uv = v.uv;
    return o;
}

SaidaPasso VertProfundidade(EntradaPasso v)
{
    SaidaPasso o;
    UNITY_SETUP_INSTANCE_ID(v);
    o.positionCS = TransformObjectToHClip(LUGAR(v));
    o.uv = v.uv;
    return o;
}

half4 FragVazio(SaidaPasso i) : SV_Target
{
#if defined(_ALPHATEST_ON)
    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
#endif
    return i.positionCS.z;
}
#endif
