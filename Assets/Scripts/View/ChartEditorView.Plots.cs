using System;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        const float WaveH = 42, CurveH = 82;
        public Audio.EditorWaveform Waveform;
        public double PlotSpeed;
        public bool NeedsWaveform => gmkMode && !sourceMode && prefs.waveform && focus != GimmickFocus.Preview
            && Waveform?.Ready != true && Waveform?.Failed != true;

        VsmTimeline sampled;
        VscChart sampledChart;
        string sampledSource;
        double sampledSpeed;
        public int MixRevision => display.MixRevision;
        public VsmTimeline PreviewTimeline(string source) => !display.Filtering ? LiveTimeline(source)
            : VsmTimeline.FromSource(Gimmicks.Target,source.TrimStart('\uFEFF'),Document.Chart,
                Document.InitialBpm,PlotSpeed,display.Audible);

        public VsmTimeline LiveTimeline(string source)
        {
            if (sampledChart != Document.Chart || !ReferenceEquals(sampledSource,source) || sampledSpeed != PlotSpeed)
            {
                sampled = VsmTimeline.FromSource(Gimmicks.Target,source.TrimStart('\uFEFF'),
                    Document.Chart,Document.InitialBpm,PlotSpeed);
                sampledChart = Document.Chart;
                sampledSpeed = PlotSpeed;
                sampledSource = source;
            }
            return sampled;
        }

        // Redraw only when the time range, source, or target changes. The cursor is a separate overlay.
        sealed class Plot
        {
            Texture2D texture;
            Color32[] pixels;
            double[] samples;
            (object source, string name, int proxy, double left, double span, int width, int height) key;
            public double Low, High;

            public void Clear()
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                texture = null;
                samples = null;
                pixels = null;
                key = default;
            }

            public void Draw(Rect rect, VsmTimeline timing, double left, double span,
                Audio.EditorWaveform wave, VsmTimeline timeline, string name, int proxy)
            {
                int w = Mathf.Clamp(Mathf.RoundToInt(rect.width),2,4096);
                int h = Mathf.Clamp(Mathf.RoundToInt(rect.height),8,200);
                var next = ((object)wave ?? timeline,name,proxy,left,span,w,h);
                if (texture == null || texture.width != w || texture.height != h)
                {
                    Clear();
                    texture = new Texture2D(w,h,TextureFormat.RGBA32,false)
                        { filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp, name="GMK graph" };
                    pixels = new Color32[w*h];
                    samples = new double[w];
                }
                if (!key.Equals(next))
                {
                    key = next;
                    Array.Clear(pixels,0,pixels.Length);
                    Low = double.PositiveInfinity;
                    High = double.NegativeInfinity;
                    double from = timing.TimeAtBeat(left);
                    double fallback = timeline?.TrackDefault(name,proxy) ?? 0;
                    for (int i=0;i<w;i++)
                    {
                        double to = timing.TimeAtBeat(left+span*(i+1)/w);
                        double value = wave != null ? wave.Peak(from,to) :
                            proxy < 0 ? timeline.ValueAt(name,from,fallback) : timeline.ProxyValueAt(name,from,fallback,proxy);
                        from = to;
                        if (!double.IsFinite(value)) value = 0;
                        samples[i] = value;
                        Low = Math.Min(Low,value);
                        High = Math.Max(High,value);
                    }
                    Color32 color = wave == null ? ModernUi.Cyan : new Color32(88,151,189,255);
                    int prev = -1;
                    for (int i=0;i<w;i++)
                    {
                        int a,b;
                        if (wave != null)
                        {
                            int height = Mathf.RoundToInt(Mathf.Clamp01((float)samples[i])*(h/2-2));
                            a = h/2-height;
                            b = h/2+height;
                        }
                        else
                        {
                            int v = High == Low ? h/2 : 4 + (int)((h-9)*((samples[i]-Low)/(High-Low)));
                            v = Mathf.Clamp(v,1,h-2);
                            a = prev < 0 ? v : Math.Min(prev,v);
                            b = Math.Max(prev,v)+1;
                            prev = v;
                        }
                        for (int j=a;j<=b;j++) pixels[j*w+i] = color;
                    }
                    texture.SetPixels32(pixels);
                    texture.Apply(false);
                }
                GUI.DrawTexture(rect,texture);
            }


        }

        readonly Plot waveformPlot = new Plot(), curvePlot = new Plot();
        VsmTimeline plotTiming;
        public void ClearPlots()
        {
            waveformPlot.Clear();
            curvePlot.Clear();
            sampled = plotTiming = null;
            sampledChart = null;
            sampledSource = null;
            noteBitmap.Clear();
            referenceBitmap.Clear();
            stripChart = null;
            stripIndex = null;
            Waveform = null;
        }

        void DrawPlots(double span)
        {
            if (Event.current.type != EventType.Repaint || layout.PlotHeight <= 0) return;
            if (plotTiming != Document.Timing)
            {
                waveformPlot.Clear();
                curvePlot.Clear();
                plotTiming = Document.Timing;
            }
            float top = GridY-36-layout.PlotHeight;
            if (prefs.waveform)
            {
                ui.PanelRect(ui.At(0,top,layout.TrackWidth,WaveH-1),ModernUi.Panel);
                var rect = ui.At(GridX,top,GridW,WaveH-1);
                string caption = Waveform == null ? "等待音频" : Waveform.Failed ? "无法读取波形" :
                    Waveform.Ready ? "音乐波形" : $"波形  {Waveform.Progress}%";
                Label(caption,10,top,GridX-16,WaveH,14,ModernUi.TextDim);
                if (Waveform?.Ready == true)
                    waveformPlot.Draw(rect,plotTiming,leftBeat,span,Waveform,null,null,-1);
                top += WaveH;
            }
            if (!prefs.curve) return;
            float curveHeight = GridY-36-top-(prefs.notes ? NoteH : 0);
            ui.PanelRect(ui.At(0,top,layout.TrackWidth,curveHeight-1),ModernUi.Panel);
            if (selectedClip == null)
            {
                Label("参数曲线",10,top,GridX-16,curveHeight,15,ModernUi.Cyan);
                Label("选中一个片段查看所在轨道的曲线",GridX+10,top,GridW-15,curveHeight,15,ModernUi.TextDim);
                return;
            }
            var plot = ui.At(GridX,top,GridW,curveHeight-1);
            string target = selectedClip.Name;
            int proxy = selectedClip.Proxy;
            string source = LiveSource();
            if (pendingFields && liveText != null)
            {
                if (picked.Count == 1) target = values[5].Trim();
                if (int.TryParse(values[6],out int next)) proxy = next;
            }
            var timeline = LiveTimeline(source);
            curvePlot.Draw(plot,plotTiming,leftBeat,span,null,timeline,target,proxy);
            Label((proxy >= 0 ? $"P{proxy} · " : "")+target,10,top+2,GridX-14,25,15,ModernUi.Cyan);
            if (curveHeight>=72) Label($"{curvePlot.Low:G4} … {curvePlot.High:G4}",10,top+27,GridX-14,24,14,ModernUi.TextDim);
            var mouse = Event.current.mousePosition;
            bool hover = plot.Contains(mouse);
            double time = Cursor;
            if (hover)
            {
                float f = (mouse.x-plot.x)/plot.width;
                time = plotTiming.TimeAtBeat(leftBeat+span*f);
                ui.PanelRect(new Rect(mouse.x,plot.y,1,plot.height),ModernUi.TextDim);
            }
            double fallback = timeline.TrackDefault(target,proxy);
            double value = proxy < 0 ? timeline.ValueAt(target,time,fallback) : timeline.ProxyValueAt(target,time,fallback,proxy);
            Label((hover ? "指针 " : "光标 ")+value.ToString("G6"),10,top+curveHeight-27,GridX-14,25,14);
        }
    }
}
