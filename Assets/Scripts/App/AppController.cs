using System;
using System.Collections.Generic;
using System.IO;

namespace InfinityCreating.App
{
    public enum AppState
    {
        Boot,
        MainMenu,
        SongSelect,
        Settings,
        Play,
        Results,
    }

    /// <summary>
    /// Owns the song list, the loaded chart/session, the clock and the screen flow.
    /// Pure C# on purpose (rule R1): Unity only talks to it through method calls and properties,
    /// and it can be driven from a test without a scene.
    /// </summary>
    public sealed class AppController
    {
        readonly ITimeSource clock;
        readonly List<SongEntry> songs = new List<SongEntry>();
        int songIndex;
        int diffIndex;
        AppState settingsReturnState = AppState.MainMenu;

        /// <summary>Diagnostics sink; the Unity layer points this at <c>Debug.Log</c>.</summary>
        public Action<string> Log;

        /// <summary>Raised after a chart has been loaded and the clock restarted (audio hooks in here).</summary>
        public event Action<SongEntry, string> ChartStarted;
        /// <summary>Raised after jumpto_beat has moved the clock; the audio layer seeks to the same ms.</summary>
        public event Action<double> PlaybackJumped;
        /// <summary>Raised after playspeed has changed <see cref="MusicSpeed"/>; the audio layer sets its pitch.</summary>
        public event Action<double> PlaybackSpeedChanged;

        public AppController(string chartsRoot, ITimeSource clock = null)
        {
            this.clock = clock ?? new SongClock();
            ChartsRoot = chartsRoot ?? string.Empty;
            foreach (var s in ChartLibrary.Scan(ChartsRoot)) songs.Add(s);
        }

        // ------------------------------------------------------------------ state
        public AppState State { get; private set; } = AppState.Boot;
        public string ChartsRoot { get; private set; }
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
            get => autoplay;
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

        /// <summary>Player op_note_speed; VSM's scrollspeed default is speed/5+1.</summary>
        public int NoteSpeed { get; set; } = 1;

        /// <summary>Song time the renderer should draw; visuals use timing + visual offset, like the original.</summary>
        public double VisualTimeMs => clock.NowMs - TimingOffsetMs - VisualOffsetMs;

        /// <summary>Song time judgement compares against (<c>currentms - op_timing_offset</c>).</summary>
        public double JudgeTimeMs => clock.NowMs - TimingOffsetMs;

        /// <summary>Time of the last note event (used to decide when the chart is over).</summary>
        public double LastNoteMs { get; private set; }
        public double LastPlaybackJumpMs { get; private set; } = double.NaN;

        /// <summary>
        /// Current song speed set by the <c>playspeed</c> gmk. Multiplies chart time and the audio
        /// pitch together; 1 is normal playback and it resets on every chart load.
        /// </summary>
        public double MusicSpeed { get; private set; } = 1.0;
        public bool MusicControlEnabled { get; private set; } = true;
        public bool SkinChangeEnabled { get; private set; }
        public bool DistortBackgroundEnabled { get; private set; } = true;
        public bool JacketGlowEnabled { get; private set; }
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
                Log?.Invoke($"[Infinity/Creating] no charts under {ChartsRoot}");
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

        /// <summary>
        /// Transactional reload used by pause/results "restart". Nothing is committed until the
        /// chart and play session have both been rebuilt successfully.
        /// </summary>
        public bool ReloadCurrentChart() => LoadCurrentChart(preserveOldStateOnFailure: true);

        bool LoadCurrentChart(bool preserveOldStateOnFailure)
        {
            var song = CurrentSong;
            if (song == null || song.Difficulties.Count == 0)
            {
                LastError = "没有可播放的谱面。";
                if (!preserveOldStateOnFailure) State = AppState.SongSelect;
                return false;
            }

            try
            {
                diffIndex = Math.Clamp(diffIndex, 0, song.Difficulties.Count - 1);
                string diff = song.Difficulties[diffIndex];
                string chartPath = ChartLibrary.DifficultyPath(song, diff);
                var chart = VscParser.ParseFile(chartPath);
                // Future sidecars (.vsm/.vsp/gmk) must be fully parsed here, before any existing
                // Chart/Session/clock state is committed. A sidecar failure leaves the old run intact.

                var session = new Play.PlaySession { Autoplay = autoplay };
                double bpm = ParseBpm(song.BpmDisplay) * 2.0;   // the game starts from bpm_display * 2
                session.Build(chart, bpm);
                string vsmPath = Path.ChangeExtension(chartPath, ".vsm");
                var vsm = VsmTimeline.Load(vsmPath, chart, bpm, NoteSpeed);
                var vsp = VspCatalog.LoadForChart(chartPath);
                vsp.AddTimelineDiagnostics(vsm);
                var text = TextCatalog.Load(chartPath, diff);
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

                double firstNoteMs = double.MaxValue;
                foreach (var e in chart.Events)
                    if (e.Type != 3) firstNoteMs = Math.Min(firstNoteMs, e.Ms);
                if (firstNoteMs == double.MaxValue) firstNoteMs = 0.0;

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
                MusicControlEnabled = musicControlEnabled;
                SkinChangeEnabled = skinChangeEnabled;
                DistortBackgroundEnabled = distortBackgroundEnabled;
                JacketGlowEnabled = jacketGlowEnabled;
                NewTrapezoidCalculation = newTrapezoidCalculation;
                LastError = null;

                // Original start position (cc_Create_0:109): always a pre-roll, with another
                // 1.5s when the chart already starts with notes at t=0.
                const double countInSeconds = 1.5;
                double startSec = Math.Min(firstNoteMs / 1000.0 - 1.5, 0.0) - countInSeconds;
                ChartStartMs = startSec * 1000.0;
                clock.Start(ChartStartMs);
                // playspeed is scoped to one chart run; a reload must start from normal speed.
                MusicSpeed = 1.0;
                clock.SetSpeed(1.0);
                LastJudge = -1;
                LastJudgeAt = 0;
                JudgedThisFrame = false;
                State = AppState.Play;

                Log?.Invoke($"[Infinity/Creating] {song.FolderRel}/{diff}.vsc  events={Chart.Events.Count} noteCount={Session.NoteCount} first={firstNoteMs:F0}ms start={ChartStartMs:F0}ms warnings={Chart.Warnings.Count} vsmMods={Vsm.Events.Count} vspImages={Vsp.Images.Count} textFiles={Text.LoadedFiles} textTracks={Text.Tracks.Count} jacketMode={JacketCatalog.Mode}");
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
            string nextRoot = string.IsNullOrWhiteSpace(candidateRoot) ? ChartsRoot : candidateRoot;
            if (!System.IO.Directory.Exists(nextRoot))
            {
                LastError = "曲库目录不存在：" + nextRoot;
                return false;
            }

            string oldFolder = CurrentSong != null ? CurrentSong.FolderRel : string.Empty;
            string oldDifficulty = CurrentDifficulty ?? string.Empty;
            List<SongEntry> refreshed;
            try
            {
                refreshed = ChartLibrary.Scan(nextRoot);
            }
            catch (Exception ex)
            {
                LastError = "刷新曲库失败：" + ex.Message;
                return false;
            }

            songs.Clear();
            songs.AddRange(refreshed);
            ChartsRoot = nextRoot;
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
            LibraryRefreshMessage = difficultyMissing || songMissing
                ? $"曲库已刷新：{songs.Count} 首，原选择已失效并回退"
                : $"曲库已刷新：{songs.Count} 首";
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

        public void OpenResults()
        {
            State = AppState.Results;
            clock.Pause();
        }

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

                // playspeed fires as a callback; every event crossed in this frame composes.
                if (MusicControlEnabled &&
                    Play.PlaySpeedGimmick.TryFindCrossings(
                        Vsm, previousMs, currentMs, out double speedFactor, out int speedLine))
                {
                    ApplyMusicSpeed(MusicSpeed * speedFactor, speedLine);
                    currentMs = clock.NowMs;
                }

                if (MusicControlEnabled &&
                    Play.JumptoBeatGimmick.TryFindCrossing(
                        Vsm, previousMs, currentMs, out var jump))
                {
                    clock.Seek(jump.TargetMs);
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
                OpenResults();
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
        public int JudgedCount => Session == null
            ? 0
            : Session.Acrit + Session.Crit + Session.Great + Session.Good + Session.Miss;

        static double ParseBpm(string s)
        {
            if (double.TryParse(s, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double v) && v > 1)
                return v;
            return 120;
        }

        static bool ReadGimmickFlag(string chartPath, string difficulty, string key, bool fallback)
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
