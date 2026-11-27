Shader "InfinityCreating/ParticleGlowComposite"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off
        Blend One One
        BlendOp Max
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Glow1, _Glow2, _Glow3, _Glow4, _Glow5;
            float _ParticleGlow;

            float4 frag(v2f_img input) : SV_Target
            {
                float3 glow = max(tex2D(_Glow1, input.uv).rgb, tex2D(_Glow2, input.uv).rgb);
                glow = max(glow, tex2D(_Glow3, input.uv).rgb);
                glow = max(glow, tex2D(_Glow4, input.uv).rgb);
                glow = max(glow, tex2D(_Glow5, input.uv).rgb);
                return float4(glow * _ParticleGlow, 1.0);
            }
            ENDCG
        }
    }
}
