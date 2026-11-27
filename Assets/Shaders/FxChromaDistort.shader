Shader "InfinityCreating/FxChromaDistort"
{
    Properties
    {
        _MainTex ("Gameplay surface", 2D) = "black" {}
        _DistortTexture ("Original underwater noise", 2D) = "gray" {}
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
            sampler2D _MainTex;
            sampler2D _DistortTexture;
            float _ChromaTime;
            float _ChromaAmount;

            // Extracted _filter_underwater_shader + scene_gameplay FX_chroma:
            // noise1 amount=0 (its .002 speed and (20,20) scale have no contribution).
            // noise2 speed=.046, scale=(60,35), chroma spread=3, tint=white,
            // glint/add=black, fixed gameplay camera offset=0. cc writes amount2 only.
            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = float2(input.uv.x, 1.0-input.uv.y);
                float2 nc = uv * float2(320.0,180.0) / 256.0 / float2(60.0,35.0);
                nc.y += _ChromaTime * 0.046;
                float2 noise = tex2D(_DistortTexture, float2(nc.x,1.0-nc.y)).rg - 0.5;
                float2 offset = noise * _ChromaAmount / float2(320.0,180.0);
                offset.y = -offset.y;
                float4 r = tex2D(_MainTex,input.uv + offset*4.0);
                float g = tex2D(_MainTex,input.uv + offset*2.5).g;
                float b = tex2D(_MainTex,input.uv + offset).b;
                // The original's glint normalization divides by amount1+amount2.
                // Preserve the documented zero=black outcome without GPU-dependent NaNs.
                return _ChromaAmount == 0.0 ? float4(0.0,0.0,0.0,r.a) : float4(r.r,g,b,r.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
