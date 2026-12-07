using System;
using System.IO;

namespace InfinityCreating
{
    /// <summary>
    /// Which file the song-select cursor plays, resolved exactly like the original:
    /// <c>gml_GlobalScript_load_custom_song_info.gml</c> sets
    /// <c>preview_id = info.json:preview_id, else preview.ogg when it exists, else audio_id</c>,
    /// and <c>audio_id</c> itself is <c>info.json:audio_id, else music.ogg</c>.
    ///
    /// Pure C# on purpose (docs/ARCHITECTURE.md R1): the resolution is unit-tested in
    /// <c>ChartTests.CheckSongPreview</c>, the Unity side only decodes whatever path comes out.
    /// </summary>
    public static class PreviewTrack
    {
        public const string PreviewFileName = "preview.ogg";
        public const string MusicFileName = "music.ogg";

        /// <summary>
        /// Picks the preview file for one song directory.
        /// </summary>
        /// <param name="songDirectory">Absolute directory holding info.json / the ogg files.</param>
        /// <param name="declaredPreview"><c>info.json:preview_id</c> (a file name), may be null.</param>
        /// <param name="songAudio">The entry's resolved music file name (info.json:audio_id or music.ogg), may be null.</param>
        /// <returns>Absolute path, or null when the song has no ogg at all.</returns>
        public static string Resolve(string songDirectory, string declaredPreview, string songAudio)
        {
            if (string.IsNullOrEmpty(songDirectory)) return null;

            // info.json:preview_id wins when the file is actually there. The original streams it
            // without checking, which just yields a silent sound; we fall through instead.
            string declared = CombineFile(songDirectory, declaredPreview);
            if (declared != null && File.Exists(declared)) return declared;

            string generic = Path.Combine(songDirectory, PreviewFileName);
            if (File.Exists(generic)) return generic;

            // No preview.ogg: the song's own audio doubles as the preview (this is the fallback the
            // request asks for; the original writes songInfo.audio_id into preview_id at scan time).
            string audio = CombineFile(songDirectory, songAudio);
            if (audio != null && File.Exists(audio)) return audio;

            string music = Path.Combine(songDirectory, MusicFileName);
            if (File.Exists(music)) return music;

            return FirstOgg(songDirectory);
        }

        /// <summary>Joins a directory with a file name that may use either slash direction.</summary>
        public static string CombineFile(string directory, string fileName)
        {
            if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName)) return null;
            string normalized = fileName
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            return Path.Combine(directory, normalized);
        }

        /// <summary>
        /// Absolute path of <paramref name="fileName"/> inside a chart folder. Nested packs use
        /// <c>"Pack/Song"</c> folder names, so the separator is normalised here.
        /// </summary>
        public static string PathFor(string chartsRoot, string folderRel, string fileName)
        {
            if (string.IsNullOrEmpty(chartsRoot)) return null;
            string folder = string.IsNullOrEmpty(folderRel)
                ? chartsRoot
                : Path.Combine(chartsRoot,
                    folderRel.Replace('/', Path.DirectorySeparatorChar)
                             .Replace('\\', Path.DirectorySeparatorChar));
            return CombineFile(folder, string.IsNullOrEmpty(fileName) ? MusicFileName : fileName);
        }

        /// <summary>True when the path is a dedicated preview file rather than the song's music.</summary>
        public static bool IsDedicatedPreview(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return string.Equals(Path.GetFileName(path), PreviewFileName, StringComparison.OrdinalIgnoreCase);
        }

        static string FirstOgg(string directory)
        {
            try
            {
                string[] files = Directory.GetFiles(directory, "*.ogg");
                if (files.Length == 0) return null;
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                return files[0];
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
