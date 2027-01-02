#ifndef RALLY_TELA
#define RALLY_TELA
// Modo Extremo: reflexo em tela. O raio refletido anda pela profundidade deste quadro e traz a cor que aquele ponto tinha no
// quadro anterior (ExtremeRendererFeature.cs). Onde a tela não alcança, quem chama usa a sonda ou o céu.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
TEXTURE2D(_TelaAntes);
float4x4 _VPAntes;
float4 _TelaCam;       // xyz = câmera que tem o quadro anterior, w = 1 quando ele vale

float2 NaTela(float4 clip)
{
#if UNITY_UV_STARTS_AT_TOP
    clip.y = -clip.y;
#endif
    return clip.xy / clip.w * 0.5 + 0.5;
}
float FundoEm(float2 uv) { return LinearEyeDepth(SAMPLE_TEXTURE2D_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams); }

/// rgb = o que o raio encontrou, a = quanto confiar. "abre" espalha a leitura em chão áspero.
half4 Tela(float3 p, float3 r, half abre)
{
    if (_TelaCam.w < 0.5) return 0.0;
    float3 fora = abs(_WorldSpaceCameraPos - _TelaCam.xyz);
    if (max(fora.x, max(fora.y, fora.z)) > 0.01) return 0.0; // outra câmera: espelho do lago, sonda
    float t = 0.05 + 0.012 * distance(p, _WorldSpaceCameraPos), antes = 0.0, achou = 0.0;
    p += r * t;
    float2 uv = 0.0, ultima = -1.0;
    [loop] for (int i = 0; i < 30; i++)
    {
        float4 c = mul(UNITY_MATRIX_VP, float4(p + r * t, 1.0));
        if (c.w < 0.15) break;
        uv = NaTela(c);
        if (any(abs(uv - 0.5) > 0.5)) break;
        float fundo = FundoEm(uv), falta = c.w - fundo;
        ultima = fundo > _ProjectionParams.z * 0.9 ? uv : float2(-1.0, -1.0);
        if (falta > 0.0)
        {
            if (falta > (t - antes) * 1.6 + 0.12) { antes = t; t *= 1.28; continue; } // passou por trás de algo fino
            // Encosta no ponto certo por divisões ao meio.
            float a = antes, b = t;
            for (int k = 0; k < 6; k++)
            {
                float m = (a + b) * 0.5;
                c = mul(UNITY_MATRIX_VP, float4(p + r * m, 1.0));
                uv = NaTela(c);
                if (c.w > FundoEm(uv)) b = m; else a = m;
            }
            t = b;
            achou = 1.0;
            break;
        }
        antes = t;
        t *= 1.28;
    }
    if (achou < 0.5)
    {
        if (ultima.x < 0.0) return 0.0; // saiu da tela sem encontrar nada
        uv = ultima;
        t = 600.0;
    }
    float4 v = mul(_VPAntes, float4(p + r * t, 1.0));
    if (v.w < 0.1) return 0.0;
    float2 q = NaTela(v), beira = saturate((0.5 - abs(q - 0.5)) * float2(9.0, 7.0));
    half forca = beira.x * beira.y;
    if (forca <= 0.0) return 0.0;
    half3 cor = SAMPLE_TEXTURE2D_LOD(_TelaAntes, sampler_LinearClamp, q, 0).rgb;
    if (abre > 0.001)
    {
        // Asfalto molhado estica o reflexo na vertical, mais longe do que perto.
        float2 e = float2(0.35, 1.0) * abre * saturate(t * 0.06 + 0.15);
        cor = cor * 0.30
            + SAMPLE_TEXTURE2D_LOD(_TelaAntes, sampler_LinearClamp, q + float2(0.4, 1.0) * e, 0).rgb * 0.15 + SAMPLE_TEXTURE2D_LOD(_TelaAntes, sampler_LinearClamp, q - float2(0.4, 1.0) * e, 0).rgb * 0.15
            + SAMPLE_TEXTURE2D_LOD(_TelaAntes, sampler_LinearClamp, q + float2(-1.0, 0.5) * e, 0).rgb * 0.11 + SAMPLE_TEXTURE2D_LOD(_TelaAntes, sampler_LinearClamp, q + float2(1.0, -0.5) * e, 0).rgb * 0.11
            + SAMPLE_TEXTURE2D_LOD(_TelaAntes, sampler_LinearClamp, q + float2(0.0, 1.9) * e, 0).rgb * 0.09 + SAMPLE_TEXTURE2D_LOD(_TelaAntes, sampler_LinearClamp, q - float2(0.0, 1.9) * e, 0).rgb * 0.09;
    }
    // Pontos estourados piscariam no reflexo.
    return half4(min(cor, 12.0), forca);
}
#endif
