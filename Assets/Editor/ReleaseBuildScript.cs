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
        const string FolderName = "InfinityCreating-beta0.0.1-win64";

        [MenuItem("Infinity/Creating/Build Beta 0.0.1")]
        public static void BuildBeta001()
        {
            string root = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Release"));
            string stage = Path.Combine(root, FolderName);
            string archive = Path.Combine(root, FolderName + ".zip");
            string hashFile = Path.Combine(root, "SHA256SUMS.txt");

            if (Directory.Exists(stage)) Directory.Delete(stage, true);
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
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Beta build failed: " + report.summary.result);

            foreach (string pdb in Directory.GetFiles(stage, "*.pdb", SearchOption.AllDirectories))
                File.Delete(pdb);

            string charts = Path.Combine(stage, "Charts");
            Directory.CreateDirectory(charts);
            File.WriteAllText(Path.Combine(charts, "README.txt"),
                "Place one folder per song here. Each song folder must directly contain its .vsc files.\n" +
                "Use F5 or the in-game Refresh Library button after changing this folder.\n",
                new UTF8Encoding(false));
            File.Copy(Path.Combine(Directory.GetCurrentDirectory(), "RELEASE-README.txt"),
                Path.Combine(stage, "README.txt"), true);
            File.Copy(Path.Combine(Directory.GetCurrentDirectory(), "THIRD_PARTY_NOTICES.txt"),
                Path.Combine(stage, "THIRD_PARTY_NOTICES.txt"), true);

            if (File.Exists(archive)) File.Delete(archive);
            ZipFile.CreateFromDirectory(stage, archive,
                System.IO.Compression.CompressionLevel.Optimal, true);
            string hash = Hash(archive);
            File.WriteAllText(hashFile, hash + "  " + Path.GetFileName(archive) + Environment.NewLine,
                new UTF8Encoding(false));
            Debug.Log($"[Infinity/Creating] beta {Version} built: {archive}");
        }

        static string Hash(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
