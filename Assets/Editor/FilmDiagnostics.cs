using System;
using System.IO;
using InfinityCreating.Play;
using InfinityCreating.View;
using UnityEditor;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    public static class FilmDiagnostics
    {
        public static void BuildValidated()
        {
            Run();
            BuildScript.Build();
        }

        // Compare real GPU output with a CPU evaluation of the extracted GLSL equations.
        public static void Run()
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n"
                + "0,0,linear,0,0,fx_underwater,-1\n"
                + "0,0,linear,0,1,fx_film,-1\n"
                + "4,0,linear,1,0,fx_film,-1\n", chart, 120);
            var on = ProxyPostProcessSettings.Sample(timeline, 500);
            var off = ProxyPostProcessSettings.Sample(timeline, 2500);
            Require(on.FilmEnabled && on.HasVisibleEffect && !on.HasMainEffect,
                "film alone must bypass the custom main shader");
            Require(!off.FilmEnabled && off.ChromaEnabled && !off.HasMainEffect, "film off leaves global chroma");
            var composite = new ProxyCompositeView();
            try
            {
                Require(composite.BeginFrame(timeline, 500, true, true)
                    && composite.FullSurfaceOnly, "capture without proxies");
                Require(composite.BeginFrame(timeline, 2500, true, true)
                    && composite.FullSurfaceOnly && !composite.PostProcess.FilmEnabled,
                    "film disable preserves global chroma capture");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(composite.CaptureTexture);
                UnityEngine.Object.DestroyImmediate(composite.CompositionTexture);
                composite.Dispose();
            }

            var shader = Shader.Find("InfinityCreating/FxFilm");
            Require(shader != null && shader.isSupported, "film shader support");
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                Require(message.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,
                    message.message);

            var noise = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            noise.LoadImage(File.ReadAllBytes("Content/Play/_filter_old_film_texture_0.png"));
            noise.wrapMode = TextureWrapMode.Repeat;
            noise.filterMode = FilterMode.Bilinear;
            var fallback = new SkinProvider(SkinProvider.Mode.Placeholder).FilmNoise();
            Require(fallback.width == 64 && fallback.height == 64
                && fallback.filterMode == FilterMode.Bilinear, "fallback noise format");
            var source = new Texture2D(1280, 720, TextureFormat.RGBA32, false, true);
            source.wrapMode = TextureWrapMode.Clamp;
            source.filterMode = FilterMode.Point;
            var pixels = new Color32[1280 * 720];
            for (int y = 0; y < 720; y++) for (int x = 0; x < 1280; x++)
                pixels[y * 1280 + x] = new Color(x / 1279f, y / 719f, 0.6f, 1f);
            source.SetPixels32(pixels);
            source.Apply();
            var material = new Material(shader);
            var target = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            target.Create();
            var readback = new Texture2D(1280, 720, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            float maxError = 0f;
            int samples = 0;
            try
            {
                material.SetTexture("_FilmNoise", noise);
                foreach (float time in new[] { 0f, 0.125f, 1f })
                {
                    float frameError = 0f;
                    string worst = "";
                    material.SetFloat("_FilmTime", time);
                    Graphics.Blit(source, target, material);
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    readback.Apply();
                    for (int y = 11; y < 720; y += 47) for (int x = 13; x < 1280; x += 53)
                    {
                        var uv = new Vector2((x + 0.5f) / 1280f, 1f - (y + 0.5f) / 720f);
                        var expected = Reference(source, noise, uv, time);
                        var actual = readback.GetPixel(x, y);
                        float error = Mathf.Max(Mathf.Abs(actual.r - expected.r),
                            Mathf.Abs(actual.g - expected.g), Mathf.Abs(actual.b - expected.b));
                        if (error > frameError) { frameError = error; worst = $"{x},{y} actual={actual} expected={expected}"; }
                        maxError = Mathf.Max(maxError, error);
                        samples++;
                    }
                    Debug.Log($"FILM GPU time={time} error={frameError} {worst}");
                }
                Require(maxError < 0.01f, "GPU/GLSL reference max error=" + maxError);
                Debug.Log($"[Infinity/Creating] FILM PASS samples={samples} maxError={maxError:F5} "
                    + "switch=PASS no-proxy=PASS bypass-main=PASS shader=PASS fallback=PASS");
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(readback);
                UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(noise);
            }
        }

        static Color Noise(Texture2D texture, Vector2 p)
        {
            var f = new Vector2(Mathf.Floor(p.x), Mathf.Floor(p.y));
            var s = p - f;
            s = new Vector2(s.x * s.x * (3f - 2f * s.x), s.y * s.y * (3f - 2f * s.y));
            // Sample texel centres explicitly: GetPixelBilinear's CPU UV convention
            // differs at the repeat seam from the GPU sampler.
            int x = ((int)f.x % 64 + 64) % 64;
            int y = ((int)f.y % 64 + 64) % 64;
            return Color.Lerp(Color.Lerp(texture.GetPixel(x, 63 - y),
                    texture.GetPixel((x + 1) % 64, 63 - y), s.x),
                Color.Lerp(texture.GetPixel(x, 63 - (y + 1) % 64),
                    texture.GetPixel((x + 1) % 64, 63 - (y + 1) % 64), s.x), s.y);
        }

        static Color Reference(Texture2D source, Texture2D texture, Vector2 uv, float time)
        {
            var offset = Noise(texture, uv * 0.1f + Vector2.one * (time * 4.25f));
            var coord = uv + new Vector2((offset.r - 0.5f) * 3f / 320f,
                (offset.g - 0.5f) * 3f / 180f);
            var nc = Vector2.Scale(coord, new Vector2(320f / 64f, 180f / 64f));
            var p = nc * 0.7f;
            float noise = 0f;
            for (int i = 0; i < 3; i++)
            {
                p = new Vector2(-0.7373688f * p.x - 0.6754904f * p.y,
                    0.6754904f * p.x - 0.7373688f * p.y) * 2.5f;
                noise += Noise(texture, p + Vector2.one * (time * 9f))[i];
            }
            var bc = nc.x * new Vector2(5f, 2f) / 0.1f + nc.y * new Vector2(0f, 0.006f)
                + new Vector2(-200f, 500f) * (time * 21.25f);
            float light = Mathf.Clamp01((noise - 0.25f) * 4f)
                * Mathf.Max(1f - Mathf.Exp(0.5f - noise - Noise(texture, bc).b * 11f), 0f)
                + (offset.b - 0.5f) * 0.1f;
            int sx = Mathf.Clamp(Mathf.FloorToInt(coord.x * 1280), 0, 1279);
            int sy = Mathf.Clamp(Mathf.FloorToInt((1f - coord.y) * 720), 0, 719);
            var colour = source.GetPixel(sx, sy) * light;
            return new Color(Mathf.Clamp01(colour.r), Mathf.Clamp01(colour.g),
                Mathf.Clamp01(colour.b), 1f);
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception("Film diagnostic failed: " + message);
        }
    }
}
