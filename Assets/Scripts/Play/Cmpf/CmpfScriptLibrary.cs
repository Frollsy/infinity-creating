using System;
using System.Collections.Generic;
using System.IO;

namespace InfinityCreating.Play.Cmpf
{
    /// <summary>
    /// The <c>cmpf/</c> folder of one chart: <c>[difficulty].[script].vsmpf</c> files plus the
    /// <c>GLOBAL.</c> fallback. Scanning and precedence follow mpfScanScriptFiles /
    /// mpfFindScriptFile: the name half is matched case-insensitively, a difficulty-specific file
    /// wins over GLOBAL, and parsing failures are kept as entries so the runner can report them
    /// when the interval becomes active.
    /// </summary>
    public sealed class CmpfScriptLibrary
    {
        public const string FolderName = "cmpf";
        public const string Extension = ".vsmpf";
        public const string GlobalDifficulty = "GLOBAL";

        public sealed class Entry
        {
            public string Name = string.Empty;
            public string Difficulty = string.Empty;
            public string Path = string.Empty;
            public CmpfScript Script;
            public string Error;

            /// <summary>Error type and line of a failed parse, for the runtime log and dialog.</summary>
            public string ErrorType = "SyntaxError";
            public int ErrorLine = 1;
        }

        readonly Dictionary<string, Entry> entries =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        public readonly List<string> Warnings = new List<string>();

        public int Count => entries.Count;

        public IEnumerable<Entry> Entries => entries.Values;

        public bool TryGet(string name, out Entry entry)
        {
            entry = null;
            return !string.IsNullOrEmpty(name) && entries.TryGetValue(name, out entry);
        }

        public static CmpfScriptLibrary Empty() => new CmpfScriptLibrary();

        /// <summary>
        /// Builds the registry for one chart. <paramref name="chartPath"/> may be the .vsc path or
        /// the chart directory itself.
        /// </summary>
        public static CmpfScriptLibrary Load(string chartPath, string difficulty)
        {
            var library = new CmpfScriptLibrary();
            string directory = ChartDirectory(chartPath);
            if (directory == null) return library;

            string scriptDirectory = Path.Combine(directory, FolderName);
            if (!Directory.Exists(scriptDirectory)) return library;

            string[] files;
            try
            {
                files = Directory.GetFiles(scriptDirectory, "*" + Extension);
            }
            catch (Exception exception)
            {
                library.Warnings.Add(FolderName + " scan failed: " + exception.Message);
                return library;
            }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            // Global files first, then the difficulty-specific ones so the latter override.
            for (int pass = 0; pass < 2; pass++)
            {
                bool globalPass = pass == 0;
                foreach (string file in files)
                {
                    if (!TrySplitName(Path.GetFileName(file), out string fileDifficulty,
                            out string name))
                        continue;
                    bool isGlobal = fileDifficulty.Equals(GlobalDifficulty,
                        StringComparison.OrdinalIgnoreCase);
                    if (globalPass != isGlobal) continue;
                    if (!isGlobal && !fileDifficulty.Equals(difficulty ?? string.Empty,
                            StringComparison.OrdinalIgnoreCase))
                        continue;
                    library.entries[name] = Parse(name, fileDifficulty, file, library.Warnings);
                }
            }
            return library;
        }

        static Entry Parse(string name, string difficulty, string path, List<string> warnings)
        {
            var entry = new Entry { Name = name, Difficulty = difficulty, Path = path };
            try
            {
                entry.Script = CmpfParser.Parse(File.ReadAllText(path), name);
            }
            catch (CmpfException error)
            {
                entry.ErrorType = error.Type;
                entry.ErrorLine = error.Line;
                entry.Error = error.Message;
                warnings.Add(Path.GetFileName(path) + ": " + error.Describe());
            }
            catch (Exception exception)
            {
                entry.ErrorType = "Error";
                entry.ErrorLine = 1;
                entry.Error = exception.Message;
                warnings.Add(Path.GetFileName(path) + ": " + exception.Message);
            }
            return entry;
        }

        /// <summary>Splits <c>[difficulty].[name].vsmpf</c>; both halves must be non-empty.</summary>
        public static bool TrySplitName(string fileName, out string difficulty, out string name)
        {
            difficulty = string.Empty;
            name = string.Empty;
            if (string.IsNullOrEmpty(fileName)) return false;
            if (!fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)) return false;

            string baseName = fileName.Substring(0, fileName.Length - Extension.Length);
            int dot = baseName.IndexOf('.');
            if (dot <= 0 || dot >= baseName.Length - 1) return false;

            difficulty = baseName.Substring(0, dot);
            name = baseName.Substring(dot + 1);
            return true;
        }

        static string ChartDirectory(string chartPath)
        {
            if (string.IsNullOrEmpty(chartPath)) return null;
            try
            {
                if (Directory.Exists(chartPath)) return chartPath;
                string directory = Path.GetDirectoryName(chartPath);
                return string.IsNullOrEmpty(directory) ? null : directory;
            }
            catch
            {
                return null;
            }
        }
    }
}
