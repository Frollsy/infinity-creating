using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    /// <summary>One evaluated legacy proxy instance for the current frame.</summary>
    public sealed class GimmickProxySnapshot
    {
        public int Index;
        public GimmickCrop Crop;
        public GimmickTransform Transform;
        public GimmickMask Mask;
        public bool Renderable;
    }

    /// <summary>
    /// Pure evaluator for the legacy proxy fields. Proxy values are separate from cc/note tracks;
    /// `_` resolution and defaults are prepared by VsmTimeline before this sampler runs.
    /// </summary>
    public static class GimmickProxySampler
    {
        public static IReadOnlyList<GimmickProxySnapshot> Sample(VsmTimeline timeline,
            double timeMs, bool custom, bool newTrapezoidCalculation = false,
            ModValueStore store = null)
        {
            if (timeline == null || timeline.ProxyCount <= 0)
                return Array.Empty<GimmickProxySnapshot>();
            var result = new GimmickProxySnapshot[timeline.ProxyCount];
            SampleInto(timeline, timeMs, custom, result, newTrapezoidCalculation, store);
            return result;
        }

        /// <summary>
        /// Refills a per-chart proxy pool. Returns the number of valid entries at the start of
        /// <paramref name="result"/>.
        /// </summary>
        public static int SampleInto(VsmTimeline timeline, double timeMs, bool custom,
            GimmickProxySnapshot[] result, bool newTrapezoidCalculation = false,
            ModValueStore store = null)
        {
            if (timeline == null || timeline.ProxyCount <= 0 ||
                result == null || result.Length == 0)
                return 0;
            int count = Math.Min(timeline.ProxyCount, result.Length);
            double rotationDirection = ModRead.At(store, timeline, "rotdir", timeMs, 1.0);
            for (int proxy = 0; proxy < count; proxy++)
            {
                // Every proxy field goes through the store first so a script write with an
                // explicit proxy index shadows the timeline field of that proxy only.
                double M(string name) => ModRead.AtProxy(store, timeline, name, timeMs,
                    VsmProxyDefaults.Value(name), proxy);

                double scale = M("przm") * M("przmb") * M("przmc");
                double sx = scale * M("przx") * Math.Cos(M("prrx") * Math.PI / 180.0);
                double sy = scale * M("przy") * Math.Cos(M("prry") * Math.PI / 180.0);
                double x = M("prx") + M("prxb") + M("prxc") + M("prxd");
                double y = M("pry") + M("pryb") + M("pryc") + M("pryd");
                double angle = (M("prrz") + M("prrzb")) * rotationDirection;
                double alpha = M("pra");
                double depth = ProxyStage.ClampDepth(M("prz"));
                var crop = GimmickCrop.FromMods(M("prcl"), M("prcr"), M("shxa"),
                    M("prct"), M("prcb"));
                var transform = new GimmickTransform
                {
                    OffsetX = (float)x,
                    OffsetY = (float)y,
                    Depth = (float)depth,
                    ScaleX = (float)sx,
                    ScaleY = (float)sy,
                    RotationDeg = (float)angle,
                    SkewX = (float)M("prsx"),
                    SkewY = custom ? (float)M("prsy") : 0f,
                    TrapezoidX = custom ? (float)M("prtrX") : 0f,
                    TrapezoidY = custom ? (float)M("prtrY") : 0f,
                    TrapezoidUsesAngles = custom && newTrapezoidCalculation,
                    TrapezoidDistance = custom && newTrapezoidCalculation ? (float)M("prtrD") : 320f,
                    Alpha = (float)alpha,
                    WaveAmpX = (float)M("shxa"),
                    WaveAmpY = (float)M("shya"),
                    WaveSpeedX = (float)M("shxs"),
                    WaveSpeedY = (float)M("shys"),
                    WavePeriodX = (float)M("shxp"),
                    WavePeriodY = (float)M("shyp"),
                    ClipTop = (float)M("shct"),
                    ClipBottom = (float)M("shcb"),
                    ClipLeft = (float)M("shcl"),
                    ClipRight = (float)M("shcr"),
                    FeatherTop = (float)M("shft"),
                    FeatherBottom = (float)M("shfb"),
                    FeatherLeft = (float)M("shfl"),
                    FeatherRight = (float)M("shfr"),
                };
                bool finite = Finite(x) && Finite(y) && Finite(depth) && Finite(sx) && Finite(sy)
                    && Finite(angle) && Finite(alpha) && Finite(crop.Left) && Finite(crop.Right)
                    && Finite(crop.Top) && Finite(crop.Bottom);
                var snapshot = result[proxy] ??= new GimmickProxySnapshot();
                snapshot.Index = proxy;
                snapshot.Crop = crop;
                snapshot.Transform = transform;
                snapshot.Mask = new GimmickMask(
                    transform.ClipLeft, transform.ClipRight,
                    transform.ClipTop, transform.ClipBottom,
                    transform.FeatherLeft, transform.FeatherRight,
                    transform.FeatherTop, transform.FeatherBottom);
                snapshot.Renderable = finite && alpha > 0.0
                    && Math.Abs(sx) > 0.0001 && Math.Abs(sy) > 0.0001
                    && crop.AbsWidth > 0f && crop.Height > 0f;
            }
            GimmickMpfSampler.Apply(timeline, timeMs, result, count, store);
            return count;
        }

        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>Factory defaults from obj_gimmick_proxy_Create_0.gml.</summary>
    static class VsmProxyDefaults
    {
        /// <summary>
        /// True for the fields obj_gimmick_proxy create initialises, i.e. the ones a script may
        /// read through get_mod_val even when the chart never touches them.
        /// </summary>
        public static bool Known(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (string.Equals(name, "prtrD", StringComparison.OrdinalIgnoreCase)) return true;
            switch (name)
            {
                case "przm":
                case "przmb":
                case "przmc":
                case "przx":
                case "przy":
                case "prz":
                case "prct":
                case "prcl":
                case "prcr":
                case "shxs":
                case "shys":
                case "shxp":
                case "shyp":
                    return true;
                default:
                    return false;
            }
        }

        public static double Value(string name)
        {
            if (string.Equals(name, "prtrD", StringComparison.OrdinalIgnoreCase))
                return 320.0;
            switch (name ?? string.Empty)
            {
                case "przm":
                case "przmb":
                case "przmc":
                case "przx":
                case "przy": return 1.0;
                case "prct": return 0.08;
                case "prcl":
                case "prcr": return 0.35;
                case "shxs":
                case "shys": return 0.2;
                case "shxp":
                case "shyp": return 10.0;
                default: return 0.0;
            }
        }
    }
}
