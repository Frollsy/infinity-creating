using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Immutable per-frame values for one .vsp image. Coordinates remain in GameMaker's
    /// 320x180 space (Y grows downward), matching o_csm_sprite_drawer_Draw_0.gml.
    /// </summary>
    public sealed class ImageMotionSnapshot
    {
        public VspImage Image { get; private set; }
        public double X { get; private set; }
        public double Y { get; private set; }
        public double Rotation { get; private set; }
        public double Width { get; private set; }
        public double Height { get; private set; }
        public double FramePixelWidth { get; private set; }
        public double FramePixelHeight { get; private set; }
        public double SkewX { get; private set; }
        public double SkewY { get; private set; }
        public double Alpha { get; private set; }
        public byte Red { get; private set; }
        public byte Green { get; private set; }
        public byte Blue { get; private set; }
        public int FrameIndex { get; private set; }
        public int LayerPriority =>
            (int)Math.Round(Image.LayerPriority, MidpointRounding.AwayFromZero);
        public int Order => Image.DeclarationOrder;

        public static ImageMotionSnapshot Create(VspImage image, double x, double y,
            double rotation, double width, double height, double frameWidth, double frameHeight,
            double skewX, double skewY, int frame, double alpha, int rgb)
        {
            var snapshot = new ImageMotionSnapshot();
            snapshot.Set(image, x, y, rotation, width, height, frameWidth, frameHeight,
                skewX, skewY, frame, alpha, rgb);
            return snapshot;
        }

        internal void Set(VspImage image, double x, double y, double rotation,
            double width, double height, double frameWidth, double frameHeight,
            double skewX, double skewY, int frame, double alpha, int rgb)
        {
            int color = Math.Max(0, Math.Min(16777215, (int)Math.Round((double)rgb)));
            Image = image;
            X = x;
            Y = y;
            Rotation = rotation;
            Width = width;
            Height = height;
            FramePixelWidth = frameWidth;
            FramePixelHeight = frameHeight;
            SkewX = skewX;
            SkewY = skewY;
            Alpha = alpha;
            Red = (byte)((color >> 16) & 0xff);
            Green = (byte)((color >> 8) & 0xff);
            Blue = (byte)(color & 0xff);
            FrameIndex = frame;
        }
    }

    /// <summary>
    /// Deterministic .vsp sampler. This mirrors the layer-scoped accumulator variables in
    /// o_csm_sprite_drawer_Draw_0.gml: imgxtime/imgytime/imgscaleytime are not reset per image.
    /// </summary>
    public static class ImageMotionSampler
    {
        public static IReadOnlyList<ImageMotionSnapshot> Sample(VsmTimeline timeline,
            VspCatalog catalog, NoteMotionSnapshot noteMotion, double visualTimeMs,
            ModValueStore store = null)
        {
            if (catalog == null || catalog.Images.Count == 0 || noteMotion == null ||
                !double.IsFinite(visualTimeMs))
                return Array.Empty<ImageMotionSnapshot>();
            var buffer = new ImageMotionSnapshot[catalog.Images.Count];
            int count = SampleInto(timeline, catalog, noteMotion, visualTimeMs, buffer, store);
            var result = new List<ImageMotionSnapshot>(count);
            for (int i = 0; i < count; i++)
                result.Add(buffer[i]);
            return result;
        }

        /// <summary>
        /// Samples into a per-chart snapshot pool. The returned count is the used prefix of
        /// <paramref name="result"/>; unused entries remain owned by the caller for reuse.
        /// </summary>
        public static int SampleInto(VsmTimeline timeline, VspCatalog catalog,
            NoteMotionSnapshot noteMotion, double visualTimeMs, ImageMotionSnapshot[] result,
            ModValueStore store = null)
        {
            if (catalog == null || catalog.Images.Count == 0 || noteMotion == null ||
                !double.IsFinite(visualTimeMs) || result == null || result.Length == 0)
                return 0;

            int count = 0;
            string layer = null;
            double xtimeMoved = 0.0;
            double ytimeMoved = 0.0;
            double timeScaled = 1.0;

            for (int i = 0; i < catalog.Images.Count; i++)
            {
                var image = catalog.Images[i];
                if (!string.Equals(layer, image.Layer, StringComparison.Ordinal))
                {
                    layer = image.Layer;
                    xtimeMoved = 0.0;
                    ytimeMoved = 0.0;
                    timeScaled = 1.0;
                }

                double Value(string track, double fallback)
                    => ModRead.At(store, timeline, track, visualTimeMs, fallback);

                double alpha = Value(image.ImgAlphaTrack, 1.0);
                if (!double.IsFinite(alpha) || alpha <= 0.0) continue;

                double ytime = Value(image.ImgYTimeTrack, VsmTimeline.OriginalFrom);
                if (ytime != VsmTimeline.OriginalFrom)
                    ytimeMoved = noteMotion.Y(ytime, image.Lane);

                double xtime = Value(image.ImgXTimeTrack, VsmTimeline.OriginalFrom);
                if (xtime != VsmTimeline.OriginalFrom)
                    xtimeMoved = noteMotion.X(xtime, image.Lane);

                double scaleytime = Value(image.ImgScaleYTimeTrack, VsmTimeline.OriginalFrom);
                if (scaleytime != VsmTimeline.OriginalFrom)
                {
                    double posO = noteMotion.Y(0.0, image.Lane);
                    double posEnd = noteMotion.Y(scaleytime, image.Lane);
                    // Preserve the original precedence: posEnd - posO / image.Height.
                    timeScaled = posEnd - posO / image.Height;
                }

                double imgx = Value(image.ImgXTrack, 160.0);
                double imgy = Value(image.ImgYTrack, 90.0);
                double rotation = Value(image.ImgRotationTrack, 0.0);
                double scalex = Value(image.ImgScaleXTrack, 1.0);
                double scaley = Value(image.ImgScaleYTrack, 1.0);
                double skewx = Value(image.ImgSkewXTrack, 0.0);
                double skewy = Value(image.ImgSkewYTrack, 0.0);
                double rgb = Value(image.ImgColorTrack, 16777215.0);
                double width = image.Width * scalex;
                double height = image.Height * scaley * timeScaled;
                int frame = 0;
                if (image.Animated)
                {
                    double rawFrame = Math.Round(Value(image.ImgIndexTrack, 0.0),
                        MidpointRounding.AwayFromZero);
                    if (!double.IsFinite(rawFrame) || rawFrame < 0) rawFrame = 0;
                    frame = (int)(rawFrame % image.Frames);
                }

                double x = imgx + xtimeMoved;
                double y = imgy + ytimeMoved;
                if (!Finite(x) || !Finite(y) || !Finite(rotation) || !Finite(width) ||
                    !Finite(height) || !Finite(skewx) || !Finite(skewy) || !Finite(rgb))
                    continue;

                if (count >= result.Length) break;
                var snapshot = result[count] ??= new ImageMotionSnapshot();
                snapshot.Set(image, x, y, rotation, width, height,
                    image.FramePixelWidth, image.AssetPixelHeight,
                    skewx, skewy, frame, alpha, (int)rgb);
                count++;
            }
            return count;
        }

        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
