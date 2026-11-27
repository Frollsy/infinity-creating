Shader "InfinityCreating/ProxyMask"
{
    Properties
    {
        _MainTex ("Proxy Capture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Overlay"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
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
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _ClipLeft;
            float _ClipRight;
            float _ClipTop;
            float _ClipBottom;
            float _FeatherLeft;
            float _FeatherRight;
            float _FeatherTop;
            float _FeatherBottom;
            float _WaveTime;
            float2 _WaveSpeed;
            float2 _WavePeriod;
            float2 _WaveAmp;
            float2 _Texel;
            float _Projective;
            float4 _SourceRect;
            float4 _ScreenBounds;
            float4 _InverseRow0;
            float4 _InverseRow1;
            float4 _InverseRow2;

            v2f vert(appdata_t input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.texcoord = input.texcoord;
                return output;
            }

            float Ramp(float distance, float feather)
            {
                return saturate(distance / max(feather, 0.0001));
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 surfaceUv;
                float2 sampleUv;
                if (_Projective > 0.5)
                {
                    float2 destinationUv = float2(input.texcoord.x, 1.0 - input.texcoord.y);
                    float2 screenUv = _ScreenBounds.xy + destinationUv * _ScreenBounds.zw;
                    float3 screenHomogeneous = float3(screenUv, 1.0);
                    float3 localHomogeneous = float3(
                        dot(_InverseRow0.xyz, screenHomogeneous),
                        dot(_InverseRow1.xyz, screenHomogeneous),
                        dot(_InverseRow2.xyz, screenHomogeneous));
                    if (abs(localHomogeneous.z) < 0.0000001) discard;
                    if (_Projective > 1.5 && localHomogeneous.z <= 0.0) discard;
                    surfaceUv = localHomogeneous.xy / localHomogeneous.z;
                    if (any(surfaceUv < 0.0) || any(surfaceUv > 1.0)) discard;
                }
                else
                {
                    surfaceUv = float2(input.texcoord.x, 1.0 - input.texcoord.y);
                }

                float maskAlpha =
                    Ramp(surfaceUv.x - _ClipLeft, _FeatherLeft) *
                    Ramp(1.0 - _ClipRight - surfaceUv.x, _FeatherRight) *
                    Ramp(surfaceUv.y - _ClipTop, _FeatherTop) *
                    Ramp(1.0 - _ClipBottom - surfaceUv.y, _FeatherBottom);

                float xPeriod = abs(_WavePeriod.x) < 0.0001 ? 0.0001 : _WavePeriod.x;
                float yPeriod = abs(_WavePeriod.y) < 0.0001 ? 0.0001 : _WavePeriod.y;
                float xWave = sin(_WaveTime * _WaveSpeed.x * 3.14159265
                    + 180.0 * 3.14159265 * surfaceUv.y / xPeriod) * _WaveAmp.x * _Texel.x;
                float yWave = cos(_WaveTime * _WaveSpeed.y * 3.14159265
                    + 180.0 * 3.14159265 * surfaceUv.x / yPeriod) * _WaveAmp.y * _Texel.y;
                if (_Projective > 0.5)
                {
                    float2 localTextureUv = float2(
                        surfaceUv.x + xWave, 1.0 - surfaceUv.y - yWave);
                    sampleUv = _SourceRect.xy + localTextureUv * _SourceRect.zw;
                }
                else
                {
                    sampleUv = input.texcoord + float2(xWave, -yWave);
                }

                fixed4 color = tex2D(_MainTex, sampleUv) * input.color * _Color;
                color.a *= maskAlpha;
                return color;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
