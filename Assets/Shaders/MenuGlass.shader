Shader "InfinityCreating/MenuGlass"
{
    Properties { _MainTex ("Menu particles", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _GlassRect;
            float4 _GlassTint;
            float2 _GlassSize;
            float _GlassFocus;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 p = i.uv * _GlassSize;
                float2 d = min(p, _GlassSize - p);
                float radius = min(19.0, min(_GlassSize.x, _GlassSize.y) * 0.5);
                float2 corner = max(radius - d, 0.0);
                float mask = 1.0 - smoothstep(radius - 1.0, radius + 1.0, length(corner));
                float2 uv = _GlassRect.xy + i.uv * _GlassRect.zw;
                float2 texel = float2(1.0 / 480.0, 1.0 / 270.0);
                float3 blur = 0;
                float weights[5] = {0.204164, 0.180174, 0.123832, 0.066283, 0.027630};
                for (int x = -4; x <= 4; x++)
                    for (int y = -4; y <= 4; y++)
                        blur += tex2D(_MainTex, uv + float2(x, y) * texel * 2.0).rgb
                            * weights[abs(x)] * weights[abs(y)];
                float3 color = blur * 0.48 + _GlassTint.rgb;
                float edge = min(min(d.x, d.y), radius - length(corner));
                color += (0.13 + _GlassFocus * 0.15) * (1.0 - smoothstep(0.0, 2.0, edge));
                return float4(color, mask * _GlassTint.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
