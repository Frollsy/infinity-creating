using UnityEngine;

namespace InfinityCreating.View
{
    public enum GimmickFocus { Normal, Timeline, Preview }

    // Logical pixels. Always leave room for the inspector's fields and the transport.
    public readonly struct GimmickLayout
    {
        public const float Header = 42, Footer = 30, Tools = 40, Ruler = 36, Split = 8, Names = 180;
        public readonly float Width, Height, Scale, ToolY, TrackWidth, GridY, RowHeight, PlotHeight;
        public readonly int Rows;
        public readonly Rect Inspector, Preview;

        public GimmickLayout(int pixelsX, int pixelsY, float scale, float ratio, float inspectorWidth,
            bool preview, bool inspector, GimmickFocus focus, float rowHeight, float plotHeight = 0)
        {
            float fit = Mathf.Min(pixelsX / 1200f, pixelsY / 660f);
            Scale = Mathf.Max(.01f, Mathf.Min(fit, scale > 0 ? scale : Mathf.Clamp(pixelsY / 1440f, 1, 1.5f)));
            Width = pixelsX / Scale;
            Height = pixelsY / Scale;
            RowHeight = Mathf.Clamp(rowHeight, 26, 64);
            float available = Height - Header - Footer - Tools;
            bool large = focus == GimmickFocus.Preview;
            bool show = large || (preview && focus == GimmickFocus.Normal);
            // On small windows compress the graph before sacrificing the last editable track.
            PlotHeight = large ? 0 : show ? Mathf.Min(plotHeight,available-286-Split-Ruler-RowHeight-1) : plotHeight;
            float upper = large ? available : show ? Mathf.Clamp(available * ratio, 286, Mathf.Max(286,available - Mathf.Max(200,PlotHeight + Split + Ruler + 2*RowHeight))) : 0;
            float side = inspector && focus == GimmickFocus.Normal
                ? Mathf.Clamp(inspectorWidth, 350, Width * .42f) : 0;
            float left = Width - (side > 0 ? side + Split : 0);
            Inspector = new Rect(Width-side, show ? Header : Header+Tools, side, show ? upper : available);
            Preview = new Rect(0, Header, left, upper);
            ToolY = Header + upper + (show && !large ? Split : 0);
            GridY = ToolY + Tools + Ruler + PlotHeight;
            TrackWidth = show ? Width : left;
            Rows = Mathf.Max(0, Mathf.FloorToInt((Height-Footer-GridY) / RowHeight));
        }
    }
}
