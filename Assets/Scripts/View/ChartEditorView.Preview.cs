using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Clip = InfinityCreating.GimmickDocument.Clip;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        bool scrubbing, refreshLive, looping;
        string liveText;
        Clip liveClip;
        double liveDelta, loopA, loopB;
        float previewSpeed = 1;
        readonly List<double> marks = new List<double>();
        VscChart referenceChart;
        double[] referenceBeats;
        static readonly float[] Speeds = { .25f, .5f, .75f, 1f, 1.25f };
        public RenderTexture PreviewTexture;
        public ProxyCompositeView PreviewComposite;
        public Action<Rect> PreviewOverlay;
        public Action<Rect> InvertPreview;
        public string PreviewStatus;
        public bool ShowPreview => (focus == GimmickFocus.Preview || (prefs.preview && focus == GimmickFocus.Normal)) && gmkMode && !sourceMode && Gimmicks != null;
        public float EditorSpeed => ShowPreview ? previewSpeed : 1;
        public bool LoopActive => ShowPreview && looping && ValidLoop(loopA, loopB, AudioLength);
        public static bool ValidLoop(double a, double b, double length) =>
            a >= 0 && b <= length && b - a >= 200;
        public double LoopStart => loopA;
        public double LoopEnd => loopB;
        public void StopPreview() { prefs.preview = false; focus = GimmickFocus.Normal; }

        void ResetPreview()
        {
            ResetCanvas();
            scrubbing = looping = false;
            liveClip = null;
            liveText = null;
            previewSpeed = 1;
            loopA = 0;
            loopB = double.NaN;
            marks.Clear();
            referenceChart = null;
            referenceBeats = null;
        }

        string[] DragFields(Clip clip)
        {
            if (!resizeClip) return clip.At(clip.Beat + delta);
            var fields = (string[])clip.Fields.Clone();
            fields[1] = ChartDocument.Number(Math.Max(0, clip.Duration + delta));
            return fields;
        }

        public string LiveSource()
        {
            if (canvasSource != null) return canvasSource;
            var clip = pendingFields ? selectedClip : delta != 0 ? moving : null;
            if (clip == null) { liveClip = null; return Gimmicks.Text; }
            if (refreshLive || liveClip != clip || liveDelta != delta)
            {
                if (duplicateDrag && moving != null)
                {
                    try { liveText = Gimmicks.AppendedText(picked.OrderBy(c=>c.Start).Select(DragFields),out _); }
                    catch (FormatException) { liveText = null; }
                }
                else if (picked.Count == 1)
                    liveText = Gimmicks.PreviewText(clip, pendingFields ? values : DragFields(clip));
                else
                {
                    try { liveText = Gimmicks.EditedText(picked,c=>pendingFields ? BatchFields(c,values) : DragFields(c)); }
                    catch (FormatException) { liveText = null; }
                }
                liveDelta = delta;
                liveClip = clip;
                refreshLive = false;
            }
            return liveText ?? Gimmicks.Text;
        }

        public int PreviewWidth => prefs.quality switch { 1 => 1280, 2 => 640, _ => 768 };

        void DrawPreview()
        {
            var panel = layout.Preview;
            if (PreviewComposite!=null && PreviewComposite.CanvasHidden==null) PreviewComposite.CanvasHidden=HideCanvasProxy;
            ui.PanelRect(Area(panel),ModernUi.Background);
            float w = Mathf.Min(panel.width, panel.height * 16/9);
            float h = w * 9/16;
            var area = ui.At((panel.width-w)/2, panel.center.y-h/2, w, h);
            if (!LocalCanvas && Event.current.type == EventType.Repaint && PreviewTexture != null &&
                (PreviewComposite?.Active == true || PreviewTexture.IsCreated()))
            {
                if (PreviewComposite?.Active == true) PreviewComposite.DrawPreview(area);
                else GUI.DrawTexture(area, PreviewTexture, ScaleMode.StretchToFill, false);
                PreviewOverlay?.Invoke(area);
                InvertPreview?.Invoke(area);
            }
            DrawCanvas(area,panel);
            Label(LocalCanvas ? $"本地 320 × 180   ·   {canvasZoom:0%}" : pendingFields && liveText == null ? "输入未完成 · 显示已应用版本" : PreviewStatus ?? "加载中",
                10, panel.y+4, Mathf.Min(230,panel.width-490), 24, 13, ModernUi.Cyan);
            string quality = prefs.quality switch { 1 => "高清", 2 => "性能", _ => "均衡" };
            if (Tool(panel.xMax-92,panel.y+4,86,"画质 "+quality))
            {
                prefs.quality = (prefs.quality+1)%3;
                SaveWorkspace();
                Report($"预览 {PreviewWidth} × {PreviewWidth*9/16} · Proxy 合成保持高清");
            }
        }

        bool gotoOpen, focusGoto;
        string gotoInput, gotoError;

        void CycleFollow()
        {
            if (!manualPan || prefs.follow is 0 or 3) prefs.follow = (prefs.follow + 1) % 4;
            manualPan = false;
            if (prefs.follow != 0) CenterGimmicks();
            SaveWorkspace();
            Report(prefs.follow switch
            {
                0 => "跟随已关闭",
                1 => "翻页 · 播放头离开视野后自动翻页",
                2 => "持续跟随 · 平移暂停，按 F 恢复",
                _ => "锁定跟随 · 手动浏览后自动返回播放头"
            });
        }

        void OpenGoto()
        {
            gotoOpen = focusGoto = true;
            gotoInput = "";
            gotoError = null;
            GUI.FocusControl(null);
        }

        public static bool TryGoto(string input, VsmTimeline timing, double cursor, out double ms)
        {
            ms = 0;
            string text = input?.Trim();
            if (string.IsNullOrEmpty(text)) return false;
            if (text.StartsWith("@"))
            {
                if (!int.TryParse(text.Substring(1),out int bar) || bar < 1) return false;
                ms = timing.TimeAtBeat((bar-1)*4.0);
            }
            else if (text.Contains(":"))
            {
                var parts = text.Split(':');
                if (parts.Length != 2 || !int.TryParse(parts[0],out int min) || min < 0 ||
                    !ChartDocument.TryNumber(parts[1],out double sec) || sec < 0 || sec >= 60) return false;
                ms = (min*60.0+sec)*1000;
            }
            else if (text.EndsWith("s",StringComparison.OrdinalIgnoreCase))
            {
                if (!ChartDocument.TryNumber(text.Substring(0,text.Length-1),out double sec)) return false;
                ms = sec*1000;
            }
            else
            {
                if (!ChartDocument.TryNumber(text,out double beat)) return false;
                if (text[0] == '+' || text[0] == '-') beat += timing.BeatAtTime(cursor);
                ms = timing.TimeAtBeat(beat);
            }
            return double.IsFinite(ms);
        }

        void DrawGoto(Action<double> seek)
        {
            var e = Event.current;
            float x = (layout.Width-466)/2, y = (layout.Height-202)/2;
            ui.PanelRect(ui.At(0,0,layout.Width,layout.Height),new Color(0,0,0,.64f));
            ui.PanelRect(ui.At(x,y,466,202),ModernUi.PanelRaised,ModernUi.Line);
            bool key = e.type == EventType.KeyDown;
            bool submit = key && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
            bool cancel = (key && e.keyCode == KeyCode.Escape) ||
                (e.type == EventType.MouseDown && !ui.At(x,y,466,202).Contains(e.mousePosition));
            if (submit || cancel) e.Use();
            Label("跳转   /   Ctrl+G",x+16,y+8,430,30,18,ModernUi.Cyan);
            var rect = ui.At(x+16,y+46,434,36);
            ui.PanelRect(rect,ModernUi.Background,ModernUi.Cyan);
            GUI.SetNextControlName("GMK.Goto");
            string next = GUI.TextField(rect,gotoInput,CompactField());
            if (next != gotoInput) { gotoInput = next; gotoError = null; }
            if (focusGoto) { GUI.FocusControl("GMK.Goto"); focusGoto = false; }
            Label("拍 465.625    秒 156s    时间 2:36.5    相对拍 +16 / -4",x+16,y+86,440,28,14);
            Label(gotoError ?? "小节 @128    ·    第 1 小节从第 0 拍开始，每小节 4 拍",x+16,y+112,440,28,14,
                gotoError == null ? ModernUi.TextDim : ModernUi.Danger);
            cancel |= Tool(x+232,y+156,98,"取消");
            submit |= Tool(x+338,y+156,112,"跳转  Enter",true);
            if (submit && !cancel)
            {
                if (!TryGoto(gotoInput,Document.Timing,Cursor,out double ms) || ms < -3000 || ms > MaxTime)
                {
                    gotoError = "格式错误或超出时间轴范围";
                    focusGoto = true;
                    return;
                }
                Seek(seek,ms);
                CenterGimmicks();
            }
            if (cancel || submit) { gotoOpen = false; GUI.FocusControl(null); }
        }

        void DrawTransport(Action audio, Action<double> seek)
        {
            float y = layout.ToolY+6, w = layout.Width;
            ui.PanelRect(ui.At(0,y-6,w,40),ModernUi.PanelRaised);
            if (Tool(8,y,98,"+ 添加  Tab")) OpenPalette();
            if (Tool(112,y,78,Playing ? "暂停" : "试听",Playing)) audio();
            if (Tool(196,y,60,$"{EditorSpeed:0.##}×",EditorSpeed != 1,ShowPreview))
                previewSpeed = Speeds[(Array.IndexOf(Speeds,previewSpeed)+1)%Speeds.Length];

            void Jump(double ms) { Seek(seek, ms); CenterGimmicks(); }
            if (Tool(268,y,48,"设 A",false,ShowPreview && Cursor >= 0 && Cursor < AudioLength))
            {
                loopA = Cursor;
                if (!ValidLoop(loopA,loopB,AudioLength)) looping = false;
                SaveCues();
            }
            if (Tool(320,y,48,"设 B",false,ShowPreview && ValidLoop(loopA,Cursor,AudioLength)))
            {
                loopB = Cursor;
                SaveCues();
            }
            if (Tool(372,y,58,"循环",LoopActive,ShowPreview && ValidLoop(loopA,loopB,AudioLength)))
            {
                looping = !looping;
                if (looping) Jump(loopA);
            }
            if (Tool(434,y,78,$"A {loopA/1000:F2}")) Jump(loopA);
            if (Tool(516,y,78,double.IsNaN(loopB) ? "B —" : $"B {loopB/1000:F2}",false,!double.IsNaN(loopB))) Jump(loopB);
            int index = marks.FindIndex(t => Math.Abs(t - Cursor) < 1);
            if (Tool(606,y,78,index < 0 ? "+ 标记" : "删标记",index>=0))
            {
                if (index >= 0) marks.RemoveAt(index);
                else { marks.Add(Cursor); marks.Sort(); }
                SaveCues();
            }
            if (Tool(688,y,28,"‹",false,marks.Count>0))
            {
                int i = marks.FindLastIndex(t => t < Cursor-1);
                Jump(marks[i < 0 ? marks.Count-1 : i]);
            }
            if (Tool(720,y,28,"›",false,marks.Count>0))
                Jump(marks[Math.Max(0,marks.FindIndex(t => t > Cursor+1))]);

            if (Tool(760,y,56,"定位")) CenterGimmicks();
            if (Tool(820,y,28,"‹")) PanGimmicks(-GridW/beatWidth/2);
            if (Tool(852,y,28,"›")) PanGimmicks(GridW/beatWidth/2);
            if (Tool(892,y,28,"−")) StepDivision(-1);
            Label($"网格 1/{Divisions[division]}",926,y,78,28,14);
            if (Tool(1004,y,28,"+")) StepDivision(1);
            Label("缩放",1042,y,40,28,14);
            beatWidth = GUI.HorizontalSlider(ui.At(1084,y+7,Math.Min(238,w-1098),20),beatWidth,12,260);
            if (w > 1500)
            {
                Label("全曲",1342,y,45,28,14);
                float t = GUI.HorizontalSlider(ui.At(1390,y+7,w-1406,20),(float)Cursor,-3000,(float)MaxTime);
                if (t != (float)Cursor) Jump(t);
            }
            else
            {
                float t = GUI.HorizontalSlider(ui.At(w-216,layout.Height-22,200,18),(float)Cursor,-3000,(float)MaxTime);
                if (t != (float)Cursor) Jump(t);
            }
        }

        void DrawReferences(double span)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (referenceChart != Document.Chart)
            {
                referenceChart = Document.Chart;
                IndexNotes();
                referenceBeats = renderedNotes.Select(n => n.Ms).Distinct()
                    .Select(ms => Document.Timing.BeatAtTime(ms)).Distinct().OrderBy(b => b).ToArray();
            }
            float X(double beat) => GridX + (float)(beat - leftBeat) * beatWidth;
            var strip = ui.At(GridX,GridY-9,GridW,8);
            bool upload = referenceBitmap.Begin(referenceBeats,strip,leftBeat,span);
            if (upload)
            {
                int first = Array.BinarySearch(referenceBeats, referenceBitmap.Start);
                for (int i = first < 0 ? ~first : first; i < referenceBeats.Length && referenceBeats[i] < referenceBitmap.End; i++)
                {
                    int x = referenceBitmap.X(referenceBeats[i]);
                    referenceBitmap.Box(x,x+Math.Max(1,ui.Px(2)),0,1,ModernUi.Cyan);
                }
            }
            referenceBitmap.Draw(strip,leftBeat,upload);
            void Line(double ms, Color color)
            {
                double b = Document.Timing.BeatAtTime(ms);
                if (b >= leftBeat && b < leftBeat+span)
                    ui.PanelRect(ui.At(X(b), GridY-36, 3, 36), color);
            }
            foreach (double t in marks) Line(t, new Color(1, .76f, .25f));
            if (!double.IsNaN(loopB)) { Line(loopA, ModernUi.Cyan); Line(loopB, ModernUi.Cyan); }
        }
    }
}
