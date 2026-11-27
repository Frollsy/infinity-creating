using System;

namespace InfinityCreating.Play
{
    public readonly struct PlauditeBurstPlan
    {
        public readonly bool Continuous;
        public readonly double DurationMs;
        public readonly int Count;

        public PlauditeBurstPlan(bool continuous, double durationMs, int count)
        {
            Continuous = continuous;
            DurationMs = durationMs;
            Count = count;
        }
    }

    /// <summary>
    /// o_pt_diamonddust burst used by plaudite_pburst. The callback is unusual: value1 only selects
    /// continuous vs one-shot, while value2 is milliseconds in the first mode and a count in the
    /// second. The VSM duration column is not used.
    /// </summary>
    public static class PlauditeBurstGimmick
    {
        public const string EventName = "plaudite_pburst";
        public const double SpawnYDown = -10.0;
        public const double BaseSpeed = 1.5;
        public const double SpeedJitter = 0.5;
        public const double PositionScale = 60.0;
        public const double AlphaPerSecond = 0.5;
        public const double LifetimeSeconds = 2.0;
        public const int MaxCount = 4096;
        public const double MaxDurationMs = 600000.0;

        public static bool IsSpawnEvent(string name)
            => string.Equals(name, EventName, StringComparison.OrdinalIgnoreCase);

        public static bool TryCreatePlan(VsmEvent e, out PlauditeBurstPlan plan)
        {
            plan = default;
            if (e == null || !IsSpawnEvent(e.Name))
                return false;

            bool continuous = double.IsFinite(e.From) && Math.Abs(e.From) > 0.000001;
            if (!double.IsFinite(e.To))
                return false;

            if (continuous)
            {
                double duration = Math.Clamp(e.To, 0.0, MaxDurationMs);
                plan = new PlauditeBurstPlan(true, duration, 0);
                return true;
            }

            int count = e.To <= 0.0
                ? 0
                : (int)Math.Min(MaxCount, Math.Ceiling(e.To));
            plan = new PlauditeBurstPlan(false, 0.0, count);
            return true;
        }

        public static double Speed(uint seed, double speedMultiplier)
        {
            if (!double.IsFinite(speedMultiplier))
                speedMultiplier = 1.0;
            return BackgroundParticleField.Hash(seed) * SpeedJitter
                * BaseSpeed * speedMultiplier;
        }

        public static float SpawnX(uint seed)
            => Math.Min(319f,
                (float)Math.Floor(BackgroundParticleField.Hash(seed + 1u) * 321.0));

        public static int Frame(uint seed)
            => Math.Min(3, (int)(BackgroundParticleField.Hash(seed + 2u) * 4f));

        public static double YDown(double ageSeconds, double speed)
        {
            double age = Math.Max(0.0, ageSeconds);
            return SpawnYDown + Math.Max(0.0, speed) * age * PositionScale;
        }

        public static float Alpha(double ageSeconds)
            => Math.Clamp(1f - (float)(Math.Max(0.0, ageSeconds) * AlphaPerSecond),
                0f, 1f);
    }
}
