using System;
using System.Globalization;
using System.IO;
using System.Text;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>Everything the HUD needs for one frame; a plain snapshot so the HUD never reaches into gameplay.</summary>
    public struct HudState
    {
        public bool LegacyUi;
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
        public double GameScore;           // cc_Step_2: 3*acrit + 2*crit + great (the EX line)
        public double MinusScore;
        public double Accuracy;
        public double XAccuracy;
        public double PacePercent;         // running grade percentage (PaceGrade)
        public int Combo;
        public int MaxCombo;
        public int NoteSpeed;
        public double TimingOffsetMs;
        public double VisualOffsetMs;
        public double GimmickOffsetMs;
        public int Acrit, Crit, Great, Good, Miss, NoteCount;
        public float UiAlpha;
        public float ChromeAlpha;
        public float ComboAlpha;
        public bool HideCombo;

        // ---- display options, straight from the original's op_* settings
        public JudgementStyle JudgementStyle;
        public bool TextJudgements;
        public JudgementFeedback Feedback;
        public int ComboDisplay;           // op_minusscore: 1 combo, 2 EX, 3 score, 4 remaining, 5 acc, 6 EX acc
        public bool FcAcIndicator;         // op_fcacindicator
        public bool JudgementCounter;      // op_judgement_counter
        public bool Pacemaker;             // op_pacemaker
        public string EscapeKey;           // get_keycode_name(global.menu_cancel)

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

        // ---- cc_Draw_0 / cc_Draw_64 layout, in the original's 320x180 GUI units
        /// <summary>sp_2024cc_score frame 2 (the EX window) sits under the score window.</summary>
        public const float ExBoxX = 259f, ExBoxY = 18f, ExBoxW = 61f, ExBoxH = 15f;
        /// <summary>The EX number, centred like the main score line.</summary>
        public const float ExValueX = 295f, ExValueY = 19f;
        /// <summary>get_keycode_name(global.menu_cancel) is drawn at the top-left of the overlay.</summary>
        public const float EscapeX = 38f, EscapeY = 4f;
        /// <summary>GameMaker's name for the cancel key, spelled exactly as the original prints it.</summary>
        public const string EscapeLabel = "Escape";
        /// <summary>
        /// sp_fc_indicator frames: FC, all-critical and autoplay, 7x13 each. Normal charts run with
        /// <c>show_overlays</c>, where cc_Draw_0 draws them along the top edge at (209,2), (218,2)
        /// and (227,2) — left of the score window, stacking rightwards.
        /// </summary>
        public const float FcIndicatorX = 209f, FcIndicatorY = 2f;
        public const float FcIndicatorStep = 9f, FcIndicatorW = 7f, FcIndicatorH = 13f;
        /// <summary>cc_Draw_64: the autoplay badge crossfades into the score window as uialpha fades out.</summary>
        public const float AutoplayFixedX = 311f, AutoplayFixedY = 2f;
        /// <summary>cc_Draw_0's op_judgement_counter block.</summary>
        public const float CounterLabelX = 5f, CounterValueX = 88f, CounterTopY = 119f, CounterLineH = 9f;
        public const float CounterUnderlayX = 0f, CounterUnderlayY = 115f;
        public const float CounterUnderlayW = 100f, CounterUnderlayH = 48f;
        /// <summary>cc_Draw_0's op_pacemaker block, above the tally.</summary>
        public const float PaceLabelX = 5f, PaceLabelY = 94f, PaceValueX = 92f, PaceStringY = 103f;

        /// <summary>Art source (judgement word + combo numerals). Null = procedural fallback.</summary>
        public SkinProvider Skin { get; set; }
        public string ContentRoot { get; set; }

        BitmapFont credits;   // fnt_credits: the score numerals
        BitmapFont body;      // default_font (fnt_monacovs): song / artist / HUD labels
        int cachedScore = int.MinValue;
        string scoreText = "0";
        int cachedGameScore = int.MinValue;
        string gameScoreText = "0";
        int cachedCombo = int.MinValue;
        string comboText = string.Empty;
        string cachedTitle;
        string cachedArtist;
        string bottomInfoText = string.Empty;
        GUIStyle scoreFallback;
        GUIStyle bodyFallback;
        GUIStyle judgeFallback, comboFallback;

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
            if (s.UiAlpha > 0f && s.ChromeAlpha > 0f)
            {
                DrawChrome(in s);
                DrawEscape(in s);
                DrawFcIndicators(in s);
                DrawJudgementCounter(in s);
                DrawPace(in s);
            }
            DrawAutoplayFixed(in s);
            DrawFeedback(in s);
        }

        /// <summary>Draws only the Draw-GUI portion retained above proxy post-processing.</summary>
        public void DrawFixed(in HudState s)
        {
            DrawAutoplayFixed(in s);
            DrawFeedback(in s);
        }

        // ------------------------------------------------------------- reference helpers

        /// <summary>
        /// <c>cc_Draw_0</c>'s lamp selection. Bit 1 = full-combo frame 0, bit 2 = all-critical
        /// frame 1, bit 4 = autoplay frame 2. The lamps stack leftwards from
        /// <see cref="FcIndicatorX"/> in that order; when the run is not miss-free only the
        /// autoplay badge survives, anchored at the same x.
        /// </summary>
        public static int FcIndicatorFrames(bool option, int miss, int good, int great, bool autoplay)
        {
            if (option && miss == 0)
            {
                int mask = 1;
                if (good == 0 && great == 0) mask |= 2;
                if (autoplay) mask |= 4;
                return mask;
            }
            return autoplay ? 4 : 0;
        }

        /// <summary><c>cc_Draw_64</c>: the autoplay badge is opaque while the HUD is invisible.</summary>
        public static float AutoplayFixedAlpha(float uiAlpha) => 1f - Mathf.Clamp01(uiAlpha);

        /// <summary>
        /// <c>o_combodisplay</c> event_user(2) with <c>op_minusscore</c> 1..6. Percentages keep the
        /// original's 3.2 formatting; the combo sprite font has no '.' or '%' glyph, so those
        /// characters have no advance and never appear.
        /// </summary>
        public static string ComboDisplayText(int mode, int combo, double score, double gameScore,
            double minusScore, double accuracy, double xAccuracy)
        {
            switch (mode)
            {
                case 2: return ((long)Math.Round(gameScore)).ToString(CultureInfo.InvariantCulture);
                case 3: return ((long)Math.Round(score)).ToString(CultureInfo.InvariantCulture);
                case 4: return ((long)Math.Round(minusScore)).ToString(CultureInfo.InvariantCulture);
                case 5: return accuracy.ToString("0.00", CultureInfo.InvariantCulture);
                case 6: return xAccuracy.ToString("0.00", CultureInfo.InvariantCulture);
                default: return combo.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Only the digits of a combo string have sprite glyphs; the rest are skipped.</summary>
        public static string ComboDigits(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
                if (text[i] >= '0' && text[i] <= '9') sb.Append(text[i]);
            return sb.ToString();
        }

        /// <summary><c>cc_Draw_0</c>'s judgement tally labels, colours and order.</summary>
        public static readonly string[] CounterLabels = { "A-CRIT", "CRIT", "GREAT", "GOOD", "FAILED" };
        public static readonly int[] CounterRgb = { 0xFF9900, 0xFFFF00, 0x00FF00, 0x00FFFF, 0xFF0000 };

        /// <summary>
        /// <c>o_combodisplay</c> particle origin: <c>160 ± (string_width(combo_text)/2 + 6)</c>.
        /// Returns zero when this HUD would not display a combo number.
        /// </summary>
        public float ComboHalfWidth(int combo)
        {
            if (combo <= 0 || Skin == null) return 0f;
            return ComboDustOffset(combo);
        }

        /// <summary>
        /// The particle origin for whatever the combo slot currently shows. The original measures
        /// the string it just built from <c>op_minusscore</c>, so a score or accuracy readout pushes
        /// the dust out to the sides of that (much wider) number instead of leaving it in the middle.
        /// </summary>
        public static float ComboDustOffsetForText(string raw)
        {
            int digits = ComboDigits(raw).Length;
            if (digits <= 0) return 0f;
            return digits * ComboAdvance * 0.5f + ComboDustPadding;
        }

        /// <summary>
        /// The unclamped GameMaker string-width calculation used by the particle system.
        /// Kept separate from the visual ink bounds because the trailing glyph separation still
        /// contributes to <c>string_width</c>.
        /// </summary>
        public static float ComboDustOffset(int combo)
        {
            if (combo <= 0) return 0f;
            int digits = combo.ToString(CultureInfo.InvariantCulture).Length;
            return digits * ComboAdvance * 0.5f + ComboDustPadding;
        }

        // ------------------------------------------------------------- chrome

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
                scoreText = scoreValue.ToString(CultureInfo.InvariantCulture);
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

            // ---- ex window: cc_Draw_0 draws sp_2024cc_score frame 2 at (259,18) and the value at
            // (295,19), centred like the main score line.
            var exBox = Skin != null ? Skin.ScoreBox(2) : null;
            if (exBox != null)
                GUI.DrawTexture(Grid(ExBoxX, ExBoxY, ExBoxW, ExBoxH, g, ox), exBox, ScaleMode.StretchToFill, true);

            int gameScoreValue = (int)Math.Round(s.GameScore);
            if (gameScoreValue != cachedGameScore)
            {
                cachedGameScore = gameScoreValue;
                gameScoreText = gameScoreValue.ToString(CultureInfo.InvariantCulture);
            }
            // cc_Draw_0 switches to global.default_font (fnt_monacovs) before the EX number, so this
            // line does not use the credits font the main score uses.
            if (body.Valid)
            {
                body.Draw(gameScoreText, ExValueX - body.Measure(gameScoreText) * 0.5f, ExValueY, g,
                    new Color(1f, 1f, 1f, ui), ox);
            }
            else
            {
                var st = FallbackStyle(ref bodyFallback, Mathf.RoundToInt(7f * g),
                    TextAnchor.MiddleCenter, FontStyle.Bold);
                GUI.Label(Grid(ExBoxX, ExValueY - 1f, ExBoxW, 12f, g, ox), gameScoreText, st);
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
                const float songY = 168f;   // cc_Draw_0 draws the text top at y = 168
                body.DrawGradient(name, 3f, songY, g,
                    new Color(1f, 0f, 0x6E / 255f, ui),
                    new Color(0xD8 / 255f, 0f, 1f, ui), ox, maxW);
                // The original advances by string_width("name ") for the separator and by
                // string_width("name / ") for the artist, so the separator keeps its own advance.
                float slashX = 3f + body.Measure(name + " ");
                body.DrawGradient("/", slashX, songY, g,
                    new Color(1f, 1f, 1f, ui), new Color(1f, 1f, 1f, ui), ox, maxW);
                float artistX = 3f + body.Measure(name + " / ");
                body.DrawGradient(artist, artistX, songY, g,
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

        /// <summary>
        /// <c>cc_Draw_0</c> line 40: <c>draw_text(38, 4, get_keycode_name(global.menu_cancel))</c>.
        /// The cancel key is always drawn, before the song list, in the game's default font.
        /// </summary>
        void DrawEscape(in HudState s)
        {
            if (string.IsNullOrEmpty(s.EscapeKey)) return;
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            float ui = Mathf.Clamp01(s.UiAlpha) * Mathf.Clamp01(s.ChromeAlpha);
            EnsureFonts();
            if (body.Valid)
            {
                body.Draw(s.EscapeKey, EscapeX, EscapeY, g, new Color(1f, 1f, 1f, ui), ox);
            }
            else
            {
                var st = FallbackStyle(ref bodyFallback, Mathf.RoundToInt(7f * g),
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                GUI.Label(Grid(EscapeX, EscapeY - 1f, 60f, 12f, g, ox), s.EscapeKey, st);
            }
            GUI.color = new Color(1f, 1f, 1f, ui);
        }

        /// <summary>
        /// <c>cc_Draw_0</c>'s show_overlays branch (lines 41-59): the lamps sit along the top edge
        /// from x=209 and stack rightwards in 9px steps, so an autoplay all-critical run shows all
        /// three. Without the option — or after a miss — only the autoplay badge survives.
        /// </summary>
        void DrawFcIndicators(in HudState s)
        {
            int mask = FcIndicatorFrames(s.FcAcIndicator, s.Miss, s.Good, s.Great, s.Autoplay);
            if (mask == 0 || Skin == null) return;

            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            float ui = Mathf.Clamp01(s.UiAlpha) * Mathf.Clamp01(s.ChromeAlpha);
            if (ui <= 0f) return;

            float x = FcIndicatorX;
            GUI.color = new Color(1f, 1f, 1f, ui);
            for (int frame = 0; frame < 3; frame++)
            {
                if ((mask & (1 << frame)) == 0) continue;
                var art = Skin.FcBadge(frame);
                if (art != null)
                    GUI.DrawTexture(Grid(x, FcIndicatorY, FcIndicatorW, FcIndicatorH, g, ox), art,
                        ScaleMode.StretchToFill, true);
                x += FcIndicatorStep;
            }
            GUI.color = Color.white;
        }

        /// <summary><c>cc_Draw_64</c>: while the HUD is faded out, autoplay still shows its badge.</summary>
        void DrawAutoplayFixed(in HudState s)
        {
            if (!s.Autoplay || Skin == null) return;
            float alpha = AutoplayFixedAlpha(s.UiAlpha);
            if (alpha <= 0f) return;
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            var art = Skin.FcBadge(2);
            if (art == null) return;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(Grid(AutoplayFixedX, AutoplayFixedY, FcIndicatorW, FcIndicatorH, g, ox), art,
                ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }

        /// <summary>
        /// <c>cc_Draw_0</c> lines 177-226: one label and one count per judgement, only non-zero
        /// counts printed, colours taken from the original's draw_set_color calls.
        /// </summary>
        void DrawJudgementCounter(in HudState s)
        {
            if (!s.JudgementCounter) return;
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            float ui = Mathf.Clamp01(s.UiAlpha) * Mathf.Clamp01(s.ChromeAlpha);
            if (ui <= 0f) return;
            EnsureFonts();

            int[] counts = { s.Acrit, s.Crit, s.Great, s.Good, s.Miss };
            for (int i = 0; i < CounterLabels.Length; i++)
            {
                float y = CounterTopY + i * CounterLineH;
                var color = Rgb(CounterRgb[i], ui);
                if (body.Valid)
                {
                    body.Draw(CounterLabels[i], CounterLabelX, y, g, color, ox);
                    if (counts[i] > 0)
                    {
                        string value = counts[i].ToString(CultureInfo.InvariantCulture);
                        body.Draw(value, CounterValueX - body.Measure(value) * 0.5f, y, g,
                            new Color(1f, 1f, 1f, ui), ox);
                    }
                }
                else
                {
                    var st = FallbackStyle(ref bodyFallback, Mathf.RoundToInt(7f * g),
                        TextAnchor.MiddleLeft, FontStyle.Bold);
                    st.normal.textColor = color;
                    GUI.Label(Grid(CounterLabelX, y - 1f, 82f, 10f, g, ox), CounterLabels[i], st);
                    if (counts[i] > 0)
                    {
                        var vs = FallbackStyle(ref judgeFallback, Mathf.RoundToInt(7f * g),
                            TextAnchor.MiddleCenter, FontStyle.Bold);
                        GUI.Label(Grid(CounterValueX - 20f, y - 1f, 40f, 10f, g, ox),
                            counts[i].ToString(CultureInfo.InvariantCulture), vs);
                    }
                }
            }
            GUI.color = Color.white;
        }

        /// <summary>
        /// <c>cc_Draw_0</c> lines 227-238: "当前评级" on the left, the grade right-aligned at x=92 and
        /// the distance above the band's floor underneath, all in the band's colour.
        /// </summary>
        void DrawPace(in HudState s)
        {
            if (!s.Pacemaker) return;
            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            float ui = Mathf.Clamp01(s.UiAlpha) * Mathf.Clamp01(s.ChromeAlpha);
            if (ui <= 0f) return;
            EnsureFonts();

            var band = PaceGrade.Evaluate(s.PacePercent);
            string delta = PaceGrade.DeltaText(s.PacePercent, band);
            var color = new Color(band.R, band.G, band.B, ui);
            if (body.Valid)
            {
                body.Draw("当前评级", PaceLabelX, PaceLabelY, g, new Color(1f, 1f, 1f, ui), ox);
                body.Draw(band.Label, PaceValueX - body.Measure(band.Label), PaceLabelY, g, color, ox);
                body.Draw(delta, PaceValueX - body.Measure(delta), PaceStringY, g, color, ox);
            }
            else
            {
                var st = FallbackStyle(ref bodyFallback, Mathf.RoundToInt(7f * g),
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                GUI.Label(Grid(PaceLabelX, PaceLabelY - 1f, 60f, 10f, g, ox), "当前评级", st);
                st.alignment = TextAnchor.MiddleRight;
                st.normal.textColor = color;
                GUI.Label(Grid(40f, PaceLabelY - 1f, 52f, 10f, g, ox), band.Label, st);
                GUI.Label(Grid(20f, PaceStringY - 1f, 72f, 10f, g, ox), delta, st);
            }
            GUI.color = Color.white;
        }

        static readonly string[] TierNames = { "A.CRITICAL", "CRITICAL", "GREAT", "GOOD", "FAILED" };
        static readonly int[] TierColors = { 41471, 4841727, 2227968, 16776960, 255 };
        static readonly int[] Ticks = { 0, 7, 14, 22, 30, 40 };

        // Regular play must respect VSP image priority. Proxy and editor previews draw
        // the same layout after compositing, in GUI space.
        readonly struct FeedbackCanvas
        {
            public readonly HudSpriteView World;
            public readonly float Scale, Origin;
            public FeedbackCanvas(HudSpriteView world)
            {
                World = world;
                Scale = Screen.height / 180f;
                Origin = (Screen.width - 320 * Scale) * .5f;
            }

            public void Image(Texture2D texture, float x, float y, float w, float h, Color tint)
            {
                if (World != null) World.DrawTexture(texture, x, y, w, h, tint);
                else
                {
                    GUI.color = tint;
                    GUI.DrawTexture(Grid(x, y, w, h, Scale, Origin), texture, ScaleMode.StretchToFill, true);
                    GUI.color = Color.white;
                }
            }

            public void Text(BitmapFont font, string text, float x, float y, Color tint)
            {
                if (World != null) World.DrawText(font, text, x, y, tint);
                else font.Draw(text, x, y, Scale, tint, Origin);
            }
        }

        static void TimingLine(float offset, int tier, float alpha, FeedbackCanvas canvas)
        {
            Color color = HitBoxLayer.FromGm(TierColors[tier]);
            color.a = alpha;
            canvas.Image(Texture2D.whiteTexture, 159.5f + offset, 25, 1, 6, color);
        }

        static void DrawTimingGraph(in HudState s, float ui, FeedbackCanvas canvas)
        {
            for (int i = 0; i < Ticks.Length; i++)
            {
                int tier = Math.Max(0, i - 1);
                TimingLine(Ticks[i], tier, ui * .55f, canvas);
                if (i > 0) TimingLine(-Ticks[i], tier, ui * .55f, canvas);
            }
            if (s.Feedback != null)
            {
                var marks = s.Feedback.Marks;
                for (int i = 0; i < marks.Count; i++)
                {
                    var mark = marks[i];
                    TimingLine(mark.Offset, (int)mark.Tier,
                        ui * JudgementFeedback.MarkAlpha(s.NowMs - mark.Ms), canvas);
                }
            }
        }

        void OutlinedText(string text, float cy, Color fill, Color edge, float alpha, FeedbackCanvas canvas)
        {
            EnsureFonts();
            edge.a = fill.a = alpha;
            if (body.Valid)
            {
                float x = 160 - body.Measure(text) * .5f;
                float y = cy - body.LineHeight * .5f;
                canvas.Text(body, text, x - 1, y, edge);
                canvas.Text(body, text, x + 1, y, edge);
                canvas.Text(body, text, x, y - 1, edge);
                canvas.Text(body, text, x, y + 1, edge);
                canvas.Text(body, text, x, y, fill);
                return;
            }
            if (canvas.World != null) return;
            var style = FallbackStyle(ref judgeFallback, Mathf.RoundToInt(9 * canvas.Scale),
                TextAnchor.MiddleCenter, FontStyle.Bold);
            var rect = Grid(0, cy - 8, 320, 16, canvas.Scale, canvas.Origin);
            GUI.color = edge;
            GUI.Label(new Rect(rect.x - canvas.Scale, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x + canvas.Scale, rect.y, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y - canvas.Scale, rect.width, rect.height), text, style);
            GUI.Label(new Rect(rect.x, rect.y + canvas.Scale, rect.width, rect.height), text, style);
            GUI.color = fill;
            GUI.Label(rect, text, style);
            GUI.color = Color.white;
        }

        /// <summary>
        /// The game's judgement/combo pair, both drawn in 320x180 GUI space:
        /// <c>o_combodisplay</c> renders the combo text with the sprite font <c>sp_combofont_newer</c>
        /// (32px glyphs, separation -7) and <c>o_judgement_ingame</c> renders the outlined judgement
        /// art, which pops from 1.125 to 1 over 0.5s after every hit.
        /// </summary>
        internal void DrawFeedback(in HudState s, HudSpriteView world = null)
        {
            if (s.HideCombo) return;
            var canvas = new FeedbackCanvas(world);
            float ui = Mathf.Clamp01(s.ComboAlpha);
            bool graph = s.JudgementStyle == JudgementStyle.Graph;
            if (graph) DrawTimingGraph(s, ui, canvas);
            if (s.Judge < 0) return;

            bool legacy = s.LegacyUi || s.JudgementStyle == JudgementStyle.Legacy;
            var judgeArt = s.LegacyUi ? Skin?.LegacyJudgement(s.Judge + 1) ?? s.JudgeTexture : s.JudgeTexture;
            float pop = legacy ? 1 : JudgementFeedback.Pop(s.JudgeAgeMs);
            float cy = legacy ? JudgementFeedback.LegacyY(s.JudgeAgeMs) : 28;
            if (!graph && judgeArt != null)
            {
                float w = judgeArt.width * pop;
                float h = judgeArt.height * pop;
                canvas.Image(judgeArt, 160 - w * .5f, cy - h * .5f, w, h, new Color(1, 1, 1, ui));
            }
            else if (!graph)
            {
                bool failed = s.Judge == (int)Judge.Miss;
                OutlinedText(legacy ? (failed ? "FAILED..." : TierNames[s.Judge]) : JudgeText(s.Judge),
                    cy, legacy ? Color.white : JudgeColor(s.Judge, ui),
                    legacy ? (failed ? Color.red : Rgb(0xEF7900, 1)) : Color.black, ui, canvas);
            }
            float textAlpha = ui * JudgementFeedback.TextAlpha(s.JudgeAgeMs);
            if (s.TextJudgements && textAlpha > 0)
                OutlinedText(TierNames[s.Judge] + " " + s.Combo, 150,
                    HitBoxLayer.FromGm(TierColors[s.Judge]), Color.black, textAlpha, canvas);

            // ---- combo display: op_minusscore picks what the number means
            string raw = ComboDisplayText(s.ComboDisplay, s.Combo, s.Score, s.GameScore,
                s.MinusScore, s.Accuracy, s.XAccuracy);
            string text = ComboDigits(raw);
            if (s.LegacyUi && text.Length > 0 && Skin?.LegacyArt("lg_combofont_16") != null)
            {
                float pen = 160 - LegacyWidth(text, 0) * .5f;
                float top = -4 + JudgementFeedback.ComboOffset(s.Feedback == null
                    ? s.JudgeAgeMs : s.NowMs - s.Feedback.ComboAt);
                foreach (char digit in text)
                {
                    if (digit < '0' || digit > '9') continue;
                    canvas.Image(Skin.LegacyArt("lg_combofont_" + (digit - 32)),
                        pen - (digit == '1' ? 13 : 12), top, 32, 32, new Color(1,1,1,ui));
                    pen += digit == '1' ? 7 : 9;
                }
                return;
            }
            bool show = text.Length > 0;
            if (show)
            {
                // font_add_sprite(sp_combofont_newer, 32, prop: true, sep: -7)
                //   canvas 32x32, ink x 10..25 / y 8..24 -> advance = 15 + (-7) = 8 (digits overlap)
                const float inkX = 10f, inkY = 8f, glyph = 32f;
                if (s.Combo != cachedCombo || raw != comboText)
                {
                    cachedCombo = s.Combo;
                    comboText = raw;
                }
                float total = (text.Length - 1) * ComboAdvance + ComboInkWidth;

                // o_combodisplay: CreateUiTween(..., "y", EaseOutQuint, ystart + 3, ystart)
                // i.e. the badge starts 3px LOWER and rises into place
                float bounce = JudgementFeedback.ComboOffset(s.Feedback == null
                    ? s.JudgeAgeMs : s.NowMs - s.Feedback.ComboAt);
                float x0 = 160f - total * 0.5f;
                float y0 = 6f + bounce;                            // ink top (4 = 8 - 4, tuned against the original)

                // The portable release has no external sprite font.
                if (world == null && (Skin == null || Skin.ComboGlyph(text[0]) == null))
                {
                    var style = FallbackStyle(ref comboFallback, Mathf.RoundToInt(14 * canvas.Scale),
                        TextAnchor.MiddleCenter, FontStyle.Bold);
                    GUI.color = new Color(1, 1, 1, ui);
                    GUI.Label(Grid(0, y0 - 4, 320, 20, canvas.Scale, canvas.Origin), text, style);
                    GUI.color = Color.white;
                    return;
                }
                for (int i = 0; i < text.Length; i++)
                {
                    var tex = Skin?.ComboGlyph(text[i]);
                    if (tex == null) continue;
                    canvas.Image(tex, x0 + i * ComboAdvance - inkX, y0 - inkY, glyph, glyph,
                        new Color(1, 1, 1, ui));
                }
            }
        }

        static Color Rgb(int rgb, float alpha)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

        internal static int LegacyWidth(string text, int spacing)
        {
            int width = 0;
            foreach (char c in text)
                if (c >= '0' && c <= '9') width += (c == '1' ? 7 : 9) + spacing;
            return Math.Max(0, width - spacing);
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
