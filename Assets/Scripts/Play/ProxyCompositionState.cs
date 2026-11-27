using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Per-frame state for the legacy proxy's outer composition pass. The proxy surfaces retain
    /// their own pra alpha; hom only fades the restored side/footer regions and fixed HUD chrome.
    /// </summary>
    public readonly struct ProxyCompositionState
    {
        public readonly float Hom;
        public readonly float UiAlpha;
        public readonly bool ApplyFooterMask;
        public readonly bool Mode00;
        public readonly bool BlackBackground;

        public float RestoreAlpha => Math.Clamp(1f - Hom, 0f, 1f);
        public float ChromeAlpha => RestoreAlpha;
        public float FeedbackAlpha => Math.Clamp(Hom * 0.96f, 0f, 0.96f);
        public const float FeedbackScaleStep = 1.03f;
        public float FeedbackScale => FeedbackScaleStep;
        public float FooterMaskAlpha
            => ApplyFooterMask && BlackBackground
                ? Math.Clamp(1f - UiAlpha, 0f, 1f)
                : 0f;

        public ProxyCompositionState(float hom, float uiAlpha, bool applyFooterMask,
            bool mode00 = false, bool blackBackground = true)
        {
            Hom = Math.Clamp(hom, 0f, 1f);
            UiAlpha = Math.Clamp(uiAlpha, 0f, 1f);
            ApplyFooterMask = applyFooterMask;
            Mode00 = mode00;
            BlackBackground = blackBackground;
        }

        public static ProxyCompositionState Identity
            => new ProxyCompositionState(0f, 1f, false, false, true);

        public static ProxyCompositionState Sample(VsmTimeline timeline, double timeMs,
            string objectName, ModValueStore store = null)
        {
            if (timeline == null) return Identity;
            float hom = (float)ModRead.At(store, timeline, "hom", timeMs, 0.0);
            float uiAlpha = (float)ModRead.At(store, timeline, "uialpha", timeMs, 1.0);
            double blackBackgroundValue =
                ModRead.At(store, timeline, "proxyblackbg", timeMs, 1.0);
            bool blackBackground = blackBackgroundValue != 0.0;
            bool mode00 = IsMode00Object(objectName);
            bool baseOrCustom = string.Equals(objectName, "obj_base_gimmick",
                                      StringComparison.OrdinalIgnoreCase)
                                || string.Equals(objectName, "obj_custom_gimmick",
                                      StringComparison.OrdinalIgnoreCase);
            return new ProxyCompositionState(hom, uiAlpha,
                baseOrCustom && !mode00, mode00, blackBackground);
        }

        public static bool IsMode00Object(string objectName)
            => string.Equals(objectName, "obj_00_gimmick", StringComparison.OrdinalIgnoreCase)
               || string.Equals(objectName, "obj_tutorial_gimmick",
                   StringComparison.OrdinalIgnoreCase);

        public static float FeedbackScaleAt(int sample)
            => (float)Math.Pow(FeedbackScaleStep, sample + 1);

        public static float FeedbackAngleAt(VsmTimeline timeline, double timeMs, int sample)
        {
            if (timeline == null) return 0f;
            double angle = 0.0;
            for (int i = 0; i <= sample; i++)
            {
                double tickTime = timeMs - i * (1000.0 / 60.0);
                angle += -2.0 * Math.Sin(timeline.BeatAtTime(tickTime) * Math.PI / 16.0);
            }
            return (float)angle;
        }
    }
}
