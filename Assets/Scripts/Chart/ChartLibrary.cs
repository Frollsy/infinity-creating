using System;
using System.Collections.Generic;
using System.IO;

namespace InfinityCreating
{
    public sealed class SongEntry
    {
        public string FolderRel;   // relative to the Custom Songs root, e.g. "APO" or "Pack/Sub"
        public string Title;
        public string Artist;
        public string BpmDisplay;
        public readonly List<string> Difficulties = new List<string>(); // "ENCORE", "FINALE", ...
        public string Audio;       // file name inside the folder, may be null
        public string JacketPath;  // local jacket.png/jpg, may be null
        public string AudioPath { get { return Audio == null ? null : Path.Combine(Root, FolderRel, Audio); } }
        public string Root;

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

    /// <summary>Scans "Custom Songs" into a flat list of songs with their .vsc difficulties.</summary>
    public static class ChartLibrary
    {
        public const string DefaultRoot = @"D:\Steam\steamapps\common\vividstasis\Custom Songs";

        public static List<SongEntry> Scan(string root)
        {
            var songs = new List<SongEntry>();
            if (!Directory.Exists(root)) return songs;

            foreach (string dir in Directory.GetDirectories(root))
            {
                var direct = MakeEntry(root, dir, null);
                if (direct != null) { songs.Add(direct); continue; }

                foreach (string sub in Directory.GetDirectories(dir))
                {
                    var entry = MakeEntry(root, sub, null);
                    if (entry != null) songs.Add(entry);
                }
            }
            songs.Sort((a, b) => string.Compare(a.FolderRel, b.FolderRel, StringComparison.OrdinalIgnoreCase));
            return songs;
        }

        static SongEntry MakeEntry(string root, string dir, string pack)
        {
            string[] charts = Directory.GetFiles(dir, "*.vsc");
            if (charts.Length == 0) return null;

            var entry = new SongEntry
            {
                Root = root,
                FolderRel = Path.GetRelativePath(root, dir).Replace('\\', '/'),
                Title = ReadJsonString(Path.Combine(dir, "info.json"), "name"),
                Artist = ReadJsonString(Path.Combine(dir, "info.json"), "artist"),
                BpmDisplay = ReadJsonString(Path.Combine(dir, "info.json"), "bpm_display"),
            };
            if (string.IsNullOrEmpty(entry.Title))
                entry.Title = ReadJsonString(Path.Combine(dir, "shatterinfo.json"), "name");
            if (string.IsNullOrEmpty(entry.Title))
                entry.Title = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(entry.Artist))
                entry.Artist = ReadJsonString(Path.Combine(dir, "shatterinfo.json"), "artist");
            if (string.IsNullOrEmpty(entry.BpmDisplay))
                entry.BpmDisplay = ReadJsonString(Path.Combine(dir, "shatterinfo.json"), "bpm_display");

            foreach (string f in charts)
                entry.Difficulties.Add(Path.GetFileNameWithoutExtension(f));
            entry.Difficulties.Sort(StringComparer.OrdinalIgnoreCase);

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

            string music = Path.Combine(dir, "music.ogg");
            if (File.Exists(music)) entry.Audio = "music.ogg";
            else
            {
                string[] oggs = Directory.GetFiles(dir, "*.ogg");
                if (oggs.Length > 0) entry.Audio = Path.GetFileName(oggs[0]);
            }

            string jacketPng = Path.Combine(dir, "jacket.png");
            string jacketJpg = Path.Combine(dir, "jacket.jpg");
            if (File.Exists(jacketPng)) entry.JacketPath = jacketPng;
            else if (File.Exists(jacketJpg)) entry.JacketPath = jacketJpg;
            return entry;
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

        public static string DifficultyPath(SongEntry song, string difficulty)
        {
            return Path.Combine(song.Root, song.FolderRel, difficulty + ".vsc");
        }
    }
}
