using System;
using System.Collections.Generic;
using System.Globalization;

namespace InfinityCreating
{
    public enum SongSortMode
    {
        Title,
        Bpm,
    }

    /// <summary>
    /// Pure search/filter/sort model for the song-select screen. Difficulty filters use the
    /// difficulty names stored on the chart (OPENING, FINALE, ENCORE, ...).
    /// </summary>
    public sealed class SongQuery
    {
        public string Search { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        /// <summary>Null shows all songs. An empty ID shows songs outside declared packs.</summary>
        public string PackId { get; set; }
        public SongSortMode SortMode { get; set; } = SongSortMode.Title;
        public bool Descending { get; set; }

        public List<SongEntry> Apply(IReadOnlyList<SongEntry> songs)
        {
            var result = new List<SongEntry>();
            if (songs == null) return result;

            string needle = (Search ?? string.Empty).Trim();
            string difficulty = (Difficulty ?? string.Empty).Trim();
            for (int i = 0; i < songs.Count; i++)
            {
                var song = songs[i];
                if (song == null || (PackId != null &&
                    !PackId.Equals(song.Pack?.Id ?? string.Empty, StringComparison.OrdinalIgnoreCase))) continue;
                if (needle.Length > 0 &&
                    (song.Title ?? string.Empty).IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (song.Artist ?? string.Empty).IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (difficulty.Length > 0 &&
                    !song.Difficulties.Exists(d => d.Equals(difficulty, StringComparison.OrdinalIgnoreCase)))
                    continue;
                result.Add(song);
            }

            result.Sort(Compare);
            return result;
        }

        int Compare(SongEntry a, SongEntry b)
        {
            int result;
            if (SortMode == SongSortMode.Bpm)
            {
                bool hasA = TryReadBpm(a.BpmDisplay, out double bpmA);
                bool hasB = TryReadBpm(b.BpmDisplay, out double bpmB);
                if (hasA != hasB) return hasA ? -1 : 1;
                if (hasA && hasB)
                {
                    result = bpmA.CompareTo(bpmB);
                    if (Descending) result = -result;
                }
                else
                {
                    result = 0;
                }
            }
            else
            {
                result = string.Compare(a.Title ?? string.Empty, b.Title ?? string.Empty,
                    StringComparison.OrdinalIgnoreCase);
                if (Descending) result = -result;
            }

            if (result != 0) return result;
            return string.Compare(a.FolderRel, b.FolderRel, StringComparison.OrdinalIgnoreCase);
        }

        public static List<SongPackInfo> CollectPacks(IReadOnlyList<SongEntry> songs)
        {
            var result = new List<SongPackInfo>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var song in songs)
                if (song?.Pack != null && ids.Add(song.Pack.Id)) result.Add(song.Pack);
            result.Sort((a, b) =>
            {
                int name = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
                return name != 0 ? name : StringComparer.OrdinalIgnoreCase.Compare(a.Id, b.Id);
            });
            return result;
        }

        public static List<string> CollectDifficulties(IReadOnlyList<SongEntry> songs)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            if (songs == null) return result;
            for (int i = 0; i < songs.Count; i++)
            {
                var song = songs[i];
                if (song == null) continue;
                for (int d = 0; d < song.Difficulties.Count; d++)
                {
                    string difficulty = song.Difficulties[d];
                    if (seen.Add(difficulty)) result.Add(difficulty);
                }
            }
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        public static bool TryReadBpm(string text, out double bpm)
        {
            bpm = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            int start = -1, end = -1;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool number = char.IsDigit(c) || c == '.' || (c == '-' && start < 0);
                if (number)
                {
                    if (start < 0) start = i;
                    end = i + 1;
                }
                else if (start >= 0)
                {
                    break;
                }
            }

            return start >= 0 && double.TryParse(text.Substring(start, end - start),
                NumberStyles.Float, CultureInfo.InvariantCulture, out bpm);
        }
    }
}
