using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreating.View
{
    public enum SnapMode { Grid, Note, Event, Marker, Mixed, Off }

    // One lookup per dragged edge. An arbitrarily dense chord costs the same as a single note.
    public struct Magnet
    {
        public SnapMode Source { get; private set; }
        public double Target { get; private set; }
        public double Correction { get; private set; }
        public void Consider(double edge, double beat, double radius)
        {
            Consider(edge,beat,radius,SnapMode.Marker);
        }

        void Consider(double edge, double beat, double radius, SnapMode source)
        {
            double diff = beat-edge;
            if (!double.IsFinite(diff) || Math.Abs(diff)>radius ||
                (Source != SnapMode.Grid && Math.Abs(diff)>=Math.Abs(Correction))) return;
            Correction = diff;
            Target = beat;
            Source = source;
        }

        public void Search(double edge, double[] points, double radius, SnapMode source)
        {
            int i = Array.BinarySearch(points,edge);
            if (i<0) i=~i;
            if (i<points.Length) Consider(edge,points[i],radius,source);
            if (i>0) Consider(edge,points[i-1],radius,source);
        }

        public static double Scroll(float x, float width, float scale, float dt)
        {
            float zone = 32*scale;
            float rate = Mathf.Clamp01(1-(width-x)/zone) - Mathf.Clamp01(1-x/zone);
            return rate*Math.Abs(rate)*Math.Min(dt,.05f)*width*.65;
        }
    }

    public sealed partial class ChartEditorView
    {
        static readonly string[] SnapNames = { "网格", "Note", "事件", "标记", "混合", "关闭" };
        Magnet guide;
        int eventRevision = -1;
        double[] eventEdges;
        bool dragStarted, dragFree;
        Vector2 dragPointer;
        double frameBeat;

        void CycleSnap(int step)
        {
            prefs.snap = (SnapMode)(((int)prefs.snap+step+SnapNames.Length)%SnapNames.Length);
            SaveWorkspace();
            Report(prefs.snap switch
            {
                SnapMode.Note => "吸附音符头和长条尾",
                SnapMode.Event => "吸附其他片段的起点和终点",
                SnapMode.Marker => "吸附标记和 A/B 区间边界",
                SnapMode.Mixed => "优先最近的标记、Note 或事件，范围外使用网格",
                SnapMode.Off => "自由移动 · 无吸附",
                _ => "按当前分拍网格吸附"
            });
        }

        void EnsureStrip()
        {
            if (stripChart == Document.Chart && stripIndex != null) return;
            stripChart = Document.Chart;
            IndexNotes();
            stripIndex = new NoteStripIndex(renderedNotes,Document.Timing);
        }

        void FindMagnet(double edge, ref Magnet result)
        {
            double radius = 8.0 / beatWidth;
            if (prefs.snap is SnapMode.Marker or SnapMode.Mixed)
            {
                foreach (double ms in marks) result.Consider(edge,Document.Timing.BeatAtTime(ms),radius);
                if (!double.IsNaN(loopB))
                {
                    result.Consider(edge,Document.Timing.BeatAtTime(loopA),radius);
                    result.Consider(edge,Document.Timing.BeatAtTime(loopB),radius);
                }
            }
            if (prefs.snap is SnapMode.Note or SnapMode.Mixed)
            {
                EnsureStrip();
                result.Search(edge,stripIndex.Edges,radius,SnapMode.Note);
            }
            if (prefs.snap is SnapMode.Event or SnapMode.Mixed)
            {
                if (eventEdges == null || eventRevision != Gimmicks.Revision)
                {
                    var list = new List<double>();
                    foreach (var track in Gimmicks.Tracks)
                    foreach (var clip in track.Events)
                    {
                        if (moving != null && !duplicateDrag && picked.Contains(clip)) continue;
                        list.Add(clip.Beat);
                        if (clip.Last != clip.Beat) list.Add(clip.Last);
                    }
                    eventEdges = list.ToArray();
                    Array.Sort(eventEdges);
                    eventRevision = Gimmicks.Revision;
                }
                result.Search(edge,eventEdges,radius,SnapMode.Event);
            }
        }

        double Quantize(double beat)
        {
            if (Event.current.alt) return beat;
            Magnet hit = default;
            FindMagnet(beat,ref hit);
            if (hit.Source != SnapMode.Grid) return hit.Target;
            return prefs.snap is SnapMode.Grid or SnapMode.Mixed ? GridRound(beat) : beat;
        }

        double GridRound(double beat) => Math.Round(beat*Divisions[division])/Divisions[division];

        void UpdateDrag(double mouseBeat, bool free)
        {
            guide = default;
            double raw = mouseBeat-dragAnchor;
            delta = raw;
            if (free || prefs.snap == SnapMode.Off) return;
            double start = moving.Beat+raw, end = moving.Last+raw;
            bool tailFirst = resizeClip || Math.Abs(dragAnchor-moving.Last)<Math.Abs(dragAnchor-moving.Beat);
            FindMagnet(tailFirst ? end : start,ref guide);
            if (!resizeClip && end != start) FindMagnet(tailFirst ? start : end,ref guide);
            if (resizeClip && raw+guide.Correction < -moving.Duration) guide = default;
            if (guide.Source != SnapMode.Grid) delta += guide.Correction;
            else if (prefs.snap is SnapMode.Grid or SnapMode.Mixed) delta = GridRound(raw);
        }

        void DrawGuide(float rulerHeight)
        {
            if (moving == null || guide.Source == SnapMode.Grid || Event.current.type != EventType.Repaint) return;
            float x = GridX+(float)(guide.Target-leftBeat)*beatWidth;
            if (x<GridX || x>GridX+GridW) return;
            var color = new Color(1,.8f,.27f);
            ui.PanelRect(ui.At(x,GridY-rulerHeight,2,GmkRows*RowH+rulerHeight),color);
            float box = Mathf.Clamp(x+5,GridX,GridX+GridW-146);
            ui.PanelRect(ui.At(box,GridY-34,146,24),ModernUi.Background,color);
            Label($"{SnapNames[(int)guide.Source]}  {guide.Target:0.#####} 拍",box+5,GridY-34,138,24,14,color);
        }
    }
}
