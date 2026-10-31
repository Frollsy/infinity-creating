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
        public bool Renderable;
    }

    /// <summary>
    /// Pure evaluator for the legacy proxy fields. Proxy values are separate from cc/note tracks;
    /// `_` resolution and defaults are prepared by VsmTimeline before this sampler runs.
    /// </summary>
    public static class GimmickProxySampler
    {
        public static IReadOnlyList<GimmickProxySnapshot> Sample(VsmTimeline timeline,
            double timeMs, bool custom)
        {
            if (timeline == null || timeline.ProxyCount <= 0)
                return Array.Empty<GimmickProxySnapshot>();

            var result = new GimmickProxySnapshot[timeline.ProxyCount];
            double rotationDirection = timeline.ValueAt("rotdir", timeMs, 1.0);
            for (int proxy = 0; proxy < result.Length; proxy++)
            {
                double M(string name) => timeline.ProxyValueAt(name, timeMs,
                    VsmProxyDefaults.Value(name), proxy);

                double scale = M("przm") * M("przmb") * M("przmc");
                double sx = scale * M("przx") * Math.Cos(M("prrx") * Math.PI / 180.0);
                double sy = scale * M("przy") * Math.Cos(M("prry") * Math.PI / 180.0);
                double x = M("prx") + M("prxb") + M("prxc") + M("prxd");
                double y = M("pry") + M("pryb") + M("pryc") + M("pryd");
                double angle = (M("prrz") + M("prrzb")) * rotationDirection;
                double alpha = M("pra");
                var crop = GimmickCrop.FromMods(M("prcl"), M("prcr"), M("shxa"),
                    M("prct"), M("prcb"));
                var transform = new GimmickTransform
                {
                    OffsetX = (float)x,
                    OffsetY = (float)y,
                    ScaleX = (float)sx,
                    ScaleY = (float)sy,
                    RotationDeg = (float)angle,
                    SkewX = (float)M("prsx"),
                    SkewY = custom ? (float)M("prsy") : 0f,
                    Alpha = (float)alpha,
                    WaveAmpX = (float)M("shxa"),
                    WaveAmpY = (float)M("shya"),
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
                bool finite = Finite(x) && Finite(y) && Finite(sx) && Finite(sy)
                    && Finite(angle) && Finite(alpha) && Finite(crop.Left) && Finite(crop.Right)
                    && Finite(crop.Top) && Finite(crop.Bottom);
                result[proxy] = new GimmickProxySnapshot
                {
                    Index = proxy,
                    Crop = crop,
                    Transform = transform,
                    Renderable = finite && alpha > 0.0 && crop.Width > 0f && crop.Height > 0f,
                };
            }
            return result;
        }

        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>Factory defaults from obj_gimmick_proxy_Create_0.gml.</summary>
    static class VsmProxyDefaults
    {
        public static double Value(string name)
        {
            switch ((name ?? string.Empty).ToLowerInvariant())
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
