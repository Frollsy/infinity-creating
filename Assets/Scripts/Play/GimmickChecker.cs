using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Sampling rules for the Angelstar checker overlay. The original object keeps an opaque
    /// 320x180 surface and only regenerates it while angelstar_checker_set is being written.
    /// </summary>
    public static class GimmickChecker
    {
        public const int Columns = 32;
        public const int Rows = 18;
        public const int CellSize = 10;
        public const int SurfaceWidth = Columns * CellSize;
        public const int SurfaceHeight = Rows * CellSize;
        public const int InitialFrame = 2;
        public const int RandomFrameCount = 3;

        public static float Alpha(VsmTimeline timeline, double timeMs,
            ModValueStore store = null)
            => Mathf.Clamp01((float)ModRead.At(store, timeline,
                "angelstar_checker_alpha", timeMs, 0.0));

        /// <summary>
        /// The original compares the mode variable with exact integer literals. During a tween it
        /// therefore keeps its current depth until an endpoint reaches 0, 1 or 2.
        /// </summary>
        public static bool TryResolveMode(double value, out int mode)
        {
            double rounded = Math.Round(value);
            if (Math.Abs(value - rounded) > 0.000001)
            {
                mode = -1;
                return false;
            }
            mode = (int)rounded;
            return mode >= 0 && mode <= 2;
        }

        public static int PriorityForMode(int mode)
        {
            switch (mode)
            {
                case 1: return View.RenderPriority.AngelstarMode1;
                case 2: return View.RenderPriority.AngelstarMode2;
                default: return View.RenderPriority.AngelstarMode0;
            }
        }

        /// <summary>
        /// A positive-duration set event is consumed every rendered frame, matching the original
        /// Draw event writing the variable back to zero. A settled value of one is not a refresh.
        /// Zero-duration events are caught once by their start crossing between two frames.
        /// </summary>
        public static bool ShouldRefresh(VsmTimeline timeline, double previousMs, double timeMs)
        {
            if (timeline == null || !double.IsFinite(timeMs)) return false;
            const string name = "angelstar_checker_set";
            if (!double.IsFinite(previousMs)) previousMs = double.NegativeInfinity;
            if (timeMs <= previousMs) return false;
            if (timeline.ValueAt(name, timeMs, 0.0) <= 0.0) return false;
            if (timeline.HasActiveEventAt(name, timeMs)) return true;
            return timeline.HasEventStartBetween(name, previousMs, timeMs);
        }
    }
}
