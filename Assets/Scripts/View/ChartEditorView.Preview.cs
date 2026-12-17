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
            var clip = pendingFields ? selectedClip : delta != 0 ? moving : null;
            if (clip == null) { liveClip = null; return Gimmicks.Text; }
            if (refreshLive || liveClip != clip || liveDelta != delta)
            {
                if (picked.Count == 1)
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

        void DrawPreview()
        {
            var panel = layout.Preview;
            ui.PanelRect(Area(panel),ModernUi.Background);
            float w = Mathf.Min(panel.width, panel.height * 16/9);
            float h = w * 9/16;
            var area = ui.At((panel.width-w)/2, panel.center.y-h/2, w, h);
            if (Event.current.type == EventType.Repaint && PreviewTexture != null &&
                (PreviewComposite?.Active == true || PreviewTexture.IsCreated()))
            {
                if (PreviewComposite?.Active == true) PreviewComposite.DrawPreview(area);
                else GUI.DrawTexture(area, PreviewTexture, ScaleMode.StretchToFill, false);
                PreviewOverlay?.Invoke(area);
                InvertPreview?.Invoke(area);
            }
            Label(pendingFields && liveText == null ? "输入未完成 · 显示已应用版本" : PreviewStatus ?? "加载中",
                10, panel.y+4, 230, 24, 13, ModernUi.Cyan);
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
            }
            if (Tool(320,y,48,"设 B",false,ShowPreview && ValidLoop(loopA,Cursor,AudioLength)))
                loopB = Cursor;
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
            Label($"吸附 1/{Divisions[division]}",926,y,78,28,14);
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
                referenceBeats = referenceChart.Events.Where(n => n.Type != 3)
                    .Select(n => Document.Timing.BeatAtTime(n.Ms)).Distinct().OrderBy(b => b).ToArray();
            }
            float X(double beat) => GridX + (float)(beat - leftBeat) * beatWidth;
            int first = Array.BinarySearch(referenceBeats, leftBeat);
            for (int i = first < 0 ? ~first : first; i < referenceBeats.Length && referenceBeats[i] < leftBeat+span; i++)
                ui.PanelRect(ui.At(X(referenceBeats[i]), GridY-9, 2, 8), ModernUi.Cyan);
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
