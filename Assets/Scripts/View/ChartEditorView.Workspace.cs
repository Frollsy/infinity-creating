using System;
using System.IO;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        [Serializable]
        sealed class WorkspacePrefs
        {
            public float upper = .47f, side = 390, rows = 36;
            public int scale;
            public int quality;
            public SnapMode snap;
            public int follow = 1; // off, page, continuous, always
            public bool inspector = true, preview = true, waveform = true, curve, notes = true;
        }

        static readonly float[] Scales = { 0, .8f, .9f, 1, 1.1f, 1.25f, 1.5f };
        WorkspacePrefs prefs = new WorkspacePrefs();
        GimmickLayout layout;
        GimmickFocus focus;
        string workspacePath;
        float saveLayoutAt;
        int splitter;
        bool palette, focusSearch;

        public void LoadWorkspace(string storage)
        {
            workspacePath = Path.Combine(storage, "gmk-layout.json");
            try
            {
                if (File.Exists(workspacePath))
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(workspacePath), prefs);
                if ((uint)prefs.snap >= SnapNames.Length) prefs.snap = SnapMode.Grid;
                prefs.quality = Mathf.Clamp(prefs.quality,0,2);
                prefs.follow = Mathf.Clamp(prefs.follow,0,3);
                prefs.scale = Mathf.Clamp(prefs.scale, 0, Scales.Length-1);
                if (!float.IsFinite(prefs.upper + prefs.side + prefs.rows)) prefs = new WorkspacePrefs();
            }
            catch (Exception) { prefs = new WorkspacePrefs(); }
        }

        void SaveWorkspace()
        {
            saveLayoutAt = 0;
            if (workspacePath == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(workspacePath));
                File.WriteAllText(workspacePath, JsonUtility.ToJson(prefs, true));
            }
            catch (Exception ex) { Report("布局保存失败 · " + ex.Message); }
        }

        void MeasureWorkspace()
        {
            layout = new GimmickLayout(Screen.width, Screen.height, Scales[prefs.scale], prefs.upper,
                prefs.side, prefs.preview, prefs.inspector, focus, prefs.rows, (prefs.waveform ? WaveH : 0)+(prefs.curve ? CurveH : 0)+(prefs.notes ? NoteH : 0));
        }

        void ChangeRows(float deltaHeight)
        {
            prefs.rows = Mathf.Clamp(RowH + deltaHeight,26,64);
            SaveWorkspace();
        }

        bool Tool(float x, float y, float w, string title, bool active = false, bool enabled = true)
        {
            if (!ui.Button(ui.At(x,y,w,28),title,active,active,enabled,14)) return false;
            GUI.FocusControl(null);
            return true;
        }

        void ToggleFocus(GimmickFocus mode)
        {
            focus = focus == mode ? GimmickFocus.Normal : mode;
            GUI.FocusControl(null);
            moving = null;
            scrubbing = false;
        }

        void ToggleInspector()
        {
            prefs.inspector = focus != GimmickFocus.Normal || !prefs.inspector;
            focus = GimmickFocus.Normal;
            SaveWorkspace();
        }

        void TogglePreview()
        {
            prefs.preview = !ShowPreview;
            focus = GimmickFocus.Normal;
            SaveWorkspace();
        }

        Rect Area(Rect r) => ui.At(r.x,r.y,r.width,r.height);

        void DrawWorkspace(Action back, Action save, Action audio, Action<double> seek, Action<bool,bool> test)
        {
            MeasureWorkspace();
            ui.BeginWorkspace(layout.Scale);
            float w = layout.Width, h = layout.Height;
            var e = Event.current;
            if (saveLayoutAt > 0 && (Time.unscaledTime >= saveLayoutAt || e.type == EventType.MouseDown)) SaveWorkspace();
            HandleNumericDrag();
            if (!palette && !gotoOpen && addTrack == null && contextTrack == null && !sourceMode && e.type == EventType.KeyDown && splitter == 0 && moving == null && !framing && draggedTrack == null && !scrubbing)
            {
                if (e.control && e.keyCode == KeyCode.G) { OpenGoto(); e.Use(); }
                else if (e.keyCode == KeyCode.F && !e.control && !e.alt && string.IsNullOrEmpty(GUI.GetNameOfFocusedControl()))
                { CycleFollow(); e.Use(); }
                else if (e.keyCode == KeyCode.F2) { ToggleFocus(GimmickFocus.Timeline); e.Use(); }
                else if (e.keyCode == KeyCode.F3) { ToggleInspector(); e.Use(); }
                else if (e.keyCode == KeyCode.F4) { TogglePreview(); e.Use(); }
                else if (e.control && e.keyCode == KeyCode.Space)
                {
                    if (focus != GimmickFocus.Normal) ToggleFocus(focus);
                    else ToggleFocus(Area(layout.Preview).Contains(e.mousePosition)
                        ? GimmickFocus.Preview : GimmickFocus.Timeline);
                    e.Use();
                }
                else if (e.keyCode == KeyCode.Tab && string.IsNullOrEmpty(GUI.GetNameOfFocusedControl()))
                {
                    OpenPalette();
                    e.Use();
                }
            }

            // Keep the same control IDs while the modal search owns input.
            bool modal = palette || gotoOpen || addTrack != null || contextTrack != null;
            bool enabled = GUI.enabled;
            if (modal) GUI.enabled = false;
            ui.PanelRect(ui.At(0,0,w,h),ModernUi.Background);
            ui.PanelRect(ui.At(0,0,w,42),ModernUi.Panel);
            ui.PanelRect(ui.At(0,h-30,w,30),ModernUi.Panel);
            if (Tool(6,7,46,"返回")) { if (CommitInspector()) back(); return; }
            if (Tool(55,7,46,"音符") && CommitInspector()) { gmkMode = false; return; }
            if (Tool(104,7,56,sourceMode ? "时间轴" : "源码",sourceMode) && CommitInspector())
            {
                if (selectedClip != null) sourcePage = (selectedClip.Line - 1) / PageLines;
                sourceMode = !sourceMode;
                mergeTyping = false;
                sourceScroll = Vector2.zero;
                SelectClip(null);
                return;
            }
            if (Tool(166,7,45,"撤销",false,Gimmicks.CanUndo)) GmkHistory(false);
            if (Tool(214,7,45,"重做",false,Gimmicks.CanRedo)) GmkHistory(true);
            if (!sourceMode)
            {
                if (Tool(265,7,60,"轨道 F2",focus == GimmickFocus.Timeline)) ToggleFocus(GimmickFocus.Timeline);
                if (Tool(328,7,60,"属性 F3",layout.Inspector.width>0)) ToggleInspector();
                if (Tool(391,7,60,"预览 F4",ShowPreview)) TogglePreview();
                if (Tool(454,7,58,focus == GimmickFocus.Preview ? "还原" : "放大",
                    focus == GimmickFocus.Preview)) ToggleFocus(GimmickFocus.Preview);
                if (Tool(515,7,51,"曲线",prefs.curve)) { prefs.curve=!prefs.curve; SaveWorkspace(); }
                if (Tool(569,7,51,"波形",prefs.waveform)) { prefs.waveform=!prefs.waveform; SaveWorkspace(); }
                if (Tool(623,7,54,"Note",prefs.notes)) { prefs.notes=!prefs.notes; SaveWorkspace(); }
            }
            string scale = prefs.scale == 0 ? "自动" : $"{Scales[prefs.scale]:0%}";
            if (Tool(w-510,7,28,"−")) { prefs.scale = Math.Max(0,prefs.scale-1); SaveWorkspace(); }
            if (Tool(w-480,7,80,"UI "+scale)) { prefs.scale = 0; SaveWorkspace(); }
            if (Tool(w-398,7,28,"+")) { prefs.scale = Math.Min(Scales.Length-1,prefs.scale+1); SaveWorkspace(); }
            if (Tool(w-356,7,78,"整曲试玩") && CommitInspector()) { test(false,false); return; }
            if (Tool(w-273,7,88,"光标试玩") && CommitInspector()) { test(true,false); return; }
            if (Tool(w-180,7,84,"自动预览") && CommitInspector()) { test(true,true); return; }
            if (Tool(w-90,7,82,"保存",EditorDirty) && CommitInspector()) save();
            if (w > 1400) Label("ICE · " + Song.Title,686,7,w-1210,28,15);
            if (sourceMode)
            {
                if (Tool(327,7,94,Playing ? "暂停" : "试听",Playing)) audio();
                DrawGmkSource();
            }
            else
            {
                DrawSplitters();
                if (layout.Preview.height > 0) DrawPreview();
                if (layout.Inspector.width > 0)
                {
                    bool editable = GUI.enabled;
                    if (selectedClip != null && Locked(selectedClip)) GUI.enabled = false;
                    DrawGmkInspector(layout.Inspector,seek);
                    GUI.enabled = editable;
                }
                DrawTransport(audio,seek);
                if (layout.Rows > 0) DrawGmkGrid(seek);
            }


            string origin = Gimmicks.Shared ? "共享 → " : Gimmicks.Source == null ? "新建 " : "";
            Label(origin+Path.GetFileName(Gimmicks.Target)+(EditorDirty ? " *" : ""),10,h-30,210,30,14,
                EditorDirty ? ModernUi.Magenta : ModernUi.Text);
            if (sourceMode) Label($"{Cursor:F1} ms    拍 {CursorBeat:F3}",224,h-30,254,30,14,ModernUi.Cyan);
            else
            {
                if (Tool(222,h-29,206,$"{Cursor/1000:0.000}s  ·  拍 {CursorBeat:0.###}")) OpenGoto();
                if (Tool(432,h-29,88,"跳转 Ctrl+G")) OpenGoto();
                string state = prefs.follow switch { 0 => "关闭", 1 => "翻页", 2 => "跟随", _ => "锁定" };
                if (manualPan && prefs.follow is 1 or 2) state = "已暂停";
                if (Tool(524,h-29,98,state+"  F",prefs.follow >= 2)) CycleFollow();
                if (Tool(626,h-29,112,"磁吸 "+SnapNames[(int)prefs.snap]+"  M",prefs.snap is not (SnapMode.Grid or SnapMode.Off)))
                    CycleSnap(Event.current.shift ? -1 : 1);
            }
            string stats = $"{Gimmicks.Tracks.Count} 轨  ·  {Gimmicks.Lines.Count} 行  ·  {Gimmicks.Unparsed} 仅源码";
            bool compact = w <= 1500 && !sourceMode;
            string status = (picked.Count>1 ? $"已选 {picked.Count}   " : "") + (notice ?? (pendingFields ? "属性待应用 · Enter 确认 / Esc 放弃" :
                compact ? stats : "M 静音 · S 独奏 · L 锁定 · [ ] 跳转 · Alt 拖动复制"));
            Label(status,sourceMode ? 630 : 744,h-30,w-(sourceMode ? 862 : 976),30,14,ModernUi.TextDim);
            if (!compact) Label(stats,w-225,h-30,221,30,14,
                Gimmicks.Unparsed > 0 ? ModernUi.Magenta : ModernUi.TextDim);
            GUI.enabled = enabled;
            if (palette) DrawPalette();
            else if (gotoOpen) DrawGoto(seek);
            else if (addTrack != null) TrackAddMenu();
            else if (contextTrack != null) DrawTrackMenu(seek);
            else GmkKeys(save,audio,seek);
        }

        void DrawSplitters()
        {
            if (focus != GimmickFocus.Normal) return;
            var e = Event.current;
            var side = layout.Inspector;
            var bar = ui.At(0,layout.ToolY-8,layout.Width,8);
            var divider = ui.At(side.x-8,side.y,8,side.height);
            bool horizontal = layout.Preview.height > 0;
            int hover = horizontal && bar.Contains(e.mousePosition) ? 1 :
                side.width > 0 && divider.Contains(e.mousePosition) ? 2 : 0;
            Color Tint(int id) => hover == id || splitter == id ? ModernUi.Cyan : ModernUi.Line;
            if (horizontal) ui.PanelRect(ui.At(0,layout.ToolY-6,layout.Width,4),Tint(1));
            if (side.width > 0) ui.PanelRect(ui.At(side.x-6,side.y,4,side.height),Tint(2));
            int control = GUIUtility.GetControlID(FocusType.Passive);
            if (GUI.enabled && hover > 0 && e.type == EventType.MouseDown && e.button == 0)
            {
                if (e.clickCount == 2)
                {
                    prefs.upper = .47f;
                    prefs.side = 390;
                    SaveWorkspace();
                }
                else { splitter = hover; GUIUtility.hotControl = control; }
                e.Use();
            }
            if (splitter == 0) return;
            if (e.type == EventType.MouseDrag)
            {
                if (splitter == 1)
                    prefs.upper = Mathf.Clamp01((e.mousePosition.y/ui.Scale-46)/(layout.Height-112));
                else prefs.side = Mathf.Clamp(layout.Width-(e.mousePosition.x-ModernUi.PageOffsetX)/ui.Scale-4,
                    350,layout.Width*.42f);
                e.Use();
            }
            if (e.rawType == EventType.MouseUp)
            {
                splitter = GUIUtility.hotControl = 0;
                SaveWorkspace();
                e.Use();
            }
        }
    }
}
