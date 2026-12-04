using InfinityCreating.Play;
using System.IO;
using UnityEngine;

namespace InfinityCreating.View
{
    // The menu uses the gameplay particle motion with fewer emissions and white-only art.
    public sealed class MenuAtmosphere
    {
        const int Width = 480;
        const int Height = 270;
        readonly Color32[] pixels = new Color32[Width * Height];
        Texture2D texture;
        Texture2D diamondDust;
        Color32[] diamondPixels;
        Material glass;
        float lastUpdate = float.NegativeInfinity;

        public void DrawBackground()
        {
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (Event.current.type != EventType.Repaint) return;
            if (texture == null)
            {
                texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            if (diamondPixels == null) LoadDiamondDust();
            float time = Time.unscaledTime;
            if (time - lastUpdate >= 1f / 30f)
            {
                lastUpdate = time;
                System.Array.Clear(pixels, 0, pixels.Length);
                double now = time * 1000.0 + 2000.0;
                long first = BackgroundParticleField.FirstLiveEmission(0, now);
                long last = BackgroundParticleField.LastStartedEmission(0, now);
                // Keep the same absolute emission group as the live window advances.
                // Starting at first would replace every surviving particle when first changes.
                long firstSelected = first + (3 - first % 3) % 3;
                for (long emission = firstSelected; emission <= last; emission += 3)
                {
                    if (!BackgroundParticleField.TrySample(0, now, emission, 0,
                            BackgroundParticleField.Weak, out var sample)) continue;
                    int cx = Mathf.RoundToInt(sample.X * Width / 320f);
                    int cy = Height - 1 - Mathf.RoundToInt(sample.Y * Height / 180f);
                    float fadeIn = Mathf.Clamp01(sample.AgeTicks / 12f);
                    float opacity = Mathf.Sqrt(sample.Alpha) * fadeIn;
                    for (int dy = 0; dy < 9; dy++)
                        for (int dx = 0; dx < 9; dx++)
                        {
                            int x = cx + dx - 4, y = cy + dy - 4;
                            if (x < 0 || x >= Width || y < 0 || y >= Height) continue;
                            byte sourceAlpha = diamondPixels[dy * 9 + dx].a;
                            byte alpha = (byte)Mathf.RoundToInt(sourceAlpha * opacity);
                            int index = y * Width + x;
                            if (alpha > pixels[index].a)
                                pixels[index] = new Color32(255, 255, 255, alpha);
                        }
                }
                texture.SetPixels32(pixels);
                texture.Apply(false);
            }
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), texture);
        }

        void LoadDiamondDust()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..",
                "Content", "Play", "particles", "pt_diamonddust_0.png"));
            if (File.Exists(path))
            {
                diamondDust = new Texture2D(9, 9, TextureFormat.RGBA32, false);
                if (diamondDust.LoadImage(File.ReadAllBytes(path), false)
                    && diamondDust.width == 9 && diamondDust.height == 9)
                    diamondPixels = diamondDust.GetPixels32();
            }
            if (diamondPixels != null) return;
            diamondPixels = new Color32[81];
            for (int y = 0; y < 9; y++) for (int x = 0; x < 9; x++)
            {
                int distance = Mathf.Abs(x - 4) + Mathf.Abs(y - 4);
                diamondPixels[y * 9 + x] = new Color32(255, 255, 255,
                    (byte)(distance == 4 ? 255 : 0));
            }
        }

        public void DrawGlass(Rect rect, bool focused, bool enabled, bool accent = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            float opacity = enabled ? 0.79f : 0.45f;
            var tint = accent ? new Color(0.09f, 0.19f, 0.26f, opacity)
                : new Color(0.11f, 0.13f, 0.16f, opacity);

            // No atmosphere behind the control (the pause overlay sits on top of the gameplay
            // frame, which has no sampled backdrop), so the glass becomes the same solid tint the
            // shader would have produced, plus the shared cyan focus edge.
            if (texture == null)
            {
                GUI.color = tint;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                if (focused)
                {
                    GUI.color = ModernUi.Cyan;
                    float w = Mathf.Max(1f, rect.height * 0.03f);
                    GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, w), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(rect.x, rect.yMax - w, rect.width, w), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(rect.x, rect.y, w, rect.height), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(rect.xMax - w, rect.y, w, rect.height), Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
                return;
            }

            if (glass == null)
            {
                var shader = Shader.Find("InfinityCreating/MenuGlass");
                if (shader != null) glass = new Material(shader) { name = "MenuGlass" };
            }
            if (glass == null) return;
            glass.SetVector("_GlassRect", new Vector4(rect.x / Screen.width,
                1f - rect.yMax / Screen.height, rect.width / Screen.width,
                rect.height / Screen.height));
            glass.SetVector("_GlassSize", new Vector2(rect.width, rect.height));
            glass.SetColor("_GlassTint", tint);
            glass.SetFloat("_GlassFocus", focused ? 1f : 0f);
            Graphics.DrawTexture(rect, texture, glass);
        }

        public void Dispose()
        {
            Object.Destroy(glass);
            Object.Destroy(texture);
            Object.Destroy(diamondDust);
        }
    }
}
