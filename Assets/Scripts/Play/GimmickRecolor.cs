using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Custom Gimmicks' deterministic replacement for the callback's shared irandom(255).
    /// Hash the callback source order so seek and replay return the same colour.
    /// </summary>
    public static class GimmickRecolor
    {
        public const int DefaultHue = 0;

        /// <summary>
        /// Store key holding the hue a script picked through call_callback_mod("recolor").
        /// Prefixed so it cannot collide with a chart gimmick name.
        /// </summary>
        public const string ScriptHueKey = "@recolor_hue";

        /// <summary>
        /// Current fx_red hue. A script trigger writes a random hue into the store, which wins over
        /// the deterministic per-event value exactly like cc.mod_curcolor does in the reference.
        /// </summary>
        public static int HueAt(VsmTimeline timeline, double timeMs,
            ModValueStore store = null)
        {
            if (store != null && store.TryRead(ScriptHueKey, out double scripted) &&
                double.IsFinite(scripted))
                return (int)Math.Clamp(Math.Round(scripted), 0, 255);

            VsmEvent e = timeline?.LatestEventAt("recolor", timeMs);
            if (e == null) return DefaultHue;
            uint seed = unchecked((uint)e.Order * 65537u + 0x524543);
            return Math.Min(255, (int)Math.Floor(
                BackgroundParticleField.Hash(seed) * 256f));
        }

        /// <summary>
        /// call_callback_mod("recolor") — picks a new hue in 0..255 and stores it. The value
        /// persists until the next trigger or a chart reload, like cc.mod_curcolor.
        /// </summary>
        public static bool Trigger(ModValueStore store, System.Random random)
        {
            if (store == null || random == null) return false;
            store.Write(ScriptHueKey, random.Next(256));
            return true;
        }

        public static Color TintColor(int hue)
            => Color.HSVToRGB(Mathf.Clamp(hue, 0, 255) / 255f, 1f, 1f, false);

        /// <summary>
        /// CPU reference for _filter_colourise. The shader applies the same duotone mapping to
        /// every source sample before the rest of the custom main post-process.
        /// </summary>
        public static Color Colorise(Color source, Color tint, float intensity)
        {
            intensity = Mathf.Clamp01(intensity);
            if (intensity <= 0f) return source;
            float tintLuma = Luma(tint);
            float sourceLuma = Luma(source);
            Color mapped;
            if (sourceLuma < tintLuma)
            {
                float amount = tintLuma > 0.00001f
                    ? sourceLuma / tintLuma : 0f;
                mapped = Color.Lerp(Color.black, tint, amount);
            }
            else if (sourceLuma < 1f)
            {
                float denominator = Mathf.Max(0.00001f, 1f - tintLuma);
                mapped = Color.Lerp(tint, Color.white,
                    (sourceLuma - tintLuma) / denominator);
            }
            else
            {
                mapped = Color.white;
            }
            mapped.a = source.a;
            return Color.Lerp(source, mapped, intensity);
        }

        static float Luma(Color color)
            => color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
    }
}
