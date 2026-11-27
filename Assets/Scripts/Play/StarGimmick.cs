using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    public static class StarGimmick
    {
        public const int DefaultColor = 16777215;
        public const double TickMs = 1000.0 / 60.0;

        public static bool IsActivation(string name)
            => name.Equals("active_startrans", StringComparison.OrdinalIgnoreCase)
               || name.Equals("active_starchgcol", StringComparison.OrdinalIgnoreCase);

        public static Color GradientColor(int topRgb, int bottomRgb, double y)
        {
            Color32 top32 = SlashGimmick.Color(topRgb, false);
            Color32 bottom32 = SlashGimmick.Color(bottomRgb, false);
            Color top = new Color(top32.r / 255f, top32.g / 255f, top32.b / 255f, 1f);
            Color bottom = new Color(bottom32.r / 255f, bottom32.g / 255f, bottom32.b / 255f, 1f);
            Color.RGBToHSV(top, out float th, out float ts, out float tv);
            Color.RGBToHSV(bottom, out float bh, out float bs, out float bv);
            float p = Mathf.Clamp01((float)(y / 185.0));
            return Color.HSVToRGB(
                Mathf.Lerp(th, bh, p),
                Mathf.Lerp(ts, bs, p),
                Mathf.Lerp(tv, bv, p));
        }

        public static float MaskAlpha(double alpha, double deltaSeconds, double scale)
            => Mathf.Clamp01((float)(alpha - deltaSeconds * 0.5 * scale));

        public static float ColorAlpha(double ageSeconds, double scale)
            => Mathf.Clamp01((float)(Math.Min(1.0, 2.0 - ageSeconds * 0.5) * scale));

        public static double SpawnY(bool mask, double multiplier)
            => multiplier < 0 ? (mask ? 190.0 : 185.0) : (mask ? -10.0 : -5.0);
    }
}
