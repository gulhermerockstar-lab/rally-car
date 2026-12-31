Shader "RallyCar/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.2,0.45,0.7,1)
        _Horizon ("Horizon", Color) = (0.85,0.9,0.94,1)
        _Sun ("Sun", Color) = (1,0.88,0.72,1)
        _SunDir ("Direction to sun", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Top, _Horizon, _Sun;
            float4 _SunDir;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 c = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(d.y * 1.4), 0.65));
                float s = saturate(dot(d, normalize(_SunDir.xyz)));
                c += _Sun.rgb * (pow(s, 12.0) * 0.18 + smoothstep(0.9988, 0.9994, s) * 1.2);
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
