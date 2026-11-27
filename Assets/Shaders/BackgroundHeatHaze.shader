Shader "InfinityCreating/BackgroundHeatHaze"
{
    Properties
    {
        _MainTex ("Background layers", 2D) = "black" {}
        _JacketTex ("Jacket", 2D) = "white" {}
        _NoiseTex ("Heat haze noise", 2D) = "gray" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _JacketTex, _NoiseTex;
            float4 _NoiseTex_TexelSize;
            float3 _JacketTint;
            float _HazeTime, _HazeScale, _HazeAmount;

            float3 SampleBackground(float2 uv)
            {
                uv = saturate(uv);
                return tex2D(_MainTex, uv).rgb * tex2D(_JacketTex, uv).rgb * _JacketTint;
            }

            float4 frag(v2f_img input) : SV_Target
            {
                const float2 surfaceSize = float2(320.0, 180.0);
                if (_HazeAmount == 0.0 || _HazeScale == 0.0)
                    return float4(SampleBackground(input.uv), 1.0);

                // The custom chart sends the same scale and amplitude to both heat haze layers.
                float2 noiseUV = float2(input.uv.x, 1.0 - input.uv.y) * surfaceSize
                    * _NoiseTex_TexelSize.xy / _HazeScale;
                float2 layer1 = tex2D(_NoiseTex,
                    float2(noiseUV.x, 1.0 - noiseUV.y - _HazeTime * 0.01)).rg;
                float2 layer2 = tex2D(_NoiseTex,
                    float2(noiseUV.x, 1.0 - noiseUV.y - _HazeTime * 0.025)).rg;
                float2 offset = (layer1 + layer2 - 1.0) * _HazeAmount
                    * float2(1.0, -1.0) / surfaceSize;

                // The default heat haze spread is 0.5. Red, green and blue sample at
                // 1.5, 1.25 and 1 times the offset respectively.
                return float4(SampleBackground(input.uv + offset * 1.5).r,
                              SampleBackground(input.uv + offset * 1.25).g,
                              SampleBackground(input.uv + offset).b, 1.0);
            }
            ENDCG
        }
    }
}
