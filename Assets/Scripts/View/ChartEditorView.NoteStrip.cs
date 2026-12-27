using System;
using System.Linq;
using System.Collections.Generic;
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
        double[] edges;
        public double[] Edges
        {
            get
            {
                if (edges != null) return edges;
                var points = new List<double>(Items.Length);
                foreach (var n in Items)
                {
                    points.Add(n.Head);
                    if (n.Head != n.Tail) points.Add(n.Tail);
                }
                edges = points.ToArray();
                Array.Sort(edges);
                return edges;
            }
        }
        public NoteStripIndex(VscChart chart,VsmTimeline timing)
            : this(ChartEditorView.VisualNotes(chart).Reverse(), timing) { }

        internal NoteStripIndex(IEnumerable<VscEvent> notes, VsmTimeline timing)
        {
            Items = notes.Select(n=>new Span(n,timing))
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
        readonly StripBitmap noteBitmap = new StripBitmap();
        readonly StripBitmap referenceBitmap = new StripBitmap();

        // Cache a wider time range so small pans only shift the UVs. The cursor,
        // hover outline and beat grid are independent of the cached note pixels.
        sealed class StripBitmap
        {
            Texture2D texture;
            Color32[] pixels;
            object source;
            int width, height;
            double origin, scale;
            public double Start => origin;
            public double End => origin + width / scale;
            public int X(double beat) => Mathf.RoundToInt((float)((beat-origin)*scale));

            public void Clear()
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                texture = null;
                source = null;
                pixels = null;
            }

            public bool Begin(object data, Rect area, double left, double span)
            {
                int w = Mathf.Clamp(Mathf.CeilToInt(area.width)*2, 4, Math.Min(8192,SystemInfo.maxTextureSize));
                int h = Mathf.Clamp(Mathf.RoundToInt(area.height),1,512);
                double density = w/(2*span);
                if (texture != null && width == w && height == h && ReferenceEquals(source,data)
                    && scale == density && left >= Start && left+span <= End) return false;
                if (texture == null || width != w || height != h)
                {
                    Clear();
                    width = w;
                    height = h;
                    texture = new Texture2D(w,h,TextureFormat.RGBA32,false)
                    {
                        filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    pixels = new Color32[w*h];
                }
                else Array.Clear(pixels,0,pixels.Length);
                origin = left - span*.5;
                scale = density;
                source = data;
                return true;
            }

            public void Box(int x, int end, float top, float bottom, Color32 fill, Color32? edge = null)
            {
                x = Math.Max(0,x);
                end = Math.Min(width,end);
                if (x >= end) return;
                int y0 = Mathf.Clamp(Mathf.RoundToInt(top*height),0,height-1);
                int y1 = Mathf.Clamp(Mathf.RoundToInt(bottom*height),y0+1,height);
                for (int y=y0; y<y1; y++)
                {
                    int row = (height-1-y)*width;
                    bool border = edge.HasValue && (y==y0 || y==y1-1);
                    for (int i=x; i<end; i++)
                        pixels[row+i] = border || edge.HasValue && (i==x || i==end-1) ? edge.Value : fill;
                }
            }

            public void Draw(Rect area, double left, bool upload)
            {
                if (upload)
                {
                    texture.SetPixels32(pixels);
                    texture.Apply(false);
                }
                GUI.DrawTextureWithTexCoords(area,texture,new Rect((float)((left-origin)*scale/width),0,.5f,1));
            }
        }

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
            EnsureStrip();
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

            var plot = ui.At(GridX, top, GridW, NoteH);
            double margin = 5 / beatWidth;
            if (draw)
            {
                bool update = noteBitmap.Begin(stripIndex,plot,leftBeat,span);
                if (update)
                {
                    int start = stripIndex.First(noteBitmap.Start-margin);
                    int half = Math.Max(1, noteBitmap.X(noteBitmap.Start+4/beatWidth));
                    for (int pass=0;pass<3;pass++)
                    for (int i=start;i<stripIndex.Items.Length;i++)
                    {
                        ref readonly var n = ref stripIndex.Items[i];
                        if (n.Left>noteBitmap.End+margin) break;
                        if (n.Right<noteBitmap.Start-margin) continue;
                        float y = n.Row*lane;
                        int type = n.Note.Type;
                        if (pass==0)
                        {
                            if (type!=2) continue;
                            Color tint = NoteFill[n.Row/2];
                            tint.a = .47f;
                            noteBitmap.Box(noteBitmap.X(n.Left),noteBitmap.X(n.Right),
                                (y+lane/2-2)/NoteH,(y+lane/2+2)/NoteH,tint);
                            continue;
                        }
                        if ((n.Rows>1)!=(pass==1)) continue;
                        int color = type==6 || type==7 || WideBumper.IsMineType(type) ? 5 :
                            n.Rows==1 ? n.Row/2 : n.Rows==4 ? 3 : n.Rows==3 ? (n.Row==0 ? 2 : 4) : n.Row+2;
                        int x = noteBitmap.X(n.Head);
                        noteBitmap.Box(x-half,x+half,(y+2)/NoteH,(y+n.Rows*lane-2)/NoteH,NoteFill[color],NoteEdge[color]);
                    }
                }
                noteBitmap.Draw(plot,leftBeat,update);
            }

            if (!plot.Contains(e.mousePosition)) return null;
            double pointer = leftBeat + (e.mousePosition.x-plot.x)/plot.width*span;
            int first = stripIndex.First(pointer-margin);
            double? hit = null;
            Rect outline = default;
            // Hit-test source times, even when several heads occupy one screen pixel.
            for (int pass=1;pass<3;pass++)
            for (int i=first;i<stripIndex.Items.Length;i++)
            {
                ref readonly var n = ref stripIndex.Items[i];
                if (n.Left>pointer+margin) break;
                if ((n.Rows>1)!=(pass==1)) continue;
                float x = X(n.Head);
                float left = Math.Max(GridX,x-4), right = Math.Min(GridX+GridW,x+4);
                if (right<=left) continue;
                var rect = ui.At(left,top+n.Row*lane+2,right-left,n.Rows*lane-4);
                if (!rect.Contains(e.mousePosition)) continue;
                hit = n.Note.Ms;
                outline = rect;
            }
            if (draw && hit.HasValue) ui.DrawBorder(outline,Color.white,1);
            return hit;
        }
    }
}
