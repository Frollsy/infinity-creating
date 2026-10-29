Shader "InfinityCreating/BackgroundJacketMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Particle", 2D) = "white" {}
        _JacketTex ("Jacket Mask", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float3 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            sampler2D _JacketTex;
            fixed4 _Color;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                o.worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 particle = tex2D(_MainTex, i.texcoord) * i.color;
                float2 jacketUv = saturate(float2(i.worldPosition.x / 320.0, i.worldPosition.y / 180.0));
                fixed4 jacket = tex2D(_JacketTex, jacketUv);
                particle.rgb *= jacket.rgb;
                particle.a *= jacket.a;
                return particle;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
