using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace InfinityCreating
{
    /// <summary>One line of a .vsc chart, after parsing.</summary>
    public struct VscEvent
    {
        public double Ms;      // note time (ms)
        /// <summary>
        /// Raw .vsc type: 0 chip, 1 bumper, 2 hold, 3 BPM, 6/7 mine, 8 bumper timing, and the
        /// Custom Songs Mod wide bumpers 9/10 (normal) and 11/12 (strict).
        /// </summary>
        public int Type;
        public int Lane;       // 0..3 for keys, 0..2 for bumpers (lane field as written)
        public double End;     // type 2: hold end time (ms); else 0
        public double Bpm;     // type 3: new BPM; else 0
        public int GroupId;    // 0 = the main timeline, otherwise a timinggroup block
        public int Note2Band; // 1..8 for n2v1 chips, zero for standard chart events
        public float Note2Gain;
        public int SourceLine; // 1-based line in the source text
    }

    /// <summary>One hold-density tempo point inside a timinggroup.</summary>
    public struct VscDensityPoint
    {
        public double Ms;
        public double Bpm;
    }

    /// <summary>
    /// One timinggroup block. It carries its own scroll multiplier and hold-density tempo; the
    /// song BPM map and judgement stay global, so a group can change how it looks without moving
    /// the rest of the chart.
    /// </summary>
    public sealed class VscGroup
    {
        public int Id;
        public int Line;
        public double Speed = 1.0;
        public bool NoInput;
        public double DensityBpm = double.NaN;   // NaN = inherit the chart BPM
        public readonly List<VscDensityPoint> Density = new List<VscDensityPoint>();

        public bool HasDensity => Density.Count > 0 || !double.IsNaN(DensityBpm);

        /// <summary>
        /// Hold-density tempo at a hold's start: the newest point at or before it, otherwise the
        /// group default, otherwise the chart's running BPM. Points must be sorted by Ms.
        /// </summary>
        public double DensityAt(double ms, double globalBpm)
        {
            for (int i = Density.Count - 1; i >= 0; i--)
                if (Density[i].Ms <= ms) return Density[i].Bpm;
            return double.IsNaN(DensityBpm) ? globalBpm : DensityBpm;
        }
    }

    public sealed class VscChart
    {
        public string Path;
        public readonly List<VscEvent> Events = new List<VscEvent>();
        public readonly List<VscGroup> Groups = new List<VscGroup>();
        public readonly List<string> Warnings = new List<string>();
        public bool HasBom;
        public bool HasCrlf;

        public int CountOf(params int[] types)
        {
            int n = 0;
            var set = new HashSet<int>(types);
            for (int i = 0; i < Events.Count; i++)
                if (set.Contains(Events[i].Type)) n++;
            return n;
        }

        /// <summary>Group by explicit id; null when a hand-built chart has no group table.</summary>
        public VscGroup GroupOrNull(int id)
        {
            for (int i = 0; i < Groups.Count; i++)
                if (Groups[i].Id == id) return Groups[i];
            return null;
        }
    }

    /// <summary>
    /// Reader for Vivid Stasis custom charts (.vsc). Mirrors the game's
    /// load_text_chart(): split on ',', skip lines with fewer than 3 fields,
    /// time = float(parts[0]), type = int(parts[1]), lane = int(parts[2]),
    /// 4th field = hold end (type 2) / "b:150|t:..|v:..|s:.." (type 3) / raw string.
    ///
    /// <para>On top of that it understands aff-style timinggroup blocks:
    /// <c>timinggroup(speed=1.4, density=180){ ... }</c>. Blocks cannot nest, type 3 rows stay
    /// outside them, and <c>//</c> comments are allowed on any line.</para>
    /// </summary>
    public static class VscParser
    {
        public static VscChart ParseFile(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            var chart = Parse(text);
            chart.Path = path;
            return chart;
        }

        public static VscChart Parse(string text)
        {
            var chart = new VscChart();
            chart.Groups.Add(new VscGroup { Id = 0 });
            if (text.Length > 0 && text[0] == '\uFEFF')
            {
                chart.HasBom = true;
                text = text.Substring(1);
            }
            chart.HasCrlf = text.Contains("\r\n");

            VscGroup current = chart.Groups[0];
            bool inGroup = false;
            int groupLine = 0;

            string[] lines = text.Split('\n');
            for (int ln = 0; ln < lines.Length; ln++)
            {
                string line = lines[ln].TrimEnd('\r');
                int comment = line.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment);
                string trimmed = line.Trim();
                if (trimmed.Length == 0) continue;

                if (TryTimingGroupHeader(trimmed, chart, ln + 1, ref current, ref inGroup,
                        ref groupLine))
                    continue;

                if (trimmed == "}" || trimmed == "};")
                {
                    if (!inGroup)
                        chart.Warnings.Add("line " + (ln + 1) + ": '}' without a timinggroup");
                    else
                    {
                        inGroup = false;
                        current = chart.Groups[0];
                    }
                    continue;
                }

                if (TryDensityPoint(trimmed, chart, ln + 1, current, inGroup))
                    continue;

                string[] parts = line.Split(',');
                if (parts.Length < 3)
                {
                    chart.Warnings.Add("line " + (ln + 1) + ": fewer than 3 fields");
                    continue;
                }

                if (!TryParseDouble(parts[0], out double ms) ||
                    !TryParseInt(parts[1], out int type) ||
                    !TryParseInt(parts[2], out int lane))
                {
                    chart.Warnings.Add("line " + (ln + 1) + ": non-numeric");
                    continue;
                }

                if (type == 3 && inGroup)
                {
                    // A group's density has its own syntax; a type 3 here would silently move the
                    // song BPM map and every gimmick that reads beats.
                    chart.Warnings.Add("line " + (ln + 1)
                        + ": BPM changes must stay outside a timinggroup; use density(ms,bpm)");
                    continue;
                }

                string extraRaw = parts.Length > 3 ? parts[3].Trim() : string.Empty;
                var ev = new VscEvent
                {
                    Ms = ms, Type = type, Lane = lane, GroupId = inGroup ? current.Id : 0,
                    SourceLine = ln + 1,
                };

                if (type == 0 && extraRaw.StartsWith("n2v1:", StringComparison.Ordinal))
                {
                    string[] fields = extraRaw.Split(':');
                    if (fields.Length == 3 && int.TryParse(fields[1], out int band)
                        && band >= 0 && band < 8 && TryParseDouble(fields[2], out double gain)
                        && Math.Abs(gain) <= 8 && ms >= 0 && ms < 86400000)
                    {
                        ev.Note2Band = band + 1;
                        ev.Note2Gain = (float)gain;
                    }
                    else chart.Warnings.Add("line " + (ln + 1) + ": invalid n2v1 chip");
                }
                else if (type == 2)
                {
                    if (extraRaw.Length > 0)
                    {
                        if (TryParseDouble(extraRaw, out double end)) ev.End = end;
                        else chart.Warnings.Add("line " + (ln + 1) + ": hold end not numeric");
                    }
                }
                else if (type == 3)
                {
                    ev.Bpm = ParseBpm(extraRaw);
                }
                // other types: 4th field is a raw string; the game does not use it for judgement.

                chart.Events.Add(ev);
            }

            if (inGroup)
                chart.Warnings.Add("line " + groupLine + ": timinggroup block is not closed");

            for (int i = 0; i < chart.Groups.Count; i++)
            {
                // Stable sort: points with the same ms keep their declaration order, so the last
                // one declared wins at DensityAt (same as the chart author reading top to bottom).
                var group = chart.Groups[i];
                var sorted = group.Density.OrderBy(p => p.Ms).ToList();
                group.Density.Clear();
                group.Density.AddRange(sorted);
            }
            return chart;
        }

        static bool TryTimingGroupHeader(string trimmed, VscChart chart, int line,
            ref VscGroup current, ref bool inGroup, ref int groupLine)
        {
            if (!trimmed.StartsWith("timinggroup", StringComparison.OrdinalIgnoreCase))
                return false;
            int after = "timinggroup".Length;
            if (trimmed.Length > after)
            {
                char next = trimmed[after];
                if (next != '(' && next != '{' && !char.IsWhiteSpace(next)) return false;
            }

            if (inGroup)
            {
                chart.Warnings.Add("line " + line + ": nested timinggroup is not supported");
                return true;
            }
            if (!trimmed.EndsWith("{"))
            {
                chart.Warnings.Add("line " + line + ": timinggroup header must end with '{'");
                return true;
            }

            var group = new VscGroup { Id = 0, Line = line };
            int open = trimmed.IndexOf('(');
            int close = trimmed.LastIndexOf(')');
            string attributes = open >= 0 && close > open
                ? trimmed.Substring(open + 1, close - open - 1)
                : string.Empty;
            ParseGroupAttributes(attributes, group, chart, line);
            if (group.Id == 0) group.Id = NextFreeGroupId(chart);
            chart.Groups.Add(group);
            current = group;
            inGroup = true;
            groupLine = line;
            return true;
        }

        static int NextFreeGroupId(VscChart chart)
        {
            for (int id = GroupModSuffix.MinId; id <= GroupModSuffix.MaxId; id++)
            {
                bool used = false;
                for (int i = 0; i < chart.Groups.Count; i++)
                    if (chart.Groups[i].Id == id) { used = true; break; }
                if (!used) return id;
            }
            return chart.Groups.Count;   // more than 99 blocks: non-group-scoped playback still works
        }

        static void ParseGroupAttributes(string attributes, VscGroup group, VscChart chart, int line)
        {
            string[] items = attributes.Split(',');
            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i].Trim();
                if (item.Length == 0) continue;
                int equals = item.IndexOf('=');
                if (equals < 0)
                {
                    // "noinoput" is the community joke spelling; treat it as noinput.
                    if (item.Equals("noinput", StringComparison.OrdinalIgnoreCase)
                        || item.Equals("noinoput", StringComparison.OrdinalIgnoreCase)
                        || item.Equals("fake", StringComparison.OrdinalIgnoreCase))
                        group.NoInput = true;
                    else
                        chart.Warnings.Add("line " + line + ": unknown timinggroup attribute '"
                            + item + "'");
                    continue;
                }

                string key = item.Substring(0, equals).Trim();
                string value = item.Substring(equals + 1).Trim();
                if (key.Equals("id", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryParseDouble(value, out double idValue)
                        || idValue != Math.Truncate(idValue)
                        || idValue < GroupModSuffix.MinId || idValue > GroupModSuffix.MaxId)
                    {
                        chart.Warnings.Add("line " + line
                            + ": timinggroup id must be an integer "
                            + GroupModSuffix.MinId + ".." + GroupModSuffix.MaxId);
                        continue;
                    }
                    int id = (int)idValue;
                    bool used = false;
                    for (int g = 0; g < chart.Groups.Count; g++)
                        if (chart.Groups[g].Id == id) { used = true; break; }
                    if (used)
                        chart.Warnings.Add("line " + line
                            + ": timinggroup id " + id + " is already used");
                    else
                        group.Id = id;
                }
                else if (key.Equals("speed", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryParseDouble(value, out double speed) || !double.IsFinite(speed)
                        || speed == 0.0 || Math.Abs(speed) > 8.0)
                        chart.Warnings.Add("line " + line
                            + ": timinggroup speed must be nonzero and within +/-8");
                    else group.Speed = speed;
                }
                else if (key.Equals("density", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryParseDouble(value, out double bpm) || !(bpm > 1.0))
                        chart.Warnings.Add("line " + line
                            + ": timinggroup density must be a BPM greater than 1");
                    else group.DensityBpm = bpm;
                }
                else
                {
                    chart.Warnings.Add("line " + line + ": unknown timinggroup attribute '"
                        + key + "'");
                }
            }
        }

        static bool TryDensityPoint(string trimmed, VscChart chart, int line, VscGroup group,
            bool inGroup)
        {
            if (!trimmed.StartsWith("density", StringComparison.OrdinalIgnoreCase)) return false;
            int open = trimmed.IndexOf('(');
            int close = trimmed.LastIndexOf(')');
            if (open < 0 || close <= open)
            {
                chart.Warnings.Add("line " + line + ": density expects (ms,bpm)");
                return true;
            }
            if (!inGroup)
            {
                chart.Warnings.Add("line " + line
                    + ": density points are only allowed inside a timinggroup");
                return true;
            }

            string[] parts = trimmed.Substring(open + 1, close - open - 1).Split(',');
            if (parts.Length < 2 || !TryParseDouble(parts[0], out double ms)
                || !TryParseDouble(parts[1], out double bpm) || !double.IsFinite(ms) || !(bpm > 1.0))
            {
                chart.Warnings.Add("line " + line + ": density expects (ms,bpm) with bpm > 1");
                return true;
            }
            group.Density.Add(new VscDensityPoint { Ms = ms, Bpm = bpm });
            return true;
        }

        static double ParseBpm(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return 0;
            // payload looks like: b:150|t:0|v:undefined|s:undefined  (aliases: t=0 b=1 v=2 s=3)
            string[] chunks = payload.Split('|');
            for (int i = 0; i < chunks.Length; i++)
            {
                string[] kv = chunks[i].Split(':');
                if (kv.Length < 2) continue;
                if (kv[0] == "b" && TryParseDouble(kv[1], out double bpm)) return bpm;
            }
            return 0;
        }

        static bool TryParseInt(string s, out int value)
        {
            value = 0;
            if (!TryParseDouble(s, out double d)) return false;
            value = (int)d;
            return true;
        }

        static bool TryParseDouble(string s, out double value)
        {
            return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
