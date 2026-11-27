using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// The five screen-cover variables are consumed by a single Custom Gimmicks Draw-GUI
    /// handler. They are independent alphas, not a single tween state.
    /// </summary>
    public readonly struct GimmickScreenCoverState
    {
        public readonly float WhiteFlash;
        public readonly float Static;
        public readonly float OutsideCover;
        public readonly float TrackCover;
        public readonly float FullCover;
        public readonly int StaticFrame;

        public bool HasVisibleEffect
            => WhiteFlash > 0.0001f || Static > 0.0001f
               || OutsideCover > 0.0001f || TrackCover > 0.0001f
               || FullCover > 0.0001f;

        public GimmickScreenCoverState(float whiteFlash, float noise, float outsideCover,
            float trackCover, float fullCover, int staticFrame)
        {
            WhiteFlash = ClampAlpha(whiteFlash);
            Static = ClampAlpha(noise);
            OutsideCover = ClampAlpha(outsideCover);
            TrackCover = ClampAlpha(trackCover);
            FullCover = ClampAlpha(fullCover);
            StaticFrame = ((staticFrame % 4) + 4) % 4;
        }

        static float ClampAlpha(float value)
            => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
    }

    public static class GimmickScreenCover
    {
        // o_csm_screen_cover_handler draws the 1280x720 cover masks at scale 0.25.
        public const int SourceWidth = 1280;
        public const int SourceHeight = 720;
        public const float DrawScale = 0.25f;
        public const int StaticTileWidth = 64;
        public const int StaticTileHeight = 64;
        public const float StaticScaleX = 2.5f;
        public const float StaticScaleY = 1.40625f;

        // cover1 is the full-screen mask and deliberately maps to sp_cover4_0.
        public const string Cover1Asset = "Play/sp_cover4_0";
        public const string Cover2Asset = "Play/sp_cover2_0";
        public const string Cover3Asset = "Play/sp_cover3_0";
        public const string WhiteFlashAsset = "Play/sp_opt_bgwhite_0";

        public static GimmickScreenCoverState Sample(
            VsmTimeline timeline, double timeMs, double beat, ModValueStore store = null)
        {
            if (timeline == null)
                return default;
            return new GimmickScreenCoverState(
                (float)ModRead.At(store, timeline, "wflash", timeMs, 0.0),
                (float)ModRead.At(store, timeline, "static", timeMs, 0.0),
                (float)ModRead.At(store, timeline, "cover2", timeMs, 0.0),
                (float)ModRead.At(store, timeline, "cover3", timeMs, 0.0),
                (float)ModRead.At(store, timeline, "cover1", timeMs, 0.0),
                StaticFrameAt(beat));
        }

        public static int StaticFrameAt(double beat)
        {
            if (!double.IsFinite(beat))
                return 0;
            long frame = (long)Math.Floor(beat * 16.0);
            return (int)(((frame % 4) + 4) % 4);
        }
    }
}
