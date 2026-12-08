using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// IC extension: a depth axis for the legacy proxy slices.
    ///
    /// <para>The reference cuts slices out of an already-rendered frame and draws them with 2D
    /// matrices, so every slice lives on one plane. <c>prz</c> gives a slice a distance from that
    /// plane; the composite then applies the matching perspective scale about the canvas centre
    /// (160, 90), which is what a camera at <see cref="CameraDistance"/> would do for a quad at that
    /// depth. Slices are drawn far-to-near so a nearer slice covers a farther one.</para>
    ///
    /// <para>Depth 0 is the identity — the scale is exactly 1 and slices keep the reference order,
    /// so charts that never write <c>prz</c> render bit-identically.</para>
    /// </summary>
    public static class ProxyStage
    {
        /// <summary>Logical distance from the viewer to the composite plane, in 320x180 pixels.</summary>
        public const double CameraDistance = 720.0;

        /// <summary>Farthest slice: half the camera distance, so the scale floor is 0.5.</summary>
        public const double MaxDepth = CameraDistance * 0.5;

        /// <summary>Closest slice: a quarter of the camera distance, so the scale ceiling is 4/3.</summary>
        public const double MinDepth = -CameraDistance * 0.25;

        /// <summary>Centre of the 320x180 composite, the projection axis.</summary>
        public const double CenterX = 160.0;
        public const double CenterY = 90.0;

        /// <summary>Clamps a depth into the supported range; NaN/Infinity collapse to 0.</summary>
        public static double ClampDepth(double depth)
        {
            if (!double.IsFinite(depth)) return 0.0;
            if (depth < MinDepth) return MinDepth;
            if (depth > MaxDepth) return MaxDepth;
            return depth;
        }

        /// <summary>
        /// Perspective scale for a slice at <paramref name="depth"/>: 1 at depth 0, smaller as the
        /// slice goes away, larger as it approaches.
        /// </summary>
        public static double DepthScale(double depth)
            => CameraDistance / (CameraDistance + ClampDepth(depth));

        /// <summary>
        /// Draw order for slices with the given depths: farthest first; equal depths fall back to
        /// the reference order (highest index first, so proxy 0 is drawn last and stays on top).
        /// </summary>
        public static int[] DepthOrder(float[] depths, int count)
        {
            if (depths == null || count <= 0) return Array.Empty<int>();
            count = Math.Min(count, depths.Length);
            var order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;

            // Insertion sort: the proxy count is small (<= 32) and stable by construction.
            for (int i = 1; i < count; i++)
            {
                int value = order[i];
                float key = depths[value];
                int j = i - 1;
                while (j >= 0)
                {
                    float other = depths[order[j]];
                    bool swap = other < key;            // farther (larger depth) first
                    if (!swap && other == key && order[j] < value)
                        swap = true;                    // same depth: keep the incoming order
                    if (!swap) break;
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = value;
            }
            return order;
        }

        /// <summary>True when any slice is off the composite plane, i.e. order/scale matter.</summary>
        public static bool AnyDepth(float[] depths, int count)
        {
            if (depths == null) return false;
            count = Math.Min(count, depths.Length);
            for (int i = 0; i < count; i++)
                if (depths[i] != 0f) return true;
            return false;
        }
    }
}
