using System;

namespace InfinityCreating.Play
{
    public enum SideThingKind
    {
        Unravel,
        Astellion,
        Apocalypse,
        LoreleiBlue,
        LoreleiRed,
        LoreleiReverseBlue,
        LoreleiReverseRed,
    }

    public readonly struct SideTrailSample
    {
        public SideTrailSample(float x, float y, float size, float hue,
            float alpha, float angle)
        {
            X = x;
            Y = y;
            Size = size;
            Hue = hue;
            Alpha = alpha;
            Angle = angle;
        }

        public readonly float X;
        public readonly float Y;
        public readonly float Size;
        public readonly float Hue;
        public readonly float Alpha;
        public readonly float Angle;
    }

    public readonly struct SideSparkSample
    {
        public SideSparkSample(float x, float y, float hue)
        {
            X = x;
            Y = y;
            Hue = hue;
        }

        public readonly float X;
        public readonly float Y;
        public readonly float Hue;
    }

    /// <summary>
    /// Custom Gimmicks 1.14 side effects: lorelei strips, unravel/apocalypse showers and the
    /// Astellion spark pair. All randomness is derived from the source event order.
    /// </summary>
    public static class SideThingGimmick
    {
        public const double SideSpeed = 800.0;
        public const double ApocalypseDrag = 1800.0;
        public const double TrailIntervalSeconds = 0.0067;
        public const double TrailLifetimeSeconds = 0.6;
        public const double CallbackLifetimeMs = 1000.0;

        public static bool TryResolve(string name, out SideThingKind kind)
        {
            kind = SideThingKind.Unravel;
            if (string.Equals(name, "unraveling_sidething", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "sides", StringComparison.OrdinalIgnoreCase))
                return true;
            if (string.Equals(name, "astellion_sidething", StringComparison.OrdinalIgnoreCase))
            {
                kind = SideThingKind.Astellion;
                return true;
            }
            if (string.Equals(name, "apocalypse_sidething", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(name, "apocalpyse_sidething", StringComparison.OrdinalIgnoreCase))
            {
                kind = SideThingKind.Apocalypse;
                return true;
            }
            if (string.Equals(name, "lr_sides_blue", StringComparison.OrdinalIgnoreCase))
            {
                kind = SideThingKind.LoreleiBlue;
                return true;
            }
            if (string.Equals(name, "lr_sides_red", StringComparison.OrdinalIgnoreCase))
            {
                kind = SideThingKind.LoreleiRed;
                return true;
            }
            if (string.Equals(name, "lr_sides_rev_blue", StringComparison.OrdinalIgnoreCase))
            {
                kind = SideThingKind.LoreleiReverseBlue;
                return true;
            }
            if (string.Equals(name, "lr_sides_rev_red", StringComparison.OrdinalIgnoreCase))
            {
                kind = SideThingKind.LoreleiReverseRed;
                return true;
            }
            return false;
        }

        public static bool IsLorelei(SideThingKind kind)
            => kind >= SideThingKind.LoreleiBlue;

        public static bool IsReverseLorelei(SideThingKind kind)
            => kind == SideThingKind.LoreleiReverseBlue ||
               kind == SideThingKind.LoreleiReverseRed;

        public static int LoreleiFrame(SideThingKind kind)
            => kind == SideThingKind.LoreleiRed ||
               kind == SideThingKind.LoreleiReverseRed ? 1 : 0;

        public static bool HasTrail(SideThingKind kind)
            => kind == SideThingKind.Unravel || kind == SideThingKind.Apocalypse;

        public static double SideLifetimeSeconds(SideThingKind kind)
            => kind == SideThingKind.Apocalypse || IsLorelei(kind)
                ? 1.0 / 3.0
                : 0.3875;

        public static double StartX(SideThingKind kind, int direction)
        {
            if (IsReverseLorelei(kind))
                return direction < 0 ? -10.0 : 330.0;
            return direction < 0 ? 170.0 : 150.0;
        }

        public static double Distance(SideThingKind kind, double ageSeconds)
        {
            double t = Math.Max(0.0, ageSeconds);
            double distance = SideSpeed * t;
            if (kind == SideThingKind.Apocalypse || IsLorelei(kind))
                distance -= ApocalypseDrag * 0.5 * t * t;
            return distance;
        }

        public static double SideX(SideThingKind kind, int direction, double ageSeconds)
            => StartX(kind, direction) - Distance(kind, ageSeconds) * Math.Sign(direction);

        public static float SideAlpha(SideThingKind kind, double ageSeconds)
        {
            if (kind == SideThingKind.Apocalypse || IsLorelei(kind))
                return Math.Max(0f, 1f - (float)(ageSeconds * 3.0));
            return 0.4f;
        }

        public static int TrailEmissionCount(SideThingKind kind)
        {
            if (!HasTrail(kind)) return 0;
            return (int)Math.Ceiling(
                SideLifetimeSeconds(kind) / TrailIntervalSeconds);
        }

        public static bool TrySampleTrail(SideThingKind kind, int eventOrder,
            int direction, int emissionIndex, double ageSeconds,
            out SideTrailSample sample)
        {
            sample = default;
            if (!HasTrail(kind) || emissionIndex < 0 ||
                emissionIndex >= TrailEmissionCount(kind))
                return false;

            double birth = emissionIndex * TrailIntervalSeconds;
            double elapsed = ageSeconds - birth;
            if (birth > ageSeconds || elapsed < 0.0 ||
                elapsed >= TrailLifetimeSeconds)
                return false;

            uint seed = unchecked((uint)eventOrder * 65537u
                + (uint)emissionIndex * 41u
                + (direction > 0 ? 7301u : 9413u));
            float x = (float)SideX(kind, direction, birth);
            float y = Math.Min(160f,
                (float)Math.Floor(Hash(seed) * 141f) + 20f)
                - (float)(elapsed * 30.0);
            float size = (float)((0.3 + 0.2 * Hash(seed + 1u))
                * (1.0 - 0.5 * elapsed / TrailLifetimeSeconds) * 32.0);
            int hueLow = direction > 0
                ? kind == SideThingKind.Apocalypse ? 16 : 128
                : 192;
            int hueSpan = direction > 0
                ? kind == SideThingKind.Apocalypse ? 25 : 43
                : 33;
            float hue = (hueLow + Math.Min(hueSpan,
                (int)Math.Floor(Hash(seed + 2u) * (hueSpan + 1))))
                / 255f;
            float alpha = (float)(0.6 * Math.Min(
                elapsed / 0.06,
                (1.0 - elapsed / TrailLifetimeSeconds) / 0.9));
            if (alpha <= 0f) return false;

            sample = new SideTrailSample(x, y, size, hue, alpha,
                (float)(-540.0 * elapsed * Math.Sign(direction)));
            return true;
        }

        public static bool TrySampleSpark(int eventOrder, int direction,
            out SideSparkSample sample)
        {
            uint seed = unchecked((uint)eventOrder * 47u
                + (direction > 0 ? 9127u : 19213u));
            float x = (direction > 0 ? 0f : 200f)
                + (float)Math.Floor(Hash(seed) * 121f);
            float y = (float)Math.Floor(Hash(seed + 1u) * 181f);
            float hue = Hash(seed + 2u);
            sample = new SideSparkSample(x, y, hue);
            return true;
        }

        public static float Hash(uint n)
            => BackgroundParticleField.Hash(n);
    }
}
