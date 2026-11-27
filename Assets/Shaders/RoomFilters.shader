Shader "InfinityCreating/RoomFilters"
{
    Properties { _MainTex ("Room surface", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float _ContrastMix;
        float _Levels;
        float _TwirlAngle;
        float _ZoomIntensity;

        float4 Contrast(v2f_img input) : SV_Target
        {
            float4 source = tex2D(_MainTex, input.uv);
            float luma = dot(source.rgb, float3(0.299, 0.587, 0.114));
            return float4(lerp(source.rgb, luma.xxx, _ContrastMix), source.a);
        }

        float4 Edge(v2f_img input) : SV_Target
        {
            const float2 grid = float2(320.0, 180.0);
            float2 uv = (floor(input.uv * grid) + 0.5) / grid;
            float3 center = tex2D(_MainTex, uv).rgb;
            float3 right = tex2D(_MainTex, uv + float2(1.0 / grid.x, 0.0)).rgb;
            float3 down = tex2D(_MainTex, uv - float2(0.0, 1.0 / grid.y)).rgb;
            return float4(max(abs(right - center), abs(down - center)), 1.0);
        }

        float4 Posterize(v2f_img input) : SV_Target
        {
            float4 source = tex2D(_MainTex, input.uv);
            source.rgb = floor(source.rgb * _Levels + 0.5) / _Levels;
            return source;
        }

        float4 Twirl(v2f_img input) : SV_Target
        {
            float2 fromCenter = input.uv - 0.5;
            // The dynamically created custom layer uses radius 1 and a centered origin.
            float influence = smoothstep(0.0, 1.0, saturate(1.0 - 2.0 * length(fromCenter)));
            float sine, cosine;
            sincos(radians(_TwirlAngle * influence), sine, cosine);
            float2 rotated = float2(cosine * fromCenter.x - sine * fromCenter.y,
                                    sine * fromCenter.x + cosine * fromCenter.y);
            return tex2D(_MainTex, rotated + 0.5);
        }

        float4 Zoom(v2f_img input) : SV_Target
        {
            const float invSamples = 1.0 / 64.0;
            const float focusRadius = 1021.0; // scene_gameplay_angelstar / FX_zoom
            const float2 surfaceSize = float2(320.0, 180.0);
            float2 pixelCoord = input.uv * surfaceSize;
            float distanceFromCenter = length(pixelCoord - surfaceSize * 0.5);
            float blurSpan = _ZoomIntensity * smoothstep(0.0, focusRadius, distanceFromCenter);
            float2 pixel = floor(pixelCoord);
            // Stable per-pixel jitter generated in the shader.
            float jitter = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
            float4 sum = 0.0;
            float weights = 0.0;
            [loop] for (int index = 0; index < 64; index++)
            {
                float phase = (index + jitter) * invSamples;
                float weight = 1.0 - 0.5 * phase * phase;
                float4 color = tex2D(_MainTex, lerp(input.uv, 0.5, phase * blurSpan));
                sum += color * color * weight;
                weights += weight;
            }
            return sqrt(sum / weights);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Contrast
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Edge
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Posterize
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Twirl
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Zoom
            ENDCG
        }
    }
}
