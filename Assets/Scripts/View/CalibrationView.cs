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
            string externalError)
        {
            ui.Begin(atmosphere);

            var panel = ui.At(480, 220, 1320, 730);
            ui.PanelRect(panel, ModernUi.MenuPanel, ModernUi.Line);

            ui.Label("延迟校准", ui.At(526, 254, 700, 54), 31f, ModernUi.Text, true);
            ui.Label("用节拍测量判定与视觉偏移；低配或外接显示时建议先跑一次。",
                ui.At(528, 306, 1100, 34), 17f, ModernUi.TextDim);

            bool visual = session.Current == Play.CalibrationSession.Phase.Visual;
            ui.Label(visual ? "视觉校准" : "音频校准", ui.At(528, 356, 700, 44), 27f, ModernUi.Cyan, true);
            ui.Label(visual
                    ? "看扫条走满时按下任意键（本阶段没有声音）。"
                    : "在第 4 拍按下任意键（D F J K / 空格 / 鼠标左键）。",
                ui.At(528, 408, 1150, 34), 20f, ModernUi.Text);

            DrawPips(session, nowMs);
            if (visual) DrawSweep(session, nowMs);

            double last = session.LastDiffMs;
            string lastText = session.HasLastDiff
                ? FormatSigned(last) + " ms"
                : "— ms";
            ui.Label("本次", ui.At(528, 640, 120, 30), 17f, ModernUi.TextDim);
            ui.Label(lastText, ui.At(600, 632, 220, 40), 24f,
                session.HasLastDiff ? ModernUi.Cyan : ModernUi.TextDim, true);

            ui.Label("采样", ui.At(528, 686, 120, 30), 17f, ModernUi.TextDim);
            ui.Label(session.SampleCount.ToString(CultureInfo.InvariantCulture) + " / "
                     + Play.CalibrationSession.MaxSamples, ui.At(600, 678, 220, 40), 24f,
                ModernUi.Text, true);

            ui.Label("平均", ui.At(528, 732, 120, 30), 17f, ModernUi.TextDim);
            ui.Label(session.SampleCount > 0 ? FormatSigned(session.RawAverageMs) + " ms" : "— ms",
                ui.At(600, 724, 240, 40), 24f, ModernUi.Text, true);

            DrawOffsetColumn(session);

            ui.Divider(528, 806, 1150);
            ui.Label("D F J K / 空格 / 单击 采样　　R 重置　　Enter "
                     + (visual ? "完成并保存" : "下一步") + "　　Esc 返回",
                ui.At(528, 824, 1150, 34), 17f, ModernUi.TextDim);

            if (!string.IsNullOrEmpty(externalError))
                ui.Label(externalError, ui.At(528, 862, 1150, 34), 17f, new Color(1f, 0.45f, 0.45f));

            ui.Label("4 拍一循环 · 每拍 0.5 秒 · 取最近 8 次平均",
                ui.At(528, 892, 1150, 30), 15f, ModernUi.TextDim);
        }

        void DrawPips(Play.CalibrationSession session, double nowMs)
        {
            int lit = session.LitDots(nowMs);
            float x = 760f;
            float y = 470f;
            for (int i = 0; i < 4; i++)
            {
                var rect = ui.At(x + i * 112f, y, 76f, 76f);
                bool on = i < lit;
                ui.PanelRect(rect, on ? ModernUi.Cyan : ModernUi.MenuPanel,
                    on ? ModernUi.Cyan : ModernUi.Line, 2f);
                ui.Label((i + 1).ToString(CultureInfo.InvariantCulture),
                    new Rect(rect.x, rect.y + ui.Px(18f), rect.width, ui.Px(40f)), 22f,
                    on ? ModernUi.Background : ModernUi.TextDim, true, TextAnchor.MiddleCenter);
            }
        }

        void DrawSweep(Play.CalibrationSession session, double nowMs)
        {
            var track = ui.At(760, 592, 410, 8);
            ui.PanelRect(track, ModernUi.Line);
            double fraction = session.SweepFraction(nowMs);
            var fill = new Rect(track.x, track.y, (float)(track.width * fraction), track.height);
            ui.PanelRect(fill, ModernUi.Cyan);
            var head = new Rect(track.x + (float)(track.width * fraction) - ui.Px(3f),
                track.y - ui.Px(10f), ui.Px(6f), ui.Px(28f));
            ui.PanelRect(head, ModernUi.Cyan);
        }

        void DrawOffsetColumn(Play.CalibrationSession session)
        {
            float x = 1200f;
            ui.Label("当前偏移", ui.At(x, 640, 460, 30), 17f, ModernUi.TextDim);
            ui.Label("判定", ui.At(x, 678, 90, 40), 20f, ModernUi.TextDim);
            ui.Label(FormatSigned(session.TimingOffsetMs) + " ms", ui.At(x + 76, 670, 240, 40),
                22f, ModernUi.Text, true);
            ui.Label("视觉", ui.At(x, 724, 90, 40), 20f, ModernUi.TextDim);
            ui.Label(FormatSigned(session.VisualOffsetMs) + " ms", ui.At(x + 76, 716, 240, 40),
                22f, ModernUi.Text, true);
        }

        static string FormatSigned(double value)
        {
            double rounded = Math.Round(value);
            string number = rounded.ToString("0", CultureInfo.InvariantCulture);
            return rounded > 0 ? "+" + number : number;
        }
    }
}
