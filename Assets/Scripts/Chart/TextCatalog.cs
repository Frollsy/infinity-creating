using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace InfinityCreating
{
    public enum TextHorizontalAlignment
    {
        Left = 0,
        Center = 1,
        Right = 2,
    }

    public enum TextVerticalAlignment
    {
        Top = 0,
        Middle = 1,
        Bottom = 2,
    }

    public sealed class TextCue
    {
        public double Beat;
        public string Content;
        public int Order;
        public int SourceLine;
    }

    public sealed class TextTrack
    {
        public string Id;
        public string ModSuffix;
        public bool Legacy;
        public string SourcePath;
        public int SourceOrder;
        public readonly List<TextCue> Cues = new List<TextCue>();

        public TextCue CueAtBeat(double beat)
        {
            if (Cues.Count == 0) return null;
            int low = 0;
            int high = Cues.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (Cues[mid].Beat <= beat) low = mid + 1;
                else high = mid;
            }

            // The original displayer initializes its cursor to the first entry, so text is
            // visible before the first beat instead of waiting for the first cue.
            return Cues[Math.Max(0, low - 1)];
        }
    }

    public struct TextRenderSnapshot
    {
        public string Id;
        public string Content;
        public double X;
        public double Y;
        public double RotationDeg;
        public double Alpha;
        public double Scale;
        public double LineSeparation;
        public double MaxRowChars;
        public uint ColorRgb;
        public TextHorizontalAlignment HorizontalAlignment;
        public TextVerticalAlignment VerticalAlignment;
        public bool Legacy;
        public int SourceOrder;
    }

    /// <summary>
    /// Loads the two Custom Gimmicks text formats:
    ///   &lt;difficulty&gt;_text.txt        (legacy, global textX/textY mods)
    ///   &lt;difficulty&gt;_text_&lt;id&gt;.txt  (extended, per-id textX_&lt;id&gt; mods)
    /// The legacy file wins when it exists, matching o_custom_gimmick.InitText.
    /// </summary>
    public sealed class TextCatalog
    {
        public const double DefaultLegacyX = 160.0;
        public const double DefaultLegacyY = 90.0;
        public const double DefaultMaxRowChars = 20.0;
        public const double GlyphCellWidth = 10.0;

        public readonly List<TextTrack> Tracks = new List<TextTrack>();
        public readonly List<string> Warnings = new List<string>();
        public int LoadedFiles { get; internal set; }
        public bool Legacy { get; internal set; }
        public string DirectoryPath { get; internal set; }

        public static TextCatalog Empty()
        {
            return new TextCatalog();
        }

        public static TextCatalog Load(string chartPath, string difficulty)
        {
            var catalog = new TextCatalog();
            if (string.IsNullOrEmpty(chartPath) || string.IsNullOrEmpty(difficulty))
                return catalog;

            string directory = Path.GetDirectoryName(chartPath);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                return catalog;
            catalog.DirectoryPath = directory;

            string legacyName = difficulty + "_text.txt";
            string legacyPath = FindFileCaseInsensitive(directory, legacyName);
            if (!string.IsNullOrEmpty(legacyPath))
            {
                catalog.Legacy = true;
                catalog.LoadLegacy(legacyPath);
                return catalog;
            }

            string prefix = difficulty + "_text_";
            string[] files;
            try
            {
                files = Directory.GetFiles(directory, "*.txt", SearchOption.TopDirectoryOnly);
            }
            catch (Exception ex)
            {
                catalog.Warnings.Add("text directory scan failed: " + ex.Message);
                return catalog;
            }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            int order = 0;
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string id = Path.GetFileNameWithoutExtension(name).Substring(prefix.Length);
                if (id.Length == 0) continue;
                var track = ParseFile(files[i], id, false, order, catalog.Warnings);
                if (track == null || track.Cues.Count == 0) continue;
                track.SourceOrder = order++;
                catalog.Tracks.Add(track);
                catalog.LoadedFiles++;
            }
            catalog.Tracks.Sort((a, b) => a.SourceOrder.CompareTo(b.SourceOrder));
            return catalog;
        }

        void LoadLegacy(string path)
        {
            var track = ParseFile(path, "legacy", true, 0, Warnings);
            if (track == null || track.Cues.Count == 0) return;
            track.SourceOrder = 0;
            Tracks.Add(track);
            LoadedFiles = 1;
        }

        public static TextTrack ParseFile(string path, string id, bool legacy, int order,
            List<string> warnings = null)
        {
            try
            {
                return ParseText(File.ReadAllText(path), id, legacy, order, warnings, path);
            }
            catch (Exception ex)
            {
                warnings?.Add(Path.GetFileName(path) + ": " + ex.Message);
                return null;
            }
        }

        public static TextTrack ParseText(string text, string id, bool legacy, int order,
            List<string> warnings = null, string sourcePath = null)
        {
            var track = new TextTrack
            {
                Id = id ?? string.Empty,
                ModSuffix = legacy ? string.Empty : "_" + (id ?? string.Empty),
                Legacy = legacy,
                SourcePath = sourcePath,
                SourceOrder = order,
            };
            string sourceName = string.IsNullOrEmpty(sourcePath)
                ? (id ?? "text")
                : Path.GetFileName(sourcePath);
            string[] lines = (text ?? string.Empty)
                .Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length > 0 && line[0] == '\uFEFF') line = line.Substring(1);
                string trimmed = line.Trim();
                if (trimmed.Length == 0 ||
                    trimmed.StartsWith("//", StringComparison.Ordinal))
                    continue;

                int comma = line.IndexOf(',');
                if (comma < 0)
                {
                    warnings?.Add(sourceName + " line " + (i + 1) + ": missing comma");
                    continue;
                }
                string beatText = line.Substring(0, comma).Trim();
                string content = line.Substring(comma + 1);
                if (!double.TryParse(beatText, NumberStyles.Float, CultureInfo.InvariantCulture,
                        out double beat) || !double.IsFinite(beat))
                {
                    warnings?.Add(sourceName + " line " + (i + 1) + ": invalid beat");
                    continue;
                }

                track.Cues.Add(new TextCue
                {
                    Beat = beat,
                    Content = DecodeContent(content, legacy),
                    Order = track.Cues.Count,
                    SourceLine = i + 1,
                });
            }

            // The original uses a stable merge sort. Include the source order so duplicate beats
            // retain a deterministic last-write-wins interpretation.
            track.Cues.Sort((a, b) =>
            {
                int byBeat = a.Beat.CompareTo(b.Beat);
                return byBeat != 0 ? byBeat : a.Order.CompareTo(b.Order);
            });
            return track;
        }

        static string DecodeContent(string content, bool legacy)
        {
            if (legacy)
                return (content ?? string.Empty).Replace("{n}", "\n");

            // Replacement order and spellings match textObj.SPECIAL_REPLACE.
            return (content ?? string.Empty)
                .Replace("{{", "{")
                .Replace("}}", "}")
                .Replace("{n}", "\n")
                .Replace("{comma}", ",")
                .Replace("{t}", "\t");
        }

        static string FindFileCaseInsensitive(string directory, string fileName)
        {
            string exact = Path.Combine(directory, fileName);
            if (File.Exists(exact)) return exact;
            try
            {
                foreach (string path in Directory.GetFiles(directory, "*.txt",
                             SearchOption.TopDirectoryOnly))
                    if (string.Equals(Path.GetFileName(path), fileName,
                            StringComparison.OrdinalIgnoreCase))
                        return path;
            }
            catch
            {
                // The caller treats a failed scan as "no text" and the chart remains playable.
            }
            return null;
        }

        public static bool TryDefaultModValue(string name, out double value)
        {
            value = 0.0;
            if (string.IsNullOrEmpty(name)) return false;
            string lower = name.ToLowerInvariant();
            if (lower == "textx" || lower == "texty" || lower == "textrot") return true;
            if (lower == "textalp" || lower == "textscale") { value = 1.0; return true; }
            if (lower == "textcolhex") { value = 16777215.0; return true; }

            if (lower.StartsWith("textx_", StringComparison.Ordinal) ||
                lower.StartsWith("texty_", StringComparison.Ordinal) ||
                lower.StartsWith("textrot_", StringComparison.Ordinal))
                return true;
            if (lower.StartsWith("textx_b", StringComparison.Ordinal) ||
                lower.StartsWith("texty_b", StringComparison.Ordinal))
                return true;
            if (lower.StartsWith("textalp_", StringComparison.Ordinal) ||
                lower.StartsWith("textscale_", StringComparison.Ordinal) ||
                lower.StartsWith("textsep_", StringComparison.Ordinal))
            {
                value = 1.0;
                return true;
            }
            if (lower.StartsWith("textcolrgb_", StringComparison.Ordinal))
            {
                value = 16777215.0;
                return true;
            }
            if (lower.StartsWith("textmaxwidth_", StringComparison.Ordinal))
            {
                value = DefaultMaxRowChars;
                return true;
            }
            if (lower.StartsWith("textalignv_", StringComparison.Ordinal)) return true;
            if (lower.StartsWith("textalignh_", StringComparison.Ordinal))
            {
                value = 1.0;
                return true;
            }
            return false;
        }

        public IReadOnlyList<TextRenderSnapshot> Sample(VsmTimeline timeline, double timeMs,
            Play.ModValueStore store = null)
        {
            if (timeline == null) return Array.Empty<TextRenderSnapshot>();
            return Sample(timeline, timeline.BeatAtTime(timeMs), timeMs, store);
        }

        public IReadOnlyList<TextRenderSnapshot> Sample(VsmTimeline timeline, double beat,
            double timeMs, Play.ModValueStore store = null)
        {
            var buffer = new TextRenderSnapshot[Tracks.Count];
            int count = SampleInto(timeline, beat, timeMs, buffer, store);
            var result = new List<TextRenderSnapshot>(count);
            for (int i = 0; i < count; i++)
                result.Add(buffer[i]);
            return result;
        }

        /// <summary>
        /// Samples into a per-chart struct buffer. Returns the used prefix length.
        /// </summary>
        public int SampleInto(VsmTimeline timeline, double beat, double timeMs,
            TextRenderSnapshot[] result, Play.ModValueStore store = null)
        {
            if (timeline == null || result == null || result.Length == 0) return 0;
            int count = 0;
            for (int i = 0; i < Tracks.Count; i++)
            {
                var track = Tracks[i];
                var cue = track.CueAtBeat(beat);
                if (cue == null) continue;

                TextRenderSnapshot snapshot;
                if (track.Legacy)
                {
                    double alpha = Play.ModRead.At(store, timeline, "textalp", timeMs, 1.0);
                    if (alpha <= 0.0) continue;
                    snapshot = new TextRenderSnapshot
                    {
                        Id = track.Id,
                        Content = cue.Content,
                        X = Play.ModRead.At(store, timeline, "textX", timeMs, DefaultLegacyX),
                        Y = Play.ModRead.At(store, timeline, "textY", timeMs, DefaultLegacyY),
                        RotationDeg = Play.ModRead.At(store, timeline, "textrot", timeMs, 0.0),
                        Alpha = alpha,
                        Scale = Play.ModRead.At(store, timeline, "textscale", timeMs, 1.0),
                        LineSeparation = 1.0,
                        MaxRowChars = double.PositiveInfinity,
                        ColorRgb = LegacyColor(store, timeline, timeMs),
                        HorizontalAlignment = TextHorizontalAlignment.Center,
                        VerticalAlignment = TextVerticalAlignment.Top,
                        Legacy = true,
                        SourceOrder = track.SourceOrder,
                    };
                }
                else
                {
                    string suffix = track.ModSuffix ?? string.Empty;
                    double alpha = Play.ModRead.At(store, timeline, "textalp" + suffix, timeMs, 1.0);
                    if (alpha <= 0.0) continue;
                    double alignV = Play.ModRead.At(store, timeline, "textalignv" + suffix, timeMs, 0.0);
                    double alignH = Play.ModRead.At(store, timeline, "textalignh" + suffix, timeMs, 1.0);
                    snapshot = new TextRenderSnapshot
                    {
                        Id = track.Id,
                        Content = cue.Content,
                        X = Play.ModRead.At(store, timeline, "textX" + suffix, timeMs, 0.0)
                            + Play.ModRead.At(store, timeline, "textX" + suffix + "b", timeMs, 0.0),
                        Y = Play.ModRead.At(store, timeline, "textY" + suffix, timeMs, 0.0)
                            + Play.ModRead.At(store, timeline, "textY" + suffix + "b", timeMs, 0.0),
                        RotationDeg = Play.ModRead.At(store, timeline, "textrot" + suffix, timeMs, 0.0),
                        Alpha = alpha,
                        Scale = Play.ModRead.At(store, timeline, "textscale" + suffix, timeMs, 1.0),
                        LineSeparation = Play.ModRead.At(store, timeline, "textsep" + suffix, timeMs, 1.0),
                        MaxRowChars = Play.ModRead.At(store, timeline, "textmaxwidth" + suffix, timeMs,
                            DefaultMaxRowChars),
                        ColorRgb = Rgb24(Play.ModRead.At(store, timeline, "textcolrgb" + suffix, timeMs,
                            16777215.0)),
                        HorizontalAlignment = (TextHorizontalAlignment)NormalizeAlignment(alignH),
                        VerticalAlignment = (TextVerticalAlignment)NormalizeAlignment(alignV),
                        Legacy = false,
                        SourceOrder = track.SourceOrder,
                    };
                }
                if (count >= result.Length) break;
                result[count++] = snapshot;
            }
            return count;
        }

        static uint LegacyColor(Play.ModValueStore store, VsmTimeline timeline, double timeMs)
        {
            uint value = Rgb24(Play.ModRead.At(store, timeline, "textcolhex", timeMs, 16777215.0));
            bool rgbInput = Play.ModRead.At(store, timeline, "col_convertion", timeMs, 0.0) != 0.0;
            if (rgbInput) return value;

            uint r = value & 0xFFu;
            uint g = (value >> 8) & 0xFFu;
            uint b = (value >> 16) & 0xFFu;
            return (r << 16) | (g << 8) | b;
        }

        static uint Rgb24(double value)
        {
            if (!double.IsFinite(value) || value <= 0.0) return 0u;
            return (uint)Math.Max(0.0, Math.Min(16777215.0, Math.Round(value)));
        }

        static int NormalizeAlignment(double value)
        {
            int rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            return ((rounded % 3) + 3) % 3;
        }
    }
}
