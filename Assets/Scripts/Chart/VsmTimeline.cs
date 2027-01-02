using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace InfinityCreating
{
    /// <summary>One parsed .vsm mod row. Beat and duration remain in beats until the BPM map is built.</summary>
    public sealed class VsmEvent
    {
        public double Beat;
        public double DurationBeats;
        public string Ease;
        public double From;
        public double To;
        public string Name;
        public int Proxy;
        public int Order;
        public int SourceLine;

        public double StartMs;
        public double DurationMs;
        internal double ResolvedFrom;
        internal double ResolvedTo;
    }

    public sealed class VsmPerFrameEvent
    {
        public readonly double StartBeat;
        public readonly double EndBeat;
        public readonly string Name;

        public VsmPerFrameEvent(double startBeat, double endBeat, string name)
        {
            StartBeat = startBeat;
            EndBeat = endBeat;
            Name = name ?? string.Empty;
        }
    }

    /// <summary>
    /// Minimal, deterministic reader for Custom Gimmicks .vsm files. It expands beat ranges and
    /// converts beat time through the chart's BPM list, which is required for jacket/particle
    /// controls to remain compatible across BPM changes.
    /// </summary>
    public sealed class VsmTimeline
    {
        public const double OriginalFrom = 573613.0;

        sealed class BpmPoint
        {
            public double TimeMs;
            public double Beat;
            public double Bpm;
        }

        readonly List<BpmPoint> bpm = new List<BpmPoint>();
        readonly Dictionary<string, List<VsmEvent>> tracks =
            new Dictionary<string, List<VsmEvent>>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<int, Dictionary<string, List<VsmEvent>>> proxyTracks =
            new Dictionary<int, Dictionary<string, List<VsmEvent>>>();
        double scrollSpeedDefault = 1.2;

        public const string ScreenInvertMod = "fx_invert";
        public readonly List<VsmEvent> Events = new List<VsmEvent>();
        public readonly List<VsmPerFrameEvent> PerFrameEvents =
            new List<VsmPerFrameEvent>();
        public readonly List<string> Warnings = new List<string>();
        /// <summary>
        /// Valid syntax that this renderer intentionally does not apply yet. Kept separate from
        /// parse warnings so callers can report missing effects without treating the file as broken.
        /// </summary>
        public readonly List<string> CompatibilityWarnings = new List<string>();
        public string ObjectName { get; private set; } = string.Empty;
        public int ProxyCount { get; private set; }
        public bool HasProxyEvents { get; private set; }
        public string Path { get; private set; }

        public static VsmTimeline Empty(VscChart chart, double initialBpm, double noteSpeed = 1.0)
        {
            var timeline = new VsmTimeline();
            timeline.scrollSpeedDefault = noteSpeed / 5.0 + 1.0;
            timeline.Build(chart, initialBpm);
            return timeline;
        }

        public static VsmTimeline Load(string path, VscChart chart, double initialBpm, double noteSpeed = 1.0)
        {
            if (!File.Exists(path)) return Empty(chart, initialBpm, noteSpeed);
            return FromSource(path, File.ReadAllText(path), chart, initialBpm, noteSpeed);
        }

        public static VsmTimeline FromSource(string path, string source, VscChart chart, double initialBpm, double noteSpeed,
            Func<string,int,bool> includeTrack = null)
        {
            var timeline = Parse(source, chart, initialBpm, noteSpeed, includeTrack);
            timeline.Path = path;
            string vsvPath = System.IO.Path.ChangeExtension(path, ".vsv");
            if (File.Exists(vsvPath))
            {
                timeline.CompatibilityWarnings.Add(
                    "VSV is present but not implemented in this milestone; using the original game's identity mapping when no speed list is loaded.");
            }
            return timeline;
        }

        public static VsmTimeline Parse(string text, VscChart chart, double initialBpm, double noteSpeed = 1.0,
            Func<string,int,bool> includeTrack = null)
        {
            var timeline = new VsmTimeline();
            timeline.scrollSpeedDefault = noteSpeed / 5.0 + 1.0;
            bool inPerFrame = false;
            int order = 0;
            string[] lines = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal) ||
                    line.StartsWith("#", StringComparison.Ordinal) ||
                    line.StartsWith(";", StringComparison.Ordinal))
                    continue;

                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment).Trim();
                if (line.Length == 0) continue;

                if (line.Equals("mpf", StringComparison.OrdinalIgnoreCase))
                {
                    inPerFrame = true;
                    continue;
                }
                if (line.Equals("mods", StringComparison.OrdinalIgnoreCase))
                {
                    inPerFrame = false;
                    continue;
                }
                if (line[0] == '!')
                {
                    int colon = line.IndexOf(':');
                    if (colon < 0) continue;
                    string key = line.Substring(1, colon - 1).Trim();
                    string value = line.Substring(colon + 1).Trim();
                    if (key.Equals("obj", StringComparison.OrdinalIgnoreCase))
                        timeline.ObjectName = value;
                    else if (key.Equals("proxies", StringComparison.OrdinalIgnoreCase))
                    {
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int proxies))
                            timeline.ProxyCount = proxies;
                    }
                    continue;
                }
                if (inPerFrame)
                {
                    string[] perFrame = line.Split(',');
                    if (perFrame.Length < 3 ||
                        !TryNumber(perFrame[0], out double startBeat) ||
                        !TryNumber(perFrame[1], out double endBeat) ||
                        string.IsNullOrWhiteSpace(perFrame[2]))
                    {
                        timeline.Warnings.Add("VSM line " + (i + 1)
                            + ": invalid mpf entry");
                    }
                    else
                    {
                        timeline.PerFrameEvents.Add(new VsmPerFrameEvent(
                            startBeat, endBeat, perFrame[2].Trim()));
                    }
                    continue;
                }

                string[] parts = line.Split(',');
                if (parts.Length < 7)
                {
                    timeline.Warnings.Add("VSM line " + (i + 1) + ": expected 7 fields");
                    continue;
                }

                string mod = parts[5].Trim();
                if (mod.StartsWith("!", StringComparison.Ordinal)) continue;

                if (!TryNumber(parts[1], out double duration) ||
                    !TryEndpoint(parts[3], out double from) ||
                    !TryEndpoint(parts[4], out double to) ||
                    !TryInt(parts[6], out int proxy))
                {
                    timeline.Warnings.Add("VSM line " + (i + 1) + ": non-numeric field");
                    continue;
                }

                if (mod.Length == 0)
                {
                    timeline.Warnings.Add("VSM line " + (i + 1) + ": empty mod name");
                    continue;
                }

                if (GroupModSuffix.TrySplit(mod, out string groupBase, out int groupId))
                {
                    if (!GroupModSuffix.IsSupportedBase(groupBase))
                        timeline.Warnings.Add("VSM line " + (i + 1) + ": '" + mod
                            + "' is not a group-scoped mod");
                    else if (chart == null || chart.GroupOrNull(groupId) == null)
                        timeline.Warnings.Add("VSM line " + (i + 1) + ": mod '" + mod
                            + "' references missing timinggroup " + groupId);
                }

                if (!TryBeatRange(parts[0], out double start, out double end, out double step, out int count))
                {
                    timeline.Warnings.Add("VSM line " + (i + 1) + ": invalid beat range");
                    continue;
                }

                // Keep source-order seeds stable when ICE mutes a track, including expanded loops.
                if (includeTrack != null && !includeTrack(mod,proxy)) { order += count; continue; }
                string normalizedEase = ModEasing.Normalize(parts[2]);
                if (normalizedEase == null)
                {
                    timeline.Warnings.Add("VSM line " + (i + 1) + ": unknown easing '" + parts[2].Trim()
                        + "', using linear");
                    normalizedEase = "linear";
                }

                for (int n = 0; n < count; n++)
                {
                    timeline.Events.Add(new VsmEvent
                    {
                        Beat = start + n * step,
                        DurationBeats = duration,
                        Ease = normalizedEase,
                        From = from,
                        To = to,
                        Name = mod,
                        Proxy = proxy,
                        Order = order++,
                        SourceLine = i + 1,
                    });
                }
            }

            timeline.Build(chart, initialBpm);
            return timeline;
        }

        /// <summary>
        /// Samples a global mod at render time. The latest started write wins, matching the single
        /// GameMaker instance variable. Returns <paramref name="fallback"/> when no write exists.
        /// </summary>
        public double ValueAt(string name, double timeMs, double fallback)
        {
            if (string.IsNullOrEmpty(name) || !tracks.TryGetValue(name, out var list) || list.Count == 0)
                return fallback;
            int low = 0, high = list.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (list[mid].StartMs <= timeMs) low = mid + 1;
                else high = mid;
            }
            return low == 0 ? fallback : Evaluate(list[low - 1], timeMs);
        }

        /// <summary>The latest source event for one global mod, used by callback-state readers.</summary>
        public VsmEvent LatestEventAt(string name, double timeMs)
        {
            if (string.IsNullOrEmpty(name) || !tracks.TryGetValue(name, out var list) ||
                list.Count == 0 || !double.IsFinite(timeMs))
                return null;
            int index = LatestStartedIndex(list, timeMs);
            return index < 0 ? null : list[index];
        }

        /// <summary>Evaluates one proxy instance field. Proxy 0 is drawn last and is therefore in front.</summary>
        public double ProxyValueAt(string name, double timeMs, double fallback, int proxy)
        {
            if (!proxyTracks.TryGetValue(proxy, out var byName) ||
                !byName.TryGetValue(name, out var list) || list.Count == 0)
                return fallback;
            int low = 0, high = list.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (list[mid].StartMs <= timeMs) low = mid + 1;
                else high = mid;
            }
            return low == 0 ? fallback : Evaluate(list[low - 1], timeMs);
        }

        /// <summary>
        /// True while the latest global event for this name still has an unfinished duration.
        /// Some Custom Gimmicks objects consume their variable every Draw, so a settled endpoint
        /// must not be mistaken for another active write.
        /// </summary>
        public bool HasActiveEventAt(string name, double timeMs)
        {
            if (string.IsNullOrEmpty(name) || !tracks.TryGetValue(name, out var list) ||
                list.Count == 0 || !double.IsFinite(timeMs))
                return false;
            int index = LatestStartedIndex(list, timeMs);
            if (index < 0) return false;
            VsmEvent e = list[index];
            return e.DurationMs > 0 && timeMs < e.StartMs + e.DurationMs;
        }

        /// <summary>Catches zero-duration writes and starts crossed between rendered frames.</summary>
        public bool HasEventStartBetween(string name, double afterMs, double throughMs)
        {
            if (string.IsNullOrEmpty(name) || !tracks.TryGetValue(name, out var list) ||
                list.Count == 0 || !double.IsFinite(throughMs) ||
                throughMs <= afterMs)
                return false;
            int low = 0, high = list.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (list[mid].StartMs <= afterMs) low = mid + 1;
                else high = mid;
            }
            return low < list.Count && list[low].StartMs <= throughMs;
        }

        /// <summary>
        /// Proxy-scoped twin of <see cref="HasActiveEventAt"/>: true while the latest event for
        /// this proxy field is still interpolating.
        /// </summary>
        public bool HasActiveProxyEventAt(string name, double timeMs, int proxy)
        {
            List<VsmEvent> list = FindProxyTrack(name, proxy);
            if (list == null || !double.IsFinite(timeMs)) return false;
            int index = LatestStartedIndex(list, timeMs);
            if (index < 0) return false;
            VsmEvent e = list[index];
            return e.DurationMs > 0 && timeMs < e.StartMs + e.DurationMs;
        }

        /// <summary>
        /// Proxy-scoped twin of <see cref="HasEventStartBetween"/>: true when an event for this
        /// proxy field started inside the frame, including zero-duration set-style writes.
        /// </summary>
        public bool HasProxyEventStartBetween(string name, double afterMs, double throughMs,
            int proxy)
        {
            List<VsmEvent> list = FindProxyTrack(name, proxy);
            if (list == null || !double.IsFinite(throughMs) || throughMs <= afterMs)
                return false;
            int low = 0, high = list.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (list[mid].StartMs <= afterMs) low = mid + 1;
                else high = mid;
            }
            return low < list.Count && list[low].StartMs <= throughMs;
        }

        /// <summary>True when the chart declares at least one event for this global mod.</summary>
        public bool HasTrack(string name)
            => !string.IsNullOrEmpty(name) && tracks.TryGetValue(name, out var list) &&
               list.Count > 0;

        /// <summary>True when the chart declares at least one event for this proxy field.</summary>
        public bool HasProxyTrack(string name, int proxy) => FindProxyTrack(name, proxy) != null;

        List<VsmEvent> FindProxyTrack(string name, int proxy)
            => !string.IsNullOrEmpty(name) && proxyTracks.TryGetValue(proxy, out var byName) &&
               byName.TryGetValue(name, out var list) && list.Count > 0
                ? list
                : null;

        public double TimeAtBeat(double beat)
        {
            if (bpm.Count == 0) return beat * 500.0;
            int low = 0, high = bpm.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (bpm[mid].Beat <= beat) low = mid + 1;
                else high = mid;
            }
            var point = bpm[Math.Max(0, low - 1)];
            return point.TimeMs + (beat - point.Beat) * 60000.0 / point.Bpm;
        }

        /// <summary>Exact inverse of <see cref="TimeAtBeat"/> within the current BPM segments.</summary>
        public double BeatAtTime(double timeMs)
        {
            if (bpm.Count == 0) return timeMs / 500.0;
            int low = 0, high = bpm.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (bpm[mid].TimeMs <= timeMs) low = mid + 1;
                else high = mid;
            }
            var point = bpm[Math.Max(0, low - 1)];
            return point.Beat + (timeMs - point.TimeMs) * point.Bpm / 60000.0;
        }

        /// <summary>BPM at a chart-time position; callers must not derive this from the editor BPM label.</summary>
        public double BpmAtTime(double timeMs) => BpmAtBeat(BeatAtTime(timeMs));

        void Build(VscChart chart, double initialBpm)
        {
            BuildBpm(chart, initialBpm);
            Events.Sort((a, b) =>
            {
                double ta = TimeAtBeat(a.Beat), tb = TimeAtBeat(b.Beat);
                int byTime = ta.CompareTo(tb);
                return byTime != 0 ? byTime : a.Order.CompareTo(b.Order);
            });

            var freezeValues = new List<VsmEvent>();
            var invertValues = new List<VsmEvent>();
            for (int i = 0; i < Events.Count; i++)
            {
                var e = Events[i];
                e.StartMs = TimeAtBeat(e.Beat);
                double bpmAtStart = BpmAtBeat(e.Beat);
                e.DurationMs = e.DurationBeats * 60000.0 / bpmAtStart;
                if (e.Proxy >= 0)
                {
                    HasProxyEvents = true;
                    if (e.Proxy + 1 > ProxyCount) ProxyCount = e.Proxy + 1;
                    if (!proxyTracks.TryGetValue(e.Proxy, out var byName))
                    {
                        byName = new Dictionary<string, List<VsmEvent>>(StringComparer.OrdinalIgnoreCase);
                        proxyTracks.Add(e.Proxy, byName);
                    }
                    if (!byName.TryGetValue(e.Name, out var proxyList))
                    {
                        proxyList = new List<VsmEvent>();
                        byName.Add(e.Name, proxyList);
                    }
                    proxyList.Add(e);
                    continue;
                }
                if (e.Proxy != -1) continue;
                if (e.Name.Equals("freeze", StringComparison.OrdinalIgnoreCase))
                {
                    // freeze is registered as a start/end callback, not a normal tween. Both callbacks
                    // store the event start time; From/To are only switches.
                    freezeValues.Add(InstantWrite(e, e.StartMs, e.From == 0 ? 0 : e.StartMs, e.Order * 2));
                    freezeValues.Add(InstantWrite(e, e.StartMs + e.DurationMs, e.To == 0 ? 0 : e.StartMs, e.Order * 2 + 1));
                    continue;
                }
                if (e.Name.Equals(ScreenInvertMod, StringComparison.OrdinalIgnoreCase))
                {
                    // A binary switch writes only its valid endpoints and never interpolates.
                    if (e.DurationMs > 0 && e.From is 0 or 1)
                        invertValues.Add(InstantWrite(e, e.StartMs, e.From, e.Order * 2));
                    if (e.To is 0 or 1)
                        invertValues.Add(InstantWrite(e, e.StartMs + e.DurationMs, e.To, e.Order * 2 + 1));
                    continue;
                }
                if (!tracks.TryGetValue(e.Name, out var list))
                {
                    list = new List<VsmEvent>();
                    tracks.Add(e.Name, list);
                }
                if ((e.Name.Equals("uimode", StringComparison.OrdinalIgnoreCase) ||
                     e.Name.Equals("bgparticles200", StringComparison.OrdinalIgnoreCase)) &&
                    string.Equals(ObjectName, "obj_custom_gimmick", StringComparison.OrdinalIgnoreCase))
                {
                    // Keep authored events intact, but expose the discrete callback to MPF reads.
                    double mode = e.To == OriginalFrom ? e.From : e.To;
                    if (mode != OriginalFrom) list.Add(InstantWrite(e, e.StartMs, mode >= .5 ? 1 : 0, e.Order));
                }
                else list.Add(e);
            }
            if (freezeValues.Count > 0)
                tracks["freeze"] = freezeValues;
            if (invertValues.Count > 0)
                tracks[ScreenInvertMod] = invertValues;

            foreach (var pair in tracks)
            {
                var list = pair.Value;
                list.Sort((a, b) =>
                {
                    int byTime = a.StartMs.CompareTo(b.StartMs);
                    return byTime != 0 ? byTime : a.Order.CompareTo(b.Order);
                });
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    double current = EvaluateList(list, i, e.StartMs, DefaultValue(e.Name));
                    e.ResolvedFrom = e.From == OriginalFrom ? current : e.From;
                    e.ResolvedTo = e.To == OriginalFrom ? current : e.To;
                    if (IsInstantGreenOverlay(e)) e.ResolvedTo = e.ResolvedFrom;
                }
            }
            foreach (var proxy in proxyTracks.Values)
            {
                foreach (var pair in proxy)
                {
                    var list = pair.Value;
                    list.Sort((a, b) =>
                    {
                        int byTime = a.StartMs.CompareTo(b.StartMs);
                        return byTime != 0 ? byTime : a.Order.CompareTo(b.Order);
                    });
                    for (int i = 0; i < list.Count; i++)
                    {
                        var e = list[i];
                        double current = EvaluateList(list, i, e.StartMs, DefaultProxyValue(e.Name));
                        e.ResolvedFrom = e.From == OriginalFrom ? current : e.From;
                        e.ResolvedTo = e.To == OriginalFrom ? current : e.To;
                    }
                }
            }

            AddDeferredModWarnings();
        }

        void BuildBpm(VscChart chart, double initialBpm)
        {
            double initial = initialBpm > 1 ? initialBpm : 240.0;
            bpm.Add(new BpmPoint { TimeMs = 0, Beat = 0, Bpm = initial });
            var changes = new List<VscEvent>();
            foreach (var e in chart.Events)
                if (e.Type == 3 && e.Bpm > 1) changes.Add(e);
            changes.Sort((a, b) => a.Ms.CompareTo(b.Ms));

            foreach (var change in changes)
            {
                if (change.Ms <= 0)
                {
                    bpm[0].Bpm = change.Bpm;
                    continue;
                }
                var previous = bpm[bpm.Count - 1];
                if (change.Ms == previous.TimeMs)
                {
                    previous.Bpm = change.Bpm;
                    continue;
                }
                double beat = previous.Beat + (change.Ms - previous.TimeMs) * previous.Bpm / 60000.0;
                bpm.Add(new BpmPoint { TimeMs = change.Ms, Beat = beat, Bpm = change.Bpm });
            }
        }

        public double BpmAtBeat(double beat)
        {
            if (bpm.Count == 0) return 120.0;
            int low = 0, high = bpm.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (bpm[mid].Beat <= beat) low = mid + 1;
                else high = mid;
            }
            return bpm[Math.Max(0, low - 1)].Bpm;
        }

        static int LatestStartedIndex(List<VsmEvent> list, double timeMs)
        {
            int low = 0, high = list.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (list[mid].StartMs <= timeMs) low = mid + 1;
                else high = mid;
            }
            return low - 1;
        }

        static double EvaluateList(List<VsmEvent> list, int exclusiveEnd, double timeMs, double fallback)
        {
            for (int i = exclusiveEnd - 1; i >= 0; i--)
                if (timeMs >= list[i].StartMs)
                    return Evaluate(list[i], timeMs);
            return fallback;
        }

        static double Evaluate(VsmEvent e, double timeMs)
        {
            if (e.DurationMs <= 0 || IsInstantGreenOverlay(e) ||
                e.Name.Equals("active_startrans", StringComparison.OrdinalIgnoreCase) ||
                e.Name.Equals("active_starchgcol", StringComparison.OrdinalIgnoreCase))
                return e.ResolvedTo;
            double progress = Math.Clamp((timeMs - e.StartMs) / e.DurationMs, 0, 1);
            return e.ResolvedFrom + (e.ResolvedTo - e.ResolvedFrom) * ModEasing.Eval(e.Ease, progress);
        }

        static bool IsInstantGreenOverlay(VsmEvent e)
            => e.To == OriginalFrom
                && e.Name.Equals("chorus_greenleft_overlay", StringComparison.OrdinalIgnoreCase);

        public double TrackDefault(string name, int proxy) =>
            proxy >= 0 ? DefaultProxyValue(name) :
            Play.ModDefaults.TryGet(name,out double value) ? value : DefaultValue(name);

        double DefaultValue(string name)
        {
            if (TextCatalog.TryDefaultModValue(name, out double textDefault))
                return textDefault;
            // Image tracks use their own original defaults. In particular, "_" at the first
            // image event must resolve to 160/90/1/sentinel rather than the generic zero.
            if (VspCatalog.TryImageMod(name, out string imageKind, out _))
                return VspCatalog.Default(imageKind);
            if (name.StartsWith("fx_crt", StringComparison.OrdinalIgnoreCase) &&
                Play.ModDefaults.TryGet(name, out double crt)) return crt;
            if (name.Equals("scrollspeed", StringComparison.OrdinalIgnoreCase)) return scrollSpeedDefault;
            if (name.Equals("velocity", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.Equals("notealp", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("notealpind", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.Equals("bgalph", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("holdoverlayalpha", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.Equals("uialpha", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.Equals("set_slash_col", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("lr_slash_color", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("lr_slash_col", StringComparison.OrdinalIgnoreCase))
                return 16777215;
            if (name.Equals("fx_colorise_col_rgb", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("ditortedBG_col_rgb", StringComparison.OrdinalIgnoreCase))
                return Play.GimmickColorise.DefaultRgb;
            if (name.Equals("fx_colorise_col_alpha", StringComparison.OrdinalIgnoreCase))
                return Play.GimmickColorise.DefaultAlpha;
            if (name.Equals("fx_hue_saturation", StringComparison.OrdinalIgnoreCase))
                return Play.GimmickHue.DefaultSaturation;
            if (name.Equals("slash_anycol_close_time", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("lr_slash_close_time", StringComparison.OrdinalIgnoreCase))
                return 1.0;
            if (name.Equals("df_sideline_alpha", StringComparison.OrdinalIgnoreCase))
                return 1.0;
            if (name.Equals("df_grid_col", StringComparison.OrdinalIgnoreCase))
                return 16777215;
            if (name.Equals("df_sideline", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("df_whitebg", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("df_grid_alpha", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("df_grid_top", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("df_grid_bottom", StringComparison.OrdinalIgnoreCase))
                return 0.0;
            if (name.Equals("active_startrans", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("active_starchgcol", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("starspawner_timer", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("starspd_low", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("starspd_high", StringComparison.OrdinalIgnoreCase))
                return 0.0;
            if (name.Equals("starspd_multiplier", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("startrans_alpha", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("starchgcol_alpha", StringComparison.OrdinalIgnoreCase))
                return 1.0;
            if (name.Equals("starchgcol_up_rgb", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("starchgcol_down_rgb", StringComparison.OrdinalIgnoreCase))
                return 16777215;
            if (name.Equals("proxyblackbg", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.StartsWith("scrollind", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.Equals("boost_time", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("boost_timeind", StringComparison.OrdinalIgnoreCase)) return 300.0;
            if (name.Equals("drawuntil", StringComparison.OrdinalIgnoreCase)) return double.MaxValue;
            if (name.Equals("particle_alpha", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.Equals("pburstspeed", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.Equals("particlexpower", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("particleypower", StringComparison.OrdinalIgnoreCase)) return 0.5;
            if (name.Equals("plaudite_jacket", StringComparison.OrdinalIgnoreCase)) return 11.0;
            if (name.Equals("sinp", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("cosp", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("tanp", StringComparison.OrdinalIgnoreCase)) return 1.0;
            if (name.StartsWith("twr", StringComparison.OrdinalIgnoreCase) &&
                name.Length == 4 && name[3] >= '1' && name[3] <= '4') return 0.4;
            return 0.0;
        }

        static double DefaultProxyValue(string name)
            => Play.VsmProxyDefaults.Value(name);

        static VsmEvent InstantWrite(VsmEvent source, double timeMs, double value, int order)
        {
            return new VsmEvent
            {
                Beat = source.Beat,
                DurationBeats = 0,
                Ease = "linear",
                From = value,
                To = value,
                Name = source.Name,
                Proxy = -1,
                Order = order,
                SourceLine = source.SourceLine,
                StartMs = timeMs,
                DurationMs = 0,
                ResolvedFrom = value,
                ResolvedTo = value,
            };
        }

        void AddDeferredModWarnings()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Events)
            {
                if (e.Proxy != -1 || !seen.Add(e.Name)) continue;
                if (IsDeferredNoteMod(e.Name))
                {
                    CompatibilityWarnings.Add(
                        e.Name + " is parsed but note-motion rendering is intentionally deferred in this milestone.");
                }
            }
        }

        public static bool IsDeferredNoteMod(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Equals("reset_scrollspeed", StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        static bool TryNumber(string text, out double value)
        {
            string token = (text ?? string.Empty).Trim();
            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase) &&
                ulong.TryParse(token.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture,
                    out ulong hex))
            {
                value = hex;
                return true;
            }
            return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                   && double.IsFinite(value);
        }

        static bool TryInt(string text, out int value)
        {
            value = 0;
            if (!TryNumber(text, out double number)) return false;
            value = (int)Math.Round(number);
            return true;
        }

        internal static bool TryEndpoint(string text, out double value)
        {
            if ((text ?? string.Empty).Trim() == "_")
            {
                value = OriginalFrom;
                return true;
            }
            return TryNumber(text, out value);
        }

        internal static bool TryBeatRange(string text, out double start, out double end, out double step, out int count)
        {
            start = end = step = 0;
            count = 0;
            string range = (text ?? string.Empty).Trim().Replace("(", string.Empty).Replace(")", string.Empty);
            string[] p = range.Split(':');
            if (p.Length > 3 || !TryNumber(p[0], out start)) return false;
            end = start;
            step = 1;
            if (p.Length > 1 && p[1].Trim().Length > 0 && !TryNumber(p[1], out end)) return false;
            if (p.Length > 2 && p[2].Trim().Length > 0 && !TryNumber(p[2], out step)) return false;
            if (step <= 0 || end + 0.0000001 < start) return false;
            double rawCount = Math.Floor((end - start) / step + 0.0000001) + 1;
            if (rawCount <= 0 || rawCount > 100000) return false;
            count = (int)rawCount;
            return true;
        }
    }

    /// <summary>The easing names/numerics used by Custom Gimmicks 1.14.2.</summary>
    static class ModEasing
    {
        public static IReadOnlyList<string> Names => KnownNames;
        static readonly string[] KnownNames =
            "linear inSine outSine inOutSine inQuad outQuad inOutQuad inCubic outCubic inOutCubic inQuart outQuart inOutQuart inQuint outQuint inOutQuint inExpo outExpo inOutExpo inCirc outCirc inOutCirc inBack outBack inOutBack inElastic outElastic inOutElastic inBounce outBounce inOutBounce"
                .Split(' ');

        public static string Normalize(string name)
        {
            string normalized = (name ?? string.Empty).Trim();
            if (normalized.StartsWith("Ease", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(4);
            foreach (string known in KnownNames)
                if (known.Equals(normalized, StringComparison.OrdinalIgnoreCase))
                    return known;
            return null;
        }

        /// <summary>
        /// True for the easing names <see cref="Eval"/> actually understands. Scripts have to report
        /// an unknown easing as NameError instead of silently falling back to linear, so the list
        /// below has to stay in sync with the switch in Eval.
        /// </summary>
        public static bool Known(string ease)
        {
            switch (ease)
            {
                case "linear":
                case "inSine": case "outSine": case "inOutSine":
                case "inQuad": case "outQuad": case "inOutQuad":
                case "inCubic": case "outCubic": case "inOutCubic":
                case "inQuart": case "outQuart": case "inOutQuart":
                case "inQuint": case "outQuint": case "inOutQuint":
                case "inExpo": case "outExpo": case "inOutExpo":
                case "inCirc": case "outCirc": case "inOutCirc":
                case "inBack": case "outBack": case "inOutBack":
                case "inElastic": case "outElastic": case "inOutElastic":
                case "inBounce": case "outBounce": case "inOutBounce":
                    return true;
                default:
                    return false;
            }
        }

        public static double Eval(string ease, double t)
        {
            t = Math.Clamp(t, 0, 1);
            if (t <= 0 || t >= 1) return t;
            const double back = 1.70158;
            switch (ease)
            {
                case "inSine": return 1 - Math.Cos(t * Math.PI / 2);
                case "outSine": return Math.Sin(t * Math.PI / 2);
                case "inOutSine": return (1 - Math.Cos(Math.PI * t)) / 2;
                case "inQuad": return t * t;
                case "outQuad": return 1 - Math.Pow(1 - t, 2);
                case "inOutQuad": return InOut(t, 2);
                case "inCubic": return t * t * t;
                case "outCubic": return 1 - Math.Pow(1 - t, 3);
                case "inOutCubic": return InOut(t, 3);
                case "inQuart": return Math.Pow(t, 4);
                case "outQuart": return 1 - Math.Pow(1 - t, 4);
                case "inOutQuart": return InOut(t, 4);
                case "inQuint": return Math.Pow(t, 5);
                case "outQuint": return 1 - Math.Pow(1 - t, 5);
                case "inOutQuint": return InOut(t, 5);
                case "inExpo": return Math.Pow(2, 10 * (t - 1));
                case "outExpo": return 1 - Math.Pow(2, -10 * t);
                case "inOutExpo": return t < .5 ? Math.Pow(2, 20 * t - 10) / 2 : (2 - Math.Pow(2, -20 * t + 10)) / 2;
                case "inCirc": return 1 - Math.Sqrt(1 - t * t);
                case "outCirc": return Math.Sqrt(1 - Math.Pow(t - 1, 2));
                case "inOutCirc": return t < .5 ? (1 - Math.Sqrt(1 - 4 * t * t)) / 2 : (Math.Sqrt(1 - Math.Pow(-2 * t + 2, 2)) + 1) / 2;
                case "inBack": return (back + 1) * t * t * t - back * t * t;
                case "outBack": return 1 + (back + 1) * Math.Pow(t - 1, 3) + back * Math.Pow(t - 1, 2);
                case "inOutBack": return t < .5 ? Math.Pow(2 * t, 2) * ((back * 1.525 + 1) * 2 * t - back * 1.525) / 2 : (Math.Pow(2 * t - 2, 2) * ((back * 1.525 + 1) * (t * 2 - 2) + back * 1.525) + 2) / 2;
                case "inElastic": return -Math.Pow(2, 10 * t - 10) * Math.Sin((t * 10 - 10.75) * 2 * Math.PI / 3);
                case "outElastic": return Math.Pow(2, -10 * t) * Math.Sin((t * 10 - .75) * 2 * Math.PI / 3) + 1;
                case "inOutElastic": return t < .5 ? -(Math.Pow(2, 20 * t - 10) * Math.Sin((20 * t - 11.125) * 2 * Math.PI / 4.5)) / 2 : Math.Pow(2, -20 * t + 10) * Math.Sin((20 * t - 11.125) * 2 * Math.PI / 4.5) / 2 + 1;
                case "outBounce": return Bounce(t);
                case "inBounce": return 1 - Bounce(1 - t);
                case "inOutBounce": return t < .5 ? (1 - Bounce(1 - 2 * t)) / 2 : (1 + Bounce(2 * t - 1)) / 2;
                default: return t;
            }
        }

        static double InOut(double t, int power)
        {
            return t < .5 ? Math.Pow(2 * t, power) / 2 : 1 - Math.Pow(2 - 2 * t, power) / 2;
        }

        static double Bounce(double t)
        {
            if (t < 1 / 2.75) return 7.5625 * t * t;
            if (t < 2 / 2.75)
            {
                t -= 1.5 / 2.75;
                return 7.5625 * t * t + .75;
            }
            if (t < 2.5 / 2.75)
            {
                t -= 2.25 / 2.75;
                return 7.5625 * t * t + .9375;
            }
            t -= 2.625 / 2.75;
            return 7.5625 * t * t + .984375;
        }
    }
}
