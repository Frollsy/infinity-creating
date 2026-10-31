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
    public sealed class Game : MonoBehaviour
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
        [Tooltip("Dev = original sprites from data.win; Placeholder = procedural look for public builds")]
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

        static string GameRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string ContentRoot => Path.Combine(GameRoot, "Content");
        static string SavePath => Path.Combine(GameRoot, SaveDirectoryName, SaveFileName);

        App.AppController app;
        App.AppSettings settings = new App.AppSettings();
        PlayfieldView view;
        BackgroundParticleView backgroundParticles;
        GimmickImageView gimmickImages;
        ProxyCompositeView proxyComposite;
        SkinProvider skin;
        Camera cam;
        readonly HudView hud = new HudView();
        HudSpriteView hudWorld;
        readonly MainMenuView mainMenuView = new MainMenuView();
        readonly SongSelectView songSelectView = new SongSelectView();
        readonly SettingsView settingsView = new SettingsView();
        readonly PauseView pauseView = new PauseView();
        readonly ResultsView resultsView = new ResultsView();
        readonly List<Vector2Int> displayResolutions = new List<Vector2Int>(16);
        Play.PlaySession boundSession;
        App.AppState lastState = App.AppState.Boot;
        string lastPlayedFolder = string.Empty;
        string lastPlayedDifficulty = string.Empty;
        bool audioLoading;
        bool hasFocus = true;
        readonly bool[] laneHeld = new bool[4];
        readonly bool[] lanePressed = new bool[4];
        readonly KeyCode[] laneKeyCodes =
            { KeyCode.D, KeyCode.F, KeyCode.J, KeyCode.K };

        App.AudioClock audioClock;
        Audio.TrackPlayer track;
        Play.NoteMotionSnapshot noteMotion;
        IReadOnlyList<Play.ImageMotionSnapshot> imageMotion = Array.Empty<Play.ImageMotionSnapshot>();
        string debugCapturePath;
        double debugCaptureAtMs = -1.0;
        bool debugCaptureStarted;

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            Application.runInBackground = false;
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
            view.Init(transform, skin);
            view.HitBoxes = new HitBoxLayer(transform);
            var dustFrames = new[] { skin.Dust(0), skin.Dust(1), skin.Dust(2), skin.Dust(3) };
            if (dustFrames[0] == null) dustFrames = ProceduralSkinAssets.DustFrames();
            var sparkFrames = new[]
            {
                skin.NoteParticle(0), skin.NoteParticle(1), skin.NoteParticle(2),
                skin.NoteParticle(3), skin.NoteParticle(4),
            };
            if (sparkFrames[0] == null) sparkFrames = ProceduralSkinAssets.SparkFrames();
            view.HitFx = new HitParticles(transform, sparkFrames, dustFrames);
            backgroundParticles = new BackgroundParticleView(transform, skin, dustFrames);
            gimmickImages = new GimmickImageView(transform, skin);
            proxyComposite = new ProxyCompositeView();
            view.Gimmicks = proxyComposite;

            string chartsRoot = ResolveChartsRoot(customSongsRoot);

            // audio drives the playhead (M1); the clock falls back to frame deltas while a clip loads
            audioClock = new App.AudioClock(() => AudioSettings.dspTime) { AudioDriven = false };
            track = new Audio.TrackPlayer(gameObject);

            app = new App.AppController(chartsRoot, audioClock) { Log = Debug.Log };
            app.ChartStarted += OnChartStarted;
            Debug.Log($"[Infinity/Creating] charts root = {chartsRoot}  songs = {app.Songs.Count}  skin = {skinMode}");
        }

        void Start()
        {
            LoadSettings();
            app.Autoplay = settings.Autoplay;
            app.LeadInMs = leadInMs;
            debugCapturePath = CommandLineValue("-capturePath");
            if (double.TryParse(CommandLineValue("-captureAt"), out double captureAt))
                debugCaptureAtMs = captureAt;
            string forcedSong = CommandLineValue("-song");
            string forcedDifficulty = CommandLineValue("-difficulty");
            bool hasLast = FindSong(lastPlayedFolder) != null;
            app.Boot(forcedSong ?? (hasLast ? lastPlayedFolder : startSong),
                forcedDifficulty ?? (hasLast ? lastPlayedDifficulty : startDifficulty));
            if (HasCommandLineFlag("-autostart") && app.State == App.AppState.MainMenu)
                app.StartPlay();
            lastState = app.State;
            UpdateActiveFrameRate();
        }

        // --------------------------------------------------------------- settings
        void LoadSettings()
        {
            bool migrated = !TryLoadSave(out App.SaveData save);
            if (migrated)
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
                lastPlayedFolder = save.lastSong ?? string.Empty;
                lastPlayedDifficulty = save.lastDifficulty ?? string.Empty;
            }

            settings.Clamp();
            ApplySettings();
            RefreshDisplayResolutions();
            ApplyDisplaySettings();
            if (migrated) SaveSettings();
        }

        void ApplySettings()
        {
            settings.Clamp();
            app.TimingOffsetMs = settings.TimingOffsetMs;
            app.VisualOffsetMs = settings.VisualOffsetMs;
            app.NoteSpeed = settings.NoteSpeed;
            view.NoteSpeed = settings.NoteSpeed;
            app.Autoplay = settings.Autoplay;
            track.SetVolume(settings.MusicVolume / 100f);
            backgroundParticles.SetDensity(settings.BackgroundParticleDensity);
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
        /// Charts live in a "Charts" folder next to the executable (project root when playing in the
        /// editor): Charts/&lt;song&gt;/*.vsc. The configured Steam path stays as a dev fallback.
        /// </summary>
        static string ResolveChartsRoot(string configured)
        {
            string baseDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
            string portable = System.IO.Path.Combine(baseDir, "Charts");
            if (System.IO.Directory.Exists(portable) &&
                System.IO.Directory.GetDirectories(portable).Length > 0)
                return portable;
            return configured;
        }

        // ----------------------------------------------------------------- update
        void Update()
        {
            HandleKeys();

            var session = app.Session;
            if (session == null) return;

            if (!ReferenceEquals(session, boundSession))
            {
                boundSession = session;
                view.SetChart(session);
            }

            for (int lane = 0; lane < 4; lane++)
            {
                var key = laneKeyCodes[lane];
                laneHeld[lane] = Input.GetKey(key);
                lanePressed[lane] = Input.GetKeyDown(key);
            }

            app.Update(Time.deltaTime * 1000.0, laneHeld, lanePressed);
            noteMotion = Play.NoteMotionSampler.Sample(
                app.Vsm, app.VisualTimeMs, settings.NoteSpeed);
            imageMotion = Play.ImageMotionSampler.Sample(
                app.Vsm, app.Vsp, noteMotion, app.VisualTimeMs);

            if (app.JudgedThisFrame) EmitHitParticles();

            LogAudioDrift();
            ReactToStateChange();

            // the playfield only exists while a chart is on screen
            bool inPlay = app.State == App.AppState.Play;
            bool proxyAllowed = inPlay && !audioLoading && app.IsRunning;
            bool proxyActive = proxyComposite.BeginFrame(app.Vsm, app.VisualTimeMs,
                string.Equals(app.Vsm?.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase), proxyAllowed);
            cam.targetTexture = proxyActive ? proxyComposite.CaptureTexture : null;
            view.SetVisible(inPlay);
            backgroundParticles.SetVisible(inPlay);
            gimmickImages.SetVisible(inPlay);
            bool showHud = inPlay && !audioLoading && app.IsRunning && !proxyActive;
            hudWorld.SetVisible(showHud);
            if (showHud) hudWorld.Render(BuildHud());
            if (inPlay)
            {
                view.HitFx?.Update(app.VisualTimeMs);
                view.HitBoxes?.Update(app.VisualTimeMs);
                backgroundParticles.Render(app.VisualTimeMs, app.ChartStartMs);
                view.Render(app.VisualTimeMs, noteMotion);
                gimmickImages.Render(imageMotion);
                view.EndFrame();
                if (!debugCaptureStarted && debugCaptureAtMs >= 0 &&
                    app.VisualTimeMs >= debugCaptureAtMs)
                {
                    debugCaptureStarted = true;
                    StartCoroutine(CaptureDebugFrameAndQuit());
                }
            }
        }

        System.Collections.IEnumerator CaptureDebugFrameAndQuit()
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(debugCapturePath);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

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
            foreach (var hit in session.JudgementsThisUpdate)
                EmitHitParticles(in hit, t);
        }

        void EmitHitParticles(in Play.JudgedHit hit, double t)
        {
            int lane = hit.Lane;
            int judge = (int)hit.Judge;
            bool wide = lane >= 4;
            double noteDistance = noteMotion != null ? hit.NoteMs - noteMotion.ScrollTimeMs : 0.0;
            float x = view.LaneX(lane)
                      + (noteMotion != null ? (float)noteMotion.X(noteDistance, lane) : 0f);
            float y = (float)(noteMotion != null ? noteMotion.JudgementLineY : 144.0);

            // The GML passes three independent flags: indicator, square sparks and diamond dust.
            // Passive misses therefore get only the red box; a hold tick hit gets only dust.
            if (hit.Indicator) view.HitBoxes?.Emit(x, y, judge, wide, t);
            if (hit.Kind == Play.HitKind.HoldTick)
            {
                if (hit.Dust) view.HitFx?.EmitHoldTick(x, y, judge, t, lane);
            }
            else if (hit.Particles || hit.Dust)
            {
                view.HitFx?.EmitHit(x, y, judge, wide, lane, t, hit.Particles, hit.Dust);
            }

            // handle_judgement dispatches o_combodisplay's event_user(0) for every non-miss
            // judgement. Good advances neither combo nor max combo, but still has a popup and dust.
            if (judge >= 0 && judge < 4)
            {
                float halfWidth = hud.ComboHalfWidth(hit.ComboAfter);
                bool hideCombo = app.Vsm != null &&
                    app.Vsm.ValueAt("hide_combo", t, 0.0) != 0.0;
                if (halfWidth > 0f && !hideCombo)
                    view.HitFx?.EmitComboDust(halfWidth, t, app.Vsm != null && app.Vsm.HasProxyEvents);
            }
        }

        void HandleKeys()
        {
            switch (app.State)
            {
                case App.AppState.Play:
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
            }
        }

        void QuitToCharts()
        {
            app.ReturnToSongSelect();
            songSelectView.RequestFocus(false);
            track.Unload();
            audioLoading = false;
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
            lastState = app.State;
            UpdateActiveFrameRate();
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused)
            {
                hasFocus = true;
                AudioListener.pause = false;
                UpdateActiveFrameRate();
                return;
            }

            hasFocus = false;
            if (app != null && app.State == App.AppState.Play)
            {
                if (app.IsRunning && !audioLoading) TogglePause();
                else track?.Pause();
            }
            AudioListener.pause = true;
            Application.targetFrameRate = BackgroundFrameRate;
        }

        void OnDisable()
        {
            if (cam != null) cam.targetTexture = null;
        }

        void OnDestroy()
        {
            proxyComposite?.Dispose();
        }

        void OnApplicationPause(bool paused)
        {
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
                Application.targetFrameRate = BackgroundFrameRate;
                return;
            }
            Application.targetFrameRate = app != null && app.State == App.AppState.Play
                ? settings.GameplayFrameRate
                : MenuFrameRate;
        }

        void OnChartStarted(SongEntry song, string difficulty)
        {
            // a new chart = a new timeline: anything still flying belongs to the previous one
            view.HitFx?.Clear();
            view.HitBoxes?.Clear();
            backgroundParticles?.Clear();
            backgroundParticles?.ConfigureJacket(app.JacketCatalog, app.Vsm, app.ChartStartMs);
            gimmickImages?.SetCatalog(app.Vsp);
            proxyComposite?.Clear();
            lastPlayedFolder = song.FolderRel;
            lastPlayedDifficulty = difficulty;
            SaveSettings();
            // hold the playhead until the clip is decoded, otherwise the intro would be skipped
            audioLoading = true;
            app.SetPaused(true);
            StartCoroutine(LoadAudioFor(song, app.Session));
        }

        /// <summary>
        /// Loads the chart's music.ogg and hands the playhead over to the audio device once it is
        /// ready. The clock stays frozen until then, so the chart and the sound start together.
        /// </summary>
        System.Collections.IEnumerator LoadAudioFor(SongEntry song, Play.PlaySession expectedSession)
        {
            audioClock.AudioDriven = false;
            track.Unload();
            string path = Audio.TrackPlayer.PathFor(app.ChartsRoot, song.FolderRel);
            yield return track.Load(path);

            if (app.State != App.AppState.Play || !ReferenceEquals(app.Session, expectedSession))
            {
                audioLoading = false;
                track.Unload();
                yield break;
            }

            track.SetVolume(settings.MusicVolume / 100f);
            app.SetMusicDurationMs(track.LengthMs);
            audioClock.AudioDriven = track.HasClip;
            track.PlayFrom(app.NowMs);
            audioClock.Rebase(app.NowMs);
            driftStep = 0;
            app.SetPaused(false);
            audioLoading = false;

            if (track.HasClip)
                Debug.Log($"[Infinity/Creating] audio {song.FolderRel}  {track.LengthMs / 1000.0:F1}s  start={app.NowMs:F0}ms");
            else
                Debug.Log($"[Infinity/Creating] audio missing for {song.FolderRel}, running silent");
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
        void OnGUI()
        {
            switch (app.State)
            {
                case App.AppState.MainMenu:
                {
                    SongEntry last = FindSong(lastPlayedFolder);
                    mainMenuView.Draw(last, lastPlayedDifficulty, skin, last != null, app.LastError,
                        () => OpenSongSelect(false),
                        () => OpenSongSelect(true),
                        () => app.OpenSettings(),
                        QuitApplication);
                    break;
                }

                case App.AppState.SongSelect:
                    songSelectView.Draw(app.Songs, app.SongIndex, app.DiffIndex, skin, app.LastError,
                        app.SelectSong, app.SelectDifficulty, () => app.StartPlay(),
                        () => app.OpenMainMenu(), () => app.OpenSettings(), RefreshLibraryFromDisk);
                    break;

                case App.AppState.Settings:
                {
                    var result = settingsView.Draw(settings, displayResolutions);
                    ApplySettingsResult(result);
                    break;
                }

                case App.AppState.Results:
                    resultsView.Draw(BuildResults(), skin);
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
                                view.HitFx?.DrawFixedComboDust();
                                hud.Draw(BuildHud());
                            }
                        }
                        else if (!hudWorld.HasArt)
                        {
                            if (Event.current.type == EventType.Repaint)
                                hud.Draw(BuildHud());
                        }
                    }
                    else
                    {
                        HandlePauseAction(pauseView.Draw(BuildPause()));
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
            bool ok = app.ReloadLibrary(ResolveChartsRoot(customSongsRoot));
            if (ok) skin.ClearChartJacketCache();
            songSelectView.ShowNotice(ok ? app.LibraryRefreshMessage : app.LastError);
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
                settings = next;
                ApplySettings();
                if (displayChanged) ApplyDisplaySettings();
            }
            if (result.Commit) SaveSettings();
            if (result.Command == SettingsCommand.Back) app.CloseSettings();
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
                NowMs = app.NowMs,
                DurationMs = app.DurationMs,
                Autoplay = app.Autoplay,
                NoteSpeed = (int)view.NoteSpeed,
                TimingOffsetMs = settings.TimingOffsetMs,
                VisualOffsetMs = settings.VisualOffsetMs,
                UiAlpha = app.Vsm != null
                    ? (float)Math.Clamp(app.Vsm.ValueAt("uialpha", app.VisualTimeMs, 1.0), 0.0, 1.0)
                    : 1f,
                ComboAlpha = 1f,
                HideCombo = app.Vsm != null &&
                    app.Vsm.ValueAt("hide_combo", app.VisualTimeMs, 0.0) != 0.0,
            };

            if (app.Session != null && app.Chart != null)
            {
                var song = app.CurrentSong;
                s.Title = song.Title;
                s.Difficulty = app.CurrentDifficulty;
                s.Folder = song.FolderRel;
                s.Artist = song.Artist;
                s.DifficultyBadge = SongEntry.BadgeOf(app.CurrentDifficulty);
                s.DifficultyNumberFrame = NumberFrameOf(song, app.CurrentDifficulty);
                s.Score = app.Session.Score;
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
                s.JudgeTexture = app.LastJudge >= 0 ? skin.Judgement(app.LastJudge + 1) : null;
            }

            return s;
        }

        PauseState BuildPause()
        {
            return new PauseState
            {
                NowMs = app.NowMs,
                DurationMs = app.DurationMs,
                Title = app.CurrentSong != null ? app.CurrentSong.Title : string.Empty,
                Difficulty = app.CurrentDifficulty,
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

        ResultsState BuildResults()
        {
            var session = app.Session;
            var song = app.CurrentSong;
            bool allCrit = session != null && session.Miss == 0 && session.Good == 0 &&
                           session.Great == 0 && session.Crit == 0 && session.Acrit == session.NoteCount;
            return new ResultsState
            {
                Song = song,
                Title = song != null ? song.Title : string.Empty,
                Difficulty = app.CurrentDifficulty,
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
                NoteSpeed = (int)view.NoteSpeed,
                AllCritical = allCrit,
                FullCombo = session != null && session.Miss == 0,
                ElapsedMs = app.NowMs,
            };
        }
    }
}
