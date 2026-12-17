using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    /// <summary>Judgement tiers, matching the game's 0..4 (lower is better).</summary>
    public enum Judge
    {
        Acrit = 0,  // center perfect
        Crit = 1,   // 35..70ms
        Great = 2,  // 70..110ms
        Good = 3,   // 110..150ms (+ late 150..200ms)
        Miss = 4
    }

    /// <summary>Which part of a note produced the judgement (effects depend on it).</summary>
    public enum HitKind
    {
        Chip,       // .vsc 0
        Wide,       // .vsc 1 / 8 (bumper)
        HoldHead,   // .vsc 2, the press
        HoldTick,   // .vsc 2, body beat pieces
        HoldTail,   // .vsc 2, release / end
        Mine,       // .vsc 6 / 7 (dodge)
    }

    public enum NoteKind
    {
        Chip,        // .vsc type 0
        BumperWide,  // .vsc type 1  (200ms window, always acrit)
        BumperChip,  // .vsc type 8  (graded like a chip)
        Hold,        // .vsc type 2
        MineKey,     // .vsc type 6  (must be held at note time)
        MineBumper,  // .vsc type 7
        WideNormal,  // .vsc type 9 / 10 (Custom Songs Mod wide bumper, loose window, acrit)
        WideStrict,  // .vsc type 11 / 12 (wide bumper with graded windows)
        WideMine     // .vsc type 13 / 14 (wide bumper mine, dodged like type 6/7)
    }

    /// <summary>
    /// Timing windows are absolute milliseconds and identical for every note type
    /// (see JUDGEMENT.md; the game stores them in cc.timings = [35,70,110,150,200]).
    /// </summary>
    public static class Windows
    {
        public const double W0 = 35;
        public const double W1 = 70;
        public const double W2 = 110;
        public const double W3 = 150;
        public const double W4 = 200;
    }

    public sealed class LaneNote
    {
        public double Ms;
        public NoteKind Kind;
        public double End;        // hold only
        public double MsPerBeat;  // hold only
        public int Parts;         // hold only
        public int GroupId;       // .vsc timinggroup, 0 = main timeline
        /// <summary>Wide bumper only: bitmask of covered key columns (see <see cref="WideBumper"/>).</summary>
        public int Covered;
    }

    sealed class HoldRuntime
    {
        public LaneNote Note;
        public int Piece = 1;   // the game starts pieces at 1 (obj_pressed_holds_Create: piece:1)
        public bool Held;
    }

    /// <summary>
    /// One completed judgement event. A single session update may contain several events when
    /// a chord is pressed or multiple hold pieces become due in the same frame.
    /// </summary>
    public readonly struct JudgedHit
    {
        public readonly Judge Judge;
        public readonly int Lane;
        public readonly HitKind Kind;
        public readonly bool TimedPress;
        public readonly int ComboAfter;
        public readonly bool Indicator;
        public readonly bool Particles;
            public readonly bool Dust;
            public readonly double NoteMs;
            /// <summary>Timinggroup of the judged note; 0 = main timeline. Drives effect positioning.</summary>
            public readonly int GroupId;
            /// <summary>
            /// Wide bumper columns that were judged (0 for everything else). The lane is the first
            /// covered column, so effects need this mask to centre themselves on the bar.
            /// </summary>
            public readonly int Covered;

            public JudgedHit(Judge judge, int lane, HitKind kind, int comboAfter,
                bool indicator, bool particles, bool dust, double noteMs, int groupId = 0,
                int covered = 0, bool timedPress = false)
            {
                TimedPress = timedPress;
                Judge = judge;
                Lane = lane;
                Kind = kind;
                ComboAfter = comboAfter;
                Indicator = indicator;
                Particles = particles;
                Dust = dust;
                NoteMs = noteMs;
                GroupId = groupId;
                Covered = covered;
            }
    }

    /// <summary>
    /// Headless judgement/scoring core. Feed it time + input state each frame;
    /// it reproduces the game's rules (see JUDGEMENT.md for the source lines).
    /// </summary>
    public sealed class PlaySession
    {
        // obj_note_rendering_Create_0: lanes that can compete for the same physical input.
        // Note Judging Fix and Legacy Note Judging both default to enabled in the original.
        static readonly int[][] BlockLanesByNoteLane =
        {
            new[] { 4 },
            new[] { 4, 5 },
            new[] { 5, 6 },
            new[] { 6 },
            new[] { 0, 1, 5 },
            new[] { 1, 2, 4, 6 },
            new[] { 2, 3, 5 },
        };

        public readonly List<LaneNote>[] Lanes = new List<LaneNote>[7];

        /// <summary>
        /// Notes from a noinput timinggroup. The view draws them, but they never enter the
        /// judgement cursors, the combo or the note count.
        /// </summary>
        public readonly List<LaneNote>[] VisualLanes = new List<LaneNote>[7];

        /// <summary>
        /// Wide bumpers (.vsc type 9..12). They are judged by their own cursor: a press on any
        /// covered key column hits the bar, so they cannot live in a single lane's note list.
        /// </summary>
        public readonly List<LaneNote> WideNotes = new List<LaneNote>();

        /// <summary>Wide bumpers from a noinput timinggroup: drawn, never judged.</summary>
        public readonly List<LaneNote> VisualWideNotes = new List<LaneNote>();

        readonly int[] next = new int[7];
        int nextWide;
        readonly double[] lastHeld = new double[7];
        readonly List<HoldRuntime> holds = new List<HoldRuntime>();
        readonly List<JudgedHit> judgementsThisUpdate = new List<JudgedHit>();
        readonly bool[] lanesBlocked = new bool[7];
        readonly bool[] pressedNow = new bool[7];
        /// <summary>This frame's key edges, so a judgement can report which key it consumed.</summary>
        bool[] pressedKeysThisFrame;
        /// <summary>Key columns whose press already went to a lane note this frame.</summary>
        int pressSpentKeys;

        public int NoteCount { get; private set; }
        public double NoteValue { get { return 1000000.0 / Math.Max(1, NoteCount); } }

        public int Acrit, EarlyCrit, LateCrit, EarlyGreat, LateGreat, EarlyGood, LateGood, EarlyMiss, LateMiss;
        public int Combo, MaxCombo;
        public double AccuracySum;
        public int AccuracyCount;
        public bool Autoplay;
        public double TimingOffsetMs;

        public int Crit { get { return EarlyCrit + LateCrit; } }
        public int Great { get { return EarlyGreat + LateGreat; } }
        public int Good { get { return EarlyGood + LateGood; } }
        public int Miss { get { return EarlyMiss + LateMiss; } }

        public double Score
        {
            get { return (Acrit * 1.01 + Crit * 1.00 + Great * 0.75 + Good * 0.50) * NoteValue; }
        }

        public double MinusScore
        {
            get { return 1010000.0 - ((Crit * 0.01 + Great * 0.26 + Good * 0.51 + Miss * 1.01) * NoteValue); }
        }

        public double Accuracy { get { return AccuracyCount == 0 ? 100.0 : AccuracySum / AccuracyCount; } }

        /// <summary>
        /// <c>global.gamescore</c> (cc_Step_2.gml): the EX score line, <c>3*acrit + 2*crit + great</c>.
        /// Drawn in the HUD's second window (sp_2024cc_score frame 2).
        /// </summary>
        public double GameScore { get { return 3.0 * Acrit + 2.0 * Crit + Great; } }

        /// <summary>
        /// <c>global.x_accuracy</c>: the same judgement weights as <see cref="Accuracy"/> but divided
        /// by 1.01 so an all-a.critical run lands on 100.00 instead of 101.
        /// </summary>
        public double XAccuracy
        {
            get
            {
                if (AccuracyCount == 0) return 100.0;
                return (Acrit * 101.0 + Crit * 100.0 + Great * 75.0 + Good * 50.0) / 1.01 / AccuracyCount;
            }
        }

        /// <summary>Running percentage behind the pacemaker grade; see <see cref="PaceGrade"/>.</summary>
        public double PacePercent
            => PaceGrade.Percent(Acrit, Crit, Great, Good, Miss, AccuracyCount);

        /// <summary>Default judgement windows in milliseconds: acrit / crit / great / good / miss.</summary>
        static readonly double[] DefaultJudgeWindows = { 35, 70, 110, 150, 200 };

        readonly double[] judgeWindows = (double[])DefaultJudgeWindows.Clone();

        /// <summary>Current window width, index 0..4 = acrit / crit / great / good / miss.</summary>
        public double JudgeWindow(int index) => judgeWindows[Math.Clamp(index, 0, 4)];

        /// <summary>Shrinks or widens one window. Scripts call this through set_judge_timing.</summary>
        public void SetJudgeWindow(int index, double milliseconds)
        {
            if (!double.IsFinite(milliseconds)) return;
            judgeWindows[Math.Clamp(index, 0, 4)] = milliseconds;
        }

        public void ResetJudgeWindows()
            => Array.Copy(DefaultJudgeWindows, judgeWindows, judgeWindows.Length);

        /// <summary>Last judgement for the HUD (0..4), -1 when nothing yet.</summary>
        public int LastJudge = -1;

        /// <summary>Lane (0..6) of the most recent judgement, for hit effects.</summary>
        public int LastJudgeLane;

        /// <summary>Which part of the note produced the most recent judgement, for hit effects.</summary>
        public HitKind LastHitKind;
        public double LastJudgeAt = -9999;
        public bool LastJudgeEarly;

        /// <summary>
        /// Every judgement completed by the latest <see cref="Update"/> call, in processing order.
        /// Rendering consumes this list; HUD popup state still uses the Last* fields.
        /// </summary>
        public IReadOnlyList<JudgedHit> JudgementsThisUpdate => judgementsThisUpdate;

        public PlaySession()
        {
            for (int i = 0; i < 7; i++)
            {
                Lanes[i] = new List<LaneNote>();
                VisualLanes[i] = new List<LaneNote>();
                lastHeld[i] = double.NegativeInfinity;
            }
        }

        // ------------------------------------------------------------------ build
        public void Build(VscChart chart, double initialBpm)
        {
            var events = new List<VscEvent>(chart.Events);
            // BPM changes at the same timestamp apply BEFORE notes (verified against .stats_custom).
            events.Sort((a, b) =>
            {
                int c = a.Ms.CompareTo(b.Ms);
                if (c != 0) return c;
                int pa = a.Type == 3 ? 0 : 1;
                int pb = b.Type == 3 ? 0 : 1;
                return pa.CompareTo(pb);
            });

            double bpm = initialBpm > 1 ? initialBpm : 240.0;
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
                    case 3:
                        if (e.Bpm > 1) bpm = e.Bpm;
                        break;
                    case 0:
                        AddNote(e.Lane, NoteKind.Chip, e.Ms, e.GroupId,
                            IsNoInput(chart, e.GroupId));
                        break;
                    case 1:
                        AddNote(4 + e.Lane, NoteKind.BumperWide, e.Ms, e.GroupId,
                            IsNoInput(chart, e.GroupId));
                        break;
                    case 8:
                        AddNote(4 + e.Lane, NoteKind.BumperChip, e.Ms, e.GroupId,
                            IsNoInput(chart, e.GroupId));
                        break;
                    case 9:
                    case 10:
                    case 11:
                    case 12:
                    case 13:
                    case 14:
                        AddWideNote(e.Type, e.Lane, e.Ms, e.GroupId,
                            IsNoInput(chart, e.GroupId));
                        break;
                    case 6:
                        AddNote(e.Lane, NoteKind.MineKey, e.Ms, e.GroupId,
                            IsNoInput(chart, e.GroupId));
                        break;
                    case 7:
                        AddNote(4 + e.Lane, NoteKind.MineBumper, e.Ms, e.GroupId,
                            IsNoInput(chart, e.GroupId));
                        break;
                    case 2:
                    {
                        var group = chart.GroupOrNull(e.GroupId);
                        if (group != null && group.NoInput)
                        {
                            // A fake hold is drawn from head to tail and never judged.
                            if (e.Lane >= 0 && e.Lane < 4)
                                VisualLanes[e.Lane].Add(new LaneNote
                                {
                                    Ms = e.Ms, Kind = NoteKind.Hold, End = e.End,
                                    GroupId = e.GroupId
                                });
                            break;
                        }

                        // A timinggroup may carry its own hold-density tempo; the song BPM map is
                        // untouched, so gmk beat positions stay where the charter put them.
                        double densityBpm = group != null && group.HasDensity
                            ? group.DensityAt(e.Ms, bpm)
                            : bpm;
                        if (!(densityBpm > 1.0)) densityBpm = bpm;
                        double msPerBeat = 60000.0 / densityBpm;
                        int parts = (int)Math.Floor(Math.Max(0, e.End - e.Ms - 150.0) / msPerBeat);
                        var note = new LaneNote
                        {
                            Ms = e.Ms, Kind = NoteKind.Hold, End = e.End,
                            MsPerBeat = msPerBeat, Parts = parts, GroupId = e.GroupId
                        };
                        if (e.Lane >= 0 && e.Lane < 4) Lanes[e.Lane].Add(note);
                        NoteCount += 2 + parts;
                        break;
                    }
                }
            }
        }

        static bool IsNoInput(VscChart chart, int groupId)
            => chart.GroupOrNull(groupId)?.NoInput == true;

        void AddNote(int lane, NoteKind kind, double ms, int groupId, bool noInput)
        {
            if (lane < 0 || lane >= 7) return;
            var note = new LaneNote { Ms = ms, Kind = kind, GroupId = groupId };
            if (noInput)
            {
                VisualLanes[lane].Add(note);
                return;
            }
            Lanes[lane].Add(note);
            NoteCount++;
        }

        /// <summary>
        /// Wide bumpers are stored once, on the first covered column, but judged from their own
        /// cursor because any covered column's key may hit them (Custom Songs Mod wide_loadsong).
        /// </summary>
        void AddWideNote(int type, int lane, double ms, int groupId, bool noInput)
        {
            int covered = WideBumper.MaskFor(type, lane);
            if (covered == 0) return;
            var note = new LaneNote
            {
                Ms = ms,
                Kind = WideBumper.IsMineType(type) ? NoteKind.WideMine
                    : WideBumper.IsStrictType(type) ? NoteKind.WideStrict
                    : NoteKind.WideNormal,
                GroupId = groupId,
                Covered = covered,
            };
            if (noInput)
            {
                VisualWideNotes.Add(note);
                return;
            }
            WideNotes.Add(note);
            NoteCount++;
        }

        /// <summary>
        /// Rebuilds the judgement cursor at a jumpto_beat destination without scoring the notes
        /// that were skipped. Debug jumps therefore do not flood the HUD with misses or keep a
        /// stale score that mixes both sides of the jump.
        /// </summary>
        public void SeekForDebug(double nowMs)
        {
            if (!double.IsFinite(nowMs)) return;
            for (int lane = 0; lane < 7; lane++)
            {
                List<LaneNote> notes = Lanes[lane];
                int low = 0, high = notes.Count;
                double earliest = nowMs - JudgeWindow(4);
                while (low < high)
                {
                    int mid = (low + high) / 2;
                    if (notes[mid].Ms < earliest) low = mid + 1;
                    else high = mid;
                }
                next[lane] = low;
                lastHeld[lane] = double.NegativeInfinity;
            }

            nextWide = FirstPendingIndex(WideNotes, nowMs - JudgeWindow(4));

            holds.Clear();
            judgementsThisUpdate.Clear();
            Array.Clear(lanesBlocked, 0, lanesBlocked.Length);
            Array.Clear(pressedNow, 0, pressedNow.Length);

            Acrit = EarlyCrit = LateCrit = 0;
            EarlyGreat = LateGreat = 0;
            EarlyGood = LateGood = 0;
            EarlyMiss = LateMiss = 0;
            Combo = MaxCombo = 0;
            AccuracySum = 0.0;
            AccuracyCount = 0;
            LastJudge = -1;
            LastJudgeLane = 0;
            LastHitKind = HitKind.Chip;
            LastJudgeAt = -9999.0;
            LastJudgeEarly = false;
        }

        /// <summary>Starts a fresh editor test with a score denominator for the playable suffix.</summary>
        public void SeekForEditor(double startMs)
        {
            SeekForDebug(startMs);
            for (int lane = 0; lane < Lanes.Length; lane++)
            {
                var notes = Lanes[lane];
                next[lane] = FirstPendingIndex(notes, startMs);
                for (int i = 0; i < next[lane]; i++)
                    NoteCount -= notes[i].Kind == NoteKind.Hold ? 2 + notes[i].Parts : 1;
            }
            nextWide = FirstPendingIndex(WideNotes, startMs);
            NoteCount -= nextWide;
        }

        /// <summary>Binary search for the first note at or after <paramref name="earliestMs"/>.</summary>
        static int FirstPendingIndex(List<LaneNote> notes, double earliestMs)
        {
            int low = 0, high = notes.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (notes[mid].Ms < earliestMs) low = mid + 1;
                else high = mid;
            }
            return low;
        }

        // ----------------------------------------------------------------- update
        public double LastUpdateMs { get; private set; }

        public void Update(double nowMs, bool[] keyHeld, bool[] keyPressed)
        {
            LastUpdateMs = nowMs;
            judgementsThisUpdate.Clear();
            Array.Clear(lanesBlocked, 0, lanesBlocked.Length);
            pressedKeysThisFrame = keyPressed;
            pressSpentKeys = 0;

            // A wide bar whose own time has already arrived owns its pressed column over notes that
            // are still early, so the lane pass must not spend that press first. A wide bar that is
            // still ahead reserves nothing: the earlier lane note wins, exactly like two lane notes.
            int reservedKeys = Autoplay ? 0 : ReserveDueWideColumns(nowMs, keyPressed);

            for (int lane = 0; lane < 7; lane++)
            {
                bool inputHeld, pressed;
                if (lane < 4)
                {
                    inputHeld = keyHeld != null && keyHeld[lane];
                    pressed = Autoplay ? false
                        : keyPressed != null && keyPressed[lane] && (reservedKeys & (1 << lane)) == 0;
                    if (inputHeld) lastHeld[lane] = nowMs;
                }
                else
                {
                    int a = lane - 4; // 0=L, 1=M, 2=R
                    inputHeld = BumperHeld(a, keyHeld);
                    pressed = Autoplay ? false : BumperPressed(a, keyPressed, reservedKeys);
                    lastHeld[lane] = Math.Max(lastHeld[lane - 4], lastHeld[lane - 3]);
                }

                pressedNow[lane] = pressed;
                bool held = Autoplay || inputHeld;

                var list = Lanes[lane];
                AutoMiss(lane, list, nowMs, held);

                // First pass only advances auto-misses and decides which lanes may consume this
                // frame's key press. This mirrors obj_note_rendering_Step_0.
                MarkBlockedLanes(lane);

                if (Autoplay && next[lane] < list.Count)
                    AutoplayPress(lane, list[next[lane]], nowMs, held);
            }

            // Second pass: one physical key can map to adjacent bumper and key lanes, so an
            // unblocked lane is the only one that may consume its next note.
            if (!Autoplay)
            {
                for (int lane = 0; lane < 7; lane++)
                {
                    var list = Lanes[lane];
                    if (!lanesBlocked[lane] && pressedNow[lane] && next[lane] < list.Count)
                        TryPress(lane, list[next[lane]], nowMs, BumperHeldOrKey(lane, keyHeld));
                }
            }

            UpdateWide(nowMs, keyPressed, pressSpentKeys);
            UpdateHolds(nowMs, keyHeld);
        }

        /// <summary>
        /// Columns a wide bar that is due right now would use, so the lane pass can leave that press
        /// alone. Only the cursor note can be due first, and mines never take a press.
        /// </summary>
        int ReserveDueWideColumns(double now, bool[] keyPressed)
        {
            if (keyPressed == null || nextWide >= WideNotes.Count) return 0;
            var note = WideNotes[nextWide];
            if (note.Kind == NoteKind.WideMine) return 0;
            double distance = note.Ms - now;
            if (distance > 0 || distance < -JudgeWindow(4)) return 0;
            return FreePressedColumns(note.Covered, keyPressed, 0);
        }

        /// <summary>
        /// Judges the wide-bumper cursor. Custom Songs Mod (wide_step_case.gml / wide_miss.gml):
        /// the normal types take the loose bumper window and always score A.CRITICAL, the strict
        /// types grade like a bumper timing note, and both miss once the 200 ms window has passed.
        /// A hit needs a press on <b>any</b> covered key column (wide_step_pressed.gml).
        ///
        /// <para>A 3-wide-left and a 3-wide-right bar always share columns 1 and 2, so two bars
        /// inside one another's window would both consume the same key press. One press belongs to
        /// one bar: the earlier bar spends the pressed columns and the next bar in the cursor has
        /// to wait for its own press.</para>
        /// </summary>
        void UpdateWide(double now, bool[] keyPressed, int laneSpentKeys)
        {
            double window = JudgeWindow(4);
            // Presses this frame that already hit a lane note first, or an earlier bar.
            int spentColumns = laneSpentKeys;
            while (nextWide < WideNotes.Count)
            {
                var n = WideNotes[nextWide];
                double distance = n.Ms - now;    // > 0: the bar is still ahead
                if (distance > window) break;    // nothing can happen yet

                if (n.Kind == NoteKind.WideMine)
                {
                    // obj_note_rendering_Step_0's mine branch: judged 35 ms after its own time, and
                    // holding ANY covered column inside the 35 ms before it steps on the mine.
                    if (distance > -JudgeWindow(0)) break;
                    bool dodged = Autoplay
                        || !AnyCoveredHeldSince(n.Covered, n.Ms - JudgeWindow(0));
                    JudgeNow(dodged ? Judge.Acrit : Judge.Miss, false, WideBumper.First(n.Covered),
                        HitKind.Mine, indicator: !dodged, particles: false, dust: false,
                        noteMs: n.Ms, groupId: n.GroupId, covered: n.Covered);
                    nextWide++;
                    continue;
                }

                if (!Autoplay && distance < -window)
                {
                    JudgeNow(Judge.Miss, false, WideBumper.First(n.Covered), HitKind.Wide,
                        indicator: true, particles: false, dust: false, noteMs: n.Ms,
                        groupId: n.GroupId, covered: n.Covered);
                    nextWide++;
                    continue;
                }

                int columns = Autoplay
                    ? (distance <= 0 ? n.Covered : 0)
                    : FreePressedColumns(n.Covered, keyPressed, spentColumns);
                if (columns == 0) break;
                spentColumns |= columns;

                bool early = distance >= 0;
                Judge judge;
                if (n.Kind == NoteKind.WideStrict)
                {
                    double abs = Math.Abs(distance);
                    if (abs <= JudgeWindow(0)) judge = Judge.Acrit;
                    else if (abs <= JudgeWindow(1)) judge = Judge.Crit;
                    else if (abs <= JudgeWindow(2)) judge = Judge.Great;
                    else if (abs <= JudgeWindow(3)) judge = Judge.Good;
                    else judge = early ? Judge.Miss : Judge.Good;   // same asymmetry as a chip
                }
                else
                {
                    // The reference compares the signed distance: anything up to 200 ms early or
                    // any lateness before the auto-miss is an acritical.
                    judge = Judge.Acrit;
                }

                JudgeNow(judge, early, WideBumper.First(n.Covered), HitKind.Wide,
                    timedPress: n.Kind == NoteKind.WideStrict, noteMs: n.Ms, groupId: n.GroupId, covered: n.Covered);
                nextWide++;
            }
        }

        /// <summary>
        /// Covered columns that are pressed this frame and not yet spent on an earlier bar.
        /// </summary>
        static int FreePressedColumns(int mask, bool[] pressed, int spentColumns)
        {
            if (pressed == null) return 0;
            int free = 0;
            for (int column = 0; column < WideBumper.Columns && column < pressed.Length; column++)
                if (WideBumper.Covers(mask, column) && pressed[column]
                    && (spentColumns & (1 << column)) == 0)
                    free |= 1 << column;
            return free;
        }

        /// <summary>True when any covered key column was held at or after <paramref name="sinceMs"/>.</summary>
        bool AnyCoveredHeldSince(int mask, double sinceMs)
        {
            for (int column = 0; column < WideBumper.Columns; column++)
                if (WideBumper.Covers(mask, column) && lastHeld[column] >= sinceMs) return true;
            return false;
        }

        void MarkBlockedLanes(int lane)
        {
            var ownNotes = Lanes[lane];
            if (next[lane] >= ownNotes.Count) return;
            double ownMs = ownNotes[next[lane]].Ms;

            int[] competing = BlockLanesByNoteLane[lane];
            for (int i = 0; i < competing.Length; i++)
            {
                int otherLane = competing[i];
                var otherNotes = Lanes[otherLane];
                lanesBlocked[otherLane] |=
                    next[otherLane] >= otherNotes.Count || ownMs < otherNotes[next[otherLane]].Ms;

                // Legacy Note Judging defaults on, so equal timestamps remain playable by both
                // lanes. Turning it off would also block key lanes on equality.
            }
        }

        static bool BumperHeldOrKey(int lane, bool[] held)
        {
            return lane < 4 ? held != null && held[lane] : BumperHeld(lane - 4, held);
        }

        /// <summary>Bumpers share the adjacent lane keys: L = 0|1, M = 1|2, R = 2|3.</summary>
        static bool BumperHeld(int bumper, bool[] held)
        {
            if (held == null) return false;
            switch (bumper)
            {
                case 0: return held[0] || held[1];
                case 1: return held[1] || held[2];
                default: return held[2] || held[3];
            }
        }

        static bool BumperPressed(int bumper, bool[] pressed)
            => BumperPressed(bumper, pressed, 0);

        /// <summary>
        /// Bumper press ignoring key columns already reserved by a wide bar. <paramref name="blocked"/>
        /// holds the columns this frame may not use.
        /// </summary>
        static bool BumperPressed(int bumper, bool[] pressed, int blocked)
        {
            if (pressed == null) return false;
            switch (bumper)
            {
                case 0: return Free(pressed, 0, blocked) || Free(pressed, 1, blocked);
                case 1: return Free(pressed, 1, blocked) || Free(pressed, 2, blocked);
                default: return Free(pressed, 2, blocked) || Free(pressed, 3, blocked);
            }
        }

        static bool Free(bool[] pressed, int column, int blocked)
            => pressed[column] && (blocked & (1 << column)) == 0;

        void AutoMiss(int lane, List<LaneNote> list, double now, bool held)
        {
            while (next[lane] < list.Count)
            {
                var n = list[next[lane]];
                double passed = now - n.Ms; // >0 means the note time is in the past

                if (n.Kind == NoteKind.MineKey || n.Kind == NoteKind.MineBumper)
                {
                    if (passed < JudgeWindow(0)) break;
                    // obj_note_rendering_Step_0 (mine branch): the dodge counts when the key has NOT
                    // been held inside the W0 window before the mine — holding through it is a miss.
                    bool dodged = Autoplay || lastHeld[lane] < n.Ms - JudgeWindow(0);
                    JudgeNow(dodged ? Judge.Acrit : Judge.Miss, false, lane, HitKind.Mine,
                        indicator: !dodged, particles: false, dust: false, noteMs: n.Ms,
                        groupId: n.GroupId);
                    next[lane]++;
                    continue;
                }

                // Autoplay hits ordinary notes at their timestamp, regardless of the miss window.
                if (Autoplay) break;

                double window = n.Kind == NoteKind.Hold ? JudgeWindow(3) : JudgeWindow(4);
                if (passed <= window) break;

                JudgeNow(Judge.Miss, false, lane,
                    n.Kind == NoteKind.Hold ? HitKind.HoldHead : (lane >= 4 ? HitKind.Wide : HitKind.Chip),
                    indicator: true, particles: false, dust: false, noteMs: n.Ms, groupId: n.GroupId);
                if (n.Kind == NoteKind.Hold)
                {
                    // the game judges the head miss twice: once in the generic pass and once
                    // inside add_hold() when the hold was never grabbed (unit count stays 2+parts)
                    JudgeNow(Judge.Miss, false, lane, HitKind.HoldHead,
                        indicator: false, particles: false, dust: false, noteMs: n.Ms,
                        groupId: n.GroupId);
                    holds.Add(new HoldRuntime { Note = n, Held = false });
                }
                next[lane]++;
            }
        }

        void TryPress(int lane, LaneNote n, double now, bool held)
        {
            double distance = n.Ms - now; // >0: note still ahead (early press)
            double abs = Math.Abs(distance);
            bool early = distance >= 0;

            switch (n.Kind)
            {
                case NoteKind.Chip:
                case NoteKind.BumperChip:
                {
                    Judge j;
                    if (abs <= JudgeWindow(0)) j = Judge.Acrit;
                    else if (abs <= JudgeWindow(1)) j = Judge.Crit;
                    else if (abs <= JudgeWindow(2)) j = Judge.Great;
                    else if (abs <= JudgeWindow(3)) j = Judge.Good;
                    else if (abs <= JudgeWindow(4)) j = early ? Judge.Miss : Judge.Good; // asymmetric (see doc)
                    else return; // > 200ms early: ignored entirely
                    JudgeNow(j, early, lane,
                        n.Kind == NoteKind.BumperWide || n.Kind == NoteKind.BumperChip ? HitKind.Wide : HitKind.Chip,
                        noteMs: n.Ms, groupId: n.GroupId, timedPress: true);
                    next[lane]++;
                    MarkPressConsumed(lane);
                    break;
                }
                case NoteKind.BumperWide:
                    // The game compares the signed distance: any hit up to 200ms early, or lateness
                    // before the auto-miss, is an acrit.
                    if (distance <= JudgeWindow(4))
                    {
                        JudgeNow(Judge.Acrit, early, lane, HitKind.Wide, noteMs: n.Ms,
                            groupId: n.GroupId);
                        next[lane]++;
                        MarkPressConsumed(lane);
                    }
                    break;
                case NoteKind.Hold:
                    if (distance <= JudgeWindow(3))
                    {
                        JudgeNow(Judge.Acrit, early, lane, HitKind.HoldHead, noteMs: n.Ms,
                            groupId: n.GroupId);
                        holds.Add(new HoldRuntime { Note = n, Held = true });
                        next[lane]++;
                        MarkPressConsumed(lane);
                    }
                    break;
            }
        }

        /// <summary>
        /// Records which key columns a lane judgement spent this frame. A bumper lane covers two
        /// key columns, so every one of its pressed keys counts as used (the press cannot also
        /// judge a wide bar on the same column).
        /// </summary>
        void MarkPressConsumed(int lane)
        {
            if (lane < 4)
            {
                pressSpentKeys |= 1 << lane;
                return;
            }
            if (pressedKeysThisFrame == null) return;
            int k0, k1;
            switch (lane - 4)
            {
                case 0: k0 = 0; k1 = 1; break;
                case 1: k0 = 1; k1 = 2; break;
                default: k0 = 2; k1 = 3; break;
            }
            if (k0 < pressedKeysThisFrame.Length && pressedKeysThisFrame[k0])
                pressSpentKeys |= 1 << k0;
            if (k1 < pressedKeysThisFrame.Length && pressedKeysThisFrame[k1])
                pressSpentKeys |= 1 << k1;
        }

        void AutoplayPress(int lane, LaneNote n, double now, bool held)
        {
            if (n.Ms - now > 0) return;
            switch (n.Kind)
            {
                case NoteKind.Hold:
                    JudgeNow(Judge.Acrit, false, lane, HitKind.HoldHead, noteMs: n.Ms,
                        groupId: n.GroupId);
                    holds.Add(new HoldRuntime { Note = n, Held = true });
                    next[lane]++;
                    break;
                default:
                    // Mines are handled by AutoMiss.
                    if (n.Kind == NoteKind.Chip || n.Kind == NoteKind.BumperChip || n.Kind == NoteKind.BumperWide)
                    {
                        JudgeNow(Judge.Acrit, false, lane,
                            lane >= 4 ? HitKind.Wide : HitKind.Chip, noteMs: n.Ms,
                            groupId: n.GroupId, timedPress: n.Kind != NoteKind.BumperWide);
                        next[lane]++;
                    }
                    break;
            }
        }

        void UpdateHolds(double now, bool[] keyHeld)
        {
            // Mirrors obj_pressed_holds_Step_0: the key state decides the body pieces, the tail is
            // judged once on release, and the runtime survives until the tail has passed AND every
            // piece has been judged (so dropped holds still miss their remaining pieces).
            for (int i = holds.Count - 1; i >= 0; i--)
            {
                var h = holds[i];
                var note = h.Note;
                int lane = FindLaneOf(note);
                bool pressed = Autoplay || (lane >= 4 ? BumperHeld(lane - 4, keyHeld) : keyHeld[lane]);

                if (pressed)
                {
                    while (h.Piece <= note.Parts && note.Ms + h.Piece * note.MsPerBeat - now <= 0)
                    {
                        JudgeNow(Judge.Acrit, true, lane, HitKind.HoldTick,
                            indicator: false, particles: false, dust: true,
                            noteMs: note.Ms + h.Piece * note.MsPerBeat,
                            groupId: note.GroupId);
                        h.Piece++;
                    }
                }
                else
                {
                    // pieces miss 200ms (timings[4]) after their own time
                    while (h.Piece <= note.Parts && note.Ms + h.Piece * note.MsPerBeat - now < -JudgeWindow(4))
                    {
                        JudgeNow(Judge.Miss, false, lane, HitKind.HoldTick,
                            indicator: true, particles: false, dust: false,
                            noteMs: note.Ms + h.Piece * note.MsPerBeat,
                            groupId: note.GroupId);
                        h.Piece++;
                    }
                }

                if (h.Held && (!pressed || note.End - now <= 0))
                {
                    h.Held = false;
                    if (note.End - now <= JudgeWindow(3))
                        JudgeNow(Judge.Acrit, true, lane, HitKind.HoldTail, noteMs: note.End,
                            groupId: note.GroupId);
                    else JudgeGoodEarly(lane, note.End, note.GroupId); // released >150ms early = early good
                }

                bool keep = note.End - now > 0 || h.Piece <= note.Parts;
                if (!keep || note.End - now < -JudgeWindow(4) * 2) holds.RemoveAt(i);
            }
        }

        int FindLaneOf(LaneNote note)
        {
            for (int lane = 0; lane < 7; lane++)
                if (Lanes[lane].Contains(note)) return lane;
            return 0;
        }

        /// <summary>
        /// obj_pressed_holds_Draw_0 halves alpha after the hold is released or its head is missed.
        /// Re-pressing does not set <c>held</c> back to true, so the dim state is permanent.
        /// </summary>
        public bool IsHoldDimmed(LaneNote note)
        {
            if (note == null) return false;
            for (int i = 0; i < holds.Count; i++)
                if (ReferenceEquals(holds[i].Note, note)) return !holds[i].Held;
            return false;
        }

        /// <summary>
        /// Original note renderer starts at <c>lane.nextNote</c>. Rendering must use this judgement
        /// cursor instead of inferring destruction from Y, because yoffset and negative velocity can
        /// place an unjudged note on either side of the judgement line.
        /// </summary>
        public int NextNoteIndex(int lane)
            => lane >= 0 && lane < Lanes.Length ? next[lane] : 0;

        public bool IsNotePending(int lane, int index)
        {
            if (lane < 0 || lane >= Lanes.Length || index < 0) return false;
            return index >= next[lane];
        }

        /// <summary>Active holds have already advanced nextNote but are still drawn by the hold runtime.</summary>
        public bool IsHoldTracked(LaneNote note)
        {
            if (note == null) return false;
            for (int i = 0; i < holds.Count; i++)
                if (ReferenceEquals(holds[i].Note, note)) return true;
            return false;
        }

        // ------------------------------------------------------------------ judge
        void JudgeNow(Judge j, bool early, int lane, HitKind kind,
            bool indicator = true, bool particles = true, bool dust = true,
            double noteMs = double.NaN, int groupId = 0, int covered = 0, bool timedPress = false)
        {
            LastJudgeLane = lane;
            LastHitKind = kind;
            LastJudge = (int)j;
            LastJudgeAt = j == Judge.Acrit ? 0 : 0; // timestamp filled by caller if needed
            LastJudgeEarly = early;

            switch (j)
            {
                case Judge.Acrit: Acrit++; break;
                case Judge.Crit: if (early) EarlyCrit++; else LateCrit++; break;
                case Judge.Great: if (early) EarlyGreat++; else LateGreat++; break;
                case Judge.Good: if (early) EarlyGood++; else LateGood++; break;
                case Judge.Miss: if (early) EarlyMiss++; else LateMiss++; break;
            }

            if (j == Judge.Miss) Combo = 0;
            else if (j != Judge.Good) Combo++;
            if (Combo > MaxCombo) MaxCombo = Combo;

            AccuracySum += Weight(j);
            AccuracyCount++;
            judgementsThisUpdate.Add(new JudgedHit(j, lane, kind, Combo, indicator, particles, dust,
                noteMs, groupId, covered, timedPress));
        }

        void JudgeGoodEarly(int lane, double noteMs, int groupId = 0)
        {
            LastJudgeLane = lane;
            LastHitKind = HitKind.HoldTail;
            // game passes judgement 3 with early=true -> count_early_good
            LastJudge = (int)Judge.Good;
            LastJudgeEarly = true;
            EarlyGood++;
            // good neither resets nor increases combo
            AccuracySum += Weight(Judge.Good);
            AccuracyCount++;
            judgementsThisUpdate.Add(new JudgedHit(Judge.Good, lane, HitKind.HoldTail, Combo,
                indicator: true, particles: false, dust: false, noteMs, groupId));
        }

        public static double Weight(Judge j)
        {
            switch (j)
            {
                case Judge.Acrit: return 100;
                case Judge.Crit: return 100;
                case Judge.Great: return 75;
                case Judge.Good: return 50;
                default: return 0;
            }
        }

        public bool IsComplete()
        {
            for (int lane = 0; lane < 7; lane++)
                if (next[lane] < Lanes[lane].Count) return false;
            return nextWide >= WideNotes.Count && holds.Count == 0;
        }

        public IEnumerable<LaneNote> LaneNotes(int lane) { return Lanes[lane]; }

        /// <summary>noinput notes for a lane; drawn only, never judged.</summary>
        public IEnumerable<LaneNote> VisualLaneNotes(int lane) { return VisualLanes[lane]; }

        /// <summary>Wide bumpers in chart order (judged from their own cursor).</summary>
        public IReadOnlyList<LaneNote> WideLaneNotes => WideNotes;

        /// <summary>noinput wide bumpers; drawn only, never judged.</summary>
        public IReadOnlyList<LaneNote> VisualWideLaneNotes => VisualWideNotes;

        /// <summary>Rendering must hide a wide bar as soon as its cursor consumed it.</summary>
        public bool IsWideNotePending(int index)
            => index >= nextWide && index < WideNotes.Count;
    }
}
