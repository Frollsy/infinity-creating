using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace InfinityCreating
{
    /// <summary>
    /// One image declared by a Custom Gimmicks .vsp file. All dimensions use the original
    /// 320x180 logical canvas. Ported from o_sprite_drawer_manager_Create_0.gml.
    /// </summary>
    public sealed class VspImage
    {
        public string Id;
        public string Layer;
        public string AssetPath;
        public bool Animated;
        public int Frames;
        public double LayerPriority;
        public double Priority;
        public int DeclarationOrder;
        public int Lane;
        public int AssetPixelWidth;
        public int AssetPixelHeight;
        public int FramePixelWidth;
        public double Width;
        public double Height;
        public string ImgXTrack;
        public string ImgYTrack;
        public string ImgXTimeTrack;
        public string ImgYTimeTrack;
        public string ImgRotationTrack;
        public string ImgScaleXTrack;
        public string ImgScaleYTrack;
        public string ImgScaleYTimeTrack;
        public string ImgSkewXTrack;
        public string ImgSkewYTrack;
        public string ImgColorTrack;
        public string ImgAlphaTrack;
        public string ImgIndexTrack;
    }

    public readonly struct VspImageSize
    {
        public readonly int Width;
        public readonly int Height;

        public VspImageSize(int width, int height)
        {
            Width = width;
            Height = height;
        }
    }

    /// <summary>
    /// Pure-C# reader for the .vsp sidecar. The original resolves "{difficulty}.vsp" first and
    /// falls back to GLOBAL.vsp; image paths are relative to the chart directory.
    /// </summary>
    public sealed class VspCatalog
    {
        const int MaxImages = 4096;
        const int MaxFrames = 8192;
        const int MaxDimension = 16384;
        const long MaxImageFileBytes = 64L * 1024 * 1024;

        readonly List<VspImage> images = new List<VspImage>();

        public string SourcePath { get; private set; } = string.Empty;
        public string ChartDirectory { get; private set; } = string.Empty;
        public IReadOnlyList<VspImage> Images => images;
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> CompatibilityWarnings = new List<string>();

        public static VspCatalog Empty(string chartDirectory = "")
        {
            return new VspCatalog { ChartDirectory = chartDirectory ?? string.Empty };
        }

        public static VspCatalog LoadForChart(string chartPath)
        {
            if (string.IsNullOrEmpty(chartPath))
                return Empty();

            string directory = Path.GetDirectoryName(chartPath) ?? string.Empty;
            string difficulty = Path.GetFileNameWithoutExtension(chartPath);
            string local = Path.Combine(directory, difficulty + ".vsp");
            if (File.Exists(local))
                return Load(local, directory);

            string global = Path.Combine(directory, "GLOBAL.vsp");
            if (File.Exists(global))
                return Load(global, directory);

            return Empty(directory);
        }

        public static VspCatalog Load(string path, string chartDirectory)
        {
            if (string.IsNullOrEmpty(path))
                return Empty(chartDirectory);
            if (!File.Exists(path))
                throw new FileNotFoundException("VSP file is missing.", path);
            if (new FileInfo(path).Length > 16L * 1024 * 1024)
                throw new InvalidDataException("VSP exceeds 16 MiB: " + path);
            return Parse(File.ReadAllText(path, Encoding.UTF8), path, chartDirectory);
        }

        /// <summary>
        /// Parses source text. <paramref name="sizeReader"/> exists for headless tests; production
        /// loads use the PNG/JPEG header reader so resources are checked before a play session is
        /// committed.
        /// </summary>
        public static VspCatalog Parse(string text, string path, string chartDirectory,
            Func<string, VspImageSize> sizeReader = null)
        {
            var result = new VspCatalog
            {
                SourcePath = path ?? string.Empty,
                ChartDirectory = Path.GetFullPath(
                    chartDirectory ?? Path.GetDirectoryName(path) ?? Directory.GetCurrentDirectory()),
            };
            sizeReader = sizeReader ?? ReadImageSize;

            var layers = new List<LayerDef>();
            var layerByName = new Dictionary<string, LayerDef>(StringComparer.OrdinalIgnoreCase);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string section = string.Empty;
            LayerDef currentLayer = null;
            int order = 0;
            string[] lines = (text ?? string.Empty)
                .Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
                    continue;
                if (line[0] == '#')
                {
                    section = line.Substring(1).Trim();
                    if (!section.Equals("Layer", StringComparison.OrdinalIgnoreCase) &&
                        !section.Equals("Image", StringComparison.OrdinalIgnoreCase))
                    {
                        result.Warnings.Add("VSP line " + (i + 1) + ": unknown section #" + section);
                    }
                    continue;
                }

                string[] args = line.Split(',');
                for (int a = 0; a < args.Length; a++) args[a] = args[a].Trim();

                if (section.Equals("Layer", StringComparison.OrdinalIgnoreCase))
                {
                    if (args.Length != 2 || args[0].Length == 0)
                        throw Error(i, "layer declaration needs name,priority");
                    double priority = ParseNumber(args[1], i);
                    if (Math.Abs(priority) >= 15999.0)
                        priority = Math.Sign(priority) * 15999.0;
                    if (layerByName.ContainsKey(args[0]))
                        throw Error(i, "duplicate layer '" + args[0] + "'");
                    var layer = new LayerDef
                    {
                        Name = args[0],
                        Priority = priority,
                        DeclarationOrder = layers.Count,
                    };
                    layers.Add(layer);
                    layerByName.Add(layer.Name, layer);
                    continue;
                }

                if (!section.Equals("Image", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (line.EndsWith(":", StringComparison.Ordinal))
                {
                    string layerName = line.Substring(0, line.Length - 1).Trim();
                    if (!layerByName.TryGetValue(layerName, out currentLayer))
                        throw Error(i, "undeclared layer '" + layerName + "'");
                    continue;
                }
                if (currentLayer == null)
                    throw Error(i, "image declaration appears before an #Image layer");

                bool animated = args.Length > 0 && args[0].Equals("animated", StringComparison.OrdinalIgnoreCase);
                bool isStatic = args.Length > 0 && args[0].Equals("static", StringComparison.OrdinalIgnoreCase);
                if (!animated && !isStatic)
                    throw Error(i, "expected static or animated image declaration");

                int required = animated ? 5 : 4;
                int maximum = animated ? 8 : 7;
                if (args.Length < required || args.Length > maximum)
                    throw Error(i, "wrong image column count");
                if (args[1].Length == 0)
                    throw Error(i, "empty image ID");
                if (!ids.Add(args[1]))
                    throw Error(i, "duplicate image ID '" + args[1] + "'");
                if (result.images.Count >= MaxImages)
                    throw Error(i, "VSP image limit is " + MaxImages);

                int frames = 1;
                if (animated)
                {
                    double frameValue = ParseNumber(args[4], i);
                    if (frameValue != Math.Truncate(frameValue) ||
                        frameValue < 1 || frameValue > MaxFrames)
                        throw Error(i, "frame count must be an integer in 1.." + MaxFrames);
                    frames = (int)frameValue;
                }

                string assetPath = Path.GetFullPath(
                    args[2].Replace('\\', Path.DirectorySeparatorChar), result.ChartDirectory);
                if (!File.Exists(assetPath))
                    throw Error(i, "missing image '" + assetPath + "'");
                string ext = Path.GetExtension(assetPath);
                if (!ext.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
                    throw Error(i, "unsupported image format '" + ext + "'");

                VspImageSize size;
                try
                {
                    size = sizeReader(assetPath);
                }
                catch (Exception ex)
                {
                    throw Error(i, "cannot read image dimensions: " + ex.Message);
                }
                ValidateAssetSize(size, i);
                if (size.Width % frames != 0)
                    throw Error(i, "animated strip width is not divisible by frame count");

                int optional = animated ? 5 : 4;
                double width = args.Length > optional ? ParseNumber(args[optional], i)
                    : size.Width / (double)frames;
                double height = args.Length > optional + 1 ? ParseNumber(args[optional + 1], i)
                    : size.Height;
                if (width <= 0 || height <= 0 || width > 100000 || height > 100000)
                    throw Error(i, "image width/height must be positive and <= 100000");
                double laneValue = args.Length > optional + 2 ? ParseNumber(args[optional + 2], i) : 0;
                int lane = (int)Math.Round(laneValue, MidpointRounding.AwayFromZero);
                if (lane < 0 || lane > 6)
                    throw Error(i, "lane must be 0..6");

                var image = new VspImage
                {
                    Id = args[1],
                    Layer = currentLayer.Name,
                    AssetPath = assetPath,
                    Animated = animated,
                    Frames = frames,
                    LayerPriority = currentLayer.Priority,
                    Priority = ParseNumber(args[3], i),
                    DeclarationOrder = order++,
                    Lane = lane,
                    AssetPixelWidth = size.Width,
                    AssetPixelHeight = size.Height,
                    FramePixelWidth = size.Width / frames,
                    Width = width,
                    Height = height,
                };
                image.ImgXTrack = "imgx_" + image.Id;
                image.ImgYTrack = "imgy_" + image.Id;
                image.ImgXTimeTrack = "imgxtime_" + image.Id;
                image.ImgYTimeTrack = "imgytime_" + image.Id;
                image.ImgRotationTrack = "imgrot_" + image.Id;
                image.ImgScaleXTrack = "imgscalex_" + image.Id;
                image.ImgScaleYTrack = "imgscaley_" + image.Id;
                image.ImgScaleYTimeTrack = "imgscaleytime_" + image.Id;
                image.ImgSkewXTrack = "imgskewx_" + image.Id;
                image.ImgSkewYTrack = "imgskewy_" + image.Id;
                image.ImgColorTrack = "imgcolrgb_" + image.Id;
                image.ImgAlphaTrack = "imgalp_" + image.Id;
                image.ImgIndexTrack = "imgidx_" + image.Id;
                image.LayerPriority = currentLayer.Priority;
                image.Layer = currentLayer.Name;
                currentLayer.Images.Add(image);
                result.images.Add(image);
            }

            layers.Sort((a, b) =>
            {
                int byPriority = a.Priority.CompareTo(b.Priority);
                return byPriority != 0 ? byPriority : a.DeclarationOrder.CompareTo(b.DeclarationOrder);
            });
            result.images.Clear();
            foreach (var layer in layers)
            {
                layer.Images.Sort((a, b) =>
                {
                    int byPriority = a.Priority.CompareTo(b.Priority);
                    return byPriority != 0 ? byPriority : a.DeclarationOrder.CompareTo(b.DeclarationOrder);
                });
                result.images.AddRange(layer.Images);
            }

            result.AddTimelineDiagnostics();
            return result;
        }

        public static double Default(string kind)
        {
            switch ((kind ?? string.Empty).ToLowerInvariant())
            {
                case "imgx": return 160.0;
                case "imgy": return 90.0;
                case "imgxtime":
                case "imgytime":
                case "imgscaleytime": return VsmTimeline.OriginalFrom;
                case "imgscalex":
                case "imgscaley":
                case "imgalp": return 1.0;
                case "imgcolrgb": return 16777215.0;
                default: return 0.0;
            }
        }

        /// <summary>
        /// True when <paramref name="name"/> is one of the script-visible tracks of a declared
        /// image. Scripts read these through get_mod_val before anything has written them, and the
        /// reference initialises every declared image with exactly these defaults.
        /// </summary>
        public bool TryResolveImageTrack(string name, out double defaultValue)
        {
            defaultValue = 0.0;
            if (!TryImageMod(name, out string kind, out string id)) return false;
            if (Find(id) == null) return false;
            defaultValue = Default(kind);
            return true;
        }

        public static bool TryImageMod(string name, out string kind, out string id)
        {
            kind = string.Empty;
            id = string.Empty;
            if (string.IsNullOrEmpty(name)) return false;
            int split = name.IndexOf('_');
            if (split <= 0 || split == name.Length - 1) return false;
            kind = name.Substring(0, split);
            switch (kind)
            {
                case "imgx":
                case "imgy":
                case "imgxtime":
                case "imgytime":
                case "imgrot":
                case "imgscalex":
                case "imgscaley":
                case "imgscaleytime":
                case "imgskewx":
                case "imgskewy":
                case "imgcolrgb":
                case "imgalp":
                case "imgidx":
                    id = name.Substring(split + 1);
                    return true;
                default:
                    return false;
            }
        }

        public VspImage Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < images.Count; i++)
                if (images[i].Id.Equals(id, StringComparison.OrdinalIgnoreCase))
                    return images[i];
            return null;
        }

        public void AddTimelineDiagnostics(VsmTimeline timeline = null)
        {
            if (timeline == null || timeline.Events == null) return;
            var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in timeline.Events)
            {
                if (e.Proxy != -1 || !TryImageMod(e.Name, out string kind, out string id)) continue;
                if (Find(id) == null) missing.Add(id);
                seen.Add(e.Name);
            }
            foreach (string id in missing)
                AddCompatibilityOnce("VSM references undeclared VSP image ID '" + id + "'.");
        }

        void AddCompatibilityOnce(string warning)
        {
            for (int i = 0; i < CompatibilityWarnings.Count; i++)
                if (CompatibilityWarnings[i] == warning) return;
            CompatibilityWarnings.Add(warning);
        }

        static VspImageSize ReadImageSize(string path)
        {
            var info = new FileInfo(path);
            if (info.Length > MaxImageFileBytes)
                throw new InvalidDataException("image exceeds 64 MiB");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                int b0 = stream.ReadByte(), b1 = stream.ReadByte(), b2 = stream.ReadByte(), b3 = stream.ReadByte();
                if (b0 == 0x89 && b1 == 0x50 && b2 == 0x4e && b3 == 0x47)
                    return ReadPngSize(stream);
                if (b0 == 0xff && b1 == 0xd8)
                    return ReadJpegSize(stream);
            }
            throw new InvalidDataException("unsupported or corrupt PNG/JPEG header");
        }

        static VspImageSize ReadPngSize(Stream stream)
        {
            stream.Position = 16;
            int w = ReadBigEndianInt32(stream);
            int h = ReadBigEndianInt32(stream);
            return new VspImageSize(w, h);
        }

        static int ReadBigEndianInt32(Stream stream)
        {
            int a = stream.ReadByte(), b = stream.ReadByte(), c = stream.ReadByte(), d = stream.ReadByte();
            if (a < 0 || b < 0 || c < 0 || d < 0) throw new EndOfStreamException("truncated PNG header");
            return (a << 24) | (b << 16) | (c << 8) | d;
        }

        static VspImageSize ReadJpegSize(Stream stream)
        {
            stream.Position = 2;
            while (true)
            {
                int value;
                do
                {
                    value = stream.ReadByte();
                    if (value < 0) throw new EndOfStreamException("truncated JPEG header");
                } while (value != 0xff);
                do
                {
                    value = stream.ReadByte();
                    if (value < 0) throw new EndOfStreamException("truncated JPEG marker");
                } while (value == 0xff);

                int marker = value;
                if (marker == 0xd8 || marker == 0xd9 || (marker >= 0xd0 && marker <= 0xd7))
                    continue;
                int hi = stream.ReadByte(), lo = stream.ReadByte();
                if (hi < 0 || lo < 0) throw new EndOfStreamException("truncated JPEG segment");
                int length = (hi << 8) | lo;
                if (length < 2) throw new InvalidDataException("invalid JPEG segment length");

                if ((marker >= 0xc0 && marker <= 0xc3) ||
                    (marker >= 0xc5 && marker <= 0xc7) ||
                    (marker >= 0xc9 && marker <= 0xcb) ||
                    (marker >= 0xcd && marker <= 0xcf))
                {
                    stream.ReadByte(); // sample precision
                    int height = (stream.ReadByte() << 8) | stream.ReadByte();
                    int width = (stream.ReadByte() << 8) | stream.ReadByte();
                    return new VspImageSize(width, height);
                }
                stream.Seek(length - 2, SeekOrigin.Current);
            }
        }

        static void ValidateAssetSize(VspImageSize size, int line)
        {
            if (size.Width < 1 || size.Height < 1 ||
                size.Width > MaxDimension || size.Height > MaxDimension)
                throw Error(line, "image dimensions must be 1.." + MaxDimension);
            if ((long)size.Width * size.Height * 4 > MaxImageFileBytes)
                throw Error(line, "decoded image exceeds 64 MiB");
        }

        static double ParseNumber(string text, int line)
        {
            if (!double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
                throw Error(line, "invalid number '" + text + "'");
            return value;
        }

        static InvalidDataException Error(int line, string message)
            => new InvalidDataException("VSP line " + (line + 1) + ": " + message);

        sealed class LayerDef
        {
            public string Name;
            public double Priority;
            public int DeclarationOrder;
            public readonly List<VspImage> Images = new List<VspImage>();
        }
    }
}
