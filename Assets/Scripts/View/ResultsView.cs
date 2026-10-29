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
        public int NoteSpeed;
        public bool AllCritical;
        public bool FullCombo;
        public double ElapsedMs;
        public string Error;
    }

    /// <summary>End-of-song summary matching the modern menu/settings/selection visual language.</summary>
    public sealed class ResultsView
    {
        readonly ModernUi ui = new ModernUi();

        public void Draw(in ResultsState s, SkinProvider skin)
        {
            ui.Begin();
            ui.Backdrop();

            string title = string.IsNullOrEmpty(s.Title) ? "未知曲目" : s.Title;
            string level = s.Song != null && s.Song.DifficultyDisplay.TryGetValue(
                s.Difficulty ?? string.Empty, out string shown) ? shown : string.Empty;

            ui.Label("结算", ui.At(120, 62, 500, 74), 46f, ModernUi.Text, true);
            ui.Label(title, ui.At(122, 146, 1100, 46), 25f, ModernUi.Text);
            ui.Label((s.Difficulty ?? string.Empty) + (string.IsNullOrEmpty(level) ? string.Empty : "   " + level),
                ui.At(122, 192, 500, 30), 17f, ModernUi.Cyan);

            var scorePanel = ui.At(120, 264, 850, 610);
            var statsPanel = ui.At(1000, 264, 800, 610);
            ui.PanelRect(scorePanel, new Color(0.05f, 0.065f, 0.09f, 0.96f), ModernUi.Line);
            ui.PanelRect(statsPanel, new Color(0.05f, 0.065f, 0.09f, 0.96f), ModernUi.Line);
            GUI.color = ModernUi.Cyan;
            GUI.DrawTexture(ui.At(120, 264, 6, 610), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (s.Song != null)
                ui.DrawJacket(ui.At(166, 318, 250, 250), s.Song, skin);
            else
                ui.PanelRect(ui.At(166, 318, 250, 250), ModernUi.PanelRaised, ModernUi.Line);

            ui.Label("SCORE", ui.At(454, 316, 220, 30), 16f, ModernUi.TextDim, true);
            ui.Label(((long)Math.Round(s.Score)).ToString("N0", CultureInfo.InvariantCulture),
                ui.At(450, 348, 470, 96), 54f, ModernUi.Text, true);
            ui.Label("准确率", ui.At(454, 466, 100, 28), 16f, ModernUi.TextDim);
            string accuracy = s.Judged > 0 ? s.Accuracy.ToString("0.00", CultureInfo.InvariantCulture) + "%" : "-";
            ui.Label(accuracy, ui.At(560, 452, 340, 54), 30f,
                s.AllCritical ? ModernUi.Cyan : ModernUi.Text, true);
            ui.Divider(166, 606, 754);
            ui.Label("最大连击", ui.At(166, 640, 180, 30), 16f, ModernUi.TextDim);
            ui.Label(s.MaxCombo + " / " + s.NoteCount, ui.At(320, 628, 460, 48), 27f, ModernUi.Text, true,
                TextAnchor.MiddleRight);
            ui.Label("游玩时长", ui.At(166, 716, 180, 30), 16f, ModernUi.TextDim);
            ui.Label(FormatDuration(s.ElapsedMs), ui.At(320, 704, 460, 48), 23f, ModernUi.Text,
                false, TextAnchor.MiddleRight);

            if (s.AllCritical && s.Judged >= s.NoteCount && s.NoteCount > 0)
            {
                var badge = ui.At(166, 784, 330, 56);
                ui.PanelRect(badge, new Color(0.12f, 0.20f, 0.24f, 0.94f), ModernUi.Cyan, 2f);
                ui.Label("ALL CRITICAL", badge, 22f, ModernUi.Cyan, true, TextAnchor.MiddleCenter);
            }
            else if (s.FullCombo && s.Judged >= s.NoteCount && s.NoteCount > 0)
            {
                var badge = ui.At(166, 784, 330, 56);
                ui.PanelRect(badge, new Color(0.10f, 0.17f, 0.20f, 0.94f), ModernUi.Cyan);
                ui.Label("FULL COMBO", badge, 22f, ModernUi.Cyan, true, TextAnchor.MiddleCenter);
            }

            ui.Label("判定分布", ui.At(1050, 310, 450, 42), 26f, ModernUi.Text, true);
            float rowY = 378;
            int maxCount = Math.Max(1, Math.Max(s.Acrit, Math.Max(s.Crit, Math.Max(s.Great, Math.Max(s.Good, s.Miss)))));
            JudgmentRow(rowY, "A.CRITICAL", s.Acrit, ModernUi.Cyan, maxCount); rowY += 88;
            JudgmentRow(rowY, "CRITICAL", s.Crit, new Color(0.70f, 0.86f, 0.98f), maxCount); rowY += 88;
            JudgmentRow(rowY, "GREAT", s.Great, new Color(0.45f, 0.92f, 0.66f), maxCount); rowY += 88;
            JudgmentRow(rowY, "GOOD", s.Good, new Color(0.92f, 0.78f, 0.36f), maxCount); rowY += 88;
            JudgmentRow(rowY, "MISS", s.Miss, ModernUi.Danger, maxCount);

            ui.Label("判定偏移 " + s.TimingOffsetMs.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " ms",
                ui.At(1050, 816, 340, 28), 15f, ModernUi.TextDim);
            ui.Label("视觉偏移 " + s.VisualOffsetMs.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " ms",
                ui.At(1420, 816, 340, 28), 15f, ModernUi.TextDim, false, TextAnchor.MiddleRight);

            ui.Divider(120, 942, 1680);
            ui.Label("R / Space  再试一次", ui.At(120, 964, 500, 34), 17f, ModernUi.TextDim);
            ui.Label("Esc  返回选曲", ui.At(1370, 964, 430, 34), 17f, ModernUi.TextDim,
                false, TextAnchor.MiddleRight);
            if (!string.IsNullOrEmpty(s.Error))
            {
                ui.PanelRect(ui.At(120, 872, 1680, 54), new Color(0.26f, 0.06f, 0.09f, 0.94f),
                    new Color(ModernUi.Danger.r, ModernUi.Danger.g, ModernUi.Danger.b, 0.8f));
                ui.Label(s.Error, ui.At(142, 882, 1636, 34), 16f, ModernUi.Danger);
            }
        }

        void JudgmentRow(float y, string label, int count, Color color, int maxCount)
        {
            string c = count.ToString(CultureInfo.InvariantCulture);
            ui.Label(label, ui.At(1050, y, 300, 32), 16f, color, true);
            ui.Label(c, ui.At(1580, y - 4, 170, 38), 22f, ModernUi.Text, true, TextAnchor.MiddleRight);
            var track = ui.At(1050, y + 36, 700, 3);
            GUI.color = ModernUi.Line;
            GUI.DrawTexture(track, Texture2D.whiteTexture);
            if (count > 0)
            {
                float width = Mathf.Clamp(count / (float)Math.Max(1, maxCount), 0.02f, 1f);
                GUI.color = color;
                GUI.DrawTexture(new Rect(track.x, track.y, track.width * width, track.height), Texture2D.whiteTexture);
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
