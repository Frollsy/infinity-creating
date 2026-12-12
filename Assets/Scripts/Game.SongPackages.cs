using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using InfinityCreating.App;
using UnityEngine;

namespace InfinityCreating
{
    public sealed partial class Game
    {
        sealed class PackageImportBatch
        {
            public int NewSongs;
            public bool PackMetadataAdded;
            public string FirstFolder;
            public readonly List<string> Errors = new List<string>();
        }

        Task<PackageImportBatch> songPackageImport;
        bool selectedSongPackage;
        bool scanPackagesAgain;
        string packageNotice;

        void ScanPortableSongPackages()
        {
            if (songPackageImport != null)
            {
                scanPackagesAgain = true;
                return;
            }
            if (!Directory.Exists(PortableCharts)) return;

            try
            {
                string[] packages = Directory.EnumerateFiles(PortableCharts)
                    .Where(SongPackage.IsPackagePath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
                if (packages.Length > 0) BeginPackageImport(packages, false);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                ReportPackageError("读取 Charts 曲包失败：" + error.Message);
            }
        }

        void ImportSongPackage()
        {
            if (songPackageImport != null) return;
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("选择曲包", PortableCharts, "zip,vsp");
#elif UNITY_STANDALONE_WIN
            string path = EditorFilePicker.Open("选择曲包", "i/c 曲包\0*.zip;*.vsp\0\0");
#else
            string path = null;
#endif
            if (!string.IsNullOrEmpty(path)) BeginPackageImport(new[] { path }, true);
        }

        void BeginPackageImport(string[] packages, bool selected)
        {
            string charts = PortableCharts;
            selectedSongPackage = selected;
            songPackageImport = Task.Run(() =>
            {
                var batch = new PackageImportBatch();
                foreach (string path in packages)
                {
                    try
                    {
                        var result = SongPackage.Import(path, charts);
                        batch.NewSongs += result.Songs;
                        batch.PackMetadataAdded |= result.PackMetadataAdded;
                        batch.FirstFolder ??= result.Folder;
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                        error is InvalidDataException || error is NotSupportedException || error is ArgumentException)
                    {
                        string reason = error is UnauthorizedAccessException
                            ? "无法访问曲包或写入 Charts 目录。"
                            : error.Message;
                        batch.Errors.Add(Path.GetFileName(path) + "：" + reason);
                    }
                }
                return batch;
            });
        }

        void TickSongPackages()
        {
            // Extraction can finish during play or editing. Apply the new library from a menu.
            if (app.State != AppState.MainMenu && app.State != AppState.SongSelect) return;
            if (songPackageImport != null && songPackageImport.IsCompleted)
            {
                var task = songPackageImport;
                songPackageImport = null;
                try { FinishPackageImport(task.GetAwaiter().GetResult()); }
                catch (Exception error) { ReportPackageError("读取曲包失败：" + error.Message); }
                if (scanPackagesAgain)
                {
                    scanPackagesAgain = false;
                    ScanPortableSongPackages();
                }
            }
            if (app.State == AppState.SongSelect && packageNotice != null)
            {
                songSelectView.ShowNotice(packageNotice);
                packageNotice = null;
            }
        }

        void FinishPackageImport(PackageImportBatch batch)
        {
            foreach (string error in batch.Errors)
                Debug.LogWarning("[Infinity/Creating] 曲包 " + error);
            string problem = batch.Errors.Count == 0 ? null : batch.Errors[0];
            if (batch.NewSongs == 0 && !batch.PackMetadataAdded && !(selectedSongPackage && batch.FirstFolder != null))
            {
                if (problem != null) packageNotice = "读取曲包失败 · " + problem;
                return;
            }

            if (!RefreshChartLibrary(false))
            {
                packageNotice = app.LastError;
                return;
            }
            if (selectedSongPackage)
            {
                for (int i = 0; i < app.Songs.Count; i++)
                {
                    string folder = app.Songs[i].FolderRel;
                    if (!folder.Equals(batch.FirstFolder, StringComparison.OrdinalIgnoreCase) &&
                        !folder.StartsWith(batch.FirstFolder + "/", StringComparison.OrdinalIgnoreCase)) continue;
                    app.SelectSong(i);
                    songSelectView.RevealImportedSong(app.Songs[i].Pack);
                    break;
                }
            }
            packageNotice = batch.NewSongs > 0 ? $"已导入 {batch.NewSongs} 首曲目" :
                batch.PackMetadataAdded ? "已更新曲包分类" : "曲包已在曲库中";
            if (problem != null) packageNotice += $" · {batch.Errors.Count} 个曲包读取失败，{problem}";
            Debug.Log("[Infinity/Creating] " + packageNotice);
        }

        void ReportPackageError(string message)
        {
            packageNotice = message;
            Debug.LogWarning("[Infinity/Creating] " + message);
        }
    }
}
