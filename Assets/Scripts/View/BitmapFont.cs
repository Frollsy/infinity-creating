using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// The game's bitmap fonts (GameMaker sprite fonts), loaded from the mod's exported
    /// <c>fnt_*.png</c> sheet plus <c>glyphs_*.csv</c> metrics (char;x;y;w;h;advance;offset).
    ///
    /// Everything is drawn in the 320x180 GUI space; the caller passes a grid scale.
    /// </summary>
    public sealed class BitmapFont
    {
        struct Glyph
        {
            public float X, Y, W, H, Advance;
        }

        readonly Dictionary<char, Glyph> glyphs = new Dictionary<char, Glyph>();
        readonly Texture2D sheet;

        /// <summary>Line height taken from the first glyph (the sheets use a uniform box).</summary>
        public float LineHeight { get; private set; }

        public bool Valid => sheet != null && glyphs.Count > 0;
        public Texture2D Sheet => sheet;

        BitmapFont(Texture2D sheet) { this.sheet = sheet; }

        public static BitmapFont Load(string texturePath, string metricsPath, bool warnIfMissing = true)
        {
            Texture2D tex = null;
            string csv = null;
            try
            {
                if (File.Exists(texturePath) && File.Exists(metricsPath))
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    if (!tex.LoadImage(File.ReadAllBytes(texturePath), true))
                    {
                        Object.Destroy(tex);
                        tex = null;
                    }
                    else
                    {
                        csv = File.ReadAllText(metricsPath);
                    }
                }
            }
            catch (IOException ex)
            {
                Debug.LogWarning($"[Infinity/Creating] font load failed: {texturePath} / {metricsPath} ({ex.Message})");
            }

            if (tex == null || csv == null)
            {
                if (warnIfMissing)
                    Debug.LogWarning($"[Infinity/Creating] font missing: {texturePath} / {metricsPath}");
                return new BitmapFont(null);
            }

            var font = new BitmapFont(tex);
            var lines = csv.Split('\n');
            for (int i = 1; i < lines.Length; i++)   // line 0 is the font header
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                string[] p = line.Split(';');
                if (p.Length < 6) continue;
                if (!int.TryParse(p[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int code)) continue;

                var g = new Glyph
                {
                    X = Parse(p[1]), Y = Parse(p[2]), W = Parse(p[3]), H = Parse(p[4]), Advance = Parse(p[5]),
                };
                char c = (char)code;
                font.glyphs[c] = g;
                if (font.LineHeight < g.H) font.LineHeight = g.H;
            }
            return font;
        }

        static float Parse(string s)
        {
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v);
            return v;
        }

        /// <summary>
        /// Draws text with a vertical gradient (the original uses <c>draw_text_color</c> with
        /// #FF006E → #D800FF for the song name and #B200FF → #1F1FFF for the artist).
        /// Each glyph is sliced into thin horizontal bands so the tint can change per band.
        /// </summary>
        public void DrawGradient(string text, float x, float y, float grid, Color top, Color bottom,
            float originX = 0f, float maxWidth = 0f, int bands = 8)
        {
            if (!Valid || string.IsNullOrEmpty(text)) return;

            float penX = x;
            float limit = maxWidth > 0f ? x + maxWidth : float.MaxValue;

            foreach (char c in text)
            {
                if (!glyphs.TryGetValue(c, out var g)) continue;
                if (penX + g.W > limit) break;

                float bh = g.H / bands;
                for (int i = 0; i < bands; i++)
                {
                    float v = (i + 0.5f) / bands;
                    GUI.color = Color.Lerp(top, bottom, v);
                    var dest = new Rect(originX + penX * grid, (y + i * bh) * grid, g.W * grid, bh * grid);
                    var uv = new Rect(g.X / sheet.width,
                                      1f - (g.Y + (i + 1) * bh) / sheet.height,
                                      g.W / sheet.width,
                                      bh / sheet.height);
                    GUI.DrawTextureWithTexCoords(dest, sheet, uv, true);
                }
                penX += g.Advance;
            }
            GUI.color = Color.white;
        }

        public float Measure(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float w = 0f;
            foreach (char c in text) w += glyphs.TryGetValue(c, out var g) ? g.Advance : 0f;
            return w;
        }

        /// <summary>
        /// Returns the untrimmed glyph rectangle in the source sheet's bottom-left coordinates.
        /// Used by the world-space HUD sprite renderer; the IMGUI path retains its own UV math.
        /// </summary>
        public bool TryGetGlyph(char character, out Rect rect, out float advance, out float height)
        {
            rect = default;
            advance = 0f;
            height = 0f;
            if (!Valid || !glyphs.TryGetValue(character, out var glyph)) return false;
            rect = new Rect(glyph.X, sheet.height - glyph.Y - glyph.H, glyph.W, glyph.H);
            advance = glyph.Advance;
            height = glyph.H;
            return true;
        }

        /// <summary>Draws <paramref name="text"/> with its top-left at (x, y) in grid units.</summary>
        public void Draw(string text, float x, float y, float grid, Color color,
            float originX = 0f, float maxWidth = 0f)
        {
            if (!Valid || string.IsNullOrEmpty(text)) return;

            float penX = x;
            float limit = maxWidth > 0f ? x + maxWidth : float.MaxValue;
            GUI.color = color;

            foreach (char c in text)
            {
                if (!glyphs.TryGetValue(c, out var g)) continue;
                if (penX + g.W > limit) break;

                var dest = new Rect(originX + penX * grid, y * grid, g.W * grid, g.H * grid);
                var uv = new Rect(g.X / sheet.width, 1f - (g.Y + g.H) / sheet.height,
                                  g.W / sheet.width, g.H / sheet.height);
                GUI.DrawTextureWithTexCoords(dest, sheet, uv, true);
                penX += g.Advance;
            }
            GUI.color = Color.white;
        }
    }
}
