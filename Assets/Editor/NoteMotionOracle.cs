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
    /// Exports deterministic NoteMotion snapshots for tools/vsm_note_motion_oracle.py.
    /// The Python reference is intentionally independent of these classes and follows the GML
    /// formulas directly; this file must therefore expose values rather than compare them itself.
    /// </summary>
    public static class NoteMotionOracle
    {
        [MenuItem("Infinity/Creating/Export note motion oracle samples")]
        public static void Export()
        {
            string output = CommandLineValue("-noteMotionOracleOutput");
            if (string.IsNullOrEmpty(output))
                output = Path.Combine(Directory.GetCurrentDirectory(), "TestArtifacts", "note_motion_samples.tsv");
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            int files = 0, sourceEvents = 0, samples = 0;
            using (var writer = new StreamWriter(output, false, new UTF8Encoding(false)))
            {
                writer.WriteLine("chart\ttime\tbeat\tbpm\tscroll\tvelocity\tdriven\twave\tyoffset\tboost_time\tboost_distance\tcustom\t"
                    + "xoffset\tbeat_motion\trotation\tnote_alpha\tfreeze\tscroll_time\tdraw_until\t"
                    + string.Join("\t", Enumerable.Range(0, 7).Select(i => "scroll" + i))
                    + "\t" + string.Join("\t", Enumerable.Range(0, 7).Select(i => "yoffset" + i))
                    + "\t" + string.Join("\t", Enumerable.Range(0, 7).Select(i => "boost_time" + i))
                    + "\t" + string.Join("\t", Enumerable.Range(0, 7).Select(i => "boost_distance" + i))
                    + "\t" + string.Join("\t", Enumerable.Range(0, 7).Select(i => "xoffset_lane" + i))
                    + "\t" + string.Join("\t", Enumerable.Range(0, 7).Select(i => "alpha_lane" + i))
                    + "\tjudge_y\t" + string.Join("\t", Enumerable.Range(0, 7).Select(i => "y500_" + i)));

                foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
                {
                    double displayBpm = ParseBpm(song.BpmDisplay);
                    foreach (string difficulty in song.Difficulties)
                    {
                        string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                        string vsmPath = Path.ChangeExtension(vscPath, ".vsm");
                        if (!File.Exists(vsmPath)) continue;

                        var chart = VscParser.ParseFile(vscPath);
                        var vsm = VsmTimeline.Load(vsmPath, chart, displayBpm > 1 ? displayBpm * 2 : 240);
                        var targets = vsm.Events.FindAll(e => e.Proxy == -1 && IsTarget(e.Name));
                        if (targets.Count == 0) continue;
                        files++;
                        sourceEvents += targets.Count;

                        var times = new List<double>();
                        foreach (var e in chart.Events)
                            if (e.Type == 3) times.Add(e.Ms);
                        foreach (var e in targets)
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
                        times.Sort();

                        string key = song.FolderRel + "/" + difficulty;
                        double previous = double.NegativeInfinity;
                        foreach (double time in times)
                        {
                            if (time == previous) continue;
                            previous = time;
                            var s = Play.NoteMotionSampler.Sample(vsm, time, 1);
                            writer.Write(key.Replace('\t', ' '));
                            writer.Write('\t');
                            writer.Write(time.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.Beat.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.Bpm.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.ScrollSpeed.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.Velocity.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.Driven.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.Wave.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.YOffset.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.BoostTime.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.BoostDistance.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.CustomBoost ? "1" : "0");
                            writer.Write('\t');
                            writer.Write(s.XOffset.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.BeatMotion.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.NoteRotation.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.NoteAlpha.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.FreezeTimeMs.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.ScrollTimeMs.ToString("R", CultureInfo.InvariantCulture));
                            writer.Write('\t');
                            writer.Write(s.DrawUntilMs.ToString("R", CultureInfo.InvariantCulture));
                            for (int i = 0; i < 7; i++)
                            {
                                writer.Write('\t');
                                writer.Write(s.LaneScroll(i).ToString("R", CultureInfo.InvariantCulture));
                            }
                            for (int i = 0; i < 7; i++)
                            {
                                writer.Write('\t');
                                writer.Write(s.LaneYOffset(i).ToString("R", CultureInfo.InvariantCulture));
                            }
                            for (int i = 0; i < 7; i++)
                            {
                                writer.Write('\t');
                                writer.Write(s.LaneBoostTime(i).ToString("R", CultureInfo.InvariantCulture));
                            }
                            for (int i = 0; i < 7; i++)
                            {
                                writer.Write('\t');
                                writer.Write(s.LaneBoostDistance(i).ToString("R", CultureInfo.InvariantCulture));
                            }
                            for (int i = 0; i < 7; i++)
                            {
                                writer.Write('\t');
                                writer.Write(s.LaneXOffset(i).ToString("R", CultureInfo.InvariantCulture));
                            }
                            for (int i = 0; i < 7; i++)
                            {
                                writer.Write('\t');
                                writer.Write(s.Alpha(i).ToString("R", CultureInfo.InvariantCulture));
                            }
                            writer.Write('\t');
                            writer.Write(s.JudgementLineY.ToString("R", CultureInfo.InvariantCulture));
                            for (int i = 0; i < 7; i++)
                            {
                                writer.Write('\t');
                                writer.Write(s.Y(500.0, i).ToString("R", CultureInfo.InvariantCulture));
                            }
                            writer.WriteLine();
                            samples++;
                        }
                    }
                }
            }

            Debug.Log($"[Infinity/Creating] note motion oracle samples files={files} source-events={sourceEvents} "
                      + $"samples={samples} -> {output}");
        }

        static bool IsTarget(string name)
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

        static string CommandLineValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i].Equals(key, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }

        static double ParseBpm(string value)
        {
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double bpm)
                ? bpm
                : 120.0;
        }
    }
}
