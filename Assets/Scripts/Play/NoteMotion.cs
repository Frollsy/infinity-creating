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
        /// <summary>
        /// <c>fieldrot</c> (IC extension): clockwise degrees applied to the whole note layer around
        /// the judgement line midpoint. Rendering-only; judgement and scroll are untouched.
        /// </summary>
        public double FieldRotation;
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
          /// <summary>fieldrotind0..6: per-lane extra clockwise degrees on top of fieldrot.</summary>
          internal readonly double[] laneFieldRotation = new double[NoteMotion.LaneCount];

        // .vsc timinggroup state. Position 0 is the main timeline; GroupIdAt maps a position to the
        // chart's explicit id, which is what "...groupN" track names use.
        double[] groupSpeed = Array.Empty<double>();
        int[] groupIds = Array.Empty<int>();
        string[] groupSuffix = Array.Empty<string>();
        double[] groupXOffset = Array.Empty<double>();
        double[] groupYOffset = Array.Empty<double>();
        double[] groupXOffsetB = Array.Empty<double>();
        double[] groupYOffsetB = Array.Empty<double>();
        double[] groupAlpha = Array.Empty<double>();
          double[] groupRotation = Array.Empty<double>();
          double[] groupFieldRotation = Array.Empty<double>();
          double[] groupScroll = Array.Empty<double>();
        double[] groupVelocity = Array.Empty<double>();

        // Lane x group deltas/factors: index = groupIndex * LaneCount + lane.
        double[] groupLaneXOffset = Array.Empty<double>();
        double[] groupLaneYOffset = Array.Empty<double>();
        double[] groupLaneXOffsetB = Array.Empty<double>();
        double[] groupLaneYOffsetB = Array.Empty<double>();
        double[] groupLaneAlpha = Array.Empty<double>();
        double[] groupLaneScroll = Array.Empty<double>();
        string[] groupLaneXOffsetName = Array.Empty<string>();
        string[] groupLaneYOffsetName = Array.Empty<string>();
        string[] groupLaneXOffsetBName = Array.Empty<string>();
        string[] groupLaneYOffsetBName = Array.Empty<string>();
        string[] groupLaneAlphaName = Array.Empty<string>();
        string[] groupLaneScrollName = Array.Empty<string>();
        int groupCount;

        /// <summary>At least one group always exists (the main timeline).</summary>
        public int GroupCount => groupCount <= 0 ? 1 : groupCount;

        public int GroupIdAt(int index)
            => index >= 0 && index < groupCount ? groupIds[index] : 0;

        int IndexOfGroup(int groupId)
        {
            if (groupCount <= 0) return -1;
            if (groupId == 0) return 0;
            for (int i = 0; i < groupCount; i++)
                if (groupIds[i] == groupId) return i;
            return -1;
        }

        double GroupValue(double[] values, int groupId, double fallback)
        {
            int index = IndexOfGroup(groupId);
            return index >= 0 && index < values.Length ? values[index] : fallback;
        }

        public double GroupSpeed(int groupId) => GroupValue(groupSpeed, groupId, 1.0);
        public double GroupXOffset(int groupId) => GroupValue(groupXOffset, groupId, 0.0);
        public double GroupYOffset(int groupId) => GroupValue(groupYOffset, groupId, 0.0);
        public double GroupXOffsetB(int groupId) => GroupValue(groupXOffsetB, groupId, 0.0);
        public double GroupYOffsetB(int groupId) => GroupValue(groupYOffsetB, groupId, 0.0);
          public double GroupAlpha(int groupId) => GroupValue(groupAlpha, groupId, 1.0);
          public double GroupRotation(int groupId) => GroupValue(groupRotation, groupId, 0.0);
          public double GroupFieldRotation(int groupId) => GroupValue(groupFieldRotation, groupId, 0.0);
          public double GroupScrollFactor(int groupId) => GroupValue(groupScroll, groupId, 1.0);
          public double GroupVelocityFactor(int groupId) => GroupValue(groupVelocity, groupId, 1.0);

        double GroupLaneValue(double[] values, int groupId, int lane, double fallback)
        {
            int group = IndexOfGroup(groupId);
            if (group < 0 || lane < 0 || lane >= NoteMotion.LaneCount) return fallback;
            int index = group * NoteMotion.LaneCount + lane;
            return index < values.Length ? values[index] : fallback;
        }

        public double GroupLaneXOffset(int groupId, int lane)
            => GroupLaneValue(groupLaneXOffset, groupId, lane, 0.0);
        public double GroupLaneYOffset(int groupId, int lane)
            => GroupLaneValue(groupLaneYOffset, groupId, lane, 0.0);
        public double GroupLaneXOffsetB(int groupId, int lane)
            => GroupLaneValue(groupLaneXOffsetB, groupId, lane, 0.0);
        public double GroupLaneYOffsetB(int groupId, int lane)
            => GroupLaneValue(groupLaneYOffsetB, groupId, lane, 0.0);
        public double GroupLaneAlpha(int groupId, int lane)
            => GroupLaneValue(groupLaneAlpha, groupId, lane, 1.0);
        public double GroupLaneScroll(int groupId, int lane)
            => GroupLaneValue(groupLaneScroll, groupId, lane, 1.0);

        /// <summary>Copies the chart's group table; a null chart clears it back to the main group.</summary>
        public void SetGroups(VscChart chart)
        {
            groupCount = chart?.Groups.Count ?? 0;
            EnsureGroupArrays(groupCount);
            for (int i = 0; i < groupCount; i++)
            {
                var source = chart.Groups[i];
                groupIds[i] = source.Id;
                groupSpeed[i] = source.Speed;
                groupSuffix[i] = source.Id > 0 ? GroupModSuffix.Suffix(source.Id) : null;
                ResetGroupValues(i);

                string suffix = groupSuffix[i];
                for (int lane = 0; lane < NoteMotion.LaneCount; lane++)
                {
                    int slot = i * NoteMotion.LaneCount + lane;
                    if (string.IsNullOrEmpty(suffix))
                    {
                        groupLaneXOffsetName[slot] = null;
                        groupLaneYOffsetName[slot] = null;
                        groupLaneXOffsetBName[slot] = null;
                        groupLaneYOffsetBName[slot] = null;
                        groupLaneAlphaName[slot] = null;
                        groupLaneScrollName[slot] = null;
                        continue;
                    }
                    groupLaneXOffsetName[slot] = "xoffsetind" + lane + suffix;
                    groupLaneYOffsetName[slot] = "yoffsetind" + lane + suffix;
                    groupLaneXOffsetBName[slot] = "xoffsetindb" + lane + suffix;
                    groupLaneYOffsetBName[slot] = "yoffsetindb" + lane + suffix;
                    groupLaneAlphaName[slot] = "notealpind" + lane + suffix;
                    groupLaneScrollName[slot] = "scrollind" + lane + suffix;
                }
            }
        }

        void EnsureGroupArrays(int count)
        {
            if (groupSpeed.Length < count) Array.Resize(ref groupSpeed, count);
            if (groupIds.Length < count) Array.Resize(ref groupIds, count);
            if (groupSuffix.Length < count) Array.Resize(ref groupSuffix, count);
            if (groupXOffset.Length < count) Array.Resize(ref groupXOffset, count);
            if (groupYOffset.Length < count) Array.Resize(ref groupYOffset, count);
            if (groupXOffsetB.Length < count) Array.Resize(ref groupXOffsetB, count);
            if (groupYOffsetB.Length < count) Array.Resize(ref groupYOffsetB, count);
            if (groupAlpha.Length < count) Array.Resize(ref groupAlpha, count);
              if (groupRotation.Length < count) Array.Resize(ref groupRotation, count);
              if (groupFieldRotation.Length < count) Array.Resize(ref groupFieldRotation, count);
              if (groupScroll.Length < count) Array.Resize(ref groupScroll, count);
            if (groupVelocity.Length < count) Array.Resize(ref groupVelocity, count);

            int laneSlots = count * NoteMotion.LaneCount;
            if (groupLaneXOffset.Length < laneSlots) Array.Resize(ref groupLaneXOffset, laneSlots);
            if (groupLaneYOffset.Length < laneSlots) Array.Resize(ref groupLaneYOffset, laneSlots);
            if (groupLaneXOffsetB.Length < laneSlots) Array.Resize(ref groupLaneXOffsetB, laneSlots);
            if (groupLaneYOffsetB.Length < laneSlots) Array.Resize(ref groupLaneYOffsetB, laneSlots);
            if (groupLaneAlpha.Length < laneSlots) Array.Resize(ref groupLaneAlpha, laneSlots);
            if (groupLaneScroll.Length < laneSlots) Array.Resize(ref groupLaneScroll, laneSlots);
            if (groupLaneXOffsetName.Length < laneSlots) Array.Resize(ref groupLaneXOffsetName, laneSlots);
            if (groupLaneYOffsetName.Length < laneSlots) Array.Resize(ref groupLaneYOffsetName, laneSlots);
            if (groupLaneXOffsetBName.Length < laneSlots) Array.Resize(ref groupLaneXOffsetBName, laneSlots);
            if (groupLaneYOffsetBName.Length < laneSlots) Array.Resize(ref groupLaneYOffsetBName, laneSlots);
            if (groupLaneAlphaName.Length < laneSlots) Array.Resize(ref groupLaneAlphaName, laneSlots);
            if (groupLaneScrollName.Length < laneSlots) Array.Resize(ref groupLaneScrollName, laneSlots);
        }

        void ResetGroupValues(int index)
        {
            groupXOffset[index] = 0.0;
            groupYOffset[index] = 0.0;
            groupXOffsetB[index] = 0.0;
            groupYOffsetB[index] = 0.0;
              groupAlpha[index] = 1.0;
              groupRotation[index] = 0.0;
              groupFieldRotation[index] = 0.0;
              groupScroll[index] = 1.0;
            groupVelocity[index] = 1.0;
            for (int lane = 0; lane < NoteMotion.LaneCount; lane++)
                ResetGroupLaneValues(index * NoteMotion.LaneCount + lane);
        }

        void ResetGroupLaneValues(int index)
        {
            groupLaneXOffset[index] = 0.0;
            groupLaneYOffset[index] = 0.0;
            groupLaneXOffsetB[index] = 0.0;
            groupLaneYOffsetB[index] = 0.0;
            groupLaneAlpha[index] = 1.0;
            groupLaneScroll[index] = 1.0;
        }

        /// <summary>Reads every "...groupN" track once per frame (identity when absent).</summary>
        internal void SampleGroupMods(VsmTimeline timeline, ModValueStore store, double timeMs)
        {
            for (int i = 0; i < groupCount; i++)
            {
                ResetGroupValues(i);
                string suffix = groupSuffix[i];
                if (string.IsNullOrEmpty(suffix)) continue;
                groupXOffset[i] = ModRead.At(store, timeline, "xoffset" + suffix, timeMs, 0.0);
                groupYOffset[i] = ModRead.At(store, timeline, "yoffset" + suffix, timeMs, 0.0);
                groupXOffsetB[i] = ModRead.At(store, timeline, "xoffsetb" + suffix, timeMs, 0.0);
                groupYOffsetB[i] = ModRead.At(store, timeline, "yoffsetb" + suffix, timeMs, 0.0);
                groupAlpha[i] = ModRead.At(store, timeline, "notealp" + suffix, timeMs, 1.0);
                  groupRotation[i] = ModRead.At(store, timeline, "noterot" + suffix, timeMs, 0.0);
                  groupFieldRotation[i] = ModRead.At(store, timeline, "fieldrot" + suffix, timeMs, 0.0);
                  groupScroll[i] = ModRead.At(store, timeline, "scrollspeed" + suffix, timeMs, 1.0);
                groupVelocity[i] = ModRead.At(store, timeline, "velocity" + suffix, timeMs, 1.0);

                for (int lane = 0; lane < NoteMotion.LaneCount; lane++)
                {
                    int slot = i * NoteMotion.LaneCount + lane;
                    groupLaneXOffset[slot] = ModRead.At(store, timeline,
                        groupLaneXOffsetName[slot], timeMs, 0.0);
                    groupLaneYOffset[slot] = ModRead.At(store, timeline,
                        groupLaneYOffsetName[slot], timeMs, 0.0);
                    groupLaneXOffsetB[slot] = ModRead.At(store, timeline,
                        groupLaneXOffsetBName[slot], timeMs, 0.0);
                    groupLaneYOffsetB[slot] = ModRead.At(store, timeline,
                        groupLaneYOffsetBName[slot], timeMs, 0.0);
                    groupLaneAlpha[slot] = ModRead.At(store, timeline,
                        groupLaneAlphaName[slot], timeMs, 1.0);
                    groupLaneScroll[slot] = ModRead.At(store, timeline,
                        groupLaneScrollName[slot], timeMs, 1.0);
                }
            }
        }

        public double BeatsPerSecond => Bpm / 60.0;

        /// <summary>Original TARGET_Y_POS(): 144 - driven * bps * scrollspeed * velocity * 22.</summary>
        public double JudgementLineY =>
            144.0 - Driven * BeatsPerSecond * ScrollSpeed * Velocity * 22.0;

        public double LaneScroll(int lane) => laneScroll[lane];
        public double LaneYOffset(int lane) => laneYOffset[lane] + laneSecondaryYOffset[lane];
        public double LaneBoostTime(int lane) => laneBoostTime[lane];
        public double LaneBoostDistance(int lane) => laneBoostDistance[lane];
        public double LaneXOffset(int lane) => laneXOffset[lane];
        public double Alpha(int lane) => Alpha(lane, 0);

        /// <summary>Note alpha for a lane in a timinggroup (includes "...groupN" notealp).</summary>
        public double Alpha(int lane, int groupId)
            => laneNoteAlpha[lane] * GroupAlpha(groupId) * GroupLaneAlpha(groupId, lane);

        /// <summary>Noterot plus the group's "...groupN" rotation delta.</summary>
        public double Rotation(int groupId) => NoteRotation + GroupRotation(groupId);

        /// <summary>
        /// fieldrot for one note: the global track plus its lane's <c>fieldrotindN</c> and its
        /// timinggroup's <c>fieldrotgroupN</c>. All three are additive clockwise degrees.
        /// </summary>
        public double FieldRotationFor(int lane, int groupId)
        {
            double laneValue = lane >= 0 && lane < NoteMotion.LaneCount ? laneFieldRotation[lane] : 0.0;
            return FieldRotation + laneValue + GroupFieldRotation(groupId);
        }

        public double ScrollForLane(int lane) => ScrollForLane(lane, 0);

        /// <summary>Effective scroll for a lane in a timinggroup (group 0 = no change).</summary>
        public double ScrollForLane(int lane, int groupId)
            => ScrollSpeed * LaneScroll(lane) * Velocity * GroupSpeed(groupId)
                * GroupScrollFactor(groupId) * GroupVelocityFactor(groupId)
                * GroupLaneScroll(groupId, lane);

        public double X(double distance, int lane) => X(distance, lane, 0);

        public double X(double distance, int lane, int groupId) =>
            NoteMotion.XFromValues(Beat, distance,
                LaneXOffset(lane) + GroupXOffset(groupId) + GroupXOffsetB(groupId)
                + GroupLaneXOffset(groupId, lane) + GroupLaneXOffsetB(groupId, lane),
                BeatMotion);

        /// <summary>GameMaker-space Y before the Unity y-axis mirroring.</summary>
        public double Y(double distance, int lane) => Y(distance, lane, 0);

        /// <summary>GameMaker-space Y for a note that belongs to a timinggroup.</summary>
        public double Y(double distance, int lane, int groupId)
        {
            // The B offsets shift the sampled scroll distance before wave and boost.
            distance -= laneSecondaryYOffset[lane] + GroupYOffsetB(groupId)
                + GroupLaneYOffsetB(groupId, lane);
            double y = NoteMotion.YFromScroll(
                distance,
                laneYOffset[lane] + GroupYOffset(groupId) + GroupLaneYOffset(groupId, lane),
                Driven,
                BeatsPerSecond,
                ScrollForLane(lane, groupId),
                Wave);
            return NoteMotion.ApplyBoost(y, distance, LaneBoostTime(lane),
                LaneBoostDistance(lane), CustomBoost);
        }

        public double FutureDistance(int lane) => FutureDistance(lane, 0);

        public double FutureDistance(int lane, int groupId)
        {
            return NoteMotion.FutureDistance(
                0.0,
                laneYOffset[lane] + GroupYOffset(groupId) + GroupLaneYOffset(groupId, lane),
                Driven,
                BeatsPerSecond,
                ScrollForLane(lane, groupId),
                Wave,
                LaneBoostTime(lane),
                LaneBoostDistance(lane))
                + laneSecondaryYOffset[lane] + GroupYOffsetB(groupId)
                + GroupLaneYOffsetB(groupId, lane);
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
        static readonly string[] LaneFieldRotationTracks = BuildLaneTracks("fieldrotind");

        public static NoteMotionSnapshot Sample(VsmTimeline timeline, double visualTimeMs,
            double noteSpeed, ModValueStore store = null, VscChart chart = null,
            double modTimeMs = double.NaN)
            => SampleInto(new NoteMotionSnapshot(), timeline, visualTimeMs, noteSpeed, store, chart,
                modTimeMs);

        /// <summary>
        /// Refills one reusable snapshot; gameplay calls this version once per frame.
        ///
        /// <para><paramref name="modTimeMs"/> is the time the .vsm mods are sampled at (gimmick time,
        /// which carries <c>op_gimmick_offset</c>), while <paramref name="visualTimeMs"/> keeps driving
        /// the scroll phase so notes do not move when only the effect offset changes. NaN means "same
        /// as the visual time", which is what tests and callers without a gimmick offset use.</para>
        /// </summary>
        public static NoteMotionSnapshot SampleInto(NoteMotionSnapshot s, VsmTimeline timeline,
            double visualTimeMs, double noteSpeed, ModValueStore store = null, VscChart chart = null,
            double modTimeMs = double.NaN)
        {
            double sampleMs = double.IsFinite(modTimeMs) ? modTimeMs : visualTimeMs;
            s ??= new NoteMotionSnapshot();
            s.SetGroups(chart);
            s.TimeMs = visualTimeMs;
            s.Beat = timeline != null ? timeline.BeatAtTime(sampleMs) : sampleMs / 500.0;
            s.Bpm = timeline != null ? timeline.BpmAtTime(sampleMs) : 240.0;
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
            s.FieldRotation = 0.0;
            s.NoteAlpha = 1.0;
            s.BackgroundAlpha = 1.0;
            s.HoldOverlayAlpha = 1.0;
            s.FreezeTimeMs = 0.0;
            s.DrawUntilMs = double.MaxValue;
            s.ScrollTimeMs = visualTimeMs;
            s.CustomBoost = string.Equals(timeline?.ObjectName, "obj_custom_gimmick",
                StringComparison.OrdinalIgnoreCase);            // Every note-motion mod is read through the store first: a custom mpf script driving
            // xoffset / scrollspeed / boost must win over the .vsm value for as long as the
            // timeline is not animating it.
            double Val(string name, double fallback)
                => ModRead.At(store, timeline, name, sampleMs, fallback);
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
                    s.laneFieldRotation[lane] = 0.0;
                }
                return s;
            }

            s.ScrollSpeed = Val("scrollspeed", s.ScrollSpeed);
            s.SampleGroupMods(timeline, store, sampleMs);
            s.Velocity = Val("velocity", 1.0);
            s.Driven = Val("driven", 0.0);
            s.Wave = Val("wave", 0.0);
            double primaryYOffset = Val("yoffset", 0.0);
            double secondaryYOffset = Val("yoffsetb", 0.0);
            s.YOffset = primaryYOffset + secondaryYOffset;
            s.BoostTime = Val("boost_time", DefaultBoostTime);
            s.BoostDistance = Val("boost_distance", 0.0);
            s.XOffset = Val("xoffset", 0.0)
                + Val("xoffsetb", 0.0);
            s.BeatMotion = Val("beat", 0.0);
            s.NoteRotation = Val("noterot", 0.0);
            s.FieldRotation = Val("fieldrot", 0.0);
            s.NoteAlpha = Val("notealp", 1.0);
            s.BackgroundAlpha = Val("bgalph", 1.0);
            s.HoldOverlayAlpha = Val("holdoverlayalpha", 1.0);
            s.FreezeTimeMs = Val("freeze", 0.0);
            s.DrawUntilMs = Val("drawuntil", double.MaxValue);
            s.ScrollTimeMs = s.FreezeTimeMs == 0.0 ? visualTimeMs : s.FreezeTimeMs;

            for (int lane = 0; lane < NoteMotion.LaneCount; lane++)
            {
                s.laneScroll[lane] = Val(LaneScrollTracks[lane], 1.0);
                s.laneYOffset[lane] = primaryYOffset
                    + Val(LaneYOffsetTracks[lane], 0.0);
                s.laneSecondaryYOffset[lane] = secondaryYOffset
                    + Val(LaneSecondaryYOffsetTracks[lane], 0.0);
                s.laneBoostTime[lane] = s.BoostTime
                    + Val(LaneBoostTimeTracks[lane], DefaultBoostTime);
                s.laneBoostDistance[lane] = s.BoostDistance == 0
                    ? 0.0
                    : s.BoostDistance + Val(LaneBoostDistanceTracks[lane], 0.0);
                s.laneXOffset[lane] = s.XOffset
                    + Val(LaneXOffsetTracks[lane], 0.0)
                    + Val(LaneSecondaryXOffsetTracks[lane], 0.0);
                  s.laneNoteAlpha[lane] = s.NoteAlpha
                      * Val(LaneNoteAlphaTracks[lane], 1.0);
                  s.laneFieldRotation[lane] = Val(LaneFieldRotationTracks[lane], 0.0);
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
