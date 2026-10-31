using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    /// <summary>
    /// Batch-mode verification:
    ///  1. parse every .vsc under Custom Songs and compare event/note counts against
    ///     StreamingAssets/oracle.tsv (produced by the Python reference reader);
    ///  2. run the headless autoplay simulation on a few charts and assert a perfect run
    ///     (all acrit, score == 1,010,000, combo == note count).
    /// </summary>
    public static class ChartTests
    {
        [MenuItem("Infinity/Creating/Run chart tests")]
        public static void RunAll()
        {
            var sb = new StringBuilder();
            int parsed = 0, parseErrors = 0, compared = 0, mismatches = 0;

            var songs = ChartLibrary.Scan(ChartLibrary.DefaultRoot);
            sb.AppendLine("songs=" + songs.Count);

            var oracle = LoadOracle();
            sb.AppendLine("oracle rows=" + oracle.Count);

            foreach (var song in songs)
            {
                double bpmDisplay = ParseBpm(song.BpmDisplay);
                foreach (var diff in song.Difficulties)
                {
                    string path = ChartLibrary.DifficultyPath(song, diff);
                    VscChart chart;
                    try
                    {
                        chart = VscParser.ParseFile(path);
                        parsed++;
                    }
                    catch (Exception ex)
                    {
                        parseErrors++;
                        sb.AppendLine("PARSE ERROR " + song.FolderRel + "/" + diff + ": " + ex.Message);
                        continue;
                    }

                    var session = new Play.PlaySession { Autoplay = true };
                    session.Build(chart, bpmDisplay > 1 ? bpmDisplay * 2 : 240);

                    string key = song.FolderRel + "/" + diff;
                    string warn = chart.Warnings.Count > 0 ? " warnings=" + chart.Warnings.Count : string.Empty;
                    if (warn.Length > 0) sb.AppendLine("WARN " + key + warn);

                    if (oracle.TryGetValue(key, out var expected))
                    {
                        compared++;
                        if (expected.Events != chart.Events.Count || expected.NoteCount != session.NoteCount)
                        {
                            mismatches++;
                            sb.AppendLine(string.Format(
                                "MISMATCH {0}: events {1}/{2} noteCount {3}/{4}",
                                key, chart.Events.Count, expected.Events, session.NoteCount, expected.NoteCount));
                        }
                    }
                }
            }

            sb.AppendLine($"parsed={parsed} parseErrors={parseErrors} compared={compared} mismatches={mismatches}");

            // ---- autoplay assertion on a handful of charts
            string[] probe = { "APO/ENCORE", "APO/Finale", "BLOM/FINALE", "Self/ENCORE" };
            foreach (string key in probe)
            {
                int slash = key.LastIndexOf('/');
                string folder = key.Substring(0, slash);
                string diff = key.Substring(slash + 1);
                var song = songs.Find(s => s.FolderRel == folder);
                if (song == null) { sb.AppendLine("PROBE SKIP " + key); continue; }

                var chart = VscParser.ParseFile(ChartLibrary.DifficultyPath(song, diff));
                double bpmDisplay = ParseBpm(song.BpmDisplay);
                var session = new Play.PlaySession { Autoplay = true };
                session.Build(chart, bpmDisplay > 1 ? bpmDisplay * 2 : 240);

                double maxT = 0;
                foreach (var e in chart.Events)
                {
                    maxT = Math.Max(maxT, e.Ms);
                    if (e.Type == 2) maxT = Math.Max(maxT, e.End);
                }

                for (double t = 0; t <= maxT + 3000; t += 1.0)
                    session.Update(t, new bool[4], new bool[4]);

                bool perfect = session.Miss == 0 && session.Good == 0 && session.Great == 0
                               && session.Crit == 0 && session.Acrit == session.NoteCount;
                sb.AppendLine(string.Format(
                    "PROBE {0}: notes={1} acrit={2} crit={3} great={4} good={5} miss={6} combo={7} score={8:F1} perfect={9}",
                    key, session.NoteCount, session.Acrit, session.Crit, session.Great, session.Good,
                    session.Miss, session.MaxCombo, session.Score, perfect));
            }

            CheckGimmickCrop(sb);
            CheckGimmickProxySampling(sb);
            CheckRenderPriority(sb);
            CheckMineJudgement(sb);
            CheckHoldJudgement(sb);
            CheckMissEffectFlags(sb);
            CheckHoldVisualState(sb);
            CheckOffsetSign(sb);
            CheckComboDustOffsets(sb);
            CheckHitIndicatorFade(sb);
            CheckMultiHitBatch(sb);
            CheckBumperLaneArbitration(sb);
            CheckSongQuery(sb);
            CheckSettingsClamp(sb);
            CheckKeyBindings(sb);
            CheckExternalStorageSchema(sb);
            CheckResourceCachingAndAutoMode(sb);
            CheckBackgroundParticles(sb);
            CheckNoteMotionMods(sb);
            CheckVsmJacketCompatibility(sb);
            CheckVsmCorpus(sb);
            CheckNoteMotionCorpus(sb);
            CheckVspCatalogAndImages(sb);
            CheckVspCorpus(sb);
            CheckChartReloadAndLibrary(sb);
            CheckResultEndTime(sb);
            CheckAppFlow(sb);

            string outPath = Path.Combine(Directory.GetCurrentDirectory(), "TestReport.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log("[Infinity/Creating] test report written to " + outPath + "\n" + sb);
        }

        /// <summary>
        /// Mines (type 6/7) are dodges: letting go through the note is an A.CRITICAL, holding into it
        /// is a miss (obj_note_rendering_Step_0: last_held &lt; note.ms - timings[0]).
        /// </summary>
        static void CheckMineJudgement(StringBuilder sb)
        {
            int fail = 0;

            Play.PlaySession Run(bool holdThrough)
            {
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 6, Lane = 0 });
                var s = new Play.PlaySession();
                s.Build(chart, 240);
                var held = new bool[4];
                var pressed = new bool[4];
                for (double t = 0; t <= 1500; t += 1.0)
                {
                    held[0] = holdThrough;
                    s.Update(t, held, pressed);
                    pressed[0] = false;
                }
                return s;
            }

            var dodge = Run(false);
            bool dodgeOk = dodge.Acrit == 1 && dodge.Miss == 0;
            if (!dodgeOk) fail++;
            sb.AppendLine($"MINE dodge (key released): {dodge.Acrit} acrit / {dodge.Miss} miss -> " + (dodgeOk ? "ok" : "FAIL"));

            var held = Run(true);
            bool heldOk = held.Miss == 1 && held.Acrit == 0;
            if (!heldOk) fail++;
            sb.AppendLine($"MINE held through: {held.Acrit} acrit / {held.Miss} miss -> " + (heldOk ? "ok" : "FAIL"));

            sb.AppendLine("mine checks failed=" + fail);
        }

        /// <summary>
        /// Hold structure (obj_pressed_holds_Step_0): a held hold is all acrit, and a hold dropped
        /// early still misses the remaining pieces (so the chart can finish).
        /// </summary>
        static void CheckHoldJudgement(StringBuilder sb)
        {
            int fail = 0;

            Play.PlaySession Run(double releaseAt)
            {
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 2, Lane = 0, End = 2000 });
                var s = new Play.PlaySession();
                s.Build(chart, 240);          // 240 BPM -> 250ms per beat -> parts = floor((1000-150)/250) = 3
                var held = new bool[4];
                var pressed = new bool[4];
                for (double t = 0; t <= 3000; t += 1.0)
                {
                    bool down = t >= 900 && t < releaseAt;
                    // emulate a key edge so the head press registers once
                    pressed[0] = down && !held[0];
                    held[0] = down;
                    s.Update(t, held, pressed);
                }
                return s;
            }

            var full = Run(3000);
            bool fullOk = full.Acrit == 5 && full.Miss == 0 && full.IsComplete();
            if (!fullOk) fail++;
            sb.AppendLine($"HOLD held through: acrit={full.Acrit} miss={full.Miss} complete={full.IsComplete()} -> " + (fullOk ? "ok" : "FAIL"));

            var dropped = Run(1400);
            bool droppedOk = dropped.Acrit == 2 && dropped.Good == 1 && dropped.Miss == 2 && dropped.IsComplete();
            if (!droppedOk) fail++;
            sb.AppendLine($"HOLD dropped early: acrit={dropped.Acrit} good={dropped.Good} miss={dropped.Miss} complete={dropped.IsComplete()} -> " + (droppedOk ? "ok" : "FAIL"));

            sb.AppendLine("hold checks failed=" + fail);
        }

        /// <summary>
        /// obj_note_rendering_Step_0 passes indicator=true, squares=false, dust=false for passive
        /// misses. A miss caused by an active but too-early press still passes all three flags.
        /// </summary>
        static void CheckMissEffectFlags(StringBuilder sb)
        {
            var passiveChart = new VscChart();
            passiveChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var passive = new Play.PlaySession();
            passive.Build(passiveChart, 240);
            passive.Update(1300, new bool[4], new bool[4]);
            bool passiveOk = passive.JudgementsThisUpdate.Count == 1
                             && passive.JudgementsThisUpdate[0].Judge == Play.Judge.Miss
                             && passive.JudgementsThisUpdate[0].Indicator
                             && !passive.JudgementsThisUpdate[0].Particles
                             && !passive.JudgementsThisUpdate[0].Dust;

            var activeChart = new VscChart();
            activeChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var active = new Play.PlaySession();
            active.Build(activeChart, 240);
            active.Update(800, new[] { true, false, false, false }, new[] { true, false, false, false });
            bool activeOk = active.JudgementsThisUpdate.Count == 1
                            && active.JudgementsThisUpdate[0].Judge == Play.Judge.Miss
                            && active.JudgementsThisUpdate[0].Indicator
                            && active.JudgementsThisUpdate[0].Particles
                            && active.JudgementsThisUpdate[0].Dust;

            int fail = (passiveOk ? 0 : 1) + (activeOk ? 0 : 1);
            sb.AppendLine($"MISS effects passive-indicator-only={passiveOk} active-full={activeOk}");
            sb.AppendLine("miss effect checks failed=" + fail);
        }

        static void CheckHoldVisualState(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 1000, Type = 2, Lane = 0, End = 2500 });
            var session = new Play.PlaySession();
            session.Build(chart, 240);
            var note = session.Lanes[0][0];

            session.Update(900, new bool[4], new bool[4]);
            bool brightBefore = !session.IsHoldDimmed(note);

            session.Update(1000, new[] { true, false, false, false }, new[] { true, false, false, false });
            bool brightHeld = !session.IsHoldDimmed(note);

            session.Update(1200, new bool[4], new bool[4]);
            bool dimmedAfterRelease = session.IsHoldDimmed(note);

            session.Update(1300, new[] { true, false, false, false }, new[] { true, false, false, false });
            bool remainsDimmed = session.IsHoldDimmed(note);

            bool ok = brightBefore && brightHeld && dimmedAfterRelease && remainsDimmed;
            if (!ok)
                sb.AppendLine($"HOLD visual before={brightBefore} held={brightHeld} "
                              + $"released={dimmedAfterRelease} reconnected={remainsDimmed} -> FAIL");
            else
                sb.AppendLine("HOLD visual bright -> dimmed on release -> remains dimmed after reconnect -> ok");
            sb.AppendLine("hold visual checks failed=" + (ok ? 0 : 1));
        }

        /// <summary>
        /// Offset sign, matching the game's cc.offset_ms: judgement reads
        /// <c>currentms - op_timing_offset</c>, so a positive timing offset delays the chart (what you
        /// need when the audio output lags). Visuals add op_visual_offset on top of that.
        /// </summary>
        static void CheckOffsetSign(StringBuilder sb)
        {
            int fail = 0;

            var fake = new FakeClock { NowMs = 1000 };
            var app = new App.AppController(ChartLibrary.DefaultRoot, fake)
            {
                TimingOffsetMs = 40,
                VisualOffsetMs = 10,
            };

            bool judgeOk = Math.Abs(app.JudgeTimeMs - 960) < 0.001;
            bool visualOk = Math.Abs(app.VisualTimeMs - 950) < 0.001;
            if (!judgeOk) fail++;
            if (!visualOk) fail++;
            sb.AppendLine($"OFFSET judge={app.JudgeTimeMs:F0} visual={app.VisualTimeMs:F0} -> "
                          + (judgeOk && visualOk ? "ok" : "FAIL"));

            // a hit 40ms late must be perfect once the timing offset is +40
            Play.PlaySession Hit(double offset)
            {
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
                var s = new Play.PlaySession();
                s.Build(chart, 240);
                var held = new bool[4];
                var pressed = new bool[4];
                s.Update(0, held, pressed);
                held[0] = true;
                pressed[0] = true;
                s.Update(1040 - offset, held, pressed);   // the press lands 40ms late
                return s;
            }

            var shifted = Hit(40);
            var raw = Hit(0);
            bool shiftOk = shifted.Acrit == 1 && raw.Acrit == 0 && raw.Crit == 1;
            if (!shiftOk) fail++;
            sb.AppendLine($"OFFSET late hit: +40 -> acrit={shifted.Acrit}; none -> acrit={raw.Acrit} crit={raw.Crit} "
                          + (shiftOk ? "ok" : "FAIL"));

            sb.AppendLine("offset checks failed=" + fail);
        }

        /// <summary>
        /// o_combodisplay's dust sits at 160 +/- (string_width(combo_text) / 2 + 6).
        /// The sprite font advance is 15 - 7 = 8px, including the trailing separation.
        /// </summary>
        static void CheckComboDustOffsets(StringBuilder sb)
        {
            int[] combos = { 1, 10, 482, 3236 };
            float[] expected = { 10f, 14f, 18f, 22f };
            int fail = 0;
            for (int i = 0; i < combos.Length; i++)
            {
                float actual = View.HudView.ComboDustOffset(combos[i]);
                bool ok = Math.Abs(actual - expected[i]) < 0.001f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "COMBO dust combo={0} offset={1:0.#} expected={2:0.#} -> {3}",
                    combos[i], actual, expected[i], ok ? "ok" : "FAIL"));
            }
            sb.AppendLine("combo dust checks failed=" + fail);
        }

        /// <summary>
        /// obj_noteIndicatorNew fades image_alpha 1 -> 0 from 1/6s over 1/3s with EaseOutExpo.
        /// </summary>
        static void CheckHitIndicatorFade(StringBuilder sb)
        {
            double[] ages = { 1.0 / 6.0, 0.25, 1.0 / 3.0, 0.5 };
            float[] expected = { 1f, 0.1767767f, 0.03125f, 0f };
            int fail = 0;
            for (int i = 0; i < ages.Length; i++)
            {
                float actual = View.HitBoxLayer.AlphaAt(ages[i]);
                bool ok = Math.Abs(actual - expected[i]) < 0.0001f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "HITBOX fade age={0:0.000}s alpha={1:0.0000} expected={2:0.0000} -> {3}",
                    ages[i], actual, expected[i], ok ? "ok" : "FAIL"));
            }
            sb.AppendLine("hitbox fade checks failed=" + fail);
        }

        /// <summary>
        /// A four-key chord is processed inside one Update call. Every lane must remain in the
        /// event batch, rather than only the final LastJudge/LastJudgeLane value.
        /// </summary>
        static void CheckMultiHitBatch(StringBuilder sb)
        {
            var chart = new VscChart();
            for (int lane = 0; lane < 4; lane++)
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = lane });

            var session = new Play.PlaySession();
            session.Build(chart, 240);
            session.Update(999, new bool[4], new bool[4]);
            bool emptyBefore = session.JudgementsThisUpdate.Count == 0;

            session.Update(1000, new[] { true, true, true, true }, new[] { true, true, true, true });
            var hits = session.JudgementsThisUpdate;
            bool ok = emptyBefore && hits.Count == 4 && session.Acrit == 4;
            for (int i = 0; i < hits.Count; i++)
            {
                ok &= hits[i].Lane == i
                      && hits[i].Judge == Play.Judge.Acrit
                      && hits[i].Kind == Play.HitKind.Chip
                      && hits[i].ComboAfter == i + 1;
            }

            session.Update(1001, new[] { true, true, true, true }, new bool[4]);
            bool cleared = session.JudgementsThisUpdate.Count == 0;
            if (!ok || !cleared)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "MULTIHIT events={0} acrit={1} expected=4 lanes 0..3 cleared={2} -> FAIL",
                    hits.Count, session.Acrit, cleared));
            }
            else
            {
                sb.AppendLine("MULTIHIT four-key chord: 4 events / 4 acrit / lanes 0..3 / cleared -> ok");
            }
            sb.AppendLine("multihit checks failed=" + (ok && cleared ? 0 : 1));
        }

        /// <summary>
        /// A timing bumper and a key chip can share the same physical key. The original's default
        /// Note Judging Fix blocks the later lane so a press for the earlier note cannot consume the
        /// later note as an accidental early 150-200ms MISS.
        /// </summary>
        static void CheckBumperLaneArbitration(StringBuilder sb)
        {
            int fail = 0;

            bool Run(bool bumperFirst)
            {
                double bumperMs = bumperFirst ? 1000 : 1200;
                double chipMs = bumperFirst ? 1200 : 1000;
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = bumperMs, Type = 8, Lane = 0 });
                chart.Events.Add(new VscEvent { Ms = chipMs, Type = 0, Lane = 1 });

                var session = new Play.PlaySession();
                session.Build(chart, 240);
                var held = new bool[4];
                var pressed = new bool[4];
                double firstMs = Math.Min(bumperMs, chipMs);
                double secondMs = Math.Max(bumperMs, chipMs);
                int firstLane = bumperFirst ? 4 : 1;
                int secondLane = bumperFirst ? 1 : 4;

                session.Update(firstMs - 1, held, pressed);
                held[1] = true;
                pressed[1] = true;
                session.Update(firstMs, held, pressed);
                bool firstOk = session.JudgementsThisUpdate.Count == 1
                               && session.JudgementsThisUpdate[0].Lane == firstLane
                               && session.Miss == 0;

                held[1] = false;
                pressed[1] = false;
                session.Update(firstMs + 1, held, pressed);

                held[1] = true;
                pressed[1] = true;
                session.Update(secondMs, held, pressed);
                bool secondOk = session.JudgementsThisUpdate.Count == 1
                                && session.JudgementsThisUpdate[0].Lane == secondLane
                                && session.Miss == 0;
                return firstOk && secondOk && session.Acrit == 2;
            }

            bool chipFirst = Run(false);
            bool bumperFirst = Run(true);
            if (!chipFirst) fail++;
            if (!bumperFirst) fail++;
            sb.AppendLine($"BUMPER arbitration chip-first={chipFirst} bumper-first={bumperFirst} -> "
                          + (fail == 0 ? "ok" : "FAIL"));
            sb.AppendLine("bumper arbitration checks failed=" + fail);
        }

        static void CheckSongQuery(StringBuilder sb)
        {
            var songs = new List<SongEntry>
            {
                new SongEntry
                {
                    FolderRel = "alpha", Title = "中文曲目", Artist = "Artist A", BpmDisplay = "120",
                    Difficulties = { "FINALE", "ENCORE" },
                },
                new SongEntry
                {
                    FolderRel = "beta", Title = "Beta Song", Artist = "中文作者", BpmDisplay = "90-180",
                    Difficulties = { "OPENING" },
                },
                new SongEntry
                {
                    FolderRel = "gamma", Title = "Gamma", Artist = "Artist C", BpmDisplay = "Variable",
                    Difficulties = { "FINALE" },
                },
            };

            var query = new SongQuery();
            query.Search = "中文";
            var found = query.Apply(songs);
            bool searchOk = found.Count == 2 && found.Exists(s => s.FolderRel == "alpha")
                                            && found.Exists(s => s.FolderRel == "beta");

            query.Search = string.Empty;
            query.Difficulty = "FINALE";
            var filtered = query.Apply(songs);
            bool filterOk = filtered.Count == 2 && filtered.TrueForAll(s => s.Difficulties.Contains("FINALE"));

            query.Difficulty = string.Empty;
            query.SortMode = SongSortMode.Bpm;
            query.Descending = true;
            var byBpm = query.Apply(songs);
            bool bpmOk = byBpm.Count == 3 && byBpm[0].FolderRel == "alpha"
                                           && byBpm[1].FolderRel == "beta"
                                           && byBpm[2].FolderRel == "gamma";

            query.SortMode = SongSortMode.Title;
            query.Descending = true;
            var byTitle = query.Apply(songs);
            bool titleOk = byTitle.Count == 3 && byTitle[0].FolderRel == "alpha";

            query.Search = "definitely missing";
            bool emptyOk = query.Apply(songs).Count == 0;
            var difficulties = SongQuery.CollectDifficulties(songs);
            bool difficultyListOk = difficulties.Count == 3 && difficulties.Contains("FINALE")
                                    && difficulties.Contains("OPENING") && difficulties.Contains("ENCORE");

            int fail = 0;
            if (!searchOk) fail++;
            if (!filterOk) fail++;
            if (!bpmOk) fail++;
            if (!titleOk) fail++;
            if (!emptyOk) fail++;
            if (!difficultyListOk) fail++;
            sb.AppendLine($"SONG QUERY search={searchOk} filter={filterOk} bpm-sort={bpmOk} "
                          + $"title-sort={titleOk} empty={emptyOk} difficulties={difficultyListOk}");
            sb.AppendLine("song query checks failed=" + fail);
        }

        static void CheckSettingsClamp(StringBuilder sb)
        {
            var settings = new App.AppSettings
            {
                TimingOffsetMs = 999,
                VisualOffsetMs = -999,
                NoteSpeed = 40,
                MusicVolume = -12,
                BackgroundParticleDensity = 99,
                FrameRateIndex = 99,
                VSync = true,
                LaneKeys = new[] { "D", "D", "Space", "" },
                ResolutionWidth = 20,
                ResolutionHeight = 20,
            };
            settings.Clamp();
            bool ok = Math.Abs(settings.TimingOffsetMs - 300) < 0.001
                      && Math.Abs(settings.VisualOffsetMs + 300) < 0.001
                      && settings.NoteSpeed == 20
                      && settings.MusicVolume == 0
                      && settings.BackgroundParticleDensity == 3
                      && settings.FrameRateIndex == 4
                      && settings.VSync
                      && settings.GameplayFrameRate == 120
                      && settings.LaneKeys.Length == 4
                      && settings.LaneKeys[0] == "D"
                      && settings.LaneKeys[1] == "F"
                      && settings.LaneKeys[2] == "J"
                      && settings.LaneKeys[3] == "K"
                      && settings.ResolutionWidth == 640
                      && settings.ResolutionHeight == 360;
            var copy = settings.Clone();
            ok &= copy.TimingOffsetMs == settings.TimingOffsetMs
                  && copy.MusicVolume == settings.MusicVolume
                  && copy.BackgroundParticleDensity == settings.BackgroundParticleDensity
                  && copy.FrameRateIndex == settings.FrameRateIndex
                  && copy.VSync;
            ok &= App.AppSettings.FrameRateOptions.Length == 10
                  && App.AppSettings.FrameRateOptions[0] == 30
                  && App.AppSettings.FrameRateOptions[4] == 120
                  && App.AppSettings.FrameRateOptions[9] == 1000;
            var lowDensity = new App.AppSettings { BackgroundParticleDensity = -9 };
            lowDensity.Clamp();
            ok &= lowDensity.BackgroundParticleDensity == 0;
            sb.AppendLine($"SETTINGS clamp={ok}");
            sb.AppendLine("settings checks failed=" + (ok ? 0 : 1));
        }

        static void CheckKeyBindings(StringBuilder sb)
        {
            int fail = 0;
            var keys = App.LaneKeyBindings.CreateDefaults();
            bool swapOk = App.LaneKeyBindings.AssignWithSwap(keys, 0, "J")
                          && keys[0] == "J" && keys[2] == "D";
            if (!swapOk) fail++;

            var beforeReserved = (string[])keys.Clone();
            bool reservedRejected = !App.LaneKeyBindings.AssignWithSwap(keys, 1, "Space")
                                    && keys[1] == beforeReserved[1];
            if (!reservedRejected) fail++;

            var malformed = new[] { "D", "D", "Space", "" };
            App.LaneKeyBindings.Normalize(malformed);
            bool normalizeOk = malformed[0] == "D" && malformed[1] == "F"
                               && malformed[2] == "J" && malformed[3] == "K";
            if (!normalizeOk) fail++;

            bool captureOk = View.KeyBindingUtility.TryGetCapturedKey(KeyCode.A, out string captured)
                             && captured == "A"
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.Alpha3, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.R, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.Alpha7, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.KeypadDivide, out _)
                             && !View.KeyBindingUtility.TryGetCapturedKey(KeyCode.Space, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.LeftShift, out _)
                             && View.KeyBindingUtility.ToKeyCode("J", 0) == KeyCode.J
                             && View.KeyBindingUtility.ToKeyCode("KeypadDivide", 0) == KeyCode.KeypadDivide
                             && View.KeyBindingUtility.ToKeyCode("not-a-key", 0) == KeyCode.D;
            if (!captureOk) fail++;

            var special = App.LaneKeyBindings.CreateDefaults();
            bool specialSetOk =
                App.LaneKeyBindings.AssignWithSwap(special, 0, "Alpha3")
                && App.LaneKeyBindings.AssignWithSwap(special, 1, "R")
                && App.LaneKeyBindings.AssignWithSwap(special, 2, "Alpha7")
                && App.LaneKeyBindings.AssignWithSwap(special, 3, "KeypadDivide")
                && special[0] == "Alpha3" && special[1] == "R"
                && special[2] == "Alpha7" && special[3] == "KeypadDivide";
            if (!specialSetOk) fail++;

            var settings = new App.AppSettings
            {
                LaneKeys = new[] { "A", "S", "L", "Semicolon" },
            };
            var copy = settings.Clone();
            copy.LaneKeys[0] = "Z";
            bool deepCopyOk = settings.LaneKeys[0] == "A" && copy.LaneKeys[0] == "Z";
            if (!deepCopyOk) fail++;

            sb.AppendLine($"KEYS swap={swapOk} reserved={reservedRejected} normalize={normalizeOk} "
                          + $"capture={captureOk} special-set={specialSetOk} deep-copy={deepCopyOk}");
            sb.AppendLine("key binding checks failed=" + fail);
        }

        static void CheckExternalStorageSchema(StringBuilder sb)
        {
            string root = Directory.GetCurrentDirectory();
            bool contentOk = File.Exists(Path.Combine(root, "Content", "Play", "sp_note_chip_normal_0.png"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_credits.png"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_credits.txt"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_monacovs.png"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_monacovs.txt"));
            string[] plauditeMasks =
            {
                "transparent", "pyromania", "valor", "unraveling", "supernova", "libertia",
                "stopmotion", "convergence", "red", "plaudite", "astellion",
            };
            bool jacketMasksOk = true;
            foreach (string name in plauditeMasks)
                jacketMasksOk &= File.Exists(Path.Combine(root, "Content", "Play", "JacketMasks",
                    "song_" + name + "_0.png"));
            string contentFonts = Path.Combine(root, "Content", "Fonts");
            bool fontPathOk = string.Equals(View.HudView.ResolveFontsDirectory(Path.Combine(root, "Content")),
                                  contentFonts, StringComparison.OrdinalIgnoreCase)
                              && string.Equals(View.HudView.ResolveFontsDirectory(root),
                                  contentFonts, StringComparison.OrdinalIgnoreCase);
            var scoreFont = View.BitmapFont.Load(Path.Combine(contentFonts, "fnt_credits.png"),
                Path.Combine(contentFonts, "fnt_credits.txt"));
            var bodyFont = View.BitmapFont.Load(Path.Combine(contentFonts, "fnt_monacovs.png"),
                Path.Combine(contentFonts, "fnt_monacovs.txt"));
            bool fontGlyphsOk = scoreFont.Valid && scoreFont.Measure("1010000") > 0f
                                && bodyFont.Valid && bodyFont.Measure("Weavers") > 0f;

            var source = new App.AppSettings
            {
                TimingOffsetMs = 12,
                VisualOffsetMs = -7,
                NoteSpeed = 9,
                MusicVolume = 65,
                BackgroundParticleDensity = 3,
                LaneKeys = new[] { "A", "S", "L", "Semicolon" },
                Autoplay = true,
                Fullscreen = true,
                VSync = true,
                FrameRateIndex = 7,
                ResolutionWidth = 1920,
                ResolutionHeight = 1080,
            };
            var data = new App.SaveData
            {
                lastSong = "APO",
                lastDifficulty = "ENCORE",
            };
            data.ReadSettings(source);
            var roundTrip = JsonUtility.FromJson<App.SaveData>(JsonUtility.ToJson(data));
            var loaded = new App.AppSettings();
            roundTrip.WriteSettings(loaded);
            bool saveOk = Math.Abs(loaded.TimingOffsetMs - 12) < 0.001
                          && Math.Abs(loaded.VisualOffsetMs + 7) < 0.001
                          && loaded.NoteSpeed == 9
                          && loaded.MusicVolume == 65
                          && loaded.BackgroundParticleDensity == 3
                          && loaded.LaneKeys.Length == 4
                          && loaded.LaneKeys[0] == "A"
                          && loaded.LaneKeys[3] == "Semicolon"
                          && loaded.Autoplay
                          && loaded.Fullscreen
                          && loaded.VSync
                          && loaded.FrameRateIndex == 7
                          && loaded.GameplayFrameRate == 240
                          && loaded.ResolutionWidth == 1920
                          && roundTrip.lastSong == "APO"
                          && roundTrip.lastDifficulty == "ENCORE";

            var legacyData = JsonUtility.FromJson<App.SaveData>("{\"version\":1}");
            var legacySettings = new App.AppSettings { BackgroundParticleDensity = 0 };
            legacyData.WriteSettings(legacySettings);
            bool legacyDefaultOk = legacySettings.BackgroundParticleDensity == 1;
            legacySettings.Clamp();
            legacyDefaultOk &= legacySettings.LaneKeys.Length == 4
                               && !legacySettings.VSync
                               && legacySettings.FrameRateIndex == 4
                               && legacySettings.LaneKeys[0] == "D"
                               && legacySettings.LaneKeys[1] == "F"
                               && legacySettings.LaneKeys[2] == "J"
                               && legacySettings.LaneKeys[3] == "K";

            sb.AppendLine($"EXTERNAL storage content={contentOk} jackets={jacketMasksOk} fonts={fontPathOk}/{fontGlyphsOk} "
                          + $"save-json={saveOk} legacy-particles={legacyDefaultOk}");
            sb.AppendLine("external storage checks failed=" +
                          ((contentOk && jacketMasksOk && fontPathOk && fontGlyphsOk && saveOk && legacyDefaultOk) ? 0 : 1));
        }

        static void CheckResourceCachingAndAutoMode(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcCacheTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                byte[] png;
                var source = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new Color[64 * 64];
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color(i / 4096f, 0.35f, 0.75f, 1f);
                    source.SetPixels(pixels);
                    source.Apply();
                    png = source.EncodeToPNG();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(source);
                }

                string firstPath = Path.Combine(root, "first.png");
                string secondPath = Path.Combine(root, "second.png");
                File.WriteAllBytes(firstPath, png);
                File.WriteAllBytes(secondPath, png);
                var first = new SongEntry { JacketPath = firstPath, FolderRel = "first", Title = "First" };
                var second = new SongEntry { JacketPath = secondPath, FolderRel = "second", Title = "Second" };
                var cache = new View.SkinProvider(View.SkinProvider.Mode.Auto, root, 1, 1024 * 1024);
                var thumb = cache.ChartJacketThumbnail(first);
                bool thumbOk = thumb != null && thumb.width <= 256 && thumb.height <= 256
                               && cache.CachedThumbnailBytes > 0;

                cache.Jacket(firstPath);
                cache.Jacket(secondPath);
                bool evictionOk = cache.CachedJacketCount == 1 && cache.CachedJacketBytes > 0;
                cache.Jacket(firstPath);
                bool recentKept = cache.CachedJacketCount == 1 && cache.CachedJacketBytes > 0;
                cache.ClearChartJacketCache();
                bool clearOk = cache.CachedJacketBytes == 0 && cache.CachedJacketCount == 0
                               && cache.CachedThumbnailBytes == 0 && cache.CachedThumbnailCount == 0;

                string projectContent = Path.Combine(Directory.GetCurrentDirectory(), "Content");
                var auto = new View.SkinProvider(View.SkinProvider.Mode.Auto, projectContent);
                var fallback = new View.SkinProvider(View.SkinProvider.Mode.Placeholder, projectContent);
                bool autoModeOk = auto.Chip(0) != null && fallback.Chip(0) == null;
                if (!thumbOk) fail++;
                if (!evictionOk) fail++;
                if (!recentKept) fail++;
                if (!clearOk) fail++;
                if (!autoModeOk) fail++;
                sb.AppendLine($"CACHE thumb={thumbOk} eviction={evictionOk} recent={recentKept} "
                              + $"clear={clearOk} auto-content={autoModeOk}");
                sb.AppendLine("resource cache checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static void CheckBackgroundParticles(StringBuilder sb)
        {
            int fail = 0;
            bool densityOk = Play.BackgroundParticleField.ParticlesPerEmission(0) == 0
                             && Play.BackgroundParticleField.ParticlesPerEmission(1) == 2
                             && Play.BackgroundParticleField.ParticlesPerEmission(2) == 2
                             && Play.BackgroundParticleField.ParticlesPerEmission(3) == 1
                             && Play.BackgroundParticleField.ClampDensity(-1) == 0
                             && Play.BackgroundParticleField.ClampDensity(9) == 3;
            if (!densityOk) fail++;

            const double start = -3000.0;
            long emission = 300;
            double birth = Play.BackgroundParticleField.BirthMs(start, emission);
            bool firstOk = Play.BackgroundParticleField.TrySample(start, birth, emission, 0, 1,
                out var first);
            bool secondOk = Play.BackgroundParticleField.TrySample(start, birth, emission, 1, 1,
                out var second);
            bool repeatOk = Play.BackgroundParticleField.TrySample(start, birth, emission, 0, 1,
                out var repeated);
            bool pairOk = firstOk && secondOk
                          && first.X == second.X && first.Y == second.Y
                          && first.Frame >= 0 && first.Frame <= 3
                          && first.Alpha == 1f;
            bool deterministic = firstOk && repeated.X == first.X && repeated.Y == first.Y
                                 && repeated.VelocityX == first.VelocityX
                                 && repeated.VelocityY == first.VelocityY
                                 && repeated.Frame == first.Frame;
            bool velocityOk = firstOk
                              && Math.Abs(first.VelocityX) <= Play.BackgroundParticleField.SpeedPerTick + 0.0001f
                              && Math.Abs(first.VelocityY) <= Play.BackgroundParticleField.SpeedPerTick + 0.0001f;
            if (!pairOk) fail++;
            if (!deterministic) fail++;
            if (!velocityOk) fail++;

            double firstBirth = Play.BackgroundParticleField.BirthMs(start, 0);
            bool cadenceOk = !Play.BackgroundParticleField.TrySample(start, firstBirth - 0.01, 0, 0, 1, out _)
                             && Play.BackgroundParticleField.TrySample(start, firstBirth, 0, 0, 1, out _);
            int frameMask = 0;
            for (long i = 0; i < 64; i++)
            {
                if (Play.BackgroundParticleField.TrySample(start,
                        Play.BackgroundParticleField.BirthMs(start, i), i, 0, 1, out var sample))
                    frameMask |= 1 << sample.Frame;
            }
            bool framesOk = frameMask == 0xF;
            if (!cadenceOk || !framesOk) fail++;

            double later = birth + 6 * Play.BackgroundParticleField.TickMs;
            bool driftOk = Play.BackgroundParticleField.TrySample(start, later, emission, 0, 1,
                out var moved)
                           && Math.Abs(moved.X - (first.X + (first.VelocityX + 0.5f) * moved.AgeTicks)) < 0.001f
                           && Math.Abs(moved.Y - (first.Y + (first.VelocityY + 0.5f) * moved.AgeTicks)) < 0.001f;
            if (!driftOk) fail++;

            bool beforeBirthOk = !Play.BackgroundParticleField.TrySample(start, birth - 1, emission, 0, 1,
                out _);
            bool atLifetimeOk = !Play.BackgroundParticleField.TrySample(start,
                birth + Play.BackgroundParticleField.LifetimeMs, emission, 0, 1, out _);
            bool disabledOk = !Play.BackgroundParticleField.TrySample(start, birth, emission, 0, 0,
                out _);
            if (!beforeBirthOk || !atLifetimeOk || !disabledOk) fail++;

            bool midAlphaOk = false;
            for (long i = 0; i < 256 && !midAlphaOk; i++)
            {
                double at = Play.BackgroundParticleField.BirthMs(start, i)
                            + 60 * Play.BackgroundParticleField.TickMs;
                midAlphaOk = Play.BackgroundParticleField.TrySample(start, at, i, 0, 1, out var mid)
                             && Math.Abs(mid.Alpha - 0.5f) < 0.001f;
            }
            if (!midAlphaOk) fail++;

            bool outOfBoundsOk = false;
            for (long i = 0; i < 256 && !outOfBoundsOk; i++)
                outOfBoundsOk = !Play.BackgroundParticleField.TrySample(start,
                    Play.BackgroundParticleField.BirthMs(start, i) + 119 * Play.BackgroundParticleField.TickMs,
                    i, 0, 1, out _);
            if (!outOfBoundsOk) fail++;

            var motionChart = new VscChart();
            motionChart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var motionVsm = VsmTimeline.Parse(
                "0,4,linear,0,1,particlexpower,-1\n" +
                "0,4,linear,0,0.2,particleypower,-1\n" +
                "1,0,linear,0,2,pburstleft,-1\n" +
                "2,0,linear,0,1,pburstright,-1\n",
                motionChart, 120);
            var power = new Play.BackgroundParticlePowerTrack(motionVsm, start);
            var atOneSecond = power.OffsetAt(start + 1000);
            power.EnsureThrough(start + 3000);
            var seekBack = power.OffsetAt(start + 1000);
            bool powerDeterministicOk = atOneSecond.X == seekBack.X && atOneSecond.Y == seekBack.Y;
            double manualX = 0, manualY = 0;
            for (int tick = 1; tick <= 60; tick++)
            {
                double time = start + tick * Play.BackgroundParticleField.TickMs;
                manualX += motionVsm.ValueAt("particlexpower", time,
                    Play.BackgroundParticleField.DefaultPower);
                manualY += motionVsm.ValueAt("particleypower", time,
                    Play.BackgroundParticleField.DefaultPower);
            }
            bool powerIntegrationOk = Math.Abs(atOneSecond.X - manualX) < 1e-4
                                      && Math.Abs(atOneSecond.Y - manualY) < 1e-4;

            var leftBurst = motionVsm.Events.Find(e => e.Name == "pburstleft");
            bool burstAtBirthOk = Play.BackgroundParticleField.TrySampleBurst(
                leftBurst, leftBurst.StartMs, 1, power, 0, out var leftBirth)
                && Math.Abs(leftBirth.X - 130f) < 1e-4f;
            // A zero power interval keeps the callback offset at birth, but its own velocity must move it.
            bool burstMoveOk = Play.BackgroundParticleField.TrySampleBurst(
                leftBurst, leftBurst.StartMs + 500, 1, power, 0, out var leftMoved)
                && leftMoved.X <= leftBirth.X;
            bool burstCountOk = Play.BackgroundParticleField.BurstParticleCount(leftBurst, 1) == 4
                                && Play.BackgroundParticleField.BurstParticleCount(leftBurst, 3) == 2;

            sb.AppendLine($"BACKGROUND particles density={densityOk} pair={pairOk} deterministic={deterministic} "
                          + $"velocity={velocityOk} cadence={cadenceOk} frames={framesOk} drift={driftOk} "
                          + $"lifetime={beforeBirthOk && atLifetimeOk} "
                          + $"alpha={midAlphaOk} disabled={disabledOk} cull={outOfBoundsOk} "
                          + $"power={powerDeterministicOk && powerIntegrationOk} "
                          + $"burst={burstAtBirthOk && burstMoveOk && burstCountOk}");
            if (!powerDeterministicOk || !powerIntegrationOk)
                sb.AppendLine($"POWER values at=({atOneSecond.X:F6},{atOneSecond.Y:F6}) "
                              + $"manual=({manualX:F6},{manualY:F6}) seek=({seekBack.X:F6},{seekBack.Y:F6})");
            if (!powerDeterministicOk || !powerIntegrationOk) fail++;
            if (!burstAtBirthOk || !burstMoveOk || !burstCountOk) fail++;
            sb.AppendLine("background particle checks failed=" + fail);
        }

        static void CheckNoteMotionMods(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            chart.Events.Add(new VscEvent { Ms = 1000, Type = 3, Bpm = 240 });
            var vsm = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "!proxies:0\n" +
                "0,4,linear,1,2,velocity,-1\n" +
                "0,4,linear,0,20,yoffset,-1\n" +
                "0,4,linear,0,50,wave,-1\n" +
                "0,4,linear,0,1,driven,-1\n" +
                "0,4,linear,0,10,boost_distance,-1\n" +
                "0,0,linear,0,0,scrollind0,-1\n" +
                "1,2,linear,1,0.5,scrollind1,-1\n" +
                "0,0,linear,0,-1,scrollind3,-1\n" +
                "0,0,linear,0,0,scrollind4,-1\n" +
                "0,0,linear,10,10,xoffset,-1\n" +
                "0,0,linear,2,2,xoffsetind1,-1\n" +
                "0,0,linear,100,100,beat,-1\n" +
                "0,0,linear,190,190,noterot,-1\n" +
                "0,0,linear,0.5,0.5,notealp,-1\n" +
                "0,0,linear,0.5,0.5,notealpind0,-1\n" +
                "0,0,linear,1600,1600,drawuntil,-1\n",
                chart, 120);

            var s = Play.NoteMotionSampler.Sample(vsm, 1000, 1);
            bool timelineOk = Math.Abs(vsm.BeatAtTime(1000) - 2) < 1e-9
                              && Math.Abs(vsm.BpmAtTime(1000) - 240) < 1e-9
                              && Math.Abs(vsm.TimeAtBeat(4) - 1500) < 1e-9;
            bool globalOk = Math.Abs(s.ScrollSpeed - 1.2) < 1e-9
                            && Math.Abs(s.Velocity - 1.5) < 1e-9
                            && Math.Abs(s.YOffset - 10) < 1e-9
                            && Math.Abs(s.Wave - 25) < 1e-9
                            && Math.Abs(s.Driven - 0.5) < 1e-9
                            && Math.Abs(s.BoostDistance - 5) < 1e-9
                            && Math.Abs(s.XOffset - 10) < 1e-9
                            && Math.Abs(s.BeatMotion - 100) < 1e-9
                            && Math.Abs(s.NoteRotation - 190) < 1e-9
                            && Math.Abs(s.NoteAlpha - 0.5) < 1e-9
                            && Math.Abs(s.DrawUntilMs - 1600) < 1e-9;
            bool lanesOk = s.LaneScroll(0) == 0
                           && Math.Abs(s.LaneScroll(1) - 0.75) < 1e-9
                           && s.LaneScroll(3) == -1
                           && Math.Abs(s.LaneYOffset(2) - 10) < 1e-9
                           && Math.Abs(s.LaneXOffset(1) - 12) < 1e-9
                           && Math.Abs(s.Alpha(0) - 0.25) < 1e-9
                           && Math.Abs(s.Alpha(1) - 0.5) < 1e-9;
            bool judgeOk = Math.Abs(s.JudgementLineY -
                (144 - 0.5 * 4 * 1.2 * 1.5 * 22)) < 1e-9;
            bool zeroScrollOk = double.IsPositiveInfinity(s.FutureDistance(4));
            bool negativeScrollOk = s.FutureDistance(3) > 0 && double.IsFinite(s.FutureDistance(3));

            double expectedY = Play.NoteMotion.ApplyBoost(
                Play.NoteMotion.YFromScroll(500, s.LaneYOffset(1), s.Driven,
                    s.BeatsPerSecond, s.ScrollForLane(1), s.Wave),
                500, s.LaneBoostTime(1), s.LaneBoostDistance(1), true);
            bool yOk = Math.Abs(s.Y(500, 1) - expectedY) < 1e-9;
            double expectedX = Play.NoteMotion.XFromValues(
                s.Beat, 500, s.LaneXOffset(1), s.BeatMotion);
            bool xOk = Math.Abs(s.X(500, 1) - expectedX) < 1e-9;
            var repeat = Play.NoteMotionSampler.Sample(vsm, 1000, 1);
            bool deterministicOk = s.Y(500, 1) == repeat.Y(500, 1)
                                   && s.FutureDistance(1) == repeat.FutureDistance(1);

            var ordered = VsmTimeline.Parse(
                "0,0,linear,1,2,scrollspeed,-1\n" +
                "0,0,linear,2,3,scrollspeed,-1\n" +
                "0,0,linear,4,4,yoffset,-1\n" +
                "2,2,linear,_,8,yoffset,-1\n",
                chart, 120);
            var orderedAtOne = Play.NoteMotionSampler.Sample(ordered, 1000, 1);
            bool lastWriteOk = Math.Abs(orderedAtOne.ScrollSpeed - 3) < 1e-9;
            var orderedAtTwo = Play.NoteMotionSampler.Sample(ordered, 1250, 1);
            bool sentinelOk = Math.Abs(orderedAtTwo.YOffset - 6) < 1e-9;
            var sentinelTo = VsmTimeline.Parse(
                "0,0,linear,10,10,yoffset,-1\n" +
                "4,2,linear,20,_,yoffset,-1\n",
                chart, 120);
            bool sentinelToOk = Math.Abs(Play.NoteMotionSampler.Sample(
                sentinelTo, 1750, 1).YOffset - 15) < 1e-9
                                && Math.Abs(Play.NoteMotionSampler.Sample(
                                    sentinelTo, 2000, 1).YOffset - 10) < 1e-9;

            var velocityDefault = VsmTimeline.Parse(
                "36,24,linear,_,0.01,velocity,-1\n", chart, 120);
            bool velocityDefaultOk = Math.Abs(Play.NoteMotionSampler.Sample(
                velocityDefault, 9500, 1).Velocity - 1) < 1e-9;

            bool baseZeroTimeOk = Math.Abs(Play.NoteMotion.ApplyBoost(
                144, 500, 0, 10, false) - 134) < 1e-9;
            bool customGateOk = Math.Abs(Play.NoteMotion.ApplyBoost(
                144, 500, 0, 0, true) - 144) < 1e-9;

            var offsetChart = new VscChart();
            offsetChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var offsetVsm = VsmTimeline.Parse("0,0,linear,2000,2000,yoffset,-1\n", offsetChart, 240);
            var offsetSession = new Play.PlaySession();
            offsetSession.Build(offsetChart, 240);
            var offsetNote = offsetSession.Lanes[0][0];
            var offsetMotion = Play.NoteMotionSampler.Sample(offsetVsm, 0, 1);
            bool offsetLifetimeOk = offsetMotion.Y(1000, 0) > 180
                                    && View.PlayfieldView.IsRenderable(offsetSession, 0, 0,
                                        Play.NoteKind.Chip, offsetNote);
            var noKeys = new bool[4];
            offsetSession.Update(1301, noKeys, noKeys);
            offsetLifetimeOk &= !View.PlayfieldView.IsRenderable(offsetSession, 0, 0,
                Play.NoteKind.Chip, offsetNote);

            var negativeChart = new VscChart();
            negativeChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var negativeVsm = VsmTimeline.Parse("0,0,linear,-1,-1,scrollind0,-1\n", negativeChart, 240);
            var negativeSession = new Play.PlaySession();
            negativeSession.Build(negativeChart, 240);
            var negativeNote = negativeSession.Lanes[0][0];
            var negativeMotion = Play.NoteMotionSampler.Sample(negativeVsm, 0, 1);
            bool negativeLifetimeOk = negativeMotion.Y(1000, 0) > 180
                                      && View.PlayfieldView.IsRenderable(negativeSession, 0, 0,
                                          Play.NoteKind.Chip, negativeNote);

            var holdChart = new VscChart();
            holdChart.Events.Add(new VscEvent { Ms = 1000, Type = 2, Lane = 0, End = 2000 });
            var holdSession = new Play.PlaySession { Autoplay = true };
            holdSession.Build(holdChart, 240);
            var holdNote = holdSession.Lanes[0][0];
            holdSession.Update(1001, noKeys, noKeys);
            var activeHoldMotion = Play.NoteMotionSampler.Sample(
                VsmTimeline.Parse("1,0,linear,0,-1,scrollind0,-1\n", holdChart, 240),
                1000, 1);
            bool activeHoldOk = !holdSession.IsNotePending(0, 0)
                                && holdSession.IsHoldTracked(holdNote)
                                && View.PlayfieldView.IsRenderable(holdSession, 0, 0,
                                    Play.NoteKind.Hold, holdNote)
                                && double.IsFinite(activeHoldMotion.Y(0, 0))
                                && double.IsFinite(activeHoldMotion.Y(1000, 0));
            bool activeHoldBodyOk = View.PlayfieldView.TryGetHoldBodyBounds(
                144, 174, true, out float activeBodyTop, out float activeBodyBottom)
                                  && activeBodyTop > activeBodyBottom;
            bool pendingHoldSwapOk = View.PlayfieldView.TryGetHoldBodyBounds(
                100, 150, false, out float pendingBodyTop, out float pendingBodyBottom)
                                     && pendingBodyTop > pendingBodyBottom;
            bool activeHoldReachesLine = View.PlayfieldView.TryGetHoldBodyBounds(
                140, 100, true, out float lineBodyTop, out float lineBodyBottom)
                                         && Math.Abs(lineBodyTop - 77f) < 1e-4f
                                         && Math.Abs(lineBodyBottom - 36f) < 1e-4f;
            float clippedTop = 80, clippedBottom = 10;
            bool crossingBodyClippedOk = View.PlayfieldView.ClipHoldBodyToJudgeLine(
                ref clippedTop, ref clippedBottom, 36f)
                && Math.Abs(clippedBottom - 36f) < 1e-4f;
            float hiddenTop = 20, hiddenBottom = 0;
            bool belowBodyHiddenOk = !View.PlayfieldView.ClipHoldBodyToJudgeLine(
                ref hiddenTop, ref hiddenBottom, 36f);
            bool endCapEdgeOk = View.PlayfieldView.IsHoldEndCapAboveJudgeLine(40f, 36f)
                                && !View.PlayfieldView.IsHoldEndCapAboveJudgeLine(38f, 36f);

            var freezeVsm = VsmTimeline.Parse("2,2,linear,1,0,freeze,-1\n", chart, 120);
            var frozen = Play.NoteMotionSampler.Sample(freezeVsm, 1250, 1);
            var unfrozen = Play.NoteMotionSampler.Sample(freezeVsm, 1500, 1);
            bool freezeOk = Math.Abs(frozen.FreezeTimeMs - 1000) < 1e-9
                            && Math.Abs(frozen.ScrollTimeMs - 1000) < 1e-9
                            && unfrozen.FreezeTimeMs == 0
                            && Math.Abs(unfrozen.ScrollTimeMs - 1500) < 1e-9;

            var freezeJudgeChart = new VscChart();
            freezeJudgeChart.Events.Add(new VscEvent { Ms = 1500, Type = 0, Lane = 0 });
            var freezeJudgeVsm = VsmTimeline.Parse("1,4,linear,1,0,freeze,-1\n", freezeJudgeChart, 120);
            var freezeJudgeSession = new Play.PlaySession();
            freezeJudgeSession.Build(freezeJudgeChart, 120);
            var freezeJudgeMotion = Play.NoteMotionSampler.Sample(freezeJudgeVsm, 1701, 1);
            freezeJudgeSession.Update(1701, noKeys, noKeys);
            bool freezeJudgeOk = Math.Abs(freezeJudgeMotion.ScrollTimeMs - 500) < 1e-9
                                  && freezeJudgeSession.NextNoteIndex(0) == 1;

            var deferred = VsmTimeline.Parse("0,0,linear,0,0,reset_scrollspeed,-1\n", chart, 120);
            bool deferredWarningOk = deferred.CompatibilityWarnings.Any(w => w.Contains("reset_scrollspeed"));

            string warningRoot = Path.Combine(Path.GetTempPath(), "IcVsvWarning_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(warningRoot);
            bool vsvWarningOk;
            try
            {
                string vsmPath = Path.Combine(warningRoot, "ENCORE.vsm");
                File.WriteAllText(vsmPath, "!obj:obj_custom_gimmick\n");
                File.WriteAllText(Path.ChangeExtension(vsmPath, ".vsv"), "");
                var withVsv = VsmTimeline.Load(vsmPath, chart, 120);
                vsvWarningOk = withVsv.CompatibilityWarnings.Any(w => w.Contains("VSV"));
            }
            finally
            {
                if (Directory.Exists(warningRoot)) Directory.Delete(warningRoot, true);
            }

            if (!timelineOk) fail++;
            if (!globalOk) fail++;
            if (!lanesOk) fail++;
            if (!judgeOk) fail++;
            if (!zeroScrollOk || !negativeScrollOk) fail++;
            if (!yOk || !deterministicOk) fail++;
            if (!lastWriteOk || !sentinelOk || !sentinelToOk || !velocityDefaultOk) fail++;
            if (!baseZeroTimeOk || !customGateOk) fail++;
            if (!xOk || !freezeOk || !freezeJudgeOk) fail++;
            if (!offsetLifetimeOk || !negativeLifetimeOk || !activeHoldOk ||
                !activeHoldBodyOk || !pendingHoldSwapOk) fail++;
            if (!activeHoldReachesLine) fail++;
            if (!crossingBodyClippedOk || !belowBodyHiddenOk || !endCapEdgeOk) fail++;
            if (!deferredWarningOk || !vsvWarningOk) fail++;

            sb.AppendLine($"NOTE MOTION timeline={timelineOk} global={globalOk} lanes={lanesOk} "
                          + $"judge={judgeOk} y={yOk} deterministic={deterministicOk} "
                          + $"x={xOk} freeze={freezeOk && freezeJudgeOk} "
                          + $"last-write={lastWriteOk} sentinel={sentinelOk} "
                          + $"sentinel-to={sentinelToOk} velocity-default={velocityDefaultOk} "
                          + $"negative={negativeScrollOk} zero={zeroScrollOk} "
                          + $"boost={baseZeroTimeOk && customGateOk} "
                          + $"lifetime={offsetLifetimeOk && negativeLifetimeOk && activeHoldOk} "
                          + $"hold-body={activeHoldBodyOk && pendingHoldSwapOk && activeHoldReachesLine} "
                          + $"hold-clip={crossingBodyClippedOk && belowBodyHiddenOk && endCapEdgeOk} "
                          + $"diagnostics={deferredWarningOk && vsvWarningOk}");
            sb.AppendLine("note motion mod checks failed=" + fail);
        }

        static void CheckVsmJacketCompatibility(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcVsmJacket_" + Guid.NewGuid().ToString("N"));
            string songDir = Path.Combine(root, "JacketCase");
            Directory.CreateDirectory(songDir);
            try
            {
                File.WriteAllText(Path.Combine(songDir, "jacket.png"), "default");
                File.WriteAllText(Path.Combine(songDir, "jacket[1.png"), "one");
                File.WriteAllText(Path.Combine(songDir, "jacket[2.jpg"), "two");
                File.WriteAllText(Path.Combine(songDir, "FINALE_cgmk_config.json"),
                    "{\"JACKET_MANAGE_MODE\":\"custom\"}");

                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 3, Bpm = 240 });
                var vsm = VsmTimeline.Parse(
                    "!obj:obj_custom_gimmick\n" +
                    "!proxies:0\n" +
                    "0,0,linear,0,0,custom_jacket,-1\n" +
                    "2,4,linear,0,2,custom_jacket,-1\n" +
                    "4,0,linear,_,_,particle_alpha,-1\n" +
                    "8,0,linear,-1,-1,custom_jacket,-1\n",
                    chart, 120);
                bool timingOk = Math.Abs(vsm.TimeAtBeat(0)) < 0.001
                                && Math.Abs(vsm.TimeAtBeat(2) - 1000) < 0.001
                                && Math.Abs(vsm.TimeAtBeat(4) - 1500) < 0.001;
                bool easingOk = Math.Abs(vsm.ValueAt("custom_jacket", 1000, -1)) < 0.001
                                && Math.Abs(vsm.ValueAt("custom_jacket", 1500, -1) - 1) < 0.001
                                && Math.Abs(vsm.ValueAt("custom_jacket", 2000, -1) - 2) < 0.001
                                && Math.Abs(vsm.ValueAt("particle_alpha", 2000, -1) - 1) < 0.001;
                if (!timingOk || !easingOk) fail++;

                var song = new SongEntry
                {
                    Root = root,
                    FolderRel = "JacketCase",
                    JacketPath = Path.Combine(songDir, "jacket.png"),
                    Difficulties = { "FINALE" },
                };
                var jackets = BackgroundJacketCatalog.Load(song, "FINALE");
                var atStart = jackets.Resolve(vsm, 0);
                var atOne = jackets.Resolve(vsm, 1500);
                var atTwo = jackets.Resolve(vsm, 2000);
                var atNegative = jackets.Resolve(vsm, 2500);
                bool catalogOk = jackets.Mode == "custom" && jackets.CustomArrayLength == 3
                                 && atStart.Kind == BackgroundJacketKind.Default
                                 && atOne.Kind == BackgroundJacketKind.Custom && atOne.Id == 1
                                 && atTwo.Kind == BackgroundJacketKind.Custom && atTwo.Id == 2
                                 && atNegative.Kind == BackgroundJacketKind.Custom && atNegative.Id == 2;
                if (!catalogOk) fail++;

                File.Delete(Path.Combine(songDir, "FINALE_cgmk_config.json"));
                var plauditeCatalog = BackgroundJacketCatalog.Load(song, "FINALE");
                var plauditeDefault = plauditeCatalog.Resolve(null, 0);
                var transparent = VsmTimeline.Parse("0,0,linear,0,0,plaudite_jacket,-1\n", chart, 120);
                var transparentChoice = plauditeCatalog.Resolve(transparent, 0);
                bool plauditeOk = plauditeCatalog.Mode == "plaudite"
                                  && plauditeDefault.Kind == BackgroundJacketKind.Default
                                  && plauditeDefault.Id == 11
                                  && transparentChoice.Kind == BackgroundJacketKind.Builtin
                                  && transparentChoice.Builtin == "transparent";
                if (!plauditeOk) fail++;

                sb.AppendLine($"VSM/JACKET timing={timingOk} easing={easingOk} custom={catalogOk} plaudite={plauditeOk} "
                              + $"values={vsm.ValueAt("custom_jacket", 1000, -1):0.###}/"
                              + $"{vsm.ValueAt("custom_jacket", 1500, -1):0.###}/"
                              + $"{vsm.ValueAt("custom_jacket", 2000, -1):0.###}/"
                              + $"{vsm.ValueAt("custom_jacket", 2500, -1):0.###} "
                              + $"alpha={vsm.ValueAt("particle_alpha", 2000, -1):0.###} "
                              + $"choices={atStart.Kind}:{atStart.Id}/{atOne.Kind}:{atOne.Id}/"
                              + $"{atTwo.Kind}:{atTwo.Id}/{atNegative.Kind}:{atNegative.Id}");
                sb.AppendLine("vsm jacket checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static void CheckVsmCorpus(StringBuilder sb)
        {
            int files = 0, events = 0, failures = 0;
            foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
            {
                double bpm = ParseBpm(song.BpmDisplay) * 2.0;
                foreach (string difficulty in song.Difficulties)
                {
                    string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                    string vsmPath = Path.ChangeExtension(vscPath, ".vsm");
                    if (!File.Exists(vsmPath)) continue;
                    try
                    {
                        var chart = VscParser.ParseFile(vscPath);
                        var vsm = VsmTimeline.Load(vsmPath, chart, bpm > 1 ? bpm : 240);
                        files++;
                        events += vsm.Events.Count;
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        sb.AppendLine("VSM ERROR " + song.FolderRel + "/" + difficulty + ": " + ex.Message);
                    }
                }
            }
            sb.AppendLine($"VSM CORPUS files={files} events={events} failures={failures}");
            sb.AppendLine("vsm corpus checks failed=" + failures);
        }

        static bool IsTargetNoteMotionMod(string name)
        {
            if (name == "scrollspeed" || name == "velocity" || name == "yoffset" ||
                name == "wave" || name == "driven" || name == "boost_time" ||
                name == "boost_distance" || name == "xoffset" || name == "beat" ||
                name == "noterot" || name == "notealp" || name == "freeze" ||
                name == "drawuntil")
                return true;
            for (int lane = 0; lane < 7; lane++)
            {
                if (name == "scrollind" + lane || name == "yoffsetind" + lane ||
                    name == "boost_timeind" + lane || name == "boost_distanceind" + lane ||
                    name == "xoffsetind" + lane || name == "notealpind" + lane)
                    return true;
            }
            return false;
        }

        static void CheckNoteMotionCorpus(StringBuilder sb)
        {
            int files = 0, rows = 0, samples = 0, failures = 0;
            foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
            {
                double initialBpm = ParseBpm(song.BpmDisplay) * 2.0;
                foreach (string difficulty in song.Difficulties)
                {
                    string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                    string vsmPath = System.IO.Path.ChangeExtension(vscPath, ".vsm");
                    if (!File.Exists(vsmPath)) continue;

                    var chart = VscParser.ParseFile(vscPath);
                    var vsm = VsmTimeline.Load(vsmPath, chart, initialBpm > 1 ? initialBpm : 240);
                    var targetEvents = vsm.Events.FindAll(e => e.Proxy == -1 && IsTargetNoteMotionMod(e.Name));
                    if (targetEvents.Count == 0) continue;
                    files++;
                    rows += targetEvents.Count;

                    var times = new List<double>();
                    foreach (var e in chart.Events)
                    {
                        if (e.Type == 3) times.Add(e.Ms);
                    }
                    foreach (var e in targetEvents)
                    {
                        times.Add(e.StartMs);
                        if (e.DurationMs > 0)
                        {
                            times.Add(e.StartMs + e.DurationMs * 0.5);
                            times.Add(e.StartMs + e.DurationMs);
                        }
                    }
                    double first = chart.Events.Count == 0 ? 0 : chart.Events.Min(e => e.Ms);
                    double last = chart.Events.Count == 0 ? 0 : chart.Events.Max(e =>
                        e.Type == 2 ? Math.Max(e.Ms, e.End) : e.Ms);
                    for (double t = first; t <= last; t += 100.0) times.Add(t);

                    foreach (double time in times)
                    {
                        var snap = Play.NoteMotionSampler.Sample(vsm, time, 1);
                        bool ok = double.IsFinite(snap.Beat)
                                  && double.IsFinite(snap.Bpm)
                                  && double.IsFinite(snap.ScrollSpeed)
                                  && double.IsFinite(snap.Velocity)
                                  && double.IsFinite(snap.Driven)
                                  && double.IsFinite(snap.Wave)
                                  && double.IsFinite(snap.JudgementLineY);
                        for (int lane = 0; lane < 7; lane++)
                        {
                            ok &= double.IsFinite(snap.LaneScroll(lane))
                                  && double.IsFinite(snap.LaneYOffset(lane))
                                  && double.IsFinite(snap.Y(500, lane));
                            double cutoff = snap.FutureDistance(lane);
                            ok &= !double.IsNaN(cutoff) && cutoff >= 0;
                        }
                        if (!ok)
                        {
                            failures++;
                            if (failures <= 8)
                                sb.AppendLine($"NOTE MOTION ERROR {song.FolderRel}/{difficulty} at {time:F3}ms");
                        }
                        samples++;
                    }
                }
            }
            sb.AppendLine($"NOTE MOTION CORPUS files={files} source-events={rows} samples={samples} failures={failures}");
            sb.AppendLine("note motion corpus checks failed=" + failures);
        }

        static void CheckVspCatalogAndImages(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcVsp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                WritePngHeader(Path.Combine(root, "a.png"), 40, 20);
                WritePngHeader(Path.Combine(root, "c.png"), 20, 20);
                WritePngHeader(Path.Combine(root, "strip.png"), 160, 40);

                var sizes = new Dictionary<string, VspImageSize>(StringComparer.OrdinalIgnoreCase)
                {
                    [Path.Combine(root, "a.png")] = new VspImageSize(40, 20),
                    [Path.Combine(root, "c.png")] = new VspImageSize(20, 20),
                    [Path.Combine(root, "strip.png")] = new VspImageSize(160, 40),
                };
                VspImageSize Size(string path) => sizes[path];

                const string vspText =
                    "#Layer\r\n" +
                    "back,10\r\n" +
                    "front,5\r\n" +
                    "#Image\r\n" +
                    "back:\r\n" +
                    "static,a,a.png,1,20,30,2\r\n" +
                    "static,b,a.png,2\r\n" +
                    "static,d,a.png,3\r\n" +
                    "front:\r\n" +
                    "static,c,c.png,1\r\n" +
                    "animated,anim,strip.png,3,4,100,50,3\r\n";
                var catalog = VspCatalog.Parse(vspText, Path.Combine(root, "ENCORE.vsp"), root, Size);
                bool schemaOk = catalog.Images.Count == 5
                                && catalog.Images[0].Id == "c"
                                && catalog.Images[1].Id == "anim"
                                && catalog.Images[2].Id == "a"
                                && catalog.Images[3].Id == "b"
                                && catalog.Images[4].Id == "d"
                                && catalog.Find("a").Width == 20
                                && catalog.Find("a").Height == 30
                                && catalog.Find("a").Lane == 2
                                && catalog.Find("anim").Frames == 4
                                && catalog.Find("anim").FramePixelWidth == 40
                                && catalog.Find("anim").AssetPixelHeight == 40;
                if (!schemaOk) { fail++; sb.AppendLine("VSP schema/sort ordering failed"); }

                bool defaultsOk = VspCatalog.Default("imgx") == 160
                                  && VspCatalog.Default("imgy") == 90
                                  && VspCatalog.Default("imgxtime") == VsmTimeline.OriginalFrom
                                  && VspCatalog.Default("imgscalex") == 1
                                  && VspCatalog.Default("imgcolrgb") == 16777215
                                  && VspCatalog.Default("imgalp") == 1;
                if (!defaultsOk) { fail++; sb.AppendLine("VSP defaults failed"); }

                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
                var timeline = VsmTimeline.Parse(
                    "0,0,linear,10,10,imgx_a,-1\n" +
                    "0,0,linear,20,20,imgy_a,-1\n" +
                    "0,0,linear,30,30,imgrot_a,-1\n" +
                    "0,0,linear,2,2,imgscalex_a,-1\n" +
                    "0,0,linear,0.5,0.5,imgscaley_a,-1\n" +
                    "0,0,linear,0x00FF00,0x00FF00,imgcolrgb_a,-1\n" +
                    "0,0,linear,100,100,imgxtime_a,-1\n" +
                    "0,0,linear,200,200,imgytime_a,-1\n" +
                    "0,0,linear,100,100,imgscaleytime_a,-1\n" +
                    "0,2,linear,_,200,imgx_c,-1\n" +
                    "0,2,linear,_,_,imgalp_c,-1\n" +
                    "0,2,linear,_,2,imgscalex_c,-1\n" +
                    "0,0,linear,0,0,imgalp_d,-1\n" +
                    "0,0,linear,5.5,5.5,imgidx_anim,-1\n", chart, 120);
                var noteMotion = Play.NoteMotionSampler.Sample(timeline, 0, 1);
                var images = Play.ImageMotionSampler.Sample(timeline, catalog, noteMotion, 0);
                Play.ImageMotionSnapshot Find(string id) => images.FirstOrDefault(x => x.Image.Id == id);
                var a = Find("a");
                var b = Find("b");
                var c = Find("c");
                var anim = Find("anim");
                var d = Find("d");
                double expectedX = 10 + noteMotion.X(100, 2);
                double expectedY = 20 + noteMotion.Y(200, 2);
                double expectedTimeScale = noteMotion.Y(100, 2) - noteMotion.Y(0, 2) / 30.0;
                bool motionOk = a != null && b != null && c != null && anim != null && d == null
                                && Math.Abs(a.X - expectedX) < 1e-6
                                && Math.Abs(a.Y - expectedY) < 1e-6
                                && Math.Abs(a.Width - 40) < 1e-6
                                && Math.Abs(a.Height - 15 * expectedTimeScale) < 1e-6
                                && a.Rotation == 30 && a.Red == 0 && a.Green == 255 && a.Blue == 0
                                && Math.Abs(b.X - (160 + noteMotion.X(100, 0))) < 1e-6
                                && Math.Abs(b.Y - (90 + noteMotion.Y(200, 0))) < 1e-6
                                && Math.Abs(c.X - 160) < 1e-6 && Math.Abs(c.Y - 90) < 1e-6
                                && anim.FrameIndex == 2;
                if (!motionOk) { fail++; sb.AppendLine("ImageMotion values/layer scope/frame failed"); }

                var middleMotion = Play.NoteMotionSampler.Sample(timeline, 500, 1);
                var middleRows = Play.ImageMotionSampler.Sample(timeline, catalog, middleMotion, 500);
                var cMiddle = middleRows.FirstOrDefault(x => x.Image.Id == "c");
                bool imageSentinelDefaultsOk = cMiddle != null
                    && Math.Abs(cMiddle.X - 180.0) < 1e-6
                    && Math.Abs(cMiddle.Width - 30.0) < 1e-6
                    && Math.Abs(cMiddle.Alpha - 1.0) < 1e-9;
                if (!imageSentinelDefaultsOk)
                {
                    fail++;
                    sb.AppendLine("ImageMotion '_' first-event defaults failed");
                }

                catalog.AddTimelineDiagnostics(VsmTimeline.Parse(
                    "0,0,linear,0,0,imgskewx_a,-1\n" +
                    "0,0,linear,0,0,imgx_missing,-1\n", chart, 120));
                bool diagnosticsOk = catalog.CompatibilityWarnings.Any(w => w.Contains("imgskewx"))
                                     && catalog.CompatibilityWarnings.Any(w => w.Contains("missing"));
                if (!diagnosticsOk) { fail++; sb.AppendLine("VSP compatibility diagnostics failed"); }

                string localPath = Path.Combine(root, "ENCORE.vsp");
                File.WriteAllText(localPath, "#Layer\nfront,5\n#Image\nfront:\nstatic,c,c.png,1\n");
                File.WriteAllText(Path.Combine(root, "ENCORE.vsc"), "");
                File.WriteAllText(Path.Combine(root, "GLOBAL.vsp"),
                    "#Layer\nfront,5\n#Image\nfront:\nstatic,a,a.png,1\n");
                var local = VspCatalog.LoadForChart(Path.Combine(root, "ENCORE.vsc"));
                File.Delete(localPath);
                var global = VspCatalog.LoadForChart(Path.Combine(root, "ENCORE.vsc"));
                bool fallbackOk = local.Find("c") != null && global.Find("a") != null;
                if (!fallbackOk) { fail++; sb.AppendLine("VSP difficulty/GLOBAL fallback failed"); }

                bool missingRejected = false;
                try
                {
                    VspCatalog.Parse("#Layer\nmain,0\n#Image\nmain:\nstatic,x,missing.png,1\n",
                        Path.Combine(root, "bad.vsp"), root, Size);
                }
                catch (InvalidDataException) { missingRejected = true; }
                if (!missingRejected) { fail++; sb.AppendLine("VSP missing asset was not rejected"); }

                bool badFramesRejected = false;
                try
                {
                    VspCatalog.Parse(
                        "#Layer\nmain,0\n#Image\nmain:\nanimated,x,strip.png,1,3\n",
                        Path.Combine(root, "bad.vsp"), root, Size);
                }
                catch (InvalidDataException) { badFramesRejected = true; }
                if (!badFramesRejected) { fail++; sb.AppendLine("VSP strip divisibility was not checked"); }

                sb.AppendLine($"VSP images schema={schemaOk} defaults={defaultsOk} "
                              + $"motion={motionOk} sentinels={imageSentinelDefaultsOk} "
                              + $"diagnostics={diagnosticsOk} fallback={fallbackOk}");
                sb.AppendLine("vsp image checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static bool IsTargetImageMod(string name)
            => VspCatalog.TryImageMod(name, out _, out _);

        static void WritePngHeader(string path, int width, int height)
        {
            var bytes = new byte[24];
            bytes[0] = 0x89;
            bytes[1] = 0x50;
            bytes[2] = 0x4e;
            bytes[3] = 0x47;
            bytes[4] = 0x0d;
            bytes[5] = 0x0a;
            bytes[6] = 0x1a;
            bytes[7] = 0x0a;
            bytes[11] = 0x0d;
            bytes[12] = (byte)'I';
            bytes[13] = (byte)'H';
            bytes[14] = (byte)'D';
            bytes[15] = (byte)'R';
            bytes[16] = (byte)(width >> 24);
            bytes[17] = (byte)(width >> 16);
            bytes[18] = (byte)(width >> 8);
            bytes[19] = (byte)width;
            bytes[20] = (byte)(height >> 24);
            bytes[21] = (byte)(height >> 16);
            bytes[22] = (byte)(height >> 8);
            bytes[23] = (byte)height;
            File.WriteAllBytes(path, bytes);
        }

        static void CheckVspCorpus(StringBuilder sb)
        {
            int files = 0, images = 0, rows = 0, samples = 0, failures = 0;
            foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
            {
                double initialBpm = ParseBpm(song.BpmDisplay) * 2.0;
                foreach (string difficulty in song.Difficulties)
                {
                    string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                    try
                    {
                        var catalog = VspCatalog.LoadForChart(vscPath);
                        if (catalog.Images.Count == 0) continue;
                        var chart = VscParser.ParseFile(vscPath);
                        string vsmPath = Path.ChangeExtension(vscPath, ".vsm");
                        var vsm = VsmTimeline.Load(vsmPath, chart, initialBpm > 1 ? initialBpm : 240);
                        var targetEvents = vsm.Events.FindAll(e => e.Proxy == -1 && IsTargetImageMod(e.Name));
                        catalog.AddTimelineDiagnostics(vsm);
                        files++;
                        images += catalog.Images.Count;
                        rows += targetEvents.Count;

                        var times = new List<double>();
                        foreach (var e in chart.Events)
                            if (e.Type == 3) times.Add(e.Ms);
                        foreach (var e in targetEvents)
                        {
                            times.Add(e.StartMs);
                            if (e.DurationMs > 0)
                            {
                                times.Add(e.StartMs + e.DurationMs * 0.5);
                                times.Add(e.StartMs + e.DurationMs);
                            }
                        }
                        double first = chart.Events.Count == 0 ? 0 : chart.Events.Min(e => e.Ms);
                        double last = chart.Events.Count == 0 ? 0 : chart.Events.Max(e =>
                            e.Type == 2 ? Math.Max(e.Ms, e.End) : e.Ms);
                        for (double t = first; t <= last; t += 100.0) times.Add(t);
                        foreach (double time in times)
                        {
                            var note = Play.NoteMotionSampler.Sample(vsm, time, 1);
                            var imageRows = Play.ImageMotionSampler.Sample(vsm, catalog, note, time);
                            for (int i = 0; i < imageRows.Count; i++)
                            {
                                var row = imageRows[i];
                                bool ok = double.IsFinite(row.X) && double.IsFinite(row.Y)
                                    && double.IsFinite(row.Width) && double.IsFinite(row.Height)
                                    && double.IsFinite(row.Rotation) && double.IsFinite(row.Alpha);
                                if (!ok)
                                {
                                    failures++;
                                    if (failures <= 8) sb.AppendLine(
                                        $"VSP ERROR {song.FolderRel}/{difficulty} {row.Image.Id} at {time:F3}ms");
                                }
                            }
                            samples++;
                        }
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        if (failures <= 8)
                            sb.AppendLine($"VSP CORPUS ERROR {song.FolderRel}/{difficulty}: {ex.Message}");
                    }
                }
            }
            sb.AppendLine($"VSP CORPUS files={files} images={images} source-events={rows} samples={samples} failures={failures}");
            sb.AppendLine("vsp corpus checks failed=" + failures);
        }

        static void CheckChartReloadAndLibrary(StringBuilder sb)
        {
            string root = Path.Combine(Path.GetTempPath(), "IcReloadTest_" + Guid.NewGuid().ToString("N"));
            string switchedRoot = Path.Combine(Path.GetTempPath(), "IcLibrarySwitch_" + Guid.NewGuid().ToString("N"));
            string songDir = Path.Combine(root, "ReloadCase");
            Directory.CreateDirectory(songDir);
            string switchedSongDir = Path.Combine(switchedRoot, "PortableCase");
            Directory.CreateDirectory(switchedSongDir);
            File.WriteAllText(Path.Combine(songDir, "info.json"),
                "{\"name\":\"Before\",\"artist\":\"Tester\",\"bpm_display\":\"120\"}");
            File.WriteAllText(Path.Combine(songDir, "ENCORE.vsc"), "0.00,0,0\n");
            File.WriteAllText(Path.Combine(switchedSongDir, "info.json"),
                "{\"name\":\"Portable\",\"artist\":\"Tester\",\"bpm_display\":\"180\"}");
            File.WriteAllText(Path.Combine(switchedSongDir, "FINALE.vsc"), "0.00,0,0\n");

            int fail = 0;
            try
            {
                var app = new App.AppController(root) { Autoplay = true };
                app.Boot("ReloadCase", "ENCORE");
                if (!app.StartPlay()) throw new InvalidOperationException("initial StartPlay failed");
                var oldSession = app.Session;
                var oldChart = app.Chart;
                app.TogglePause();

                File.Delete(Path.Combine(songDir, "ENCORE.vsc"));
                bool failedAsExpected = !app.ReloadCurrentChart();
                if (!failedAsExpected || !ReferenceEquals(app.Session, oldSession)
                    || !ReferenceEquals(app.Chart, oldChart) || app.IsRunning
                    || string.IsNullOrEmpty(app.LastError))
                {
                    fail++;
                    sb.AppendLine("RELOAD invalid chart: old session/state was not preserved");
                }

                File.WriteAllText(Path.Combine(songDir, "ENCORE.vsc"), "0.00,0,0\n1000.00,0,1\n");
                bool reloaded = app.ReloadCurrentChart();
                if (!reloaded || ReferenceEquals(app.Session, oldSession)
                    || app.Session.NoteCount != 2 || app.Session.Score > 0.01 || !app.IsRunning)
                {
                    fail++;
                    sb.AppendLine("RELOAD updated chart: new session was not built");
                }

                File.WriteAllText(Path.Combine(songDir, "info.json"),
                    "{\"name\":\"After\",\"artist\":\"Tester\",\"bpm_display\":\"140\"}");
                File.WriteAllText(Path.Combine(songDir, "FINALE.vsc"), "0.00,0,0\n");
                app.OpenSongSelect();
                bool refreshed = app.ReloadLibrary();
                if (!refreshed || app.CurrentSong.Title != "After"
                    || app.CurrentSong.BpmDisplay != "140"
                    || app.CurrentDifficulty != "ENCORE"
                    || app.CurrentSong.Difficulties.Count != 2)
                {
                    fail++;
                    sb.AppendLine("LIBRARY refresh did not update metadata/difficulties or preserve selection");
                }

                File.Delete(Path.Combine(songDir, "ENCORE.vsc"));
                refreshed = app.ReloadLibrary();
                if (!refreshed || app.CurrentDifficulty != "FINALE"
                    || !app.LibraryRefreshMessage.Contains("回退"))
                {
                    fail++;
                    sb.AppendLine("LIBRARY refresh did not fall back after selected difficulty was removed");
                }

                bool switched = app.ReloadLibrary(switchedRoot);
                if (!switched || app.ChartsRoot != switchedRoot || app.Songs.Count != 1
                    || app.CurrentSong.Title != "Portable" || app.CurrentDifficulty != "FINALE")
                {
                    fail++;
                    sb.AppendLine("LIBRARY refresh did not switch to a newly available portable root");
                }

                sb.AppendLine($"RELOAD transactional={fail == 0} library-refresh={refreshed}");
                sb.AppendLine("chart reload checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
                if (Directory.Exists(switchedRoot)) Directory.Delete(switchedRoot, true);
            }
        }

        static void CheckResultEndTime(StringBuilder sb)
        {
            int fail = 0;
            double Run(double chartEndMs, double musicEndMs, out double durationMs)
            {
                string root = Path.Combine(Path.GetTempPath(), "IcEndTime_" + Guid.NewGuid().ToString("N"));
                string songDir = Path.Combine(root, "EndCase");
                Directory.CreateDirectory(songDir);
                try
                {
                    File.WriteAllText(Path.Combine(songDir, "info.json"),
                        "{\"name\":\"End Test\",\"artist\":\"Tester\",\"bpm_display\":\"120\"}");
                    File.WriteAllText(Path.Combine(songDir, "ENCORE.vsc"),
                        "0.00,0,0\n"
                        + chartEndMs.ToString("F3", CultureInfo.InvariantCulture) + ",0,1\n");
                    var app = new App.AppController(root) { Autoplay = true };
                    app.Boot("EndCase", "ENCORE");
                    if (!app.StartPlay()) throw new InvalidOperationException("StartPlay failed");
                    app.SetMusicDurationMs(musicEndMs);
                    durationMs = app.DurationMs;
                    var none = new bool[4];
                    int guard = 0;
                    while (app.State == App.AppState.Play && guard++ < 20000)
                        app.Update(5.0, none, none);
                    if (app.State != App.AppState.Results) fail++;
                    return app.NowMs;
                }
                finally
                {
                    if (Directory.Exists(root)) Directory.Delete(root, true);
                }
            }

            double musicLaterMs = Run(5000, 10000, out double musicLaterDuration);
            double chartLaterMs = Run(12000, 6000, out double chartLaterDuration);
            bool musicLaterOk = Math.Abs(musicLaterDuration - 10000) < 1e-6
                                && musicLaterMs >= 10000;
            bool chartLaterOk = Math.Abs(chartLaterDuration - 12000) < 1e-6
                                && chartLaterMs >= 12000;
            if (!musicLaterOk) fail++;
            if (!chartLaterOk) fail++;
            sb.AppendLine($"END TIME music-later={musicLaterOk}@{musicLaterMs:F0}ms "
                          + $"chart-later={chartLaterOk}@{chartLaterMs:F0}ms");
            sb.AppendLine("result end time checks failed=" + fail);
        }

        sealed class FakeClock : App.ITimeSource
        {
            public double NowMs { get; set; }
            public bool IsRunning => true;
            public void Start(double startMs) { NowMs = startMs; }
            public void Pause() { }
            public void Resume() { }
            public void Seek(double ms) { NowMs = ms; }
            public void Advance(double deltaMs) { NowMs += deltaMs; }
        }

        /// <summary>
        /// Integration check of the M2 flow: boot straight into a chart, let autoplay run the whole
        /// song at 100ms steps, and assert the controller reaches Results with a perfect score.
        /// </summary>
        static void CheckAppFlow(StringBuilder sb)
        {
            int fail = 0;
            try
            {
                var app = new App.AppController(ChartLibrary.DefaultRoot) { Autoplay = true };
                app.Boot("APO", "ENCORE");
                if (app.State != App.AppState.MainMenu)
                {
                    fail++;
                    sb.AppendLine("FLOW boot: expected MainMenu, got " + app.State);
                }

                app.OpenSettings();
                if (app.State != App.AppState.Settings || app.SettingsReturnState != App.AppState.MainMenu)
                {
                    fail++;
                    sb.AppendLine("FLOW: main-menu settings round trip is invalid");
                }
                app.CloseSettings();
                if (app.State != App.AppState.MainMenu)
                {
                    fail++;
                    sb.AppendLine("FLOW: settings did not return to main menu");
                }

                app.OpenSongSelect();
                if (app.State != App.AppState.SongSelect)
                {
                    fail++;
                    sb.AppendLine("FLOW: song select did not open");
                }
                app.OpenSettings();
                app.CloseSettings();
                if (app.State != App.AppState.SongSelect)
                {
                    fail++;
                    sb.AppendLine("FLOW: settings did not return to song select");
                }
                if (!app.StartPlay() || app.State != App.AppState.Play)
                {
                    fail++;
                    sb.AppendLine("FLOW: play did not start from song select");
                }

                var none = new bool[4];
                // 5ms steps ~ 200fps: autoplay must land inside the +-35ms AC window
                int guard = 0;
                while (app.State == App.AppState.Play && guard++ < 120000)
                    app.Update(5.0, none, none);

                if (app.State != App.AppState.Results) { fail++; sb.AppendLine("FLOW: expected Results after the last note, got " + app.State); }
                if (app.Session == null || Math.Abs(app.Session.Score - 1010000.0) > 0.5)
                {
                    fail++;
                    sb.AppendLine("FLOW: autoplay score = " + (app.Session != null ? app.Session.Score.ToString("F1") : "null"));
                }

                // restart from Results must go back into Play with a fresh session
                app.Restart();
                if (app.State != App.AppState.Play) { fail++; sb.AppendLine("FLOW: restart from Results stayed in " + app.State); }
                if (app.Session == null || app.Session.Score > 0.01) { fail++; sb.AppendLine("FLOW: restart did not reset the score"); }

                sb.AppendLine("flow checks failed=" + fail);
            }
            catch (Exception ex)
            {
                sb.AppendLine("FLOW EXCEPTION: " + ex.Message);
            }
        }

        /// <summary>
        /// Pure check of the gimmick crop rule (docs/GIMMICK.md §11.11): the default is the lane
        /// strip, writing prcl/prcr replaces both edges as-is, and a negative width swaps them.
        /// </summary>
        static void CheckGimmickCrop(StringBuilder sb)
        {
            int fail = 0;

            void Expect(string name, Play.GimmickCrop c, float l, float r, float t, float b)
            {
                bool ok = Math.Abs(c.Left - l) < 0.01f && Math.Abs(c.Right - r) < 0.01f
                          && Math.Abs(c.Top - t) < 0.01f && Math.Abs(c.Bottom - b) < 0.01f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "CROP {0}: {1} [{2:0.#},{3:0.#} - {4:0.#},{5:0.#}] expected [{6:0.#},{7:0.#} - {8:0.#},{9:0.#}]",
                    name, ok ? "ok" : "FAIL", c.Left, c.Top, c.Right, c.Bottom, l, t, r, b));
            }

            var d = Play.GimmickCrop.FromMods(Play.GimmickCrop.UnsetSentinel, Play.GimmickCrop.UnsetSentinel);
            Expect("default=lanestrip", d, 113, 208, 0, 165);
            if (d.IncludesUi) { fail++; sb.AppendLine("CROP default must not include UI"); }

            var full = Play.GimmickCrop.FromMods(320, Play.GimmickCrop.UnsetSentinel);
            Expect("prcl=320 => full width", full, 0.35f, 320, 0, 165);
            if (!full.IncludesUi) { fail++; sb.AppendLine("CROP prcl=320 must include UI"); }

            var left = Play.GimmickCrop.FromMods(160, Play.GimmickCrop.UnsetSentinel);
            Expect("prcl=160 => 0.35..160", left, 0.35f, 160, 0, 165);

            var slice = Play.GimmickCrop.FromMods(114, 138);
            Expect("pair 114/138", slice, 114, 138, 0, 165);
            if (slice.IncludesUi) { fail++; sb.AppendLine("CROP 24px slice must not include UI"); }

            sb.AppendLine("gimmick crop checks failed=" + fail);
        }

        static void CheckGimmickProxySampling(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!proxies:2\n" +
                "0,2,linear,_,10,prx,0\n" +
                "0,2,linear,_,1.5,przm,0\n" +
                "0,0,linear,_,0.5,pra,0\n" +
                "0,0,linear,_,113,prcl,0\n" +
                "0,0,linear,_,208,prcr,0\n" +
                "0,0,linear,_,90,prrz,0\n" +
                "0,0,linear,_,180,prrx,0\n" +
                "0,0,linear,_,180,prry,0\n" +
                "0,0,linear,_,0.25,prsx,0\n" +
                "0,0,linear,_,0.5,prsy,0\n" +
                "0,0,linear,1,1,pra,1\n", chart, 120);
            var proxies = Play.GimmickProxySampler.Sample(timeline, 500, true);
            bool tracksOk = timeline.HasProxyEvents && timeline.ProxyCount == 2
                && Math.Abs(timeline.ProxyValueAt("prx", 500, 0, 0) - 5) < 1e-6
                && Math.Abs(timeline.ProxyValueAt("przm", 500, 1, 0) - 1.25) < 1e-6
                && Math.Abs(timeline.ProxyValueAt("przm", 0, 1, 1) - 1) < 1e-6;
            var first = proxies.Count == 2 ? proxies[0] : null;
            var second = proxies.Count == 2 ? proxies[1] : null;
            bool samplingOk = first != null && first.Renderable
                && Math.Abs(first.Transform.OffsetX - 5) < 1e-4
                && Math.Abs(first.Transform.ScaleX + 1.25) < 1e-4
                && Math.Abs(first.Transform.ScaleY + 1.25) < 1e-4
                && Math.Abs(first.Transform.RotationDeg - 90) < 1e-4
                && Math.Abs(first.Transform.Alpha - 0.5) < 1e-4
                && Math.Abs(first.Transform.SkewX - 0.25) < 1e-4
                && Math.Abs(first.Transform.SkewY - 0.5) < 1e-4
                && Math.Abs(first.Crop.Left - 113) < 1e-4
                && Math.Abs(first.Crop.Right - 208) < 1e-4
                && second != null && second.Renderable
                && Math.Abs(second.Transform.Alpha - 1) < 1e-4;
            if (!tracksOk || !samplingOk) fail++;
            sb.AppendLine($"GIMMICK PROXY tracks={tracksOk} sampling={samplingOk} count={proxies.Count}");
            sb.AppendLine("gimmick proxy checks failed=" + fail);
        }

        static void CheckRenderPriority(StringBuilder sb)
        {
            int fail = 0;
            int[] ascending =
            {
                View.RenderPriority.ParticleMask,
                View.RenderPriority.MaskedStars,
                View.RenderPriority.AngelstarMode0,
                View.RenderPriority.BackgroundParticle,
                View.RenderPriority.GlowBack,
                View.RenderPriority.GlowFront,
                View.RenderPriority.AngelstarMode1,
                View.RenderPriority.Track,
                View.RenderPriority.PressedHold,
                View.RenderPriority.GradientStars,
                View.RenderPriority.HoldOverlay,
                View.RenderPriority.AngelstarMode2,
                View.RenderPriority.BloodBar,
                View.RenderPriority.Note,
                View.RenderPriority.PressIndicator,
                View.RenderPriority.HitParticles,
                View.RenderPriority.JudgmentDisplay,
                View.RenderPriority.ImageUi,
                View.RenderPriority.FixedHud,
            };
            bool ordered = true;
            for (int i = 1; i < ascending.Length; i++)
                ordered &= ascending[i - 1] < ascending[i];

            bool vspLayers = View.RenderPriority.Track < 0
                && 0 < View.RenderPriority.AngelstarMode2
                && View.RenderPriority.AngelstarMode2 < View.RenderPriority.BloodBar
                && View.RenderPriority.BloodBar < View.RenderPriority.Note
                && View.RenderPriority.Note == 350
                && 500 > View.RenderPriority.HitParticles
                && View.RenderPriority.ImageUi > View.RenderPriority.JudgmentDisplay
                && View.RenderPriority.FixedHud > View.RenderPriority.ImageUi;
            bool holds = View.RenderPriority.Hold(false) == View.RenderPriority.Note
                && View.RenderPriority.Hold(true) == View.RenderPriority.PressedHold;
            bool clamps = View.RenderPriority.ClampVsp(-40000) == short.MinValue
                && View.RenderPriority.ClampVsp(40000) == short.MaxValue
                && View.RenderPriority.ClampVsp(-15999) == -15999
                && View.RenderPriority.ClampVsp(15999) == 15999
                && View.RenderPriority.ClampVsp(50.4) == 50;
            bool lanes = Math.Abs(View.PlayfieldView.BaseLaneX(0) - 126) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(3) - 195) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(4) - 137) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(5) - 160) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(6) - 183) < 1e-9;
            bool stableDepth = View.RenderPriority.StableNoteDepth(0, 1, 0)
                                   < View.RenderPriority.StableNoteDepth(0, 0, 0)
                && View.RenderPriority.StableNoteDepth(1, 0, 0)
                                   < View.RenderPriority.StableNoteDepth(0, 0, 0)
                && View.RenderPriority.StableNoteDepth(0, 0, 2)
                                   < View.RenderPriority.StableNoteDepth(0, 0, 0);
            if (!ordered || !vspLayers || !holds || !clamps || !lanes || !stableDepth) fail++;

            sb.AppendLine($"RENDER PRIORITY ordered={ordered} vsp={vspLayers} "
                          + $"holds={holds} clamp={clamps} lanes={lanes} stable={stableDepth}");
            sb.AppendLine("render priority checks failed=" + fail);
        }

        struct Expect
        {
            public int Events;
            public int NoteCount;
        }

        static Dictionary<string, Expect> LoadOracle()
        {
            var map = new Dictionary<string, Expect>();
            string path = "Assets/StreamingAssets/oracle.tsv";
            if (!File.Exists(path)) return map;
            foreach (string line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                string[] p = line.Split('\t');
                if (p.Length < 4) continue;
                map[p[0] + "/" + p[1]] = new Expect
                {
                    Events = int.Parse(p[2], CultureInfo.InvariantCulture),
                    NoteCount = int.Parse(p[3], CultureInfo.InvariantCulture),
                };
            }
            return map;
        }

        static double ParseBpm(string s)
        {
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return v;
            return 120;
        }
    }
}
