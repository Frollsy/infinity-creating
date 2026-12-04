using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// The running grade shown by the original's <c>op_pacemaker</c> block (cc_Draw_0, "当前评级").
    ///
    /// <para>The average is taken over every judged note with the original's per-judgement weights
    /// <c>[101, 100, 75, 50, 0]</c> (handle_judgement.gml: <c>cc.pace_total += [101,100,75,50,0][arg0]</c>),
    /// which is why the top value is 101% and every band above 100% exists.</para>
    ///
    /// <para>Thresholds and colours are copied from <c>cc_Create_0.pace_update</c>; the upper bound of
    /// each band is exclusive, exactly as the original's <c>&gt;= x &amp;&amp; &lt; y</c> chain reads.</para>
    /// </summary>
    public readonly struct PaceBand
    {
        public readonly int Index;
        public readonly string Label;
        public readonly int Rgb;
        /// <summary>Lower edge of the band; the delta string is measured from here.</summary>
        public readonly double Base;
        public readonly double Min;
        public readonly double Max;

        public PaceBand(int index, string label, int rgb, double baseValue, double min, double max)
        {
            Index = index;
            Label = label;
            Rgb = rgb;
            Base = baseValue;
            Min = min;
            Max = max;
        }

        public float R => ((Rgb >> 16) & 0xFF) / 255f;
        public float G => ((Rgb >> 8) & 0xFF) / 255f;
        public float B => (Rgb & 0xFF) / 255f;
    }

    public static class PaceGrade
    {
        /// <summary>Per-judgement weights (acrit / crit / great / good / miss), from handle_judgement.gml.</summary>
        public static readonly int[] Weights = { 101, 100, 75, 50, 0 };

        /// <summary>Highest reachable average (every note an a.critical).</summary>
        public const double MaxPercent = 101.0;

        static readonly PaceBand[] Bands =
        {
            new PaceBand(0, "E", 8421504, 0.0, 0.0, 60.0),
            new PaceBand(1, "D", 6776317, 60.0, 60.0, 80.0),
            new PaceBand(2, "C", 5800701, 80.0, 80.0, 85.0),
            new PaceBand(3, "B", 5826815, 85.0, 85.0, 90.0),
            new PaceBand(4, "A", 8060761, 90.0, 90.0, 95.0),
            new PaceBand(5, "AA", 16769371, 95.0, 95.0, 98.0),
            new PaceBand(6, "S", 16741283, 98.0, 98.0, 99.0),
            new PaceBand(7, "S+", 16733664, 99.0, 99.0, 100.0),
            new PaceBand(8, "SS", 12871423, 100.0, 100.0, 100.4),
            new PaceBand(9, "SS+", 16727807, 100.4, 100.4, 100.8),
            new PaceBand(10, "V", 11960319, 100.8, 100.8, 100.9),
            new PaceBand(11, "V+", 7209215, 100.9, 100.9, 101.0),
            new PaceBand(12, "VS", 16777215, 101.0, 101.0, double.PositiveInfinity),
        };

        public static int BandCount => Bands.Length;
        public static PaceBand Band(int index) => Bands[Math.Clamp(index, 0, Bands.Length - 1)];

        /// <summary>Band for a running percentage; anything at or above 101 clamps to VS.</summary>
        public static PaceBand Evaluate(double percent)
        {
            if (!double.IsFinite(percent) || percent <= 0.0) return Bands[0];
            for (int i = 0; i < Bands.Length; i++)
                if (percent >= Bands[i].Min && percent < Bands[i].Max) return Bands[i];
            return Bands[Bands.Length - 1];
        }

        /// <summary>
        /// <c>pace_total / pace_amount</c>. <paramref name="judged"/> is the number of notes that were
        /// scored (the original's <c>pace_amount</c>); zero before the first judgement.
        /// </summary>
        public static double Percent(int acrit, int crit, int great, int good, int miss, int judged)
        {
            if (judged <= 0) return 0.0;
            double total = (acrit * (double)Weights[0]) + (crit * (double)Weights[1])
                           + (great * (double)Weights[2]) + (good * (double)Weights[3])
                           + (miss * (double)Weights[4]);
            return total / judged;
        }

        /// <summary>The original's <c>pace_string</c>: the distance above the band's lower edge.</summary>
        public static string DeltaText(double percent, in PaceBand band)
        {
            double delta = percent - band.Base;
            return "+" + delta.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>One band per line, for diagnostics.</summary>
        public static string Describe(double percent)
        {
            var band = Evaluate(percent);
            return $"{percent:0.00}% {band.Label} {DeltaText(percent, band)}";
        }
    }
}
