using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// The horizontal/vertical window a gimmick proxy takes out of the rendered frame, in the
    /// game's 320x180 pixel space (see docs/GIMMICK.md §11.11).
    ///
    /// Defaults to the lane strip, which deliberately <b>excludes</b> the side UI; widening it to
    /// the full screen makes the UI part of the slice, so it moves with the proxy.
    /// </summary>
    public struct GimmickCrop
    {
        /// <summary>The original's "this side was not set" sentinel for prcl / prcr.</summary>
        public const double UnsetSentinel = 0.35;

        public float Left;
        public float Top;
        public float Right;
        public float Bottom;

        /// <summary>Signed source width exactly as written by prcl/prcr.</summary>
        public float Width => Right - Left;
        public float AbsWidth => Math.Abs(Width);
        public float Height => Bottom - Top;
        public float SourceLeft => Math.Min(Left, Right);
        public float SourceRight => Math.Max(Left, Right);

        /// <summary>True when the window reaches past the lane strip, i.e. it will carry the side UI.</summary>
        public bool IncludesUi => SourceLeft < 113f || SourceRight > 208f;

        /// <summary>
        /// Destination start after normalizing a signed source rectangle. The original surface
        /// draw presents the sampled region upright, so no extra mirror is applied.
        /// </summary>
        public float DestinationLeft(float originLeft)
        {
            float anchor = Left - originLeft;
            return Math.Min(anchor, anchor + Width);
        }

        /// <summary>The lane strip: 4 lanes plus the wave margin, 0..165 vertically.</summary>
        public static GimmickCrop LaneStrip(double waveAmpX)
        {
            float left = (float)(113.0 - waveAmpX);
            return new GimmickCrop
            {
                Left = left,
                Top = 0f,
                Right = (float)(left + 95.0 + 2.0 * waveAmpX),
                Bottom = 165f,
            };
        }

        /// <summary>
        /// Reproduces <c>obj_base_gimmick_Draw_64</c>: start from the lane strip, then — if either
        /// prcl or prcr was written — use both values as-is. The unset edge keeps its 0.35
        /// sentinel, so setting only prcl intentionally produces a negative source width.
        /// </summary>
        public static GimmickCrop FromMods(double prcl, double prcr, double waveAmpX = 0.0,
            double clipTop = 0.08, double clipBottom = 0.0)
        {
            var crop = LaneStrip(waveAmpX);

            if (prcl != UnsetSentinel || prcr != UnsetSentinel)
            {
                crop.Left = (float)prcl;
                crop.Right = (float)prcr;
            }

            // prct / prcb are 0..1 fractions of the screen height, and are only applied when changed
            if (clipTop != 0.08 || clipBottom != 0.0)
            {
                crop.Top = (float)(180.0 * clipBottom - 1.0);
                crop.Bottom = (float)(180.0 - Math.Ceiling(180.0 * clipTop));
            }

            return crop;
        }

        public override string ToString() => $"crop[{Left:0.#},{Top:0.#} - {Right:0.#},{Bottom:0.#}]";
    }

    /// <summary>
    /// Per-proxy transform, mirroring the fields of <c>obj_gimmick_proxy</c> that we need.
    /// The mod layer resolves the multi-channel fields (prx+prxb+prxc+prxd, przm*przmb*...) before
    /// handing a value in; this struct stores the final numbers.
    /// </summary>
    public struct GimmickTransform
    {
        /// <summary>Offset from the playfield centre (160, 82) in the 320x180 space.</summary>
        public float OffsetX;
        public float OffsetY;
        /// <summary>
        /// IC extension (<c>prz</c>): distance from the composite plane in the 320x180 space.
        /// Positive pushes the slice away from the viewer (smaller), negative pulls it closer.
        /// 0 keeps the slice coplanar, i.e. exactly the pre-extension rendering.
        /// </summary>
        public float Depth;
        public float ScaleX;
        public float ScaleY;
        public float RotationDeg;
        public float SkewX;
        public float SkewY;
        public float TrapezoidX;
        public float TrapezoidY;
        public float TrapezoidDistance;
        public bool TrapezoidUsesAngles;
        public float Alpha;

        /// <summary>Sine shader: amplitude in pixels, period in pixels of the source quad.</summary>
        public float WaveAmpX;
        public float WaveAmpY;
        public float WaveSpeedX;
        public float WaveSpeedY;
        public float WavePeriodX;
        public float WavePeriodY;

        /// <summary>Edge clip in uv 0..1 plus feather width (0 = hard edge).</summary>
        public float ClipTop, ClipBottom, ClipLeft, ClipRight;
        public float FeatherTop, FeatherBottom, FeatherLeft, FeatherRight;

        public static GimmickTransform Identity => new GimmickTransform
        {
            ScaleX = 1f,
            ScaleY = 1f,
            Alpha = 1f,
            WaveSpeedX = 0.2f,
            WaveSpeedY = 0.2f,
            WavePeriodX = 10f,
            WavePeriodY = 10f,
        };
    }
}
