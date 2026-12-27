using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    /// <summary>The two independent colours written by sc_firework_color.</summary>
    public readonly struct FireworkColors
    {
        public FireworkColors(int starRgb, int burstRgb)
        {
            StarRgb = starRgb;
            BurstRgb = burstRgb;
        }

        public readonly int StarRgb;
        public readonly int BurstRgb;
    }

    /// <summary>
    /// One deterministic sc_firework callback instance. _From stores the source event so callers
    /// can rebuild the complete state from chart time without retaining per-frame particles.
    /// </summary>
    public readonly struct FireworkPlan
    {
        public FireworkPlan(double launchMs, double flightEndMs, double burstMs,
            double x, double targetY, uint seed)
        {
            LaunchMs = launchMs;
            FlightEndMs = flightEndMs;
            BurstMs = burstMs;
            X = x;
            TargetY = targetY;
            Seed = seed;
        }

        public readonly double LaunchMs;
        public readonly double FlightEndMs;
        public readonly double BurstMs;
        public readonly double X;
        public readonly double TargetY;
        public readonly uint Seed;

        public double BurstY
        {
            get
            {
                double p = Math.Clamp(
                    (BurstMs - LaunchMs) / Math.Max(0.001, FlightEndMs - LaunchMs),
                    0.0, 1.0);
                return 190.0 + (TargetY - 190.0) * p * (2.0 - p);
            }
        }
    }

    /// <summary>
    /// Custom Gimmicks 1.14 sc_firework/sc_firework_color. Both are callback gimmicks: duration
    /// is ignored, while value1/value2 and the BPM-integrated beat endpoint define the effect.
    /// </summary>
    public static class FireworkGimmick
    {
        public const int DefaultColor = 16777215;
        public const int FragmentCount = 30;
        public const float StarArtSize = 14f;
        public const float FragmentArtSize = 9f;
        public const double TickMs = 1000.0 / 60.0;
        public const double FragmentLifetimeMs = 2000.0;

        const double FragmentBaseDistance = 12.0;
        const double FragmentGravityScale = 600.0;
        const double Log2E = 1.4426950408889634;
        const double GravitySineScale = 0.954929658551372;
        const double GravitySineRate = 1.0471975511965976;

        public static bool IsSpawnEvent(string name)
            => string.Equals(name, "sc_firework", StringComparison.OrdinalIgnoreCase);

        public static bool IsColorEvent(string name)
            => string.Equals(name, "sc_firework_color", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Replays every colour callback through the requested time. The star and burst channels
        /// are independent: an underscore preserves that channel while the other can change.
        /// </summary>
        public static FireworkColors ColorsAt(VsmTimeline timeline, double timeMs)
        {
            int star = DefaultColor;
            int burst = DefaultColor;
            if (timeline == null || !double.IsFinite(timeMs))
                return new FireworkColors(star, burst);

            for (int i = 0; i < timeline.Events.Count; i++)
            {
                VsmEvent e = timeline.Events[i];
                if (e.StartMs > timeMs) break;
                if (e.Proxy != -1 || !IsColorEvent(e.Name)) continue;
                ApplyColor(e, ref star, ref burst);
            }
            return new FireworkColors(star, burst);
        }

        static void ApplyColor(VsmEvent e, ref int star, ref int burst)
        {
            if (e.From != VsmTimeline.OriginalFrom && double.IsFinite(e.From))
                star = ToRgb(e.From);
            if (e.To != VsmTimeline.OriginalFrom && double.IsFinite(e.To))
                burst = ToRgb(e.To);
        }

        // Events are sorted by start, but a long flight can outlive many later launches.
        // Prefix maxima keep backwards seeks correct without replaying unrelated callbacks.
        public sealed class Index
        {
            readonly List<FireworkPlan> plans = new();
            readonly List<double> ends = new();
            readonly List<(double ms, FireworkColors colors)> colors = new();
            public int Count => plans.Count;
            public FireworkPlan this[int i] => plans[i];

            public Index(VsmTimeline timeline)
            {
                int star = DefaultColor, burst = DefaultColor;
                double end = double.NegativeInfinity;
                foreach (var e in timeline.Events)
                {
                    if (e.Proxy != -1) continue;
                    if (IsColorEvent(e.Name))
                    {
                        ApplyColor(e, ref star, ref burst);
                        colors.Add((e.StartMs, new FireworkColors(star, burst)));
                    }
                    else if (TryCreate(e, timeline, out var plan))
                    {
                        plans.Add(plan);
                        end = Math.Max(end, plan.BurstMs + FragmentLifetimeMs);
                        ends.Add(end);
                    }
                }
            }

            public int FirstCandidate(double ms)
            {
                int lo = 0, hi = ends.Count;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (ends[mid] <= ms) lo = mid + 1;
                    else hi = mid;
                }
                return lo;
            }

            public FireworkColors At(double ms)
            {
                int lo = 0, hi = colors.Count;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (colors[mid].ms <= ms) lo = mid + 1;
                    else hi = mid;
                }
                return lo == 0 ? new FireworkColors(DefaultColor, DefaultColor) : colors[lo - 1].colors;
            }
        }

        /// <summary>
        /// Builds a plan for a script-driven sc_firework. value1 is the climb in beats (0 or less
        /// bursts immediately) and value2 the burst height (not positive picks the usual 20..90
        /// random range).
        /// </summary>
        public static FireworkPlan CreateScripted(VsmTimeline timeline, double startMs,
            double climbBeats, double burstY, uint seed)
        {
            double beat = timeline != null ? timeline.BeatAtTime(startMs) : startMs / 500.0;
            double climb = double.IsFinite(climbBeats) ? Math.Max(0.0, climbBeats) : 1.0;
            double targetY = double.IsFinite(burstY) && burstY > 0
                ? burstY
                : 20.0 + Math.Min(70.0, Math.Floor(Hash(seed + 2u) * 71.0));
            double flightEnd = timeline != null
                ? Math.Max(startMs, timeline.TimeAtBeat(beat + climb))
                : startMs + climb * 500.0;
            double burst = climb <= 0.0
                ? startMs
                : Math.Ceiling(flightEnd / TickMs - 1e-8) * TickMs;
            return new FireworkPlan(startMs, flightEnd, burst, LaunchX(seed), targetY, seed + 3u);
        }

        /// <summary>Horizontal launch position derived from the seed, shared by both creators.</summary>
        public static double LaunchX(uint seed)
            => 10.0 + Math.Min(94.0, Math.Floor(Hash(seed) * 95.0))
               + 206.0 * Math.Min(1.0, Math.Floor(Hash(seed + 1u) * 2.0));

        public static bool TryCreate(VsmEvent e, VsmTimeline timeline, out FireworkPlan plan)
        {
            plan = default;
            if (e == null || timeline == null || e.Proxy != -1 || !IsSpawnEvent(e.Name))
                return false;

            uint seed = unchecked((uint)e.Order * 65537u + 1141u);
            double x = LaunchX(seed);
            double targetY = e.To == VsmTimeline.OriginalFrom || !double.IsFinite(e.To)
                ? 20.0 + Math.Min(70.0, Math.Floor(Hash(seed + 2u) * 71.0))
                : e.To;
            double climb = e.From == VsmTimeline.OriginalFrom || !double.IsFinite(e.From)
                ? 1.0
                : Math.Max(0.0, e.From);
            double flightEnd = Math.Max(e.StartMs, timeline.TimeAtBeat(e.Beat + climb));
            double burst = climb <= 0.0
                ? e.StartMs
                : Math.Ceiling(flightEnd / TickMs - 1e-8) * TickMs;

            plan = new FireworkPlan(e.StartMs, flightEnd, burst, x, targetY, seed + 3u);
            return true;
        }

        public static bool TrySampleFragment(in FireworkPlan plan, int particleIndex,
            double timeMs, out float x, out float y, out int frame, out float alpha)
        {
            x = 0f;
            y = 0f;
            frame = 0;
            alpha = 0f;
            if (particleIndex < 0 || particleIndex >= FragmentCount ||
                !double.IsFinite(timeMs))
                return false;

            double age = (timeMs - plan.BurstMs) / 1000.0;
            if (age < 0.0 || age * 1000.0 >= FragmentLifetimeMs)
                return false;

            uint seed = unchecked(plan.Seed + (uint)particleIndex * 3u);
            double angle = Hash(seed) * Math.PI * 2.0;
            double speed = 2.8 + 2.0 * Hash(seed + 1u);
            double distance = FragmentDistance(age, speed);
            x = (float)(plan.X + Math.Cos(angle) * distance);
            y = (float)(plan.BurstY + Math.Sin(angle) * distance + FragmentGravity(age));
            frame = Math.Min(3, (int)(Hash(seed + 2u) * 4f));
            // The source particles start at alpha 0 and particle_system_add_alpha adds +1/s.
            alpha = (float)Math.Clamp(age, 0.0, 1.0);
            return true;
        }

        public static double FlightPositionY(in FireworkPlan plan, double timeMs)
        {
            double p = Math.Clamp(
                (timeMs - plan.LaunchMs) / Math.Max(1.0, plan.FlightEndMs - plan.LaunchMs),
                0.0, 1.0);
            double q = p * (2.0 - p);
            return 190.0 + (plan.TargetY - 190.0) * q;
        }

        public static double FlightScale(in FireworkPlan plan, double timeMs)
        {
            double p = Math.Clamp(
                (timeMs - plan.LaunchMs) / Math.Max(1.0, plan.FlightEndMs - plan.LaunchMs),
                0.0, 1.0);
            return 2.0 - p * (2.0 - p);
        }

        public static double FragmentDistance(double time, double speed)
            => FragmentBaseDistance * (time
                + ((0.5 * speed) - speed * Math.Pow(2.0, -10.0 * time - 1.0)) * Log2E);

        public static double FragmentGravity(double time)
            => FragmentGravityScale * (time
                - GravitySineScale * Math.Sin(GravitySineRate * time));

        public static float Hash(uint n)
        {
            unchecked
            {
                n = (n ^ n >> 16) * 0x45d9f3b;
                n = (n ^ n >> 16) * 0x45d9f3b;
                return (n ^ n >> 16) / 4294967296f;
            }
        }

        static int ToRgb(double value)
            => Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero),
                0, DefaultColor);
    }
}
