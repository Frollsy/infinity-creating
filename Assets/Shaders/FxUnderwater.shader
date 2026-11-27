Shader "InfinityCreating/FxUnderwater"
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
            float _UnderwaterTime;
            float _UnderwaterAmount;

            // _filter_underwater_shader, with FX_underwater's room parameters:
            // Custom Songs Mod FXLayerFix/fx_layer_add.gml overrides room speed2:
            // scales=(20,2)/(100,10), speeds=.01/.03 (time modulated),
            // chroma=1, glint/add=black, tint=white, fixed gameplay camera offset=0.
            // Work in GameMaker's top-down 320x180 application-surface coordinates.
            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = float2(input.uv.x, 1.0 - input.uv.y);
                float2 noise1 = uv * float2(320.0, 180.0) / 256.0 / float2(20.0, 2.0);
                float2 noise2 = uv * float2(320.0, 180.0) / 256.0 / float2(100.0, 10.0);
                noise1.y += _UnderwaterTime * 0.01;
                noise2.y += _UnderwaterTime * 0.03;
                float2 n1 = tex2D(_DistortTexture, float2(noise1.x, 1.0-noise1.y)).rg - 0.5;
                float2 n2 = tex2D(_DistortTexture, float2(noise2.x, 1.0-noise2.y)).rg - 0.5;
                float2 offset = (n1 + n2) * _UnderwaterAmount / float2(320.0, 180.0);
                offset.y = -offset.y;
                float4 r = tex2D(_MainTex, input.uv + offset * 2.0);
                float g = tex2D(_MainTex, input.uv + offset * 1.5).g;
                float b = tex2D(_MainTex, input.uv + offset).b;
                // The original computes glint/amount even at zero; with glint=black
                // its observable result is identity. Avoid that unused 0/0 here.
                return float4(r.r, g, b, r.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
