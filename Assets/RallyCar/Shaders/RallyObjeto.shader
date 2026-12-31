Shader "RallyCar/Objeto"
{
    // Pinheiros, rochas, montanhas e sinalização. Neve acumulada em cima de tudo que aponta para o céu.
    Properties
    {
        [MainTexture] _BaseMap ("Textura", 2D) = "white" {}
        [NoScaleOffset] _DetalheMapa ("Relevo (normal XY, altura B)", 2D) = "grey" {}
        _Liso ("Lisura", Range(0, 1)) = 0.25
        _NeveTopo ("Neve em cima", Range(0, 1)) = 0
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
            half _Liso, _NeveTopo, _Detalhe, _DetalheEscala, _Translucido, _Cutoff;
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

            struct Entrada { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 cor : COLOR; };

            Saida vert(Entrada v)
            {
                Saida o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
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
                    half3 w = pow(abs(N), 4.0);
                    w /= w.x + w.y + w.z;
                    half3 x = SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, q.yz).xyz, y = SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, q.xz).xyz, z = SAMPLE_TEXTURE2D(_DetalheMapa, sampler_DetalheMapa, q.yx).xyz;
                    altura = x.z * w.x + y.z * w.y + z.z * w.z;
                    half3 d = half3(0, x.x - 0.5, x.y - 0.5) * w.x + half3(y.x - 0.5, 0, y.y - 0.5) * w.y + half3(z.y - 0.5, z.x - 0.5, 0) * w.z;
                    N = normalize(N + d * _Detalhe * 2.0);
                }
                half3 albedo = base.rgb * CorVertice(i.cor.rgb) * (0.65 + 0.7 * altura);
                half topo = smoothstep(0.42, 0.62, N.y + (altura - 0.5) * 0.6) * _NeveTopo;
                albedo = lerp(albedo, half3(0.88, 0.91, 0.95), topo);

                InputData dados = MontarInput(i.positionWS, N, V, i.positionCS);
                SurfaceData sup = MontarSuperficie(albedo, 0.0, lerp(_Liso, 0.25, topo), i.cor.a);
                half3 cor = UniversalFragmentPBR(dados, sup).rgb;
                if (_Translucido > 0.0)
                {
                    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    Light sol = GetMainLight(dados.shadowCoord);
                    #else
                    Light sol = GetMainLight();
                    #endif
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
            #include "RallyPassos.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
