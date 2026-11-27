using System;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed class DistortedBackgroundView
    {
        /// <summary>Values written outside the .vsm timeline (custom mpf scripts).</summary>
        public Play.ModValueStore Mods { get; set; }
        const int WhiteRgb = 0xffffff;
        readonly BackgroundZoomView filter = new BackgroundZoomView(
            "InfinityCreating/BackgroundHeatHaze", "Heat Haze Background");

        public void Render(Camera camera, Transform root, SkinProvider skin,
            BackgroundParticleView particles, VsmTimeline timeline, double timeMs,
            bool enabled, bool jacketGlow)
        {
            filter.Hide();
            if (!enabled || !string.Equals(timeline?.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase)) return;
            float alpha = Mathf.Clamp01(Sample(Mods, timeline, "ditortedBG_alp", timeMs));
            float scale = Sample(Mods, timeline, "BG_ditortScale", timeMs);
            float amount = Sample(Mods, timeline, "BG_ditortAmount", timeMs);
            int rgb = Mathf.RoundToInt(Mathf.Clamp(
                Sample(Mods, timeline, "ditortedBG_col_rgb", timeMs, WhiteRgb), 0, WhiteRgb));
            if (scale == 0f) amount = 0f;
            if (alpha == 0f && amount == 0f && rgb == WhiteRgb) return;

            var material = filter.Prepare(root);
            if (material == null) return;
            var noise = skin.BackgroundHeatHazeNoise();
            material.SetTexture("_NoiseTex", noise != null ? noise : Texture2D.grayTexture);
            material.SetTexture("_JacketTex", particles.JacketTexture ?? Texture2D.whiteTexture);
            material.SetColor("_JacketTint", Play.GimmickColorise.TintColor(rgb, 1f));
            material.SetFloat("_HazeScale", scale);
            material.SetFloat("_HazeAmount", noise != null ? amount : 0f);
            material.SetFloat("_HazeTime", (float)(timeMs / 1000.0));
            particles.UseRawParticles(true);
            try
            {
                // LBG sits in front of depth 500 glow normally, or behind it with JACKET_GLOW.
                int priority = jacketGlow ? -700 : -490;
                filter.Capture(camera, root, priority, 0, new Color(alpha, alpha, alpha, 1f));
            }
            finally { particles.UseRawParticles(false); }
        }

        static float Sample(Play.ModValueStore store, VsmTimeline timeline, string name,
            double timeMs, float fallback = 0f)
        {
            float value = (float)Play.ModRead.At(store, timeline, name, timeMs, fallback);
            return float.IsFinite(value) ? value : fallback;
        }

        public void Hide() => filter.Hide();
        public void Dispose() => filter.Dispose();
    }
}
