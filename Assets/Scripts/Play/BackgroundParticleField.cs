using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// One visible ambient diamond sample in the original 320x180, Y-down coordinate space.
    /// </summary>
    public readonly struct BackgroundParticleSample
    {
        public BackgroundParticleSample(float x, float y, float velocityX, float velocityY,
            float ageTicks, float alpha, int frame, float hue)
        {
            X = x;
            Y = y;
            VelocityX = velocityX;
            VelocityY = velocityY;
            AgeTicks = ageTicks;
            Alpha = alpha;
            Frame = frame;
            Hue = hue;
        }

        public readonly float X;
        public readonly float Y;
        public readonly float VelocityX;
        public readonly float VelocityY;
        public readonly float AgeTicks;
        public readonly float Alpha;
        public readonly int Frame;
        public readonly float Hue;
    }

    /// <summary>
    /// Deterministic model of the gameplay's ambient <c>o_songgameplay_particlesystem</c> dust.
    /// The source emits on a 60 Hz tick clock, independent of the renderer's frame rate. Its
    /// values are reconstructed from the absolute emission index, so pause, restart and seeking
    /// do not depend on retained particle state.
    /// </summary>
    public static class BackgroundParticleField
    {
        public const int Disabled = 0;
        public const int Strong = 1;
        public const int Medium = 2;
        public const int Weak = 3;

        // o_songgameplay_particlesystem_Step_0: timer += delta_s * 60; while (timer >= 2).
        public const int EmissionIntervalTicks = 2;
        public const int LifetimeTicks = 120;
        public const double TickMs = 1000.0 / 60.0;
        public const double LifetimeMs = LifetimeTicks * TickMs;
        public const double EmissionIntervalMs = EmissionIntervalTicks * TickMs;
        public const float SpeedPerTick = 1.5f;

        // The original cc defaults are both 0.5. They are in GameMaker's Y-down space.
        public const float DriftXPerTick = 0.5f;
        public const float DriftYPerTick = 0.5f;

        public const float CullLeft = -50f;
        public const float CullRight = 370f;
        public const float CullTop = -50f;
        public const float CullBottom = 230f;

        public static int ClampDensity(int density)
        {
            if (density < Disabled) return Disabled;
            if (density > Weak) return Weak;
            return density;
        }

        /// <summary>
        /// GML uses <c>repeat ((1 / op_bgparticles) + 1)</c>, and GameMaker repeats by the rounded
        /// count. This gives 2 / 2 / 1 particles for the strong / medium / weak settings.
        /// </summary>
        public static int ParticlesPerEmission(int density)
        {
            density = ClampDensity(density);
            if (density == Disabled) return 0;
            return (int)Math.Round(1.0 / density + 1.0, MidpointRounding.AwayFromZero);
        }

        public static double BirthMs(double chartStartMs, long emissionIndex)
        {
            return chartStartMs + emissionIndex * EmissionIntervalMs;
        }

        public static long FirstLiveEmission(double chartStartMs, double nowMs)
        {
            double raw = Math.Ceiling((nowMs - LifetimeMs - chartStartMs) / EmissionIntervalMs);
            return raw <= 0 ? 0 : (long)raw;
        }

        public static long LastStartedEmission(double chartStartMs, double nowMs)
        {
            double raw = Math.Floor((nowMs - chartStartMs) / EmissionIntervalMs);
            return raw < 0 ? -1 : (long)raw;
        }

        /// <summary>
        /// Samples a particle without mutable RNG state. Every pair in one emission shares its
        /// source X/Y, while velocity and sprite frame are independently derived.
        /// </summary>
        public static bool TrySample(double chartStartMs, double nowMs, long emissionIndex,
            int particleIndex, int density, out BackgroundParticleSample sample)
        {
            sample = default;
            density = ClampDensity(density);
            int particles = ParticlesPerEmission(density);
            if (emissionIndex < 0 || particleIndex < 0 || particleIndex >= particles) return false;

            double birthMs = BirthMs(chartStartMs, emissionIndex);
            double ageMs = nowMs - birthMs;
            if (ageMs < 0 || ageMs >= LifetimeMs) return false;

            // Match KG's seed for frame = 2 + emissionIndex * 2.
            ulong sourceFrame = 2UL + (ulong)emissionIndex * (ulong)EmissionIntervalTicks;
            uint n = unchecked((uint)(sourceFrame * 19UL + 271UL));
            float sourceX = MathF.Floor(Hash(n) * 321f);
            float sourceY = MathF.Floor(Hash(n + 1) * 181f);

            uint seed = n + 2u + (uint)particleIndex * 5u;
            float velocityX = (Hash(seed) * 2f - 1f) * SpeedPerTick;
            float velocityY = (Hash(seed + 1) * 2f - 1f) * SpeedPerTick;
            int frame = (int)(Hash(seed + 2) * 4f);
            if (frame < 0) frame = 0;
            if (frame > 3) frame = 3;

            float ageTicks = (float)(ageMs / TickMs);
            float x = sourceX + (velocityX + DriftXPerTick) * ageTicks;
            float y = sourceY + (velocityY + DriftYPerTick) * ageTicks;
            if (x < CullLeft || x > CullRight || y < CullTop || y > CullBottom) return false;

            float alpha = 1f - ageTicks / LifetimeTicks;
            if (alpha <= 0f) return false;

            sample = new BackgroundParticleSample(x, y, velocityX, velocityY, ageTicks,
                MathF.Min(1f, alpha), frame, Hash(seed + 3));
            return true;
        }

        /// <summary>KuroakiGimmick's deterministic hash; returns a value in [0, 1).</summary>
        public static float Hash(uint n)
        {
            unchecked
            {
                n = (n ^ n >> 16) * 0x45d9f3b;
                n = (n ^ n >> 16) * 0x45d9f3b;
                return (n ^ n >> 16) / 4294967296f;
            }
        }
    }
}
