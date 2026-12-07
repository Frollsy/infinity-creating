using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Timing calibration, ported from <c>obj_timing_calibration</c> (Step/Draw/event_user 0/1):
    ///
    /// <list type="bullet">
    /// <item>a click every <see cref="BeatMs"/> = 0.5 s, five beats per loop;</item>
    /// <item>the <b>fourth</b> beat of each loop is the target (the original plays a different SE
    /// there and lights all four pips); the fifth beat resets the loop silently;</item>
    /// <item>a press counts only inside the fourth beat's ±0.5 s window. Before the target it is
    /// scored early (the original's <c>count == 3</c> branch computes <c>diff - 500</c>), after it
    /// late (<c>count == 4</c>, plain <c>diff</c>);</item>
    /// <item>the last <see cref="MaxSamples"/> = 8 samples are averaged and floored, exactly like
    /// <c>floor(timingOffset)</c> / <c>floor(visualOffset)</c>;</item>
    /// <item>phase 2 (visual) is silent and only shows the sweep plus the pips — the player aligns
    /// to what the screen shows, which is how <c>op_visual_offset</c> gets measured.</item>
    /// </list>
    ///
    /// Pure C# (rule R1): time arrives from the caller, so the whole thing is unit-tested in
    /// <c>ChartTests.CheckCalibration</c> without a scene or an audio device.
    /// </summary>
    public sealed class CalibrationSession
    {
        public const double BeatMs = 500.0;
        public const int BeatsPerLoop = 5;
        /// <summary>0-based index of the target beat inside a loop; 3 = the fourth beat.</summary>
        public const int TargetBeat = 3;
        public const int MaxSamples = 8;

        public enum Phase
        {
            Idle,
            Timing,
            Visual,
            Done,
        }

        readonly List<double> ticks = new List<double>(8);
        readonly List<double> samples = new List<double>(MaxSamples + 1);

        double startMs;
        int nextTickIndex;

        public Phase Current { get; private set; } = Phase.Idle;

        /// <summary>Floored mean of the timing samples; the value written as <c>judge_offset</c>.</summary>
        public double TimingOffsetMs { get; private set; }
        /// <summary>Floored mean of the visual samples; the value written as <c>visual_offset</c>.</summary>
        public double VisualOffsetMs { get; private set; }

        public double LastDiffMs { get; private set; }
        public bool HasLastDiff { get; private set; }
        public int SampleCount => samples.Count;
        public IReadOnlyList<double> Samples => samples;
        public double StartMs => startMs;

        public double RawAverageMs
        {
            get
            {
                if (samples.Count == 0) return 0.0;
                double sum = 0.0;
                for (int i = 0; i < samples.Count; i++) sum += samples[i];
                return sum / samples.Count;
            }
        }

        /// <summary>Seeds the shown offsets from the persisted settings (they are not samples).</summary>
        public void SetOffsets(double timingMs, double visualMs)
        {
            TimingOffsetMs = timingMs;
            VisualOffsetMs = visualMs;
        }

        public void Begin(Phase phase, double nowMs)
        {
            Current = phase;
            startMs = nowMs;
            nextTickIndex = 0;
            samples.Clear();
            LastDiffMs = 0.0;
            HasLastDiff = false;
        }

        public void Stop()
        {
            Current = Phase.Idle;
            nextTickIndex = 0;
            samples.Clear();
        }

        public double TickTime(int index) => startMs + index * BeatMs;

        /// <summary>
        /// Click times that should be scheduled now. <paramref name="lookaheadMs"/> lets the audio
        /// layer queue a click slightly before it is due, so <c>PlayScheduled</c> hits the sample
        /// instead of the next frame.
        /// </summary>
        public int PullTicks(double nowMs, double lookaheadMs, List<double> buffer)
        {
            if (buffer == null) return 0;
            buffer.Clear();
            if (Current != Phase.Timing && Current != Phase.Visual) return 0;

            int scheduled = 0;
            while (TickTime(nextTickIndex) <= nowMs + lookaheadMs && scheduled < 16)
            {
                buffer.Add(TickTime(nextTickIndex));
                nextTickIndex++;
                scheduled++;
            }
            return scheduled;
        }

        /// <summary>Index of the beat currently sounding, 0..4.</summary>
        public int BeatInLoop(double nowMs)
        {
            double elapsed = nowMs - startMs;
            if (elapsed < 0) return 0;
            double beat = Math.Floor(elapsed / BeatMs);
            int inLoop = (int)(beat % BeatsPerLoop);
            if (inLoop < 0) inLoop += BeatsPerLoop;
            return inLoop;
        }

        /// <summary>How many of the four pips are lit (the original's <c>count</c> mapping).</summary>
        public int LitDots(double nowMs)
        {
            int beat = BeatInLoop(nowMs);
            if (beat >= BeatsPerLoop - 1) return 0;   // count == 5 -> loop reset, nothing lit
            return beat + 1;
        }

        /// <summary>
        /// Progress of the visual sweep, 0 at the loop's first beat and 1 on the target beat
        /// (the original tweens <c>scrubberPos</c> 0..100 over <c>speed * 3</c> seconds).
        /// </summary>
        public double SweepFraction(double nowMs)
        {
            double loopStart = LoopStart(nowMs);
            double fraction = (nowMs - loopStart) / (TargetBeat * BeatMs);
            if (fraction < 0.0) return 0.0;
            if (fraction > 1.0) return 1.0;
            return fraction;
        }

        public double LoopStart(double nowMs)
        {
            double elapsed = nowMs - startMs;
            if (elapsed < 0) return startMs;
            double loopLength = BeatMs * BeatsPerLoop;
            return startMs + Math.Floor(elapsed / loopLength) * loopLength;
        }

        /// <summary>Target (fourth) beat time of the loop that <paramref name="nowMs"/> falls in.</summary>
        public double TargetTime(double nowMs) => LoopStart(nowMs) + TargetBeat * BeatMs;

        /// <summary>
        /// Records a press. Only the fourth beat's ±0.5 s window counts; anything else is ignored
        /// the way the original simply <c>exit</c>s out of its input branch.
        /// </summary>
        public bool Press(double nowMs)
        {
            if (Current != Phase.Timing && Current != Phase.Visual) return false;

            double diff = nowMs - TargetTime(nowMs);
            if (diff <= -BeatMs || diff >= BeatMs) return false;

            LastDiffMs = diff;
            HasLastDiff = true;
            samples.Add(diff);
            if (samples.Count > MaxSamples) samples.RemoveAt(0);
            return true;
        }

        /// <summary>Clears the samples and zeroes the offset of the current phase.</summary>
        public void Reset()
        {
            samples.Clear();
            LastDiffMs = 0.0;
            HasLastDiff = false;
            if (Current == Phase.Timing) TimingOffsetMs = 0.0;
            else if (Current == Phase.Visual) VisualOffsetMs = 0.0;
        }

        /// <summary>
        /// Timing phase: stores <c>floor(mean)</c> and starts the visual phase.
        /// Visual phase: stores <c>floor(mean)</c> and finishes. Returns true when finished.
        /// </summary>
        public bool Confirm(double nowMs)
        {
            if (Current == Phase.Timing)
            {
                TimingOffsetMs = Math.Floor(RawAverageMs);
                Begin(Phase.Visual, nowMs);
                return false;
            }
            if (Current == Phase.Visual)
            {
                VisualOffsetMs = Math.Floor(RawAverageMs);
                samples.Clear();
                Current = Phase.Done;
                return true;
            }
            return false;
        }
    }
}
