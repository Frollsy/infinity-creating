using System;
using System.Collections.Generic;
using System.IO;
using InfinityCreating.Play.Cmpf;

namespace InfinityCreating.App
{
    public enum AppState
    {
        Boot,
        MainMenu,
        SongSelect,
        Settings,
        /// <summary>Timing calibration screen; entered from settings and returns there.</summary>
        Calibration,
        Play,
        Results,
        ChartEditor,
    }

    /// <summary>
    /// Owns the song list, the loaded chart/session, the clock and the screen flow.
    /// Pure C# on purpose (rule R1): Unity only talks to it through method calls and properties,
    /// and it can be driven from a test without a scene.
    /// </summary>
    public sealed class AppController : Play.Cmpf.ICmpfJudge, Play.Cmpf.ICmpfGameVars
    {
        readonly ITimeSource clock;
        List<SongEntry> songs = new List<SongEntry>();
        int songIndex;
        int diffIndex;
        string loadedChartId;
        string loadedDifficulty;
        AppState settingsReturnState = AppState.MainMenu;
        AppSettings appliedSettings = new AppSettings();

        /// <summary>Diagnostics sink; the Unity layer points this at <c>Debug.Log</c>.</summary>
        public Action<string> Log;

        /// <summary>Raised after a chart has been loaded and the clock restarted (audio hooks in here).</summary>
        public event Action<SongEntry, string> ChartStarted;
        /// <summary>Raised after jumpto_beat has moved the clock; the audio layer seeks to the same ms.</summary>
        public event Action<double> PlaybackJumped;
        /// <summary>Raised after playspeed has changed <see cref="MusicSpeed"/>; the audio layer sets its pitch.</summary>
        public event Action<double> PlaybackSpeedChanged;

        public AppController(string chartsRoot, ITimeSource clock = null)
            : this(new[] { chartsRoot }, clock)
        {
        }

        /// <summary>
        /// Builds the controller over several song roots. Earlier roots win ties; a chart folder
        /// that exists in more than one root is merged (see <see cref="ChartLibrary.Scan(IReadOnlyList{string})"/>).
        /// </summary>
        public AppController(IReadOnlyList<string> chartRoots, ITimeSource clock = null)
        {
            this.clock = clock ?? new SongClock();
            if (chartRoots != null)
            {
                foreach (string root in chartRoots)
                {
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    if (!this.chartRoots.Exists(r => string.Equals(r, root, StringComparison.OrdinalIgnoreCase)))
                        this.chartRoots.Add(root);
                }
            }
            CmpfHost = new Play.Cmpf.CmpfScriptHost(Mods)
            {
                GameVars = this,
                GameVarWarning = message => Log?.Invoke(message),
                ModDefault = ModDefaultFor,
            };
            CmpfScripts = new Play.Cmpf.CmpfRunner(Play.Cmpf.CmpfScriptLibrary.Empty(), CmpfHost)
            {
                Log = message => Log?.Invoke(message),
            };
            foreach (var s in ChartLibrary.Scan(this.chartRoots)) songs.Add(s);
        }

        // ------------------------------------------------------------------ state
        public AppState State { get; private set; } = AppState.Boot;
        readonly List<string> chartRoots = new List<string>();
        /// <summary>Every song root in priority order (portable Charts/ first, Steam library second).</summary>
        public IReadOnlyList<string> ChartRoots => chartRoots;
        /// <summary>Primary root; kept for logs and older callers.</summary>
        public string ChartsRoot => chartRoots.Count > 0 ? chartRoots[0] : string.Empty;
        public IReadOnlyList<SongEntry> Songs => songs;
        public int SongIndex => songIndex;
        public int DiffIndex => diffIndex;

        public SongEntry CurrentSong =>
            songs.Count == 0 ? null : songs[Math.Min(songIndex, songs.Count - 1)];

        public string CurrentDifficulty
        {
            get
            {
                var song = CurrentSong;
                if (song == null || song.Difficulties.Count == 0) return string.Empty;
                return song.Difficulties[Math.Min(diffIndex, song.Difficulties.Count - 1)];
            }
        }

        // ------------------------------------------------------------------- play
        public VscChart Chart { get; private set; }
        public VsmTimeline Vsm { get; private set; }
        public VspCatalog Vsp { get; private set; }
        public TextCatalog Text { get; private set; }
        public BackgroundJacketCatalog JacketCatalog { get; private set; }
        public Play.PlaySession Session { get; private set; }
        /// <summary>Effective playback/results end: the later of the chart and loaded music.</summary>
        public double DurationMs => Math.Max(ChartEndMs, MusicEndMs);
        public double ChartEndMs { get; private set; }
        public double MusicEndMs { get; private set; }
        /// <summary>The chart's time-zero pre-roll position, in milliseconds.</summary>
        public double ChartStartMs { get; private set; }
        public double NowMs => clock.NowMs;
        public bool IsRunning => clock.IsRunning;
        /// <summary>
        /// Reserved for a future countdown before the song starts. Not used today: the playhead
        /// starts at the chart's own zero so long intros are heard (the game behaves the same way).
        /// </summary>
        public double LeadInMs { get; set; } = 0.0;

        bool autoplay;
        public bool Autoplay
        {
            get => IsEditorTest ? editorTestAutoplay : autoplay;
            set
            {
                autoplay = value;
                if (Session != null) Session.Autoplay = value;
            }
        }

        /// <summary>
        /// <c>op_timing_offset</c> (see <see cref="AppSettings.TimingOffsetMs"/>): positive values make
        /// the chart run later. Judgement reads <c>NowMs - TimingOffsetMs</c>.
        /// </summary>
        public double TimingOffsetMs { get; set; }

        /// <summary>
        /// <c>op_visual_offset</c>: adds to the timing offset for rendering only, so notes can be
        /// aligned with a laggy display without touching judgement.
        /// </summary>
        public double VisualOffsetMs { get; set; }

        /// <summary>
        /// <c>op_gimmick_offset</c>: adds to the other two for the .vsm timeline only. The original
        /// folds all three into <c>BeatFromBPMListAndTime</c>, so effects lag notes by this extra
        /// amount without moving notes or judgement.
        /// </summary>
        public double GimmickOffsetMs { get; set; }

        /// <summary>Player op_note_speed; VSM's scrollspeed default is speed/5+1.</summary>
        public int NoteSpeed { get; set; } = 1;

        public void ApplyPlaySettings(AppSettings settings)
        {
            appliedSettings = settings;
            TimingOffsetMs = settings.TimingOffsetMs;
            VisualOffsetMs = settings.VisualOffsetMs;
            GimmickOffsetMs = settings.GimmickOffsetMs;
            NoteSpeed = settings.NoteSpeed;
            Autoplay = settings.Autoplay;
        }

        /// <summary>Song time the renderer should draw; visuals use timing + visual offset, like the original.</summary>
        public double VisualTimeMs => clock.NowMs - TimingOffsetMs - VisualOffsetMs;

        /// <summary>
        /// Song time the .vsm timeline is sampled at. The original's <c>BeatFromBPMListAndTime</c>
        /// subtracts <c>timing + visual + gimmick</c>, so every gimmick — background, images, text,
        /// note-motion mods, playspeed and jumpto triggers — lands <c>GimmickOffsetMs</c> after the
        /// notes it belongs to when this is positive.
        /// </summary>
        public double GimmickTimeMs => clock.NowMs - TimingOffsetMs - VisualOffsetMs - GimmickOffsetMs;

        /// <summary>Song time judgement compares against (<c>currentms - op_timing_offset</c>).</summary>
        public double JudgeTimeMs => clock.NowMs - TimingOffsetMs;

        /// <summary>Time of the last note event (used to decide when the chart is over).</summary>
        public double LastNoteMs { get; private set; }
        public double LastPlaybackJumpMs { get; private set; } = double.NaN;

        /// <summary>
        /// Gimmick values written outside the .vsm timeline (custom mpf scripts today). Samplers
        /// read through this store so a script write shadows the timeline until the timeline
        /// reclaims the key.
        /// </summary>
        public Play.ModValueStore Mods { get; } = new Play.ModValueStore();
        public bool AnyColorSlashRequested { get; private set; }

        /// <summary>Whitelist functions for the custom mpf scripts, bound to <see cref="Mods"/>.</summary>
        public Play.Cmpf.CmpfScriptHost CmpfHost { get; }

        /// <summary>Runs the chart's cmpf/ scripts for the .vsm mpf intervals.</summary>
        public Play.Cmpf.CmpfRunner CmpfScripts { get; }

        /// <summary>
        /// Current song speed set by the <c>playspeed</c> gmk. Multiplies chart time and the audio
        /// pitch together; 1 is normal playback and it resets on every chart load.
        /// </summary>
        public double MusicSpeed { get; private set; } = 1.0;
        public bool MusicControlEnabled { get; private set; } = true;
        public bool SkinChangeEnabled { get; private set; }
        public bool DistortBackgroundEnabled { get; private set; } = true;
        public bool JacketGlowEnabled { get; private set; }
        public bool PixelizedCustomShader { get; private set; }
        public bool NonBaseFx { get; private set; } = true;
        public bool NewTrapezoidCalculation { get; private set; }
        public string LastError { get; private set; }
        public AppState SettingsReturnState => settingsReturnState;
        public string LibraryRefreshMessage { get; private set; }

        /// <summary>Judgement popup state: which judgement, and when it happened.</summary>
        public int LastJudge { get; private set; } = -1;
        public double LastJudgeAt { get; private set; }
        /// <summary>True when the latest update produced at least one judgement event.</summary>
        public bool JudgedThisFrame { get; private set; }

        // -------------------------------------------------------------------- flow
        /// <summary>Picks the initial song/difficulty and enters the main menu. Safe to call once.</summary>
        public void Boot(string preferSong = null, string preferDifficulty = null)
        {
            if (songs.Count == 0)
            {
                State = AppState.MainMenu;
                Log?.Invoke($"[Infinity/Creating] no charts under {string.Join("; ", chartRoots)}");
                return;
            }

            if (!string.IsNullOrEmpty(preferSong))
            {
                int i = songs.FindIndex(s => s.FolderRel.Equals(preferSong, StringComparison.OrdinalIgnoreCase));
                if (i < 0 && !string.IsNullOrEmpty(preferDifficulty))
                {
                    int slash = preferSong.LastIndexOf('/');
                    if (slash > 0 && preferSong.Substring(slash + 1)
                            .Equals(preferDifficulty, StringComparison.OrdinalIgnoreCase))
                    {
                        string folder = preferSong.Substring(0, slash);
                        i = songs.FindIndex(s =>
                            s.FolderRel.Equals(folder, StringComparison.OrdinalIgnoreCase));
                    }
                }
                if (i >= 0) songIndex = i;
                else
                    Log?.Invoke($"[Infinity/Creating] requested song not found: {preferSong}; "
                        + $"using {CurrentSong?.FolderRel}");
            }
            if (!string.IsNullOrEmpty(preferDifficulty))
            {
                int d = CurrentSong?.Difficulties.FindIndex(x =>
                    x.Equals(preferDifficulty, StringComparison.OrdinalIgnoreCase)) ?? -1;
                if (d >= 0) diffIndex = d;
            }

            diffIndex = Math.Clamp(diffIndex, 0, Math.Max(0, CurrentSong.Difficulties.Count - 1));
            LastError = null;
            State = AppState.MainMenu;
            clock.Pause();
        }

        /// <summary>Loads the current song/difficulty and enters Play. Returns false when there is nothing to load.</summary>
        public bool StartPlay() => LoadCurrentChart(preserveOldStateOnFailure: false);

        public bool IsEditorTest => editorTestChart != null;
        public SongEntry PlayingSong => IsEditorTest ? editorTestSong : CurrentSong;
        public string PlayingDifficulty => IsEditorTest ? editorTestDifficulty : CurrentDifficulty;
        SongEntry editorTestSong;
        string editorTestDifficulty;
        VscChart editorTestChart;
        EditorPreviewSources editorSources;
        double? editorTestStart;
        bool editorTestAutoplay;

        public void OpenChartEditor()
        {
            editorTestChart = null;
            editorSources = null;
            editorTestSong = null;
            LastError = null;
            State = AppState.ChartEditor;
            clock.Pause();
        }

        public bool StartEditorTest(SongEntry song, string difficulty, VscChart chart,
            double? startMs, bool autoplayTest, EditorPreviewSources sources = null)
        {
            editorTestSong = song;
            editorTestDifficulty = difficulty;
            editorTestChart = chart;
            editorSources = sources;
            editorTestStart = startMs;
            editorTestAutoplay = autoplayTest;
            if (LoadCurrentChart(preserveOldStateOnFailure: true)) return true;
            editorTestChart = null;
            editorSources = null;
            editorTestSong = null;
            return false;
        }

        /// <summary>
        /// Transactional reload used by pause/results "restart". Nothing is committed until the
        /// chart and play session have both been rebuilt successfully.
        /// </summary>
        public bool ReloadCurrentChart() => LoadCurrentChart(preserveOldStateOnFailure: true);

        bool LoadCurrentChart(bool preserveOldStateOnFailure)
        {
            var song = IsEditorTest ? editorTestSong : CurrentSong;
            if (song == null || song.Difficulties.Count == 0)
            {
                LastError = "没有可播放的谱面。";
                if (!preserveOldStateOnFailure) State = AppState.SongSelect;
                return false;
            }

            try
            {
                diffIndex = Math.Clamp(diffIndex, 0, song.Difficulties.Count - 1);
                string diff = IsEditorTest ? editorTestDifficulty : song.Difficulties[diffIndex];
                string chartPath = IsEditorTest ? editorTestChart.Path : ChartLibrary.DifficultyPath(song, diff);
                var chart = IsEditorTest ? editorTestChart : VscParser.ParseFile(chartPath);
                // Future sidecars (.vsm/.vsp/gmk) must be fully parsed here, before any existing
                // Chart/Session/clock state is committed. A sidecar failure leaves the old run intact.

                var session = new Play.PlaySession { Autoplay = IsEditorTest ? editorTestAutoplay : autoplay };
                double bpm = InitialBpm(song);
                session.Build(chart, bpm);
                string vsmPath = ChartLibrary.FindGimmickPath(chartPath);
                var vsm = IsEditorTest && editorSources?.Vsm != null
                    ? VsmTimeline.FromSource(editorSources.VsmPath, editorSources.Vsm, chart, bpm, NoteSpeed)
                    : VsmTimeline.Load(vsmPath, chart, bpm, NoteSpeed);
                var vsp = IsEditorTest && editorSources?.Assets!=null ? editorSources.Assets.Images : VspCatalog.LoadForChart(chartPath);
                vsp.AddTimelineDiagnostics(vsm);
                var text = IsEditorTest && editorSources?.Assets!=null ? editorSources.Assets.Texts : TextCatalog.Load(chartPath, diff);
                var cmpScripts = Play.Cmpf.CmpfScriptLibrary.Load(chartPath, diff);
                CmpfHost.Reset();
                CmpfScripts.Reset(cmpScripts);
                foreach (string warning in cmpScripts.Warnings)
                    Log?.Invoke("[Infinity/Creating] cmpf: " + warning);
                var jackets = BackgroundJacketCatalog.Load(song, diff);
                bool musicControlEnabled = ReadGimmickFlag(chartPath, diff, "ENABLE_MUSIC_CONTROL", true);
                bool skinChangeEnabled = ReadGimmickFlag(chartPath, diff, "ENABLE_SKIN_CHANGE", false);
                bool distortBackgroundEnabled = ReadGimmickFlag(chartPath, diff, "ENABLE_DISTORT_BG", true);
                bool jacketGlowEnabled = ReadGimmickFlag(chartPath, diff, "JACKET_GLOW", false);
                bool newTrapezoidCalculation = ReadGimmickFlag(chartPath, diff, "NEW_PRTRX_CALCULATION", false);

                double maxT = 0;
                foreach (var e in chart.Events)
                {
                    maxT = Math.Max(maxT, e.Ms);
                    if (e.Type == 2) maxT = Math.Max(maxT, e.End);
                }

                double preroll = ChartPreroll(chart, out double firstNoteMs);

                loadedChartId = ReadChartId(chartPath, diff, song.FolderRel);
                loadedDifficulty = diff;
                Chart = chart;
                Vsm = vsm;
                Vsp = vsp;
                Text = text;
                JacketCatalog = jackets;
                Session = session;
                ChartEndMs = maxT;
                MusicEndMs = 0;
                LastNoteMs = maxT;
                LastPlaybackJumpMs = double.NaN;
                EndStarted = false;
                EndStartedAtMs = 0.0;
                MusicControlEnabled = musicControlEnabled;
                SkinChangeEnabled = skinChangeEnabled;
                DistortBackgroundEnabled = distortBackgroundEnabled;
                JacketGlowEnabled = jacketGlowEnabled;
                NewTrapezoidCalculation = newTrapezoidCalculation;
                PixelizedCustomShader = ReadGimmickFlag(chartPath, diff, "PIXELIZED_CUSTOM_SHADER", false);
                NonBaseFx = ReadGimmickFlag(chartPath, diff, "ENABLE_NON_BASE_FX", true);
                LastError = null;

                ChartStartMs = preroll;
                if (IsEditorTest && editorTestStart.HasValue)
                {
                    ChartStartMs = editorTestStart.Value;
                    Session.SeekForEditor(ChartStartMs - TimingOffsetMs);
                }
                clock.Start(ChartStartMs);
                // playspeed is scoped to one chart run; a reload must start from normal speed.
                MusicSpeed = 1.0;
                clock.SetSpeed(1.0);
                if (IsEditorTest && editorTestStart.HasValue && MusicControlEnabled &&
                    Play.PlaySpeedGimmick.TryFindCrossings(Vsm, double.MinValue, GimmickTimeMs,
                        out double speed, out _) && double.IsFinite(speed))
                {
                    MusicSpeed = Play.PlaySpeedGimmick.ClampSpeed(speed);
                    clock.SetSpeed(MusicSpeed);
                }
                ClearMods();
                LastJudge = -1;
                LastJudgeAt = 0;
                JudgedThisFrame = false;
                State = AppState.Play;

                Log?.Invoke($"[Infinity/Creating] {song.FolderRel}/{Path.GetFileName(chartPath)}  events={Chart.Events.Count} noteCount={Session.NoteCount} first={firstNoteMs:F0}ms start={ChartStartMs:F0}ms warnings={Chart.Warnings.Count} vsmMods={Vsm.Events.Count} vspImages={Vsp.Images.Count} textFiles={Text.LoadedFiles} textTracks={Text.Tracks.Count} jacketMode={JacketCatalog.Mode}");
                foreach (string warning in Vsm.CompatibilityWarnings)
                    Log?.Invoke("[Infinity/Creating] VSM compatibility: " + warning);
                foreach (string warning in Vsp.CompatibilityWarnings)
                    Log?.Invoke("[Infinity/Creating] VSP compatibility: " + warning);
                foreach (string warning in Text.Warnings)
                    Log?.Invoke("[Infinity/Creating] text warning: " + warning);
                ChartStarted?.Invoke(song, diff);
                return true;
            }
            catch (Exception ex)
            {
                LastError = "加载谱面失败：" + ex.Message;
                Log?.Invoke("[Infinity/Creating] " + LastError);
                if (!preserveOldStateOnFailure)
                {
                    State = AppState.SongSelect;
                    clock.Pause();
                }
                return false;
            }
        }

        public bool Restart() => ReloadCurrentChart();

        public void NextSong(int dir)
        {
            if (songs.Count == 0) return;
            songIndex = (songIndex + dir + songs.Count) % songs.Count;
            diffIndex = 0;
            LastError = null;
        }

        public void NextDiff(int dir)
        {
            var song = CurrentSong;
            if (song == null || song.Difficulties.Count == 0) return;
            diffIndex = (diffIndex + dir + song.Difficulties.Count) % song.Difficulties.Count;
            LastError = null;
        }

        public void SelectSong(int index)
        {
            if (songs.Count == 0) return;
            int nextIndex = Math.Clamp(index, 0, songs.Count - 1);
            if (nextIndex != songIndex) diffIndex = 0;
            songIndex = nextIndex;
            LastError = null;
        }

        public void SelectDifficulty(int index)
        {
            var song = CurrentSong;
            if (song == null || song.Difficulties.Count == 0) return;
            diffIndex = Math.Clamp(index, 0, song.Difficulties.Count - 1);
            LastError = null;
        }

        public void TogglePause()
        {
            if (State != AppState.Play) return;
            if (clock.IsRunning)
            {
                clock.Pause();
            }
            else
            {
                LastError = null;
                clock.Resume();
            }
        }

        /// <summary>
        /// Freezes the playhead while external resources (the music clip) are still loading, so the
        /// chart does not run ahead of the audio during startup.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (State != AppState.Play) return;
            if (paused) clock.Pause();
            else clock.Resume();
        }

        /// <summary>
        /// Called once the chart's AudioClip has decoded. Missing audio publishes zero, which keeps
        /// the chart end as the effective finish time.
        /// </summary>
        public void SetMusicDurationMs(double durationMs)
        {
            MusicEndMs = double.IsFinite(durationMs) && durationMs > 0 ? durationMs : 0;
        }

        public void ReturnToSongSelect()
        {
            State = AppState.SongSelect;
            clock.Pause();
        }

        public void OpenMainMenu()
        {
            State = AppState.MainMenu;
            clock.Pause();
        }

        public void OpenSongSelect()
        {
            State = AppState.SongSelect;
            LastError = null;
            clock.Pause();
        }

        /// <summary>Manually rescans the library while keeping the closest valid selection.</summary>
        public bool ReloadLibrary(string candidateRoot = null)
        {
            return ReloadLibrary(string.IsNullOrWhiteSpace(candidateRoot) ? null : new[] { candidateRoot });
        }

        /// <summary>
        /// Rescans the given roots (or the current ones when <paramref name="candidateRoots"/> is
        /// null) and merges them, keeping the closest valid selection.
        /// </summary>
        public bool ReloadLibrary(IReadOnlyList<string> candidateRoots)
        {
            var next = new List<string>();
            if (candidateRoots != null)
            {
                foreach (string root in candidateRoots)
                {
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    if (!next.Exists(r => string.Equals(r, root, StringComparison.OrdinalIgnoreCase)))
                        next.Add(root);
                }
            }
            if (next.Count == 0) next.AddRange(chartRoots);

            int existingRoots = 0;
            foreach (string root in next)
                if (System.IO.Directory.Exists(root)) existingRoots++;
            if (existingRoots == 0)
            {
                LastError = (next.Count == 0
                    ? "曲库目录未配置"
                    : "曲库目录不存在：" + string.Join("；", next));
                return false;
            }

            string oldFolder = CurrentSong != null ? CurrentSong.FolderRel : string.Empty;
            string oldDifficulty = CurrentDifficulty ?? string.Empty;
            List<SongEntry> refreshed;
            try
            {
                refreshed = ChartLibrary.Scan(next);
            }
            catch (Exception ex)
            {
                LastError = "刷新曲库失败：" + ex.Message;
                return false;
            }

            // Publish a new snapshot even when a rescan returns the same number of songs.
            songs = refreshed;
            chartRoots.Clear();
            chartRoots.AddRange(next);
            if (songs.Count == 0)
            {
                songIndex = 0;
                diffIndex = 0;
                LastError = null;
                LibraryRefreshMessage = "曲库已刷新：0 首，当前目录没有谱面";
                return true;
            }

            int restoredSong = songs.FindIndex(s =>
                s.FolderRel.Equals(oldFolder, StringComparison.OrdinalIgnoreCase));
            bool songMissing = restoredSong < 0;
            songIndex = songMissing ? 0 : restoredSong;

            int restoredDiff = CurrentSong.Difficulties.FindIndex(d =>
                d.Equals(oldDifficulty, StringComparison.OrdinalIgnoreCase));
            bool difficultyMissing = restoredDiff < 0;
            diffIndex = difficultyMissing ? 0 : restoredDiff;
            LastError = null;
            string sources = next.Count > 1 ? $"（{next.Count} 个来源）" : string.Empty;
            LibraryRefreshMessage = difficultyMissing || songMissing
                ? $"曲库已刷新：{songs.Count} 首{sources}，原选择已失效并回退"
                : $"曲库已刷新：{songs.Count} 首{sources}";
            return true;
        }

        /// <summary>Opens settings from the main menu or song select and remembers the origin.</summary>
        public void OpenSettings()
        {
            if (State != AppState.MainMenu && State != AppState.SongSelect) return;
            settingsReturnState = State;
            State = AppState.Settings;
            clock.Pause();
        }

        public void CloseSettings()
        {
            if (State != AppState.Settings) return;
            State = settingsReturnState;
        }

        /// <summary>
        /// Opens the calibration screen from the settings page (original define_options type 2
        /// entry). Calibration always returns to settings, not to the page settings came from.
        /// </summary>
        public void OpenCalibration()
        {
            if (State != AppState.Settings) return;
            State = AppState.Calibration;
            clock.Pause();
        }

        public void CloseCalibration()
        {
            if (State != AppState.Calibration) return;
            State = AppState.Settings;
        }

        public void OpenResults()
        {
            State = AppState.Results;
            clock.Pause();
        }

        // ------------------------------------------------------------- end of chart

        /// <summary>
        /// Reaction time between the chart finishing and the results screen. The playfield keeps
        /// running for a moment so the last hits and the FC/AC celebration are not cut off.
        /// </summary>
        public const double EndReactionSeconds = 3.0;

        /// <summary>True once the chart finished and the closing delay is running.</summary>
        public bool EndStarted { get; private set; }
        public double EndStartedAtMs { get; private set; }

        /// <summary>Milliseconds since the chart finished; negative before it does.</summary>
        public double EndElapsedMs => EndStarted ? clock.NowMs - EndStartedAtMs : -1.0;

        // ------------------------------------------------------------------ update
        /// <summary>Advances the clock and judges input. Does nothing outside of Play (or while paused).</summary>
        public void Update(double deltaMs, bool[] held, bool[] pressed)
        {
            JudgedThisFrame = false;
            if (State != AppState.Play || Session == null) return;

            if (clock.IsRunning)
            {
                double previousMs = clock.NowMs;
                clock.Advance(deltaMs);
                double currentMs = clock.NowMs;

                // Everything below works on gimmick time, because that is what the gimmick samplers
                // evaluate the timeline at (the original subtracts timing + visual + gimmick inside
                // BeatFromBPMListAndTime); using song time here would make the store and the renderer
                // disagree about "now".
                double currentGimmickMs = currentMs - TimingOffsetMs - VisualOffsetMs - GimmickOffsetMs;
                double previousGimmickMs = previousMs - TimingOffsetMs - VisualOffsetMs - GimmickOffsetMs;

                // Clear the previous frame's consumed slash flag before timeline and script writes.
                if (AnyColorSlashRequested) Mods.Write(Play.SlashGimmick.AnyColorFlag, 0.0);

                // The timeline reclaims any stored value it is still animating before the script
                // layer runs, so a script write stays the last word of the frame.
                Mods.Refresh(Vsm, previousGimmickMs, currentGimmickMs);
                // Script tweens and scheduled writes land before the scripts run, so a script write
                // stays the last word of the frame.
                CmpfHost.Update(currentGimmickMs);
                CmpfScripts.Update(Vsm, currentGimmickMs);
                AnyColorSlashRequested =
                    string.Equals(Vsm?.ObjectName, "obj_custom_gimmick", StringComparison.OrdinalIgnoreCase)
                    && Mods.TryRead(Play.SlashGimmick.AnyColorFlag, out double slashFlag) && slashFlag > 0.0;

                // playspeed fires as a callback; every event crossed in this frame composes. It is a
                // gimmick event, so its crossings are found on gimmick time as well.
                if (MusicControlEnabled &&
                    Play.PlaySpeedGimmick.TryFindCrossings(
                        Vsm, previousGimmickMs, currentGimmickMs, out double speedFactor, out int speedLine))
                {
                    ApplyMusicSpeed(MusicSpeed * speedFactor, speedLine);
                    currentMs = clock.NowMs;
                }

                if (MusicControlEnabled &&
                    Play.JumptoBeatGimmick.TryFindCrossing(
                        Vsm, previousGimmickMs, currentGimmickMs, out var jump))
                {
                    clock.Seek(jump.TargetMs);
                    // Values written before the jump must not follow the playhead across it.
                    ClearMods();
                    Session.SeekForDebug(jump.TargetMs - TimingOffsetMs);
                    LastPlaybackJumpMs = jump.TargetMs;
                    LastJudge = -1;
                    LastJudgeAt = 0.0;
                    JudgedThisFrame = false;
                    PlaybackJumped?.Invoke(jump.TargetMs);
                    return;
                }
            }
            if (!clock.IsRunning) return;

            int before = JudgedCount;
            // judgement offset shifts the whole chart in song time (positive = later), matching
            // cc.offset_ms; visuals add op_visual_offset on top of it
            Session.Update(JudgeTimeMs, held, pressed);
            if (JudgedCount != before)
            {
                LastJudge = Session.LastJudge;
                LastJudgeAt = clock.NowMs;
                JudgedThisFrame = true;
            }

            // Do not end early when a song has an outro, and do not cut a chart short when its
            // judgement data extends beyond the loaded audio.
            if (JudgedCount >= Session.NoteCount && clock.NowMs >= DurationMs)
            {
                // Let the closing reactions play out before the results screen replaces the
                // playfield; the FC/AC celebration keeps animating during this window.
                if (!EndStarted)
                {
                    EndStarted = true;
                    EndStartedAtMs = clock.NowMs;
                }
                if (clock.NowMs - EndStartedAtMs >= EndReactionSeconds * 1000.0) OpenResults();
            }
            else if (clock.NowMs > Math.Max(DurationMs, LastNoteMs + 2500))
                clock.Pause();
        }

        /// <summary>
        /// Applies a new song speed to the clock and tells the audio layer to match its pitch.
        /// Out-of-range values are clamped so the playhead and the sound cannot separate.
        /// </summary>
        void ApplyMusicSpeed(double value, int sourceLine)
        {
            if (!double.IsFinite(value) || value <= 0.0) return;
            double clamped = Play.PlaySpeedGimmick.ClampSpeed(value);
            MusicSpeed = clamped;
            clock.SetSpeed(clamped);
            PlaybackSpeedChanged?.Invoke(clamped);
            if (Math.Abs(clamped - value) > 1e-9)
                Log?.Invoke($"[Infinity/Creating] playspeed clamped {value:F3} -> {clamped:F3} "
                    + $"(line {sourceLine})");
        }

        public bool IsComplete => Session != null && JudgedCount >= Session.NoteCount;

        // ------------------------------------------------------------------ cmpf

        /// <summary>
        /// call_callback_mod("jumpto_beat") — moves the playhead to a beat. Gated by the same
        /// ENABLE_MUSIC_CONTROL flag as the chart-driven jump.
        /// </summary>
        public bool JumpToBeat(double beat)
        {
            if (!MusicControlEnabled || Vsm == null || !double.IsFinite(beat)) return false;
            double targetMs = Vsm.TimeAtBeat(beat);
            if (!double.IsFinite(targetMs)) return false;

            clock.Seek(targetMs);
            ClearMods();
            Session?.SeekForDebug(targetMs - TimingOffsetMs);
            LastPlaybackJumpMs = targetMs;
            LastJudge = -1;
            LastJudgeAt = 0.0;
            JudgedThisFrame = false;
            PlaybackJumped?.Invoke(targetMs);
            return true;
        }

        /// <summary>
        /// call_callback_mod("jumpto_s") — value1 selects seconds (non-zero) or milliseconds,
        /// value2 is the target position.
        /// </summary>
        public bool JumpToSeconds(double value, bool seconds)
        {
            if (!MusicControlEnabled || !double.IsFinite(value)) return false;
            double targetMs = seconds ? value * 1000.0 : value;
            clock.Seek(targetMs);
            ClearMods();
            Session?.SeekForDebug(targetMs - TimingOffsetMs);
            LastPlaybackJumpMs = targetMs;
            LastJudge = -1;
            LastJudgeAt = 0.0;
            JudgedThisFrame = false;
            PlaybackJumped?.Invoke(targetMs);
            return true;
        }
        /// <summary>call_callback_mod("playspeed") — multiplies the song speed like the gimmick does.</summary>
        public bool MultiplyMusicSpeed(double factor)
        {
            if (!MusicControlEnabled || !double.IsFinite(factor) || factor <= 0.0) return false;
            ApplyMusicSpeed(MusicSpeed * Play.PlaySpeedGimmick.Quantize(factor), -1);
            return true;
        }

        void ClearMods()
        {
            Mods.Clear();
            AnyColorSlashRequested = false;
        }

        // --------------------------------------------------- ICmpfGameVars

        /// <summary>
        /// Default for a gimmick that exists without a timeline event: the tracks of an image the
        /// .vsp declares, and the subtitle mods. Anything else stays unknown.
        /// </summary>
        double? ModDefaultFor(string name)
        {
            if (Vsp != null && Vsp.TryResolveImageTrack(name, out double imageDefault))
                return imageDefault;
            if (TextCatalog.TryDefaultModValue(name, out double textDefault)) return textDefault;

            // scrollspeed starts at the player note speed, like cc Create does.
            if (string.Equals(name, "scrollspeed", StringComparison.OrdinalIgnoreCase))
                return Play.NoteMotion.SpeedToScroll(NoteSpeed);

            if (Play.ModDefaults.TryGet(name, out double standard)) return standard;
            return null;
        }

        public bool TryReadGlobal(string name, out CmpfValue value)
        {
            string key = (name ?? string.Empty).ToLowerInvariant();
            switch (key)
            {
                case "ch_load":
                    value = CmpfValue.FromString(loadedChartId);
                    return true;
                case "df_load":
                    value = CmpfValue.FromString(loadedDifficulty);
                    return true;
                case "accuracy":
                {
                    // Expose the data fields of the original RunningAverage as a snapshot.
                    var accuracy = new CmpfStruct();
                    accuracy.Fields["value"] = CmpfValue.FromNumber(Session?.Accuracy ?? 100);
                    accuracy.Fields["sum"] = CmpfValue.FromNumber(Session?.AccuracySum ?? 0);
                    accuracy.Fields["count"] = CmpfValue.FromNumber(Session?.AccuracyCount ?? 0);
                    value = CmpfValue.FromStruct(accuracy);
                    return true;
                }
                case "name":
                    value = CmpfValue.FromString(PlayerName);
                    return false;
                case "rscore":
                case "money":
                case "highest_class":
                    value = CmpfValue.FromNumber(0);
                    return false;
                case "battery":
                    value = CmpfValue.FromNumber(100);
                    return false;
            }

            var session = Session;
            double? number = key switch
            {
                "op_autoplay" => Autoplay ? 1 : 0,
                "op_note_speed" => NoteSpeed,
                "op_timing_offset" => TimingOffsetMs,
                "op_visual_offset" => VisualOffsetMs,
                "op_music_volume" => appliedSettings.MusicVolume / 100.0,
                "op_bgparticles" => appliedSettings.BackgroundParticleDensity,
                "op_fullscreen" => appliedSettings.Fullscreen ? 1 : 0,
                "op_vsync" => appliedSettings.VSync ? 1 : 0,
                "op_fpscap" => appliedSettings.FrameRateIndex,
                "gamefps" => appliedSettings.GameplayFrameRate,
                "paused" => State == AppState.Play && !IsRunning ? 1 : 0,
                "notecount" => session?.NoteCount ?? 0,
                "notevalue" => session?.NoteValue ?? 0,
                "currentscore" => Score(false),
                "minusscore" => Score(true),
                "gamescore" => ScoreEx,
                "currentcombo" => Combo,
                "maxcombo" => MaxCombo,
                "count_acrit" => JudgeCount(0),
                "count_crit" => JudgeCount(1),
                "count_great" => JudgeCount(2),
                "count_good" => JudgeCount(3),
                "count_miss" => JudgeCount(4),
                "count_early_crit" => session?.EarlyCrit ?? 0,
                "count_early_great" => session?.EarlyGreat ?? 0,
                "count_early_good" => session?.EarlyGood ?? 0,
                "count_early_miss" => session?.EarlyMiss ?? 0,
                "count_late_crit" => session?.LateCrit ?? 0,
                "count_late_great" => session?.LateGreat ?? 0,
                "count_late_good" => session?.LateGood ?? 0,
                "count_late_miss" => session?.LateMiss ?? 0,
                "earlynotes" => session == null ? 0 : session.EarlyCrit + session.EarlyGreat + session.EarlyGood,
                "latenotes" => session == null ? 0 : session.LateCrit + session.LateGreat + session.LateGood,
                _ => null,
            };
            value = number.HasValue ? CmpfValue.FromNumber(number.Value) : CmpfValue.Undefined;
            return number.HasValue;
        }

        public bool TryReadInstance(string objectName, string name, int index, out CmpfValue value)
        {
            value = CmpfValue.Undefined;
            if (index != 0 || Session == null || Vsm == null ||
                !string.Equals(objectName, "cc", StringComparison.OrdinalIgnoreCase))
                return false;
            string key = (name ?? string.Empty).ToLowerInvariant();
            if (key.StartsWith("mod_", StringComparison.Ordinal))
            {
                string mod = name.Substring(4);
                double current = Mods.Read(Vsm, mod, GimmickTimeMs, double.NaN);
                if (double.IsNaN(current)) current = ModDefaultFor(mod) ?? double.NaN;
                if (double.IsNaN(current)) return false;
                value = CmpfValue.FromNumber(current);
                return true;
            }
            if (key == "timings")
            {
                var windows = new CmpfArray(5);
                for (int slot = 0; slot < 5; slot++)
                    windows.Items.Add(CmpfValue.FromNumber(Session.JudgeWindow(slot)));
                value = CmpfValue.FromArray(windows);
                return true;
            }
            if (key == "jacket_manage_mode")
            {
                value = CmpfValue.FromString(JacketCatalog?.Mode);
                return true;
            }
            double? number = key switch
            {
                "song_speed" => MusicSpeed,
                "currentms" => NowMs,
                "cpos" => NowMs / 1000.0,
                "currentbeataccurate" => Vsm.BeatAtTime(GimmickTimeMs),
                "bpm" => Vsm.BpmAtTime(GimmickTimeMs),
                "bps" => Vsm.BpmAtTime(GimmickTimeMs) / 60.0,
                "notecount" => Session.NoteCount,
                "enable_music_control" => MusicControlEnabled ? 1 : 0,
                "enable_skin_change" => SkinChangeEnabled ? 1 : 0,
                "enable_distort_bg" => DistortBackgroundEnabled ? 1 : 0,
                "jacket_glow" => JacketGlowEnabled ? 1 : 0,
                "new_prtrx_calculation" => NewTrapezoidCalculation ? 1 : 0,
                _ => null,
            };
            value = number.HasValue ? CmpfValue.FromNumber(number.Value) : CmpfValue.Undefined;
            return number.HasValue;
        }

        /// <summary>Profile name shown by chart scripts; the port has no profile system.</summary>
        public string PlayerName => string.Empty;

        // ------------------------------------------------------- ICmpfJudge

        public double JudgeCount(int type)
        {
            if (Session == null) return 0.0;
            switch (type)
            {
                case 0: return Session.Acrit;
                case 1: return Session.Crit;
                case 2: return Session.Great;
                case 3: return Session.Good;
                case 4: return Session.Miss;
                default: return 0.0;
            }
        }

        public void AddJudgeCount(int type, int count, bool early)
        {
            if (Session == null || count == 0) return;
            Play.PlaySession session = Session;
            Play.Judge judge;
            switch (type)
            {
                case 0: session.Acrit += count; judge = Play.Judge.Acrit; break;
                case 1:
                    if (early) session.EarlyCrit += count; else session.LateCrit += count;
                    judge = Play.Judge.Crit;
                    break;
                case 2:
                    if (early) session.EarlyGreat += count; else session.LateGreat += count;
                    judge = Play.Judge.Great;
                    break;
                case 3:
                    if (early) session.EarlyGood += count; else session.LateGood += count;
                    judge = Play.Judge.Good;
                    break;
                case 4:
                    if (early) session.EarlyMiss += count; else session.LateMiss += count;
                    judge = Play.Judge.Miss;
                    break;
                default:
                    return;
            }

            session.AccuracySum += Play.PlaySession.Weight(judge) * count;
            session.AccuracyCount = Math.Max(0, session.AccuracyCount + count);
            // Same combo rules as the reference: a miss resets it (and removing misses restores
            // it), good leaves it alone, everything else adds to it.
            if (type == 4)
                session.Combo = count > 0 ? 0 : Math.Max(0, session.Combo - count);
            else if (type != 3)
                session.Combo = Math.Max(0, session.Combo + count);
            if (session.Combo > session.MaxCombo) session.MaxCombo = session.Combo;
        }

        public double Combo => Session?.Combo ?? 0.0;

        public double MaxCombo => Session?.MaxCombo ?? 0.0;

        public double Score(bool minus)
            => Session == null ? 0.0 : minus ? Session.MinusScore : Session.Score;

        public double ScoreEx
            => Session == null ? 0.0 : 3.0 * Session.Acrit + 2.0 * Session.Crit + Session.Great;

        public void SetJudgeWindow(int slot, double milliseconds)
            => Session?.SetJudgeWindow(slot, milliseconds);

        public void ResetJudgeWindows() => Session?.ResetJudgeWindows();
        public int JudgedCount => Session == null
            ? 0
            : Session.Acrit + Session.Crit + Session.Great + Session.Good + Session.Miss;

        public static double InitialBpm(SongEntry song) => ParseBpm(song?.BpmDisplay) * 2.0;

        static double ParseBpm(string s)
        {
            if (double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double v) && v > 1)
                return v;
            return 120;
        }

        static string ReadChartId(string chartPath, string difficulty, string fallback)
        {
            string directory = Path.GetDirectoryName(chartPath);
            string info = Path.Combine(directory, "info.json");
            string shatterInfo = Path.Combine(directory, "shatterinfo.json");
            string id = ChartLibrary.ReadJsonString(info, "chart_id");
            string shatterDifficulty = ChartLibrary.ReadJsonString(shatterInfo, "difficulty_name");
            if (string.IsNullOrEmpty(id) ||
                string.Equals(shatterDifficulty, difficulty, StringComparison.OrdinalIgnoreCase))
            {
                string shatterId = ChartLibrary.ReadJsonString(shatterInfo, "chart_id");
                if (!string.IsNullOrEmpty(shatterId)) return shatterId;
            }
            return string.IsNullOrEmpty(id) ? fallback : id;
        }

        internal static double ChartPreroll(VscChart chart, out double firstNoteMs)
        {
            firstNoteMs = double.MaxValue;
            foreach (var e in chart.Events)
                if (e.Type != 3) firstNoteMs = Math.Min(firstNoteMs, e.Ms);
            if (firstNoteMs == double.MaxValue) firstNoteMs = 0.0;

            // Original start position (cc_Create_0:109): always a pre-roll, with another
            // 1.5s when the chart already starts with notes at t=0.
            const double countInSeconds = 1.5;
            double startSec = Math.Min(firstNoteMs / 1000.0 - 1.5, 0.0) - countInSeconds;
            return startSec * 1000.0;
        }

        internal static bool ReadGimmickFlag(string chartPath, string difficulty, string key, bool fallback)
        {
            try
            {
                string directory = Path.GetDirectoryName(chartPath);
                if (string.IsNullOrEmpty(directory)) return fallback;
                string specific = Path.Combine(directory,
                    (difficulty ?? string.Empty) + "_cgmk_config.json");
                string global = Path.Combine(directory, "cgmk_config.json");
                string config = File.Exists(specific)
                    ? specific
                    : File.Exists(global) ? global : null;
                if (config == null) return fallback;
                string value = ChartLibrary.ReadJsonString(config, key);
                return bool.TryParse(value, out bool enabled) ? enabled : fallback;
            }
            catch
            {
                return fallback;
            }
        }
    }
}
