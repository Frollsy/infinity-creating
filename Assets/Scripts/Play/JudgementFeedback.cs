using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    public enum JudgementStyle { Modern, Legacy, Graph }

    public sealed class JudgementFeedback
    {
        public const double LifetimeMs = 2000.0 / 3 + 500;
        public readonly struct Mark
        {
            public readonly double Ms;
            public readonly float Offset;
            public readonly Judge Tier;

            public Mark(double ms, double offset, Judge tier)
            {
                Ms = ms;
                Offset = (float)Math.Clamp(offset, -40, 40);
                Tier = tier;
            }
        }

        readonly List<Mark> marks = new List<Mark>();
        public IReadOnlyList<Mark> Marks => marks;
        public double ComboAt { get; private set; } = double.NegativeInfinity;

        static float Remaining(double t)
        {
            float u = (float)Math.Clamp(1 - t, 0, 1);
            return u * u * u * u * u;
        }

        public static float Pop(double age) => 1 + .125f * Remaining(age / 500);
        public static float LegacyY(double age) => 24 + 3 * Remaining(age / 500);
        public static float ComboOffset(double age) => 3 * Remaining(age / 1000);
        public static float TextAlpha(double age) => (float)Math.Clamp(13 - .006 * age, 0, 1);
        public static float MarkAlpha(double age) => (float)Math.Clamp((LifetimeMs - age) / 500, 0, 1);

        public void Clear()
        {
            marks.Clear();
            ComboAt = double.NegativeInfinity;
        }

        public void Advance(double now)
        {
            if (now < ComboAt || (marks.Count > 0 && now < marks[marks.Count - 1].Ms)) Clear();
            int expired = 0;
            while (expired < marks.Count && now - marks[expired].Ms >= LifetimeMs) expired++;
            if (expired > 0) marks.RemoveRange(0, expired);
        }

        public void Record(in JudgedHit hit, double now, double error, double window)
        {
            if (hit.Judge != Judge.Miss) ComboAt = now;
            if (hit.TimedPress && window > 0 && !double.IsNaN(error))
                marks.Add(new Mark(now, 7 * error / window, hit.Judge));
        }
    }
}
