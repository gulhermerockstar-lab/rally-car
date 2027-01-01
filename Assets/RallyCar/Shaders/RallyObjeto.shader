Shader "RallyCar/Objeto"
{
    // Pinheiros, rochas, montanhas e sinalização. Neve acumulada em cima de tudo que aponta para o céu.
    Properties
    {
        [MainTexture] _BaseMap ("Textura", 2D) = "white" {}
        [NoScaleOffset] _DetalheMapa ("Relevo (normal XY, altura B)", 2D) = "grey" {}
        _Liso ("Lisura", Range(0, 1)) = 0.25
        _NeveTopo ("Cobertura em cima", Range(0, 1)) = 0
        _TopoCor ("Cor da cobertura: neve, grama ou terra", Color) = (0.945, 0.958, 0.977, 1)
        _Folha ("1 = textura em cinza, cor pelo vertice", Range(0, 1)) = 0
        _Detalhe ("Forca do relevo", Range(0, 2)) = 0
        _DetalheEscala ("Repeticoes por metro", Float) = 0.5
        _Translucido ("Luz que atravessa a folhagem", Range(0, 1)) = 0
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
            half _Folha, _Liso, _NeveTopo, _Detalhe, _DetalheEscala, _Translucido, _Cutoff;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetalheMapa); SAMPLER(sampler_DetalheMapa);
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
                half3 albedo = lerp(base.rgb, 0.1 + 2.0 * base.rgb, _Folha) * CorVertice(i.cor.rgb) * (0.65 + 0.7 * altura);
                half topo = smoothstep(0.42, 0.62, N.y + (altura - 0.5) * 0.6) * _NeveTopo;
                albedo = lerp(albedo, _TopoCor.rgb, topo);

                albedo *= 1.0 - 0.22 * _Chuva * (1.0 - topo);
                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                SurfaceData sup = MontarSuperficie(albedo, 0.0, lerp(_Liso + 0.25 * _Chuva, 0.25, topo), i.cor.a);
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
                    cor += albedo * sol.color * (contra * 1.6 + 0.18) * _Translucido * sol.shadowAttenuation * i.cor.a;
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
