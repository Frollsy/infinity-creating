Shader "InfinityCreating/FxGlow"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _Glow1 ("Glow Pass 1", 2D) = "black" {}
        _Glow2 ("Glow Pass 2", 2D) = "black" {}
        _Glow3 ("Glow Pass 3", 2D) = "black" {}
        _Glow4 ("Glow Pass 4", 2D) = "black" {}
        _Glow5 ("Glow Pass 5", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            Name "DiskGlow"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _GlowRadius;
            float _GlowGamma;

            v2f vert(appdata_t input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                return output;
            }

            float4 frag(v2f input) : SV_Target
            {
                const float RADIUS = 0.1666667;

                float4 sampleTotal = 0.0;
                float4 weightTotal = 0.0;
                float radius = 1.0;
                float2 samplePoint = float2(RADIUS, 0.0) * _GlowRadius;

                [unroll]
                for (int i = 0; i < 36; i++)
                {
                    radius += 1.0 / radius;
                    samplePoint = float2(
                        samplePoint.x * -0.7373688 + samplePoint.y * 0.6754904,
                        samplePoint.x * -0.6754904 + samplePoint.y * -0.7373688);
                    float2 coord = input.uv
                        + samplePoint * (radius - 1.0) * _MainTex_TexelSize.xy;
                    float4 sampleValue = tex2D(_MainTex, coord);
                    float4 weight = exp(sampleValue * _GlowGamma) / radius;
                    sampleTotal += sampleValue * weight;
                    weightTotal += weight;
                }

                return sampleTotal / max(weightTotal, 0.000001);
            }
            ENDCG
        }

        Pass
        {
            Name "MaxComposite"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _Glow1;
            sampler2D _Glow2;
            sampler2D _Glow3;
            sampler2D _Glow4;
            sampler2D _Glow5;
            float _GlowIntensity;
            float _GlowExponent;
            float _GlowGain;
            float _GlowThreshold;
            float _GlowWeight1;
            float _GlowWeight2;
            float _GlowWeight3;
            float _GlowWeight4;
            float _GlowWeight5;
            float _GlowStrength;
            float _GlowIntensityExponent;

            float4 LiftGlow(float4 glow)
            {
                float luma = dot(saturate(glow.rgb),
                    float3(0.299, 0.587, 0.114));
                float aboveFloor = max(0.0, luma - _GlowThreshold)
                    / (1.0 - _GlowThreshold);
                float lifted = pow(aboveFloor, _GlowExponent) * _GlowGain;
                float scale = luma > 0.0001 ? lifted / luma : 0.0;
                return float4(saturate(glow.rgb * scale), glow.a);
            }

            v2f vert(appdata_t input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                return output;
            }

            float4 frag(v2f input) : SV_Target
            {
                float intensity = pow(saturate(_GlowIntensity), _GlowIntensityExponent);
                float4 source = tex2D(_MainTex, input.uv);
                float3 glow = LiftGlow(tex2D(_Glow1, input.uv)).rgb * _GlowWeight1;
                glow = max(glow, LiftGlow(tex2D(_Glow2, input.uv)).rgb * _GlowWeight2);
                glow = max(glow, LiftGlow(tex2D(_Glow3, input.uv)).rgb * _GlowWeight3);
                glow = max(glow, LiftGlow(tex2D(_Glow4, input.uv)).rgb * _GlowWeight4);
                glow = max(glow, LiftGlow(tex2D(_Glow5, input.uv)).rgb * _GlowWeight5);
                glow = saturate(glow * intensity * _GlowStrength);
                source.rgb = 1.0 - (1.0 - source.rgb) * (1.0 - glow);
                return source;
            }
            ENDCG
        }
    }
    Fallback Off
}
