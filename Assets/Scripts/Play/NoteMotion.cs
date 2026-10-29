using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Note motion formulas. Ported from KuroakiGimmick's <c>NoteMotion</c> (the repository's
    /// author released it under the WTFPL), which reconstructs vivid/stasis 6.2.2.2's
    /// <c>csmNoteMods</c> / <c>gmlNoteModsY</c>.
    ///
    /// <para><c>distance</c> is the number of milliseconds until the note's judgement time
    /// (positive = still in the future). All values are in the game's 320x180 space, where the
    /// judge line is y = 144 and y grows downward.</para>
    /// </summary>
    public static class NoteMotion
    {
        /// <summary>Wave phase constant from the original: sin(distance * 0.006578947368421052).</summary>
        public const double WavePhasePerMs = 0.006578947368421052;

        /// <summary>Original scroll multiplier: scrollspeed × scrollind × velocity.</summary>
        public static double ScrollMultiplier(double scrollSpeed, double laneScroll, double velocity)
            => scrollSpeed * laneScroll * velocity;

        /// <summary>Player option "note speed" (1..20) → the game's scrollspeed modifier.</summary>
        public static double SpeedToScroll(double noteSpeed) => (noteSpeed / 5.0) + 1.0;

        /// <summary>
        /// The common scroll term. 144 is the judge line and 0.1 is the original ms→pixel factor;
        /// neither is a tunable parameter.
        /// </summary>
        public static double YFromScroll(double distance, double yOffset, double driven,
            double beatsPerSecond, double scroll, double wave)
        {
            return 144 - (((distance - yOffset) * 0.1) + driven * beatsPerSecond * 22) * scroll
                - (wave == 0 && double.IsFinite(distance) ? 0 : wave * 0.2 * Math.Sin(distance * WavePhasePerMs));
        }

        /// <summary>Full Y including the Custom Gimmicks boost term (only active when boost_distance != 0).</summary>
        public static double Y(double distance, double yOffset, double driven, double beatsPerSecond,
            double scroll, double wave, double boostTime, double boostDistance)
        {
            double y = YFromScroll(distance, yOffset, driven, beatsPerSecond, scroll, wave);
            if (boostDistance != 0)
            {
                y += -boostDistance + (distance < boostTime && boostTime > 0
                    ? boostDistance * Math.Pow((boostTime - distance) / boostTime, 3)
                    : 0);
            }
            return y;
        }

        /// <summary>
        /// Conservative forward cutoff (ms): the largest distance that can still be on screen.
        /// Used to stop iterating once notes are far above the field.
        /// </summary>
        public static double FutureDistance(double alignment, double yOffset, double driven, double beatsPerSecond,
            double scroll, double wave, double boostTime, double boostDistance)
        {
            if (scroll == 0) return double.PositiveInfinity;
            double center = alignment + 144 + yOffset * 0.1 * scroll - driven * beatsPerSecond * 22 * scroll;
            double radius = Math.Abs(wave * 0.2) + Math.Abs(boostDistance);
            double distance = (scroll > 0 ? center + 25 + radius : 205 - center + radius) / (0.1 * Math.Abs(scroll));
            distance = Math.Max(distance, boostDistance != 0 ? Math.Max(0, boostTime) : 0);
            return double.IsFinite(distance) ? distance + 1e-6 : double.PositiveInfinity;
        }
    }
}
