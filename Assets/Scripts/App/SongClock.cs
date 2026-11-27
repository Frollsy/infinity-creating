namespace InfinityCreating.App
{
    /// <summary>
    /// Frame-delta clock used before the audio layer exists (and as a fallback when a chart has
    /// no music). Pausing freezes <see cref="NowMs"/>; resuming continues from the same position.
    /// </summary>
    public sealed class SongClock : ITimeSource
    {
        double nowMs;
        bool running;

        public double NowMs => nowMs;
        public bool IsRunning => running;

        /// <summary>Chart-time multiplier; see <see cref="InfinityCreating.Play.PlaySpeedGimmick"/>.</summary>
        public double Speed { get; private set; } = 1.0;

        /// <summary>Changes the multiplier in place; the position stays where it is.</summary>
        public void SetSpeed(double value)
        {
            if (!double.IsFinite(value) || value <= 0.0) return;
            Speed = value;
        }

        public void Start(double startMs)
        {
            nowMs = startMs;
            running = true;
        }

        public void Pause() => running = false;

        public void Resume() => running = true;

        public void Seek(double ms) => nowMs = ms;

        public void Advance(double deltaMs)
        {
            if (running) nowMs += deltaMs * Speed;
        }
    }
}
