using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Clip = InfinityCreating.GimmickDocument.Clip;
using Track = InfinityCreating.GimmickDocument.Track;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        GimmickTracks display = new GimmickTracks();
        readonly HashSet<Clip> picked = new HashSet<Clip>();
        Clip[] clipBuffer = Array.Empty<Clip>();
        Track draggedTrack;
        bool framing, additive, frameMoved;
        Vector2 frameStart;
        Rect frameRect;
        readonly List<Clip> framed = new List<Clip>();

        void SelectMany(IEnumerable<Clip> clips)
        {
            var list = clips.OrderBy(c=>c.Start).ToArray();
            SelectClip(list.FirstOrDefault());
            if (list.Length < 2) return;
            picked.UnionWith(list);
            values = Enumerable.Repeat("",7).ToArray();
            notice = null;
        }

        void RevealPicked()
        {
            if (selectedClip == null) return;
            foreach (var t in Gimmicks.Tracks)
                if (t.Events.Any(picked.Contains)) display.Fold(GimmickTracks.Category(t),false);
            display.Refresh(Gimmicks);
            int row = display.Rows.FindIndex(r=>r.Track != null && r.Track.Events.Any(picked.Contains));
            trackRow = Math.Max(0,row-Math.Min(3,Math.Max(0,GmkRows-1)));
            double beat = picked.Min(c=>c.Beat);
            if (beat < leftBeat || beat >= leftBeat + GridW / beatWidth) leftBeat = beat-1;
        }

        void CopyPicked()
        {
            clipBuffer = picked.OrderBy(c=>c.Start).ToArray();
            Report($"已复制 {clipBuffer.Length} 个片段");
        }

        void PastePicked()
        {
            if (clipBuffer.Length == 0 || !CommitInspector()) return;
            double offset = Quantize(CursorBeat) - clipBuffer.Min(c=>c.Beat);
            Run(() =>
            {
                SelectMany(Gimmicks.Append(clipBuffer.Select(c=>c.At(c.Beat+offset))));
                RevealPicked();
                Report($"已粘贴 {picked.Count} 个片段");
            });
        }

        static string[] BatchFields(Clip clip,string[] edits)
        {
            double shift = 0;
            if (!string.IsNullOrWhiteSpace(edits[0]) && !ChartDocument.TryNumber(edits[0],out shift))
                throw new FormatException("拍数偏移需要填写数字。");
            var result = shift == 0 ? (string[])clip.Fields.Clone() : clip.At(clip.Beat+shift);
            for (int i=1; i<result.Length; i++)
                if (!string.IsNullOrWhiteSpace(edits[i])) result[i] = edits[i];
            return result;
        }

        void ApplyBatch(Func<Clip,string[]> transform, bool reveal)
        {
            SelectMany(Gimmicks.Edit(picked,transform));
            if (reveal) RevealPicked();
            Report($"已编辑 {picked.Count} 个片段 · Ctrl+Z 撤销");
        }

        void DrawBatchInspector(Rect panel)
        {
            float x = panel.x+10, y = panel.y+6, w = panel.width-20;
            Label($"批量编辑  ·  {picked.Count} 个片段",x,y,w-78,28,16,ModernUi.Cyan);
            if (Tool(x+w-72,y,72,"取消选择")) { SelectClip(null); return; }
            Label("留空保留原值，偏移按拍数整体平移",x,y+30,w,26,14,ModernUi.TextDim);
            var style = CompactField();
            void FieldAt(int i, string label, int column, int row)
            {
                float left = x+column*(w+8)/2, top = y+60+row*35;
                NumericLabel(label,i,left,top,54);
                string id = "Batch."+i;
                var rect = ui.At(left+54,top,w/2-58,28);
                ui.PanelRect(rect,ModernUi.Background,GUI.GetNameOfFocusedControl()==id ? ModernUi.Cyan : ModernUi.Line);
                GUI.SetNextControlName(id);
                string next = GUI.TextField(rect,values[i],style);
                if (next == values[i]) return;
                values[i] = next;
                pendingFields = values.Any(v=>!string.IsNullOrWhiteSpace(v));
                refreshLive = true;
                notice = null;
            }
            FieldAt(0,"偏移",0,0);
            FieldAt(1,"时长",1,0);
            FieldAt(3,"From",0,1);
            FieldAt(4,"To",1,1);
            FieldAt(2,"缓动",0,2);
            FieldAt(6,"Proxy",1,2);
            if (Tool(x,y+169,w-88,"批量应用   Enter",pendingFields,pendingFields)) CommitInspector();
            if (Tool(x+w-82,y+169,82,"重置")) SelectMany(picked);
            if (Tool(x,y+204,76,"复制") && CommitInspector()) CopyPicked();
            if (Tool(x+82,y+204,w-170,"粘贴到光标",false,clipBuffer.Length>0)) PastePicked();
            if (Tool(x+w-82,y+204,82,"删除")) DeleteClip();
            if (Tool(x+w-101,y+239,101,"合并循环",false,!pendingFields))
            {
                Run(()=>
                {
                    SelectClip(Gimmicks.MergeLoop(picked));
                    Report($"已合并为 {selectedClip.Count} 次循环");
                });
                return;
            }
            if (Tool(x,y+239,w-107,"交换各自的 From / To",false,!pendingFields))
                Run(()=>ApplyBatch(c=>
                {
                    var f = (string[])c.Fields.Clone();
                    (f[3],f[4]) = (f[4],f[3]);
                    return f;
                },false));
        }

        void UpdateFrame(Rect grid, Action<double> seek, double beat)
        {
            var e = Event.current;
            if (!framing) return;
            if (e.type == EventType.MouseDrag)
            {
                var p = e.mousePosition;
                frameMoved |= Vector2.Distance(frameStart,p) > 3;
                p.x = Mathf.Clamp(p.x,grid.x,grid.xMax);
                p.y = Mathf.Clamp(p.y,grid.y,grid.yMax);
                frameRect = Rect.MinMaxRect(Math.Min(frameStart.x,p.x),Math.Min(frameStart.y,p.y),
                    Math.Max(frameStart.x,p.x)+1,Math.Max(frameStart.y,p.y)+1);
                e.Use();
            }
            if (e.rawType == EventType.MouseUp)
            {
                framing = false;
                if (frameMoved) SelectMany(additive ? picked.Union(framed) : framed);
                else if (!additive)
                {
                    SelectClip(null);
                    Seek(seek,Document.Timing.TimeAtBeat(Quantize(beat)));
                }
                e.Use();
            }
            framed.Clear();
        }

        void DrawGroup(GimmickTracks.Row row,float y,double span)
        {
            bool closed = display.Folded(row.Group);
            ui.PanelRect(ui.At(0,y+1,layout.TrackWidth,RowH-1),ModernUi.PanelRaised);
            if (Tool(3,y+(RowH-28)/2,GridX-7,(closed ? "+  " : "−  ")+row.Group+"    "+row.Members.Length))
            {
                if (pendingFields) { CommitInspector(); return; }
                display.Fold(row.Group,!closed);
                if (!closed && picked.Count > 0)
                {
                    var hidden = new HashSet<Clip>(row.Members.SelectMany(t=>t.Events));
                    SelectMany(picked.Where(c=>!hidden.Contains(c)));
                }
            }
            if (!closed || Event.current.type != EventType.Repaint) return;
            foreach (var track in row.Members)
            for (int i=track.FirstVisible(leftBeat);i<track.Events.Count;i++)
            {
                var c = track.Events[i];
                if (c.Beat >= leftBeat+span) break;
                float l = GridX+(float)Math.Max(0,c.Beat-leftBeat)*beatWidth;
                float r = GridX+(float)Math.Min(span,c.Last-leftBeat)*beatWidth;
                if (r >= GridX) ui.PanelRect(ui.At(l,y+RowH/2-2,Math.Max(3,r-l),4),ModernUi.Cyan);
            }
        }

        void TrackHandle(Track track,float y)
        {
            var e = Event.current;
            var rect = ui.At(0,y,GridX,RowH);
            if (!GUI.enabled || !rect.Contains(e.mousePosition)) return;
            if (draggedTrack != null)
            {
                bool valid = !display.Grouped || GimmickTracks.Category(track)==GimmickTracks.Category(draggedTrack);
                ui.DrawBorder(rect,valid ? ModernUi.Cyan : ModernUi.Danger,2);
                if (e.type == EventType.MouseUp && valid) display.Move(draggedTrack,track);
            }
            if (e.type != EventType.MouseDown || e.button != 0) return;
            if (e.clickCount >= 2 || e.control)
            {
                if (!pendingFields) SelectMany(e.control ? picked.Union(track.Events) : track.Events);
                else CommitInspector();
            }
            else draggedTrack = track;
            e.Use();
        }
    }
}
