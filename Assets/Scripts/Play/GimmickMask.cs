using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// The original proxy shader's full-canvas mask. Left/top are inner offsets from 0;
    /// right/bottom are inward widths from the opposite edge. Coordinates use the game's
    /// 320x180, Y-down normalized surface space rather than the proxy crop's local UV.
    /// </summary>
    public readonly struct GimmickMask
    {
        const float MinFeather = 0.0001f;

        public readonly float Left;
        public readonly float Right;
        public readonly float Top;
        public readonly float Bottom;
        public readonly float FeatherLeft;
        public readonly float FeatherRight;
        public readonly float FeatherTop;
        public readonly float FeatherBottom;

        public GimmickMask(float left, float right, float top, float bottom,
            float featherLeft, float featherRight, float featherTop, float featherBottom)
        {
            Left = left;
            Right = right;
            Top = top;
            Bottom = bottom;
            FeatherLeft = featherLeft;
            FeatherRight = featherRight;
            FeatherTop = featherTop;
            FeatherBottom = featherBottom;
        }

        /// <summary>Evaluates the shader formula at normalized X/Y in top-down surface space.</summary>
        public float AlphaAt(float x, float y)
        {
            return Ramp(x - Left, FeatherLeft)
                * Ramp(1f - Right - x, FeatherRight)
                * Ramp(y - Top, FeatherTop)
                * Ramp(1f - Bottom - y, FeatherBottom);
        }

        static float Ramp(float distance, float feather)
            => Math.Clamp(distance / Math.Max(feather, MinFeather), 0f, 1f);
    }
}
