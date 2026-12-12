using System;
using System.Collections.Generic;
using System.IO;

namespace InfinityCreating
{
    public sealed class SongEntry
    {
        public string FolderRel;   // relative to the song root, e.g. "APO" or "Pack/Sub"
        public string Title;
        public string Artist;
        public string BpmDisplay;
        public SongPackInfo Pack;
        public readonly List<string> Difficulties = new List<string>(); // "ENCORE", "FINALE", ...
        /// <summary>
        /// Difficulty name -> absolute chart path. The winner is the .icc file when both
        /// extensions exist (see <see cref="ChartLibrary"/>).
        /// </summary>
        public readonly Dictionary<string, string> DifficultyFiles =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string Audio;       // file name inside the folder, may be null
        /// <summary>Absolute music path (info.json:audio_id, else music.ogg), may be null.</summary>
        public string AudioPath;
        public string JacketPath;  // local jacket.png/jpg, may be null
        /// <summary>
        /// Absolute path of the song-select preview: <c>info.json:preview_id</c>, else
        /// <c>preview.ogg</c>, else the song's own audio (see <see cref="PreviewTrack"/>).
        /// Null when the folder holds no ogg at all.
        /// </summary>
        public string PreviewPath;
        /// <summary>
        /// Every directory this song was found in, highest priority first. A song can exist in both
        /// the portable <c>Charts/</c> folder and the Steam library; its charts and assets are merged
        /// from all of them, and this list is what sidecar lookups (jacket configs) walk.
        /// </summary>
        public readonly List<string> Folders = new List<string>();
        /// <summary>Root that provided this folder entry first (kept for logs and legacy paths).</summary>
        public string Root;

        /// <summary>Absolute path of the folder that supplied the winning chart for <paramref name="difficulty"/>.</summary>
        public string FolderOfChart(string difficulty)
        {
            if (difficulty != null && DifficultyFiles.TryGetValue(difficulty, out string path) &&
                !string.IsNullOrEmpty(path))
                return Path.GetDirectoryName(path);
            return Folders.Count > 0 ? Folders[0] : Path.Combine(Root ?? string.Empty, FolderRel ?? string.Empty);
        }

        /// <summary>Absolute path of the chosen chart file, or null when the difficulty is unknown.</summary>
        public string ChartPathOf(string difficulty)
        {
            if (string.IsNullOrEmpty(difficulty)) return null;
            return DifficultyFiles.TryGetValue(difficulty, out string path) ? path : null;
        }

        /// <summary>info.json difficulty_display_N keyed by the .vsc difficulty name ("ENCORE" -> "15+").</summary>
        public readonly Dictionary<string, string> DifficultyDisplay =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The game's difficulty slot (0=OPENING,1=MIDDLE,2=FINALE,3=ENCORE,4=SHATTER,5=backstage).</summary>
        public static int BadgeOf(string difficulty)
        {
            switch ((difficulty ?? string.Empty).ToUpperInvariant())
            {
                case "OPENING": return 0;
                case "MIDDLE": return 1;
                case "FINALE": return 2;
                case "ENCORE": return 3;
                case "SHATTER": return 4;
                default: return 5;
            }
        }

        /// <summary>info.json slot for a difficulty file (OPENING..ENCORE map to 1..4).</summary>
        public static int InfoSlot(string difficulty)
        {
            switch ((difficulty ?? string.Empty).ToUpperInvariant())
            {
                case "OPENING": return 1;
                case "MIDDLE": return 2;
                case "FINALE": return 3;
                case "ENCORE": return 4;
                default: return 0;
            }
        }
    }

    /// <summary>
    /// Scans one or more song roots into a flat list of songs. Two sources are merged
    /// (docs: "portable Charts/ next to the game" and the Steam "Custom Songs" library):
    /// the same folder name in both roots becomes one entry whose difficulties are unioned.
    ///
    /// Chart files are recognised by extension, and <c>.icc</c> (charts authored for
    /// Infinity/Creating) always wins over <c>.vsc</c> (the original's format, still read for
    /// compatibility) when both describe the same difficulty — within a folder, and across roots.
    /// When two roots disagree with the same extension, the earlier root in the list wins.
    /// </summary>
    public static class ChartLibrary
    {
        public const string DefaultRoot = @"D:\Steam\steamapps\common\vividstasis\Custom Songs";

        /// <summary>Extension for charts authored for this player. Same text format as .vsc.</summary>
        public const string ChartExtension = ".icc";
        /// <summary>The original game's extension; still read so existing libraries keep working.</summary>
        public const string LegacyChartExtension = ".vsc";

        /// <summary>Accepted extensions in priority order (first match wins).</summary>
        public static readonly string[] ChartExtensions = { ChartExtension, LegacyChartExtension };

        public static List<SongEntry> Scan(string root)
        {
            return Scan(root == null ? Array.Empty<string>() : new[] { root });
        }

        /// <summary>
        /// Scans every existing root and merges entries that share a <see cref="SongEntry.FolderRel"/>.
        /// Order matters: earlier roots win ties, except that a later <c>.icc</c> still beats an
        /// earlier <c>.vsc</c> for the same difficulty.
        /// </summary>
        public static List<SongEntry> Scan(IReadOnlyList<string> roots)
        {
            var songs = new List<SongEntry>();
            var index = new Dictionary<string, SongEntry>(StringComparer.OrdinalIgnoreCase);
            var packs = new Dictionary<string, SongPackInfo>(StringComparer.OrdinalIgnoreCase);
            if (roots == null) return songs;

            var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in roots)
            {
                string root = NormalizeRoot(raw);
                if (root == null || !Directory.Exists(root)) continue;
                if (!seenRoots.Add(root)) continue;
                ScanRoot(root, songs, index, packs);
            }

            foreach (var entry in songs)
            {
                int separator = entry.FolderRel.IndexOf('/');
                if (separator >= 0)
                    packs.TryGetValue(entry.FolderRel.Substring(0, separator), out entry.Pack);
                entry.Difficulties.Sort(StringComparer.OrdinalIgnoreCase);
            }
            songs.Sort((a, b) => string.Compare(a.FolderRel, b.FolderRel, StringComparison.OrdinalIgnoreCase));
            return songs;
        }

        static string NormalizeRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return null;
            try
            {
                return Path.GetFullPath(root.Trim());
            }
            catch (Exception)
            {
                return null;
            }
        }

        static void ScanRoot(string root, List<SongEntry> songs, Dictionary<string, SongEntry> index,
            Dictionary<string, SongPackInfo> packs)
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                string packFolder = Path.GetFileName(dir);
                var direct = MakeEntry(root, dir);
                if (direct != null)
                {
                    // A single-song pack imported by an earlier player may have been flattened.
                    if (File.Exists(Path.Combine(dir, SongPackInfo.FileName)) && SongPackage.IsImportedDirectory(dir))
                        direct.Pack = SongPackInfo.Read(dir, packFolder);
                    AddOrMerge(songs, index, direct);
                    continue;
                }

                if (!packs.ContainsKey(packFolder))
                {
                    var pack = SongPackInfo.Read(dir, packFolder);
                    if (pack != null) packs.Add(packFolder, pack);
                }
                foreach (string sub in Directory.GetDirectories(dir))
                {
                    var entry = MakeEntry(root, sub);
                    if (entry != null) AddOrMerge(songs, index, entry);
                }
            }
        }

        /// <summary>Chart files in <paramref name="dir"/>, grouped by difficulty name with .icc winning.</summary>
        static Dictionary<string, string> CollectCharts(string dir)
        {
            var charts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string extension in ChartExtensions)
            {
                foreach (string file in Directory.GetFiles(dir, "*" + extension))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrEmpty(name)) continue;
                    // extensions are walked in priority order, so the first hit for a name wins
                    if (!charts.ContainsKey(name)) charts[name] = file;
                }
            }
            return charts;
        }

        static SongEntry MakeEntry(string root, string dir)
        {
            var charts = CollectCharts(dir);
            if (charts.Count == 0) return null;

            var entry = new SongEntry
            {
                Root = root,
                FolderRel = Path.GetRelativePath(root, dir).Replace('\\', '/'),
                Title = ReadJsonString(Path.Combine(dir, "info.json"), "name"),
                Artist = ReadJsonString(Path.Combine(dir, "info.json"), "artist"),
                BpmDisplay = ReadJsonString(Path.Combine(dir, "info.json"), "bpm_display"),
            };
            entry.Folders.Add(dir);
            foreach (var pair in charts)
            {
                entry.DifficultyFiles[pair.Key] = pair.Value;
                entry.Difficulties.Add(pair.Key);
            }
            if (string.IsNullOrEmpty(entry.Title))
                entry.Title = ReadJsonString(Path.Combine(dir, "shatterinfo.json"), "name");
            if (string.IsNullOrEmpty(entry.Title))
                entry.Title = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(entry.Artist))
                entry.Artist = ReadJsonString(Path.Combine(dir, "shatterinfo.json"), "artist");
            if (string.IsNullOrEmpty(entry.BpmDisplay))
                entry.BpmDisplay = ReadJsonString(Path.Combine(dir, "shatterinfo.json"), "bpm_display");

            string info = Path.Combine(dir, "info.json");
            foreach (string diff in entry.Difficulties)
            {
                int slot = SongEntry.InfoSlot(diff);
                if (slot > 0)
                {
                    string shown = ReadJsonString(info, "difficulty_display_" + slot);
                    if (!string.IsNullOrEmpty(shown)) entry.DifficultyDisplay[diff] = shown;
                }
            }

            // info.json:audio_id names the song's music file (daikirai ships music2.ogg); the
            // original falls back to music.ogg and so do we. Preview follows the same chain:
            // info.json:preview_id -> preview.ogg -> the song's own audio.
            string shatterInfo = Path.Combine(dir, "shatterinfo.json");
            string declaredAudio = ReadJsonString(info, "audio_id");
            if (string.IsNullOrEmpty(declaredAudio))
                declaredAudio = ReadJsonString(shatterInfo, "audio_id");
            string declaredAudioPath = PreviewTrack.CombineFile(dir, declaredAudio);
            if (declaredAudioPath != null && File.Exists(declaredAudioPath))
            {
                entry.Audio = declaredAudio.Replace('\\', '/');
                entry.AudioPath = declaredAudioPath;
            }
            else
            {
                string music = Path.Combine(dir, "music.ogg");
                if (File.Exists(music))
                {
                    entry.Audio = "music.ogg";
                    entry.AudioPath = music;
                }
                else
                {
                    string[] oggs = Directory.GetFiles(dir, "*.ogg");
                    if (oggs.Length > 0)
                    {
                        Array.Sort(oggs, StringComparer.OrdinalIgnoreCase);
                        entry.Audio = Path.GetFileName(oggs[0]);
                        entry.AudioPath = oggs[0];
                    }
                }
            }

            string declaredPreview = ReadJsonString(info, "preview_id");
            if (string.IsNullOrEmpty(declaredPreview))
                declaredPreview = ReadJsonString(shatterInfo, "preview_id");
            entry.PreviewPath = PreviewTrack.Resolve(dir, declaredPreview, entry.Audio);

            string jacketPng = Path.Combine(dir, "jacket.png");
            string jacketJpg = Path.Combine(dir, "jacket.jpg");
            if (File.Exists(jacketPng)) entry.JacketPath = jacketPng;
            else if (File.Exists(jacketJpg)) entry.JacketPath = jacketJpg;
            return entry;
        }

        /// <summary>Folds a second folder with the same name into the entry found so far.</summary>
        static void AddOrMerge(List<SongEntry> songs, Dictionary<string, SongEntry> index, SongEntry incoming)
        {
            if (!index.TryGetValue(incoming.FolderRel, out SongEntry target))
            {
                index[incoming.FolderRel] = incoming;
                songs.Add(incoming);
                return;
            }

            string incomingFolder = incoming.Folders.Count > 0 ? incoming.Folders[0] : null;
            if (!string.IsNullOrEmpty(incomingFolder) &&
                !target.Folders.Exists(f => string.Equals(f, incomingFolder, StringComparison.OrdinalIgnoreCase)))
                target.Folders.Add(incomingFolder);

            // metadata: the first root that actually carries it wins; a folder-name fallback does not
            bool titleIsFallback = string.IsNullOrEmpty(target.Title) || target.Title == FolderName(target);
            if (titleIsFallback && !string.IsNullOrEmpty(incoming.Title)) target.Title = incoming.Title;
            if (string.IsNullOrEmpty(target.Artist) && !string.IsNullOrEmpty(incoming.Artist))
                target.Artist = incoming.Artist;
            if (string.IsNullOrEmpty(target.BpmDisplay) && !string.IsNullOrEmpty(incoming.BpmDisplay))
                target.BpmDisplay = incoming.BpmDisplay;
            target.Pack ??= incoming.Pack;

            foreach (var pair in incoming.DifficultyDisplay)
                if (!target.DifficultyDisplay.ContainsKey(pair.Key)) target.DifficultyDisplay[pair.Key] = pair.Value;

            foreach (var pair in incoming.DifficultyFiles)
            {
                if (!target.DifficultyFiles.TryGetValue(pair.Key, out string existing))
                {
                    target.DifficultyFiles[pair.Key] = pair.Value;
                    target.Difficulties.Add(pair.Key);
                }
                else if (Prefers(pair.Value, existing))
                {
                    target.DifficultyFiles[pair.Key] = pair.Value;
                }
            }

            if (string.IsNullOrEmpty(target.AudioPath))
            {
                target.Audio = incoming.Audio;
                target.AudioPath = incoming.AudioPath;
            }
            if (string.IsNullOrEmpty(target.PreviewPath)) target.PreviewPath = incoming.PreviewPath;
            if (string.IsNullOrEmpty(target.JacketPath)) target.JacketPath = incoming.JacketPath;
        }

        /// <summary>True when <paramref name="candidate"/> should replace <paramref name="existing"/>.</summary>
        static bool Prefers(string candidate, string existing)
        {
            bool candidateIcc = IsChartExtension(candidate, ChartExtension);
            bool existingIcc = IsChartExtension(existing, ChartExtension);
            return candidateIcc && !existingIcc;
        }

        static bool IsChartExtension(string path, string extension)
        {
            return !string.IsNullOrEmpty(path) &&
                   string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase);
        }

        static string FolderName(SongEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.Folders.Count > 0 ? entry.Folders[0] : null))
                return Path.GetFileName(entry.Folders[0].TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrEmpty(entry.FolderRel)) return string.Empty;
            int slash = entry.FolderRel.LastIndexOf('/');
            return slash < 0 ? entry.FolderRel : entry.FolderRel.Substring(slash + 1);
        }

        /// <summary>Tiny JSON field reader (metadata only, avoids a JSON dependency).</summary>
        public static string ReadJsonString(string jsonPath, string key)
        {
            if (!File.Exists(jsonPath)) return null;
            try
            {
                string text = File.ReadAllText(jsonPath);
                string needle = "\"" + key + "\"";
                int at = text.IndexOf(needle, StringComparison.Ordinal);
                if (at < 0) return null;
                int colon = text.IndexOf(':', at + needle.Length);
                if (colon < 0) return null;
                int i = colon + 1;
                while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
                if (i >= text.Length) return null;
                if (text[i] == '"')
                {
                    int end = text.IndexOf('"', i + 1);
                    if (end < 0) return null;
                    return text.Substring(i + 1, end - i - 1);
                }
                int stop = i;
                while (stop < text.Length && text[stop] != ',' && text[stop] != '}' && text[stop] != '\n') stop++;
                return text.Substring(i, stop - i).Trim();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Absolute path of a difficulty. Uses the file the scan picked (.icc over .vsc); when the
        /// difficulty is unknown it probes the accepted extensions in priority order.
        /// </summary>
        public static string DifficultyPath(SongEntry song, string difficulty)
        {
            if (song == null) return null;
            string chosen = song.ChartPathOf(difficulty);
            if (!string.IsNullOrEmpty(chosen)) return chosen;

            string folder = song.Folders.Count > 0
                ? song.Folders[0]
                : Path.Combine(song.Root ?? string.Empty, song.FolderRel ?? string.Empty);
            foreach (string extension in ChartExtensions)
            {
                string candidate = Path.Combine(folder, (difficulty ?? string.Empty) + extension);
                if (File.Exists(candidate)) return candidate;
            }
            return Path.Combine(folder, (difficulty ?? string.Empty) + LegacyChartExtension);
        }

        /// <summary>Uses the difficulty's VSM when present, then the song-wide VSM.</summary>
        public static string FindGimmickPath(string chartPath)
        {
            string local = Path.ChangeExtension(chartPath, ".vsm");
            if (File.Exists(local)) return local;
            string directory = Path.GetDirectoryName(chartPath);
            if (directory == null) return null;
            string shared = Path.Combine(directory, "global.vsm");
            return File.Exists(shared) ? shared : null;
        }

        /// <summary>True when <paramref name="path"/> is one of the accepted chart extensions.</summary>
        public static bool IsChartFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            foreach (string extension in ChartExtensions)
                if (IsChartExtension(path, extension)) return true;
            return false;
        }
    }
}
