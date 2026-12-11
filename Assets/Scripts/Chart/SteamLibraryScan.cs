using System;
using System.Collections.Generic;
using System.IO;

namespace InfinityCreating
{
    /// <summary>
    /// Finds the original game's song library through Steam's own metadata instead of a hard-coded
    /// path.
    ///
    /// <para>Steam keeps every install in <c>steamapps/libraryfolders.vdf</c> (Valve KeyValues). The
    /// file exists in two shapes and both are still in the wild:</para>
    /// <code>
    /// "LibraryFolders" { "1" "D:\\SteamLibrary" }                 // older clients
    /// "libraryfolders" { "1" { "path" "D:\\SteamLibrary" } }     // current clients
    /// </code>
    /// <para>This reader accepts both, then maps each library to
    /// <c>steamapps/common/vividstasis/Custom Songs</c>. Everything here is pure C# so the editor
    /// tests can feed it synthetic VDF text without touching a real Steam install.</para>
    /// </summary>
    public static class SteamLibraryScan
    {
        /// <summary>Song folder inside a Steam library.</summary>
        public static readonly string[] SongFolderCandidates =
        {
            Path.Combine("steamapps", "common", "vividstasis", "Custom Songs"),
            Path.Combine("steamapps", "common", "Vivid Stasis", "Custom Songs"),
        };

        /// <summary>
        /// Every <c>Custom Songs</c> folder reachable from the Steam installs found on this machine.
        /// Order is stable (Steam root first, then each library in VDF order) and duplicates
        /// (case-insensitive) are dropped.
        /// </summary>
        public static List<string> FindCustomSongsFolders()
        {
            var result = new List<string>();
            foreach (string steamRoot in SteamRoots())
            {
                foreach (string library in LibrariesOf(steamRoot))
                {
                    foreach (string candidate in SongFolderCandidates)
                    {
                        string folder = Path.Combine(library, candidate);
                        if (Directory.Exists(folder)) AddUnique(result, folder);
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// Steam install roots: the usual locations on every fixed drive. The registry lookup is not
        /// available in this player's scripting profile, so a Steam install somewhere unusual is
        /// covered by the player's own song folders instead (Settings → 曲库).
        /// </summary>
        public static List<string> SteamRoots()
        {
            var roots = new List<string>();
            foreach (string guess in GuessSteamPaths()) AddUnique(roots, guess);
            return roots;
        }

        /// <summary>
        /// Libraries declared by <paramref name="steamRoot"/>: the root itself plus everything its
        /// <c>libraryfolders.vdf</c> lists. A missing file just yields the root.
        /// </summary>
        public static List<string> LibrariesOf(string steamRoot)
        {
            var libraries = new List<string>();
            if (string.IsNullOrWhiteSpace(steamRoot) || !Directory.Exists(steamRoot)) return libraries;
            AddUnique(libraries, NormalizePath(steamRoot));

            string vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) return libraries;
            try
            {
                foreach (string library in ParseLibraryFolders(File.ReadAllText(vdf)))
                    AddUnique(libraries, library);
            }
            catch (Exception)
            {
                // A malformed or locked VDF must never take the game down: the root alone still works.
            }
            return libraries;
        }

        /// <summary>
        /// Library paths listed in <c>libraryfolders.vdf</c> text, in file order. Pure and
        /// allocation-light so tests can run it on literals.
        /// </summary>
        public static List<string> ParseLibraryFolders(string vdfText)
        {
            var libraries = new List<string>();
            if (string.IsNullOrEmpty(vdfText)) return libraries;

            object root = Vdf.Parse(vdfText);
            if (root is Dictionary<string, object> map) CollectLibraries(map, libraries);
            return libraries;
        }

        static void CollectLibraries(Dictionary<string, object> map, List<string> libraries)
        {
            foreach (var pair in map)
            {
                if (pair.Value is string value)
                {
                    // Older layout: numeric key → library path.
                    if (LooksLikePath(value) && IsNumericKey(pair.Key))
                        AddUnique(libraries, NormalizePath(value));
                    continue;
                }
                if (pair.Value is Dictionary<string, object> child)
                {
                    // Current layout: {"path": "D:\\SteamLibrary", ...}.
                    if (child.TryGetValue("path", out object path) && path is string pathText
                        && LooksLikePath(pathText))
                    {
                        AddUnique(libraries, NormalizePath(pathText));
                    }
                    CollectLibraries(child, libraries);
                }
            }
        }

        static bool IsNumericKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            for (int i = 0; i < key.Length; i++)
                if (key[i] < '0' || key[i] > '9') return false;
            return true;
        }

        static bool LooksLikePath(string value)
            => !string.IsNullOrWhiteSpace(value)
               && (value.IndexOf(':') >= 0 || value.StartsWith("/", StringComparison.Ordinal)
                   || value.StartsWith("\\\\", StringComparison.Ordinal));

        static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            try
            {
                return Path.GetFullPath(path.Replace('/', Path.DirectorySeparatorChar))
                    .TrimEnd(Path.DirectorySeparatorChar);
            }
            catch (Exception)
            {
                return path.TrimEnd(Path.DirectorySeparatorChar);
            }
        }

        static void AddUnique(List<string> list, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(value);
        }

        static IEnumerable<string> GuessSteamPaths()
        {
            var guesses = new List<string>();
            string programFiles = Environment.GetEnvironmentVariable("ProgramFiles");
            string programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (!string.IsNullOrWhiteSpace(programFilesX86))
                guesses.Add(Path.Combine(programFilesX86, "Steam"));
            if (!string.IsNullOrWhiteSpace(programFiles))
                guesses.Add(Path.Combine(programFiles, "Steam"));

            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed) continue;
                    string root = drive.RootDirectory.FullName;
                    guesses.Add(Path.Combine(root, "Steam"));
                    guesses.Add(Path.Combine(root, "SteamLibrary"));
                    guesses.Add(Path.Combine(root, "Games", "Steam"));
                    guesses.Add(Path.Combine(root, "SteamLibrary", "steamapps"));
                }
            }
            catch (Exception)
            {
                // Enumerating drives can fail on locked volumes; the registry/guesses still stand.
            }

            foreach (string guess in guesses)
                if (!string.IsNullOrWhiteSpace(guess) && Directory.Exists(guess)) yield return guess;
        }

        /// <summary>
        /// The minimal Valve KeyValues reader this scan needs: quoted or bare keys/values, nested
        /// objects, <c>//</c> comments. Values are strings; objects become dictionaries.
        /// </summary>
        public static class Vdf
        {
            public static object Parse(string text)
            {
                int index = 0;
                return ParseObject(text ?? string.Empty, ref index, depth: 0);
            }

            static Dictionary<string, object> ParseObject(string text, ref int index, int depth)
            {
                var map = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                if (depth > 32) return map;
                while (true)
                {
                    string key = NextToken(text, ref index);
                    if (key == null) return map;
                    if (key == "}")
                    {
                        if (depth == 0) continue;   // stray closing brace at the top level
                        return map;
                    }

                    string next = NextToken(text, ref index);
                    if (next == null) return map;
                    if (next == "{")
                    {
                        map[key] = ParseObject(text, ref index, depth + 1);
                        continue;
                    }
                    if (next == "}") return map;
                    map[key] = next;
                }
            }

            /// <summary>Next key/value token, or null at end of input. <c>{</c>/<c>}</c> are tokens.</summary>
            static string NextToken(string text, ref int index)
            {
                while (index < text.Length)
                {
                    char c = text[index];
                    if (char.IsWhiteSpace(c)) { index++; continue; }
                    if (c == '/' && index + 1 < text.Length && text[index + 1] == '/')
                    {
                        index += 2;
                        while (index < text.Length && text[index] != '\n') index++;
                        continue;
                    }
                    if (c == '{' || c == '}')
                    {
                        index++;
                        return c.ToString();
                    }
                    if (c == '"') return ReadQuoted(text, ref index);
                    return ReadBare(text, ref index);
                }
                return null;
            }

            static string ReadQuoted(string text, ref int index)
            {
                index++;                                  // opening quote
                var builder = new System.Text.StringBuilder(32);
                while (index < text.Length)
                {
                    char c = text[index++];
                    if (c == '\\' && index < text.Length)
                    {
                        builder.Append(text[index++]);
                        continue;
                    }
                    if (c == '"') return builder.ToString();
                    builder.Append(c);
                }
                return builder.ToString();
            }

            static string ReadBare(string text, ref int index)
            {
                int start = index;
                while (index < text.Length)
                {
                    char c = text[index];
                    if (char.IsWhiteSpace(c) || c == '{' || c == '}') break;
                    index++;
                }
                return text.Substring(start, index - start);
            }
        }
    }
}
