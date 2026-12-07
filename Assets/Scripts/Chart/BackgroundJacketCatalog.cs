using System;
using System.Collections.Generic;
using System.IO;

namespace InfinityCreating
{
    public enum BackgroundJacketKind
    {
        Default,
        Builtin,
        Custom,
    }

    public readonly struct BackgroundJacketSelection
    {
        public BackgroundJacketSelection(BackgroundJacketKind kind, int id, string path, string builtin)
        {
            Kind = kind;
            Id = id;
            Path = path;
            Builtin = builtin;
        }

        public readonly BackgroundJacketKind Kind;
        public readonly int Id;
        public readonly string Path;
        public readonly string Builtin;
    }

    /// <summary>
    /// Resolves the image used by o_csm_jacket. The 12 plaudite slots and custom jacket[id]
    /// wrapping rules follow Custom Gimmicks 1.14.2 exactly.
    /// </summary>
    public sealed class BackgroundJacketCatalog
    {
        static readonly string[] PlauditeNames =
        {
            "transparent", "pyromania", "valor", "unraveling", "supernova", "libertia",
            "stopmotion", "convergence", "red", "plaudite", "astellion",
        };

        readonly SortedDictionary<int, string> custom = new SortedDictionary<int, string>();
        public readonly List<string> Warnings = new List<string>();

        public string Mode { get; private set; } = "plaudite";
        public string DefaultJacketPath { get; private set; }
        public int CustomArrayLength { get; private set; } = 1;

        /// <summary>All chart-local jacket images, with the default image first.</summary>
        public IEnumerable<string> JacketPaths
        {
            get
            {
                if (!string.IsNullOrEmpty(DefaultJacketPath))
                    yield return DefaultJacketPath;
                foreach (string path in custom.Values)
                    yield return path;
            }
        }

        public static BackgroundJacketCatalog Load(SongEntry song, string difficulty)
        {
            var catalog = new BackgroundJacketCatalog();
            if (song == null) return catalog;

            // a merged song can live in both the portable Charts folder and the Steam library;
            // the first folder that carries the file wins
            var folders = FoldersOf(song);
            catalog.DefaultJacketPath = song.JacketPath;
            string config = FirstExisting(folders, (difficulty ?? string.Empty) + "_cgmk_config.json")
                            ?? FirstExisting(folders, "cgmk_config.json");
            string mode = config == null ? null : ChartLibrary.ReadJsonString(config, "JACKET_MANAGE_MODE");
            if (!string.IsNullOrEmpty(mode))
                catalog.Mode = mode.Trim().ToLowerInvariant();
            if (catalog.Mode != "custom" && catalog.Mode != "plaudite")
            {
                catalog.Warnings.Add("Unknown JACKET_MANAGE_MODE '" + mode + "', using plaudite");
                catalog.Mode = "plaudite";
            }

            if (catalog.Mode == "custom")
            {
                int maxId = 0;
                foreach (string directory in folders)
                {
                    foreach (string path in Directory.GetFiles(directory))
                    {
                        string extension = Path.GetExtension(path);
                        if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
                            !extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                            !extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                            continue;
                        string stem = Path.GetFileNameWithoutExtension(path);
                        if (!stem.StartsWith("jacket[", StringComparison.OrdinalIgnoreCase)) continue;
                        string idText = stem.Substring("jacket[".Length);
                        if (!int.TryParse(idText, out int id) || id < 0) continue;
                        maxId = Math.Max(maxId, id);
                        if (!catalog.custom.ContainsKey(id))
                            catalog.custom[id] = path;
                    }
                }
                catalog.CustomArrayLength = Math.Max(1, maxId + 1);
            }
            return catalog;
        }

        static List<string> FoldersOf(SongEntry song)
        {
            if (song.Folders.Count > 0) return song.Folders;
            var fallback = new List<string>(1);
            string combined = Path.Combine(song.Root ?? string.Empty, song.FolderRel ?? string.Empty);
            if (!string.IsNullOrEmpty(combined)) fallback.Add(combined);
            return fallback;
        }

        static string FirstExisting(List<string> folders, string fileName)
        {
            foreach (string folder in folders)
            {
                string candidate = Path.Combine(folder, fileName);
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        public BackgroundJacketSelection Resolve(VsmTimeline timeline, double timeMs,
            Play.ModValueStore store = null)
        {
            if (Mode == "custom")
            {
                double raw = Play.ModRead.At(store, timeline, "custom_jacket", timeMs, 0);
                int id = Normalize(raw, CustomArrayLength);
                if (id == 0) return Default(0);
                return custom.TryGetValue(id, out string path)
                    ? new BackgroundJacketSelection(BackgroundJacketKind.Custom, id, path, null)
                    : Default(id);
            }

            double plaudite = Play.ModRead.At(store, timeline, "plaudite_jacket", timeMs, 11);
            int slot = Normalize(plaudite, 12);
            if (slot == 11) return Default(11);
            return new BackgroundJacketSelection(BackgroundJacketKind.Builtin, slot, null, PlauditeNames[slot]);
        }

        BackgroundJacketSelection Default(int id)
        {
            return new BackgroundJacketSelection(BackgroundJacketKind.Default, id,
                DefaultJacketPath, null);
        }

        static int Normalize(double value, int length)
        {
            if (length <= 0) return 0;
            if (value < 0) return length - 1;
            if (!double.IsFinite(value)) return 0;
            double wrapped = Math.Ceiling(value) % length;
            return (int)wrapped;
        }
    }
}
