using System;

namespace InfinityCreating.Play
{
    public static class GimmickEndBlip
    {
        public const float WidthScale = 10f;
        const double CloseDurationMs = 1000;

        public static bool TrySample(VsmTimeline timeline, double timeMs, out float heightScale)
        {
            heightScale = 0f;
            if (!double.IsFinite(timeMs) ||
                !string.Equals(timeline?.ObjectName, "obj_custom_gimmick", StringComparison.OrdinalIgnoreCase))
                return false;

            var spawn = Latest(timeline, "sg_endblip", timeMs);
            if (spawn == null || IsLater(Latest(timeline, "sg_endblip_destroy", timeMs), spawn))
                return false;

            double progress = (timeMs - spawn.StartMs) / CloseDurationMs;
            heightScale = (float)(10.0 * (1.0 - ModEasing.Eval("outExpo", progress)));
            return true;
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
