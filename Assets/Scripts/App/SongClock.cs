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
            if (running) nowMs += deltaMs;
        }
    }
}
