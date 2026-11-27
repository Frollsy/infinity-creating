using System;

namespace InfinityCreating.Play
{
    public static class GimmickEndBlip
    {
        public const float WidthScale = 10f;
        const double CloseDurationMs = 1000;

        /// <summary>
        /// Height scale of the closing curtain, or false when nothing is running. The spawn and
        /// destroy times come from the chart and from script triggers; the later of the two wins,
        /// so a script can start the effect on a chart that never writes the gimmick itself.
        /// </summary>
        public static bool TrySample(VsmTimeline timeline, double timeMs, out float heightScale,
            double scriptSpawnMs = double.NegativeInfinity,
            double scriptDestroyMs = double.NegativeInfinity)
        {
            heightScale = 0f;
            if (!double.IsFinite(timeMs) ||
                !string.Equals(timeline?.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase))
                return false;

            double spawnMs = Math.Max(scriptSpawnMs, LatestStart(timeline, "sg_endblip", timeMs));
            double destroyMs = Math.Max(scriptDestroyMs,
                LatestStart(timeline, "sg_endblip_destroy", timeMs));
            if (!double.IsFinite(spawnMs) || destroyMs >= spawnMs) return false;

            double progress = (timeMs - spawnMs) / CloseDurationMs;
            heightScale = (float)(10.0 * (1.0 - ModEasing.Eval("outExpo", progress)));
            return true;
        }

        static double LatestStart(VsmTimeline timeline, string name, double timeMs)
        {
            var spawn = Latest(timeline, name, timeMs);
            return spawn == null ? double.NegativeInfinity : spawn.StartMs;
        }

        static VsmEvent Latest(VsmTimeline timeline, string name, double timeMs)
        {
            var plain = timeline.LatestEventAt(name, timeMs);
            var callback = timeline.LatestEventAt("!" + name, timeMs);
            return IsLater(callback, plain) ? callback : plain;
        }

        static bool IsLater(VsmEvent candidate, VsmEvent other)
            => candidate != null && (other == null || candidate.StartMs > other.StartMs ||
                (candidate.StartMs == other.StartMs && candidate.Order > other.Order));
    }
}
