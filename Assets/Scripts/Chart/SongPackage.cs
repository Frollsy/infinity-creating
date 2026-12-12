using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace InfinityCreating
{
    /// <summary>Installs ZIP-based .vsp or .zip song packs as editable folders in Charts.</summary>
    public static class SongPackage
    {
        const string Marker = ".ic-song-package";
        const int MaxEntries = 20000;
        const long MaxBytes = 8L * 1024 * 1024 * 1024;
        static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

        public readonly struct Result
        {
            public readonly string Folder;
            public readonly int Songs;
            public readonly bool PackMetadataAdded;

            public Result(string folder, int songs, bool packMetadataAdded = false)
            {
                Folder = folder;
                Songs = songs;
                PackMetadataAdded = packMetadataAdded;
            }
        }

        public static bool IsPackagePath(string path)
        {
            string extension = Path.GetExtension(path);
            return Names.Equals(extension, ".vsp") || Names.Equals(extension, ".zip");
        }

        public static Result Import(string package, string chartsRoot)
        {
            if (!IsPackagePath(package)) throw new InvalidDataException("曲包须为 .zip 或 ZIP 格式的 .vsp。");
            string root = Path.GetFullPath(chartsRoot);
            Directory.CreateDirectory(root);
            using var stream = File.OpenRead(package);
            if (stream.ReadByte() != 'P' || stream.ReadByte() != 'K')
                throw new InvalidDataException("无法读取 ZIP 曲包。若是文本 .vsp 图片声明，请把它放进对应曲目目录。");
            stream.Position = 0;
            using var sha = SHA256.Create();
            string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            stream.Position = 0;

            string previous = Directory.EnumerateDirectories(root).FirstOrDefault(dir => HasMarker(dir, hash));
            if (previous != null && File.Exists(Path.Combine(previous, SongPackInfo.FileName)))
                return new Result(Path.GetFileName(previous), 0);

            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, false, SongPackageZipEncoding.Instance);
            var files = ReadFileIndex(zip);
            string[] roots = FindSongs(files.Keys);
            if (roots.Length == 0)
            {
                if (files.Keys.Any(path => Names.Equals(Path.GetFileName(path), "vs-chart.json") ||
                    Names.Equals(Path.GetFileName(path), "chart.json")))
                    throw new InvalidDataException("这是制谱工程包，请先从制谱器导出 .vsc。");
                throw new InvalidDataException("曲包里没有 .icc 或 .vsc 谱面。");
            }
            var manifest = FindPackManifest(files, roots);
            if (previous != null)
            {
                bool added = manifest != null && RestorePackManifest(previous, manifest);
                return new Result(Path.GetFileName(previous), 0, added);
            }
            var songs = NameSongFolders(roots, manifest != null);

            string name = FolderName(Path.GetFileNameWithoutExtension(package), "Imported Song");
            // Sibling staging directory keeps partial imports out of the chart scanner.
            string stage = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + ".import-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(stage);
            try
            {
                Func<string, bool> isSong = songs.ContainsKey;
                var buffer = new byte[81920];
                if (manifest != null)
                    Extract(manifest, Path.Combine(stage, SongPackInfo.FileName), buffer);
                foreach (var file in files)
                {
                    string song = FindSongFolder(file.Key, isSong);
                    if (song == null) continue;
                    string relative = song.Length == 0 ? file.Key : file.Key.Substring(song.Length + 1);
                    if (Names.Equals(relative, Marker))
                        throw new InvalidDataException("曲包含有保留文件名。");
                    string destination = Path.Combine(stage, songs[song], relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    Extract(file.Value, destination, buffer);
                }

                File.WriteAllText(Path.Combine(stage, Marker), hash);
                for (int suffix = 1; ; suffix++)
                {
                    string folder = suffix == 1 ? name : $"{name} ({suffix})";
                    string destination = Path.Combine(root, folder);
                    if (Directory.Exists(destination) || File.Exists(destination)) continue;
                    try
                    {
                        Publish(stage, destination);
                        return new Result(folder, songs.Count);
                    }
                    catch (Exception error) when ((error is IOException || error is UnauthorizedAccessException) &&
                        (Directory.Exists(destination) || File.Exists(destination)))
                    {
                        // Another import can claim a folder between the existence check and move.
                        if (HasMarker(destination, hash)) return new Result(folder, 0);
                    }
                }
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }

        static void Publish(string stage, string destination)
        {
            for (int delay = 50; ; delay *= 2)
            {
                try { Directory.Move(stage, destination); return; }
                catch (Exception error) when ((error is IOException || error is UnauthorizedAccessException) &&
                    delay <= 200 && !Directory.Exists(destination) && !File.Exists(destination))
                {
                    // Windows can briefly hold a new file open while inspecting it.
                    Thread.Sleep(delay);
                }
            }
        }

        static bool HasMarker(string directory, string hash)
        {
            try
            {
                string path = Path.Combine(directory, Marker);
                return File.Exists(path) && new FileInfo(path).Length <= 128 && File.ReadAllText(path) == hash;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static bool IsImportedDirectory(string directory) => File.Exists(Path.Combine(directory, Marker));

        static bool RestorePackManifest(string directory, ZipArchiveEntry manifest)
        {
            // Older imports omitted the pack manifest. Recover it without moving any charts.
            string path = Path.Combine(directory, SongPackInfo.FileName);
            string stage = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                Extract(manifest, stage, new byte[81920]);
                File.Move(stage, path);
                return true;
            }
            catch (IOException) when (File.Exists(path)) { return false; }
            finally { File.Delete(stage); }
        }

        static Dictionary<string, ZipArchiveEntry> ReadFileIndex(ZipArchive zip)
        {
            if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("曲包文件数量过多。");
            var files = new Dictionary<string, ZipArchiveEntry>(Names);
            long total = 0;
            foreach (var entry in zip.Entries)
            {
                string path = entry.FullName.Replace('\\', '/');
                bool directory = path.EndsWith("/", StringComparison.Ordinal);
                if (directory) path = path.Substring(0, path.Length - 1);
                string[] parts = path.Split('/');
                if (parts.Any(part => !IsSafeName(part)) || (entry.ExternalAttributes >> 16 & 0xf000) == 0xa000)
                    throw new InvalidDataException("曲包包含无效路径或链接：" + entry.FullName);
                if (directory || parts.Any(part => Names.Equals(part, "__MACOSX")) ||
                    parts[parts.Length - 1] == ".DS_Store") continue;
                if (entry.Length < 0 || entry.Length > MaxBytes - total)
                    throw new InvalidDataException("曲包解压后超过 8 GiB。");
                total += entry.Length;
                if (!files.TryAdd(path, entry))
                    throw new InvalidDataException("曲包内有重名文件：" + path);
            }
            return files;
        }

        static string[] FindSongs(IEnumerable<string> paths)
        {
            var candidates = new HashSet<string>(paths.Where(ChartLibrary.IsChartFile).Select(Parent), Names);
            Func<string, bool> isSong = candidates.Contains;
            // A chart below a song folder is a resource of that song, not a second song.
            return candidates.Where(path => path.Length == 0 ||
                FindSongFolder(path, isSong) == null).OrderBy(path => path, Names).ToArray();
        }

        static ZipArchiveEntry FindPackManifest(Dictionary<string, ZipArchiveEntry> files, string[] songs)
        {
            if (songs[0].Length == 0) return null;
            for (string dir = Parent(songs[0]); ; dir = Parent(dir))
            {
                string prefix = dir.Length == 0 ? "" : dir + "/";
                if (files.TryGetValue(prefix + SongPackInfo.FileName, out var manifest) &&
                    songs.All(song => song.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                    return manifest;
                if (dir.Length == 0) return null;
            }
        }

        static Dictionary<string, string> NameSongFolders(string[] roots, bool hasManifest)
        {
            var result = new Dictionary<string, string>(Names);
            var used = new HashSet<string>(Names);
            foreach (string path in roots)
            {
                if (roots.Length == 1 && !hasManifest) { result.Add(path, ""); continue; }
                string name = FolderName(Path.GetFileName(path), "Song");
                string unique = name;
                for (int suffix = 2; !used.Add(unique); suffix++) unique = $"{name} ({suffix})";
                result.Add(path, unique);
            }
            return result;
        }

        static string FindSongFolder(string path, Func<string, bool> isSong)
        {
            for (string dir = Parent(path); ; dir = Parent(dir))
            {
                if (isSong(dir)) return dir;
                if (dir.Length == 0) return null;
            }
        }

        static string Parent(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash < 0 ? "" : path.Substring(0, slash);
        }

        static string FolderName(string name, string fallback)
        {
            string trimmed = name.Trim().TrimEnd('.');
            if (trimmed.Length > 90) trimmed = trimmed.Substring(0, 90).TrimEnd(' ', '.');
            return IsSafeName(trimmed) ? trimmed : fallback;
        }

        static bool IsSafeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.EndsWith(" ", StringComparison.Ordinal) ||
                name.EndsWith(".", StringComparison.Ordinal)) return false;
            foreach (char c in name)
                if (c < 32 || "<>:\\\"/|?*".IndexOf(c) >= 0) return false;
            string stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (stem is "CON" or "PRN" or "AUX" or "NUL") return false;
            return !(stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                stem.StartsWith("LPT", StringComparison.Ordinal)) && "0123456789¹²³".Contains(stem[3]));
        }

        static void Extract(ZipArchiveEntry entry, string destination, byte[] buffer)
        {
            using var input = entry.Open();
            using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
            long remaining = entry.Length;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                remaining -= read;
                if (remaining < 0) throw new InvalidDataException("曲包文件大小与目录不符。");
                output.Write(buffer, 0, read);
            }
            if (remaining != 0) throw new InvalidDataException("曲包文件不完整。");
        }
    }
}
