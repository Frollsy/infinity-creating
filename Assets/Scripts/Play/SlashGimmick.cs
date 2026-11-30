using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    public enum SlashKind
    {
        AnyColor,
        LeftRight,
    }

    /// <summary>Shared timing, color, and callback rules for the two slash objects.</summary>
    public static class SlashGimmick
    {
        public const int DefaultColor = 16777215;
        public const double DefaultCloseSeconds = 1.0;
        public const float InitialWidth = 12f;
        public const string AnyColorFlag = "slash_anycol";

        public static bool IsCallbackEvent(string name)
            => name.Equals("slash_anycol_new", StringComparison.OrdinalIgnoreCase)
               || name.Equals("lr_slash", StringComparison.OrdinalIgnoreCase)
               || IsColorEvent(name);

        public static bool IsColorEvent(string name)
            => name.Equals("set_slash_col", StringComparison.OrdinalIgnoreCase)
               || name.Equals("lr_slash_color", StringComparison.OrdinalIgnoreCase)
               || name.Equals("lr_slash_col", StringComparison.OrdinalIgnoreCase);

        public static int CallbackCount(VsmEvent e)
        {
            if (e == null || e.From == VsmTimeline.OriginalFrom)
                return 1;
            if (!double.IsFinite(e.From))
                return 1;
            return Math.Clamp((int)Math.Round(e.From), 1, 64);
        }

        public static int CallbackColor(VsmEvent e, int fallback)
        {
            if (e == null || e.To == VsmTimeline.OriginalFrom ||
                !double.IsFinite(e.To))
                return fallback;
            return Math.Clamp((int)Math.Round(e.To), 0, DefaultColor);
        }

        public static double CloseSeconds(VsmTimeline timeline, string track, double timeMs,
            ModValueStore store = null)
        {
            double value = ModRead.At(store, timeline, track, timeMs, DefaultCloseSeconds);
            return double.IsFinite(value) ? Math.Max(0.01, value) : DefaultCloseSeconds;
        }

        public static float CurrentWidth(double ageMs, double closeSeconds)
        {
            if (!double.IsFinite(ageMs) || ageMs >= closeSeconds * 1000.0)
                return 0f;
            double t = Math.Clamp(ageMs / (closeSeconds * 1000.0), 0.0, 1.0);
            return InitialWidth * (1f - (float)ModEasing.Eval("outQuad", t));
        }

        public static Color32 Color(int rgb, bool swapRedBlue)
        {
            rgb = Math.Clamp(rgb, 0, DefaultColor);
            int red = (rgb >> 16) & 0xff;
            int blue = rgb & 0xff;
            if (swapRedBlue) (red, blue) = (blue, red);
            return new Color32((byte)red, (byte)((rgb >> 8) & 0xff), (byte)blue, 255);
        }
    }
}
