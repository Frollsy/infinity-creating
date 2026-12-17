using System;
using System.Linq;
using UnityEngine;
using InfinityCreating.Play;

namespace InfinityCreating.View
{
    // Sorted by the left edge, with a prefix maximum for holds crossing the viewport.
    public sealed class NoteStripIndex
    {
        public readonly struct Span
        {
            public readonly VscEvent Note;
            public readonly int Row, Rows;
            public readonly double Head, Tail;
            public double Left => Math.Min(Head,Tail);
            public double Right => Math.Max(Head,Tail);
            public Span(VscEvent note,VsmTimeline timing)
            {
                Note = note;
                Row = ChartDocument.Column(note);
                Rows = ChartDocument.Width(note.Type);
                Head = timing.BeatAtTime(note.Ms);
                Tail = note.Type == 2 ? timing.BeatAtTime(note.End) : Head;
            }
        }

        public readonly Span[] Items;
        readonly double[] maxEnd;
        public NoteStripIndex(VscChart chart,VsmTimeline timing)
        {
            Items = chart.Events.Where(n=>ChartDocument.IsNote(n.Type)).Select(n=>new Span(n,timing))
                .Where(n=>n.Row>=0 && n.Row+n.Rows<=4).OrderBy(n=>n.Left).ToArray();
            maxEnd = new double[Items.Length];
            for (int i=0;i<Items.Length;i++)
                maxEnd[i] = i==0 ? Items[i].Right : Math.Max(maxEnd[i-1],Items[i].Right);
        }

        public int First(double beat)
        {
            int lo=0,hi=Items.Length;
            while (lo<hi)
            {
                int mid=(lo+hi)/2;
                if (maxEnd[mid]<beat) lo=mid+1;
                else hi=mid;
            }
            return lo;
        }
    }

    public sealed partial class ChartEditorView
    {
        const float NoteH = 60;
        NoteStripIndex stripIndex;
        VscChart stripChart;
        static readonly Color[] NoteFill =
        {
            new Color32(197,220,252,255), new Color32(249,197,224,255),
            new Color32(23,45,176,255), new Color32(126,32,159,255),
            new Color32(155,19,44,255), new Color32(16,13,20,255)
        };
        static readonly Color[] NoteEdge =
        {
            new Color32(224,239,255,255), new Color32(255,226,240,255),
            new Color32(54,101,255,255), new Color32(220,65,255,255),
            new Color32(255,55,86,255), new Color32(255,82,70,255)
        };

        double? NoteStrip(double span)
        {
            var e = Event.current;
            if (!prefs.notes || (e.type != EventType.Repaint && e.type != EventType.MouseDown)) return null;
            bool draw = e.type == EventType.Repaint;
            float top = GridY-36-NoteH, lane = NoteH/4;
            var area = ui.At(GridX,top,GridW,NoteH);
            if (!draw && !area.Contains(e.mousePosition)) return null;
            if (stripChart != Document.Chart)
            {
                stripChart = Document.Chart;
                stripIndex = new NoteStripIndex(stripChart,Document.Timing);
            }
            float X(double beat) => GridX+(float)(beat-leftBeat)*beatWidth;
            if (draw)
            {
                ui.PanelRect(ui.At(0,top,layout.TrackWidth,NoteH),ModernUi.Panel);
                Label("Note",10,top,90,NoteH,15,ModernUi.Cyan);
                for (int i=0;i<4;i++)
                {
                    Label((i+1).ToString(),GridX-21,top+i*lane,20,lane,12,NoteFill[i/2]);
                    ui.PanelRect(ui.At(GridX,top+i*lane,GridW,lane),
                        i<2 ? new Color(.09f,.13f,.19f) : new Color(.14f,.105f,.16f));
                    ui.Divider(GridX,top+i*lane,GridW);
                }
                for (int tick=0;tick<=span;tick++)
                {
                    double beat = Math.Ceiling(leftBeat)+tick;
                    if (beat>=leftBeat+span) break;
                    ui.PanelRect(ui.At(X(beat),top,1,NoteH),beat%4==0 ? ModernUi.TextDim : ModernUi.Line);
                }
            }

            double? hit = null;
            double margin = 5/beatWidth;
            int first = stripIndex.First(leftBeat-margin);
            // Hold bodies first, then bumpers, then chips so simultaneous notes remain readable.
            for (int pass=draw ? 0 : 1;pass<3;pass++)
            for (int i=first;i<stripIndex.Items.Length;i++)
            {
                var n = stripIndex.Items[i];
                if (n.Left>leftBeat+span+margin) break;
                if (n.Right<leftBeat-margin) continue;
                float y = top+n.Row*lane;
                int type = n.Note.Type;
                if (pass==0)
                {
                    if (type!=2) continue;
                    float begin = Math.Max(GridX,X(n.Left)), end = Math.Min(GridX+GridW,X(n.Right));
                    Color tint = NoteFill[n.Row/2];
                    tint.a = .47f;
                    if (end>begin) ui.PanelRect(ui.At(begin,y+lane/2-2,end-begin,4),tint);
                    continue;
                }
                if ((n.Rows>1)!=(pass==1)) continue;
                float left = Math.Max(GridX,X(n.Head)-4), right = Math.Min(GridX+GridW,X(n.Head)+4);
                if (right<=left) continue;
                var rect = ui.At(left,y+2,right-left,n.Rows*lane-4);
                bool hover = rect.Contains(e.mousePosition);
                if (hover) hit = n.Note.Ms;
                if (!draw) continue;
                int color = type==6 || type==7 || WideBumper.IsMineType(type) ? 5 :
                    n.Rows==1 ? n.Row/2 : n.Rows==4 ? 3 : n.Rows==3 ? (n.Row==0 ? 2 : 4) : n.Row+2;
                ui.PanelRect(rect,NoteFill[color],hover ? Color.white : NoteEdge[color]);
            }
            return hit;
        }
    }
}
