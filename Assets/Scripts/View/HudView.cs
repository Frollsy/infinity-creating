using System;
using System.IO;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>Everything the HUD needs for one frame; a plain snapshot so the HUD never reaches into gameplay.</summary>
    public struct HudState
    {
        public string Title;
        public string Difficulty;
        public string Folder;
        public string Artist;
        public int DifficultyBadge;        // 0=OPENING 1=MIDDLE 2=FINALE 3=ENCORE 4=SHATTER 5=backstage
        public int DifficultyNumberFrame;  // sp_newdifficultynumbers frame (0..27)
        public double NowMs;
        public double DurationMs;
        public bool Autoplay;
        public double Score;
        public double Accuracy;
        public int Combo;
        public int MaxCombo;
        public int NoteSpeed;
        public double TimingOffsetMs;
        public double VisualOffsetMs;
        public int Acrit, Crit, Great, Good, Miss, NoteCount;
        public float UiAlpha;
        public float ChromeAlpha;
        public float ComboAlpha;
        public bool HideCombo;

        /// <summary>Judgement index 0..4 (-1 = none), how long ago it happened, and its art (may be null).</summary>
        public int Judge;
        public double JudgeAgeMs;
        public Texture2D JudgeTexture;
    }

    /// <summary>
    /// The gameplay HUD. Deliberately dumb: it only formats a <see cref="HudState"/>.
    /// Lives outside the playfield render path so the gimmick layer (which captures the playfield)
    /// can never drag the HUD along with it.
    /// </summary>
    public sealed class HudView
    {
        // o_combodisplay uses sp_combofont_newer at 32px with separation -7.
        // Every exported digit has a 15px trimmed image, so its advance is 15 - 7 = 8px.
        // GameMaker's string_width includes that separation after the final glyph too
        // (KuroakiGmk's GameUiRenderer.Measure returns the final pen position).
        const float ComboAdvance = 8f;
        const float ComboInkWidth = 15f;
        const float ComboDustPadding = 6f;

        /// <summary>Art source (judgement word + combo numerals). Null = procedural fallback.</summary>
        public SkinProvider Skin { get; set; }
        public string ContentRoot { get; set; }

        /// <summary>The autoplay badge has its own original draw path and ignores uialpha.</summary>
        public static float AutoplayIndicatorAlpha(in HudState state)
            => state.Autoplay ? 1f : 0f;

        BitmapFont credits;   // fnt_credits: the score numerals
        BitmapFont body;      // default_font (fnt_monacovs): song / artist
        int cachedScore = int.MinValue;
        string scoreText = "0";
        int cachedCombo = int.MinValue;
        string comboText = string.Empty;
        string cachedTitle;
        string cachedArtist;
        string bottomInfoText = string.Empty;
        GUIStyle scoreFallback;
        GUIStyle bodyFallback;
        GUIStyle judgeFallback;

        void EnsureFonts()
        {
            if (credits != null) return;
            string fonts = ResolveFontsDirectory(ContentRoot);
            bool warnMissing = Directory.Exists(fonts);
            credits = BitmapFont.Load(Path.Combine(fonts, "fnt_credits.png"),
                Path.Combine(fonts, "fnt_credits.txt"), warnMissing);
            body = BitmapFont.Load(Path.Combine(fonts, "fnt_monacovs.png"),
                Path.Combine(fonts, "fnt_monacovs.txt"), warnMissing);
        }

        /// <summary>
        /// Accepts either the game root or the Content root. Game assigns the latter, while tests
        /// and older callers may still pass the former.
        /// </summary>
        public static string ResolveFontsDirectory(string contentRoot)
        {
            string root = string.IsNullOrEmpty(contentRoot)
                ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Content"))
                : contentRoot;
            string direct = Path.Combine(root, "Fonts");
            if (Directory.Exists(direct)) return direct;
            return Path.Combine(root, "Content", "Fonts");
        }

        public void Draw(in HudState s)
        {
            if (s.UiAlpha > 0f && s.ChromeAlpha > 0f) DrawChrome(in s);
            DrawAutoplay(in s);
            if (!s.HideCombo) DrawJudgement(in s);
        }

        /// <summary>Draws only the Draw-GUI portion retained above proxy post-processing.</summary>
        public void DrawFixed(in HudState s)
        {
            if (!s.HideCombo) DrawJudgement(in s);
        }

        /// <summary>
        /// The four corners of the 2024 HUD, in the original's coordinates (cc_Draw_0):
        /// overlay sprite at 0,0; score window at (259,2) with the number centred at 290;
        /// song/artist at (3,168); difficulty badge at (274,167) + level at (277,170) + numerals at (300,169).
        /// </summary>
        void DrawChrome(in HudState s)
        {
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            float ui = Mathf.Clamp01(s.UiAlpha) * Mathf.Clamp01(s.ChromeAlpha);

            GUI.color = new Color(1f, 1f, 1f, ui);

            var overlay = Skin != null ? Skin.HudOverlay() : null;
            if (overlay != null)
                GUI.DrawTexture(Grid(0f, 0f, 320f, 180f, g, ox), overlay, ScaleMode.StretchToFill, true);

            // ---- top right: score window + ex window
            var scoreBox = Skin != null ? Skin.ScoreBox(0) : null;
            if (scoreBox != null)
                GUI.DrawTexture(Grid(259f, 2f, 61f, 15f, g, ox), scoreBox, ScaleMode.StretchToFill, true);

            GUI.color = new Color(1f, 1f, 1f, ui);
            EnsureFonts();
            int scoreValue = (int)s.Score;
            if (scoreValue != cachedScore)
            {
                cachedScore = scoreValue;
                scoreText = scoreValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            if (credits.Valid)
            {
                credits.Draw(scoreText, 290f - credits.Measure(scoreText) * 0.5f, 1f, g,
                    new Color(1f, 1f, 1f, ui), ox);
            }
            else
            {
                var st = FallbackStyle(ref scoreFallback, Mathf.RoundToInt(9f * g),
                    TextAnchor.MiddleCenter, FontStyle.Bold);
                GUI.Label(Grid(259f, 1f, 61f, 16f, g, ox), scoreText, st);
            }

            // ---- bottom left: song name / artist, in the game's own font
            // cc_Draw_0: draw_text_color(3, 168, name, #FF006E, #FF006E, #D800FF, #D800FF)
            //            draw_text_color(..., artist, #B200FF, #B200FF, #1F1FFF, #1F1FFF)
            string name = s.Title ?? string.Empty;
            string artist = s.Artist ?? string.Empty;
            if (!string.Equals(cachedTitle, name, StringComparison.Ordinal) ||
                !string.Equals(cachedArtist, artist, StringComparison.Ordinal))
            {
                cachedTitle = name;
                cachedArtist = artist;
                bottomInfoText = name + " / " + artist;
            }
            if (body.Valid)
            {
                float nameW = body.Measure(name);
                float maxW = 300f;
                const float songY = 166f;   // glyph box top; the ink lands on the info bar
                body.DrawGradient(name, 3f, songY, g,
                    new Color(1f, 0f, 0x6E / 255f, ui),
                    new Color(0xD8 / 255f, 0f, 1f, ui), ox, maxW);
                body.DrawGradient("/", 3f + nameW + 2f, songY, g,
                    new Color(1f, 1f, 1f, ui), new Color(1f, 1f, 1f, ui), ox, maxW);
                body.DrawGradient(artist, 3f + nameW + 8f, songY, g,
                    new Color(0xB2 / 255f, 0f, 1f, ui),
                    new Color(0x1F / 255f, 0x1F / 255f, 1f, ui), ox, maxW);
            }
            else
            {
                var st = FallbackStyle(ref bodyFallback, Mathf.RoundToInt(7f * g),
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                GUI.Label(Grid(3f, 165f, 264f, 13f, g, ox), bottomInfoText, st);
            }
            GUI.color = new Color(1f, 1f, 1f, ui);

            // ---- bottom right: difficulty ribbon + "Level" + numerals
            GUI.color = new Color(1f, 1f, 1f, ui);
            var badge = Skin != null ? Skin.DifficultyBadge(s.DifficultyBadge) : null;
            if (badge != null)
                GUI.DrawTexture(Grid(274f, 167f, 44f, 11f, g, ox), badge, ScaleMode.StretchToFill, true);

            var level = Skin != null ? Skin.LevelLabel() : null;
            if (level != null)
                GUI.DrawTexture(Grid(277f, 170f, 20f, 5f, g, ox), level, ScaleMode.StretchToFill, true);

            var numbers = Skin != null ? Skin.DifficultyNumber(s.DifficultyNumberFrame) : null;
            if (numbers != null)
                GUI.DrawTexture(Grid(300f, 169f, 14f, 6f, g, ox), numbers, ScaleMode.StretchToFill, true);

            GUI.color = new Color(1f, 1f, 1f, ui);
        }

        void DrawAutoplay(in HudState s)
        {
            if (!s.Autoplay) return;
            // cc_Draw_64 draws this indicator outside the mod_uialpha-gated HUD body.
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            var fc = Skin != null ? Skin.FcBadge(2) : null;
            if (fc == null) return;
            float alpha = AutoplayIndicatorAlpha(in s);
            if (alpha <= 0f) return;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(Grid(311f, 32f, 7f, 13f, g, ox), fc,
                ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        /// <summary>
        /// The game's judgement/combo pair, both drawn in 320x180 GUI space:
        /// <c>o_combodisplay</c> renders the combo with the sprite font <c>sp_combofont_newer</c>
        /// (32px glyphs, separation -7) and <c>o_judgement_ingame</c> renders the outlined judgement
        /// art, which pops from 1.125 to 1 over 0.5s after every hit.
        /// </summary>
        void DrawJudgement(in HudState s)
        {
            if (s.Judge < 0) return;

            // everything below is expressed in the game's 320x180 GUI units and converted once here
            float g = Screen.height / 180f;                       // one original pixel in screen px
            float ox = (Screen.width - 320f * g) * 0.5f;          // playfield origin (letterboxed)
            float ui = Mathf.Clamp01(s.ComboAlpha);

            // ---- judgement art, centred at (160, 28); pops 1.125 -> 1 over 0.5s
            float pop = 1f + 0.125f * Mathf.Clamp01(1f - (float)(s.JudgeAgeMs / 500.0));
            if (s.JudgeTexture != null)
            {
                float w = s.JudgeTexture.width * pop;
                float h = s.JudgeTexture.height * pop;
                GUI.color = new Color(1f, 1f, 1f, ui);
                GUI.DrawTexture(Grid(160f - w * 0.5f, 28f - h * 0.5f, w, h, g, ox), s.JudgeTexture,
                    ScaleMode.StretchToFill, true);
            }
            else
            {
                GUI.color = JudgeColor(s.Judge, ui);
                var style = FallbackStyle(ref judgeFallback, Mathf.RoundToInt(9f * g),
                    TextAnchor.MiddleCenter, FontStyle.Bold);
                GUI.Label(Grid(0f, 20f, 320f, 16f, g, ox), JudgeText(s.Judge), style);
            }

            // ---- combo: sprite font above the art
            if (s.Combo > 0 && Skin != null)
            {
                // font_add_sprite(sp_combofont_newer, 32, prop: true, sep: -7)
                //   canvas 32x32, ink x 10..25 / y 8..24 -> advance = 15 + (-7) = 8 (digits overlap)
                const float inkX = 10f, inkY = 8f, glyph = 32f;
                if (s.Combo != cachedCombo)
                {
                    cachedCombo = s.Combo;
                    comboText = s.Combo.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                string text = comboText;
                float total = (text.Length - 1) * ComboAdvance + ComboInkWidth;

                // o_combodisplay: CreateUiTween(..., "y", EaseOutQuint, ystart + 3, ystart)
                // i.e. the badge starts 3px LOWER and rises into place
                float t = Mathf.Clamp01((float)(s.JudgeAgeMs / 500.0));
                float bounce = 3f * (1f - Mathf.Sqrt(t));
                float x0 = 160f - total * 0.5f;
                float y0 = 6f + bounce;                            // ink top (4 = 8 - 4, tuned against the original)

                GUI.color = new Color(1f, 1f, 1f, ui);
                for (int i = 0; i < text.Length; i++)
                {
                    var tex = Skin.ComboGlyph(text[i]);
                    if (tex == null) continue;
                    GUI.DrawTexture(Grid(x0 + i * ComboAdvance - inkX, y0 - inkY, glyph, glyph, g, ox), tex,
                        ScaleMode.StretchToFill, true);
                }
            }
            GUI.color = Color.white;
        }

        /// <summary>
        /// o_combodisplay's particle origin is <c>160 ± (string_width(combo_text) / 2 + 6)</c>.
        /// Returns zero when this HUD would not display a combo number.
        /// </summary>
        public float ComboHalfWidth(int combo)
        {
            if (combo <= 0 || Skin == null) return 0f;
            return ComboDustOffset(combo);
        }

        /// <summary>
        /// The unclamped GameMaker string-width calculation used by the particle system.
        /// Kept separate from the visual ink bounds because the trailing glyph separation still
        /// contributes to <c>string_width</c>.
        /// </summary>
        public static float ComboDustOffset(int combo)
        {
            if (combo <= 0) return 0f;
            int digits = combo.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
            return digits * ComboAdvance * 0.5f + ComboDustPadding;
        }

        static string JudgeText(int j)
        {
            switch (j)
            {
                case 0: return "ACRIT";
                case 1: return "CRIT";
                case 2: return "GREAT";
                case 3: return "GOOD";
                default: return "MISS";
            }
        }

        static Color JudgeColor(int j, float a)
        {
            switch (j)
            {
                case 0: return new Color(1f, 1f, 1f, a);
                case 1: return new Color(0.85f, 0.92f, 1f, a);
                case 2: return new Color(0.55f, 0.95f, 0.75f, a);
                case 3: return new Color(1f, 0.85f, 0.45f, a);
                default: return new Color(1f, 0.42f, 0.45f, a);
            }
        }

        static Rect Grid(float x, float y, float width, float height, float grid, float originX)
        {
            return new Rect(originX + x * grid, y * grid, width * grid, height * grid);
        }

        static GUIStyle FallbackStyle(ref GUIStyle style, int fontSize, TextAnchor alignment,
            FontStyle fontStyle)
        {
            if (style != null && style.fontSize == fontSize && style.alignment == alignment &&
                style.fontStyle == fontStyle)
                return style;
            style = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = alignment,
                fontStyle = fontStyle,
            };
            return style;
        }
    }
}
