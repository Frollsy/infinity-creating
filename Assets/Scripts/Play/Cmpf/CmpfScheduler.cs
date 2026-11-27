using System;
using System.Collections.Generic;

namespace InfinityCreating.Play.Cmpf
{
    public enum CmpfTriggerPhase
    {
        Start = 0,
        End = 1,
    }

    /// <summary>
    /// One callback-gimmick firing requested by a script (call_callback_mod). The chart layers
    /// consume these when they support being driven from a script.
    /// </summary>
    public readonly struct CmpfTrigger
    {
        public CmpfTrigger(string name, CmpfTriggerPhase phase, double timeMs, double durationMs,
            double val1, double val2)
        {
            Name = name ?? string.Empty;
            Phase = phase;
            TimeMs = timeMs;
            DurationMs = durationMs;
            Val1 = val1;
            Val2 = val2;
        }

        public readonly string Name;
        public readonly CmpfTriggerPhase Phase;
        public readonly double TimeMs;
        public readonly double DurationMs;
        public readonly double Val1;
        public readonly double Val2;
    }

    /// <summary>
    /// Time-driven queue for the writes and tweens a script schedules.
    ///
    /// <para>A script tween writes its eased value every frame while it runs, which is why the host
    /// ticks this before the mpf scripts execute: the script layer keeps the last word, exactly
    /// like a tween created by the chart itself.</para>
    /// </summary>
    public sealed class CmpfScheduler
    {
        sealed class PlannedWrite
        {
            public double AtMs;
            public string Name;
            public double Value;
            public int Proxy;
        }

        sealed class ScriptTween
        {
            public string Name;
            public int Proxy;
            public double StartMs;
            public double DurationMs;
            public string Easing;
            public double From;
            public double To;
        }

        readonly List<PlannedWrite> writes = new List<PlannedWrite>();
        readonly List<ScriptTween> tweens = new List<ScriptTween>();
        readonly List<CmpfTrigger> armed = new List<CmpfTrigger>();
        readonly List<CmpfTrigger> fired = new List<CmpfTrigger>();

        /// <summary>Scheduled writes that have not reached their time yet.</summary>
        public int PlannedWriteCount => writes.Count;

        /// <summary>Tweens that have not passed their end yet.</summary>
        public int ActiveTweenCount => tweens.Count;

        /// <summary>Triggers waiting to be collected by the chart layers.</summary>
        public int FiredTriggerCount => fired.Count;

        public void Clear()
        {
            writes.Clear();
            tweens.Clear();
            armed.Clear();
            fired.Clear();
        }

        public void ScheduleWrite(double atMs, string name, double value, int proxy)
        {
            if (!double.IsFinite(atMs) || string.IsNullOrEmpty(name)) return;
            writes.Add(new PlannedWrite { AtMs = atMs, Name = name, Value = value, Proxy = proxy });
        }

        public void ScheduleTween(double startMs, double durationMs, string easing, string name,
            double from, double to, int proxy)
        {
            if (!double.IsFinite(startMs) || string.IsNullOrEmpty(name)) return;
            if (!double.IsFinite(durationMs) || durationMs < 0) durationMs = 0;
            tweens.Add(new ScriptTween
            {
                Name = name,
                Proxy = proxy,
                StartMs = startMs,
                DurationMs = durationMs,
                Easing = string.IsNullOrEmpty(easing) ? "linear" : easing,
                From = from,
                To = to,
            });
        }

        public void ScheduleTrigger(CmpfTrigger trigger)
        {
            armed.Add(trigger);
        }

        /// <summary>
        /// Applies everything that is due at <paramref name="timeMs"/>. Writes land in the store, so
        /// the next reader sees them without any extra plumbing.
        /// </summary>
        public void Update(double timeMs, ModValueStore store)
        {
            if (store == null || !double.IsFinite(timeMs)) return;

            for (int i = tweens.Count - 1; i >= 0; i--)
            {
                ScriptTween tween = tweens[i];
                if (timeMs < tween.StartMs) continue;

                double progress = tween.DurationMs <= 0
                    ? 1.0
                    : (timeMs - tween.StartMs) / tween.DurationMs;
                if (progress >= 1.0)
                {
                    store.Write(tween.Name, tween.To, tween.Proxy);
                    tweens.RemoveAt(i);
                    continue;
                }
                double eased = ModEasing.Eval(tween.Easing, progress);
                store.Write(tween.Name, tween.From + (tween.To - tween.From) * eased,
                    tween.Proxy);
            }

            for (int i = writes.Count - 1; i >= 0; i--)
            {
                PlannedWrite write = writes[i];
                if (timeMs < write.AtMs) continue;
                store.Write(write.Name, write.Value, write.Proxy);
                writes.RemoveAt(i);
            }

            for (int i = armed.Count - 1; i >= 0; i--)
            {
                CmpfTrigger trigger = armed[i];
                if (timeMs < trigger.TimeMs) continue;
                fired.Add(trigger);
                armed.RemoveAt(i);
            }
        }

        public bool TryTakeTrigger(out CmpfTrigger trigger)
        {
            if (fired.Count == 0)
            {
                trigger = default;
                return false;
            }
            trigger = fired[0];
            fired.RemoveAt(0);
            return true;
        }
    }
}
