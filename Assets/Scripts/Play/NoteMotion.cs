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
        public const int LaneCount = 7;

        /// <summary>Wave phase constant from the original: sin(distance * 0.006578947368421052).</summary>
        public const double WavePhasePerMs = 0.006578947368421052;

        /// <summary>Original scroll multiplier: scrollspeed × scrollind × velocity.</summary>
        public static double ScrollMultiplier(double scrollSpeed, double laneScroll, double velocity)
            => scrollSpeed * laneScroll * velocity;

        /// <summary>Original gmlNoteModsX: a two-beat lateral envelope plus xoffset.</summary>
        public static double XFromValues(double beatAtTime, double distance, double xOffset, double beatMotion)
        {
            if (beatMotion == 0 && double.IsFinite(beatAtTime) && double.IsFinite(distance))
                return xOffset;

            double beat = (beatAtTime + 0.3) % 2.0;
            double f = beat % 1.0;
            double amount = 0.0;
            if (f < 0.3)
            {
                amount = f / 0.3;
                amount *= amount;
            }
            else if (f < 0.7)
            {
                amount = 1.0 - (f - 0.3) / 0.4;
                amount = 1.0 - (1.0 - amount) * (1.0 - amount);
            }
            return xOffset + beatMotion / 100.0 * 11.0 * amount
                * (beat < 1.0 ? 1.0 : -1.0) * Math.Sin(distance / 60.0 + Math.PI / 2.0);
        }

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
        /// Applies the two boost branches verified in csmNoteMods.gml / NoteMods.gml.
        /// Custom Gimmicks only applies a per-lane boost while the global distance is nonzero;
        /// the base path keeps the original zero-time fallback of -boostDistance.
        /// </summary>
        public static double ApplyBoost(double y, double distance, double boostTime, double boostDistance, bool custom)
        {
            if (custom)
            {
                if (boostDistance == 0) return y;
                if (distance < boostTime && boostTime > 0)
                    y += -boostDistance + boostDistance * Math.Pow((boostTime - distance) / boostTime, 3);
                else
                    y -= boostDistance;
                return y;
            }

            if (boostTime == 0) return y - boostDistance;
            double progress = Math.Clamp((boostTime - distance) / boostTime, 0, 1);
            return y - boostDistance + boostDistance * Math.Pow(progress, 3);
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

    /// <summary>
    /// One frame of already-evaluated note-motion values. Creating this snapshot performs each
    /// timeline lookup once per frame; the note loop only performs arithmetic.
    /// </summary>
    public sealed class NoteMotionSnapshot
    {
        public double TimeMs;
        public double Beat;
        public double Bpm;
        public double ScrollSpeed;
        public double Velocity;
        public double Driven;
        public double Wave;
        public double YOffset;
        public double BoostTime;
        public double BoostDistance;
        public double XOffset;
        public double BeatMotion;
        public double NoteRotation;
        public double NoteAlpha;
        public double BackgroundAlpha = 1.0;
        public double HoldOverlayAlpha = 1.0;
        public double FreezeTimeMs;
        public double DrawUntilMs = double.MaxValue;
        public double ScrollTimeMs;
        public bool CustomBoost;

        internal readonly double[] laneScroll = new double[NoteMotion.LaneCount];
        internal readonly double[] laneYOffset = new double[NoteMotion.LaneCount];
        internal readonly double[] laneSecondaryYOffset = new double[NoteMotion.LaneCount];
        internal readonly double[] laneBoostTime = new double[NoteMotion.LaneCount];
        internal readonly double[] laneBoostDistance = new double[NoteMotion.LaneCount];
        internal readonly double[] laneXOffset = new double[NoteMotion.LaneCount];
        internal readonly double[] laneNoteAlpha = new double[NoteMotion.LaneCount];

        public double BeatsPerSecond => Bpm / 60.0;

        /// <summary>Original TARGET_Y_POS(): 144 - driven * bps * scrollspeed * velocity * 22.</summary>
        public double JudgementLineY =>
            144.0 - Driven * BeatsPerSecond * ScrollSpeed * Velocity * 22.0;

        public double LaneScroll(int lane) => laneScroll[lane];
        public double LaneYOffset(int lane) => laneYOffset[lane] + laneSecondaryYOffset[lane];
        public double LaneBoostTime(int lane) => laneBoostTime[lane];
        public double LaneBoostDistance(int lane) => laneBoostDistance[lane];
        public double LaneXOffset(int lane) => laneXOffset[lane];
        public double Alpha(int lane) => laneNoteAlpha[lane];

        public double ScrollForLane(int lane) => ScrollSpeed * LaneScroll(lane) * Velocity;

        public double X(double distance, int lane) =>
            NoteMotion.XFromValues(Beat, distance, LaneXOffset(lane), BeatMotion);

        /// <summary>GameMaker-space Y before the Unity y-axis mirroring.</summary>
        public double Y(double distance, int lane)
        {
            // The B offset shifts the sampled scroll distance before wave and boost.
            distance -= laneSecondaryYOffset[lane];
            double y = NoteMotion.YFromScroll(
                distance,
                laneYOffset[lane],
                Driven,
                BeatsPerSecond,
                ScrollForLane(lane),
                Wave);
            return NoteMotion.ApplyBoost(y, distance, LaneBoostTime(lane),
                LaneBoostDistance(lane), CustomBoost);
        }

        public double FutureDistance(int lane)
        {
            return NoteMotion.FutureDistance(
                0.0,
                laneYOffset[lane],
                Driven,
                BeatsPerSecond,
                ScrollForLane(lane),
                Wave,
                LaneBoostTime(lane),
                LaneBoostDistance(lane)) + laneSecondaryYOffset[lane];
        }
    }

    /// <summary>
    /// Deterministic sampler for the common note-motion mods supported in this milestone.
    /// It is stateless: pause, seek, restart and offline export all sample the same timeline.
    /// </summary>
    public static class NoteMotionSampler
    {
        public const double DefaultBoostTime = 300.0;
        static readonly string[] LaneScrollTracks = BuildLaneTracks("scrollind");
        static readonly string[] LaneYOffsetTracks = BuildLaneTracks("yoffsetind");
        static readonly string[] LaneSecondaryYOffsetTracks = BuildLaneTracks("yoffsetindb");
        static readonly string[] LaneBoostTimeTracks = BuildLaneTracks("boost_timeind");
        static readonly string[] LaneBoostDistanceTracks = BuildLaneTracks("boost_distanceind");
        static readonly string[] LaneXOffsetTracks = BuildLaneTracks("xoffsetind");
        static readonly string[] LaneSecondaryXOffsetTracks = BuildLaneTracks("xoffsetindb");
        static readonly string[] LaneNoteAlphaTracks = BuildLaneTracks("notealpind");

        public static NoteMotionSnapshot Sample(VsmTimeline timeline, double visualTimeMs, double noteSpeed)
            => SampleInto(new NoteMotionSnapshot(), timeline, visualTimeMs, noteSpeed);

        /// <summary>Refills one reusable snapshot; gameplay calls this version once per frame.</summary>
        public static NoteMotionSnapshot SampleInto(NoteMotionSnapshot s, VsmTimeline timeline,
            double visualTimeMs, double noteSpeed)
        {
            s ??= new NoteMotionSnapshot();
            s.TimeMs = visualTimeMs;
            s.Beat = timeline != null ? timeline.BeatAtTime(visualTimeMs) : visualTimeMs / 500.0;
            s.Bpm = timeline != null ? timeline.BpmAtTime(visualTimeMs) : 240.0;
            s.ScrollSpeed = NoteMotion.SpeedToScroll(noteSpeed);
            s.Velocity = 1.0;
            s.Driven = 0.0;
            s.Wave = 0.0;
            s.YOffset = 0.0;
            s.BoostTime = DefaultBoostTime;
            s.BoostDistance = 0.0;
            s.XOffset = 0.0;
            s.BeatMotion = 0.0;
            s.NoteRotation = 0.0;
            s.NoteAlpha = 1.0;
            s.BackgroundAlpha = 1.0;
            s.HoldOverlayAlpha = 1.0;
            s.FreezeTimeMs = 0.0;
            s.DrawUntilMs = double.MaxValue;
            s.ScrollTimeMs = visualTimeMs;
            s.CustomBoost = string.Equals(timeline?.ObjectName, "obj_custom_gimmick",
                StringComparison.OrdinalIgnoreCase);
            if (timeline == null)
            {
                for (int lane = 0; lane < NoteMotion.LaneCount; lane++)
                {
                    s.laneScroll[lane] = 1.0;
                    s.laneYOffset[lane] = 0.0;
                    s.laneSecondaryYOffset[lane] = 0.0;
                    s.laneBoostTime[lane] = 2.0 * DefaultBoostTime;
                    s.laneBoostDistance[lane] = 0.0;
                    s.laneXOffset[lane] = 0.0;
                    s.laneNoteAlpha[lane] = 1.0;
                }
                return s;
            }

            s.ScrollSpeed = timeline.ValueAt("scrollspeed", visualTimeMs, s.ScrollSpeed);
            s.Velocity = timeline.ValueAt("velocity", visualTimeMs, 1.0);
            s.Driven = timeline.ValueAt("driven", visualTimeMs, 0.0);
            s.Wave = timeline.ValueAt("wave", visualTimeMs, 0.0);
            double primaryYOffset = timeline.ValueAt("yoffset", visualTimeMs, 0.0);
            double secondaryYOffset = timeline.ValueAt("yoffsetb", visualTimeMs, 0.0);
            s.YOffset = primaryYOffset + secondaryYOffset;
            s.BoostTime = timeline.ValueAt("boost_time", visualTimeMs, DefaultBoostTime);
            s.BoostDistance = timeline.ValueAt("boost_distance", visualTimeMs, 0.0);
            s.XOffset = timeline.ValueAt("xoffset", visualTimeMs, 0.0)
                + timeline.ValueAt("xoffsetb", visualTimeMs, 0.0);
            s.BeatMotion = timeline.ValueAt("beat", visualTimeMs, 0.0);
            s.NoteRotation = timeline.ValueAt("noterot", visualTimeMs, 0.0);
            s.NoteAlpha = timeline.ValueAt("notealp", visualTimeMs, 1.0);
            s.BackgroundAlpha = timeline.ValueAt("bgalph", visualTimeMs, 1.0);
            s.HoldOverlayAlpha = timeline.ValueAt("holdoverlayalpha", visualTimeMs, 1.0);
            s.FreezeTimeMs = timeline.ValueAt("freeze", visualTimeMs, 0.0);
            s.DrawUntilMs = timeline.ValueAt("drawuntil", visualTimeMs, double.MaxValue);
            s.ScrollTimeMs = s.FreezeTimeMs == 0.0 ? visualTimeMs : s.FreezeTimeMs;

            for (int lane = 0; lane < NoteMotion.LaneCount; lane++)
            {
                s.laneScroll[lane] = timeline.ValueAt(
                    LaneScrollTracks[lane], visualTimeMs, 1.0);
                s.laneYOffset[lane] = primaryYOffset
                    + timeline.ValueAt(LaneYOffsetTracks[lane], visualTimeMs, 0.0);
                s.laneSecondaryYOffset[lane] = secondaryYOffset
                    + timeline.ValueAt(LaneSecondaryYOffsetTracks[lane], visualTimeMs, 0.0);
                s.laneBoostTime[lane] = s.BoostTime
                    + timeline.ValueAt(
                        LaneBoostTimeTracks[lane], visualTimeMs, DefaultBoostTime);
                s.laneBoostDistance[lane] = s.BoostDistance == 0
                    ? 0.0
                    : s.BoostDistance + timeline.ValueAt(
                        LaneBoostDistanceTracks[lane], visualTimeMs, 0.0);
                s.laneXOffset[lane] = s.XOffset
                    + timeline.ValueAt(LaneXOffsetTracks[lane], visualTimeMs, 0.0)
                    + timeline.ValueAt(LaneSecondaryXOffsetTracks[lane], visualTimeMs, 0.0);
                s.laneNoteAlpha[lane] = s.NoteAlpha
                    * timeline.ValueAt(LaneNoteAlphaTracks[lane], visualTimeMs, 1.0);
            }
            return s;
        }

        static string[] BuildLaneTracks(string prefix)
        {
            var names = new string[NoteMotion.LaneCount];
            for (int lane = 0; lane < names.Length; lane++)
                names[lane] = prefix + lane;
            return names;
        }

        /// <summary>
        /// Compatibility factory for callers that still use the old scalar fields on
        /// PlayfieldView. New gameplay code uses the timeline-based sampler above.
        /// </summary>
        public static NoteMotionSnapshot Legacy(double timeMs, double noteSpeed, double yOffset,
            double driven, double beatsPerSecond, double wave)
        {
            var s = new NoteMotionSnapshot
            {
                TimeMs = timeMs,
                Beat = timeMs / Math.Max(1e-9, beatsPerSecond * 500.0),
                Bpm = beatsPerSecond * 60.0,
                ScrollSpeed = NoteMotion.SpeedToScroll(noteSpeed),
                Velocity = 1.0,
                Driven = driven,
                Wave = wave,
                YOffset = yOffset,
                NoteAlpha = 1.0,
                BoostTime = DefaultBoostTime,
                ScrollTimeMs = timeMs,
                CustomBoost = false,
            };
            for (int lane = 0; lane < NoteMotion.LaneCount; lane++)
            {
                s.laneScroll[lane] = 1.0;
                s.laneYOffset[lane] = yOffset;
                s.laneBoostTime[lane] = DefaultBoostTime;
                s.laneNoteAlpha[lane] = 1.0;
            }
            return s;
        }
    }
}
