using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace InfinityCreating
{
    /// <summary>One line of a .vsc chart, after parsing.</summary>
    public struct VscEvent
    {
        public double Ms;      // note time (ms)
        public int Type;       // raw .vsc type: 0,1,2,3,6,7,8 (9..12 are CGM extensions)
        public int Lane;       // 0..3 for keys, 0..2 for bumpers (lane field as written)
        public double End;     // type 2: hold end time (ms); else 0
        public double Bpm;     // type 3: new BPM; else 0
    }

    public sealed class VscChart
    {
        public string Path;
        public readonly List<VscEvent> Events = new List<VscEvent>();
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
    }

    /// <summary>
    /// Reader for Vivid Stasis custom charts (.vsc). Mirrors the game's
    /// load_text_chart(): split on ',', skip lines with fewer than 3 fields,
    /// time = float(parts[0]), type = int(parts[1]), lane = int(parts[2]),
    /// 4th field = hold end (type 2) / "b:150|t:..|v:..|s:.." (type 3) / raw string.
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
            if (text.Length > 0 && text[0] == '\uFEFF')
            {
                chart.HasBom = true;
                text = text.Substring(1);
            }
            chart.HasCrlf = text.Contains("\r\n");

            string[] lines = text.Split('\n');
            for (int ln = 0; ln < lines.Length; ln++)
            {
                string line = lines[ln].TrimEnd('\r');
                if (string.IsNullOrWhiteSpace(line)) continue;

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

                var ev = new VscEvent { Ms = ms, Type = type, Lane = lane };
                string extraRaw = parts.Length > 3 ? parts[3].Trim() : string.Empty;

                if (type == 2)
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
            return chart;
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
