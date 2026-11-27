using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Custom Gimmicks <c>playspeed</c>. value1 is ignored; value2 is a multiplier that is applied
    /// to the running song speed. The original mod does
    /// <c>cc.song_speed *= round(playspeed * 100) / 100</c>, so the factor is rounded to two
    /// decimals and accumulates multiplicatively over every firing of the gmk.
    /// </summary>
    public static class PlaySpeedGimmick
    {
        public const string EventName = "playspeed";

        /// <summary>Lowest multiplier that still produces a usable clock and audio pitch.</summary>
        public const double MinSpeed = 0.1;

        /// <summary>Highest multiplier that still produces a usable clock and audio pitch.</summary>
        public const double MaxSpeed = 4.0;

        public static bool IsEvent(VsmEvent e)
            => e != null && e.Proxy == -1 &&
               string.Equals(e.Name, EventName, StringComparison.OrdinalIgnoreCase);

        /// <summary>Mirrors <c>round(playspeed * 100) / 100</c> from init_custom_global_gmk.gml.</summary>
        public static double Quantize(double value) => Math.Round(value * 100.0) / 100.0;

        /// <summary>
        /// Clamps a multiplier into the range the clock and the audio device can both follow, so
        /// the playhead never outruns the sound.
        /// </summary>
        public static double ClampSpeed(double value)
            => value < MinSpeed ? MinSpeed : value > MaxSpeed ? MaxSpeed : value;

        /// <summary>
        /// Product of every <c>playspeed</c> callback started inside the <paramref name="afterMs"/>
        /// .. <paramref name="throughMs"/> window. Every crossed event fires once in the original
        /// mod, so their factors compose instead of only the last one applying. Events whose
        /// value2 is <c>_</c> or not positive are skipped: a zero factor would freeze the clock.
        /// </summary>
        public static bool TryFindCrossings(VsmTimeline timeline,
            double afterMs, double throughMs, out double factor, out int sourceLine)
        {
            factor = 1.0;
            sourceLine = -1;
            if (timeline == null || !double.IsFinite(afterMs) ||
                !double.IsFinite(throughMs) || throughMs <= afterMs)
                return false;

            bool found = false;
            for (int i = 0; i < timeline.Events.Count; i++)
            {
                VsmEvent e = timeline.Events[i];
                if (e.StartMs > throughMs) break;
                if (e.StartMs <= afterMs || !IsEvent(e)) continue;
                if (e.To == VsmTimeline.OriginalFrom || !double.IsFinite(e.To)) continue;

                double value = Quantize(e.To);
                if (!double.IsFinite(value) || value <= 0.0) continue;

                factor *= value;
                sourceLine = e.SourceLine;
                found = true;
            }
            return found;
        }
    }
}
