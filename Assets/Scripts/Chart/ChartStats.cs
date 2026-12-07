using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace InfinityCreating
{
    /// <summary>
    /// The six difficulty dimensions the original draws on song-select page 2, in display order.
    /// Field names follow the game's globals: CHIP=note_stat, TECH=tech_stat, STREAM=speed_stat,
    /// CHORD=multi_stat, BURST=fill_stat, GIMMICK=gimmick_stat.
    /// </summary>
    public struct ChartStatValues
    {
        public const int Count = 6;

        public static readonly string[] Labels =
            { "CHIP", "TECH", "STREAM", "CHORD", "BURST", "GIMMICK" };

        public double Chip;
        public double Tech;
        public double Stream;
        public double Chord;
        public double Burst;
        public double Gimmick;

        public double this[int index]
        {
            get
            {
                switch (index)
                {
                    case 0: return Chip;
                    case 1: return Tech;
                    case 2: return Stream;
                    case 3: return Chord;
                    case 4: return Burst;
                    default: return Gimmick;
                }
            }
        }
    }

    /// <summary>Raw counters plus the six values for one chart.</summary>
    public sealed class ChartStatsResult
    {
        public static readonly ChartStatsResult Empty = new ChartStatsResult();

        public ChartStatValues Values;
        public long NoteCount;
        public long NormalNotes;
        public long HoldNotes;
        public long HoldPieces;
        public long Bumpers;
        public long MultiNotes;
        public double PeakDensity;
        public double AverageDensity;
        public double JackStat;
        public double ChainStat;
        public double LengthSeconds;
        public double LastNoteMs;
        public double GimmickWeight;

        public bool HasGimmick => Values.Gimmick > 0.0;

        /// <summary>True when the counters came from the game's own .stats_custom cache.</summary>
        public bool FromEngineCache;

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "notes={0} chip={1:0.00} tech={2:0.00} stream={3:0.00} chord={4:0.00} burst={5:0.00} gimmick={6:0.00}",
                NoteCount, Values.Chip, Values.Tech, Values.Stream, Values.Chord, Values.Burst,
                Values.Gimmick);
        }
    }

    /// <summary>
        /// Port of the original's song data pipeline (parse + bucket + stats).
    ///
    /// <para>The scan is streaming and allocation free per row, so a 140 MB chart costs a bounded
    /// amount of memory instead of materialising the whole file. Every place the original could
    /// produce a non-finite or out-of-range result is clamped here: negative timestamps, rows past
    /// the end of the audio, a missing audio file (length 0), hold lengths that overflow an int and
    /// non-finite mod weights.</para>
    ///
    /// <para>Deliberate deviations, both documented at their site: fake (<c>noinput</c>) notes are
    /// not counted (the original has no such concept, and the player does not judge them), and
    /// <c>peakBeatDensity</c>/<c>lowestDensity</c> are not computed because nothing displays them.</para>
    /// </summary>
    public static class ChartStats
    {
        /// <summary>Bar full scale from the original (<c>max_val</c>).</summary>
        public const double BarMax = 200.0;

        /// <summary>Density buckets are one second wide; a 10 hour chart is the hard ceiling.</summary>
        public const int MaxBuckets = 36000;

        /// <summary>Cap for the duplicate-timestamp set, so a note bomb cannot eat the heap.</summary>
        public const int MaxMultiEntries = 1000000;

        const int MaxHoldParts = 10000000;

        // ------------------------------------------------------------------ engine cache

        /// <summary>
        /// The game's own counters for a custom chart, when its cache is still valid.
        ///
        /// <para>Custom charts do not go through <c>parseSongDataFromBinary</c>: the text loader
        /// (<c>load_text_chart</c>) ends with <c>array_sort(notes, by time)</c>, and GameMaker's sort is
        /// not stable, so notes sharing a timestamp come out permuted. <c>jackStat</c> / <c>chainStat</c>
        /// depend on adjacency and the density discount depends on which note of a chord is seen first,
        /// so those three counters differ from a plain file-order scan on any chord-heavy chart. Charts
        /// without duplicate timestamps match exactly (verified 11/11 against the game's caches).
        /// Reading the engine's own numbers keeps the panel identical to the original instead of
        /// guessing that permutation.</para>
        ///
        /// <para>Validity is the same check the game uses: <c>sha1(.vsc)</c> followed by
        /// <c>sha1(.vsm)</c> when a mod file exists, compared with the <c>checksum</c> field. A stale or
        /// missing cache returns null and the caller falls back to scanning.</para>
        /// </summary>
        public static ChartStatsResult TryReadEngineCounters(string statsPath, string vscPath,
            string vsmPath, double audioSeconds, double modWeight, string chartId)
        {
            if (string.IsNullOrEmpty(statsPath) || !File.Exists(statsPath)) return null;
            if (string.IsNullOrEmpty(vscPath) || !File.Exists(vscPath)) return null;

            string checksum = EngineChecksum(vscPath, vsmPath);
            if (checksum == null) return null;

            try
            {
                string stored = null;
                var values = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (string raw in File.ReadAllLines(statsPath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '[' || line[0] == ';') continue;
                    int equals = line.IndexOf('=');
                    if (equals <= 0) continue;
                    string key = line.Substring(0, equals).Trim();
                    string value = line.Substring(equals + 1).Trim();
                    if (key == "checksum")
                    {
                        stored = value.Trim('"');
                        continue;
                    }
                    if (double.TryParse(value.Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture,
                            out double parsed))
                        values[key] = parsed;
                }

                if (!string.Equals(stored, checksum, StringComparison.OrdinalIgnoreCase)) return null;
                if (!TryGet(values, "noteCount", out long noteCount)) return null;
                if (!TryGet(values, "averageDensity", out double averageDensity)) return null;
                if (!TryGet(values, "peakDensity", out double peakDensity)) return null;
                if (!TryGet(values, "jackStat", out double jackStat)) return null;
                if (!TryGet(values, "chainStat", out double chainStat)) return null;
                TryGet(values, "normalNotes", out long normalNotes);
                TryGet(values, "holdNotes", out long holdNotes);
                TryGet(values, "holdPieces", out long holdPieces);
                TryGet(values, "bumpers", out long bumpers);
                TryGet(values, "multiNoteCount", out long multiNotes);

                double length = SafeLength(audioSeconds, 0.0);
                double density = averageDensity;
                if (IsHalvedChart(chartId))
                {
                    length /= 2.0;
                    density *= 2.0;
                }

                var result = new ChartStatsResult
                {
                    NoteCount = noteCount,
                    NormalNotes = normalNotes,
                    HoldNotes = holdNotes,
                    HoldPieces = holdPieces,
                    Bumpers = bumpers,
                    MultiNotes = multiNotes,
                    PeakDensity = peakDensity,
                    AverageDensity = density,
                    JackStat = jackStat,
                    ChainStat = chainStat,
                    LengthSeconds = length,
                    GimmickWeight = double.IsFinite(modWeight) && modWeight > 0.0 ? modWeight : 0.0,
                    FromEngineCache = true,
                };
                result.Values = Evaluate(result, length, density);
                return result;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>sha1(.vsc) + sha1(.vsm) when the mod file exists, exactly like the game keys the cache.</summary>
        public static string EngineChecksum(string vscPath, string vsmPath)
        {
            string chart = Sha1Hex(vscPath);
            if (chart == null) return null;
            string mods = string.IsNullOrEmpty(vsmPath) ? null : Sha1Hex(vsmPath);
            return mods == null ? chart : chart + mods;
        }

        static string Sha1Hex(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                using (var sha = SHA1.Create())
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan))
                {
                    byte[] hash = sha.ComputeHash(stream);
                    var text = new StringBuilder(hash.Length * 2);
                    for (int i = 0; i < hash.Length; i++) text.Append(hash[i].ToString("x2"));
                    return text.ToString();
                }
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        static bool TryGet<T>(Dictionary<string, double> values, string key, out T result)
        {
            result = default;
            if (!values.TryGetValue(key, out double value) || !double.IsFinite(value)) return false;
            if (typeof(T) == typeof(long))
            {
                result = (T)(object)(long)Math.Round(value);
                return true;
            }
            result = (T)(object)value;
            return true;
        }

        // ------------------------------------------------------------------ entry points

        public static ChartStatsResult FromFile(string vscPath, double audioSeconds, double modWeight,
            double initialBpm, string chartId)
        {
            if (string.IsNullOrEmpty(vscPath) || !File.Exists(vscPath)) return ChartStatsResult.Empty;

            // Two passes: the first collects the BPM map (hold piece counts depend on the BPM at the
            // hold's timestamp, and PlaySession applies a BPM change at T before the notes at T, which
            // file order alone cannot guarantee) plus the last timestamp. Both arrays stay small.
            var pre = new PreScan();
            try
            {
                using (var lines = new VscLineScanner(vscPath))
                {
                    while (lines.Next(out ReadOnlySpan<char> line)) pre.Feed(line);
                }
            }
            catch (IOException)
            {
                return ChartStatsResult.Empty;
            }
            catch (UnauthorizedAccessException)
            {
                return ChartStatsResult.Empty;
            }

            // The original divides by audio_sound_length(); with no readable audio the last timestamp
            // stands in, so every division stays finite.
            double length = SafeLength(audioSeconds, pre.LastNoteMs);

            var scan = new Scan(initialBpm, length, pre.SortedBpmTimes(out double[] bpmValues), bpmValues);
            try
            {
                using (var lines = new VscLineScanner(vscPath))
                {
                    while (lines.Next(out ReadOnlySpan<char> line)) scan.Feed(line);
                }
            }
            catch (IOException)
            {
                return ChartStatsResult.Empty;
            }
            catch (UnauthorizedAccessException)
            {
                return ChartStatsResult.Empty;
            }
            return scan.Finish(length, modWeight, chartId);
        }

        public static ChartStatsResult FromText(string text, double audioSeconds, double modWeight,
            double initialBpm, string chartId)
        {
            var pre = new PreScan();
            if (!string.IsNullOrEmpty(text))
            {
                int at = 0;
                while (at < text.Length)
                {
                    int newline = text.IndexOf('\n', at);
                    int stop = newline < 0 ? text.Length : newline;
                    pre.Feed(text.AsSpan(at, stop - at));
                    if (newline < 0) break;
                    at = newline + 1;
                }
            }

            double length = SafeLength(audioSeconds, pre.LastNoteMs);
            var scan = new Scan(initialBpm, length, pre.SortedBpmTimes(out double[] bpmValues), bpmValues);
            if (!string.IsNullOrEmpty(text))
            {
                int at = 0;
                while (at < text.Length)
                {
                    int newline = text.IndexOf('\n', at);
                    int stop = newline < 0 ? text.Length : newline;
                    scan.Feed(text.AsSpan(at, stop - at));
                    if (newline < 0) break;
                    at = newline + 1;
                }
            }
            return scan.Finish(length, modWeight, chartId);
        }

        /// <summary>Timestamps and BPM changes from the cheap first pass.</summary>
        sealed class PreScan
        {
            const int MaxBpmChanges = 200000;

            readonly List<double> times = new List<double>();
            readonly List<double> values = new List<double>();

            public double LastNoteMs { get; private set; }

            public void Feed(ReadOnlySpan<char> raw)
            {
                int comment = raw.IndexOf("//".AsSpan());
                if (comment >= 0) raw = raw.Slice(0, comment);
                ReadOnlySpan<char> line = raw.Trim();
                if (line.Length == 0) return;
                char first = line[0];
                if (first == '}') return;
                if ((first | 0x20) == 't')
                {
                    if (line.StartsWith("timinggroup".AsSpan(), StringComparison.OrdinalIgnoreCase)) return;
                }
                else if ((first | 0x20) == 'd')
                {
                    if (line.StartsWith("density".AsSpan(), StringComparison.OrdinalIgnoreCase)) return;
                }

                ReadOnlySpan<char> field0 = NextField(line, 0, out int after0);
                if (after0 < 0) return;
                ReadOnlySpan<char> field1 = NextField(line, after0, out int after1);
                if (!TryParseDouble(field0, out double ms) || !double.IsFinite(ms) || Math.Abs(ms) > 3.6e9)
                    return;
                // Charts can start their BPM map before the audio (e.g. -50 ms), so negative
                // timestamps are valid here; only the song length probe ignores them.
                if (ms > LastNoteMs) LastNoteMs = ms;

                if (!TryParseInt(field1, out int type) || type != 3) return;
                if (times.Count >= MaxBpmChanges) return;
                if (after1 < 0) return;
                NextField(line, after1, out int after2);      // lane field, unused
                ReadOnlySpan<char> field3 = after2 < 0
                    ? ReadOnlySpan<char>.Empty
                    : NextField(line, after2, out _);
                int at = field3.IndexOf("b:".AsSpan());
                if (at < 0) return;
                ReadOnlySpan<char> rest = field3.Slice(at + 2);
                int stop = rest.IndexOf('|');
                if (stop >= 0) rest = rest.Slice(0, stop);
                if (!TryParseDouble(rest, out double value) || !double.IsFinite(value) || value <= 1.0) return;
                times.Add(ms);
                values.Add(value);
            }

            /// <summary>BPM changes sorted by timestamp; ties keep declaration order (last one wins).</summary>
            public double[] SortedBpmTimes(out double[] sortedValues)
            {
                int count = times.Count;
                sortedValues = Array.Empty<double>();
                if (count == 0) return Array.Empty<double>();

                var order = new int[count];
                for (int i = 0; i < count; i++) order[i] = i;
                Array.Sort(order, (a, b) =>
                {
                    int compare = times[a].CompareTo(times[b]);
                    return compare != 0 ? compare : a.CompareTo(b);
                });

                var sortedTimes = new double[count];
                sortedValues = new double[count];
                for (int i = 0; i < count; i++)
                {
                    sortedTimes[i] = times[order[i]];
                    sortedValues[i] = values[order[i]];
                }
                return sortedTimes;
            }
        }

        /// <summary>
        /// Song length in seconds. The original passes <c>audio_sound_length()</c>; when the audio is
        /// missing or unreadable the last note timestamp keeps every division finite instead of
        /// letting the six values become NaN.
        /// </summary>
        public static double SafeLength(double audioSeconds, double lastNoteMs)
        {
            if (double.IsFinite(audioSeconds) && audioSeconds > 1.0 && audioSeconds < 86400.0)
                return audioSeconds;
            double fallback = double.IsFinite(lastNoteMs) && lastNoteMs > 0.0 ? lastNoteMs / 1000.0 : 0.0;
            if (!double.IsFinite(fallback) || fallback < 1.0) return 1.0;
            return Math.Min(fallback, 86400.0);
        }

        /// <summary>The game starts the chart clock at <c>bpm_display * 2</c> (AppController does the same).</summary>
        public static double InitialBpm(string bpmDisplay)
        {
            if (double.TryParse((bpmDisplay ?? string.Empty).Trim(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double value) && value > 1.0 && value < 100000.0)
                return value * 2.0;
            return 240.0;
        }

        /// <summary><c>info.json</c> chart id, falling back to the folder name.</summary>
        public static string ChartIdOf(string vscPath, string fallback)
        {
            try
            {
                string directory = Path.GetDirectoryName(vscPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    string id = ChartLibrary.ReadJsonString(Path.Combine(directory, "info.json"), "chart_id");
                    if (!string.IsNullOrEmpty(id)) return id;
                    id = ChartLibrary.ReadJsonString(Path.Combine(directory, "shatterinfo.json"), "chart_id");
                    if (!string.IsNullOrEmpty(id)) return id;
                }
            }
            catch (IOException)
            {
            }
            return fallback ?? string.Empty;
        }

        /// <summary>
        /// <c>[mods] weight</c> from a <c>.vmv</c>. The file also carries a several-hundred-kilobyte
        /// <c>list=</c> row; the scanner skips it, and <c>weight</c> is read wherever it appears.
        /// </summary>
        public static double ReadModWeight(string vmvPath)
        {
            if (string.IsNullOrEmpty(vmvPath) || !File.Exists(vmvPath)) return 0.0;
            try
            {
                using (var lines = new VscLineScanner(vmvPath))
                {
                    bool inMods = false;
                    while (lines.Next(out ReadOnlySpan<char> raw))
                    {
                        ReadOnlySpan<char> line = raw.Trim();
                        if (line.Length == 0) continue;
                        if (line[0] == '[')
                        {
                            inMods = line.StartsWith("[mods]".AsSpan(), StringComparison.OrdinalIgnoreCase);
                            continue;
                        }
                        if (!inMods) continue;
                        int equals = line.IndexOf('=');
                        if (equals < 0) continue;
                        ReadOnlySpan<char> key = line.Slice(0, equals).Trim();
                        if (!key.Equals("weight".AsSpan(), StringComparison.OrdinalIgnoreCase)) continue;
                        ReadOnlySpan<char> value = line.Slice(equals + 1).Trim();
                        if (value.Length > 0 && value[0] == '"') value = value.Slice(1);
                        int quote = value.IndexOf('"');
                        if (quote >= 0) value = value.Slice(0, quote);
                        return TryParseDouble(value, out double weight) && weight > 0.0 && double.IsFinite(weight)
                            ? weight
                            : 0.0;
                    }
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            return 0.0;
        }

        // ------------------------------------------------------------------ display helpers

        /// <summary>Number as shown next to the bar. Never returns a non-finite or unbounded string.</summary>
        public static string FormatValue(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "\u2014";
            double rounded = Math.Round(value);
            if (rounded == 0.0) return "0";
            if (Math.Abs(rounded) >= 1e12) return rounded < 0.0 ? "-999G+" : "999G+";
            string text = rounded.ToString("0", CultureInfo.InvariantCulture);
            return text.Length > 12 ? (rounded < 0.0 ? "-OVER" : "OVER") : text;
        }

        /// <summary>Filled fraction of the bar; negatives (a short chart's BURST is negative) clamp to 0.</summary>
        public static float BarFraction(double value)
        {
            if (!double.IsFinite(value)) return 0f;
            double fraction = value / BarMax;
            if (fraction <= 0.0) return 0f;
            return fraction >= 1.0 ? 1f : (float)fraction;
        }

        /// <summary>Hue of the bar colour, 0..255 like <c>make_color_hsv</c>: 55 at 0, 255 at 200.</summary>
        public static float HueOf(double value)
        {
            double clamped = double.IsFinite(value) ? Math.Clamp(value, 0.0, BarMax) : 0.0;
            return (float)(55.0 + 200.0 * (clamped / BarMax));
        }

        /// <summary>White segment of the overflow branch: <c>min(val - 200, 200) / 200</c>.</summary>
        public static float OverflowFraction(double value)
        {
            if (!double.IsFinite(value)) return 0f;
            double fraction = (value - BarMax) / BarMax;
            if (fraction <= 0.0) return 0f;
            return fraction >= 1.0 ? 1f : (float)fraction;
        }

        /// <summary>The original hides the GIMMICK row when <c>gimmick_stat == 0</c>.</summary>
        public static bool ShowsGimmickRow(double gimmick) => gimmick > 0.0;

        // ------------------------------------------------------------------ scan

        sealed class Scan
        {
            double[] buckets;

            // duplicate-timestamp detection: same ms always lands in the same one-second bucket, so a
            // cleared-per-bucket set is exact for time-ordered charts and bounded in memory.
            readonly System.Collections.Generic.HashSet<long> seen =
                new System.Collections.Generic.HashSet<long>();
            long seenBucket = long.MinValue;

            double bpm;
            readonly double startingBpm;
            readonly double[] bpmTimes;
            readonly double[] bpmValues;
            int bpmIndex;
            double bpmCursorMs = double.NegativeInfinity;
            bool inGroup;
            bool groupNoInput;
            double groupDensityBpm = double.NaN;

            int previousLane = -1;
            double previousMs;

            long noteCount, normalNotes, holdNotes, holdPieces, bumpers, multiNotes;
            double jackStat, chainStat;
            double lastNoteMs;

            public Scan(double initialBpm, double lengthSeconds, double[] times, double[] values)
            {
                startingBpm = double.IsFinite(initialBpm) && initialBpm > 1.0 ? initialBpm : 240.0;
                bpm = startingBpm;
                bpmTimes = times ?? Array.Empty<double>();
                bpmValues = values ?? Array.Empty<double>();
                int count = lengthSeconds > 0.0 ? (int)Math.Floor(lengthSeconds) : 1;
                if (count < 1) count = 1;
                if (count > MaxBuckets) count = MaxBuckets;
                buckets = new double[count];
            }

            /// <summary>
            /// Applies every BPM change at or before <paramref name="ms"/> — the original sorts the
            /// events so a change at T lands before the notes at T.
            /// </summary>
            void ApplyBpm(double ms)
            {
                if (bpmTimes.Length == 0) return;
                if (ms < bpmCursorMs)
                {
                    bpm = startingBpm;      // row out of order: replay the map from the top
                    bpmIndex = 0;
                }
                while (bpmIndex < bpmTimes.Length && bpmTimes[bpmIndex] <= ms)
                {
                    bpm = bpmValues[bpmIndex];
                    bpmIndex++;
                }
                if (ms > bpmCursorMs) bpmCursorMs = ms;
            }

            public void Feed(ReadOnlySpan<char> raw)
            {
                int comment = raw.IndexOf("//".AsSpan());
                if (comment >= 0) raw = raw.Slice(0, comment);
                ReadOnlySpan<char> line = raw.Trim();
                if (line.Length == 0) return;

                char first = line[0];
                if (first == '}')
                {
                    inGroup = false;
                    groupNoInput = false;
                    groupDensityBpm = double.NaN;
                    return;
                }
                if ((first | 0x20) == 't')
                {
                    if (line.StartsWith("timinggroup".AsSpan(), StringComparison.OrdinalIgnoreCase))
                    {
                        ReadGroupHeader(line);
                        return;
                    }
                }
                else if ((first | 0x20) == 'd')
                {
                    if (line.StartsWith("density".AsSpan(), StringComparison.OrdinalIgnoreCase))
                    {
                        ReadDensityPoint(line);
                        return;
                    }
                }
                ReadRow(line);
            }

            public double LastNoteMs => lastNoteMs;

            public ChartStatsResult Finish(double length, double modWeight, string chartId)
            {
                double peak = 0.0;
                double sum = 0.0;
                for (int i = 0; i < buckets.Length; i++)
                {
                    if (buckets[i] > peak) peak = buckets[i];
                    sum += buckets[i];
                }
                // The original divides by the bucket array length, which is the song length in seconds.
                double divisor = buckets.Length > 0 ? buckets.Length : 1.0;
                if (length > MaxBuckets) divisor = length;
                double density = sum / divisor;

                // plaudite / n7 store their audio at half speed, so the original halves the length and
                // doubles the average before scoring them.
                if (IsHalvedChart(chartId))
                {
                    length /= 2.0;
                    density *= 2.0;
                }

                var result = new ChartStatsResult
                {
                    NoteCount = noteCount,
                    NormalNotes = normalNotes,
                    HoldNotes = holdNotes,
                    HoldPieces = holdPieces,
                    Bumpers = bumpers,
                    MultiNotes = multiNotes,
                    PeakDensity = peak,
                    AverageDensity = density,
                    JackStat = jackStat,
                    ChainStat = chainStat,
                    LengthSeconds = length,
                    LastNoteMs = lastNoteMs,
                    GimmickWeight = double.IsFinite(modWeight) && modWeight > 0.0 ? modWeight : 0.0,
                };
                result.Values = Evaluate(result, length, density);
                return result;
            }

            // -------------------------------------------------------------- row kinds

            void ReadGroupHeader(ReadOnlySpan<char> line)
            {
                inGroup = true;
                groupDensityBpm = double.NaN;
                groupNoInput =
                    line.IndexOf("noinput".AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0 ||
                    line.IndexOf("noinoput".AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0 ||
                    line.IndexOf("fake".AsSpan(), StringComparison.OrdinalIgnoreCase) >= 0;

                int at = line.IndexOf("density=".AsSpan(), StringComparison.OrdinalIgnoreCase);
                if (at < 0) return;
                ReadOnlySpan<char> rest = line.Slice(at + 8);
                int stop = 0;
                while (stop < rest.Length && rest[stop] != ',' && rest[stop] != ')' && rest[stop] != '{')
                    stop++;
                if (TryParseDouble(rest.Slice(0, stop), out double value) && value > 1.0 && double.IsFinite(value))
                    groupDensityBpm = value;
            }

            void ReadDensityPoint(ReadOnlySpan<char> line)
            {
                int open = line.IndexOf('(');
                if (open < 0) return;
                ReadOnlySpan<char> rest = line.Slice(open + 1);
                int comma = rest.IndexOf(',');
                if (comma < 0) return;
                ReadOnlySpan<char> tail = rest.Slice(comma + 1);
                int close = tail.IndexOf(')');
                if (close >= 0) tail = tail.Slice(0, close);
                if (!TryParseDouble(tail, out double value) || !(value > 1.0) || !double.IsFinite(value)) return;
                // Points arrive in file order and DensityAt() wants the newest point at or before the
                // hold, so keeping the latest declaration is the same rule for a time-ordered chart.
                groupDensityBpm = value;
            }

            void ReadRow(ReadOnlySpan<char> line)
            {
                ReadOnlySpan<char> field0 = NextField(line, 0, out int after0);
                if (after0 < 0) return;                        // fewer than two fields
                ReadOnlySpan<char> field1 = NextField(line, after0, out int after1);
                if (after1 < 0) return;                        // fewer than three fields
                ReadOnlySpan<char> field2 = NextField(line, after1, out int after2);
                ReadOnlySpan<char> field3 = after2 < 0
                    ? ReadOnlySpan<char>.Empty
                    : NextField(line, after2, out _);

                if (!TryParseDouble(field0, out double ms)) return;
                if (!TryParseInt(field1, out int type)) return;
                if (!TryParseInt(field2, out int lane)) return;
                if (!double.IsFinite(ms)) return;

                if (type == 3) return;      // the BPM map from the first pass already covers this
                // Fake notes are drawn but never judged; the player's note count excludes them, so the
                // dimensions that describe the chart describe the judged set too.
                if (inGroup && groupNoInput) return;

                ApplyBpm(ms);
                switch (type)
                {
                    case 0:
                    case 6:
                        AddNote(lane, ms);
                        break;
                    case 1:
                    case 7:
                    case 8:
                    case 9:      // Custom Songs Mod wide bumper: counted as a bumper row
                    case 10:
                    case 11:
                    case 12:
                    case 13:     // wide bumper mine variants count the same way
                    case 14:
                        AddBumper(lane, ms);
                        break;
                    case 2:
                        if (TryParseDouble(field3, out double end)) AddHold(lane, ms, end);
                        break;
                }
            }

            // -------------------------------------------------------------- counters

            void AddNote(int lane, double ms)
            {
                noteCount++;
                normalNotes++;
                bool multi = MarkSeen(ms);
                if (multi) multiNotes++;
                AddDensity(ms, multi ? 0.8 : 1.0);   // AddNote: 1 - 0.2 * isMulti
                Link(lane, ms);
            }

            void AddBumper(int lane, double ms)
            {
                noteCount++;
                bumpers++;
                bool multi = MarkSeen(ms);
                if (multi) multiNotes++;
                AddDensity(ms, 0.75);
                Link(lane + 4, ms);                  // bumpers live in lanes 4..7 for jack/chain
            }

            void AddHold(int lane, double ms, double end)
            {
                noteCount += 2;
                holdNotes++;
                bool multi = MarkSeen(ms);
                if (multi) multiNotes++;
                AddDensity(ms, 0.85);

                double densityBpm = double.IsNaN(groupDensityBpm) ? bpm : groupDensityBpm;
                if (!(densityBpm > 1.0) || !double.IsFinite(densityBpm)) densityBpm = bpm;
                double msPerNote = 60000.0 / densityBpm;

                int parts = 0;
                if (double.IsFinite(end) && end > ms && msPerNote > 1e-6)
                {
                    double raw = Math.Max(0.0, end - ms - 150.0) / msPerNote;
                    if (double.IsFinite(raw) && raw > 0.0)
                        parts = raw >= MaxHoldParts ? MaxHoldParts : (int)Math.Floor(raw);
                }
                noteCount += parts;
                holdPieces += parts;
                Link(lane, ms);
            }

            bool MarkSeen(double ms)
            {
                if (ms < 0.0 || ms > 1e12) return false;
                long index = (long)Math.Floor(ms / 1000.0);
                if (index != seenBucket)
                {
                    seen.Clear();
                    seenBucket = index;
                }
                long key = BitConverter.DoubleToInt64Bits(ms);
                if (seen.Add(key)) return false;
                return true;
            }

            void AddDensity(double ms, double weight)
            {
                if (ms < 0.0 || !double.IsFinite(weight)) return;   // the original exits on a negative bucket
                double exact = Math.Floor(ms / 1000.0);
                // Past the end of the audio the original writes nothing: every index is bounds checked.
                if (exact >= buckets.Length) return;
                int index = (int)exact;
                int last = Math.Min(index + 3, buckets.Length - 1);
                for (int i = index; i <= last; i++) buckets[i] += weight;
            }

            void Link(int lane, double ms)
            {
                if (previousLane >= 0)
                {
                    double gap = ms - previousMs;
                    if (previousLane == lane && lane < 4)
                    {
                        double add = 1000.0 - gap;
                        if (add > 0.0) jackStat += add;
                    }
                    if (previousLane < 4)
                    {
                        int wanted = previousLane <= 1 ? 4 : 6;
                        if (lane == wanted)
                        {
                            double add = 1000.0 - gap;
                            if (add > 0.0) chainStat += add;
                        }
                    }
                }
                previousLane = lane >= 0 && lane <= 6 ? lane : -1;
                previousMs = ms;
                if (ms > lastNoteMs) lastNoteMs = ms;
            }
        }

        // ------------------------------------------------------------------ formulas

        static ChartStatValues Evaluate(ChartStatsResult data, double length, double averageDensity)
        {
            var values = new ChartStatValues();
            double noteGap = length / 20.0;
            double multi = data.MultiNotes;

            double notesNoPiece = data.NoteCount - data.HoldPieces;
            double basePower = (((notesNoPiece + averageDensity + (multi * 0.75)) / (length / 3.0)) * 4.0) / 1.25;

            double chip = Pow(Math.Max(((((data.NormalNotes / 1.5) - (multi / 2.5)) / noteGap) + basePower) - 20.0, 0.0));
            double stream = Pow(Math.Max(0.0, ((averageDensity * 5.0) + (basePower / 2.0))
                                             - (Math.Min(Math.Max(multi, 0.0), 300.0) / 10.0) - 40.0));
            double t1 = ((data.Bumpers / 2.0) + (data.HoldNotes / 2.0)) / noteGap;
            double t2 = (((data.JackStat / 2300.0) + (data.ChainStat / 2300.0))
                         - Math.Max(0.0, (length - 180.0) / 2.5)) / 1.5;
            double tech = Pow(Math.Max(0.0, (t1 + basePower + t2) - 20.0));
            double burst = (data.PeakDensity * 4.0) - 30.0;
            double chord = Pow(Math.Max(0.0, (multi / 1.5 / noteGap) + basePower));

            if (!(chip > 0.0))
            {
                chip = 0.0;
                stream = 0.0;
                tech = 0.0;
                burst = 0.0;
                chord = 0.0;
            }

            double weight = data.GimmickWeight;
            double gimmick = 0.0;
            if (weight > 0.0 && double.IsFinite(weight))
            {
                gimmick = Math.Pow(weight, 0.77);
                if (!double.IsFinite(gimmick)) gimmick = 0.0;
            }

            values.Chip = Finite(chip);
            values.Tech = Finite(tech);
            values.Stream = Finite(stream);
            values.Chord = Finite(chord);
            values.Burst = Finite(burst);
            values.Gimmick = Finite(gimmick);
            return values;
        }

        static double Pow(double value) => Math.Pow(value, 1.025);

        static double Finite(double value) => double.IsFinite(value) ? value : 0.0;

        static bool IsHalvedChart(string chartId)
        {
            if (string.IsNullOrEmpty(chartId)) return false;
            return chartId.Equals("plaudite", StringComparison.OrdinalIgnoreCase)
                   || chartId.Equals("n7", StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------------ parsing helpers

        static ReadOnlySpan<char> NextField(ReadOnlySpan<char> line, int from, out int next)
        {
            if (from >= line.Length)
            {
                next = -1;
                return ReadOnlySpan<char>.Empty;
            }
            int comma = line.Slice(from).IndexOf(',');
            if (comma < 0)
            {
                next = -1;
                return line.Slice(from);
            }
            next = from + comma + 1;
            return line.Slice(from, comma);
        }

        static bool TryParseDouble(ReadOnlySpan<char> text, out double value)
        {
            // Charts write plain decimals; a hand parser keeps a multi-million row scan allocation free
            // and roughly three times faster than the framework's span overload.
            value = 0.0;
            int i = 0;
            int end = text.Length;
            while (i < end && (text[i] == ' ' || text[i] == '\t')) i++;
            while (end > i && (text[end - 1] == ' ' || text[end - 1] == '\t')) end--;
            if (i >= end) return false;

            bool negative = false;
            char first = text[i];
            if (first == '-' || first == '+')
            {
                negative = first == '-';
                i++;
            }

            double result = 0.0;
            bool digits = false;
            while (i < end && (uint)(text[i] - '0') <= 9u)
            {
                result = result * 10.0 + (text[i] - '0');
                i++;
                digits = true;
            }
            if (i < end && text[i] == '.')
            {
                i++;
                double scale = 0.1;
                while (i < end && (uint)(text[i] - '0') <= 9u)
                {
                    result += (text[i] - '0') * scale;
                    scale *= 0.1;
                    i++;
                    digits = true;
                }
            }
            if (!digits) return false;

            if (i < end)
            {
                if (text[i] == 'e' || text[i] == 'E')
                    return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
                return false;
            }
            value = negative ? -result : result;
            return true;
        }

        static bool TryParseInt(ReadOnlySpan<char> text, out int value)
        {
            value = 0;
            int i = 0;
            int end = text.Length;
            while (i < end && (text[i] == ' ' || text[i] == '\t')) i++;
            while (end > i && (text[end - 1] == ' ' || text[end - 1] == '\t')) end--;
            if (i >= end) return false;

            bool negative = false;
            char first = text[i];
            if (first == '-' || first == '+')
            {
                negative = first == '-';
                i++;
            }

            long accumulator = 0;
            bool digits = false;
            while (i < end && (uint)(text[i] - '0') <= 9u)
            {
                accumulator = accumulator * 10 + (text[i] - '0');
                if (accumulator > int.MaxValue) return false;
                i++;
                digits = true;
            }
            if (!digits) return false;
            if (i < end && text[i] == '.')
            {
                // Some exporters write the lane as a real ("2.00"); int(parts[2]) keeps the integer part.
                i++;
                while (i < end && (uint)(text[i] - '0') <= 9u) i++;
            }
            if (i != end) return false;
            value = negative ? (int)-accumulator : (int)accumulator;
            return true;
        }
    }
}
