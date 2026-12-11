using System;
using System.Collections.Generic;
using System.IO;

namespace InfinityCreating.App
{
    /// <summary>
    /// Builds the ordered list of song roots the library scans. Pure data + filesystem probing so
    /// the ordering rules are testable without Unity.
    ///
    /// <para>Order decides ties: earlier roots win when the same difficulty exists twice, and an
    /// <c>.icc</c> still beats a <c>.vsc</c> from a later root (see <see cref="ChartLibrary.Scan(IReadOnlyList{string})"/>).
    /// The list is: the portable <c>Charts/</c> next to the executable, the one next to its parent
    /// (running from a build folder), the player's own folders, the configured library, then every
    /// library found through Steam's VDF.</para>
    /// </summary>
    public static class ChartRoots
    {
        public static List<string> Build(string baseDir, IReadOnlyList<string> extraFolders,
            string configured, IReadOnlyList<string> detectedFolders)
        {
            var roots = new List<string>(8);
            string root = string.IsNullOrWhiteSpace(baseDir)
                ? Directory.GetCurrentDirectory()
                : Path.GetFullPath(baseDir);

            Add(roots, Path.Combine(root, "Charts"));
            Add(roots, Path.Combine(Path.GetFullPath(Path.Combine(root, "..")), "Charts"));

            if (extraFolders != null)
                for (int i = 0; i < extraFolders.Count; i++)
                    Add(roots, Clean(extraFolders[i]));

            Add(roots, Clean(configured));

            if (detectedFolders != null)
                for (int i = 0; i < detectedFolders.Count; i++)
                    Add(roots, Clean(detectedFolders[i]));
            return roots;
        }

        /// <summary>Trims whitespace and the quotes Windows "copy as path" adds.</summary>
        public static string Clean(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string text = path.Trim();
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
                text = text.Substring(1, text.Length - 2).Trim();
            return text;
        }

        static void Add(List<string> roots, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string full;
            try
            {
                full = Path.GetFullPath(path);
            }
            catch (Exception)
            {
                return;
            }
            if (!Directory.Exists(full)) return;
            for (int i = 0; i < roots.Count; i++)
                if (string.Equals(roots[i], full, StringComparison.OrdinalIgnoreCase)) return;
            roots.Add(full);
        }
    }
}
