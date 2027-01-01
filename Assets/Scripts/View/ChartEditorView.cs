using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        public static readonly string[] Difficulties = { "OPENING", "MIDDLE", "FINALE", "ENCORE", "SHATTER", "BACKSTAGE" };
        static readonly int[] Divisions = { 1, 2, 3, 4, 6, 8, 12, 16 };
        readonly ModernUi ui = new ModernUi();
        readonly HashSet<int> selection = new HashSet<int>();
        VscEvent[] clipboard = Array.Empty<VscEvent>(), dragging = Array.Empty<VscEvent>();
        VscEvent? hold;
        Vector2 mouseDown;
        double dragTime;
        int dragColumn;
        bool box, paste, help;
        int width = 1, kind, division = 3, tab = 1, group, bpmIndex;
        float zoom = 1;
        public float NoteZoom
        {
            get => zoom;
            set
            {
                float next = App.AppSettings.ClampEditorZoom(value);
                if (next == zoom) return;
                zoom = next;
                tuningChanged = true;
            }
        }
        string bpm = "120", time = "0", speed = "1", density = "", localDensity = "240";
        bool fake;
        string notice;
        SkinProvider skin;

        public GimmickDocument Gimmicks { get; private set; }
        public App.EditorPreviewSources PreviewSources() => Gimmicks?.Dirty == true
            ? new App.EditorPreviewSources(Gimmicks) : null;

        public void OpenGimmicks(GimmickDocument document)
        {
            Gimmicks = document;
            RestoreCues();
            if (document.Assets.RecoveryWarning!=null) Report(document.Assets.RecoveryWarning);
            else if (document.Dirty) Report("已恢复演出草稿 · 试打将使用当前修改");
        }

        public SongEntry Song { get; private set; }
        public string Difficulty { get; private set; }
        public ChartDocument Document { get; private set; }
        public double Cursor { get; set; }
        public bool Playing { get; set; }
        public bool HitSoundEnabled { get; private set; } = true;
        /// <summary>Hit-sample gain in percent (App.PreviewLatency.VoiceVolume turns it into a gain).</summary>
        public int HitSoundVolume { get; private set; } = 100;
        /// <summary>Preview audio latency in ms: the playhead is drawn at <c>NowMs - PreviewOffsetMs</c>.</summary>
        public double PreviewOffsetMs { get; private set; }
        public double AudioLength { get; set; }
        public string SongId = "", Title = "", Artist = "", MusicPath = "", JacketPath = "", FirstBpm = "120";
        public int NewDifficulty;

        bool tuningChanged;

        /// <summary>Seeds the note view and preview controls from the saved settings when a document opens.</summary>
        public void ApplyEditorTuning(int hitSoundVolume, double previewOffsetMs, float noteZoom)
        {
            zoom = App.AppSettings.ClampEditorZoom(noteZoom);
            HitSoundVolume = Mathf.Clamp(hitSoundVolume, 0, 100);
            PreviewOffsetMs = App.PreviewLatency.Clamp(previewOffsetMs);
            tuningChanged = false;
        }

        /// <summary>True once per slider or zoom change so the owner can persist the tuning.</summary>
        public bool ConsumeEditorTuningChange()
        {
            if (!tuningChanged) return false;
            tuningChanged = false;
            return true;
        }

        public void Open(SongEntry song, string difficulty, ChartDocument document)
        {
            ResetGimmickView();
            Gimmicks = null;
            Song = song;
            Difficulty = difficulty;
            Document = document;
            Cursor = AudioLength = 0;
            Playing = false;
            tab = 1;
            group = bpmIndex = 0;
            hold = null;
            paste = box = false;
            dragging = Array.Empty<VscEvent>();
            selection.Clear();
            notice = document?.Dirty == true ? "已恢复上次的草稿" : null;
            if (document != null) ReadBpm();
        }

        public void Report(string message) => notice = message;

        public void Draw(SkinProvider provider, Action back, Action save, Action toggleAudio,
            Action<double> seek, Action<bool, bool> test, Action create, Action<string, bool> difficulty,
            Func<bool, string> chooseFile)
        {
            skin = provider;
            if (gmkMode && Gimmicks != null)
            {
                DrawWorkspace(back, save, toggleAudio, seek, test);
                return;
            }
            ui.Begin();
            ui.Backdrop();
            if (Button(40, 35, 126, 52, "‹ 返回")) { if (CommitInspector()) back(); return; }
            Label("ICE", 188, 29, 85, 62, 36, ModernUi.Cyan);
            Label(Document == null ? "新建曲目" : Song.Title, 280, 29, 433, 62, 32);
            if (Document == null)
            {
                DrawCreate(create, chooseFile);
                DrawNotice();
                return;
            }

            if (Button(728, 38, 185, 50, "GMK 编辑", false, Gimmicks != null))
            {
                if (CommitInspector())
                {
                    gmkMode = true;
                    help = false;
                    MeasureWorkspace();
                    CenterGimmicks();
                }
                return;
            }
            if (Button(930, 38, 177, 50, "试听  Space", Playing)) toggleAudio();
            if (Button(1117, 38, 156, 50, "整曲试玩")) { if (CommitInspector()) test(false, false); return; }
            if (Button(1283, 38, 168, 50, "从光标试玩")) { if (CommitInspector()) test(true, false); return; }
            if (Button(1461, 38, 161, 50, "自动预览")) { if (CommitInspector()) test(true, true); return; }
            if (Button(1632, 38, 245, 50, "保存  Ctrl+S", EditorDirty) && CommitInspector()) save();


            Label(Difficulty + "  /  " + Path.GetFileName(Document.Path), 47, 104, 845, 39, 19, ModernUi.TextDim);
            if (Button(1304, 103, 172, 40, "曲目 · P", tab == 0)) tab = 0;
            if (Button(1486, 103, 151, 40, "时间轴", tab == 1)) tab = 1;
            if (Button(1647, 103, 230, 40, "BPM / 时间组", tab == 2)) tab = 2;

            DrawTools();
            DrawField(seek);
            Panel(1304, 156, 573, 784);
            if (tab == 0) DrawSong(difficulty);
            else if (tab == 1) DrawTimeline(seek);
            else DrawTiming();

            Label($"{Cursor:F2} ms", 47, 960, 215, 44, 24);
            Label($"拍 {Document.Timing.BeatAtTime(Cursor):F2}", 278, 960, 226, 44, 20, ModernUi.Cyan);
            float slider = GUI.HorizontalSlider(ui.At(520, 977, 802, 25), (float)Cursor, -3000, (float)MaxTime);
            if (slider != (float)Cursor) seek(slider);
            if (Button(1360, 961, 200, 45, "快捷键", help)) help = !help;
            Label(EditorDirty ? "草稿未发布" : "已保存", 1610, 961, 266, 45, 20,
                EditorDirty ? ModernUi.Magenta : ModernUi.TextDim);
            DrawNotice();
            Keys(back, save, toggleAudio, seek);
        }

        void DrawCreate(Action create, Func<bool, string> chooseFile)
        {
            Panel(392, 148, 1136, 680);
            SongId = Field("曲目 ID", SongId, 451, 193, 1010);
            Title = Field("曲名", Title, 451, 276, 1010);
            Artist = Field("曲师", Artist, 451, 359, 1010);
            FirstBpm = Field("初始 BPM", FirstBpm, 451, 442, 414);
            Label("首个难度", 910, 442, 551, 31, 18, ModernUi.TextDim);
            if (Button(910, 475, 551, 39, Difficulties[NewDifficulty] + "  ›"))
                NewDifficulty = (NewDifficulty + 1) % Difficulties.Length;
            MusicPath = Field("音乐（OGG）", MusicPath, 451, 525, 802);
            if (Button(1266, 555, 195, 42, "选择文件…")) MusicPath = chooseFile(true) ?? MusicPath;
            JacketPath = Field("曲绘（可选）", JacketPath, 451, 608, 802);
            if (Button(1266, 638, 195, 42, "选择文件…")) JacketPath = chooseFile(false) ?? JacketPath;
            if (Button(1102, 723, 359, 55, "创建并打开", true)) create();
        }

        void DrawTools()
        {
            Panel(44, 156, 470, 784);
            Label("音符", 68, 176, 420, 49, 28);
            string[] tools = { "选择", "1  Chip", "2  Bumper", "3  宽条", "4  全宽" };
            for (int i = 0; i < tools.Length; i++)
                if (Button(68 + i % 2 * 210, 244 + i / 2 * 58, 200, 48, tools[i], width == i))
                    SetWidth(i);
            if (Button(68, 435, 200, 48, "Q  Strict", kind == 2)) SetKind(2);
            if (Button(278, 435, 200, 48, "W  地雷", kind == 1)) SetKind(1);
            if (Button(68, 493, 200, 48, "E  Hold", kind == 3)) SetKind(3);
            if (Button(278, 493, 200, 48, "删除选中", false, selection.Count > 0))
                Change(selection, Array.Empty<VscEvent>());
            ui.Divider(68, 568, 410);
            Label($"分音  1/{Divisions[division] * 4}", 68, 584, 228, 42, 22);
            if (Button(309, 585, 77, 42, "−")) StepDivision(-1);
            if (Button(398, 585, 80, 42, "+")) StepDivision(1);
            Label($"流速  {zoom:F2}×", 68, 647, 221, 39, 22);
            NoteZoom = GUI.HorizontalSlider(ui.At(240, 665, 238, 22), zoom,
                App.AppSettings.MinEditorZoom, App.AppSettings.MaxEditorZoom);
            IndexNotes();
            Label($"{selection.Count} 选中  /  {noteCount} 音符",
                68, 690, 243, 32, 20, ModernUi.TextDim);
            if (Button(315, 688, 163, 38, HitSoundEnabled ? "打击音 · 开" : "打击音 · 关", HitSoundEnabled))
                HitSoundEnabled = !HitSoundEnabled;
            Label($"音量  {HitSoundVolume}", 68, 728, 158, 26, 17, ModernUi.TextDim);
            int volume = Mathf.RoundToInt(GUI.HorizontalSlider(ui.At(230, 732, 248, 20), HitSoundVolume, 0, 100));
            if (volume != HitSoundVolume) { HitSoundVolume = volume; tuningChanged = true; }
            Label($"音画延迟  {PreviewOffsetMs:F0} ms", 68, 756, 158, 26, 17, ModernUi.TextDim);
            float offset = GUI.HorizontalSlider(ui.At(230, 760, 248, 20), (float)PreviewOffsetMs, 0, 250);
            if (Math.Abs(offset - PreviewOffsetMs) >= .5)
            {
                PreviewOffsetMs = Math.Round(offset);
                tuningChanged = true;
            }
            Label(group == 0 ? "当前组 · 主时间线" : $"当前组 · {group}", 68, 812, 410, 26, 18, ModernUi.TextDim);
            if (hold.HasValue) Label("Hold 头已固定 · 点击放置尾部", 68, 784, 410, 26, 18, ModernUi.Cyan);
            if (paste) Label("点击粘贴 · 右键取消", 68, 784, 410, 26, 18, ModernUi.Cyan);
            if (Button(68, 840, 200, 49, "撤销  Ctrl+Z", false, Document.CanUndo)) History(false);
            if (Button(278, 840, 200, 49, "重做  Ctrl+Y", false, Document.CanRedo)) History(true);
        }

        void DrawSong(Action<string, bool> difficulty)
        {
            Label(Song.Title, 1330, 177, 500, 53, 28);
            Label(Song.Artist, 1330, 232, 500, 36, 20, ModernUi.TextDim);
            Label("切换难度", 1330, 280, 500, 39, 19, ModernUi.Cyan);
            for (int i = 0; i < Song.Difficulties.Count; i++)
            {
                string key = Song.Difficulties[i];
                if (Button(1330 + i % 2 * 253, 326 + i / 2 * 47, 240, 41, key, key == Difficulty))
                {
                    difficulty(key, false);
                    tab = 0;
                    return;
                }
            }
            Label("创建或复制到空难度", 1330, 548, 500, 41, 20, ModernUi.Cyan);
            if (Button(1330, 604, 493, 46, Difficulties[NewDifficulty] + "  ›"))
                NewDifficulty = (NewDifficulty + 1) % Difficulties.Length;
            bool available = !Song.Difficulties.Contains(Difficulties[NewDifficulty]);
            if (Button(1330, 665, 224, 47, "新建空谱", false, available))
            { difficulty(Difficulties[NewDifficulty], false); tab = 0; }
            if (Button(1567, 665, 256, 47, "复制音符和时间组", false, available))
            { difficulty(Difficulties[NewDifficulty], true); tab = 0; }
        }

        void DrawTimeline(Action<double> seek)
        {
            Label("时间轴", 1330, 176, 500, 48, 28);
            Label($"{Document.Timing.BpmAtTime(Cursor):G} BPM", 1330, 235, 500, 42, 24, ModernUi.Cyan);
            var points = Tempo;
            Label($"{points.Length} 个 BPM 点  ·  {Document.Chart.Groups.Count - 1} 个时间组",
                1330, 282, 500, 42, 20, ModernUi.TextDim);
            if (Button(1330, 347, 493, 47, "编辑 BPM 和时间组"))
            {
                bpmIndex = 0;
                ReadBpm();
                tab = 2;
            }
            ui.Divider(1330, 431, 493);
            var notes = Selected();
            if (notes.Length == 0) return;
            Label($"{notes.Length} 个已选音符", 1330, 461, 500, 44, 24);
            double first = notes.Min(note => note.Ms);
            double last = notes.Max(note => note.Type == 2 ? note.End : note.Ms);
            Label($"{first:F2} – {last:F2} ms", 1330, 516, 500, 39, 22, ModernUi.TextDim);
            if (Button(1330, 575, 493, 47, "定位到第一个音符")) Seek(seek, first);
        }

        VscEvent[] Tempo { get { IndexNotes(); return tempo; } }

        void ReadBpm()
        {
            var points = Tempo;
            bpmIndex = Mathf.Clamp(bpmIndex, 0, points.Length);
            time = ChartDocument.Number(bpmIndex == 0 ? Cursor : points[bpmIndex - 1].Ms);
            bpm = ChartDocument.Number(bpmIndex == 0 ? Document.Timing.BpmAtTime(Cursor) : points[bpmIndex - 1].Bpm);
        }

        void DrawTiming()
        {
            Label("BPM 事件", 1330, 173, 500, 48, 28);
            var points = Tempo;
            bpmIndex = Mathf.Clamp(bpmIndex, 0, points.Length);
            if (Button(1330, 231, 65, 43, "‹")) { bpmIndex--; ReadBpm(); }
            if (Button(1408, 231, 337, 43, bpmIndex == 0 ? "新 BPM 点" : $"{bpmIndex}/{points.Length} · {points[bpmIndex - 1].Ms:F2} ms"))
            { bpmIndex = 0; ReadBpm(); }
            if (Button(1758, 231, 65, 43, "›")) { bpmIndex++; ReadBpm(); }
            time = Field("位置  ms", time, 1330, 288, 236);
            bpm = Field("BPM", bpm, 1586, 288, 237);
            if (Button(1330, 372, 151, 40, "取光标位置")) time = ChartDocument.Number(Cursor);
            if (Button(1492, 372, 158, 40, "应用 BPM", true))
            {
                if (ChartDocument.TryNumber(time, out double ms) && TryBpm(bpm, out double value))
                    Run(() => { Document.PutBpm(ms, value, bpmIndex == 0 ? 0 : points[bpmIndex - 1].SourceLine); selection.Clear(); });
                else Report("请输入有效毫秒和 BPM（大于 1，最多 10000）。");
            }
            if (Button(1661, 372, 162, 40, "删除 BPM", false, bpmIndex > 0))
            {
                Run(() => Document.RemoveBpm(points[bpmIndex - 1].SourceLine));
                selection.Clear();
                bpmIndex = 0;
                ReadBpm();
            }

            ui.Divider(1330, 447, 493);
            Label("时间组", 1330, 464, 500, 46, 28);
            var groups = Document.Chart.Groups;
            int index = Math.Max(0, groups.FindIndex(g => g.Id == group));
            if (Button(1330, 526, 65, 43, "‹")) Group(groups[(index + groups.Count - 1) % groups.Count].Id);
            if (Button(1407, 526, 243, 43, group == 0 ? "主时间线  ›" : $"时间组 {group}  ›"))
                Group(groups[(index + 1) % groups.Count].Id);
            if (Button(1662, 526, 161, 43, "＋ 时间组")) Run(() => Group(Document.AddGroup()));
            if (group == 0)
            {
                Label("新放置的音符会加入当前时间组。", 1330, 600, 500, 38, 20, ModernUi.TextDim);
                return;
            }

            speed = Field("滚动倍率", speed, 1330, 592, 237);
            density = Field("长条密度 BPM（可留空）", density, 1586, 592, 237);
            if (Button(1330, 677, 237, 43, fake ? "✓ 假音符组" : "□ 假音符组", fake)) fake = !fake;
            if (Button(1586, 677, 237, 43, "应用到时间组", true))
            {
                double value = 0;
                bool empty = string.IsNullOrWhiteSpace(density);
                if (ChartDocument.TryNumber(speed, out double rate) && rate != 0 && Math.Abs(rate) <= 8 &&
                    (empty || TryBpm(density, out value)))
                    Run(() => Document.PutGroup(group, rate, empty ? null : value, fake));
                else Report("滚动倍率范围 ±8 且不能为 0。密度可留空继承。");
            }
            localDensity = Field("光标处密度点", localDensity, 1330, 746, 493);
            if (Button(1330, 832, 237, 43, "应用密度点"))
            {
                if (TryBpm(localDensity, out double value))
                    Run(() => { Document.PutDensity(group, Cursor, value); selection.Clear(); });
                else Report("请输入大于 1 的密度 BPM。");
            }
            if (Button(1586, 832, 237, 43, "删除当前密度点"))
                Run(() => { Document.PutDensity(group, Cursor, null); selection.Clear(); });
        }

        static bool TryBpm(string text, out double value) =>
            ChartDocument.TryNumber(text, out value) && value > 1 && value <= 10000;

        void Group(int id)
        {
            group = id;
            hold = null;
            selection.Clear();
            var data = Document.Chart.GroupOrNull(id);
            speed = ChartDocument.Number(data.Speed);
            density = double.IsFinite(data.DensityBpm) ? ChartDocument.Number(data.DensityBpm) : "";
            fake = data.NoInput;
        }

        bool Button(float x, float y, float w, float h, string label, bool active = false, bool enabled = true)
        {
            if (!ui.Button(ui.At(x, y, w, h), label, active, active, enabled, 19)) return false;
            GUI.FocusControl(null);
            return true;
        }

        void Label(string value, float x, float y, float w, float h, float size, Color? color = null) =>
            ui.Label(value, ui.At(x, y, w, h), size, color ?? ModernUi.Text, size >= 24);

        void Panel(float x, float y, float w, float h) =>
            ui.PanelRect(ui.At(x, y, w, h), ModernUi.Panel, ModernUi.Line);

        string Field(string label, string text, float x, float y, float w)
        {
            Label(label, x, y, w, 28, 17, ModernUi.TextDim);
            var rect = ui.At(x, y + 30, w, 42);
            ui.PanelRect(rect, ModernUi.Background,
                GUI.GetNameOfFocusedControl() == label ? ModernUi.Cyan : ModernUi.Line);
            GUI.SetNextControlName(label);
            return GUI.TextField(rect, text ?? "", ui.TextFieldStyle(20));
        }

        void DrawNotice()
        {
            string status = help ? "Ctrl+点击 / 框选 · Ctrl+C/X/V 剪贴 · Alt 自由落点 · 滚轮向上前进 · Ctrl+滚轮 流速 · Alt+滚轮 分音" : notice;
            if (string.IsNullOrEmpty(status) && Document?.Chart.Warnings.Count > 0)
                status = Document.Chart.Warnings[0];
            Label(status, 46, 1025, 1825, 34, 20, ModernUi.Cyan);
        }

        void Run(Action action)
        {
            try { action(); }
            catch (Exception error) { Report(error.Message); }
        }
    }
}
