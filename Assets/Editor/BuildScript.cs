using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    public static class BuildScript
    {
        /// <summary>Builds a standalone Windows player into Build/InfinityCreating.exe.</summary>
        public static void Build()
        {
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Build");
            Directory.CreateDirectory(outDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = Path.Combine(outDir, "InfinityCreating.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
                CopyContent(outDir);
            Debug.Log($"[Infinity/Creating] build {summary.result} size={summary.totalSize} errors={summary.totalErrors} -> {options.locationPathName}");
        }

        static void CopyContent(string outDir)
        {
            string source = Path.Combine(Directory.GetCurrentDirectory(), "Content");
            string destination = Path.Combine(outDir, "Content");
            RemoveObsoleteDirectory(Path.Combine(destination, "Legacy"));
            CopyDirectory(Path.Combine(source, "Play"), Path.Combine(destination, "Play"));
            CopyDirectory(Path.Combine(source, "Fonts"), Path.Combine(destination, "Fonts"));
            foreach (string file in new[] { "Note 1.ogg", "Note 2.ogg" })
                File.Copy(Path.Combine(Directory.GetCurrentDirectory(), "hitsound", file),
                    Path.Combine(destination, "Play", file), true);
        }

        static void RemoveObsoleteDirectory(string directory)
        {
            if (!Directory.Exists(directory)) return;
            foreach (string file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
                File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(directory, true);
        }

        static void CopyDirectory(string source, string destination)
        {
            if (!Directory.Exists(source))
                throw new DirectoryNotFoundException(
                    $"External content directory is required for a runnable build: {source}");
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string relative = Path.GetRelativePath(source, file);
                string target = Path.Combine(destination, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target) ?? destination);
                if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
                File.Copy(file, target, true);
            }
        }
    }
}
