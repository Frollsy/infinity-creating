Shader "InfinityCreating/VspSprite"
{
    // Sprite shader for .vsp images. Carries the whole 2D transform in _ShearM so that
    // imgskewx_/imgskewy_ can be reproduced exactly: the Custom Gimmicks source builds
    //   x' = fsx*(cos - skewy*sin)*u + fsy*(skewx*cos - sin)*v
    //   y' = fsx*(sin + skewy*cos)*u + fsy*(skewx*sin + cos)*v
    // which is shear -> rotate -> scale and cannot be expressed as a Unity TRS transform.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShearM ("Shear Matrix", Vector) = (1,0,0,1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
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
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ShearM;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                float2 p = IN.vertex.xy;
                float2 transformed = float2(
                    _ShearM.x * p.x + _ShearM.y * p.y,
                    _ShearM.z * p.x + _ShearM.w * p.y);
                OUT.vertex = UnityObjectToClipPos(float4(transformed, IN.vertex.z, 1.0));
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                return tex2D(_MainTex, IN.texcoord) * IN.color;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
