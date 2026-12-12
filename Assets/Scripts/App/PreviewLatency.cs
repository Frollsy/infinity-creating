using System;

namespace InfinityCreating.App
{
    /// <summary>
    /// Editor-preview audio latency compensation.
    ///
    /// <para>Chart time in the editor comes from <see cref="AudioClock"/>, which follows
    /// <c>AudioSettings.dspTime</c> — the mixer's timeline. What the player <i>hears</i> leaves the
    /// sound card one or two output buffers later, so drawing notes at <c>NowMs</c> puts the
    /// judgement line ahead of the song and of the scheduled hit click by exactly that output
    /// latency (the click sounds late against the line). Gameplay already answers this with
    /// <c>NowMs - TimingOffsetMs - VisualOffsetMs</c>; the editor preview answers it with
    /// <c>NowMs - offset</c>, where the offset is the player's calibrated value when there is one and
    /// the DSP buffer estimate otherwise.</para>
    ///
    /// <para>Pure C#: no Unity types, so the editor test run can assert the arithmetic.</para>
    /// </summary>
    public static class PreviewLatency
    {
        /// <summary>Upper bound for the slider; anything larger cannot come from a sound card.</summary>
        public const double MaxOffsetMs = 250;

        /// <summary>
        /// Buffer-derived estimate of the output latency in ms. Unity's <c>GetDSPBufferSize</c> reports
        /// samples per buffer and the number of buffers, which is the latency floor the mixer adds
        /// before the driver sees the audio.
        /// </summary>
        public static double EstimateMs(int numBuffers, int samplesPerBuffer, int sampleRate)
        {
            if (numBuffers <= 0 || samplesPerBuffer <= 0 || sampleRate <= 0) return 0;
            return Clamp((double)numBuffers * samplesPerBuffer / sampleRate * 1000.0);
        }

        /// <summary>Keeps a stored or measured offset usable: finite and inside 0..<see cref="MaxOffsetMs"/>.</summary>
        public static double Clamp(double ms) =>
            double.IsFinite(ms) ? Math.Clamp(ms, 0.0, MaxOffsetMs) : 0.0;

        /// <summary>
        /// Chart time to draw at the judgement line. A note whose time equals this value is on the
        /// line in the same instant the player hears the mix at that chart position.
        /// </summary>
        public static double PlayheadMs(double audioMs, double offsetMs) => audioMs - Clamp(offsetMs);

        /// <summary>
        /// Chart position to start the clip at so the drawn playhead continues from
        /// <paramref name="chartMs"/> without jumping. The playhead lags the mix by
        /// <paramref name="offsetMs"/>, so playback has to begin that much further into the chart;
        /// the notes in that window are behind the line and do not get a click, which is the price
        /// of a start that does not snap backwards by the latency.
        /// </summary>
        public static double StartPositionMs(double chartMs, double offsetMs, double lengthMs)
        {
            double start = chartMs + Clamp(offsetMs);
            return lengthMs > 0 && start > lengthMs ? lengthMs : start;
        }

        /// <summary>
        /// Seeds the editor slider. A calibrated <c>TimingOffsetMs + VisualOffsetMs</c> already encodes
        /// this machine's audio latency, so it wins; otherwise fall back to the buffer estimate.
        /// </summary>
        public static double SeedOffsetMs(double timingOffsetMs, double visualOffsetMs, double estimateMs)
        {
            double calibrated = timingOffsetMs + visualOffsetMs;
            return Clamp(Math.Abs(calibrated) > 0.5 ? calibrated : estimateMs);
        }

        /// <summary>
        /// Hit-sample gain from the editor slider, in percent. Independent of the music volume: the
        /// click has to stay audible while the song is turned down.
        /// </summary>
        public static float VoiceVolume(int percent) =>
            percent <= 0 ? 0f : percent >= 100 ? 1f : percent / 100f;
    }
}
