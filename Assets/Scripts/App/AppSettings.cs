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

        /// <summary>
        /// <c>op_gimmick_offset</c>: shifts only when the .vsm gimmick track is evaluated, so effects
        /// (background, images, text, note-motion mods) appear earlier or later without moving notes
        /// or judgement. The original sums it with the other two offsets inside
        /// <c>BeatFromBPMListAndTime</c>, which is why the effective shift is
        /// <c>TimingOffsetMs + VisualOffsetMs + GimmickOffsetMs</c>.
        /// </summary>
        public double GimmickOffsetMs { get; set; }

        /// <summary>1..20, the original's op_note_speed; scroll = speed / 5 + 1.</summary>
        public int NoteSpeed { get; set; } = 1;

        // ICE vertical time scale, independent of gameplay speed and GMK timeline zoom.
        public const float MinEditorZoom = .3f, MaxEditorZoom = 8f;
        public float EditorNoteZoom { get; set; } = 1f;
        public static float ClampEditorZoom(float value) =>
            float.IsFinite(value) && value > 0 ? Math.Clamp(value, MinEditorZoom, MaxEditorZoom) : 1f;

        /// <summary>Music volume as a percentage, matching the original's 0..100 audio setting.</summary>
        public int MusicVolume { get; set; } = 100;

        // Zero keeps the old behaviour: silent gameplay and the default ICE sample.
        public int GameplayHitSound { get; set; }
        public int EditorHitSample { get; set; }

        /// <summary>
        /// Shared hit-sample gain, in percent. Deliberately independent of
        /// <see cref="MusicVolume"/>: the click has to stay audible when the song is turned down for
        /// note placement.
        /// </summary>
        public int HitSoundVolume { get; set; } = 100;

        /// <summary>
        /// Editor-preview audio latency in ms (see <see cref="PreviewLatency"/>). The editor draws its
        /// playhead at <c>NowMs - EditorPreviewOffsetMs</c>, the editor's counterpart of gameplay's
        /// <c>NowMs - TimingOffsetMs - VisualOffsetMs</c>. A negative value means "never seeded": the
        /// first editor session fills it from the calibrated offsets or the DSP buffer estimate and
        /// then persists it.
        /// </summary>
        public double EditorPreviewOffsetMs { get; set; } = -1;

        /// <summary>
        /// <c>op_bgparticles</c>: 0 = off, 1 = strong/default, 2 = medium, 3 = weak.
        /// </summary>
        public int BackgroundParticleDensity { get; set; } = 1;

        /// <summary>Unity KeyCode names for the four main lanes. Bumpers remain adjacent-key combinations.</summary>
        public string[] LaneKeys { get; set; } = App.LaneKeyBindings.CreateDefaults();

        /// <summary>
        /// Extra song folders the player added under Settings → 曲库. Scanned after the portable
        /// <c>Charts/</c> but before the Steam libraries, so a personal folder wins ties.
        /// </summary>
        public string[] ExtraChartFolders { get; set; } = Array.Empty<string>();

        public bool Autoplay { get; set; }
        public bool Fullscreen { get; set; }
        public bool VSync { get; set; }

        /// <summary>
        /// <c>op_fcacindicator</c>: draws the FC / all-critical lamps in the HUD's top-right corner.
        /// The autoplay badge is drawn either way; this only gates the miss-free frames.
        /// </summary>
        public bool FcAcIndicator { get; set; } = true;

        /// <summary><c>op_judgement_counter</c>: the per-judgement tally in the lower-left corner.</summary>
        public bool JudgementCounter { get; set; }

        /// <summary><c>op_pacemaker</c>: the running "当前评级" grade above the tally.</summary>
        public bool Pacemaker { get; set; }

        public int JudgementStyle { get; set; }
        public bool TextJudgements { get; set; }
        /// <summary>
        /// <c>op_minusscore</c>: what the combo display shows. 1 = combo, 2 = EX score,
        /// 3 = score, 4 = remaining score, 5 = accuracy, 6 = EX accuracy.
        /// </summary>
        public int ComboDisplay { get; set; } = 1;

        /// <summary>
        /// <c>op_lanebeamopacity</c>: how bright the per-lane press beams are, in percent. The
        /// original's options default is 50.
        /// </summary>
        public int LaneBeamOpacity { get; set; } = 50;

        /// <summary>
        /// <c>op_pause_unfocus</c>: pause the chart when the window loses focus. The original's
        /// options default is 禁用, so background windows keep playing unless this is enabled.
        /// </summary>
        public bool PauseUnfocus { get; set; }
        public int FrameRateIndex { get; set; } = 4;
        public int ResolutionWidth { get; set; } = 1600;
        public int ResolutionHeight { get; set; } = 900;
        public int GameplayFrameRate => FrameRateOptions[Math.Clamp(FrameRateIndex, 0, FrameRateOptions.Length - 1)];

        public void Clamp()
        {
            EditorNoteZoom = ClampEditorZoom(EditorNoteZoom);
            if (NoteSpeed < 1) NoteSpeed = 1;
            if (NoteSpeed > 20) NoteSpeed = 20;
            if (TimingOffsetMs < -300) TimingOffsetMs = -300;
            if (TimingOffsetMs > 300) TimingOffsetMs = 300;
            if (VisualOffsetMs < -300) VisualOffsetMs = -300;
            if (VisualOffsetMs > 300) VisualOffsetMs = 300;
            if (GimmickOffsetMs < -300) GimmickOffsetMs = -300;
            if (GimmickOffsetMs > 300) GimmickOffsetMs = 300;
            if (MusicVolume < 0) MusicVolume = 0;
            if (MusicVolume > 100) MusicVolume = 100;
            if (GameplayHitSound is < 0 or > 2) GameplayHitSound = 0;
            if (EditorHitSample is < 0 or > 2) EditorHitSample = 0;
            if (HitSoundVolume < 0) HitSoundVolume = 0;
            if (HitSoundVolume > 100) HitSoundVolume = 100;
            EditorPreviewOffsetMs = double.IsFinite(EditorPreviewOffsetMs) && EditorPreviewOffsetMs >= 0
                ? PreviewLatency.Clamp(EditorPreviewOffsetMs)
                : -1;
            if (BackgroundParticleDensity < 0) BackgroundParticleDensity = 0;
            if (BackgroundParticleDensity > 3) BackgroundParticleDensity = 3;
            if (FrameRateIndex < 0) FrameRateIndex = 0;
            if (FrameRateIndex >= FrameRateOptions.Length) FrameRateIndex = 4;
            JudgementStyle = System.Math.Clamp(JudgementStyle, 0, 2);
            if (ComboDisplay < 1) ComboDisplay = 1;
            if (ComboDisplay > 6) ComboDisplay = 6;
            if (LaneKeys == null || LaneKeys.Length != App.LaneKeyBindings.Defaults.Length)
                LaneKeys = App.LaneKeyBindings.CreateDefaults();
            else
                App.LaneKeyBindings.Normalize(LaneKeys);
            if (ResolutionWidth < 640) ResolutionWidth = 640;
            if (ResolutionHeight < 360) ResolutionHeight = 360;
            if (LaneBeamOpacity < 0) LaneBeamOpacity = 0;
            if (LaneBeamOpacity > 100) LaneBeamOpacity = 100;
            ExtraChartFolders = NormalizeFolders(ExtraChartFolders);
        }

        /// <summary>Trims, drops blanks and duplicates, and caps the list so a save cannot grow forever.</summary>
        public static string[] NormalizeFolders(string[] folders)
        {
            if (folders == null || folders.Length == 0) return Array.Empty<string>();
            var kept = new System.Collections.Generic.List<string>(folders.Length);
            for (int i = 0; i < folders.Length && kept.Count < MaxExtraChartFolders; i++)
            {
                string folder = App.ChartRoots.Clean(folders[i]);
                if (folder.Length == 0) continue;
                bool duplicate = false;
                for (int k = 0; k < kept.Count; k++)
                    if (string.Equals(kept[k], folder, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                if (!duplicate) kept.Add(folder);
            }
            return kept.ToArray();
        }

        public const int MaxExtraChartFolders = 16;

        public AppSettings Clone()
        {
            return new AppSettings
            {
                TimingOffsetMs = TimingOffsetMs,
                VisualOffsetMs = VisualOffsetMs,
                GimmickOffsetMs = GimmickOffsetMs,
                NoteSpeed = NoteSpeed,
                EditorNoteZoom = EditorNoteZoom,
                MusicVolume = MusicVolume,
                GameplayHitSound = GameplayHitSound,
                EditorHitSample = EditorHitSample,
                HitSoundVolume = HitSoundVolume,
                EditorPreviewOffsetMs = EditorPreviewOffsetMs,
                BackgroundParticleDensity = BackgroundParticleDensity,
                LaneKeys = (string[])LaneKeys.Clone(),
                ExtraChartFolders = (string[])ExtraChartFolders.Clone(),
                Autoplay = Autoplay,
                Fullscreen = Fullscreen,
                VSync = VSync,
                FrameRateIndex = FrameRateIndex,
                ResolutionWidth = ResolutionWidth,
                ResolutionHeight = ResolutionHeight,
                FcAcIndicator = FcAcIndicator,
                JudgementCounter = JudgementCounter,
                Pacemaker = Pacemaker,
                JudgementStyle = JudgementStyle,
                TextJudgements = TextJudgements,
                ComboDisplay = ComboDisplay,
                LaneBeamOpacity = LaneBeamOpacity,
                PauseUnfocus = PauseUnfocus,
            };
        }
    }
}
