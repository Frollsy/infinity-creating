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
    /// Exports C# .vsp/img* snapshots for tools/vsp_image_motion_oracle.py. The Python side
    /// independently follows o_csm_sprite_drawer_Draw_0.gml and never imports gameplay code.
    /// </summary>
    public static class ImageMotionOracle
    {
        [MenuItem("Infinity/Creating/Export VSP image oracle samples")]
        public static void Export()
        {
            string output = CommandLineValue("-vspImageOracleOutput");
            if (string.IsNullOrEmpty(output))
                output = Path.Combine(Directory.GetCurrentDirectory(), "TestArtifacts", "vsp_image_samples.tsv");
            Directory.CreateDirectory(Path.GetDirectoryName(output));

            int files = 0, images = 0, events = 0, samples = 0;
            using (var writer = new StreamWriter(output, false, new UTF8Encoding(false)))
            {
                writer.WriteLine("chart\ttime\timage\tlayer_priority\tx\ty\trotation\twidth\theight\talpha\tframe\tred\tgreen\tblue");
                foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
                {
                    double displayBpm = ParseBpm(song.BpmDisplay);
                    foreach (string difficulty in song.Difficulties)
                    {
                        string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                        var catalog = VspCatalog.LoadForChart(vscPath);
                        if (catalog.Images.Count == 0) continue;
                        string vsmPath = Path.ChangeExtension(vscPath, ".vsm");
                        if (!File.Exists(vsmPath)) continue;

                        var chart = VscParser.ParseFile(vscPath);
                        var vsm = VsmTimeline.Load(vsmPath, chart,
                            displayBpm > 1 ? displayBpm * 2 : 240, 1);
                        var targets = vsm.Events.FindAll(e =>
                            e.Proxy == -1 && VspCatalog.TryImageMod(e.Name, out _, out _));
                        if (targets.Count == 0) continue;
                        files++;
                        images += catalog.Images.Count;
                        events += targets.Count;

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
                            var note = Play.NoteMotionSampler.Sample(vsm, time, 1);
                            var rows = Play.ImageMotionSampler.Sample(vsm, catalog, note, time);
                            for (int i = 0; i < rows.Count; i++)
                            {
                                var row = rows[i];
                                writer.Write(key.Replace('\t', ' '));
                                writer.Write('\t');
                                writer.Write(time.ToString("R", CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Image.Id);
                                writer.Write('\t');
                                writer.Write(row.LayerPriority.ToString(CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.X.ToString("R", CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Y.ToString("R", CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Rotation.ToString("R", CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Width.ToString("R", CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Height.ToString("R", CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Alpha.ToString("R", CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.FrameIndex.ToString(CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Red.ToString(CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Green.ToString(CultureInfo.InvariantCulture));
                                writer.Write('\t');
                                writer.Write(row.Blue.ToString(CultureInfo.InvariantCulture));
                                writer.WriteLine();
                                samples++;
                            }
                        }
                    }
                }
            }
            Debug.Log($"[Infinity/Creating] VSP image oracle samples files={files} images={images} "
                      + $"source-events={events} samples={samples} -> {output}");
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
