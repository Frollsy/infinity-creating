Shader "Hidden/InfinityCreating/Crt"
{
    Properties { _MainTex ("Source", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _Optics; // tube, scanline, chromatic, dirt
        float4 _Signal; // noise, distortion, bleeding, sharpness
        float _Frame;

        float hash(float2 p)
        {
            float3 a = frac(p.xyx * float3(.1031,.1030,.0973));
            a += dot(a,a.yzx + 33.33);
            return frac((a.x + a.y) * a.z);
        }

        float4 composite(v2f_img i) : SV_Target
        {
            float2 uv = i.uv;
            float row = floor(uv.y * 225);
            float jitter = hash(float2(row,_Frame)) - .5;
            uv.x += _Signal.y * (.012 * jitter + .018 * sin(row * .13 + _Frame * .07));
            float2 dx = float2(1.0 / 400, 0);
            float4 src = tex2D(_MainTex,uv);
            float3 left = tex2D(_MainTex,uv-dx).rgb;
            float3 right = tex2D(_MainTex,uv+dx).rgb;
            float3 c = src.rgb;
            float n = hash(floor(uv * float2(640,360)) + _Frame);
            c = lerp(c, _Signal.x < 0 ? c*n : n.xxx, abs(_Signal.x));
            float dirt = hash(floor(uv * float2(200,113)));
            c *= 1 - _Optics.w * _Optics.w * dirt * dirt;
            c += (n-.5)*.000625;
            float3 edge = src.rgb - (left + right)*.5;
            c += edge * _Signal.w;
            c += (left - right) * float3(.1,.02,-.1);
            float3 trail = (left + tex2D(_MainTex,uv-dx*3).rgb)*.5;
            c += (trail-src.rgb) * _Signal.z;
            c = (c - .5) * (1.1 / .916) + .6;
            return float4(c,src.a);
        }

        float4 display(v2f_img i) : SV_Target
        {
            float2 p = i.uv * 2 - 1;
            float2 uv = .5 + .5 * p * (1 + max(0,_Optics.x) * p.yx * p.yx * .25);
            if (any(uv < 0) || any(uv > 1)) return float4(0,0,0,1);
            float2 offset = p * _Optics.z * _Optics.z * .25;
            float4 c = tex2D(_MainTex,uv);
            c.r = tex2D(_MainTex,uv+offset).r;
            c.b = tex2D(_MainTex,uv-offset).b;
            // Attenuate frequencies above Nyquist in small editor previews.
            float cycles = uv.y * 360;
            float visibility = saturate(2 - 2 * fwidth(cycles));
            c.rgb *= 1 - saturate(_Optics.y) * .5 * (1 + visibility * sin(cycles * 6.2831853));
            return c;
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment composite
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment display
            ENDCG
        }
    }
}
