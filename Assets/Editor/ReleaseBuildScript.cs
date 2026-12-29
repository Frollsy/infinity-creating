using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    public static class ReleaseBuildScript
    {
        const string Version = App.BuildInfo.Version;
        static string FolderName => "InfinityCreating-" + Version + "-win64";

        [MenuItem("Infinity/Creating/Build Windows Release")]
        public static void BuildRelease()
        {
            string root = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Build"));
            string work = Path.Combine(Path.GetTempPath(), "ic-release-" + Guid.NewGuid().ToString("N"));
            string stage = Path.Combine(work, FolderName);
            string archive = Path.Combine(root, FolderName + ".zip");
            string pendingArchive = archive + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string hashFile = Path.Combine(root, "SHA256SUMS.txt");
            Directory.CreateDirectory(root);
            try
            {
                Directory.CreateDirectory(stage);
                PlayerSettings.bundleVersion = Version;
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/Main.unity" },
                    locationPathName = Path.Combine(stage, "InfinityCreating.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None,
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                    throw new InvalidOperationException("Release build failed: " + report.summary.result);

                foreach (string pdb in Directory.GetFiles(stage, "*.pdb", SearchOption.AllDirectories))
                    File.Delete(pdb);
                File.Delete(Path.Combine(stage, "InfinityCreating_Data", "StreamingAssets", "oracle.tsv"));

                string playContent = Path.Combine(stage, "Content", "Play");
                Directory.CreateDirectory(playContent);
                string hitSample = Path.Combine("Content", "Play", "editor-hit.wav");
                if (File.Exists(hitSample))
                    File.Copy(hitSample, Path.Combine(playContent, "editor-hit.wav"));
                foreach (string hitSoundFile in new[] { "Note 1.ogg", "Note 2.ogg" })
                    File.Copy(Path.Combine("hitsound", hitSoundFile),
                        Path.Combine(playContent, hitSoundFile), true);

                string charts = Path.Combine(stage, "Charts");
                Directory.CreateDirectory(charts);
                File.WriteAllText(Path.Combine(charts, "README.txt"),
                    "Place one folder per song here. Each song folder must directly contain its chart files.\n" +
                    "Charts authored for Infinity/Creating use .icc; the original's .vsc is still read, and\n" +
                    ".icc wins when both describe the same difficulty. The Steam Custom Songs library is\n" +
                    "merged with this folder.\n" +
                    "Use F5 or the in-game Refresh Library button after changing this folder.\n",
                    new UTF8Encoding(false));
                File.Copy("RELEASE-README.md", Path.Combine(stage, "README.md"));
                File.Copy("LICENSE", Path.Combine(stage, "LICENSE"));
                File.Copy("NOTICE.md", Path.Combine(stage, "NOTICE.md"));
                File.Copy("THIRD_PARTY_NOTICES.txt", Path.Combine(stage, "THIRD_PARTY_NOTICES.txt"));
                string docs = Path.Combine(stage, "docs");
                Directory.CreateDirectory(docs);
                File.Copy("docs/GIMMICK-EDITOR.md", Path.Combine(docs, "GIMMICK-EDITOR.md"));
                File.Copy("docs/RELEASE-" + Version + ".md", Path.Combine(docs, "RELEASE-" + Version + ".md"));
                File.Copy("docs/VSC-TIMINGGROUP.md",
                    Path.Combine(docs, "VSC-TIMINGGROUP.md"));
                File.Copy("docs/VSC-TIMINGGROUP-SPEC.md",
                    Path.Combine(docs, "VSC-TIMINGGROUP-SPEC.md"));
                File.Copy("docs/VSC-WIDE-BUMPER.md",
                    Path.Combine(docs, "VSC-WIDE-BUMPER.md"));
                ZipFile.CreateFromDirectory(stage, pendingArchive,
                    System.IO.Compression.CompressionLevel.Optimal, true);
                string hash = Hash(pendingArchive);
                if (File.Exists(archive)) File.Replace(pendingArchive, archive, null);
                else File.Move(pendingArchive, archive);
                UpdateChecksums(hashFile, Path.GetFileName(archive), hash);
                Debug.Log($"[Infinity/Creating] release {Version} built errors={report.summary.totalErrors}: {archive}");
            }
            finally
            {
                if (File.Exists(pendingArchive)) File.Delete(pendingArchive);
                if (Directory.Exists(work)) Directory.Delete(work, true);
            }
        }

        static void UpdateChecksums(string path, string archiveName, string hash)
        {
            var entries = new System.Collections.Generic.SortedDictionary<string, string>(
                StringComparer.Ordinal);
            if (File.Exists(path))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    int split = line.IndexOf("  ", StringComparison.Ordinal);
                    if (split == 64) entries[line.Substring(split + 2)] = line.Substring(0, split);
                }
            }
            entries[archiveName] = hash;
            var text = new StringBuilder();
            foreach (var entry in entries)
                text.Append(entry.Value).Append("  ").Append(entry.Key).Append('\n');
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
        }

        static string Hash(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
