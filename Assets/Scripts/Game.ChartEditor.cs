using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using InfinityCreating.View;
using UnityEngine;

namespace InfinityCreating
{
    public sealed partial class Game
    {
        readonly ChartEditorView chartEditor = new ChartEditorView();
        static readonly KeyCode[] EditorTestLaneKeys = { KeyCode.D, KeyCode.F, KeyCode.J, KeyCode.K };
        App.AppState editorReturn;
        Coroutine editorAudioLoad;
        Audio.EditorHitSound editorHitSound;
        double editorStartMs;
        string lastDraftText, lastVsmDraft;
        CanvasFiles lastCanvasDraft;
        Exception draftFailure;
        float draftAfter;
        bool editorTuningDirty;
        float editorTuningSaveAt;
        static string EditorStorage => Path.Combine(GameRoot, SaveDirectoryName, "ChartEditor");
        static string PortableCharts => Path.Combine(GameRoot, "Charts");

        void OpenNewChart()
        {
            preview?.Stop();
            editorReturn = App.AppState.MainMenu;
            chartEditor.Open(null, null, null);
            app.OpenChartEditor();
        }

        void OpenSelectedChart()
        {
            var song = app.CurrentSong;
            if (song == null || song.Difficulties.Count == 0) return;
            editorReturn = App.AppState.SongSelect;
            try
            {
                OpenEditorDocument(song, song.Difficulties[app.DiffIndex]);
                app.OpenChartEditor();
            }
            catch (Exception error)
            {
                songSelectView.ShowNotice(error.Message);
            }
        }

        void OpenEditorDocument(SongEntry song, string difficulty)
        {
            SyncEditorTuning(flush: true);
            var doc = new ChartDocument(ChartLibrary.DifficultyPath(song, difficulty), App.AppController.InitialBpm(song), EditorStorage);
            StopEditorAudio(true);
            chartEditor.Open(song, difficulty, doc);
            try
            {
                chartEditor.LoadWorkspace(EditorStorage);
                chartEditor.OpenGimmicks(new GimmickDocument(doc.Path, EditorStorage));
            }
            catch (Exception error) { chartEditor.Report("VSM 无法编辑：" + error.Message); }
            lastCanvasDraft = chartEditor.Gimmicks?.Assets;
            lastVsmDraft = chartEditor.Gimmicks?.Text;
            chartEditor.ApplyEditorTuning(settings.HitSoundVolume, ResolveEditorPreviewOffset(), settings.EditorNoteZoom);
            lastDraftText = doc.Text;
            draftFailure = null;
            editorAudioLoad = StartCoroutine(LoadEditorAudio(song.AudioPath));
        }

        /// <summary>
        /// Chart time to draw at the judgement line. The editor clock follows <c>dspTime</c> (the mixer),
        /// while the player hears the mix one output buffer later; drawing at raw <c>NowMs</c> puts the
        /// line ahead of the song and of the hit click by that latency. See <see cref="App.PreviewLatency"/>.
        /// </summary>
        double EditorPlayheadMs =>
            audioClock.NowMs - App.PreviewLatency.Clamp(chartEditor.PreviewOffsetMs) * audioClock.Speed;

        /// <summary>
        /// The saved preview offset, seeded on first use: a calibrated timing/visual offset already
        /// describes this machine's output latency, so it wins over the DSP buffer estimate.
        /// </summary>
        double ResolveEditorPreviewOffset()
        {
            if (settings.EditorPreviewOffsetMs >= 0) return settings.EditorPreviewOffsetMs;
            AudioSettings.GetDSPBufferSize(out int samplesPerBuffer, out int numBuffers);
            settings.EditorPreviewOffsetMs = App.PreviewLatency.SeedOffsetMs(settings.TimingOffsetMs,
                settings.VisualOffsetMs,
                App.PreviewLatency.EstimateMs(numBuffers, samplesPerBuffer, AudioSettings.outputSampleRate));
            editorTuningDirty = true;
            return settings.EditorPreviewOffsetMs;
        }

        /// <summary>Copies slider moves into the settings and saves them once the user stops dragging.</summary>
        void SyncEditorTuning(bool flush = false)
        {
            if (chartEditor.ConsumeEditorTuningChange())
            {
                settings.EditorNoteZoom = chartEditor.NoteZoom;
                settings.HitSoundVolume = chartEditor.HitSoundVolume;
                settings.EditorPreviewOffsetMs = App.PreviewLatency.Clamp(chartEditor.PreviewOffsetMs);
                editorTuningDirty = true;
                editorTuningSaveAt = Time.unscaledTime + .8f;
            }
            if (!editorTuningDirty || (!flush && Time.unscaledTime < editorTuningSaveAt)) return;
            editorTuningDirty = false;
            SaveSettings();
        }

        IEnumerator LoadEditorAudio(string path)
        {
            // Keep the download owned by this screen when switching difficulties or entering a test.
            yield return null;
            yield return track.Load(path);
            chartEditor.AudioLength = track.LengthMs;
            editorAudioLoad = null;
        }

        void StopEditorAudio(bool unload)
        {
            editorHitSound?.Stop();
            if (editorAudioLoad != null)
            {
                StopCoroutine(editorAudioLoad);
                editorAudioLoad = null;
            }
            if (chartEditor.Playing)
            {
                chartEditor.Cursor = EditorPlayheadMs;
                chartEditor.Playing = false;
            }
            audioClock.Pause();
            if (unload)
            {
                chartEditor.Waveform = null;
                track.Unload();
            }
            else track.Stop();
        }

        void ToggleEditorAudio()
        {
            if (chartEditor.Playing) { StopEditorAudio(false); return; }
            if (editorAudioLoad != null) { chartEditor.Report("音乐正在加载。"); return; }
            if (!track.HasClip) { chartEditor.Report("找不到可播放的 OGG 音频。"); return; }
            if (chartEditor.HitSoundEnabled && editorHitSound.IsLoading)
            { chartEditor.Report("打击音正在加载。"); return; }
            if (chartEditor.LoopActive && (chartEditor.Cursor < chartEditor.LoopStart || chartEditor.Cursor >= chartEditor.LoopEnd))
                chartEditor.Cursor = chartEditor.LoopStart;
            else if (chartEditor.Cursor >= track.LengthMs) chartEditor.Cursor = 0;
            if (chartEditor.HitSoundEnabled && !editorHitSound.IsAvailable)
                chartEditor.Report("打击音文件缺失或无法读取，请检查 Content/Play/editor-hit.wav。");
            StartEditorAudio(chartEditor.Cursor);
        }

        void SeekEditor(double ms)
        {
            chartEditor.Cursor = ms;
            if (!chartEditor.Playing) return;
            if (ms >= track.LengthMs) { StopEditorAudio(false); chartEditor.Cursor = ms; return; }
            StartEditorAudio(ms);
        }

        void StartEditorAudio(double ms)
        {
            editorHitSound.Stop();
            AudioSettings.GetDSPBufferSize(out int samplesPerBuffer, out _);
            double now = AudioSettings.dspTime;
            double lead = Math.Max(.035, 2.0 * samplesPerBuffer / AudioSettings.outputSampleRate);
            double start = now + lead;
            // The playhead is drawn `PreviewOffsetMs` behind the mix, so starting the clip at `ms`
            // would snap the drawn time back by the offset on the first frame. Start that much
            // further in and the playhead continues from `ms` (App.PreviewLatency.StartPositionMs).
            float speed = chartEditor.EditorSpeed;
            double playFrom = Math.Min(track.LengthMs,
                ms + App.PreviewLatency.Clamp(chartEditor.PreviewOffsetMs) * speed);
            editorStartMs = playFrom;
            audioClock.AudioDriven = true;
            audioClock.SetSpeed(speed);
            track.SetSpeed(speed);
            track.SetVolume(settings.MusicVolume / 100f);
            track.PlayScheduledFrom(playFrom, start);
            audioClock.StartAt(playFrom, start);
            chartEditor.Playing = true;
            QueueEditorHits(now);
        }

        void QueueEditorHits(double now)
        {
            if (chartEditor.HitSoundEnabled)
                editorHitSound.Update(chartEditor.Document.Chart, audioClock, now,
                    Math.Max(editorStartMs, chartEditor.Cursor),
                    chartEditor.LoopActive ? chartEditor.LoopEnd : track.LengthMs,
                    App.PreviewLatency.VoiceVolume(chartEditor.HitSoundVolume));
            else editorHitSound.Stop();
        }

        void TickEditor()
        {
            if (app.State != App.AppState.ChartEditor) return;
            SyncEditorTuning();
            chartEditor.PlotSpeed = settings.NoteSpeed;
            if (chartEditor.NeedsWaveform && editorAudioLoad == null)
                chartEditor.Waveform = track.ReadWaveform(chartEditor.Waveform);
            if (chartEditor.Playing)
            {
                audioClock.Advance(Time.unscaledDeltaTime * 1000.0);
                chartEditor.Cursor = EditorPlayheadMs;
                if (chartEditor.LoopActive && chartEditor.Cursor >= chartEditor.LoopEnd)
                {
                    chartEditor.Cursor = chartEditor.LoopStart;
                    StartEditorAudio(chartEditor.Cursor);
                }
                else if (chartEditor.Cursor >= track.LengthMs)
                {
                    StopEditorAudio(false);
                    chartEditor.Cursor = track.LengthMs;
                }
                else if (audioClock.Speed != chartEditor.EditorSpeed) StartEditorAudio(chartEditor.Cursor);
                else QueueEditorHits(AudioSettings.dspTime);
            }
            var doc = chartEditor.Document;
            if (doc == null || doc.Text == lastDraftText && chartEditor.Gimmicks?.Text == lastVsmDraft && chartEditor.Gimmicks?.Assets==lastCanvasDraft || Time.unscaledTime < draftAfter) return;
            draftAfter = Time.unscaledTime + 1f;
            TryWriteEditorDraft();
        }

        bool TryWriteEditorDraft()
        {
            var doc = chartEditor.Document;
            var gmk = chartEditor.Gimmicks;
            if (doc == null || doc.Text == lastDraftText && gmk?.Text == lastVsmDraft && gmk?.Assets==lastCanvasDraft && draftFailure == null) return true;
            try
            {
                if (gmk != null && (lastVsmDraft != gmk.Text || gmk.Assets!=lastCanvasDraft))
                {
                    gmk.WriteDraft();
                    lastCanvasDraft=gmk.Assets;
                    lastVsmDraft = gmk.Text;
                }
                if (doc.Text != lastDraftText) doc.WriteDraft();
                lastDraftText = doc.Text;
                draftFailure = null;
                return true;
            }
            catch (Exception error)
            {
                draftFailure = error;
                chartEditor.Report("无法写入草稿：" + error.Message);
                return false;
            }
        }

        void CloseChartEditor()
        {
            if (!TryWriteEditorDraft()) return;
            StopEditorAudio(true);
            SyncEditorTuning(flush: true);
            chartEditor.Open(null, null, null);
            if (editorReturn == App.AppState.SongSelect) OpenSongSelect(false);
            else app.OpenMainMenu();
        }

        void SaveEditorChart()
        {
            var doc = chartEditor.Document;
            if (doc == null) return;
            if (!TryWriteEditorDraft()) return;
            try
            {
                var gmk = chartEditor.Gimmicks;
                bool saveVsm = gmk?.Dirty == true;
                string saved = doc.Dirty || !saveVsm ? Path.GetFileName(doc.Path) : "";
                doc.Save();
                if (saveVsm)
                {
                    if (gmk.VsmDirty) saved += " " + Path.GetFileName(gmk.Target);
                    if (gmk.Assets.Dirty) saved += " 画布对象";
                    gmk.Save();
                }
                lastDraftText = doc.Text;
                ChartStatsService.ClearCache();
                chartEditor.Report("已保存 " + saved);
            }
            catch (Exception error) { chartEditor.Report(error.Message); }
        }

        void TestEditorChart(bool fromCursor, bool auto)
        {
            SyncEditorTuning(flush: true);
            if (!TryWriteEditorDraft()) return;
            StopEditorAudio(true);
            var doc = chartEditor.Document;
            if (!app.StartEditorTest(chartEditor.Song, chartEditor.Difficulty, doc.Chart,
                    fromCursor ? chartEditor.Cursor : null, auto, chartEditor.PreviewSources()))
            {
                chartEditor.Report(app.LastError);
                editorAudioLoad = StartCoroutine(LoadEditorAudio(chartEditor.Song.AudioPath));
            }
        }

        void ReturnFromEditorTest()
        {
            // Cancel any pending gameplay decode before borrowing the audio source again.
            if (chartAudioLoad != null)
            {
                StopCoroutine(chartAudioLoad);
                chartAudioLoad = null;
            }
            track.Unload();
            audioLoading = false;
            app.OpenChartEditor();
            ReactToStateChange();
            chartEditor.Report("已返回编辑位置");
            editorAudioLoad = StartCoroutine(LoadEditorAudio(chartEditor.Song.AudioPath));
        }

        [Serializable]
        sealed class CreatedSongInfo
        {
            public string chart_id, name, formatted_name, artist, bpm_display;
            public bool is_published = true;
            public bool has_encore;
        }

        void CreateEditorSong()
        {
            string staging = null;
            try
            {
                string id = chartEditor.SongId.Trim();
                if (id.Length == 0 || id.Length > 64 || id.Any(c => !(char.IsLetterOrDigit(c) || c == '-' || c == '_')))
                    throw new IOException("曲目 ID 请用 1–64 个字母、数字、下划线或连字符。");
                if (string.IsNullOrWhiteSpace(chartEditor.Title))
                    throw new IOException("请输入曲名。");
                if (!ChartDocument.TryNumber(chartEditor.FirstBpm, out double bpm) || bpm <= 1 || bpm > 10000)
                    throw new IOException("初始 BPM 必须大于 1，最多 10000。");
                string audio = CleanImportPath(chartEditor.MusicPath);
                if (!File.Exists(audio) || !string.Equals(Path.GetExtension(audio), ".ogg", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("请选一个有效的 OGG 文件。");
                string jacket = CleanImportPath(chartEditor.JacketPath);
                string ext = Path.GetExtension(jacket).ToLowerInvariant();
                if (jacket.Length > 0 && (!File.Exists(jacket) || ext != ".png" && ext != ".jpg" && ext != ".jpeg"))
                    throw new IOException("曲绘请选择 PNG 或 JPG。");

                string destination = Path.Combine(PortableCharts, id);
                if (Directory.Exists(destination) || app.Songs.Any(s => string.Equals(s.FolderRel, id, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("曲库里已有这个 ID，请使用另一个 ID。");
                Directory.CreateDirectory(PortableCharts);
                // Stage outside Charts so an incomplete import is never picked up by a scan.
                staging = Path.Combine(GameRoot, ".chart-import-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                string difficulty = ChartEditorView.Difficulties[chartEditor.NewDifficulty];
                string name = chartEditor.Title.Trim();
                var info = new CreatedSongInfo
                {
                    chart_id = id, name = name, formatted_name = name, artist = chartEditor.Artist.Trim(),
                    bpm_display = ChartDocument.Number(bpm), has_encore = difficulty == "ENCORE"
                };
                File.Copy(audio, Path.Combine(staging, "music.ogg"));
                if (jacket.Length > 0) File.Copy(jacket, Path.Combine(staging, "jacket" + (ext == ".jpeg" ? ".jpg" : ext)));
                ChartDocument.WriteAtomic(Path.Combine(staging, "info.json"), JsonUtility.ToJson(info, true));
                ChartDocument.WriteAtomic(Path.Combine(staging, difficulty + ChartLibrary.ChartExtension), InitialTiming(bpm));
                Directory.Move(staging, destination);
                staging = null;
                OpenEditorDocument(RefreshEditorSong(id), difficulty);
                chartEditor.Report("曲目已创建");
            }
            catch (Exception error) { chartEditor.Report(error.Message); }
            finally
            {
                if (staging != null && Directory.Exists(staging))
                {
                    foreach (string file in Directory.GetFiles(staging)) File.Delete(file);
                    Directory.Delete(staging);
                }
            }
        }

        static string CleanImportPath(string path) => path.Trim().Trim('"');

        static string InitialTiming(double bpm) =>
            $"0,3,0,b:{ChartDocument.Number(bpm)}|t:0|v:undefined|s:undefined\n";

        SongEntry RefreshEditorSong(string folder)
        {
            app.ReloadLibrary(ResolveChartRoots(customSongsRoot));
            ChartStatsService.ClearCache();
            return FindSong(folder) ?? throw new IOException("曲库没有找到这首曲目。");
        }

        void SwitchEditorDifficulty(string difficulty, bool copy)
        {
            if (difficulty == chartEditor.Difficulty || !TryWriteEditorDraft()) return;
            try
            {
                var song = chartEditor.Song;
                if (!song.Difficulties.Contains(difficulty))
                {
                    string filename = Path.Combine(song.FolderOfChart(chartEditor.Difficulty), difficulty + ChartLibrary.ChartExtension);
                    string data = copy ? chartEditor.Document.Text : InitialTiming(chartEditor.Document.Timing.BpmAtTime(0));
                    using (var file = new FileStream(filename, FileMode.CreateNew, FileAccess.Write))
                    using (var writer = new StreamWriter(file, new UTF8Encoding(false))) writer.Write(data);
                    song = RefreshEditorSong(song.FolderRel);
                }
                OpenEditorDocument(song, difficulty);
            }
            catch (Exception error) { chartEditor.Report(error.Message); }
        }

        static string ChooseEditorFile(bool music)
        {
#if UNITY_EDITOR
            return UnityEditor.EditorUtility.OpenFilePanel(music ? "选择音乐" : "选择曲绘", "", music ? "ogg" : "png,jpg,jpeg");
#elif UNITY_STANDALONE_WIN
            return EditorFilePicker.Open(music ? "选择音乐" : "选择曲绘",
                music ? "OGG 音乐\0*.ogg\0\0" : "曲绘\0*.png;*.jpg;*.jpeg\0\0");
#else
            return null;
#endif
        }
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    static class EditorFilePicker
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        sealed class OpenFileName
        {
            public int Size = Marshal.SizeOf<OpenFileName>();
            public IntPtr Owner = GetActiveWindow(), Instance = IntPtr.Zero;
            public string Filter, CustomFilter;
            public int MaxCustomFilter, FilterIndex = 1;
            public IntPtr File;
            public int MaxFile = 32768;
            public string FileTitle;
            public int MaxFileTitle;
            public string InitialDir, Title;
            public int Flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008;
            public short FileOffset, FileExtension;
            public string DefaultExt;
            public IntPtr CustomData, Hook;
            public string TemplateName;
            public IntPtr Reserved;
            public int ReservedValue, FlagsEx;
        }

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetOpenFileName([In, Out] OpenFileName request);

        public static string Open(string title, string filter)
        {
            const int capacity = 32768;
            IntPtr buffer = Marshal.AllocHGlobal(capacity * sizeof(char));
            try
            {
                Marshal.WriteInt16(buffer, 0);
                var request = new OpenFileName
                {
                    Title = title,
                    Filter = filter,
                    File = buffer, MaxFile = capacity
                };
                return GetOpenFileName(request) ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }
#endif
}
