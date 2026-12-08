using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Custom Songs Mod "wide bumper" support: one bar that spans three or four of the four key
    /// columns, and a press on <b>any</b> covered column hits it.
    ///
    /// <para>Chart rows are the usual <c>time,type,lane</c> plus two extra types:</para>
    /// <list type="table">
    /// <item><term><c>9</c></term><description>3-wide normal, lane <c>0</c> = columns 0-2,
    /// lane <c>3</c> = columns 1-3 (any other lane counts as left, like the mod).</description></item>
    /// <item><term><c>10</c></term><description>4-wide normal, lane ignored.</description></item>
    /// <item><term><c>11</c> / <c>12</c></term><description>the same two shapes with the graded
    /// "timing" window (crit/great/good), i.e. the mod's strict flag.</description></item>
    /// <item><term><c>13</c> / <c>14</c></term><description>3-wide / 4-wide <b>mine</b>: the same
    /// bars judged like the original mine (6/7) — hold any covered column through it and it
    /// misses, let go and it scores A.CRITICAL.</description></item>
    /// </list>
    ///
    /// <para>Everything here is pure C# so the judgement tests can cover the column math without
    /// Unity (docs/ARCHITECTURE.md R1).</para>
    /// </summary>
    public static class WideBumper
    {
        /// <summary>Key columns a wide bumper can span.</summary>
        public const int Columns = 4;

        /// <summary>Columns 0,1,2 (3-wide left).</summary>
        public const int Left3 = 0b0111;

        /// <summary>Columns 1,2,3 (3-wide right).</summary>
        public const int Right3 = 0b1110;

        /// <summary>Columns 0,1,2,3 (4-wide).</summary>
        public const int Full4 = 0b1111;

        public const int Normal3LeftType = 9;
        public const int Normal4Type = 10;
        public const int Strict3Type = 11;
        public const int Strict4Type = 12;
        public const int Mine3Type = 13;
        public const int Mine4Type = 14;

        public static bool IsWideType(int type)
            => type == Normal3LeftType || type == Normal4Type
               || type == Strict3Type || type == Strict4Type
               || type == Mine3Type || type == Mine4Type;

        /// <summary>True for 11/12: graded windows instead of the single loose bumper window.</summary>
        public static bool IsStrictType(int type)
            => type == Strict3Type || type == Strict4Type;

        /// <summary>True for 13/14: a hazard judged like the original mine, not a hit note.</summary>
        public static bool IsMineType(int type)
            => type == Mine3Type || type == Mine4Type;

        /// <summary>
        /// Covered column mask for a chart row, 0 when the type is not a wide bumper. The mod reads
        /// only <c>lane 3</c> as "right"; every other lane value means the left span.
        /// </summary>
        public static int MaskFor(int type, int lane)
        {
            switch (type)
            {
                case Normal3LeftType:
                case Strict3Type:
                case Mine3Type:
                    return lane == 3 ? Right3 : Left3;
                case Normal4Type:
                case Strict4Type:
                case Mine4Type:
                    return Full4;
                default:
                    return 0;
            }
        }

        /// <summary>Number of covered columns (0..4).</summary>
        public static int Count(int mask)
        {
            int n = 0;
            for (int c = 0; c < Columns; c++)
                if ((mask & (1 << c)) != 0) n++;
            return n;
        }

        /// <summary>First covered column; the note is stored on this lane's judgement anchor.</summary>
        public static int First(int mask)
        {
            for (int c = 0; c < Columns; c++)
                if ((mask & (1 << c)) != 0) return c;
            return 0;
        }

        /// <summary>Last covered column.</summary>
        public static int Last(int mask)
        {
            for (int c = Columns - 1; c >= 0; c--)
                if ((mask & (1 << c)) != 0) return c;
            return 0;
        }

        public static bool Covers(int mask, int column)
            => column >= 0 && column < Columns && (mask & (1 << column)) != 0;

        /// <summary>
        /// X distance from the anchor column's lane centre (the note's motion lane) to the centre of
        /// the bar, in original pixels. 3-wide → one column, 4-wide → one and a half columns.
        /// </summary>
        public static double CenterOffset(int mask)
            => (Last(mask) - First(mask)) * NoteFieldLayout.LaneWidth * 0.5;

        /// <summary>Bar width in original pixels: 23 px per covered column (69 / 92).</summary>
        public static double Width(int mask)
            => Count(mask) * NoteFieldLayout.LaneWidth;

        /// <summary>
        /// Art name suffix shared with Custom Songs Mod: <c>3l</c> / <c>3r</c> / <c>4</c>, prefixed
        /// with <c>timing_normal_</c> for the strict variants.
        /// </summary>
        public static string ArtSuffix(int mask)
        {
            if (Count(mask) >= Columns) return "4";
            return First(mask) >= 1 ? "3r" : "3l";
        }

        /// <summary>
        /// Strict art suffix. The reference exports name the timing frames <c>3sl</c> / <c>3sr</c>
        /// (one extra <c>s</c>), not <c>3l</c> / <c>3r</c>; the 4-wide frame keeps its plain name.
        /// </summary>
        public static string StrictArtSuffix(int mask)
        {
            if (Count(mask) >= Columns) return "4";
            return First(mask) >= 1 ? "3sr" : "3sl";
        }

        /// <summary>
        /// Mine art suffix, following the reference's variant list <c>_3b</c> / <c>_4b</c>. A mine
        /// bar is the same 3/4-column span as its hit counterpart.
        /// </summary>
        public static string MineArtSuffix(int mask)
            => Count(mask) >= Columns ? "4b" : "3b";

        /// <summary>First <c>ind</c> slot reserved for wide bars (7 = 3-wide left).</summary>
        public const int FirstModSlot = 7;

        /// <summary>
        /// The wide-only <c>ind</c> slot of a bar's shape: <c>7</c> = 3-wide left, <c>8</c> = 3-wide
        /// right, <c>9</c> = 4-wide. Mines follow the shape of their mask.
        /// </summary>
        public static int ModSlot(int mask)
            => Count(mask) >= Columns ? FirstModSlot + 2
                : First(mask) >= 1 ? FirstModSlot + 1
                : FirstModSlot;

        /// <summary>Number of wide slots (3): 3-wide left, 3-wide right, 4-wide.</summary>
        public const int ModSlotCount = 3;
    }
}
