using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using InfinityCreating.Audio;

namespace InfinityCreating
{
    /// <summary>Everything needed to score one chart on the song-select panel.</summary>
    public readonly struct ChartStatsQuery
    {
        public readonly string VscPath;
        public readonly string VmvPath;
        public readonly string AudioPath;
        public readonly string StatsCachePath;
        public readonly string VsmPath;
        public readonly string FallbackChartId;
        public readonly double InitialBpm;

        public ChartStatsQuery(string vscPath, string vmvPath, string audioPath, string fallbackChartId,
            double initialBpm, string statsCachePath = null, string vsmPath = null)
        {
            VscPath = vscPath;
            VmvPath = vmvPath;
            AudioPath = audioPath;
            FallbackChartId = fallbackChartId;
            InitialBpm = initialBpm;
            StatsCachePath = statsCachePath;
            VsmPath = vsmPath;
        }
    }

    /// <summary>
    /// Off-thread cache for <see cref="ChartStats"/>, keyed by the chart path.
    ///
    /// <para>Song select can be pointed at a chart with millions of notes, so the scan must never run
    /// on the GUI thread and must never run twice for the same song: a request is queued only when
    /// the selection changes, only the newest queued request survives (arrowing through the list does
    /// not build a backlog), and <c>F5</c> clears the cache so re-exported charts are picked up.</para>
    /// </summary>
    public static class ChartStatsService
    {
        const int MaxCached = 256;

        static readonly object Gate = new object();
        static readonly Dictionary<string, ChartStatsResult> Cache =
            new Dictionary<string, ChartStatsResult>(StringComparer.Ordinal);
        static readonly HashSet<string> Pending = new HashSet<string>(StringComparer.Ordinal);

        static string queuedId;
        static ChartStatsQuery queuedQuery;
        static bool workerRunning;

        /// <summary>Stable cache key for a query (paths plus the initial BPM the scan starts from).</summary>
        public static string Identify(ChartStatsQuery query)
        {
            return (query.VscPath ?? string.Empty)
                   + "|" + (query.VmvPath ?? string.Empty)
                   + "|" + (query.AudioPath ?? string.Empty)
                   + "|" + query.InitialBpm.ToString("0.###", CultureInfo.InvariantCulture);
        }

        public static bool TryGet(string id, out ChartStatsResult result)
        {
            lock (Gate) return Cache.TryGetValue(id ?? string.Empty, out result);
        }

        public static bool IsPending(string id)
        {
            lock (Gate) return Pending.Contains(id ?? string.Empty);
        }

        /// <summary>Queues the scan. Safe to call every frame with the same id; repeats are free.</summary>
        public static void Request(string id, ChartStatsQuery query)
        {
            if (string.IsNullOrEmpty(id)) return;
            lock (Gate)
            {
                if (Cache.ContainsKey(id) || Pending.Contains(id)) return;
                Pending.Add(id);
                queuedId = id;
                queuedQuery = query;
                if (workerRunning) return;
                workerRunning = true;
            }
            Task.Run((Action)Worker);
        }

        /// <summary>Drops everything, e.g. after "refresh library" reloaded the chart files.</summary>
        public static void ClearCache()
        {
            lock (Gate) Cache.Clear();
        }

        /// <summary>Synchronous scan, used by tests and by the retry path.</summary>
        public static ChartStatsResult Compute(ChartStatsQuery query)
        {
            double audio = OggDuration.ReadSeconds(query.AudioPath);
            double weight = ChartStats.ReadModWeight(query.VmvPath);
            string chartId = ChartStats.ChartIdOf(query.VscPath, query.FallbackChartId);

            // The game's own numbers win when its cache is still valid: custom charts are sorted by an
            // unstable sort before SongData runs, which permutes chord ties and shifts jack/chain/density.
            var cached = ChartStats.TryReadEngineCounters(query.StatsCachePath, query.VscPath,
                query.VsmPath, audio, weight, chartId);
            if (cached != null) return cached;

            return ChartStats.FromFile(query.VscPath, audio, weight, query.InitialBpm, chartId);
        }

        static void Worker()
        {
            while (true)
            {
                string id;
                ChartStatsQuery query;
                lock (Gate)
                {
                    if (queuedId == null)
                    {
                        workerRunning = false;
                        return;
                    }
                    id = queuedId;
                    query = queuedQuery;
                    queuedId = null;
                }

                ChartStatsResult result;
                try
                {
                    result = Compute(query);
                }
                catch (Exception)
                {
                    // A broken sidecar must never take the menu down with it.
                    result = ChartStatsResult.Empty;
                }

                lock (Gate)
                {
                    Pending.Remove(id);
                    if (Cache.Count >= MaxCached) Cache.Clear();
                    Cache[id] = result ?? ChartStatsResult.Empty;
                }
            }
        }
    }
}
