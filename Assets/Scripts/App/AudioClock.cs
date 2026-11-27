using System;

namespace InfinityCreating.App
{
    /// <summary>
    /// Clock driven by the audio device (<c>AudioSettings.dspTime</c>) instead of frame deltas.
    ///
    /// <para>While a clip is playing the chart time is <c>base + (dsp - origin) * 1000</c>, so the
    /// playhead follows the sound card and never drifts. <see cref="AudioDriven"/> can be turned off
    /// for silent charts (or while a clip is still loading), in which case <see cref="Advance"/>
    /// accumulates frame deltas like <see cref="SongClock"/>.</para>
    /// </summary>
    public sealed class AudioClock : ITimeSource
    {
        readonly Func<double> dspSeconds;   // AudioSettings.dspTime, injected so this stays Unity-free
        double originDsp;
        double baseMs;
        double pausedMs;
        bool running;
        double smoothedMs;
        double lastRawAudioMs;
        bool smoothingInitialized;

        public AudioClock(Func<double> dspSeconds)
        {
            this.dspSeconds = dspSeconds ?? throw new ArgumentNullException(nameof(dspSeconds));
        }

        /// <summary>True when the playhead follows the audio device; false = manual fallback.</summary>
        public bool AudioDriven { get; set; } = true;

        public double NowMs
        {
            get
            {
                if (!running) return pausedMs;
                if (!AudioDriven) return baseMs;
                double raw = RawAudioMs;
                if (!smoothingInitialized)
                {
                    smoothingInitialized = true;
                    smoothedMs = raw;
                    lastRawAudioMs = raw;
                }
                return smoothedMs;
            }
        }

        public bool IsRunning => running;

        public void Start(double startMs)
        {
            baseMs = startMs;
            pausedMs = startMs;
            originDsp = dspSeconds();
            running = true;
            smoothingInitialized = false;
        }

        public void Pause()
        {
            if (!running) return;
            pausedMs = NowMs;
            running = false;
            smoothingInitialized = false;
        }

        public void Resume()
        {
            if (running) return;
            baseMs = pausedMs;
            originDsp = dspSeconds();
            running = true;
            smoothingInitialized = false;
        }

        public void Seek(double ms)
        {
            baseMs = ms;
            pausedMs = ms;
            originDsp = dspSeconds();
            smoothingInitialized = false;
        }

        /// <summary>
        /// Re-anchors the clock at <paramref name="ms"/> without jumping. Used when a clip finishes
        /// loading a few frames after playback started, so audio and playhead line up from then on.
        /// </summary>
        public void Rebase(double ms) => Seek(ms);

        /// <summary>
        /// Advances the continuous visual clock. Unity's dspTime commonly updates once per
        /// audio buffer (for example 1024 samples = 21.33ms at 48kHz); exposing that directly
        /// makes notes hold for several frames and then jump. The smoothed clock advances by
        /// frame delta and only applies a bounded correction when the audio sample changes.
        /// </summary>
        public void Advance(double deltaMs)
        {
            if (!running || !double.IsFinite(deltaMs)) return;
            if (!AudioDriven)
            {
                baseMs += deltaMs;
                pausedMs = baseMs;
                return;
            }

            double raw = RawAudioMs;
            if (!smoothingInitialized)
            {
                smoothingInitialized = true;
                smoothedMs = raw;
                lastRawAudioMs = raw;
                pausedMs = smoothedMs;
                return;
            }

            smoothedMs += Math.Clamp(deltaMs, 0.0, 250.0);
            if (raw > lastRawAudioMs + 0.0001)
            {
                double error = raw - smoothedMs;
                if (Math.Abs(error) > 80.0)
                    smoothedMs = raw;
                else
                    smoothedMs += Math.Clamp(error, -0.25, 0.25);
                lastRawAudioMs = raw;
            }
            pausedMs = smoothedMs;
        }

        double RawAudioMs => baseMs + (dspSeconds() - originDsp) * 1000.0;
    }
}
