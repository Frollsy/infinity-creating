Shader "InfinityCreating/FxFilm"
{
    Properties
    {
        _MainTex ("Gameplay surface", 2D) = "black" {}
        _FilmNoise ("Old film noise", 2D) = "gray" {}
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
            float4 _MainTex_TexelSize;
            sampler2D _FilmNoise;
            float4 _FilmNoise_TexelSize;
            float _FilmTime;

            // Port of GameMaker's "Old Film" by Xor, _filter_old_film_shader.
            // scene_gameplay's FX_film uses saturation=1 and ring intensity=0.
            float4 NoiseSample(float2 p)
            {
                float2 f = floor(p);
                float2 s = p - f;
                s *= s * (3.0 - 2.0 * s);
                float2 uv = (f + s + 0.5) * _FilmNoise_TexelSize.xy;
                return tex2D(_FilmNoise, float2(uv.x, 1.0 - uv.y));
            }

            float NoiseFractal(float2 p)
            {
                float total = 0.0;
                [unroll] for (int i = 0; i < 3; i++)
                {
                    // GLSL p *= mat2(...): row vector times column-major matrix.
                    p = float2(-0.7373688 * p.x - 0.6754904 * p.y,
                                0.6754904 * p.x - 0.7373688 * p.y) * 2.5;
                    total += NoiseSample(p + _FilmTime * 9.0)[i];
                }
                return total;
            }

            float4 frag(v2f_img input) : SV_Target
            {
                // GameMaker time-modulates both Speed uniforms (factor 1.0).
                // Noise coordinates are top-down, as in the original application surface.
                float2 uv = float2(input.uv.x, 1.0 - input.uv.y);
                float3 offset = NoiseSample(uv * 0.1 + _FilmTime * 4.25).rgb - 0.5;
                // Original application_surface is 320x180. Keep its effect scale while
                // retaining i/c's higher resolution gameplay texture.
                float2 coord = uv + offset.xy * 3.0 / float2(320.0, 180.0);
                float4 colour = tex2D(_MainTex, float2(coord.x, 1.0 - coord.y));
                float2 noiseCoord = coord * float2(320.0, 180.0) * _FilmNoise_TexelSize.xy;
                float noise = NoiseFractal(noiseCoord * 0.7);
                float speck = saturate((noise - 0.25) * 4.0);
                float2 barCoord = noiseCoord.x * float2(5.0, 2.0) / 0.1
                    + noiseCoord.y * float2(0.0, 0.006);
                barCoord += float2(-200.0, 500.0) * (_FilmTime * 21.25);
                float bar = max(1.0 - exp(0.5 - noise - NoiseSample(barCoord).b * 11.0), 0.0);
                colour.rgb *= speck * bar + offset.b * 0.1;
                return colour;
            }
            ENDCG
        }
    }
    Fallback Off
}
