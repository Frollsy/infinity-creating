using System;

namespace InfinityCreating.App
{
    /// <summary>
    /// JSON-safe persistent state. It intentionally uses primitive fields because Unity's
    /// JsonUtility serializer runs in the Unity edge and AppSettings remains pure data.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = 4;
        public float timingOffsetMs;
        public float visualOffsetMs;
        public float gimmickOffsetMs;
        public int noteSpeed = 1;
        public float editorNoteZoom = 1f;
        public int musicVolume = 100;
        /// <summary>Editor hit-sample gain; new in 1.4.2, missing in older saves = 100.</summary>
        public int hitSoundVolume = 100;
        public int gameplayHitSound;
        public int editorHitSample;
        /// <summary>Editor preview latency in ms; -1 = not seeded yet (see AppSettings).</summary>
        public float editorPreviewOffsetMs = -1f;
        public int backgroundParticleDensity = 1;
        public string[] laneKeys = App.LaneKeyBindings.CreateDefaults();
        /// <summary>Player-added song folders (Settings → 曲库).</summary>
        public string[] extraChartFolders;
        public bool autoplay;
        public bool fullscreen;
        public bool vsync;
        public int frameRateIndex = 4;
        public int resolutionWidth = 1600;
        public int resolutionHeight = 900;
        public bool fcAcIndicator = true;
        public bool judgementCounter;
        public bool pacemaker;
        public int judgementStyle;
        public bool textJudgements;
        public int comboDisplay = 1;
        public int laneBeamOpacity = 50;
        public bool pauseUnfocus;
        public string lastSong = string.Empty;
        public string lastDifficulty = string.Empty;

        public void ReadSettings(AppSettings settings)
        {
            timingOffsetMs = (float)settings.TimingOffsetMs;
            visualOffsetMs = (float)settings.VisualOffsetMs;
            gimmickOffsetMs = (float)settings.GimmickOffsetMs;
            noteSpeed = settings.NoteSpeed;
            editorNoteZoom = settings.EditorNoteZoom;
            musicVolume = settings.MusicVolume;
            hitSoundVolume = settings.HitSoundVolume;
            gameplayHitSound = settings.GameplayHitSound;
            editorHitSample = settings.EditorHitSample;
            editorPreviewOffsetMs = (float)settings.EditorPreviewOffsetMs;
            backgroundParticleDensity = settings.BackgroundParticleDensity;
            laneKeys = (string[])settings.LaneKeys.Clone();
            extraChartFolders = (string[])settings.ExtraChartFolders.Clone();
            autoplay = settings.Autoplay;
            fullscreen = settings.Fullscreen;
            vsync = settings.VSync;
            frameRateIndex = settings.FrameRateIndex;
            resolutionWidth = settings.ResolutionWidth;
            resolutionHeight = settings.ResolutionHeight;
            fcAcIndicator = settings.FcAcIndicator;
            judgementCounter = settings.JudgementCounter;
            pacemaker = settings.Pacemaker;
            judgementStyle = settings.JudgementStyle;
            textJudgements = settings.TextJudgements;
            comboDisplay = settings.ComboDisplay;
            laneBeamOpacity = settings.LaneBeamOpacity;
            pauseUnfocus = settings.PauseUnfocus;
        }

        public void WriteSettings(AppSettings settings)
        {
            settings.TimingOffsetMs = timingOffsetMs;
            settings.VisualOffsetMs = visualOffsetMs;
            settings.GimmickOffsetMs = gimmickOffsetMs;
            settings.NoteSpeed = noteSpeed;
            settings.EditorNoteZoom = AppSettings.ClampEditorZoom(editorNoteZoom);
            settings.MusicVolume = musicVolume;
            settings.HitSoundVolume = hitSoundVolume;
            settings.GameplayHitSound = gameplayHitSound;
            settings.EditorHitSample = editorHitSample;
            settings.EditorPreviewOffsetMs = editorPreviewOffsetMs;
            settings.BackgroundParticleDensity = backgroundParticleDensity;
            settings.LaneKeys = laneKeys == null
                ? App.LaneKeyBindings.CreateDefaults()
                : (string[])laneKeys.Clone();
            settings.ExtraChartFolders = extraChartFolders == null
                ? System.Array.Empty<string>()
                : (string[])extraChartFolders.Clone();
            settings.Autoplay = autoplay;
            settings.Fullscreen = fullscreen;
            settings.VSync = vsync;
            settings.FrameRateIndex = frameRateIndex;
            settings.ResolutionWidth = resolutionWidth;
            settings.ResolutionHeight = resolutionHeight;
            settings.FcAcIndicator = fcAcIndicator;
            settings.JudgementCounter = judgementCounter;
            settings.Pacemaker = pacemaker;
            settings.JudgementStyle = judgementStyle;
            settings.TextJudgements = textJudgements;
            settings.ComboDisplay = comboDisplay == 0 ? 1 : comboDisplay;
            settings.LaneBeamOpacity = laneBeamOpacity;
            settings.PauseUnfocus = pauseUnfocus;
        }
    }
}
