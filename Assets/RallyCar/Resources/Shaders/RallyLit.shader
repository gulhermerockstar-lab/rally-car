Shader "RallyCar/Lit"
{
    // Vertex colour drives albedo; its alpha drives smoothness.
    Properties
    {
        _Emission ("Emission", Color) = (0,0,0,0)
        _Detail ("Snow detail", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0

        struct Input
        {
            float4 color : COLOR;
            float3 worldPos;
        };

        fixed4 _Emission;
        half _Detail;

        float Hash21(float2 p)
        {
            p = frac(p * float2(0.1031, 0.1030));
            p += dot(p, p.yx + 33.33);
            return frac((p.x + p.y) * p.x);
        }

        float ValueNoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                        lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 c = IN.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
            c = GammaToLinearSpace(c);
            #endif

            float grain = ValueNoise(IN.worldPos.xz * 2.3) * 0.6 + ValueNoise(IN.worldPos.xz * 11.0) * 0.4;
            c *= lerp(1.0, 0.86 + 0.2 * grain, _Detail);

            o.Albedo = c;
            o.Metallic = 0;
            o.Smoothness = IN.color.a * lerp(1.0, 0.55 + 0.6 * grain, _Detail);
            o.Emission = _Emission.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
