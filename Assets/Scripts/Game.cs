using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using InfinityCreating.View;

namespace InfinityCreating
{
    /// <summary>
    /// Thin Unity shell: owns the camera, the views and the input, and forwards everything else to
    /// <see cref="App.AppController"/>. Game logic deliberately lives outside this class
    /// (see docs/ARCHITECTURE.md, rule R1).
    /// </summary>
    public sealed partial class Game : MonoBehaviour
    {
        [Header("Data")]
        public string customSongsRoot = ChartLibrary.DefaultRoot;
        public string startSong = "APO";
        public string startDifficulty = "ENCORE";

        [Header("Play")]
        public bool autoplay = true;

        [Tooltip("Reserved for a future countdown; playback starts at the chart's own zero")]
        public double leadInMs = 0;

        [Header("Art")]
        [Tooltip("Dev = user-supplied sprite sheets in Content; Placeholder = procedural look for public builds")]
        public SkinProvider.Mode skinMode = SkinProvider.Mode.Auto;

        const string PrefTiming = "ic.timingOffsetMs";
        const string PrefVisual = "ic.visualOffsetMs";
        const string PrefSpeed = "ic.noteSpeed";
        const string PrefMusic = "ic.musicVolume";
        const string PrefBackgroundParticles = "ic.backgroundParticles";
        const string PrefAutoplay = "ic.autoplay";
        const string PrefFullscreen = "ic.fullscreen";
        const string PrefVSync = "ic.vsync";
        const string PrefFrameRateIndex = "ic.frameRateIndex";
        const string PrefResolutionWidth = "ic.resolutionWidth";
        const string PrefResolutionHeight = "ic.resolutionHeight";
        const string PrefLastSong = "ic.lastSong";
        const string PrefLastDifficulty = "ic.lastDifficulty";
        const string SaveDirectoryName = "Save";
        const string SaveFileName = "InfinityCreating.json";
        const int MenuFrameRate = 60;
        const int BackgroundFrameRate = 15;
        /// <summary>The cursor has to rest this long before a preview is decoded (see TickSongPreview).</summary>
        const float PreviewSettleSeconds = 0.2f;

        static string GameRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string ContentRoot => Path.Combine(GameRoot, "Content");
        static string SavePath => Path.Combine(GameRoot, SaveDirectoryName, SaveFileName);

        App.AppController app;
        App.AppSettings settings = new App.AppSettings();
        PlayfieldView view;
        Sprite[] dustFrames, sparkFrames;
        BackgroundParticleView backgroundParticles;
        readonly ParticleGlowView particleGlow = new ParticleGlowView();
        readonly BackgroundZoomView backgroundZoom = new BackgroundZoomView();
        readonly DistortedBackgroundView distortedBackground = new DistortedBackgroundView();
        GimmickPlauditeBurstLayer plauditeBurstLayer;
        GimmickImageView gimmickImages;
        GimmickCheckerLayer checkerLayer;
        GimmickSlashLayer slashLayer;
        GimmickSideThingLayer sideThingLayer;
        GimmickDfLayer dfLayer;
        GimmickStarLayer starLayer;
        GimmickFireworkLayer fireworkLayer;
        GimmickNativeOverlayView nativeOverlay;
        TextLayer textLayer;
        ProxyCompositeView proxyComposite;
        Material screenInvertMaterial;
        SkinProvider skin;
        Camera cam;
        GameplayCamera gameplayCamera;
        readonly HudView hud = new HudView();
        HudSpriteView hudWorld;
        readonly MainMenuView mainMenuView = new MainMenuView();
        readonly MenuAtmosphere menuAtmosphere = new MenuAtmosphere();
        readonly SongSelectView songSelectView = new SongSelectView();
        readonly SettingsView settingsView = new SettingsView();
        readonly MenuTransition menuTransition = new MenuTransition();
        readonly PauseView pauseView = new PauseView();
        readonly ResultsView resultsView = new ResultsView();
        readonly FcAcOverlayView fcAcOverlay = new FcAcOverlayView();
        bool fcEffectPlayed;
        double fcEffectStartMs;
        bool fcEffectAllCritical;
        readonly List<Vector2Int> displayResolutions = new List<Vector2Int>(16);
        Play.PlaySession boundSession;
        App.AppState lastState = App.AppState.Boot;
        string lastPlayedFolder = string.Empty;
        string lastPlayedDifficulty = string.Empty;
        bool audioLoading;
        int appliedResolutionScale = Play.GimmickResolution.DefaultScale;
        bool hasFocus = true;
        readonly bool[] laneHeld = new bool[4];
        readonly bool[] lanePressed = new bool[4];
        // Autoplay has no physical keys, so each auto-hit lights its lane for a short burst.
        // Negative infinity keeps the window closed while the chart pre-roll runs on negative time.
        readonly double[] autoPressUntilMs =
        {
            double.NegativeInfinity, double.NegativeInfinity,
            double.NegativeInfinity, double.NegativeInfinity,
        };
        View.PressIndicatorLayer pressIndicators;
        readonly KeyCode[] laneKeyCodes =
            { KeyCode.D, KeyCode.F, KeyCode.J, KeyCode.K };

        App.AudioClock audioClock;
        Audio.TrackPlayer track;
        Coroutine chartAudioLoad;
        Audio.PreviewPlayer preview;
        readonly View.CalibrationView calibrationView = new View.CalibrationView();
        readonly Play.CalibrationSession calibration = new Play.CalibrationSession();
        Audio.CalibrationClick calibrationClick;
        readonly List<double> calibrationTicks = new List<double>(8);
        /// <summary>Clicks are queued this far ahead so PlayScheduled lands on the sample.</summary>
        const double CalibrationLookaheadMs = 120.0;
        // song-select preview state: which path the cursor wants, and since when
        string previewPendingPath = string.Empty;
        float previewPendingSince;
        readonly Play.NoteMotionSnapshot noteMotion = new Play.NoteMotionSnapshot();
        string debugCapturePath;
        double debugCaptureAtMs = -1.0;
        bool debugCaptureStarted;
        bool automatedCapture;
        bool traceFrameSpikes;
        bool traceNoteClock;
        double traceNoteClockLastMs = double.NaN;
        int traceNoteClockSamples;

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            string captureAtText = CommandLineValue("-captureAt");
            string capturePathText = CommandLineValue("-capturePath");
            automatedCapture = App.CaptureArguments.TryParse(
                captureAtText, capturePathText, out debugCaptureAtMs);
            traceFrameSpikes = HasCommandLineFlag("-traceFrameSpikes");
            traceNoteClock = HasCommandLineFlag("-traceNoteClock");
            Application.runInBackground = automatedCapture;
            Application.targetFrameRate = MenuFrameRate;
            QualitySettings.vSyncCount = 0;
            QualitySettings.maxQueuedFrames = 2;

            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 90f;                  // 320x180 grid: 1 unit = 1 original pixel
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.transform.position = new Vector3(160f, 90f, -10);

            // Auto uses Content when present and falls back to procedural art when it is absent.
            // "-placeholder" forces the public fallback even when Content exists.
            if (HasCommandLineFlag("-placeholder")) skinMode = SkinProvider.Mode.Placeholder;
            skin = new SkinProvider(skinMode, ContentRoot);
            hud.Skin = skin;
            hud.ContentRoot = ContentRoot;
            hudWorld = new HudSpriteView(transform, skin, ContentRoot);
            view = new PlayfieldView();
            gameplayCamera = new GameplayCamera(cam, transform);
            view.Init(gameplayCamera.Stage, skin);
            view.HitBoxes = new HitBoxLayer(gameplayCamera.Stage);
            pressIndicators = new View.PressIndicatorLayer(gameplayCamera.Stage, skin);
            dustFrames = new[] { skin.Dust(0), skin.Dust(1), skin.Dust(2), skin.Dust(3) };
            if (dustFrames[0] == null) dustFrames = ProceduralSkinAssets.DustFrames();
            sparkFrames = new[]
            {
                skin.NoteParticle(0), skin.NoteParticle(1), skin.NoteParticle(2),
                skin.NoteParticle(3), skin.NoteParticle(4),
            };
            if (sparkFrames[0] == null) sparkFrames = ProceduralSkinAssets.SparkFrames();
            view.HitFx = new HitParticles(gameplayCamera.Stage, sparkFrames, dustFrames, skin: skin);
            backgroundParticles = new BackgroundParticleView(transform, skin, dustFrames);
            plauditeBurstLayer = new GimmickPlauditeBurstLayer(transform, skin);
            gimmickImages = new GimmickImageView(transform, skin);
            checkerLayer = new GimmickCheckerLayer(transform, skin);
            slashLayer = new GimmickSlashLayer(transform);
            sideThingLayer = new GimmickSideThingLayer(transform, skin);
            dfLayer = new GimmickDfLayer(transform, skin);
            starLayer = new GimmickStarLayer(transform, skin);
            fireworkLayer = new GimmickFireworkLayer(transform, skin);
            nativeOverlay = new GimmickNativeOverlayView(skin);
            textLayer = new TextLayer(transform, ContentRoot);
            proxyComposite = new ProxyCompositeView(skin);
            proxyComposite.PostProcessEnabled = !HasCommandLineFlag("-no-proxy-postprocess");
            proxyComposite.TrapezoidEnabled = !HasCommandLineFlag("-no-proxy-trapezoid");
            view.Gimmicks = proxyComposite;

            // The settings file has to be read before the roots are built: the player's own song
            // folders come from it, and the library scan needs them on the very first load.
            ReadSaveSettings();
            List<string> chartRoots = ResolveChartRoots();

            // audio drives the playhead (M1); the clock falls back to frame deltas while a clip loads
            audioClock = new App.AudioClock(() => AudioSettings.dspTime) { AudioDriven = false };
            track = new Audio.TrackPlayer(gameObject);
            editorHitSound = new Audio.EditorHitSound(gameObject);
            string playFolder = Path.Combine(ContentRoot, "Play");
            StartCoroutine(editorHitSound.Load(playFolder,
                Application.isEditor ? Path.Combine(GameRoot, "hitsound") : playFolder));
            preview = new Audio.PreviewPlayer(this);
            calibrationClick = new Audio.CalibrationClick(gameObject);

            app = new App.AppController(chartRoots, audioClock) { Log = Debug.Log };
            app.ChartStarted += OnChartStarted;
            app.PlaybackJumped += OnPlaybackJumped;
            app.PlaybackSpeedChanged += OnPlaybackSpeedChanged;
            // The controller owns the script-written value store, so wiring has to wait until it
            // exists: everything above is constructed first.
            proxyComposite.Mods = app.Mods;
            app.CmpfHost.LogLine = AppendCmpfLog;
            app.CmpfScripts.ErrorLog = AppendCmpfRuntimeLog;
            app.CmpfHost.Input = new GameCmpfInput(this);
            app.CmpfHost.Judge = app;
            slashLayer.Mods = app.Mods;
            backgroundParticles.Mods = app.Mods;
            plauditeBurstLayer.Mods = app.Mods;
            particleGlow.Mods = app.Mods;
            distortedBackground.Mods = app.Mods;
            view.Mods = app.Mods;
            Debug.Log($"[Infinity/Creating] charts roots = {string.Join("; ", chartRoots)}  songs = {app.Songs.Count}  skin = {skinMode}");
        }

        void Start()
        {
            LoadSettings();
            // -autoplay: deterministic frames for capture runs; not persisted to the save
            if (HasCommandLineFlag("-autoplay")) settings.Autoplay = true;
            app.Autoplay = settings.Autoplay;
            app.LeadInMs = leadInMs;
            debugCapturePath = CommandLineValue("-capturePath");
            string forcedSong = CommandLineValue("-song");
            string forcedDifficulty = CommandLineValue("-difficulty");
            bool hasLast = FindSong(lastPlayedFolder) != null;
            app.Boot(forcedSong ?? (hasLast ? lastPlayedFolder : startSong),
                forcedDifficulty ?? (hasLast ? lastPlayedDifficulty : startDifficulty));
            if (HasCommandLineFlag("-autostart") && app.State == App.AppState.MainMenu)
                app.StartPlay();
            lastState = app.State;
            UpdateActiveFrameRate();
            ScanPortableSongPackages();
        }

        // --------------------------------------------------------------- settings
        bool saveLoaded;
        bool saveMigrated;

        /// <summary>
        /// Reads the save into <see cref="settings"/> without touching the views. Runs before the
        /// chart library is built so the player's extra song folders are part of the first scan;
        /// <see cref="LoadSettings"/> then only applies the values.
        /// </summary>
        void ReadSaveSettings()
        {
            if (saveLoaded) return;
            saveLoaded = true;
            saveMigrated = !TryLoadSave(out App.SaveData save);
            if (saveMigrated)
            {
                settings.TimingOffsetMs = PlayerPrefs.GetFloat(PrefTiming, 0f);
                settings.VisualOffsetMs = PlayerPrefs.GetFloat(PrefVisual, 0f);
                settings.NoteSpeed = PlayerPrefs.GetInt(PrefSpeed, 1);
                settings.MusicVolume = PlayerPrefs.GetInt(PrefMusic, 100);
                settings.BackgroundParticleDensity = PlayerPrefs.GetInt(PrefBackgroundParticles, 1);
                settings.Autoplay = PlayerPrefs.GetInt(PrefAutoplay, autoplay ? 1 : 0) != 0;
                settings.Fullscreen = PlayerPrefs.GetInt(PrefFullscreen, Screen.fullScreen ? 1 : 0) != 0;
                settings.VSync = PlayerPrefs.GetInt(PrefVSync, 0) != 0;
                settings.FrameRateIndex = PlayerPrefs.GetInt(PrefFrameRateIndex, 4);
                settings.ResolutionWidth = PlayerPrefs.GetInt(PrefResolutionWidth, 1600);
                settings.ResolutionHeight = PlayerPrefs.GetInt(PrefResolutionHeight, 900);
                lastPlayedFolder = PlayerPrefs.GetString(PrefLastSong, string.Empty);
                lastPlayedDifficulty = PlayerPrefs.GetString(PrefLastDifficulty, string.Empty);
            }
            else
            {
                save.WriteSettings(settings);
                // Saves written before the lane-beam option existed have no value for it.
                if (save.version < 3) settings.LaneBeamOpacity = 50;
                lastPlayedFolder = save.lastSong ?? string.Empty;
                lastPlayedDifficulty = save.lastDifficulty ?? string.Empty;
            }
            settings.Clamp();
        }

        void LoadSettings()
        {
            ReadSaveSettings();
            ApplySettings();
            RefreshDisplayResolutions();
            ApplyDisplaySettings();
            if (saveMigrated) SaveSettings();
        }

        void ApplySettings()
        {
            settings.Clamp();
            editorHitSound.SelectEditorSample(settings.EditorHitSample);
            app.ApplyPlaySettings(settings);
            view.NoteSpeed = settings.NoteSpeed;
            track.SetVolume(settings.MusicVolume / 100f);
            backgroundParticles.SetDensity(settings.BackgroundParticleDensity);
            if (pressIndicators != null) pressIndicators.Opacity = settings.LaneBeamOpacity / 100f;
            UpdateActiveFrameRate();
            for (int lane = 0; lane < 4; lane++)
                laneKeyCodes[lane] = KeyBindingUtility.ToKeyCode(
                    App.LaneKeyBindings.LaneKey(settings.LaneKeys, lane), lane);
        }

        void SaveSettings()
        {
            try
            {
                string directory = Path.GetDirectoryName(SavePath);
                if (string.IsNullOrEmpty(directory)) throw new IOException("Save path has no directory");
                Directory.CreateDirectory(directory);
                var save = new App.SaveData();
                save.ReadSettings(settings);
                save.lastSong = lastPlayedFolder;
                save.lastDifficulty = lastPlayedDifficulty;
                File.WriteAllText(SavePath, JsonUtility.ToJson(save, true), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Infinity/Creating] save failed: {SavePath} ({ex.Message})");
            }
        }

        bool TryLoadSave(out App.SaveData save)
        {
            save = null;
            if (!File.Exists(SavePath)) return false;
            try
            {
                save = JsonUtility.FromJson<App.SaveData>(File.ReadAllText(SavePath, Encoding.UTF8));
                if (save == null) throw new InvalidDataException("empty save");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Infinity/Creating] save read failed: {SavePath} ({ex.Message}); using legacy settings");
                return false;
            }
        }

        void RefreshDisplayResolutions()
        {
            displayResolutions.Clear();
            var seen = new HashSet<long>();
            var modes = Screen.resolutions;
            for (int i = 0; i < modes.Length; i++)
            {
                int w = modes[i].width;
                int h = modes[i].height;
                if (w < 1280 || h < 720) continue;
                long key = ((long)w << 32) | (uint)h;
                if (seen.Add(key)) displayResolutions.Add(new Vector2Int(w, h));
            }
            AddResolution(Screen.width, Screen.height, seen);
            AddResolution(settings.ResolutionWidth, settings.ResolutionHeight, seen);
            if (displayResolutions.Count == 0)
            {
                AddResolution(1280, 720, seen);
                AddResolution(1600, 900, seen);
                AddResolution(1920, 1080, seen);
            }
            displayResolutions.Sort((a, b) =>
            {
                int byPixels = ((long)a.x * a.y).CompareTo((long)b.x * b.y);
                return byPixels != 0 ? byPixels : a.x.CompareTo(b.x);
            });
        }

        void AddResolution(int width, int height, HashSet<long> seen)
        {
            if (width < 640 || height < 360) return;
            long key = ((long)width << 32) | (uint)height;
            if (seen.Add(key)) displayResolutions.Add(new Vector2Int(width, height));
        }

        void ApplyDisplaySettings()
        {
            var mode = settings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            Screen.SetResolution(settings.ResolutionWidth, settings.ResolutionHeight, mode);
            UpdateActiveFrameRate();
        }

        SongEntry FindSong(string folder)
        {
            if (app == null || string.IsNullOrEmpty(folder)) return null;
            for (int i = 0; i < app.Songs.Count; i++)
                if (app.Songs[i].FolderRel.Equals(folder, StringComparison.OrdinalIgnoreCase))
                    return app.Songs[i];
            return null;
        }

        static bool HasCommandLineFlag(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static string CommandLineValue(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }

        /// <summary>
        /// Both song sources are read and merged: the portable "Charts" folder (next to the executable,
        /// plus the project root when the player runs out of <c>Build/</c> — that is where
        /// Infinity/Creating's own .icc charts live), then the configured Steam library. A folder that
        /// exists in both is merged, with .icc winning over .vsc (ChartLibrary.Scan).
        /// </summary>
        List<string> ResolveChartRoots() => ResolveChartRoots(customSongsRoot);

        /// <summary>
        /// Same list with an explicit Steam library instead of the configured one (the chart editor
        /// passes the folder it is working in).
        /// </summary>
        List<string> ResolveChartRoots(string configured)
        {
            string baseDir = System.IO.Path.GetFullPath(
                System.IO.Path.Combine(Application.dataPath, ".."));
            detectedSongRoots = SteamLibraryScan.FindCustomSongsFolders();
            if (detectedSongRoots.Count > 0)
                Debug.Log("[Infinity/Creating] steam song folders = "
                    + string.Join("; ", detectedSongRoots));
            // Player folders come before the Steam library so a personal folder wins ties; the
            // Steam side is discovered through libraryfolders.vdf instead of a fixed path.
            return App.ChartRoots.Build(baseDir, settings.ExtraChartFolders, configured,
                detectedSongRoots);
        }

        /// <summary>Steam libraries found by the last <see cref="ResolveChartRoots"/> scan.</summary>
        List<string> detectedSongRoots = new List<string>();

        /// <summary>Rescans every root (portable Charts, player folders, Steam libraries).</summary>
        bool RefreshChartLibrary(bool reportToSongSelect)
        {
            if (app == null) return false;
            bool ok = app.ReloadLibrary(ResolveChartRoots());
            if (ok)
            {
                skin.ClearChartJacketCache();
                ChartStatsService.ClearCache();
            }
            if (reportToSongSelect)
                songSelectView.ShowNotice(ok ? app.LibraryRefreshMessage : app.LastError);
            return ok;
        }

        // ----------------------------------------------------------------- update
        void Update()
        {
            menuTransition.Advance(Time.unscaledTime);
            long traceStart = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            long traceAllocStart = traceFrameSpikes ? GC.GetAllocatedBytesForCurrentThread() : 0;
            TickSongPackages();
            if (introSong == null) HandleKeys();
            TickSongPreview();
            skin.TickMenuJackets();
            TickCalibration();
            TickEditor();
            TickGimmickPreview();
            long traceInput = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;

            var session = app.Session;
            if (session == null) return;

            if (!ReferenceEquals(session, boundSession))
            {
                boundSession = session;
                view.SetChart(session);
                pressIndicators?.Clear(app.VisualTimeMs);
                fcEffectPlayed = false;
                fcEffectStartMs = 0.0;
                fcEffectAllCritical = false;
                for (int lane = 0; lane < autoPressUntilMs.Length; lane++)
                    autoPressUntilMs[lane] = double.NegativeInfinity;
            }

            for (int lane = 0; lane < 4; lane++)
            {
                var key = app.IsEditorTest ? EditorTestLaneKeys[lane] : laneKeyCodes[lane];
                laneHeld[lane] = Input.GetKey(key);
                lanePressed[lane] = Input.GetKeyDown(key);
            }

            app.Update(Time.deltaTime * 1000.0, laneHeld, lanePressed);
            DrainCmpfTriggers();
            view.SetSkinFrame(app.Vsm, app.GimmickTimeMs, app.SkinChangeEnabled);
            UpdatePressIndicators();
            // Note-motion mods come from the gimmick track, so they are sampled at gimmick time while
            // the scroll phase stays on visual time (op_gimmick_offset must not move notes).
            Play.NoteMotionSampler.SampleInto(
                noteMotion, app.Vsm, app.VisualTimeMs, settings.NoteSpeed, app.Mods, app.Chart,
                app.GimmickTimeMs);
            TraceNoteClock();
            long traceGame = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;


            feedback.Advance(app.NowMs);
            if (app.JudgedThisFrame) EmitHitParticles();
            UpdateFcAcOverlay();

            LogAudioDrift();
            ReactToStateChange();

            // the playfield only exists while a chart is on screen
            bool inPlay = app.State == App.AppState.Play;
            bool gameplayReady = inPlay && !audioLoading && app.IsRunning;
            // set_resolution (CSGMK): render-resolution multiplier for the gameplay surface.
            // 1 = the 1280x720 base, i.e. charts that never write the track look exactly as before.
            int resolutionScale = Play.GimmickResolution.Normalize(Play.ModRead.At(
                app.Mods, app.Vsm, "set_resolution", app.GimmickTimeMs,
                Play.GimmickResolution.DefaultScale));
            if (resolutionScale != appliedResolutionScale)
            {
                appliedResolutionScale = resolutionScale;
                proxyComposite.SetResolutionScale(resolutionScale);
                Debug.Log($"[Infinity/Creating] set_resolution x{resolutionScale} "
                    + $"({View.ProxyCompositeView.CaptureWidth * resolutionScale}x"
                    + $"{View.ProxyCompositeView.CaptureHeight * resolutionScale})");
            }
            bool proxyActive = proxyComposite.BeginFrame(app.Vsm, app.GimmickTimeMs,
                string.Equals(app.Vsm?.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase), gameplayReady, app.NewTrapezoidCalculation,
                app.PixelizedCustomShader, app.NonBaseFx);
            long traceProxy = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var cameraState = gameplayReady
                ? Play.CameraGimmick.Sample(app.Vsm, app.Mods, app.GimmickTimeMs) : default;
            cam = gameplayCamera.Apply(cameraState);
            cam.targetTexture = proxyActive ? proxyComposite.CaptureTexture : null;
            view.SetVisible(inPlay);
            backgroundParticles.SetVisible(inPlay);
            plauditeBurstLayer.SetVisible(inPlay);
            gimmickImages.SetVisible(inPlay);
            checkerLayer.SetVisible(inPlay);
            slashLayer.SetVisible(inPlay);
            sideThingLayer.SetVisible(inPlay);
            dfLayer.SetVisible(inPlay);
            starLayer.SetVisible(inPlay);
            fireworkLayer.SetVisible(inPlay);
            textLayer.SetVisible(inPlay);
            pressIndicators.SetVisible(inPlay);
            // Gameplay chrome belongs to application_surface in the original and is therefore
            // included in proxy crops. Combo/judgement use Draw GUI and stay fixed.
            bool showHud = gameplayReady;
            hudWorld.SetVisible(showHud);
            if (showHud) hudWorld.Render(BuildHud(), proxyActive ? null : hud);
            long traceHud = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            long traceEffects = 0;
            long traceBackground = 0;
            long tracePlayfield = 0;
            long traceImages = 0;
            long traceText = 0;
            if (inPlay)
            {
                view.HitFx?.Update(app.VisualTimeMs);
                view.HitBoxes?.Update(app.VisualTimeMs);
                traceEffects = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                backgroundParticles.Render(app.VisualTimeMs, app.ChartStartMs);
                particleGlow.Render(cam, transform, app.Vsm, app.GimmickTimeMs,
                    proxyComposite.PostProcessEnabled && settings.BackgroundParticleDensity > 0);
                plauditeBurstLayer.Render(app.Vsm, app.GimmickTimeMs);
                traceBackground = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                view.CameraView = cameraState.Active ? gameplayCamera : null;
                view.VisualOffsetMs = app.VisualOffsetMs;
                view.Render(app.VisualTimeMs, noteMotion);
                tracePlayfield = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                gimmickImages.Render(app.Vsm, app.Vsp, noteMotion, app.GimmickTimeMs, app.Mods);
                traceImages = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                checkerLayer.Render(app.Vsm, app.GimmickTimeMs, app.Mods);
                slashLayer.Render(app.Vsm, app.GimmickTimeMs, app.IsRunning && app.AnyColorSlashRequested);
                sideThingLayer.Render(app.Vsm, app.GimmickTimeMs);
                dfLayer.Render(app.Vsm, app.GimmickTimeMs, app.Mods);
                starLayer.Render(app.Vsm, app.GimmickTimeMs, app.Mods);
                fireworkLayer.Render(app.Vsm, app.GimmickTimeMs);
                textLayer.Render(app.Vsm, app.GimmickTimeMs, app.Mods);
                view.EndFrame();
                distortedBackground.Render(cam, transform, skin, backgroundParticles, app.Vsm,
                    app.GimmickTimeMs, proxyComposite.PostProcessEnabled && app.DistortBackgroundEnabled,
                    app.JacketGlowEnabled);
                backgroundZoom.Render(cam, transform, proxyComposite.PostProcessEnabled
                    ? proxyComposite.PostProcess.ZoomIntensity : 0f);
                traceText = traceFrameSpikes ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
                if (proxyActive && !proxyComposite.Composition.BlackBackground)
                    CaptureProxyBackground(showHud);
                if (!debugCaptureStarted && automatedCapture &&
                    !string.IsNullOrEmpty(debugCapturePath) && debugCaptureAtMs >= 0 &&
                    app.VisualTimeMs >= debugCaptureAtMs)
                {
                    debugCaptureStarted = true;
                    StartCoroutine(CaptureDebugFrameAndQuit());
                }
            }
            if (!inPlay)
            {
                particleGlow.Hide();
                backgroundZoom.Hide();
                distortedBackground.Hide();
            }
            if (traceFrameSpikes)
            {                long traceEnd = System.Diagnostics.Stopwatch.GetTimestamp();
                double total = ElapsedMs(traceStart, traceEnd);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - traceAllocStart;
                if (total >= 14.0 || allocated >= 1024)
                {
                    long traceRenderEnd = traceText == 0 ? traceEnd : traceText;
                    Debug.Log("[Infinity/Creating] slow frame "
                        + $"t={app.VisualTimeMs:F1}ms total={total:F2} "
                        + $"input={ElapsedMs(traceStart, traceInput):F2} "
                        + $"game={ElapsedMs(traceInput, traceGame):F2} "
                        + $"proxy={ElapsedMs(traceGame, traceProxy):F2} "
                        + $"hud={ElapsedMs(traceProxy, traceHud):F2} "
                        + $"effects={ElapsedMs(traceHud, traceEffects):F2} "
                        + $"background={ElapsedMs(traceEffects, traceBackground):F2} "
                        + $"playfield={ElapsedMs(traceBackground, tracePlayfield):F2} "
                        + $"images={ElapsedMs(tracePlayfield, traceImages):F2} "
                        + $"checker+text={ElapsedMs(traceImages, traceRenderEnd):F2} "
                        + $"post={ElapsedMs(traceRenderEnd, traceEnd):F2} "
                        + $"alloc={allocated}B");
                }
            }
        }

        static double ElapsedMs(long start, long end)
            => (end - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        void TraceNoteClock()
        {
            if (!traceNoteClock || traceNoteClockSamples >= 240) return;
            double current = app.VisualTimeMs;
            if (current < 0.0)
            {
                traceNoteClockLastMs = current;
                return;
            }
            if (double.IsFinite(traceNoteClockLastMs))
            {
                double delta = current - traceNoteClockLastMs;
                Debug.Log($"[Infinity/Creating] note clock sample={traceNoteClockSamples} "
                    + $"time={current:F3}ms delta={delta:F3}ms");
                traceNoteClockSamples++;
            }
            traceNoteClockLastMs = current;
        }

        void CaptureProxyBackground(bool showHud)
        {
            // Render a background-only frame before the normal camera pass. The full gameplay
            // capture remains the proxy source; only the opt-in non-black mode consumes this RT.
            view.SetVisible(false);
            view.HitFx?.SetVisible(false);
            view.HitBoxes?.SetVisible(false);
            hudWorld.SetVisible(false);
            gimmickImages.SetBackgroundOnly(true);
            checkerLayer.SetBackgroundOnly(true);
            starLayer.SetBackgroundOnly(true);
            textLayer.SetVisible(false);
            gimmickImages.Render(app.Vsm, app.Vsp, noteMotion, app.GimmickTimeMs, app.Mods);

            cam.targetTexture = proxyComposite.BackgroundTexture;
            cam.Render();

            view.SetVisible(true);
            view.HitFx?.SetVisible(true);
            view.HitBoxes?.SetVisible(true);
            gimmickImages.SetBackgroundOnly(false);
            checkerLayer.SetBackgroundOnly(false);
            starLayer.SetBackgroundOnly(false);
            gimmickImages.Render(app.Vsm, app.Vsp, noteMotion, app.GimmickTimeMs, app.Mods);
            textLayer.SetVisible(true);
            textLayer.Render(app.Vsm, app.GimmickTimeMs, app.Mods);
            hudWorld.SetVisible(showHud);
            if (showHud)
                hudWorld.Render(BuildHud());
            cam.targetTexture = proxyComposite.CaptureTexture;
        }

        System.Collections.IEnumerator CaptureDebugFrameAndQuit()
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(debugCapturePath);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        Texture2D JudgementArt(int judge)
        {
            switch ((Play.JudgementStyle)settings.JudgementStyle)
            {
                case Play.JudgementStyle.Graph: return null;
                case Play.JudgementStyle.Legacy: return skin.LegacyJudgement(judge + 1);
                default: return skin.Judgement(judge + 1);
            }
        }

        readonly Play.JudgementFeedback feedback = new Play.JudgementFeedback();

        /// <summary>
        /// Hit effects, ported from KuroakiGimmick's SceneRenderer.Judgment.cs: the expanding box,
        /// 7 sparks per side (sp_noteparticle, 45 deg, frame = judgement tier) and 4 diamond-dust
        /// particles per side, all evaluated as closed forms of their age.
        ///
        /// Which parts appear depends on the hit kind (the GML passes different flags):
        /// chips / bumper / hold head / hold tail get box + sparks + dust, hold body ticks only get
        /// dust, and a mine only flashes the box when it was actually hit (judged miss).
        /// </summary>
        void EmitHitParticles()
        {
            var session = app.Session;
            if (session == null) return;

            double t = app.VisualTimeMs;
            var hits = session.JudgementsThisUpdate;
            // Chords and dense autoplay batches share one attack per update.
            bool playSound = settings.GameplayHitSound != 0 && settings.HitSoundVolume > 0;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (playSound && hit.Judge != Play.Judge.Miss &&
                    hit.Kind is Play.HitKind.Chip or Play.HitKind.Wide or Play.HitKind.HoldHead)
                {
                    editorHitSound.PlayImmediate(settings.GameplayHitSound, settings.HitSoundVolume);
                    playSound = false;
                }
                if (session.Autoplay && i + 1 < hits.Count && hit.SameEffect(hits[i + 1])) continue;
                feedback.Record(hit, app.LastJudgeAt, session.Autoplay ? 0 : session.LastUpdateMs - hit.NoteMs,
                    session.JudgeWindow(0));
                EmitHitParticles(in hit, t);
            }
        }

        /// <summary>
        /// cc_Step_1 creates the FC / AC celebration once, the frame every note has been judged:
        /// miss-free with no great or good is ALL CRITICAL, miss-free alone is FULL COMBO, and a run
        /// with a miss gets nothing.
        /// </summary>
        void UpdateFcAcOverlay()
        {
            if (fcEffectPlayed) return;
            var session = app.Session;
            if (session == null || session.NoteCount <= 0) return;
            if (app.State != App.AppState.Play) return;
            if (session.AccuracyCount < session.NoteCount) return;

            fcEffectPlayed = true;
            fcEffectStartMs = app.VisualTimeMs;
            fcEffectAllCritical = session.Miss == 0 && session.Great == 0 && session.Good == 0;
            fcAcOverlay.Reset();
        }

        /// <summary>
        /// Drives the four <c>o_pressindicator</c> beams. cc_Step_1 calls
        /// <c>indic[i].set(input_lane_check(i))</c> once per frame, so the tween only restarts on a
        /// real press or release. Autoplay has no physical key, so an auto-hit holds its lane for
        /// 80 ms to produce the same blip.
        /// </summary>
        void UpdatePressIndicators()
        {
            if (pressIndicators == null) return;
            double now = app.VisualTimeMs;
            pressIndicators.BackgroundAlpha = (float)noteMotion.BackgroundAlpha;
            pressIndicators.Opacity = settings.LaneBeamOpacity / 100f;
            pressIndicators.LegacyUi = view.LegacyUi;
            pressIndicators.AllisonStyle = view.GreenOverlay >= 0.5f;

            var session = app.Session;
            if (app.Autoplay && session != null && app.JudgedThisFrame)
            {
                foreach (var hit in session.JudgementsThisUpdate)
                {
                    if (hit.Lane < 0 || hit.Lane >= 4) continue;
                    if (hit.Kind == Play.HitKind.HoldTick) continue;
                    autoPressUntilMs[hit.Lane] = now + 80.0;
                }
            }

            for (int lane = 0; lane < 4; lane++)
            {
                bool held = laneHeld[lane] || now < autoPressUntilMs[lane];
                pressIndicators.SetPressed(lane, held, now);
            }
            pressIndicators.Render(now);
        }

        void EmitHitParticles(in Play.JudgedHit hit, double t)
        {
            EmitFieldHit(view, noteMotion, hit, t);
            int judge = (int)hit.Judge;
            // handle_judgement dispatches o_combodisplay's event_user(0) for every non-miss
            // judgement. Good advances neither combo nor max combo, but still has a popup and dust.
            if (judge >= 0 && judge < 4)
            {
                var session = app.Session;
                // The particle origin follows whatever the combo slot is showing (op_minusscore),
                // because the original measures string_width(combo_text) right after building it.
                string comboRaw = View.HudView.ComboDisplayText(settings.ComboDisplay, hit.ComboAfter,
                    session.Score, session.GameScore, session.MinusScore,
                    session.Accuracy, session.XAccuracy);
                float halfWidth = View.HudView.ComboDustOffsetForText(comboRaw);
                bool hideCombo = app.Vsm != null &&
                    Play.ModRead.At(app.Mods, app.Vsm, "hide_combo", t, 0.0) != 0.0;
                if (halfWidth > 0f && !hideCombo)
                {
                    // o_combodisplay draws its particles in the same Draw GUI event, after the text,
                    // so they belong to the fixed GUI layer and are never proxy-captured.
                    view.HitFx?.EmitComboDust(halfWidth, t, screenFixed: true);
                }
            }
        }

        static void EmitFieldHit(PlayfieldView view, Play.NoteMotionSnapshot noteMotion,
            in Play.JudgedHit hit, double t)
        {
            int lane = hit.Lane;
            int judge = (int)hit.Judge;
            // Wide bumpers are judged on their first covered column but their effects belong on the
            // middle of the bar (Custom Songs Mod lists the anchor-only position as a known bug).
            bool wide = lane >= 4 || hit.Covered != 0;
            float wideHalfWidth = hit.Covered != 0
                ? (float)(Play.WideBumper.Width(hit.Covered) * 0.5)
                : 0f;
            double noteDistance = noteMotion != null ? hit.NoteMs - noteMotion.ScrollTimeMs : 0.0;
            // One anchor for everything that sits on a note: the same function the note drawer
            // uses, so xoffset / fieldrot (and any future movement gimmick) move effects too.
            float rotationDeg;
            float x, y;
            double anchorX = 0.0, anchorY = 0.0;
            float fieldDeg = 0f;
            // Wide bars also follow the wide channel (xoffsetind7 / fieldrotind7 ...), so they take
            // the wide-aware anchor; everything else keeps the lane anchor.
            bool anchored = hit.Covered != 0
                ? Play.NoteFieldGeometry.TryWideJudgeAnchor(noteMotion, hit.Covered, lane,
                    hit.GroupId, noteDistance, out anchorX, out anchorY, out fieldDeg)
                : Play.NoteFieldGeometry.TryJudgeAnchor(noteMotion, lane, hit.GroupId, noteDistance,
                    0.0, out anchorX, out anchorY, out fieldDeg);
            if (anchored)
            {
                x = (float)anchorX;
                y = (float)(180.0 - anchorY);   // emitters take GameMaker-space y
                rotationDeg = fieldDeg;
            }
            else
            {
                x = view.LaneX(lane);
                y = 144f;
                rotationDeg = 0f;
            }

            // The GML passes three independent flags: indicator, square sparks and diamond dust.
            // Passive misses therefore get only the red box; a hold tick hit gets only dust.
            if (hit.Indicator)
                view.HitBoxes?.Emit(x, y, judge, wide, t, rotationDeg, wideHalfWidth);
            if (hit.Kind == Play.HitKind.HoldTick)
            {
                if (hit.Dust) view.HitFx?.EmitHoldTick(x, y, judge, t, lane, rotationDeg);
            }
            else if (hit.Particles || hit.Dust)
            {
                view.HitFx?.EmitHit(x, y, judge, wide, lane, t, hit.Particles, hit.Dust, rotationDeg);
            }
        }

        void HandleKeys()
        {
            switch (app.State)
            {
                case App.AppState.Play:
                    if (app.IsEditorTest && Input.GetKeyDown(KeyCode.Escape))
                    {
                        ReturnFromEditorTest();
                        break;
                    }
                    if (pauseView.IsClosing) break;   // let the close animation finish
                    if (!audioLoading &&
                        (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)))
                        TogglePause();
                    if (!app.IsRunning && !audioLoading && Input.GetKeyDown(KeyCode.R)) app.Restart();
                    if (!app.IsRunning && !audioLoading && Input.GetKeyDown(KeyCode.Q)) QuitToCharts();
                    if (app.IsRunning && Input.GetKeyDown(KeyCode.End)) app.OpenResults();
                    break;

                case App.AppState.Results:
                    if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Space) ||
                        Input.GetKeyDown(KeyCode.Return)) app.Restart();
                    if (Input.GetKeyDown(KeyCode.Escape)) QuitToCharts();
                    break;
            }
        }

        void TogglePause()
        {
            bool wasRunning = app.IsRunning;
            app.TogglePause();
            if (app.IsRunning)
            {
                // hard re-sync: resume audio exactly where the playhead is
                track.PlayFrom(app.NowMs);
                audioClock.Rebase(app.NowMs);
            }
            else
            {
                track.Pause();
                if (wasRunning) pauseView.Reset();
            }
        }

        void QuitToCharts()
        {
            if (app.IsEditorTest)
            {
                ReturnFromEditorTest();
                return;
            }
            app.ReturnToSongSelect();
            songSelectView.RequestFocus(false);
            track.Unload();
            audioLoading = false;
        }

        /// <summary>
        /// Item 8: the song-select preview. The original starts a looped <c>preview.ogg</c> (or the
        /// song's own audio when that file is missing) as soon as the cursor lands on a song, at
        /// <c>global.op_music_volume</c>, and hard-cuts it with <c>audio_stop_all()</c> whenever the
        /// selection changes or the room is left.
        ///
        /// Unity has to decode the whole ogg before it can play it (GameMaker streams), so the
        /// cursor has to rest for <see cref="PreviewSettleSeconds"/> first — otherwise scrolling
        /// through the list would decode a song per row. Everything else is copied verbatim: cut the
        /// old preview immediately, loop, start at 0, share the music volume.
        /// </summary>
        void TickSongPreview()
        {
            if (app == null || preview == null) return;
            preview.SetVolume(settings.MusicVolume / 100f);

            string wanted = introSong == null && app.State == App.AppState.SongSelect ? SelectedPreviewPath() : null;
            if (string.IsNullOrEmpty(wanted))
            {
                previewPendingPath = string.Empty;
                if (preview.HasClip || preview.IsPlaying) preview.Stop();
                return;
            }

            if (string.Equals(wanted, preview.CurrentPath, StringComparison.OrdinalIgnoreCase))
            {
                previewPendingPath = string.Empty;
                return;
            }

            if (!string.Equals(wanted, previewPendingPath, StringComparison.OrdinalIgnoreCase))
            {
                // new row under the cursor: the reference cuts the old track right here
                previewPendingPath = wanted;
                previewPendingSince = Time.unscaledTime;
                preview.Stop();
                return;
            }

            if (Time.unscaledTime - previewPendingSince < PreviewSettleSeconds) return;
            previewPendingPath = string.Empty;
            preview.Play(wanted);
        }

        string SelectedPreviewPath()
        {
            var songs = app.Songs;
            if (songs == null || songs.Count == 0) return null;
            SongEntry song = songs[Math.Min(app.SongIndex, songs.Count - 1)];
            return song?.PreviewPath;
        }

        // -------------------------------------------------------------- calibration
        static double DspNowMs() => AudioSettings.dspTime * 1000.0;

        void BeginCalibration()
        {
            if (calibration.Current == Play.CalibrationSession.Phase.Timing ||
                calibration.Current == Play.CalibrationSession.Phase.Visual) return;
            calibration.SetOffsets(settings.TimingOffsetMs, settings.VisualOffsetMs);
            calibration.Begin(Play.CalibrationSession.Phase.Timing, DspNowMs() + 350);
            calibrationClick.Stop();
            Debug.Log($"[Infinity/Creating] calibration start timing={settings.TimingOffsetMs:0} "
                + $"visual={settings.VisualOffsetMs:0} beat=0.5s loop=5 target=4");
        }

        /// <summary>
        /// Drives the calibration screen. Beat clicks are scheduled ahead in DSP time, presses are
        /// stamped with the DSP clock, so the measured offset covers the whole audio chain (the same
        /// thing the original measured against <c>current_time</c>).
        /// </summary>
        void TickCalibration()
        {
            if (app == null || app.State != App.AppState.Calibration) return;

            double now = DspNowMs();
            if (menuTransition.Active || calibration.Current == Play.CalibrationSession.Phase.Idle) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                LeaveCalibration();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                ConfirmCalibration(now);
                return;
            }
            if (Input.GetKeyDown(KeyCode.R) && (Input.GetKey(KeyCode.LeftControl) ||
                Input.GetKey(KeyCode.RightControl) || Array.IndexOf(laneKeyCodes, KeyCode.R) < 0))
            {
                calibrationClick.Stop();
                calibration.Begin(calibration.Current, now + CalibrationLookaheadMs);
                return;
            }

            int scheduled = calibration.PullTicks(now, CalibrationLookaheadMs, calibrationTicks);
            for (int i = 0; i < scheduled; i++)
            {
                double tickMs = calibrationTicks[i];
                calibrationClick.Schedule(tickMs / 1000.0,
                    calibration.IsTargetClick(tickMs));
            }

            bool sampled = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space);
            for (int lane = 0; lane < 4 && !sampled; lane++)
                sampled = Input.GetKeyDown(laneKeyCodes[lane]);
            if (sampled) calibration.Press(now);
        }

        void ConfirmCalibration(double now)
        {
            calibrationClick.Stop();
            int samples = calibration.SampleCount;
            bool finished = calibration.Confirm(now);
            settings.TimingOffsetMs = calibration.TimingOffsetMs;
            settings.VisualOffsetMs = calibration.VisualOffsetMs;
            settings.Clamp();
            ApplySettings();
            SaveSettings();
            Debug.Log($"[Infinity/Creating] calibration {(finished ? "done" : "timing")} "
                + $"timing={settings.TimingOffsetMs:0} visual={settings.VisualOffsetMs:0} "
                + $"samples={samples}");
            if (finished) LeaveCalibration();
        }

        void LeaveCalibration()
        {
            calibrationClick.Stop();
            calibration.Stop();
            NavigateMenu(app.CloseCalibration, true);
        }

        /// <summary>Stops the audio when the chart ends so the results screen is quiet.</summary>
        void ReactToStateChange()
        {
            if (app.State == lastState) return;
            if (lastState == App.AppState.Play && app.State != App.AppState.Play)
            {
                track.Unload();
                audioLoading = false;
            }
            if (app.State == App.AppState.Results) resultsView.Reset();
            if (app.State == App.AppState.Calibration) BeginCalibration();
            else if (lastState == App.AppState.Calibration)
            {
                calibration.Stop();
                calibrationClick.Stop();
            }
            lastState = app.State;
            UpdateActiveFrameRate();
        }

        void OnApplicationFocus(bool focused)
        {
            Debug.Log($"[Infinity/Creating] focus={focused} state={app?.State} "
                + $"running={app?.IsRunning} loading={audioLoading} capture={automatedCapture}");
            if (automatedCapture)
            {
                hasFocus = true;
                AudioListener.pause = false;
                UpdateActiveFrameRate();
                return;
            }
            if (focused)
            {
                hasFocus = true;
                AudioListener.pause = false;
                UpdateActiveFrameRate();
                return;
            }

            hasFocus = false;
            bool inPlay = app != null && app.State == App.AppState.Play;
            // op_pause_unfocus: cc_Step_1 only pauses on focus loss when the option is on, and the
            // original ships it disabled, so a background window keeps the chart running.
            if (inPlay && App.FocusPolicy.ShouldPause(settings.PauseUnfocus, inPlay))
            {
                if (app.IsRunning && !audioLoading) TogglePause();
                else track?.Pause();
            }
            AudioListener.pause = App.FocusPolicy.ShouldMuteAudio(settings.PauseUnfocus, inPlay);
            UpdateActiveFrameRate();
        }

        void OnDisable()
        {
            if (cam != null) cam.targetTexture = null;
        }

        void OnDestroy()
        {
            chartEditor.ClearPlots();
            DisposeGimmickPreview();
            gameplayCamera?.Dispose();
            skin?.ClearChartJacketCache();
            if (screenInvertMaterial != null) Destroy(screenInvertMaterial);
            editorHitSound?.Dispose();
            menuAtmosphere.Dispose();
            preview?.Stop();
            proxyComposite?.Dispose();
            particleGlow.Dispose();
            backgroundZoom.Dispose();
            distortedBackground.Dispose();
            textLayer?.Dispose();
            previewText?.Dispose();
            previewGlow.Dispose();
            previewDistortion.Dispose();
            previewZoom.Dispose();
            view?.DisposeSkins();
        }

        void OnApplicationPause(bool paused)
        {
            Debug.Log($"[Infinity/Creating] pause={paused} state={app?.State} "
                + $"running={app?.IsRunning} loading={audioLoading} capture={automatedCapture}");
            if (automatedCapture)
            {
                hasFocus = true;
                AudioListener.pause = false;
                UpdateActiveFrameRate();
                return;
            }
            if (paused)
            {
                OnApplicationFocus(false);
            }
            else
            {
                hasFocus = true;
                AudioListener.pause = false;
                UpdateActiveFrameRate();
            }
        }

        void UpdateActiveFrameRate()
        {
            QualitySettings.vSyncCount = settings.VSync ? 1 : 0;
            QualitySettings.maxQueuedFrames = settings.VSync ? 2 : 1;
            if (!hasFocus)
            {
                bool inPlay = app != null && app.State == App.AppState.Play;
                // A chart that keeps running in the background must keep the gameplay rate or its
                // input polling would fall behind the audio clock.
                bool background = App.FocusPolicy.UseBackgroundFrameRate(settings.PauseUnfocus, inPlay);
                Application.targetFrameRate = background ? BackgroundFrameRate : settings.GameplayFrameRate;
                return;
            }
            Application.targetFrameRate = app != null &&
                (app.State == App.AppState.Play || app.State == App.AppState.Calibration)
                ? settings.GameplayFrameRate
                : MenuFrameRate;
        }

        void OnApplicationQuit()
        {
            SyncEditorTuning(flush: true);
            TryWriteEditorDraft();
            Debug.Log("[Infinity/Creating] application quitting");
        }

        void OnChartStarted(SongEntry song, string difficulty)
        {
            feedback.Clear();
            // a new chart = a new timeline: anything still flying belongs to the previous one
            view.HitFx?.Clear();
            view.HitBoxes?.Clear();
            backgroundParticles?.Clear();
            backgroundParticles?.ConfigureJacket(app.JacketCatalog, app.Vsm, app.ChartStartMs);
            plauditeBurstLayer?.SetChart(app.Vsm);
            plauditeBurstLayer?.ConfigureJacket(app.JacketCatalog, app.Vsm);
            starLayer?.ConfigureJacket(app.JacketCatalog, app.Vsm);
            gimmickImages?.SetCatalog(app.Vsp);
            checkerLayer?.SetChart(app.Vsm);
            slashLayer?.SetChart(app.Vsm);
            sideThingLayer?.SetChart(app.Vsm);
            dfLayer?.SetChart(app.Vsm);
            starLayer?.SetChart(app.Vsm);
            fireworkLayer?.ResetScriptTriggers();
            sideThingLayer?.ResetScriptTriggers();
            view?.ResetScriptSkin();
            nativeOverlay?.ResetScriptTriggers();
            textLayer?.SetCatalog(app.Text);
            proxyComposite?.Clear();
            if (!app.IsEditorTest)
            {
                lastPlayedFolder = song.FolderRel;
                lastPlayedDifficulty = difficulty;
                SaveSettings();
            }
            // hold the playhead until the clip is decoded, otherwise the intro would be skipped
            audioLoading = true;
            app.SetPaused(true);
            if (chartAudioLoad != null) StopCoroutine(chartAudioLoad);
            chartAudioLoad = StartCoroutine(LoadAudioFor(song, app.Session, app.JacketCatalog));
        }

        void OnPlaybackJumped(double targetMs)
        {
            feedback.Clear();
            track.PlayFrom(targetMs);
            audioClock.Rebase(targetMs);

            view.HitFx?.Clear();
            view.HitBoxes?.Clear();
            backgroundParticles?.Clear();
            plauditeBurstLayer?.SetChart(app.Vsm);
            checkerLayer?.SetChart(app.Vsm);
            slashLayer?.SetChart(app.Vsm);
            sideThingLayer?.SetChart(app.Vsm);
            dfLayer?.SetChart(app.Vsm);
            starLayer?.SetChart(app.Vsm);
            proxyComposite?.Clear();

            Debug.Log($"[Infinity/Creating] jumpto_beat target={targetMs:F1}ms "
                + $"audio={track.PositionMs:F1}ms playing={track.IsPlaying}");
        }

        /// <summary>
        /// playspeed changed the chart multiplier; the clip pitch follows so the sound stays locked
        /// to the playhead. The clock was already re-anchored by the controller.
        /// </summary>
        void OnPlaybackSpeedChanged(double speed)
        {
            track.SetSpeed((float)speed);
            Debug.Log($"[Infinity/Creating] playspeed x{speed:F2} "
                + $"audio={track.PositionMs:F1}ms playhead={app.NowMs:F1}ms");
        }

        /// <summary>
        /// Loads the chart's music.ogg and hands the playhead over to the audio device once it is
        /// ready. The clock stays frozen until then, so the chart and the sound start together.
        /// </summary>
        System.Collections.IEnumerator LoadAudioFor(SongEntry song, Play.PlaySession expectedSession,
            BackgroundJacketCatalog jacketCatalog)
        {
            audioClock.AudioDriven = false;
            track.Unload();
            // the song may live in either root, so the scan already produced an absolute path
            string path = !string.IsNullOrEmpty(song.AudioPath)
                ? song.AudioPath
                : PreviewTrack.PathFor(app.ChartsRoot, song.FolderRel, song.Audio);
            yield return track.Load(path);

            int jacketsBefore = skin.CachedJacketCount;
            var jacketTimer = System.Diagnostics.Stopwatch.StartNew();
            int jacketPaths = 0;
            if (jacketCatalog != null)
            {
                foreach (string jacketPath in jacketCatalog.JacketPaths)
                {
                    if (app.State != App.AppState.Play ||
                        !ReferenceEquals(app.Session, expectedSession))
                        break;
                    jacketPaths++;
                    yield return skin.PreloadJacket(jacketPath);
                }
            }
            jacketTimer.Stop();
            if (introSong != null)
            {
                // Loading can outlast the hold. Always give the fade its own clock.
                introFadeAt = Math.Max(introSettledAt + 2.0, Time.realtimeSinceStartupAsDouble + .1);
                while (app.State == App.AppState.Play && ReferenceEquals(app.Session, expectedSession)
                    && Time.realtimeSinceStartupAsDouble < introFadeAt + IntroFadeSeconds)
                    yield return null;
                introSong = null;
            }

            if (app.State != App.AppState.Play || !ReferenceEquals(app.Session, expectedSession))
            {
                chartAudioLoad = null;
                audioLoading = false;
                track.Unload();
                yield break;
            }

            track.SetVolume(settings.MusicVolume / 100f);
            app.SetMusicDurationMs(track.LengthMs);
            audioClock.AudioDriven = track.HasClip;
            track.SetSpeed((float)app.MusicSpeed);
            track.PlayFrom(app.NowMs);
            audioClock.Rebase(app.NowMs);
            driftStep = 0;
            app.SetPaused(false);
            audioLoading = false;
            chartAudioLoad = null;

            if (track.HasClip)
                Debug.Log($"[Infinity/Creating] audio {song.FolderRel}  {track.LengthMs / 1000.0:F1}s  start={app.NowMs:F0}ms");
            else
                Debug.Log($"[Infinity/Creating] audio missing for {song.FolderRel}, running silent");
            if (jacketPaths > 0)
                Debug.Log($"[Infinity/Creating] jackets {song.FolderRel} "
                    + $"paths={jacketPaths} cached={skin.CachedJacketCount} "
                    + $"added={skin.CachedJacketCount - jacketsBefore} "
                    + $"preload={jacketTimer.ElapsedMilliseconds}ms");
        }

        /// <summary>One-shot audio/playhead drift probe at 1s, 2s and 3s of chart time (diagnostics only).</summary>
        int driftStep;
        void LogAudioDrift()
        {
            if (driftStep >= 3 || !track.HasClip) return;
            double target = (driftStep + 1) * 1000.0;
            if (app.NowMs < target) return;
            double drift = track.PositionMs - app.NowMs;
            Debug.Log($"[Infinity/Creating] drift @{target / 1000.0:F0}s  chart={app.NowMs:F1}ms  audio={track.PositionMs:F1}ms  diff={drift:F1}ms  playing={track.IsPlaying}");
            driftStep++;
        }

        // --------------------------------------------------------------------- UI
        readonly System.Random scriptRandom = new System.Random(20261127);

        readonly System.Collections.Generic.HashSet<string> unhandledCmpfCallbacks =
            new System.Collections.Generic.HashSet<string>(
                System.StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Unity-backed input for the mpf scripts. Lane reads go through the player key bindings;
        /// the raw keyboard and mouse reads ignore them, like the reference does.
        /// </summary>
        sealed class GameCmpfInput : Play.Cmpf.ICmpfInput
        {
            readonly Game game;

            public GameCmpfInput(Game game) { this.game = game; }

            public bool LanePressed(int lane)
                => lane >= 0 && lane < 4 && Input.GetKeyDown(game.laneKeyCodes[lane]);

            public bool LaneReleased(int lane)
                => lane >= 0 && lane < 4 && Input.GetKeyUp(game.laneKeyCodes[lane]);

            public bool LaneHeld(int lane)
                => lane >= 0 && lane < 4 && Input.GetKey(game.laneKeyCodes[lane]);

            /// <summary>
            /// Scripts pass GameMaker key codes (vk_shift 16, ord("M") 77, ...), so the number has
            /// to be translated before Unity can answer it. See <see cref="App.CmpfKeyMap"/>.
            /// </summary>
            public bool KeyState(int keyCode, int state) => App.CmpfKeyMap.IsDown(keyCode, state);

            public bool MouseButton(int button, int state)
            {
                // Script buttons: 0 left, 1 middle, 2 right, 3 any. Unity: 0 left, 1 right, 2 middle.
                if (button == 3)
                {
                    for (int i = 0; i < 3; i++)
                        if (MouseButton(i, state)) return true;
                    return false;
                }
                int unity = button == 1 ? 2 : button == 2 ? 1 : 0;
                switch (state)
                {
                    case 0: return Input.GetMouseButtonDown(unity);
                    case 1: return Input.GetMouseButtonUp(unity);
                    default: return Input.GetMouseButton(unity);
                }
            }

            public bool WheelUp() => Input.mouseScrollDelta.y > 0.01f;

            public bool WheelDown() => Input.mouseScrollDelta.y < -0.01f;

            public void MousePosition(out double x, out double y)
            {
                float grid = Mathf.Min(Screen.width / 320f, Screen.height / 180f);
                float originX = (Screen.width - 320f * grid) * 0.5f;
                float originY = (Screen.height - 180f * grid) * 0.5f;
                Vector3 pointer = Input.mousePosition;
                x = (pointer.x - originX) / grid;
                // Room space grows downward, screen space grows upward.
                y = 180.0 - (pointer.y - originY) / grid;
            }
        }
        /// <summary>
        /// Sink for write_log: one line to the player log and to log_mpf.[chart].[difficulty].log
        /// next to the build, so a chart author can read it without the console.
        /// </summary>
        void AppendCmpfLog(string line)
        {
            Debug.Log("[Infinity/Creating] cmpf log: " + line);
            AppendCmpfLogFile("log_mpf", line);
        }

        /// <summary>
        /// Runtime errors of the room scripts, written to
        /// <c>mpfruntime.[chart].[difficulty].log</c> exactly like updateMod.gml does.
        /// </summary>
        void AppendCmpfRuntimeLog(string line)
        {
            Debug.Log("[Infinity/Creating] cmpf runtime: " + line);
            AppendCmpfLogFile("mpfruntime", line);
        }

        /// <summary>
        /// Both cmpf log files are named after the loaded chart and difficulty: the reference uses
        /// <c>[chart id].[difficulty]</c>, so a chart's own logs never mix with another chart's.
        /// </summary>
        void AppendCmpfLogFile(string prefix, string line)
        {
            try
            {
                System.IO.File.AppendAllText(CmpfLogPath(prefix), line + "\n");
            }
            catch (System.Exception)
            {
                // Logging must never take the chart down.
            }
        }

        string CmpfLogPath(string prefix)
        {
            string directory = System.IO.Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrEmpty(directory)) directory = ".";
            string chart = app?.PlayingSong?.FolderRel;
            string difficulty = app?.PlayingDifficulty;
            if (string.IsNullOrEmpty(chart)) chart = "chart";
            if (string.IsNullOrEmpty(difficulty)) difficulty = "diff";
            return System.IO.Path.Combine(directory,
                prefix + "." + LogNamePart(chart) + "." + LogNamePart(difficulty) + ".log");
        }

        /// <summary>Keeps a chart id usable as one file-name segment on every platform.</summary>
        static string LogNamePart(string text)
        {
            if (string.IsNullOrEmpty(text)) return "unknown";
            var builder = new System.Text.StringBuilder(text.Length);
            foreach (char character in text)
            {
                bool illegal = character == '/' || character == '\\' || character == ':' ||
                               Array.IndexOf(System.IO.Path.GetInvalidFileNameChars(), character) >= 0;
                builder.Append(illegal ? '_' : character);
            }
            return builder.ToString();
        }
        /// <summary>
        /// Hands script-raised callback triggers to the layers that can render them. Anything not
        /// consumed yet is reported once so a chart author sees which gimmick is still missing.
        /// </summary>
        void DrainCmpfTriggers()
        {
            var scheduler = app?.CmpfHost?.Scheduler;
            if (scheduler == null) return;
            while (scheduler.TryTakeTrigger(out Play.Cmpf.CmpfTrigger trigger))
            {
                if (RouteCmpfTrigger(trigger)) continue;
                if (unhandledCmpfCallbacks.Add(trigger.Name))
                    Debug.Log("[Infinity/Creating] cmpf callback '" + trigger.Name
                        + "' has no handler yet; the trigger was dropped");
            }
        }

        /// <summary>
        /// Dispatches one script trigger. Both phases are routed: a gimmick that only has a start
        /// behaviour consumes its end trigger as a no-op instead of being reported as unhandled.
        /// </summary>
        bool RouteCmpfTrigger(in Play.Cmpf.CmpfTrigger trigger)
        {
            double now = app.GimmickTimeMs;
            bool isStart = trigger.Phase == Play.Cmpf.CmpfTriggerPhase.Start;
            switch ((trigger.Name ?? string.Empty).ToLowerInvariant())
            {
                case "slash_anycol":
                case "slash_anycol_new":
                case "lr_slash":
                    if (!isStart) return true;
                    return slashLayer != null &&
                           slashLayer.TriggerSlash(trigger.Name, now, now, trigger.Val1,
                               trigger.Val2);

                case "sc_firework":
                    if (!isStart) return true;
                    return fireworkLayer != null &&
                           fireworkLayer.TriggerFirework(app.Vsm, now, trigger.Val1,
                               trigger.Val2);

                case "sc_firework_color":
                    if (isStart) fireworkLayer?.SetScriptColors(trigger.Val1, trigger.Val2);
                    return true;

                case "sg_endblip":
                    if (isStart) nativeOverlay?.TriggerEndBlip(now);
                    return true;

                case "sg_endblip_destroy":
                    if (isStart) nativeOverlay?.TriggerEndBlipDestroy(now);
                    return true;

                case "unraveling_sidething":
                case "sides":
                case "astellion_sidething":
                case "apocalypse_sidething":
                case "apocalpyse_sidething":
                case "lr_sides_blue":
                case "lr_sides_red":
                case "lr_sides_rev_blue":
                case "lr_sides_rev_red":
                    if (!isStart) return true;
                    return sideThingLayer != null &&
                           sideThingLayer.TriggerSideThing(trigger.Name, now);

                case "df_sideline2":
                    if (!isStart) return true;
                    return dfLayer != null && dfLayer.TriggerSideLine2(now);

                case "plaudite_pburst":
                    if (!isStart) return true;
                    return plauditeBurstLayer != null &&
                           plauditeBurstLayer.TriggerBurst(now, trigger.Val1, trigger.Val2);

                case "angelstar_checker_set":
                    if (!isStart) return true;
                    return checkerLayer != null && checkerLayer.TriggerRefresh();

                case "jumpto_beat":
                    if (!isStart) return true;
                    return app.JumpToBeat(trigger.Val2);

                case "playspeed":
                    if (!isStart) return true;
                    return app.MultiplyMusicSpeed(trigger.Val2);

                case "jumpto_s":
                    if (!isStart) return true;
                    return app.JumpToSeconds(trigger.Val2, trigger.Val1 != 0);

                case "recolor":
                    if (!isStart) return true;
                    return Play.GimmickRecolor.Trigger(app.Mods, scriptRandom);

                case "bgparticles200":
                    if (isStart) app.Mods.Write("bgparticles200", trigger.Val2 >= .5 ? 1 : 0);
                    return true;

                case "uimode":
                    if (isStart) app.Mods.Write("uimode", trigger.Val2 >= .5 ? 1 : 0);
                    return true;

                case "changeskin":
                    if (!isStart) return true;
                    return view != null &&
                           view.TriggerSkinChange(trigger.Val2, now, app.SkinChangeEnabled);

                default:
                    return false;
            }
        }

        /// <summary>
        /// Font for the cmpf message overlay. The built-in label font has no CJK glyphs, so a
        /// chart's Chinese short_msg text would draw as nothing; take the same OS font the menus
        /// use.
        /// </summary>
        Font CmpfMessageFont()
        {
            if (cmpfMessageFont != null) return cmpfMessageFont;
            try
            {
                cmpfMessageFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 32);
            }
            catch (System.Exception)
            {
                cmpfMessageFont = null;
            }
            if (cmpfMessageFont == null)
                cmpfMessageFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return cmpfMessageFont;
        }

        Font cmpfMessageFont;

        void DrawCmpfMessages()
        {
            var queue = app?.CmpfHost?.Messages;
            if (queue == null || queue.Count == 0 || Event.current.type != EventType.Repaint) return;

            // o_small_gmk_msg_dialog uses the 320 x 180 room's pixel coordinates.
            float scale = Mathf.Min(Screen.width / 320f, Screen.height / 180f);
            float right = (Screen.width + 320f * scale) * 0.5f;
            float top = (Screen.height - 180f * scale) * 0.5f;
            float padding = 4f * scale;
            float border = scale;
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(1, Mathf.RoundToInt(8f * scale)),
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(),
                wordWrap = true,
                font = CmpfMessageFont(),
            };
            Color oldColor = GUI.color;
            for (int i = 0; i < queue.Count; i++)
            {
                var message = queue[i];
                var content = new GUIContent(message.Text);
                float textWidth = Mathf.Clamp(Mathf.Ceil(style.CalcSize(content).x), 1f, 304f * scale);
                float width = textWidth + 2f * padding;
                float height = style.CalcHeight(content, textWidth) + 2f * padding;
                float x = Mathf.Lerp(right - width - 8f * scale, right + 20f * scale,
                    (float)message.OffscreenFraction(app.GimmickTimeMs));
                float y = top + (40f + 30f * message.Slot) * scale;
                var rect = new Rect(x, y, width, height);
                GUI.color = Color.white;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(x + border, y + border, width - 2f * border,
                    height - 2f * border), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x + padding, y + padding, textWidth, height - 2f * padding),
                    content, style);
            }
            GUI.color = oldColor;
        }
        void OnGUI()
        {
            if (introSong != null && app.State != App.AppState.SongSelect && app.State != App.AppState.Play)
                introSong = null;
            if (introSong != null)
            {
                if (Event.current.type == EventType.Repaint) DrawSongIntro();
                return;
            }
            bool menu = app.State == App.AppState.MainMenu ||
                        app.State == App.AppState.SongSelect ||
                        app.State == App.AppState.Settings ||
                        app.State == App.AppState.Calibration;
            if (!menu)
            {
                DrawUi();
                if (Event.current.type == EventType.Repaint && app.State == App.AppState.Play &&
                    !audioLoading && Play.ModRead.At(app.Mods, app.Vsm, VsmTimeline.ScreenInvertMod,
                        app.GimmickTimeMs, 0) == 1)
                    DrawScreenInvert(new Rect(0, 0, Screen.width, Screen.height));
                return;
            }

            try
            {
                menuTransition.BeginGui();
                menuAtmosphere.DrawBackground();
                DrawUi();
            }
            finally
            {
                menuTransition.EndGui();
            }
        }

        void DrawScreenInvert(Rect area)
        {
            if (screenInvertMaterial == null)
            {
                var shader = Shader.Find("InfinityCreating/SlashInvert");
                if (shader == null || !shader.isSupported) return;
                screenInvertMaterial = new Material(shader) { name = "Screen Invert" };
            }

            // Invert the backbuffer after the gameplay composite, HUD and overlays have drawn.
            Graphics.DrawTexture(area,
                Texture2D.whiteTexture, new Rect(0, 0, 1, 1), 0, 0, 0, 0, Color.white, screenInvertMaterial);
        }

        void NavigateMenu(Action navigate, bool returning = false)
        {
            menuTransition.Request(navigate, Time.unscaledTime, returning);
        }

        void DrawUi()
        {
            switch (app.State)
            {
                case App.AppState.MainMenu:
                {
                    SongEntry last = FindSong(lastPlayedFolder);
                    mainMenuView.Draw(menuAtmosphere, last, lastPlayedDifficulty, skin, last != null, app.LastError,
                        () => NavigateMenu(() => OpenSongSelect(false)),
                        () => NavigateMenu(() => OpenSongSelect(true)),
                        () => NavigateMenu(app.OpenSettings), () => NavigateMenu(OpenNewChart),
                        QuitApplication);
                    break;
                }

                case App.AppState.SongSelect:
                    songSelectView.Draw(menuAtmosphere, app.Songs, app.SongIndex, app.DiffIndex, skin, app.LastError,
                        app.SelectSong, app.SelectDifficulty, BeginSongIntro,
                        () => NavigateMenu(app.OpenMainMenu, true),
                        () => NavigateMenu(app.OpenSettings), RefreshLibraryFromDisk,
                        () => NavigateMenu(OpenSelectedChart), ImportSongPackage, songPackageImport != null);
                    break;

                case App.AppState.ChartEditor:
                    chartEditor.Draw(skin, CloseChartEditor, SaveEditorChart, ToggleEditorAudio,
                        SeekEditor, TestEditorChart, CreateEditorSong, SwitchEditorDifficulty, ChooseEditorFile);
                    break;

                case App.AppState.Settings:
                {
                    var result = settingsView.Draw(menuAtmosphere, settings, displayResolutions,
                        detectedSongRoots);
                    ApplySettingsResult(result);
                    break;
                }

                case App.AppState.Calibration:
                    calibrationView.Draw(menuAtmosphere, calibration, DspNowMs(), app.LastError,
                        Array.IndexOf(laneKeyCodes, KeyCode.R) >= 0);
                    break;

                case App.AppState.Results:
                    HandleResultsAction(resultsView.Draw(BuildResults(), skin, menuAtmosphere));
                    break;

                default:
                    if (audioLoading)
                    {
                        DrawLoading();
                        break;
                    }
                    // The world-space HUD participates in GMK sorting. Keep the old OnGUI HUD
                    // only as the no-art/placeholder fallback. Pause always replaces it.
                    if (app.IsRunning)
                    {
                        if (proxyComposite.Active)
                        {
                            if (Event.current.type == EventType.Repaint)
                            {
                                proxyComposite.Draw();
                                nativeOverlay.Draw(app.Vsm, app.GimmickTimeMs,
                                    app.Vsm?.BeatAtTime(app.GimmickTimeMs) ?? 0.0, app.Mods);
                                dfLayer.DrawFixed(app.Vsm, app.GimmickTimeMs);
                                if (hudWorld.HasArt)
                                    hud.DrawFixed(BuildHud());
                                else
                                    hud.Draw(BuildHud());
                                // o_combodisplay draws its dust after the combo text, so it has to
                                // come last in both HUD paths or the digits cover it.
                                view.HitFx?.DrawFixedComboDust();
                            }
                        }
                        else
                        {
                            if (Event.current.type == EventType.Repaint)
                            {
                                if (!hudWorld.HasArt) hud.Draw(BuildHud());
                                nativeOverlay.Draw(app.Vsm, app.GimmickTimeMs,
                                    app.Vsm?.BeatAtTime(app.GimmickTimeMs) ?? 0.0, app.Mods);
                                dfLayer.DrawFixed(app.Vsm, app.GimmickTimeMs);
                                view.HitFx?.DrawFixedComboDust();
                            }
                        }
                        if (Event.current.type == EventType.Repaint)
                            nativeOverlay.DrawEndBlip(app.Vsm, app.GimmickTimeMs);
                        if (Event.current.type == EventType.Repaint && fcEffectPlayed)
                        {
                            var session = app.Session;
                            fcAcOverlay.Draw(new FcAcState
                            {
                                Active = session != null && session.Miss == 0,
                                AllCritical = fcEffectAllCritical,
                                AgeMs = app.VisualTimeMs - fcEffectStartMs,
                                ParticleDensity = settings.BackgroundParticleDensity,
                            }, skin);
                        }
                        DrawCmpfMessages();
                    }
                    else
                    {
                        HandlePauseAction(pauseView.Draw(BuildPause(), menuAtmosphere));
                    }
                    break;
            }
        }

        void OpenSongSelect(bool focusSearch)
        {
            app.OpenSongSelect();
            songSelectView.RequestFocus(focusSearch);
            track.Unload();
        }

        void RefreshLibraryFromDisk()
        {
            // Re-resolve every time: a portable Charts directory may be created after startup,
            // especially during the first run or while the game is waiting on song select.
            RefreshChartLibrary(true);
            ScanPortableSongPackages();
        }

        void ApplySettingsResult(in SettingsResult result)
        {
            if (result.Changed)
            {
                App.AppSettings next = result.Settings.Clone();
                next.Clamp();
                bool displayChanged = !Mathf.Approximately((float)next.ResolutionWidth, settings.ResolutionWidth) ||
                                      !Mathf.Approximately((float)next.ResolutionHeight, settings.ResolutionHeight) ||
                                      next.Fullscreen != settings.Fullscreen;
                if (next.EditorHitSample != settings.EditorHitSample)
                    editorHitSound.PlayImmediate(next.EditorHitSample, next.HitSoundVolume);
                if (next.GameplayHitSound != 0 && next.GameplayHitSound != settings.GameplayHitSound)
                    editorHitSound.PlayImmediate(next.GameplayHitSound, next.HitSoundVolume);
                settings = next;
                ApplySettings();
                if (displayChanged) ApplyDisplaySettings();
            }
            if (result.Commit) SaveSettings();
            if (result.Command == SettingsCommand.ReloadLibrary) RefreshLibraryFromDisk();
            if (result.Command == SettingsCommand.Back) NavigateMenu(app.CloseSettings, true);
            if (result.Command == SettingsCommand.Calibrate)
                NavigateMenu(() =>
                {
                    app.OpenCalibration();
                    BeginCalibration();
                });
        }

        void HandlePauseAction(PauseAction action)
        {
            switch (action)
            {
                case PauseAction.Resume:
                    if (!app.IsRunning) TogglePause();
                    break;
                case PauseAction.Restart:
                    app.Restart();
                    break;
                case PauseAction.Exit:
                    QuitToCharts();
                    break;
            }
        }

        void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        SongEntry introSong;
        string introDiff, introLevel, introMapper, introIllustrator;
        const float IntroEnterSeconds = .42f;
        const float IntroFadeSeconds = .23f;
        float introElapsed;
        double introSettledAt, introFadeAt;
        Font introFont;

        void BeginSongIntro()
        {
            if (introSong != null || app.CurrentSong == null) return;
            if (string.IsNullOrEmpty(app.CurrentDifficulty)) return;
            introSong = app.CurrentSong;
            introDiff = app.CurrentDifficulty;
            introSong.DifficultyDisplay.TryGetValue(introDiff, out introLevel);
            string folder = introSong.FolderOfChart(introDiff);
            string Read(string key) => ChartLibrary.ReadJsonString(Path.Combine(folder, "info.json"), key)
                ?? ChartLibrary.ReadJsonString(Path.Combine(folder, "shatterinfo.json"), key);
            int slot = SongEntry.InfoSlot(introDiff);
            introMapper = (slot > 0 ? Read("note_designer_" + slot) : null) ?? Read("note_designer");
            introIllustrator = Read("jacket_artist");
            introElapsed = 0;
            introSettledAt = 0;
            introFadeAt = double.PositiveInfinity;
            StartCoroutine(PrepareSong());
        }

        System.Collections.IEnumerator PrepareSong()
        {
            // Resume on Update after the final entrance frame has actually been drawn.
            while (introSong != null && app.State == App.AppState.SongSelect && introSettledAt == 0)
                yield return null;
            if (introSong == null || app.State != App.AppState.SongSelect || app.CurrentSong != introSong ||
                app.CurrentDifficulty != introDiff || !app.StartPlay()) introSong = null;
        }

        void DrawSongIntro()
        {
            if (introFont == null)
                introFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Yu Gothic UI", "Arial" }, 32);
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            float t = introElapsed;
            float enter = 1 - Mathf.Pow(1 - t / IntroEnterSeconds, 3);
            Color ink = new Color(.025f,.035f,.075f);
            Color ice = new Color(.31f,.96f,1);
            Color muted = new Color(.66f,.74f,.83f);
            Color white = Color.white;
            Color accent = SongEntry.BadgeOf(introDiff) switch
            {
                0 => new Color(.42f,1,.65f), 1 => ice, 2 => new Color(1,.32f,.46f),
                3 => new Color(.83f,.52f,1), _ => white
            };
            void Box(float x,float y,float w,float h,Color c)
            {
                GUI.color = c;
                GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
            }
            var style = new GUIStyle(GUI.skin.label) { font = introFont, padding = new RectOffset(),
                wordWrap = false, clipping = TextClipping.Clip };
            void Label(string text,float x,float y,float width,int size,Color c,bool bold = false)
            {
                if (string.IsNullOrWhiteSpace(text) || text == "null") text = "—";
                var content = new GUIContent(text);
                style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                style.fontSize = size;
                float measured = style.CalcSize(content).x;
                if (measured > width) style.fontSize = Mathf.Max(16,Mathf.FloorToInt(size * width / measured));
                style.alignment = TextAnchor.MiddleLeft;
                style.normal.textColor = c;
                GUI.color = white;
                GUI.Label(new Rect(x,y,width,size * 1.55f),content,style);
            }
            try
            {
                Box(0,0,Screen.width,Screen.height,ink);
                var art = skin.ChartJacket(introSong);
                if (art != null)
                {
                    GUI.color = new Color(.23f,.24f,.32f);
                    GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),art,ScaleMode.ScaleAndCrop);
                    Box(0,0,Screen.width,Screen.height,new Color(.015f,.025f,.065f,.61f));
                }
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-1600*scale)/2,(Screen.height-900*scale)/2,0),
                    Quaternion.identity,new Vector3(scale,scale,1));
                var flat = GUI.matrix;
                GUIUtility.RotateAroundPivot(14,new Vector2(746,450));
                Box(726,-150,800,1200,new Color(.026f,.036f,.078f,.77f));
                Box(709,-150,3,1200,accent);
                Box(717,-150,1,1200,white);
                GUI.matrix = flat;
                Label("INFINITY  /  CREATING",88,34,550,22,white,true);
                Box(88,91,1424,1,new Color(1,1,1,.33f));
                Box(88,88,180,4,ice);
                float x = 88 - 32*(1-enter);
                Box(x+12,163,600,600,accent);
                Box(x-3,146,606,606,white);
                Box(x,149,600,600,ink);
                if (art != null)
                {
                    GUI.color = white;
                    GUI.DrawTexture(new Rect(x,149,600,600),art,ScaleMode.ScaleToFit);
                }
                else Label("i / c",x+146,315,420,158,ice,true);
                float left = 824 + 36*(1-enter);
                Box(left,169,254,48,accent);
                Label(introDiff.ToUpperInvariant()+"   "+introLevel,left+16,173,222,25,ink,true);
                if (!string.IsNullOrWhiteSpace(introSong.BpmDisplay))
                    Label("BPM   "+introSong.BpmDisplay,left+290,175,360,22,muted,true);
                Label(introSong.Title,left-4,241,684,74,white,true);
                Label(introSong.Artist,left,356,670,34,ice,true);
                Box(left,452,658,1,new Color(1,1,1,.28f));
                Label("NOTE DESIGN",left,494,650,17,accent,true);
                Label(introMapper,left,529,670,33,white,true);
                Label("JACKET ART",left,621,650,17,accent,true);
                Label(introIllustrator,left,656,670,33,white,true);
                Box(88,809,1424,2,new Color(1,1,1,.2f));
                Box(88,808,1424*enter,4,ice);
                Label("NOW PLAYING",88,834,420,18,ice,true);
                for (int i=0;i<40;i++)
                {
                    float h = 5 + 19*Mathf.Abs(Mathf.Sin(t*5-i*.42f)*Mathf.Cos(t*3+i*.63f));
                    Box(1195+i*8,850-h/2,4,h,i%5==0 ? accent : ice);
                }
                // Cap animation steps so first-frame font or jacket work cannot eat the slide.
                double now = Time.realtimeSinceStartupAsDouble;
                if (t < IntroEnterSeconds)
                    introElapsed = Mathf.Min(IntroEnterSeconds, t + Mathf.Min(Time.unscaledDeltaTime, .04f));
                else if (introSettledAt == 0)
                    introSettledAt = now;
                if (now > introFadeAt)
                {
                    GUI.matrix = oldMatrix;
                    float fade = Mathf.Clamp01((float)(now - introFadeAt) / IntroFadeSeconds);
                    Box(0,0,Screen.width,Screen.height,new Color(0,0,0,fade));
                }
            }
            finally { GUI.matrix = oldMatrix; GUI.color = oldColor; }
        }

        void DrawLoading()
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Screen.height * 0.028f),
                fontStyle = FontStyle.Bold,
            };
            GUI.color = new Color(0.9f, 0.95f, 1f);
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "正在加载谱面与音频…", style);
            GUI.color = Color.white;
        }

        HudState BuildHud()
        {
            var s = new HudState
            {
                LegacyUi = view.LegacyUi,
                NowMs = app.NowMs,
                DurationMs = app.DurationMs,
                Autoplay = app.Autoplay,
                NoteSpeed = (int)view.NoteSpeed,
                TimingOffsetMs = settings.TimingOffsetMs,
                VisualOffsetMs = settings.VisualOffsetMs,
                GimmickOffsetMs = settings.GimmickOffsetMs,
                UiAlpha = app.Vsm != null
                    ? (float)Math.Clamp(Play.ModRead.At(app.Mods, app.Vsm, "uialpha", app.GimmickTimeMs, 1.0), 0.0, 1.0)
                    : 1f,
                ChromeAlpha = proxyComposite != null && proxyComposite.Active
                    && !hudWorld.HasArt
                    ? proxyComposite.Composition.ChromeAlpha
                    : 1f,
                ComboAlpha = 1f,
                HideCombo = app.Vsm != null &&
                    Play.ModRead.At(app.Mods, app.Vsm, "hide_combo", app.GimmickTimeMs, 0.0) != 0.0,
                JudgementStyle = (Play.JudgementStyle)settings.JudgementStyle,
                TextJudgements = settings.TextJudgements,
                Feedback = feedback,
                ComboDisplay = settings.ComboDisplay,
                FcAcIndicator = settings.FcAcIndicator,
                JudgementCounter = settings.JudgementCounter,
                Pacemaker = settings.Pacemaker,
                EscapeKey = app.IsEditorTest ? "Space" : View.HudView.EscapeLabel,
            };

            if (app.Session != null && app.Chart != null)
            {
                var song = app.PlayingSong;
                s.Title = song.Title;
                s.Difficulty = app.PlayingDifficulty;
                s.Folder = song.FolderRel;
                s.Artist = song.Artist;
                s.DifficultyBadge = SongEntry.BadgeOf(app.PlayingDifficulty);
                s.DifficultyNumberFrame = NumberFrameOf(song, app.PlayingDifficulty);
                s.Score = app.Session.Score;
                s.GameScore = app.Session.GameScore;
                s.MinusScore = app.Session.MinusScore;
                s.XAccuracy = app.Session.XAccuracy;
                s.PacePercent = app.Session.PacePercent;
                s.Accuracy = app.Session.Accuracy;
                s.Combo = app.Session.Combo;
                s.MaxCombo = app.Session.MaxCombo;
                s.Acrit = app.Session.Acrit;
                s.Crit = app.Session.Crit;
                s.Great = app.Session.Great;
                s.Good = app.Session.Good;
                s.Miss = app.Session.Miss;
                s.NoteCount = app.Session.NoteCount;
                s.Judge = app.LastJudge;
                s.JudgeAgeMs = app.NowMs - app.LastJudgeAt;
                s.JudgeTexture = app.LastJudge >= 0 ? JudgementArt(app.LastJudge) : null;
                // The closing banner replaces the judgement popup so the two do not overlap.
                if (app.EndStarted)
                {
                    s.HideCombo = true;
                    s.Judge = -1;
                    s.JudgeTexture = null;
                }
            }

            return s;
        }

        PauseState BuildPause()
        {
            return new PauseState
            {
                NowMs = app.NowMs,
                DurationMs = app.DurationMs,
                Title = app.PlayingSong?.Title ?? string.Empty,
                Difficulty = app.PlayingDifficulty,
                EditorTest = app.IsEditorTest,
                Error = app.LastError,
            };
        }

        /// <summary>
        /// sp_newdifficultynumbers frames: plain levels are the number itself; "N+" uses 19..27
        /// (cc_Draw_0: "9+"=19 ... "17+"=27).
        /// </summary>
        static int NumberFrameOf(SongEntry song, string difficulty)
        {
            string shown;
            if (song == null || !song.DifficultyDisplay.TryGetValue(difficulty, out shown) || string.IsNullOrEmpty(shown))
                shown = difficulty;

            if (shown.EndsWith("+", StringComparison.Ordinal))
            {
                if (int.TryParse(shown.TrimEnd('+'), out int plus)) return plus >= 9 && plus <= 17 ? plus + 10 : 0;
                return 0;
            }
            if (int.TryParse(shown, out int level)) return Mathf.Clamp(level, 0, 27);
            return 0;
        }

        void HandleResultsAction(ResultsAction action)
        {
            switch (action)
            {
                case ResultsAction.Retry:
                    app.Restart();
                    break;
                case ResultsAction.Back:
                    QuitToCharts();
                    break;
            }
        }

        ResultsState BuildResults()
        {
            var session = app.Session;
            var song = app.PlayingSong;
            bool allCrit = session != null && session.Miss == 0 && session.Good == 0 &&
                           session.Great == 0 && session.Crit == 0 && session.Acrit == session.NoteCount;
            return new ResultsState
            {
                Song = song,
                Title = song != null ? song.Title : string.Empty,
                Difficulty = app.PlayingDifficulty,
                EditorTest = app.IsEditorTest,
                Error = app.LastError,
                Score = session != null ? session.Score : 0,
                Accuracy = session != null ? session.Accuracy : 0,
                Acrit = session != null ? session.Acrit : 0,
                Crit = session != null ? session.Crit : 0,
                Great = session != null ? session.Great : 0,
                Good = session != null ? session.Good : 0,
                Miss = session != null ? session.Miss : 0,
                MaxCombo = session != null ? session.MaxCombo : 0,
                NoteCount = session != null ? session.NoteCount : 0,
                Judged = session != null ? session.Acrit + session.Crit + session.Great + session.Good + session.Miss : 0,
                TimingOffsetMs = settings.TimingOffsetMs,
                VisualOffsetMs = settings.VisualOffsetMs,
                GimmickOffsetMs = settings.GimmickOffsetMs,
                NoteSpeed = (int)view.NoteSpeed,
                AllCritical = allCrit,
                FullCombo = session != null && session.Miss == 0,
                ElapsedMs = app.NowMs,
            };
        }
    }
}
