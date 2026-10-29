namespace InfinityCreating.App
{
    /// <summary>
    /// The only source of "now" in the project (rule R2 in docs/ARCHITECTURE.md).
    /// A manual implementation drives it from frame deltas today; the audio clock will drive it
    /// from <c>AudioSettings.dspTime</c> later, and nothing outside this interface may accumulate time.
    /// </summary>
    public interface ITimeSource
    {
        /// <summary>Song position in milliseconds; may be negative during the lead-in.</summary>
        double NowMs { get; }

        bool IsRunning { get; }

        void Start(double startMs);

        void Pause();

        void Resume();

        void Seek(double ms);

        /// <summary>
        /// Advances the clock by a frame delta. Audio-driven clocks ignore this and derive
        /// <see cref="NowMs"/> from the audio device instead.
        /// </summary>
        void Advance(double deltaMs);
    }
}
