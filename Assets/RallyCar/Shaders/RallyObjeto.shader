Shader "RallyCar/Objeto"
{
    // Pinheiros, rochas, montanhas e sinalização. Neve acumulada em cima de tudo que aponta para o céu.
    Properties
    {
        [MainTexture] _BaseMap ("Textura", 2D) = "white" {}
        [NoScaleOffset] _DetalheMapa ("Relevo (normal XY, altura B)", 2D) = "grey" {}
        _Liso ("Lisura", Range(0, 1)) = 0.25
        _NeveTopo ("Cobertura em cima", Range(0, 1)) = 0
        _NeveVertice ("Cobertura graduada pelo UV: 0 no pe da montanha, 1 no alto", Range(0, 1)) = 0
        _TopoCor ("Cor da cobertura: neve, grama ou terra", Color) = (0.945, 0.958, 0.977, 1)
        _Folha ("1 = textura em cinza, cor pelo vertice", Range(0, 1)) = 0
        _Detalhe ("Forca do relevo", Range(0, 2)) = 0
        _DetalheEscala ("Repeticoes por metro", Float) = 0.5
        _Translucido ("Luz que atravessa a folhagem", Range(0, 1)) = 0
        _Vento ("Balanco no vento", Range(0, 2)) = 0
        _Cutoff ("Recorte", Range(0, 1)) = 0.4
        [Toggle(_ALPHATEST_ON)] _Recorte ("Usar recorte", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Faces", Float) = 2
    }
    SubShader
    {
        Cull [_Cull]
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "RallyComum.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _TopoCor;
            half _Folha, _Liso, _NeveTopo, _NeveVertice, _Detalhe, _DetalheEscala, _Translucido, _Cutoff, _Vento;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetalheMapa); SAMPLER(sampler_DetalheMapa);

        // Vento: o tronco verga devagar e a ponta dos ramos treme. O peso de cada folha vem no lugar do número da peça
        // (sempre abaixo de 0,5: planta não quebra). Na qualidade Baixa (_SombraMista = 0) fica parada e não custa nada.
        float3 Balancar(float3 p, float peca)
        {
            p = Inteira(p, peca);
            if (_Vento > 0.0 && _SombraMista > 0.5)
            {
                float3 pe = TransformObjectToWorld(float3(0, 0, 0));
                float t = _Time.y, fase = (pe.x + pe.z) * 0.13, rajada = 0.65 + 0.35 * sin(t * 0.37 + fase * 0.4);
                float verga = sin(t * 0.9 + fase) * 0.7 + sin(t * 1.63 + fase * 1.7) * 0.3;
                float2 treme = float2(sin(t * 2.3 + fase * 3.0 + p.x * 1.9 + p.y), sin(t * 2.9 + fase * 2.0 + p.z * 2.1 + p.y * 1.3));
                p.xz += (float2(0.8, 0.6) * verga * (p.y * p.y * 0.0009 + peca * 0.07) + treme * peca * 0.085) * rajada * _Vento;
            }
            return p;
        }
        // Os passos de sombra e profundidade (RallyPassos.hlsl) passam pelo mesmo balanço.
        #define Inteira(p, peca) Balancar(p, peca)
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ RALLY_LEVE
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nolightprobe nolightmap

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 peca : TEXCOORD1; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(Inteira(v.positionOS.xyz, v.peca.x));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.cor = v.cor;
                return o;
            }

            half4 frag(Saida i, bool frente : SV_IsFrontFace) : SV_Target
            {
                half4 base = half4(1, 1, 1, 1);
            #if defined(_ALPHATEST_ON)
                base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(base.a - _Cutoff);
            #endif
                half3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                half3 N = normalize(i.normalWS);
                half altura = 0.5;
                if (_Detalhe > 0.0)
                {
                    // Projeção em três eixos: relevo de pedra sem precisar de UV.
                    float3 q = i.positionWS * _DetalheEscala;
                    half3 w = N * N;
                    w *= w;
                    w /= w.x + w.y + w.z;
                    half3 x = SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, q.yz).xyz, y = SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, q.xz).xyz, z = SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, q.yx).xyz;
                    altura = x.z * w.x + y.z * w.y + z.z * w.z;
                    half3 d = half3(0, x.x - 0.5, x.y - 0.5) * w.x + half3(y.x - 0.5, 0, y.y - 0.5) * w.y + half3(z.y - 0.5, z.x - 0.5, 0) * w.z;
                    N = normalize(N + d * _Detalhe * 2.0);
                }
                // Folhagem neutra: a foto traz claro, escuro e um pouco de matiz; a cor é do vértice.
                half3 albedo = lerp(base.rgb, 0.1 + 2.0 * base.rgb, _Folha);
            #if defined(_ALPHATEST_ON)
                albedo *= Natural(CorVertice(i.cor.rgb)) * (0.65 + 0.7 * altura);
            #else
                albedo *= CorVertice(i.cor.rgb) * (0.65 + 0.7 * altura);
            #endif
                // Nas montanhas do horizonte a neve só fica onde a encosta é mansa, e o relevo grande rasga a borda: sobra rocha.
                half longeM = _NeveTopo * step(0.001, _Detalhe) * saturate((distance(i.positionWS.xz, _WorldSpaceCameraPos.xz) - 260.0) / 260.0);
                half rasgo = 0.0;
                if (longeM > 0.0)
                {
                    float2 g = i.positionWS.xz;
                    rasgo = (SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, float2(g.x + g.y * 0.35, i.positionWS.y * 0.8) * 0.0045).z - 0.5) * 0.75
                          + (SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, float2(g.y - g.x * 0.25, i.positionWS.y * 0.6) * 0.016).z - 0.5) * 0.45;
                }
                half corte = lerp(0.42, 0.71, longeM);
                half topo = smoothstep(corte, corte + 0.16, N.y + (altura - 0.5) * (0.6 - 0.45 * longeM) + rasgo - _NeveVertice * 1.3 * saturate(1.0 - i.uv.x)) * _NeveTopo;
                albedo = lerp(albedo, _TopoCor.rgb * (0.74 + 0.16 * altura), topo);

                albedo *= 1.0 - 0.22 * _Chuva * (1.0 - topo);
                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                SurfaceData sup = MontarSuperficie(albedo, 0.0, lerp(_Liso + (0.25 - 0.19 * _Folha) * _Chuva, 0.25, topo), i.cor.a);
                Light sol;
            #if defined(_ALPHATEST_ON)
                // Árvore na sombra de um morro ou no meio do bosque: olha o chão um pouco à frente, fora da própria sombra.
                half pronta = lerp(1.0, SombraPronta(i.positionWS.xz + _NevoaSolDir.xz * 3.5), 0.65);
            #else
                half pronta = SombraPronta(i.positionWS.xz);
            #endif
                half3 cor = Iluminar(dados, sup, pronta, sol);
                if (_Translucido > 0.0)
                {
                    half contra = pow(saturate(dot(V, -sol.direction)), 6.0);
                    // A luz que atravessa a folha sai mais amarela e saturada que a refletida.
                    half3 dentro = albedo * lerp(half3(1, 1, 1), half3(1.35, 1.25, 0.45), _Folha);
                    cor += dentro * sol.color * (contra * 1.5 + 0.35 * saturate(0.3 - dot(N, sol.direction)) + 0.06) * _Translucido * sol.shadowAttenuation * i.cor.a;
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
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nolightprobe nolightmap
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
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nolightprobe nolightmap
            #define RALLY_QUEBRA
            #include "RallyPassos.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
