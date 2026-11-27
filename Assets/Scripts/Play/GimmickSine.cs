using System;

namespace InfinityCreating.Play
{
    /// <summary>Normalized UV offset produced by shader_00_sine.</summary>
    public readonly struct GimmickWaveOffset
    {
        public readonly float X;
        public readonly float Y;

        public GimmickWaveOffset(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>
    /// CPU mirror of shader_00_sine for deterministic tests. Y input is GameMaker's top-down
    /// local surface coordinate; the returned Y is already converted for Unity's Y-up texture.
    /// </summary>
    public static class GimmickSineSampler
    {
        const float Pi = (float)Math.PI;
        const float MinPeriod = 0.0001f;

        public static GimmickWaveOffset Sample(in GimmickTransform transform,
            double beat, float localU, float localTopDownV)
        {
            float xPeriod = SafePeriod(transform.WavePeriodX);
            float yPeriod = SafePeriod(transform.WavePeriodY);
            float x = (float)Math.Sin(beat * transform.WaveSpeedX * Pi
                + 180.0 * Pi * localTopDownV / xPeriod) * transform.WaveAmpX / 320f;
            float y = (float)Math.Cos(beat * transform.WaveSpeedY * Pi
                + 180.0 * Pi * localU / yPeriod) * transform.WaveAmpY / 180f;
            return new GimmickWaveOffset(x, -y);
        }

        static float SafePeriod(float period)
            => Math.Abs(period) < MinPeriod ? MinPeriod : period;
    }
}
