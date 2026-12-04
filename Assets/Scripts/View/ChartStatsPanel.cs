using System;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// The six-dimension block on the song-select detail panel (original: song select page 2,
    /// <c>o_songselect_main_Draw_0</c>). Values come from <see cref="ChartStatsService"/> on a worker
    /// thread; the bars ease toward the new chart while the numbers snap, which is what the original
    /// does (numbers read the global, bars read the 0.2-per-frame lerped copy).
    ///
    /// <para>Geometry is the original's, scaled: label / 200-max bar / right-aligned value. The bar
    /// clamps at zero (a short chart's BURST is negative) and past 200 the original draws an animated
    /// rainbow with a white overflow segment, kept here.</para>
    ///
    /// <para>Placed left of the play button and under the difficulty row; the value box is 90 design
    /// pixels, which holds twelve digits, so a million-note chart cannot truncate into a wrong number
    /// (<c>ModernUi</c> labels clip).</para>
    /// </summary>
    public sealed class ChartStatsPanel
    {
        public const float DividerY = 690f;
        public const float Left = 1024f;
        public const float Width = 316f;
        public const float RowTop = 702f;
        public const float RowPitch = 36f;
        public const float RowHeight = 24f;
        public const float LabelWidth = 84f;
        public const float BarX = 1116f;
        public const float BarWidth = 114f;
        public const float BarHeight = 8f;
        public const float ValueX = 1240f;
        public const float ValueWidth = 90f;

        /// <summary>0.2 per frame at 60 fps, expressed as a time constant.</summary>
        public const float EaseSeconds = 0.0833f;

        readonly float[] shown = new float[ChartStatValues.Count];
        string currentId;

        public void Draw(ModernUi ui, ChartStatsQuery query)
        {
            if (ui == null || string.IsNullOrEmpty(query.VscPath)) return;

            string id = ChartStatsService.Identify(query);
            if (!string.Equals(id, currentId, StringComparison.Ordinal))
            {
                currentId = id;
                ChartStatsService.Request(id, query);
            }

            ChartStatsResult result;
            bool ready = ChartStatsService.TryGet(id, out result) && result != null;
            ChartStatValues values = ready ? result.Values : default(ChartStatValues);

            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float ease = 1f - Mathf.Exp(-Mathf.Max(0.0001f, delta) / EaseSeconds);
            float hue = Mathf.Repeat(Time.unscaledTime * 500f, 255f);   // (current_time / 2) % 255

            ui.Divider(Left, DividerY, Width);

            bool showGimmick = ready && ChartStats.ShowsGimmickRow(values.Gimmick);
            int rows = showGimmick ? ChartStatValues.Count : ChartStatValues.Count - 1;
            for (int i = 0; i < rows; i++)
            {
                float y = RowTop + i * RowPitch;
                float barTop = y + (RowHeight - BarHeight) * 0.5f;
                double target = ready ? values[i] : 0.0;
                if (ready) shown[i] = Mathf.Lerp(shown[i], (float)target, ease);

                ui.Label(ChartStatValues.Labels[i], ui.At(Left, y, LabelWidth, RowHeight), 14f,
                    ready ? ModernUi.TextDim : new Color(ModernUi.TextDim.r, ModernUi.TextDim.g,
                        ModernUi.TextDim.b, 0.55f), false, TextAnchor.MiddleLeft);

                ui.PanelRect(ui.At(BarX, barTop, BarWidth, BarHeight),
                    new Color(ModernUi.Line.r, ModernUi.Line.g, ModernUi.Line.b, 0.35f));

                if (!ready)
                {
                    ui.Label("\u2026", ui.At(ValueX, y, ValueWidth, RowHeight), 14f, ModernUi.TextDim,
                        false, TextAnchor.MiddleRight);
                    continue;
                }

                if (target > ChartStats.BarMax)
                {
                    ui.PanelRect(ui.At(BarX, barTop, BarWidth, BarHeight),
                        Color.HSVToRGB(hue / 255f, 200f / 255f, 1f));
                    float overflow = BarWidth * ChartStats.OverflowFraction(target);
                    if (overflow > 0.5f)
                        ui.PanelRect(ui.At(BarX, barTop, overflow, BarHeight), Color.white);
                }
                else
                {
                    float fraction = ChartStats.BarFraction(shown[i]);
                    if (fraction > 0f)
                        ui.PanelRect(ui.At(BarX, barTop, Mathf.Max(1f, BarWidth * fraction), BarHeight),
                            Color.HSVToRGB(ChartStats.HueOf(shown[i]) / 255f, 200f / 255f, 1f));
                }

                ui.Label(ChartStats.FormatValue(target), ui.At(ValueX, y, ValueWidth, RowHeight), 14f,
                    ModernUi.Text, false, TextAnchor.MiddleRight);
            }
        }
    }
}
