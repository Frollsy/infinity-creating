Shader "InfinityCreating/NoteSkinBlend"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _SourceSkin ("Source skin", 2D) = "white" {}
        _TargetSkin ("Target skin", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #include "UnitySprites.cginc"
            sampler2D _SourceSkin, _TargetSkin;
            float2 _TargetScale;
            float _SkinMix;

            float4 SampleSkin(sampler2D skin, float2 uv, float2 scale)
            {
                float2 coord = (uv - 0.5) * scale + 0.5;
                float4 color = tex2D(skin, saturate(coord));
                color.a *= all(coord >= 0.0) && all(coord < 1.0);
                color.rgb *= color.a;
                return color;
            }

            float4 frag(v2f input) : SV_Target
            {
                float4 source = SampleSkin(_SourceSkin, input.texcoord, float2(1, 1));
                float4 target = SampleSkin(_TargetSkin, input.texcoord, _TargetScale) * _SkinMix;
                float4 color = target + source * (1.0 - target.a);
                color.rgb *= input.color.rgb;
                return color * input.color.a;
            }
            ENDCG
        }
    }
}
