using System;
using System.IO;
using System.Text;
using InfinityCreating.Play;
using InfinityCreating.Play.Cmpf;
using UnityEditor;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    /// <summary>Compiles every .vsmpf beneath a cmpf folder and checks its whitelist call sites.</summary>
    public static class CmpfCorpusScan
    {
        [MenuItem("Infinity/Creating/Scan CMPF corpus")]
        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int rootOption = Array.IndexOf(args, "-cmpfScanRoot");
            if (rootOption >= args.Length - 1)
                throw new ArgumentException("-cmpfScanRoot requires a directory");
            string root = Path.GetFullPath(rootOption >= 0 ? args[rootOption + 1] : ChartLibrary.DefaultRoot);
            Debug.Log(Scan(root));
        }

        static string Scan(string root)
        {
            var report = new StringBuilder();
            var functions = new CmpfScriptHost(new ModValueStore()).Functions;
            string[] files = Directory.GetFiles(root, "*" + CmpfScriptLibrary.Extension,
                SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);

            int scanned = 0, failed = 0;
            foreach (string file in files)
            {
                string relative = Path.GetRelativePath(root, file);
                string[] parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (Array.FindIndex(parts, part => part.Equals(CmpfScriptLibrary.FolderName,
                        StringComparison.OrdinalIgnoreCase)) < 0)
                    continue;

                scanned++;
                try
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    CmpfScriptLibrary.TrySplitName(Path.GetFileName(file), out _, out string scriptName);
                    CmpfScript script = CmpfParser.Parse(File.ReadAllText(file),
                        scriptName.Length == 0 ? name : scriptName);
                    CmpfInterpreter.ValidateCalls(script, functions);
                }
                catch (CmpfException error)
                {
                    failed++;
                    report.AppendLine($"{relative}:{error.Line} [{error.Type}] {error.Message}");
                }
                catch (IOException error)
                {
                    failed++;
                    report.AppendLine($"{relative} [IOError] {error.Message}");
                }
                catch (UnauthorizedAccessException error)
                {
                    failed++;
                    report.AppendLine($"{relative} [IOError] {error.Message}");
                }
            }
            report.Append($"CMPF corpus root={root} scanned={scanned} passed={scanned - failed} failed={failed}");
            return report.ToString();
        }
    }
}
