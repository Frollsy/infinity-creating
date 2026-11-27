Shader "InfinityCreating/BackgroundSurface"
{
    Properties { _Surface ("Surface", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Surface;

            float4 frag(v2f_img input) : SV_Target
            {
                return tex2D(_Surface, input.uv);
            }
            ENDCG
        }
    }
}
