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
                return AudioDriven ? baseMs + (dspSeconds() - originDsp) * 1000.0 : baseMs;
            }
        }

        public bool IsRunning => running;

        public void Start(double startMs)
        {
            baseMs = startMs;
            pausedMs = startMs;
            originDsp = dspSeconds();
            running = true;
        }

        public void Pause()
        {
            if (!running) return;
            pausedMs = NowMs;
            running = false;
        }

        public void Resume()
        {
            if (running) return;
            baseMs = pausedMs;
            originDsp = dspSeconds();
            running = true;
        }

        public void Seek(double ms)
        {
            baseMs = ms;
            pausedMs = ms;
            originDsp = dspSeconds();
        }

        /// <summary>
        /// Re-anchors the clock at <paramref name="ms"/> without jumping. Used when a clip finishes
        /// loading a few frames after playback started, so audio and playhead line up from then on.
        /// </summary>
        public void Rebase(double ms) => Seek(ms);

        /// <summary>Only used when <see cref="AudioDriven"/> is false.</summary>
        public void Advance(double deltaMs)
        {
            if (!running || AudioDriven) return;
            baseMs += deltaMs;
            pausedMs = baseMs;
        }
    }
}
