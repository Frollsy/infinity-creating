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
        public int version = 2;
        public float timingOffsetMs;
        public float visualOffsetMs;
        public int noteSpeed = 1;
        public int musicVolume = 100;
        public int backgroundParticleDensity = 1;
        public string[] laneKeys = App.LaneKeyBindings.CreateDefaults();
        public bool autoplay;
        public bool fullscreen;
        public bool vsync;
        public int frameRateIndex = 4;
        public int resolutionWidth = 1600;
        public int resolutionHeight = 900;
        public string lastSong = string.Empty;
        public string lastDifficulty = string.Empty;

        public void ReadSettings(AppSettings settings)
        {
            timingOffsetMs = (float)settings.TimingOffsetMs;
            visualOffsetMs = (float)settings.VisualOffsetMs;
            noteSpeed = settings.NoteSpeed;
            musicVolume = settings.MusicVolume;
            backgroundParticleDensity = settings.BackgroundParticleDensity;
            laneKeys = (string[])settings.LaneKeys.Clone();
            autoplay = settings.Autoplay;
            fullscreen = settings.Fullscreen;
            vsync = settings.VSync;
            frameRateIndex = settings.FrameRateIndex;
            resolutionWidth = settings.ResolutionWidth;
            resolutionHeight = settings.ResolutionHeight;
        }

        public void WriteSettings(AppSettings settings)
        {
            settings.TimingOffsetMs = timingOffsetMs;
            settings.VisualOffsetMs = visualOffsetMs;
            settings.NoteSpeed = noteSpeed;
            settings.MusicVolume = musicVolume;
            settings.BackgroundParticleDensity = backgroundParticleDensity;
            settings.LaneKeys = laneKeys == null
                ? App.LaneKeyBindings.CreateDefaults()
                : (string[])laneKeys.Clone();
            settings.Autoplay = autoplay;
            settings.Fullscreen = fullscreen;
            settings.VSync = vsync;
            settings.FrameRateIndex = frameRateIndex;
            settings.ResolutionWidth = resolutionWidth;
            settings.ResolutionHeight = resolutionHeight;
        }
    }
}
