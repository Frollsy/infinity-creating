using System;

namespace InfinityCreating.Play
{
    /// <summary>One callback crossing for the Custom Gimmicks jumpto_beat mod.</summary>
    public readonly struct JumptoBeatRequest
    {
        public JumptoBeatRequest(double triggerMs, double targetMs, int sourceLine)
        {
            TriggerMs = triggerMs;
            TargetMs = targetMs;
            SourceLine = sourceLine;
        }

        public readonly double TriggerMs;
        public readonly double TargetMs;
        public readonly int SourceLine;
    }

    /// <summary>
    /// Custom Gimmicks jumpto_beat. value1 is ignored; value2 is the destination beat and is
    /// converted through the chart's BPM map exactly like TimeFromBPMListAndBeat.
    /// </summary>
    public static class JumptoBeatGimmick
    {
        public const string EventName = "jumpto_beat";

        public static bool IsEvent(VsmEvent e)
            => e != null && e.Proxy == -1 &&
               string.Equals(e.Name, EventName, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Returns the last jump whose callback start was crossed by this update. Selecting the
        /// last event preserves source order when several jumps are crossed in one slow frame.
        /// </summary>
        public static bool TryFindCrossing(VsmTimeline timeline,
            double afterMs, double throughMs, out JumptoBeatRequest request)
        {
            request = default;
            if (timeline == null || !double.IsFinite(afterMs) ||
                !double.IsFinite(throughMs) || throughMs <= afterMs)
                return false;

            bool found = false;
            for (int i = 0; i < timeline.Events.Count; i++)
            {
                VsmEvent e = timeline.Events[i];
                if (e.StartMs > throughMs) break;
                if (e.StartMs <= afterMs || !IsEvent(e)) continue;
                if (e.To == VsmTimeline.OriginalFrom || !double.IsFinite(e.To))
                    continue;

                double targetMs = timeline.TimeAtBeat(e.To);
                if (!double.IsFinite(targetMs)) continue;
                request = new JumptoBeatRequest(e.StartMs, targetMs, e.SourceLine);
                found = true;
            }
            return found;
        }
    }
}
