using System;

namespace InfinityCreating.App
{
    /// <summary>
    /// Player-facing settings that affect playability. Plain data so the Unity layer (JSON save)
    /// can persist it without dragging Unity types in here.
    ///
    /// <para>The two offsets mirror the game's <c>op_timing_offset</c> and <c>op_visual_offset</c>.
    /// Both are milliseconds in <b>song time</b>, and both follow the original's sign: a positive
    /// value makes notes and judgements happen later, which is what you need when the audio output
    /// lags behind the clock. (The game multiplies them by <c>song_speed</c>; that knob does not
    /// exist yet, so the multiplier is 1.)</para>
    /// </summary>
    public sealed class AppSettings
    {
        /// <summary>Original define_options.gml fpscap values and default index (120 FPS).</summary>
        public static readonly int[] FrameRateOptions = { 30, 60, 75, 90, 120, 144, 165, 240, 500, 1000 };
        public static readonly string[] FrameRateLabels = { "30", "60", "75", "90", "120", "144", "165", "240", "500", "1000" };

        /// <summary>
        /// <c>op_timing_offset</c>: shifts judgement and rendering together. Positive = the chart
        /// runs later (compensates audio latency). Judgement uses <c>NowMs - TimingOffsetMs</c>.
        /// </summary>
        public double TimingOffsetMs { get; set; }

        /// <summary>
        /// <c>op_visual_offset</c>: shifts only where notes are drawn, never judgement. Positive =
        /// notes appear later (compensates a display that lags the audio).
        /// </summary>
        public double VisualOffsetMs { get; set; }

        /// <summary>1..20, the original's op_note_speed; scroll = speed / 5 + 1.</summary>
        public int NoteSpeed { get; set; } = 1;

        /// <summary>Music volume as a percentage, matching the original's 0..100 audio setting.</summary>
        public int MusicVolume { get; set; } = 100;

        /// <summary>
        /// <c>op_bgparticles</c>: 0 = off, 1 = strong/default, 2 = medium, 3 = weak.
        /// </summary>
        public int BackgroundParticleDensity { get; set; } = 1;

        /// <summary>Unity KeyCode names for the four main lanes. Bumpers remain adjacent-key combinations.</summary>
        public string[] LaneKeys { get; set; } = App.LaneKeyBindings.CreateDefaults();

        public bool Autoplay { get; set; }
        public bool Fullscreen { get; set; }
        public bool VSync { get; set; }
        public int FrameRateIndex { get; set; } = 4;
        public int ResolutionWidth { get; set; } = 1600;
        public int ResolutionHeight { get; set; } = 900;
        public int GameplayFrameRate => FrameRateOptions[Math.Clamp(FrameRateIndex, 0, FrameRateOptions.Length - 1)];

        public void Clamp()
        {
            if (NoteSpeed < 1) NoteSpeed = 1;
            if (NoteSpeed > 20) NoteSpeed = 20;
            if (TimingOffsetMs < -300) TimingOffsetMs = -300;
            if (TimingOffsetMs > 300) TimingOffsetMs = 300;
            if (VisualOffsetMs < -300) VisualOffsetMs = -300;
            if (VisualOffsetMs > 300) VisualOffsetMs = 300;
            if (MusicVolume < 0) MusicVolume = 0;
            if (MusicVolume > 100) MusicVolume = 100;
            if (BackgroundParticleDensity < 0) BackgroundParticleDensity = 0;
            if (BackgroundParticleDensity > 3) BackgroundParticleDensity = 3;
            if (FrameRateIndex < 0) FrameRateIndex = 0;
            if (FrameRateIndex >= FrameRateOptions.Length) FrameRateIndex = 4;
            if (LaneKeys == null || LaneKeys.Length != App.LaneKeyBindings.Defaults.Length)
                LaneKeys = App.LaneKeyBindings.CreateDefaults();
            else
                App.LaneKeyBindings.Normalize(LaneKeys);
            if (ResolutionWidth < 640) ResolutionWidth = 640;
            if (ResolutionHeight < 360) ResolutionHeight = 360;
        }

        public AppSettings Clone()
        {
            return new AppSettings
            {
                TimingOffsetMs = TimingOffsetMs,
                VisualOffsetMs = VisualOffsetMs,
                NoteSpeed = NoteSpeed,
                MusicVolume = MusicVolume,
                BackgroundParticleDensity = BackgroundParticleDensity,
                LaneKeys = (string[])LaneKeys.Clone(),
                Autoplay = Autoplay,
                Fullscreen = Fullscreen,
                VSync = VSync,
                FrameRateIndex = FrameRateIndex,
                ResolutionWidth = ResolutionWidth,
                ResolutionHeight = ResolutionHeight,
            };
        }
    }
}
