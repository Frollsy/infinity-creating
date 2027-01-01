Shader "InfinityCreating/ProxyPostProcess"
{
    Properties
    {
        _MainTex ("Composition", 2D) = "black" {}
        _NoiseTex ("Custom Gimmicks Noise", 2D) = "gray" {}
        _RamMode ("Use shader_ram_main", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 5.0
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _NoiseTex;
            float _RamMode;

            float _ShaderTime;
            float _Gray;
            float _Barrel;
            float _HorizontalDistortion;
            float _VerticalDistortion;
            float _FishEye;
            float _Vignette;
            float _Bloom;
            float _AberrationX;
            float _AberrationY;
            float _BarrelAberrationX;
            float _BarrelAberrationY;
            float _Glitch;
            float _GlitchOffset;
            float _NoiseDisplacement;
            float _ColoriseEnabled;
            float _ColoriseIntensity;
            float4 _ColoriseTint;
            float _HueEnabled;
            float _HueShift;
            float _HueSaturation;
            float _RedEnabled;
            float _RedIntensity;
            float4 _RedTint;
            float2 _Move;
            float _FxInv;
            float3 _Sin;
            float3 _Cos;
            float3 _Tan;
            float4 _Twist1;
            float4 _Twist2;
            float4 _Twist3;
            float4 _Twist4;

            static const float PI = 3.14159265;
            static const float BarrelIterations = 10.0;
            static const float BarreAmp = 0.5;
            static const float BarrelDiff = 0.5;
            static const float BlurSize = 4.0 / 512.0;
            static const float2 Resolution = float2(320.0, 180.0);

            v2f vert(appdata_t input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                return output;
            }

            float GrayValue(float3 rgb)
            {
                return dot(rgb, float3(0.299, 0.587, 0.114));
            }

            float4 ApplyColorise(float4 source)
            {
                if (_ColoriseEnabled < 0.5
                    || abs(_ColoriseIntensity) <= 0.00001)
                    return source;

                float tintLuma = GrayValue(_ColoriseTint.rgb);
                float sourceLuma = GrayValue(source.rgb);
                float4 mapped;
                if (sourceLuma < tintLuma)
                {
                    float amount = tintLuma > 0.00001
                        ? sourceLuma / tintLuma : 0.0;
                    mapped = lerp(float4(0.0, 0.0, 0.0, 1.0),
                        float4(_ColoriseTint.rgb, 1.0), saturate(amount));
                }
                else if (sourceLuma < 1.0)
                {
                    float denominator = max(0.00001, 1.0 - tintLuma);
                    mapped = lerp(float4(_ColoriseTint.rgb, 1.0),
                        float4(1.0, 1.0, 1.0, 1.0),
                        saturate((sourceLuma - tintLuma) / denominator));
                }
                else
                {
                    mapped = float4(1.0, 1.0, 1.0, 1.0);
                }
                mapped.a = source.a;
                return source + (_ColoriseIntensity * (mapped - source));
            }

            float4 ApplyHue(float4 source)
            {
                if (_HueEnabled < 0.5)
                    return source;
                float y = dot(source.rgb, float3(0.299, 0.587, 0.114));
                float i = dot(source.rgb, float3(0.596, -0.275, -0.321));
                float q = dot(source.rgb, float3(0.212, -0.523, 0.311));
                float angle = _HueShift * 6.283185;
                float cosine = cos(angle);
                float sine = sin(angle);
                float rotatedI = (i * cosine - q * sine) * _HueSaturation;
                float rotatedQ = (i * sine + q * cosine) * _HueSaturation;
                source.rgb = float3(
                    y + 0.956 * rotatedI + 0.621 * rotatedQ,
                    y - 0.272 * rotatedI - 0.647 * rotatedQ,
                    y - 1.107 * rotatedI + 1.704 * rotatedQ);
                return source;
            }

            float4 SampleBase(float2 uv)
            {
                float4 source = ApplyColorise(tex2D(_MainTex, uv));
                if (_RedEnabled < 0.5 || _RedIntensity <= 0.0)
                    return ApplyHue(source);

                float tintLuma = GrayValue(_RedTint.rgb);
                float sourceLuma = GrayValue(source.rgb);
                float4 mapped;
                if (sourceLuma < tintLuma)
                {
                    float amount = tintLuma > 0.00001
                        ? sourceLuma / tintLuma : 0.0;
                    mapped = lerp(float4(0.0, 0.0, 0.0, 1.0),
                        float4(_RedTint.rgb, 1.0), saturate(amount));
                }
                else if (sourceLuma < 1.0)
                {
                    float denominator = max(0.00001, 1.0 - tintLuma);
                    mapped = lerp(float4(_RedTint.rgb, 1.0),
                        float4(1.0, 1.0, 1.0, 1.0),
                        saturate((sourceLuma - tintLuma) / denominator));
                }
                else
                {
                    mapped = float4(1.0, 1.0, 1.0, 1.0);
                }
                mapped.a = source.a;
                source = lerp(source, mapped, saturate(_RedIntensity));
                return ApplyHue(source);
            }

            float RandomValue(float2 coordinate)
            {
                return frac(sin(dot(coordinate, float2(12.9898, 78.233))) * 43758.5453);
            }

            float FractSin(float value)
            {
                return frac(127.461 * sin(228.671 * value));
            }

            float Lofi(float value, float size)
            {
                return floor(value / max(size, 0.000001)) * size;
            }

            float3 SampleBarrel(float amplitude, float2 uv)
            {
                float corner = length(float2(0.5, 0.5));
                float angle = min(3.0 * sqrt(max(amplitude, 0.0)), corner * PI);
                float zoom = corner / (tan(corner * angle) + corner);
                float2 p = saturate(
                    (uv + normalize(uv - 0.5) * tan(length(uv - 0.5) * angle)) * zoom
                    + 0.5 * (1.0 - zoom));

                float3 plain = SampleBase(p).rgb;
                if (abs(_BarrelAberrationX) < 0.00001 && abs(_BarrelAberrationY) < 0.00001)
                    return plain;

                float2 aberration = float2(_BarrelAberrationX, _BarrelAberrationY) * 0.02;
                return float3(
                    SampleBase(p + aberration).r,
                    SampleBase(p).g,
                    SampleBase(p - aberration).b);
            }

            float4 Aberration(float2 uv)
            {
                if (abs(_AberrationX) < 0.00001 && abs(_AberrationY) < 0.00001)
                    return 0.0;
                float2 offset = float2(_AberrationX, _AberrationY) * 0.02;
                float3 center = SampleBase(frac(uv)).rgb;
                float r = SampleBase(frac(uv + offset)).r;
                float g = SampleBase(frac(uv)).g;
                float b = SampleBase(frac(uv - offset)).b;
                return float4(float3(r, g, b) - center, 1.0);
            }

            float2 CustomDeform(float2 uv)
            {
                float2 sum = 0.0;
                float p = 1.0;
                if (abs(_Glitch) > 0.00001)
                {
                    [unroll]
                    for (int i = 0; i < 4; i++)
                    {
                        p *= 0.4;
                        float2 v = float2(0.0, Lofi(uv.y, 0.2 * p));
                        float offset = FractSin(v.y);
                        v.x = Lofi(uv.x + offset, p) - offset;
                        float4 noise = tex2D(_NoiseTex,
                            frac(v + 0.1 * (_ShaderTime + _GlitchOffset)));
                        sum += lerp(1.0 - _Glitch, 1.0, p) < noise.z
                            ? (noise.xy - 0.5) * p
                            : 0.0;
                    }
                }
                if (abs(_NoiseDisplacement) > 0.00001)
                {
                    float n = tex2D(_NoiseTex,
                        float2(uv.y, frac(0.2 * _ShaderTime))).x - 0.5;
                    sum.x += _NoiseDisplacement * n;
                }
                return sum;
            }

            float4 BloomPass(float2 originalUv)
            {
                if (abs(_Bloom) < 0.00001) return 0.0;
                float4 sum = 0.0;
                sum += SampleBase(originalUv + float2(-4.0 * BlurSize, 0)) * 0.05;
                sum += SampleBase(originalUv + float2(-3.0 * BlurSize, 0)) * 0.09;
                sum += SampleBase(originalUv + float2(-2.0 * BlurSize, 0)) * 0.12;
                sum += SampleBase(originalUv + float2(-1.0 * BlurSize, 0)) * 0.15;
                sum += SampleBase(originalUv) * 0.16;
                sum += SampleBase(originalUv + float2(1.0 * BlurSize, 0)) * 0.15;
                sum += SampleBase(originalUv + float2(2.0 * BlurSize, 0)) * 0.12;
                sum += SampleBase(originalUv + float2(3.0 * BlurSize, 0)) * 0.09;
                sum += SampleBase(originalUv + float2(4.0 * BlurSize, 0)) * 0.05;
                sum += SampleBase(originalUv + float2(0, -2.0 * BlurSize)) * 0.12;
                sum += SampleBase(originalUv + float2(0, -1.0 * BlurSize)) * 0.15;
                sum += SampleBase(originalUv) * 0.16;
                sum += SampleBase(originalUv + float2(0, 1.0 * BlurSize)) * 0.15;
                sum += SampleBase(originalUv + float2(0, 2.0 * BlurSize)) * 0.12;
                return sum;
            }

            float4 CustomMain(float2 originalUv)
            {
                float2 screenUv = originalUv;
                float2 origin1 = float2(_Twist1.x, 1.0 - _Twist1.y);
                float2 point1 = screenUv - origin1;
                float radius1 = length(point1);
                float maximum1 = max(_Twist1.w, 0.0001);
                float base1 = atan2(point1.y, point1.x);
                float twist1 = _Twist1.z * 0.05 / max(radius1 * radius1, 0.000001);
                float angle1 = lerp(base1 + twist1, base1, saturate(radius1 / maximum1));
                float2 spiral1 = radius1 * float2(cos(angle1), sin(angle1)) + origin1;
                screenUv = radius1 <= maximum1 ? spiral1 : point1 + origin1;

                float2 origin2 = float2(_Twist2.x, 1.0 - _Twist2.y);
                float2 point2 = screenUv - origin2;
                float radius2 = length(point2);
                float maximum2 = max(_Twist2.w, 0.0001);
                float base2 = atan2(point2.y, point2.x);
                float twist2 = _Twist2.z * 0.05 / max(radius2 * radius2, 0.000001);
                float angle2 = lerp(base2 + twist2, base2, saturate(radius2 / maximum2));
                float2 spiral2 = radius2 * float2(cos(angle2), sin(angle2)) + origin2;
                screenUv = radius2 <= maximum2 ? spiral2 : point2 + origin2;

                float2 origin3 = float2(_Twist3.x, 1.0 - _Twist3.y);
                float2 point3 = screenUv - origin3;
                float radius3 = length(point3);
                float maximum3 = max(_Twist3.w, 0.0001);
                float base3 = atan2(point3.y, point3.x);
                float twist3 = _Twist3.z * 0.05 / max(radius3 * radius3, 0.000001);
                float angle3 = lerp(base3 + twist3, base3, saturate(radius3 / maximum3));
                float2 spiral3 = radius3 * float2(cos(angle3), sin(angle3)) + origin3;
                screenUv = radius3 <= maximum3 ? spiral3 : point3 + origin3;

                float2 origin4 = float2(_Twist4.x, 1.0 - _Twist4.y);
                float2 point4 = screenUv - origin4;
                float radius4 = length(point4);
                float maximum4 = max(_Twist4.w, 0.0001);
                float base4 = atan2(point4.y, point4.x);
                float twist4 = _Twist4.z * 0.05 / max(radius4 * radius4, 0.000001);
                float angle4 = lerp(base4 + twist4, base4, saturate(radius4 / maximum4));
                float2 spiral4 = radius4 * float2(cos(angle4), sin(angle4)) + origin4;
                screenUv = radius4 <= maximum4 ? spiral4 : point4 + origin4;
                screenUv += CustomDeform(screenUv);

                if (_Sin.y != 0.0)
                    screenUv.x += _Sin.x
                        * sin(8.0 * (1.0 - screenUv.y) / _Sin.y + _Sin.z * PI * 2.0) * 0.06;
                if (_Cos.y != 0.0)
                    screenUv.y += _Cos.x
                        * cos(8.0 * screenUv.x / _Cos.y + _Cos.z * PI * 2.0) * 0.06;
                if (_Tan.y != 0.0)
                    screenUv.x += _Tan.x
                        * tan(8.0 * (1.0 - screenUv.y) / _Tan.y + _Tan.z * PI * 2.0) * 0.06;

                screenUv.x += -_HorizontalDistortion * 0.5
                    + RandomValue(float2(screenUv.y, _ShaderTime)) * _HorizontalDistortion;
                screenUv.y += -_VerticalDistortion * 0.5
                    + RandomValue(float2(screenUv.x, _ShaderTime)) * _VerticalDistortion;

                screenUv -= 0.5;
                screenUv *= 1.0 - _FishEye * 0.5;
                float radius = length(screenUv);
                screenUv *= 1.0 + radius * _FishEye;
                screenUv += 0.5;
                screenUv = clamp(screenUv, 1.0 / Resolution, (Resolution - 1.0) / Resolution);
                screenUv = frac(screenUv + _Move);

                float3 color = 0.0;
                [unroll]
                for (int i = 0; i < 10; i++)
                {
                    float fi = (i + 0.5) / BarrelIterations;
                    float3 wide = saturate(float3(
                        1.0 - 3.0 * abs(1.0 / 6.0 - fi),
                        1.0 - 3.0 * abs(0.5 - fi),
                        1.0 - 3.0 * abs(5.0 / 6.0 - fi))) / BarrelIterations * 4.0;
                    float3 even = 1.0 / BarrelIterations;
                    color += lerp(even, wide, smoothstep(0.0, 0.2, max(_Barrel, 0.0)))
                        * SampleBarrel(BarreAmp * max(_Barrel, 0.0)
                            + BarrelDiff * max(_Barrel, 0.0) * fi, screenUv);
                }

                color = lerp(color, GrayValue(color).xxx, _Gray);
                float2 frag = screenUv * Resolution;
                float len = length(frag - Resolution * 0.5) / Resolution.x;
                color -= _Vignette * float3(0.1, 0.3, 0.3) * len;
                color = lerp(color, float3(
                    smoothstep(0.0, 1.0, color.x),
                    smoothstep(0.2, 0.8, color.y),
                    smoothstep(-0.1, 1.1, color.z)), _Vignette);

                float4 sum = BloomPass(originalUv);
                float4 aberration = Aberration(screenUv);
                float4 output = sum * _Bloom * 0.7 + float4(color, 1.0) + aberration;
                output.rgb = lerp(output.rgb, 1.0 - output.rgb, _FxInv);
                return output;
            }

            float4 RamMain(float2 originalUv)
            {
                float2 screenUv = originalUv;
                float2 origin1 = float2(_Twist1.x, 1.0 - _Twist1.y);
                float2 point1 = screenUv - origin1;
                float radius1 = length(point1);
                float maximum1 = max(_Twist1.w, 0.0001);
                float base1 = atan2(point1.y, point1.x);
                float twist1 = _Twist1.z * 0.05 / max(radius1 * radius1, 0.000001);
                float angle1 = lerp(base1 + twist1, base1, saturate(radius1 / maximum1));
                float2 spiral1 = radius1 * float2(cos(angle1), sin(angle1)) + origin1;
                screenUv = radius1 <= maximum1 ? spiral1 : point1 + origin1;

                float2 origin2 = float2(_Twist2.x, 1.0 - _Twist2.y);
                float2 point2 = screenUv - origin2;
                float radius2 = length(point2);
                float maximum2 = max(_Twist2.w, 0.0001);
                float base2 = atan2(point2.y, point2.x);
                float twist2 = _Twist2.z * 0.05 / max(radius2 * radius2, 0.000001);
                float angle2 = lerp(base2 + twist2, base2, saturate(radius2 / maximum2));
                float2 spiral2 = radius2 * float2(cos(angle2), sin(angle2)) + origin2;
                screenUv = radius2 <= maximum2 ? spiral2 : point2 + origin2;

                float2 origin3 = float2(_Twist3.x, 1.0 - _Twist3.y);
                float2 point3 = screenUv - origin3;
                float radius3 = length(point3);
                float maximum3 = max(_Twist3.w, 0.0001);
                float base3 = atan2(point3.y, point3.x);
                float twist3 = _Twist3.z * 0.05 / max(radius3 * radius3, 0.000001);
                float angle3 = lerp(base3 + twist3, base3, saturate(radius3 / maximum3));
                float2 spiral3 = radius3 * float2(cos(angle3), sin(angle3)) + origin3;
                screenUv = radius3 <= maximum3 ? spiral3 : point3 + origin3;

                float2 origin4 = float2(_Twist4.x, 1.0 - _Twist4.y);
                float2 point4 = screenUv - origin4;
                float radius4 = length(point4);
                float maximum4 = max(_Twist4.w, 0.0001);
                float base4 = atan2(point4.y, point4.x);
                float twist4 = _Twist4.z * 0.05 / max(radius4 * radius4, 0.000001);
                float angle4 = lerp(base4 + twist4, base4, saturate(radius4 / maximum4));
                float2 spiral4 = radius4 * float2(cos(angle4), sin(angle4)) + origin4;
                screenUv = radius4 <= maximum4 ? spiral4 : point4 + origin4;
                float2 deform = CustomDeform(screenUv);

                if (abs(_Sin.y) > 0.00001)
                    screenUv.x += _Sin.x
                        * sin(8.0 * (1.0 - screenUv.y) / _Sin.y + _Sin.z * PI * 2.0) * 0.06;
                if (abs(_Cos.y) > 0.00001)
                    screenUv.y += _Cos.x
                        * cos(8.0 * screenUv.x / _Cos.y + _Cos.z * PI * 2.0) * 0.06;
                if (abs(_Tan.y) > 0.00001)
                    screenUv.x += _Tan.x
                        * tan(8.0 * (1.0 - screenUv.y) / _Tan.y + _Tan.z * PI * 2.0) * 0.06;

                screenUv -= 0.5;
                screenUv *= 1.0 - _FishEye * 0.5;
                float radius = length(screenUv);
                screenUv *= 1.0 + radius * _FishEye;
                screenUv += 0.5;
                screenUv += _Move;
                if (screenUv.x < 0.0 || screenUv.y < 0.0) discard;

                float3 color = float3(
                    SampleBase(frac(screenUv + 0.6 * deform)).r,
                    SampleBase(frac(screenUv + 0.8 * deform)).g,
                    SampleBase(frac(screenUv + deform)).b);
                float2 frag = screenUv * Resolution;
                float len = length(frag - Resolution * 0.5) / Resolution.x;
                color -= _Vignette * float3(0.1, 0.3, 0.3) * 10.0 * pow(max(len, 0.0), 2.0);
                color = lerp(color, float3(
                    smoothstep(0.0, 1.0, color.x),
                    smoothstep(0.2, 0.8, color.y),
                    smoothstep(-0.1, 1.1, color.z)), _Vignette * 0.2);
                color = lerp(color, GrayValue(color).xxx, _Gray);
                float4 sum = BloomPass(originalUv);
                return sum * _Bloom * 0.7 + float4(color, 1.0);
            }

            float4 frag(v2f input) : SV_Target
            {
                if (_RamMode > 0.5) return RamMain(input.uv);
                return CustomMain(input.uv);
            }
            ENDCG
        }
    }
    Fallback Off
}
