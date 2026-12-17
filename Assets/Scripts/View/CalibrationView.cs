using System;
using System.Globalization;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// The calibration screen (original <c>obj_timing_calibration</c>). Layout only: the beat clock,
    /// the sample window and the averaging all live in <see cref="Play.CalibrationSession"/>, and the
    /// clicks are scheduled by <see cref="Audio.CalibrationClick"/>.
    /// </summary>
    public sealed class CalibrationView
    {
        readonly ModernUi ui = new ModernUi();

        public void Draw(MenuAtmosphere atmosphere, Play.CalibrationSession session, double nowMs,
            string externalError, bool rBound)
        {
            ui.Begin(atmosphere);
            bool visual = session.Current == Play.CalibrationSession.Phase.Visual;
            ui.PanelRect(ui.At(300, 130, 1320, 820), ModernUi.MenuPanel, ModernUi.Line);
            ui.Label("延迟校准", ui.At(364, 166, 700, 62), 40, ModernUi.Text, true);
            ui.Label(visual ? "02 / 02   视觉校准" : "01 / 02   音频校准",
                ui.At(1040, 166, 516, 62), 24, ModernUi.Cyan, true, TextAnchor.MiddleRight);
            ui.Divider(364, 254, 1192);
            Center(visual ? "扫条到达第 4 格中心时按下" : "听到第 4 声高音时按下",
                286, 50, 32, ModernUi.Text, true);
            Center(visual ? "本阶段静音，按画面节奏采样" : "每拍 0.5 秒，四声后空一拍再重复",
                338, 36, 20, ModernUi.TextDim);

            const float first = 660, step = 200;
            int lit = session.LitDots(nowMs);
            for (int i = 0; i < 4; i++)
            {
                var rect = ui.At(first + i * step - 54, 412, 108, 96);
                Color accent = i == 3 ? ModernUi.Magenta : ModernUi.Cyan;
                ui.PanelRect(rect, i < lit ? accent : ModernUi.PanelRaised,
                    i == 3 || i < lit ? accent : ModernUi.Line, 2);
                ui.Label((i + 1).ToString(CultureInfo.InvariantCulture), rect, 34,
                    i < lit ? ModernUi.Background : ModernUi.Text, true, TextAnchor.MiddleCenter);
            }
            if (visual)
            {
                float progress = (float)session.SweepFraction(nowMs) * step * 3;
                ui.PanelRect(ui.At(first, 548, step * 3, 8), ModernUi.Line);
                ui.PanelRect(ui.At(first + step * 3 - 2, 536, 4, 32), ModernUi.Magenta);
                if (lit > 0)
                {
                    ui.PanelRect(ui.At(first, 548, progress, 8), ModernUi.Cyan);
                    ui.PanelRect(ui.At(first + progress - 4, 538, 8, 28), lit == 4 ? ModernUi.Magenta : ModernUi.Cyan);
                }
            }
            else Center("第 4 拍为目标拍", 530, 40, 19, ModernUi.Magenta);

            ui.PanelRect(ui.At(364, 606, 1192, 132), ModernUi.PanelRaised);
            Metric(0, "本次偏差", session.HasLastDiff ? FormatSigned(session.LastDiffMs) + " ms" : "—");
            Metric(1, "采样数", session.SampleCount + " / " + Play.CalibrationSession.MaxSamples);
            Metric(2, "平均偏差", session.SampleCount > 0 ? FormatSigned(session.RawAverageMs) + " ms" : "—");
            Metric(3, "判定偏移", FormatSigned(session.TimingOffsetMs) + " ms");
            Metric(4, "视觉偏移", FormatSigned(session.VisualOffsetMs) + " ms");
            Center("轨道键 / 空格 / 鼠标左键  采样      " + (rBound ? "Ctrl + R" : "R") +
                "  重测      Enter  " + (visual ? "保存并完成" : "保存并进入下一步") + "      Esc  返回",
                770, 48, 21, ModernUi.Text, true);
            Center("取最近 8 次的平均值向下取整，未采样时保留原偏移", 826, 36, 18, ModernUi.TextDim);
            if (!string.IsNullOrEmpty(externalError))
                Center(externalError, 876, 40, 18, ModernUi.Danger);
        }

        void Center(string text, float y, float h, float size, Color color, bool bold = false)
            => ui.Label(text, ui.At(364, y, 1192, h), size, color, bold, TextAnchor.MiddleCenter);

        void Metric(int index, string label, string value)
        {
            const float w = 1192f / 5;
            float x = 364 + index * w;
            if (index > 0) ui.PanelRect(ui.At(x, 632, 2, 80), ModernUi.Line);
            ui.Label(label, ui.At(x, 625, w, 34), 19, ModernUi.TextDim, false, TextAnchor.MiddleCenter);
            ui.Label(value, ui.At(x, 664, w, 54), 27, index == 2 ? ModernUi.Cyan : ModernUi.Text,
                true, TextAnchor.MiddleCenter);
        }

        static string FormatSigned(double value)
        {
            double rounded = Math.Round(value);
            string number = rounded.ToString("0", CultureInfo.InvariantCulture);
            return rounded > 0 ? "+" + number : number;
        }
    }
}
