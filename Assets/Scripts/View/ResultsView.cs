using System;
using System.Globalization;
using UnityEngine;

namespace InfinityCreating.View
{
    public struct ResultsState
    {
        public SongEntry Song;
        public string Title;
        public string Difficulty;
        public double Score;
        public double Accuracy;
        public int Acrit, Crit, Great, Good, Miss;
        public int MaxCombo;
        public int NoteCount;
        public int Judged;
        public double TimingOffsetMs;
        public double VisualOffsetMs;
        public double GimmickOffsetMs;
        public int NoteSpeed;
        public bool AllCritical;
        public bool FullCombo;
        public double ElapsedMs;
        public string Error;
        public bool EditorTest;
    }

    public enum ResultsAction
    {
        None,
        Retry,
        Back,
    }

    /// <summary>
    /// End-of-song summary. It shares the main menu / settings language (glass buttons, cyan accent
    /// bar, dim panels) and plays a short entrance: panels rise, the score rolls up and the
    /// judgement bars grow in one after another.
    /// </summary>
    public sealed class ResultsView
    {
        /// <summary>Panels rise into place over this long.</summary>
        public const double EntranceSeconds = 0.35;
        /// <summary>The score counter rolls from zero over this long.</summary>
        public const double ScoreRollSeconds = 0.75;
        /// <summary>Each judgement bar starts this much after the previous one.</summary>
        public const double BarStaggerSeconds = 0.06;
        /// <summary>One judgement bar takes this long to reach its value.</summary>
        public const double BarGrowSeconds = 0.45;
        /// <summary>Design units the panels travel while entering.</summary>
        public const float RiseDistance = 26f;

        readonly ModernUi ui = new ModernUi();
        double openedAt = -1.0;

        /// <summary>Restarts the entrance animation; Game calls this on entering Results.</summary>
        public void Reset() => openedAt = -1.0;

        static float EaseOutCubic(double t)
        {
            t = Math.Min(1.0, Math.Max(0.0, t));
            return (float)(1.0 - (1.0 - t) * (1.0 - t) * (1.0 - t));
        }

        public static float EntranceProgress(double ageSeconds) => EaseOutCubic(ageSeconds / EntranceSeconds);

        public static float ScoreProgress(double ageSeconds) => EaseOutCubic(ageSeconds / ScoreRollSeconds);

        public static float BarProgress(double ageSeconds, int row)
        {
            double start = row * BarStaggerSeconds;
            return EaseOutCubic((ageSeconds - start) / BarGrowSeconds);
        }

        public ResultsAction Draw(in ResultsState s, SkinProvider skin, MenuAtmosphere atmosphere)
        {
            double now = Time.unscaledTime;
            if (openedAt < 0.0) openedAt = now;
            double age = now - openedAt;

            ui.Begin(atmosphere);
            ui.Backdrop();

            float rise = (1f - EntranceProgress(age)) * RiseDistance;
            Rect P(float x, float y, float width, float height) => ui.At(x, y + rise, width, height);

            string title = string.IsNullOrEmpty(s.Title) ? "未知曲目" : s.Title;
            string level = s.Song != null && s.Song.DifficultyDisplay.TryGetValue(
                s.Difficulty ?? string.Empty, out string shown) ? shown : string.Empty;

            ui.Label("结算", P(120, 62, 500, 74), 46f, ModernUi.Text, true);
            ui.Label(title, P(122, 146, 1100, 46), 25f, ModernUi.Text);
            ui.Label((s.Difficulty ?? string.Empty) + (string.IsNullOrEmpty(level) ? string.Empty : "   " + level),
                P(122, 192, 500, 30), 17f, ModernUi.Cyan);

            var scorePanel = P(120, 264, 850, 580);
            var statsPanel = P(1000, 264, 800, 580);
            ui.PanelRect(scorePanel, ModernUi.MenuPanel, ModernUi.Line);
            ui.PanelRect(statsPanel, ModernUi.MenuPanel, ModernUi.Line);
            GUI.color = ModernUi.Cyan;
            GUI.DrawTexture(P(120, 264, 6, 580), Texture2D.whiteTexture);
            GUI.DrawTexture(P(1000, 264, 6, 580), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (s.Song != null)
                ui.DrawJacket(P(166, 318, 250, 250), s.Song, skin);
            else
                ui.PanelRect(P(166, 318, 250, 250), ModernUi.PanelRaised, ModernUi.Line);

            ui.Label("SCORE", P(454, 316, 220, 30), 16f, ModernUi.TextDim, true);
            long shownScore = (long)Math.Round(s.Score * ScoreProgress(age));
            ui.Label(shownScore.ToString("N0", CultureInfo.InvariantCulture),
                P(450, 348, 470, 96), 54f, ModernUi.Text, true);
            ui.Label("准确率", P(454, 466, 100, 28), 16f, ModernUi.TextDim);
            string accuracy = s.Judged > 0 ? s.Accuracy.ToString("0.00", CultureInfo.InvariantCulture) + "%" : "-";
            ui.Label(accuracy, P(560, 452, 340, 54), 30f,
                s.AllCritical ? ModernUi.Cyan : ModernUi.Text, true);
            ui.Divider(166, 600, 754);
            ui.Label("最大连击", P(166, 632, 180, 30), 16f, ModernUi.TextDim);
            ui.Label(s.MaxCombo + " / " + s.NoteCount, P(320, 620, 460, 48), 27f, ModernUi.Text, true,
                TextAnchor.MiddleRight);
            ui.Label("游玩时长", P(166, 704, 180, 30), 16f, ModernUi.TextDim);
            ui.Label(FormatDuration(s.ElapsedMs), P(320, 692, 460, 48), 23f, ModernUi.Text,
                false, TextAnchor.MiddleRight);

            if (s.AllCritical && s.Judged >= s.NoteCount && s.NoteCount > 0)
            {
                var badge = P(166, 766, 330, 52);
                ui.PanelRect(badge, new Color(0.12f, 0.20f, 0.24f, 0.94f), ModernUi.Cyan, 2f);
                ui.Label("ALL CRITICAL", badge, 22f, ModernUi.Cyan, true, TextAnchor.MiddleCenter);
            }
            else if (s.FullCombo && s.Judged >= s.NoteCount && s.NoteCount > 0)
            {
                var badge = P(166, 766, 330, 52);
                ui.PanelRect(badge, new Color(0.10f, 0.17f, 0.20f, 0.94f), ModernUi.Cyan);
                ui.Label("FULL COMBO", badge, 22f, ModernUi.Cyan, true, TextAnchor.MiddleCenter);
            }

            ui.Label("判定分布", P(1050, 310, 450, 42), 26f, ModernUi.Text, true);
            float rowY = 378;
            int maxCount = Math.Max(1, Math.Max(s.Acrit, Math.Max(s.Crit, Math.Max(s.Great, Math.Max(s.Good, s.Miss)))));
            JudgmentRow(P, age, 0, rowY, "A.CRITICAL", s.Acrit, ModernUi.Cyan, maxCount); rowY += 88;
            JudgmentRow(P, age, 1, rowY, "CRITICAL", s.Crit, new Color(0.70f, 0.86f, 0.98f), maxCount); rowY += 88;
            JudgmentRow(P, age, 2, rowY, "GREAT", s.Great, new Color(0.45f, 0.92f, 0.66f), maxCount); rowY += 88;
            JudgmentRow(P, age, 3, rowY, "GOOD", s.Good, new Color(0.92f, 0.78f, 0.36f), maxCount); rowY += 88;
            JudgmentRow(P, age, 4, rowY, "MISS", s.Miss, ModernUi.Danger, maxCount);

            ui.Label("判定偏移 " + s.TimingOffsetMs.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " ms",
                P(1050, 786, 300, 28), 15f, ModernUi.TextDim);
            ui.Label("视觉偏移 " + s.VisualOffsetMs.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " ms",
                P(1300, 786, 260, 28), 15f, ModernUi.TextDim, false, TextAnchor.MiddleRight);
            ui.Label("特效偏移 " + s.GimmickOffsetMs.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " ms",
                P(1560, 786, 240, 28), 15f, ModernUi.TextDim, false, TextAnchor.MiddleRight);
            if (!string.IsNullOrEmpty(s.Error))
            {
                ui.PanelRect(P(120, 828, 1680, 48), new Color(0.26f, 0.06f, 0.09f, 0.94f),
                    new Color(ModernUi.Danger.r, ModernUi.Danger.g, ModernUi.Danger.b, 0.8f));
                ui.Label(s.Error, P(142, 836, 1636, 30), 16f, ModernUi.Danger);
            }

            // ---- actions: same glass buttons as the menus, plus the keyboard hints
            var retry = P(120, 892, 380, 66);
            var back = P(1420, 892, 380, 66);
            ResultsAction action = ResultsAction.None;
            if (ui.Button(retry, "再试一次  R", false, true, true, 22f)) action = ResultsAction.Retry;
            string backLabel = s.EditorTest ? "返回编辑器" : "返回选曲";
            if (ui.Button(back, backLabel + "  Esc", false, false, true, 22f)) action = ResultsAction.Back;

            ui.Divider(120, 986, 1680);
            ui.Label("R / Space  再试一次", P(120, 1000, 500, 32), 16f, ModernUi.TextDim);
            ui.Label("Esc  " + backLabel, P(1370, 1000, 430, 32), 16f, ModernUi.TextDim,
                false, TextAnchor.MiddleRight);
            return action;
        }

        void JudgmentRow(Func<float, float, float, float, Rect> at, double age, int row,
            float y, string label, int count, Color color, int maxCount)
        {
            string c = count.ToString(CultureInfo.InvariantCulture);
            ui.Label(label, at(1050, y, 300, 32), 16f, color, true);
            ui.Label(c, at(1580, y - 4, 170, 38), 22f, ModernUi.Text, true, TextAnchor.MiddleRight);
            var track = at(1050, y + 36, 700, 3);
            GUI.color = ModernUi.Line;
            GUI.DrawTexture(track, Texture2D.whiteTexture);
            if (count > 0)
            {
                float grow = BarProgress(age, row);
                float width = Mathf.Clamp(count / (float)Math.Max(1, maxCount), 0.02f, 1f) * grow;
                GUI.color = color;
                GUI.DrawTexture(new Rect(track.x, track.y, track.width * width, track.height),
                    Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        static string FormatDuration(double ms)
        {
            var span = TimeSpan.FromMilliseconds(Math.Max(0, ms));
            return span.ToString(@"m\:ss");
        }
    }
}
