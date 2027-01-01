using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// World-space gameplay HUD. The original cc object and judgement/combo displays live at
    /// depth -1000, which is image priority 1000; VSP images at 1001 therefore draw above them.
    /// Textures are rendered by SpriteRenderer instead of OnGUI so that ordering is possible.
    /// </summary>
    public sealed class HudSpriteView
    {
        const int GradientBands = 8;

        readonly Transform root;
        readonly SkinProvider skin;
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>(256);
        readonly Dictionary<Texture2D, Sprite> textures = new Dictionary<Texture2D, Sprite>();
        readonly Dictionary<(BitmapFont Font, char Character, int Band), Sprite> glyphs =
            new Dictionary<(BitmapFont, char, int), Sprite>();
        readonly List<Sprite> ownedSprites = new List<Sprite>();
        readonly BitmapFont credits;
        readonly BitmapFont body;
        Texture2D overlay;
        int used;
        bool visible = true;
        int cachedScore = int.MinValue;
        string scoreText = "0";
        int cachedGameScore = int.MinValue;
        string gameScoreText = "0";

        public bool HasArt => overlay != null;

        public HudSpriteView(Transform parent, SkinProvider skinProvider, string contentRoot)
        {
            var go = new GameObject("WorldHud");
            go.transform.SetParent(parent, false);
            root = go.transform;
            // Keep the HUD at one VSP priority. Its background, boxes and glyphs must follow
            // draw order even when perspective sorting would put distant corners behind them.
            go.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = RenderPriority.JudgmentDisplay;
            skin = skinProvider;
            overlay = skin != null ? skin.HudOverlay() : null;

            string fonts = HudView.ResolveFontsDirectory(contentRoot);
            bool warn = Directory.Exists(fonts);
            credits = BitmapFont.Load(Path.Combine(fonts, "fnt_credits.png"),
                Path.Combine(fonts, "fnt_credits.txt"), warn);
            body = BitmapFont.Load(Path.Combine(fonts, "fnt_monacovs.png"),
                Path.Combine(fonts, "fnt_monacovs.txt"), warn);
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
            if (!value) HideFrom(0);
        }

        public void Render(in HudState state, HudView feedback = null)
        {
            used = 0;
            if (!visible || overlay == null) return;
            float uiAlpha = Mathf.Clamp01(state.UiAlpha) * Mathf.Clamp01(state.ChromeAlpha);
            if (state.LegacyUi && uiAlpha > 0 && skin.LegacyArt("gameplayoverlay_0") != null)
            {
                DrawLegacy(state, uiAlpha);
                DrawEscape(state, uiAlpha);
            }
            else if (uiAlpha > 0f)
            {
                DrawChrome(state, uiAlpha);
                DrawEscape(state, uiAlpha);
                DrawLamps(state, uiAlpha);
                DrawTally(state, uiAlpha);
                DrawPace(state, uiAlpha);
            }
            DrawAutoplayFixed(state);
            feedback?.DrawFeedback(state, this);

            HideFrom(used);
        }

        void DrawLegacy(in HudState state, float alpha)
        {
            Color tint = Alpha(Color.white, alpha);
            DrawTexture(skin.LegacyArt("gameplayoverlay_0"), 0, 0, 320, 180, tint);
            void Number(double value, string prefix, float y)
            {
                string text = Math.Round(value).ToString(CultureInfo.InvariantCulture);
                float pen = 284 - HudView.LegacyWidth(text, -2) * .5f;
                foreach (char digit in text)
                {
                    if (digit < '0' || digit > '9') continue;
                    DrawTexture(skin.LegacyArt(prefix + (digit - 32)),
                        pen - (digit == '1' ? 13 : 12), y - 1, 32, 32, tint);
                    pen += digit == '1' ? 5 : 7;
                }
            }
            Number(state.Score, "scorefont_acc_new_", -3);
            Number(state.GameScore, "scorefont_ex_new_", 13);
            if (body == null) return;
            string title = state.Title ?? "";
            while (title.Length > 0 && body.Measure(title) > 310) title = title.Substring(0, title.Length - 1);
            DrawText(body, title, 3, 169, Alpha(Color.black, alpha));
            int frame = state.DifficultyNumberFrame;
            string level = "Level " + (frame >= 19 ? (frame - 10) + "+" : frame.ToString());
            float left = 312 - body.Measure(level);
            int rgb = state.DifficultyBadge switch
            {
                0 => 2227968, 1 => 16749568, 2 => 255, 3 => 16711858, 4 => 8421504, _ => 7209215
            };
            Color bar = Alpha(HitBoxLayer.FromGm(rgb), alpha);
            DrawTexture(Texture2D.whiteTexture, left - 2, 152, 322 - left, 13, Alpha(Color.black, alpha));
            DrawTexture(Texture2D.whiteTexture, left - 1, 153, 321 - left, 12, tint);
            DrawTexture(Texture2D.whiteTexture, left, 154, 320 - left, 10, bar);
            DrawTexture(Texture2D.whiteTexture, Mathf.Min(208, left), 164, 320 - Mathf.Min(208, left), 1, bar);
            DrawText(body, level, left + 5, 156, tint);
        }

        void DrawChrome(in HudState state, float uiAlpha)
        {
            DrawTexture(overlay, 0f, 0f, 320f, 180f, Alpha(Color.white, uiAlpha));
            DrawTexture(skin.ScoreBox(0), 259f, 2f, 61f, 15f, Alpha(Color.white, uiAlpha));

            int score = (int)state.Score;
            if (score != cachedScore)
            {
                cachedScore = score;
                scoreText = score.ToString(CultureInfo.InvariantCulture);
            }
            if (credits.Valid)
            {
                float width = credits.Measure(scoreText);
                DrawText(credits, scoreText, 290f - width * 0.5f, 1f,
                    Alpha(Color.white, uiAlpha));
            }

            // ---- EX window (cc_Draw_0 lines 17-19)
            DrawTexture(skin.ScoreBox(2), HudView.ExBoxX, HudView.ExBoxY,
                HudView.ExBoxW, HudView.ExBoxH, Alpha(Color.white, uiAlpha));
            int gameScore = (int)Math.Round(state.GameScore);
            if (gameScore != cachedGameScore)
            {
                cachedGameScore = gameScore;
                gameScoreText = gameScore.ToString(CultureInfo.InvariantCulture);
            }
            if (body.Valid)
            {
                // cc_Draw_0 switches to global.default_font for the EX line.
                float width = body.Measure(gameScoreText);
                DrawText(body, gameScoreText, HudView.ExValueX - width * 0.5f,
                    HudView.ExValueY, Alpha(Color.white, uiAlpha));
            }

            DrawSongLine(state, uiAlpha);
            DrawTexture(skin.DifficultyBadge(state.DifficultyBadge),
                274f, 167f, 44f, 11f, Alpha(Color.white, uiAlpha));
            DrawTexture(skin.LevelLabel(), 277f, 170f, 20f, 5f,
                Alpha(Color.white, uiAlpha));
            DrawTexture(skin.DifficultyNumber(state.DifficultyNumberFrame),
                300f, 169f, 14f, 6f, Alpha(Color.white, uiAlpha));
        }

        void DrawAutoplayFixed(in HudState state)
        {
            float alpha = HudView.AutoplayFixedAlpha(state.UiAlpha);
            if (!state.Autoplay || alpha <= 0f) return;
            // cc_Draw_64 draws this badge in the score window while the HUD body is faded out.
            DrawTexture(skin.FcBadge(2), HudView.AutoplayFixedX, HudView.AutoplayFixedY,
                HudView.FcIndicatorW, HudView.FcIndicatorH, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>cc_Draw_0 lines 41-59: show_overlays placement, (209,2) stacking rightwards.</summary>
        void DrawLamps(in HudState state, float uiAlpha)
        {
            int mask = HudView.FcIndicatorFrames(state.FcAcIndicator, state.Miss, state.Good,
                state.Great, state.Autoplay);
            if (mask == 0) return;
            float x = HudView.FcIndicatorX;
            for (int frame = 0; frame < 3; frame++)
            {
                if ((mask & (1 << frame)) == 0) continue;
                DrawTexture(skin.FcBadge(frame), x, HudView.FcIndicatorY,
                    HudView.FcIndicatorW, HudView.FcIndicatorH, Alpha(Color.white, uiAlpha));
                x += HudView.FcIndicatorStep;
            }
        }

        /// <summary>cc_Draw_0 line 40: the cancel key name at the top-left of the overlay.</summary>
        void DrawEscape(in HudState state, float uiAlpha)
        {
            if (string.IsNullOrEmpty(state.EscapeKey)) return;
            DrawText(body, state.EscapeKey, HudView.EscapeX, HudView.EscapeY,
                Alpha(Color.white, uiAlpha));
        }

        /// <summary>cc_Draw_0 lines 177-226: the per-judgement tally.</summary>
        void DrawTally(in HudState state, float uiAlpha)
        {
            if (!state.JudgementCounter) return;
            int[] counts = { state.Acrit, state.Crit, state.Great, state.Good, state.Miss };
            for (int i = 0; i < HudView.CounterLabels.Length; i++)
            {
                float y = HudView.CounterTopY + i * HudView.CounterLineH;
                int rgb = HudView.CounterRgb[i];
                var color = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f,
                    (rgb & 0xFF) / 255f, uiAlpha);
                DrawText(body, HudView.CounterLabels[i], HudView.CounterLabelX, y, color);
                if (counts[i] <= 0) continue;
                string value = counts[i].ToString(CultureInfo.InvariantCulture);
                DrawText(body, value, HudView.CounterValueX - body.Measure(value) * 0.5f, y,
                    Alpha(Color.white, uiAlpha));
            }
        }

        /// <summary>cc_Draw_0 lines 227-238: the running grade.</summary>
        void DrawPace(in HudState state, float uiAlpha)
        {
            if (!state.Pacemaker) return;
            var band = Play.PaceGrade.Evaluate(state.PacePercent);
            string delta = Play.PaceGrade.DeltaText(state.PacePercent, band);
            var color = new Color(band.R, band.G, band.B, uiAlpha);
            DrawText(body, "当前评级", HudView.PaceLabelX, HudView.PaceLabelY,
                Alpha(Color.white, uiAlpha));
            DrawText(body, band.Label, HudView.PaceValueX - body.Measure(band.Label),
                HudView.PaceLabelY, color);
            DrawText(body, delta, HudView.PaceValueX - body.Measure(delta),
                HudView.PaceStringY, color);
        }

        void DrawSongLine(in HudState state, float uiAlpha)
        {
            if (!body.Valid) return;
            string name = state.Title ?? string.Empty;
            string artist = state.Artist ?? string.Empty;
            const float y = 168f;
            const float maxWidth = 300f;
            DrawGradient(body, name, 3f, y,
                Alpha(new Color32(0xFF, 0x00, 0x6E, 0xFF), uiAlpha),
                Alpha(new Color32(0xD8, 0x00, 0xFF, 0xFF), uiAlpha), maxWidth);
            // cc_Draw_0 advances by string_width(name + " ") and string_width(name + " / ").
            float slashX = 3f + body.Measure(name + " ");
            DrawGradient(body, "/", slashX, y,
                Alpha(Color.white, uiAlpha), Alpha(Color.white, uiAlpha), maxWidth);
            float artistX = 3f + body.Measure(name + " / ");
            DrawGradient(body, artist, artistX, y,
                Alpha(new Color32(0xB2, 0x00, 0xFF, 0xFF), uiAlpha),
                Alpha(new Color32(0x1F, 0x1F, 0xFF, 0xFF), uiAlpha), maxWidth);
        }

        static Color Alpha(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        internal void DrawText(BitmapFont font, string text, float x, float top, Color tint)
        {
            if (!font.Valid || string.IsNullOrEmpty(text)) return;
            float pen = x;
            foreach (char character in text)
            {
                if (!font.TryGetGlyph(character, out Rect rect, out float advance, out _))
                    continue;
                DrawGlyph(font, character, rect, pen, top, tint);
                pen += advance;
            }
        }

        void DrawGradient(BitmapFont font, string text, float x, float top,
            Color topColor, Color bottomColor, float maxWidth)
        {
            if (!font.Valid || string.IsNullOrEmpty(text)) return;
            float pen = x;
            float limit = x + maxWidth;
            foreach (char character in text)
            {
                if (!font.TryGetGlyph(character, out Rect rect, out float advance,
                        out float height))
                    continue;
                if (pen + rect.width > limit) break;
                float bandHeight = height / GradientBands;
                for (int band = 0; band < GradientBands; band++)
                {
                    var bandRect = new Rect(rect.x, rect.y + rect.height - (band + 1) * bandHeight,
                        rect.width, bandHeight);
                    Color color = Color.Lerp(topColor, bottomColor,
                        (band + 0.5f) / GradientBands);
                    DrawGlyph(font, character, bandRect, pen,
                        top + band * bandHeight, color, band);
                }
                pen += advance;
            }
        }

        void DrawGlyph(BitmapFont font, char character, Rect rect, float x, float top,
            Color tint, int band = -1)
        {
            var key = (font, character, band);
            if (!glyphs.TryGetValue(key, out Sprite sprite))
            {
                sprite = Sprite.Create(font.Sheet, rect, new Vector2(0.5f, 0.5f),
                    1f, 0, SpriteMeshType.FullRect);
                glyphs[key] = sprite;
                ownedSprites.Add(sprite);
            }
            DrawSprite(sprite, x, top, rect.width, rect.height, tint);
        }

        internal void DrawTexture(Texture2D texture, float x, float top, float width, float height,
            Color tint)
        {
            if (texture == null) return;
            if (!textures.TryGetValue(texture, out Sprite sprite))
            {
                sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
                textures[texture] = sprite;
                ownedSprites.Add(sprite);
            }
            DrawSprite(sprite, x, top, width, height, tint);
        }

        void DrawSprite(Sprite sprite, float x, float top, float width, float height, Color tint)
        {
            var renderer = Take();
            renderer.sprite = sprite;
            renderer.color = tint;
            renderer.sortingOrder = used;
            renderer.transform.localPosition = new Vector3(
                x + width * 0.5f,
                180f - top - height * 0.5f,
                0f);
            Vector2 native = sprite.bounds.size;
            renderer.transform.localScale = new Vector3(
                width / Mathf.Max(0.0001f, native.x),
                height / Mathf.Max(0.0001f, native.y),
                1f);
            renderer.transform.localRotation = Quaternion.identity;
        }

        SpriteRenderer Take()
        {
            if (used >= pool.Count)
            {
                var go = new GameObject("hud" + pool.Count);
                go.transform.SetParent(root, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.enabled = false;
                pool.Add(renderer);
            }
            var result = pool[used++];
            result.enabled = true;
            return result;
        }

        void HideFrom(int first)
        {
            for (int i = first; i < pool.Count; i++)
                if (pool[i].enabled) pool[i].enabled = false;
        }
    }
}
