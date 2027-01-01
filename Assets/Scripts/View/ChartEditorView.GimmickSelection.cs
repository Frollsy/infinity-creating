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
            // Keep the add button under the mouse when inserting several events in a row.
            if (row < trackRow || row >= trackRow + GmkRows)
                trackRow = Math.Max(0,row-Math.Min(3,Math.Max(0,GmkRows-1)));
            double beat = picked.Min(c=>c.Beat);
            if (beat < leftBeat || beat >= leftBeat + GridW / beatWidth) leftBeat = beat-1;
        }

        void CopyPicked()
        {
            clipBuffer = picked.OrderBy(c=>c.Start).ToArray();
            Report($"已复制 {clipBuffer.Length} 个片段");
        }

        void PastePicked(double? destination = null)
        {
            if (clipBuffer.Length == 0 || !CommitInspector()) return;
            double offset = (destination ?? Quantize(CursorBeat)) - clipBuffer.Min(c=>c.Beat);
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
            Label("留空保留原值，偏移按拍",x,y+30,w-128,26,14,ModernUi.TextDim);
            if (Tool(x+w-124,y+29,58,"颜色")) OpenAdvanced(Advanced.Color);
            if (Tool(x+w-62,y+29,62,"运算")) OpenAdvanced(Advanced.Math);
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

        bool UpdateFrame(Rect grid, bool scroll)
        {
            var e = Event.current;
            if (!framing || (!scroll && e.button != 0)) return false;
            bool release = e.rawType == EventType.MouseUp;
            if (!scroll && !release && e.type != EventType.MouseDrag) return false;
            var p = scroll ? dragPointer : e.mousePosition;
            frameMoved |= Vector2.Distance(frameStart,p) > 3;
            p.x = Mathf.Clamp(p.x,grid.x,grid.xMax);
            p.y = Mathf.Clamp(p.y,grid.y,grid.yMax);
            frameRect = Rect.MinMaxRect(Math.Min(frameStart.x,p.x),Math.Min(frameStart.y,p.y),
                Math.Max(frameStart.x,p.x)+1,Math.Max(frameStart.y,p.y)+1);
            if (release) framed.Clear();
            if (!scroll && e.type != EventType.Used) e.Use();
            return release;
        }

        void FinishFrame(Action<double> seek, double beat)
        {
            framing = false;
            if (frameMoved) SelectMany(additive ? picked.Union(framed) : framed);
            else if (!additive)
            {
                SelectClip(null);
                Seek(seek,Document.Timing.TimeAtBeat(Quantize(beat)));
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

        Track contextTrack;
        Clip contextClip;
        Vector2 contextPoint;
        double contextBeat;
        bool duplicateDrag;

        bool Locked(Clip clip) => Gimmicks.Locked(clip.Name,clip.Proxy);

        void DuplicatePicked(double? shift = null)
        {
            if (picked.Count == 0 || picked.Any(Locked)) return;
            double start = picked.Min(c=>c.Beat), end = picked.Max(c=>c.Last);
            double offset = shift ?? (end-start + (picked.Any(c=>c.Duration==0 && c.Last==end)
                ? 1.0/Divisions[division] : 0));
            Run(() =>
            {
                var rows = picked.OrderBy(c=>c.Start).Select(c=>c.At(c.Beat+offset)).ToArray();
                SelectMany(Gimmicks.Append(rows));
                RevealPicked();
                Report($"已生成 {picked.Count} 个副本 · Ctrl+Z 撤销");
            });
        }

        void JumpToEvent(Action<double> seek, Clip clip)
        {
            if (clip == null) return;
            SelectClip(clip);
            Seek(seek,Document.Timing.TimeAtBeat(clip.Beat));
            CenterGimmicks();
            RevealPicked();
            Report($"{clip.Name} · 拍 {clip.Beat:0.####} · L{clip.Line}");
        }

        void JumpEvent(Action<double> seek,int direction,Track track = null)
        {
            if (!CommitInspector()) return;
            if (track == null && selectedClip != null)
                track = Gimmicks.Tracks.FirstOrDefault(t=>t.Proxy == selectedClip.Proxy &&
                    t.Name.Equals(selectedClip.Name,StringComparison.OrdinalIgnoreCase));
            var events = track?.Events ?? Gimmicks.Tracks.SelectMany(t=>t.Events)
                .OrderBy(c=>c.Beat).ThenBy(c=>c.Line).ToList();
            if (events.Count == 0) return;
            double cursor = CursorBeat;
            int index = selectedClip == null ? -1 : events.IndexOf(selectedClip);
            if (index >= 0)
                index = (index + direction + events.Count) % events.Count;
            else if (direction > 0)
            {
                index = events.FindIndex(c=>c.Beat > cursor+1e-7);
                if (index < 0) index = 0;
            }
            else
            {
                index = events.FindLastIndex(c=>c.Beat < cursor-1e-7);
                if (index < 0) index = events.Count-1;
            }
            JumpToEvent(seek,events[index]);
        }

        void ToggleLock(Track track)
        {
            if (!CommitInspector()) return;
            bool state = !Gimmicks.Locked(track.Name,track.Proxy);
            Gimmicks.Lock(track.Name,track.Proxy,state);
            if (state && picked.Count > 0) SelectMany(picked.Where(c=>!Locked(c)));
            Report(track.Name + (state ? " · 已锁定" : " · 已解锁"));
        }

        void ToggleMix(Track track,bool solo)
        {
            display.Mix(track,solo);
            Report(track.Name + (display.Muted(track) ? " · 静音" : display.Solo(track) ? " · 独奏" : " · 恢复") +
                "   仅影响 ICE 预览");
        }

        bool TrackControls(Track track,float y)
        {
            var e = Event.current;
            if (GUI.enabled && e.type == EventType.MouseDown && e.button == 1 &&
                ui.At(0,y,GridX-29,RowH).Contains(e.mousePosition))
            {
                OpenTrackMenu(track,null,Quantize(CursorBeat));
                return true;
            }
            bool Button(float offset,string text,bool on) =>
                ui.Button(ui.At(GridX-offset,y+(RowH-24)/2,24,24),text,on,on,true,13);
            if (Button(106,"M",display.Muted(track))) ToggleMix(track,false);
            if (Button(80,"S",display.Solo(track))) ToggleMix(track,true);
            if (Button(54,"L",Gimmicks.Locked(track.Name,track.Proxy)))
            {
                ToggleLock(track);
                return true;
            }
            return false;
        }

        void OpenTrackMenu(Track track,Clip clip,double beat)
        {
            var e = Event.current;
            contextPoint = e.mousePosition;
            e.Use();
            if (pendingFields)
            {
                int line = clip?.Line ?? -1;
                if (!CommitInspector()) return;
                track = Gimmicks.Tracks.FirstOrDefault(t=>t.Name == track.Name && t.Proxy == track.Proxy);
                if (track == null) return;
                clip = track.Events.FirstOrDefault(c=>c.Line == line);
            }
            if (clip != null && !picked.Contains(clip)) SelectClip(clip);
            contextTrack = track;
            contextClip = clip;
            contextBeat = beat;
            GUI.FocusControl(null);
        }

        void DrawTrackMenu(Action<double> seek)
        {
            var track = contextTrack;
            var clip = contextClip;
            bool locked = Gimmicks.Locked(track.Name,track.Proxy);
            var e = Event.current;
            const float w = 300;
            float h = clip == null ? 248 : 314;
            float x = Mathf.Clamp((contextPoint.x-ModernUi.PageOffsetX)/ui.Scale,4,layout.Width-w-4);
            float y = Mathf.Clamp(contextPoint.y/ui.Scale,4,layout.Height-h-4);
            var panel = ui.At(x,y,w,h);
            if ((e.type == EventType.MouseDown && !panel.Contains(e.mousePosition)) ||
                (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape))
            {
                contextTrack=null;
                e.Use();
                return;
            }
            ui.PanelRect(panel,ModernUi.PanelRaised,ModernUi.Cyan);
            Label(track.Name + (track.Proxy < 0 ? "" : $"  P{track.Proxy}"),x+12,y+5,w-24,28,16,ModernUi.Cyan);
            bool Item(int col,int row,string text,bool active=false,bool enabled=true)
            {
                if (!Tool(x+9+col*143,y+38+row*34,139,text,active,enabled)) return false;
                contextTrack = null;
                return true;
            }
            if (Item(0,0,"静音  M",display.Muted(track))) ToggleMix(track,false);
            if (Item(1,0,"独奏  S",display.Solo(track))) ToggleMix(track,true);
            if (Item(0,1,locked ? "解锁  L" : "锁定  L",locked)) ToggleLock(track);
            if (Item(1,1,"重置静音和独奏",false,display.Filtering)) display.ResetMix();
            if (Item(0,2,"上一事件  [")) JumpEvent(seek,-1,track);
            if (Item(1,2,"下一事件  ]")) JumpEvent(seek,1,track);
            if (Item(0,3,"选中整轨",false,!locked)) SelectMany(track.Events);
            if (Item(1,3,"全部解锁",false,Gimmicks.LockCount>0)) Gimmicks.UnlockAll();
            if (Item(0,4,"在此添加",false,!locked)) NewClip(track.Name,contextBeat,track.Proxy);
            if (Item(1,4,"粘贴到此拍",false,clipBuffer.Length>0)) PastePicked(contextBeat);
            if (clip != null)
            {
                if (Item(0,5,"跳到片段起点")) JumpToEvent(seek,clip);
                if (Item(1,5,"生成副本 Ctrl+D",false,!locked)) DuplicatePicked();
                if (Item(0,6,"复制 Ctrl+C")) CopyPicked();
                if (Item(1,6,"删除 Del",false,!locked)) DeleteClip();
                if (Item(0,7,"剪切 Ctrl+X",false,!locked)) { CopyPicked(); DeleteClip(); }
                if (Item(1,7,"交换起止值",false,!locked)) Run(()=>ApplyBatch(c=>
                {
                    var f=(string[])c.Fields.Clone();
                    (f[3],f[4])=(f[4],f[3]);
                    return f;
                },false));
            }
            else Label($"插入位置 · 拍 {contextBeat:0.####}",x+12,y+208,w-24,28,14,ModernUi.TextDim);
        }

        void TrackHandle(Track track,float y)
        {
            var e = Event.current;
            var rect = ui.At(0,y,GridX-107,RowH);
            if (!GUI.enabled || !rect.Contains(e.mousePosition)) return;
            if (draggedTrack != null)
            {
                bool valid = !display.Grouped || GimmickTracks.Category(track)==GimmickTracks.Category(draggedTrack);
                ui.DrawBorder(rect,valid ? ModernUi.Cyan : ModernUi.Danger,2);
                if (e.type == EventType.MouseUp && valid) display.Move(draggedTrack,track);
            }
            if (e.type != EventType.MouseDown || e.button != 0) return;
            if (Gimmicks.Locked(track.Name,track.Proxy)) { e.Use(); return; }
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
