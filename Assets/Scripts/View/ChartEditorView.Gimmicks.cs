using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InfinityCreating.Play;
using UnityEngine;
using Clip = InfinityCreating.GimmickDocument.Clip;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        const int LibraryRows = 10;
        int GmkRows => layout.Rows;
        float GridY => layout.GridY;
        float GridW => layout.TrackWidth - GridX;
        float RowH => layout.RowHeight;
        const float GridX = GimmickLayout.Names;
        static readonly string[] ProxyNames = ("prx pry prxb pryb prxc pryc prxd pryd prrx prry prrz prrzb " +
            "przm przmb przmc przx przy prz pra prcl prcr prct prcb prsx prsy prtrX prtrY prtrD shcb shcl shcr shct shfb shfl shfr shft shxa shya shxs shys shxp shyp").Split(' ');
        bool gmkMode, sourceMode, pendingFields;
        string searchGmk = "", lastSearch;
        string[] matchesGmk = Array.Empty<string>();
        int libraryRow, trackRow, libraryVersion = -1;
        Clip selectedClip, moving;
        string[] values;
        double leftBeat, dragAnchor, delta;
        float beatWidth = 68;
        bool resizeClip, manualPan;
        double CursorBeat => Document.Timing.BeatAtTime(Cursor);
        bool EditorDirty => Document.Dirty || Gimmicks?.Dirty == true || pendingFields;
        void ResetGimmickView()
        {
            display = new GimmickTracks();
            eventEdges = null;
            advanced = Advanced.Closed;
            templates.Clear();
            contextTrack = null;
            duplicateDrag = false;
            catalogChart = null;
            addTrack = null;
            gotoOpen = manualPan = false;
            picked.Clear();
            framing = false;
            draggedTrack = null;
            ClearPlots();
            dragField = -1;
            ResetPreview();
            focus = GimmickFocus.Normal;
            palette = false;
            splitter = 0;
            gmkMode = sourceMode = pendingFields = false;
            selectedClip = moving = null;
            values = null;
            searchGmk = "";
            libraryVersion = -1;
            trackRow = libraryRow = sourcePage = 0;
            sourceScroll = Vector2.zero;
            mergeTyping = false;
        }

        void CenterGimmicks()
        {
            manualPan = false;
            leftBeat = Math.Floor(CursorBeat - GridW / beatWidth * .22);
        }

        void PanGimmicks(double beats)
        {
            leftBeat += beats;
            manualPan = Playing;
        }

        // Shift + wheel can arrive as horizontal motion only, without a Shift modifier.
        public static (int pan, int rows, int zoom) GimmickWheel(Vector2 delta, bool shift, bool ctrl, bool ruler)
        {
            bool horizontal = Math.Abs(delta.x) > Math.Abs(delta.y);
            int step = Math.Sign(horizontal ? delta.x : delta.y);
            if (ctrl) return (0, 0, step);
            if (shift || horizontal || ruler) return (step, 0, 0);
            return (0, step, 0);
        }

        void SelectClip(Clip c)
        {
            picked.Clear();
            if (c != null) picked.Add(c);
            refreshLive = true;
            selectedClip = c;
            values = c == null ? null : (string[])c.Fields.Clone();
            pendingFields = false;
            if (moving != null) eventEdges = null;
            moving = null;
            delta = 0;
            guide = default;
            GUI.FocusControl(null);
        }

        bool CommitInspector()
        {
            if (!pendingFields) return true;
            try
            {
                if (picked.Count > 1)
                {
                    ApplyBatch(c=>BatchFields(c,values),true);
                    return true;
                }
                bool remember = !values.Skip(1).Take(4).SequenceEqual(selectedClip.Fields.Skip(1).Take(4));
                SelectClip(Gimmicks.Put(selectedClip, values));
                if (remember) Remember(selectedClip);
                Report("已应用 · Ctrl+S 保存到难度 VSM");
                return true;
            }
            catch (Exception ex) { Report(ex.Message); return false; }
        }

        void InsertClip(string[] fields)
        {
            if (!CommitInspector()) return;
            Run(() =>
            {
                SelectClip(Gimmicks.Put(null, fields));
                RevealPicked();
                Report("已添加 " + selectedClip.Name + " · 修改右侧参数后按 Enter 应用");
            });
        }

        readonly Dictionary<(string, int), string[]> templates = new();
        GimmickDocument.Track addTrack;
        double addBeat;

        void Remember(Clip clip)
        {
            templates[(clip.Name.ToLowerInvariant(), clip.Proxy)] = (string[])clip.Fields.Clone();
        }

        public static string[] RecommendedClip(VsmTimeline timeline, string name, double beat, int proxy)
        {
            string key = name.ToLowerInvariant();
            double initial = timeline.TrackDefault(key,proxy);
            double ms = timeline.TimeAtBeat(beat);
            double current = proxy >= 0 ? timeline.ProxyValueAt(key, ms, initial, proxy)
                : timeline.ValueAt(key, ms, initial);
            string[] Row(double from, double to, int length = 1) => new[] {
                ChartDocument.Number(beat), length.ToString(), "linear", ChartDocument.Number(from),
                ChartDocument.Number(to), name, proxy.ToString() };
            double toggle = current >= .5 ? 0 : 1;
            switch (key)
            {
                case "lr_slash": case "slash_anycol_new":
                    var slash = Row(1, 1, 0);
                    slash[4] = "_"; // use the active slash colour
                    return slash;
                case "slash_anycol": return Row(1, 1, 0);
                case "sc_firework": return Row(.25, 80, 0);
                case "sc_firework_color": return Row(16777215, 16777215, 0);
                case "set_slash_col": case "lr_slash_col": return Row(16777215, 16777215, 0);
                case "cam3d": case "bgparticles200": case "uimode": case "fx_crt": case "fx_invert": case "fx_film": case "enable_hue":
                    return Row(current, toggle, 0);
                case "freeze": return current == 0 ? Row(1, 0) : Row(0, 0, 0);
                case "changeskin": return Row(current, (Math.Truncate(current) + 1) % 5, 0);
                case "pra": case "notealp": case "uialpha": case "df_whitebg":
                    return Row(current, toggle);
                case "velocity": case "scrollspeed":
                    return Row(current, current == 0 ? (key == "velocity" ? 1.5 : 3) : current * 1.5);
                case "noterot": case "fieldrot": return Row(current, current + 90);
            }
            double target = key switch
            {
                "fx_glow" => .5,
                "uhnoise" => .08,
                "przm" or "camzoom" => 1.1,
                "prx" or "camx" => 30,
                "pry" or "camy" => -10,
                "prrz" or "camrotz" => 12,
                "wave" => 5,
                _ => 1
            };
            return Row(current, current == target ? (initial == target ? 0 : initial) : target);
        }

        enum AddMode { Auto, Previous, Recommended }
        void NewClip(string name, double beat, int? target = null, AddMode mode = AddMode.Auto)
        {
            if (!CommitInspector()) return;
            int proxy = target ?? (ProxyNames.Contains(name,StringComparer.OrdinalIgnoreCase) ? 0 : -1);
            var key = (name.ToLowerInvariant(), proxy);
            string[] template = null;
            if (mode == AddMode.Previous)
            {
                var track = Gimmicks.Tracks.FirstOrDefault(t => t.Proxy == proxy &&
                    t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                template = track?.Events.FindLast(c => c.Beat <= beat)?.Fields;
                if (template == null) { Report("当前拍之前没有可复制的片段"); return; }
            }
            else if (mode == AddMode.Auto) templates.TryGetValue(key, out template);
            if (template == null)
            {
                Run(() => InsertClip(RecommendedClip(LiveTimeline(Gimmicks.Text), name, beat, proxy)));
                return;
            }
            // Copy parameters only. A loop's range belongs to its original position.
            var fields = (string[])template.Clone();
            fields[0] = ChartDocument.Number(beat);
            fields[5] = name;
            InsertClip(fields);
        }

        void TrackAddMenu()
        {
            var track = addTrack;
            var e = Event.current;
            float x = (layout.Width - 400) / 2, y = (layout.Height - 168) / 2;
            ui.PanelRect(ui.At(0,0,layout.Width,layout.Height),new Color(0,0,0,.6f));
            ui.PanelRect(ui.At(x,y,400,168),ModernUi.PanelRaised,ModernUi.Line);
            Label($"{track.Name}   ·   拍 {addBeat:0.###}",x+12,y+6,330,28,16,ModernUi.Cyan);
            if (Tool(x+352,y+6,36,"×") || (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
                || (e.type == EventType.MouseDown && !ui.At(x,y,400,168).Contains(e.mousePosition)))
            {
                addTrack = null;
                if (e.type != EventType.Used) e.Use();
                return;
            }
            if (Tool(x+12,y+40,376,"按推荐参数添加"))
            {
                addTrack = null;
                NewClip(track.Name,addBeat,track.Proxy,AddMode.Recommended);
            }
            if (Tool(x+12,y+72,376,"复制前一片段参数添加    Shift + 加号"))
            {
                addTrack = null;
                NewClip(track.Name,addBeat,track.Proxy,AddMode.Previous);
            }
            bool same = picked.Count == 1 && selectedClip?.Proxy == track.Proxy &&
                track.Name.Equals(selectedClip.Name,StringComparison.OrdinalIgnoreCase);
            if (Tool(x+12,y+110,184,"记住所选参数",false,same) && CommitInspector())
            {
                Remember(selectedClip);
                addTrack = null;
            }
            if (Tool(x+204,y+110,184,"清除记忆"))
            {
                templates.Remove((track.Name.ToLowerInvariant(),track.Proxy));
                addTrack = null;
            }
        }

        void DeleteClip()
        {
            if (selectedClip == null) return;
            int count = picked.Count;
            if (picked.Any(Locked)) { Report("选区含锁定轨道"); return; }
            Gimmicks.Edit(picked,null);
            Report($"已删除 {count} 个片段 · Ctrl+Z 撤销");
            SelectClip(null);
        }

        void GmkHistory(bool forward)
        {
            if (forward ? !Gimmicks.CanRedo : !Gimmicks.CanUndo) return;
            try { Gimmicks.History(forward); }
            catch (InvalidOperationException ex) { Report(ex.Message); return; }
            Report(forward ? "已重做" : "已撤销");
            SelectClip(null);
            mergeTyping = false;
        }

        void GmkKeys(Action save, Action audio, Action<double> seek)
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if ((moving != null || framing || draggedTrack != null) && e.keyCode != KeyCode.Escape) return;
            if (e.control && e.keyCode == KeyCode.S) { if (CommitInspector()) save(); mergeTyping = false; }
            else if (e.keyCode == KeyCode.Escape)
            {
                framing = duplicateDrag = false;
                draggedTrack = null;
                if (pendingFields || moving != null || !string.IsNullOrEmpty(GUI.GetNameOfFocusedControl()))
                    SelectMany(picked);
                else SelectClip(null);
            }
            else if (!sourceMode && e.keyCode == KeyCode.Return) { if (CommitInspector()) GUI.FocusControl(null); }
            else if (!string.IsNullOrEmpty(GUI.GetNameOfFocusedControl())) return;
            else if (e.control && e.keyCode == KeyCode.Z) GmkHistory(false);
            else if (e.control && e.keyCode == KeyCode.Y) GmkHistory(true);
            else if (e.keyCode == KeyCode.Space) audio();
            else if (sourceMode) return;
            else if (e.keyCode == KeyCode.M && !e.control && !e.alt) CycleSnap(e.shift ? -1 : 1);
            else if (e.keyCode == KeyCode.LeftBracket || e.keyCode == KeyCode.RightBracket)
                JumpEvent(seek,e.keyCode == KeyCode.LeftBracket ? -1 : 1);
            else if (e.control && e.keyCode == KeyCode.D && selectedClip != null && CommitInspector())
                DuplicatePicked();
            else if (e.control && e.keyCode == KeyCode.A && CommitInspector())
            {
                display.Refresh(Gimmicks);
                SelectMany(display.Rows.Where(r=>r.Track!=null).SelectMany(r=>r.Track.Events).Where(c=>!Locked(c)));
            }
            else if (e.keyCode == KeyCode.Delete) DeleteClip();
            else if (e.control && e.keyCode == KeyCode.V) PastePicked();
            else if (e.control && (e.keyCode == KeyCode.C || e.keyCode == KeyCode.X) &&
                selectedClip != null && CommitInspector())
            {
                CopyPicked();
                if (e.keyCode == KeyCode.X) DeleteClip();
            }
            else return;
            e.Use();
        }

        void DrawGmkGrid(Action<double> seek)
        {
            var e = Event.current;
            var grid = ui.At(GridX, GridY, GridW, GmkRows * RowH);
            float rulerHeight = 36 + layout.PlotHeight;
            var ruler = ui.At(GridX, GridY-rulerHeight, GridW, rulerHeight);
            float px = beatWidth * ui.Scale;
            double span = GridW / beatWidth;
            if (!Playing) manualPan = false;
            if (Playing && prefs.follow != 0 && (!manualPan || prefs.follow == 3) && GUI.enabled &&
                !scrubbing && !framing && moving == null && draggedTrack == null && splitter == 0 &&
                GUIUtility.hotControl == 0)
            {
                if (prefs.follow >= 2) leftBeat = CursorBeat - span * .30;
                else if (CursorBeat < leftBeat || CursorBeat >= leftBeat + span) CenterGimmicks();
            }
            // Repaint can carry a different pointer (lost focus, another window). Only
            // actual drag input may start edge scrolling or change the snap override.
            if (e.type == EventType.MouseDrag && (moving != null || framing))
            {
                dragPointer = e.mousePosition;
                dragFree = duplicateDrag ? e.control : e.alt;
            }
            bool scroll = false;
            if (e.type == EventType.Repaint && GUI.enabled && (dragStarted && moving != null || framing && frameMoved))
            {
                double shift = Magnet.Scroll(dragPointer.x-grid.x,grid.width,ui.Scale,Time.unscaledDeltaTime)/px;
                if (shift != 0) { PanGimmicks(shift); scroll = true; }
            }
            if (framing) frameStart.x = grid.x+(float)(frameBeat-leftBeat)*px;
            double mouseBeat = leftBeat + ((scroll ? dragPointer.x : e.mousePosition.x) - grid.x) / px;
            display.Refresh(Gimmicks);
            var tracks = display.Rows;
            // Layout and other GUI events may intervene between the last repaint and release.
            // Hit-test the final rectangle on MouseUp using the exact clip geometry below.
            bool finishFrame = UpdateFrame(grid,scroll);
            if (!framing && moving == null && GUI.enabled && e.type == EventType.ScrollWheel && ui.At(0,GridY-rulerHeight,layout.TrackWidth,layout.Height-GridY+rulerHeight-30).Contains(e.mousePosition))
            {
                if (e.alt)
                {
                    prefs.rows = Mathf.Clamp(RowH + 4 * Math.Sign(e.delta.y), 26, 64);
                    saveLayoutAt = Time.unscaledTime + .4f;
                    e.Use();
                    return;
                }
                var wheel = GimmickWheel(e.delta,
                    e.shift || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                    e.control || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
                    ruler.Contains(e.mousePosition));
                if (wheel.zoom != 0)
                {
                    beatWidth = Mathf.Clamp(beatWidth * (wheel.zoom > 0 ? .83f : 1.2f), 12, 260);
                    leftBeat = mouseBeat - (e.mousePosition.x-grid.x) / (beatWidth*ui.Scale);
                }
                else if (wheel.pan != 0) PanGimmicks(wheel.pan * span / 6);
                else trackRow += wheel.rows * 2;
                e.Use();
            }
            trackRow = Mathf.Clamp(trackRow, 0, Math.Max(0, tracks.Count - GmkRows));
            if (e.rawType == EventType.MouseUp) scrubbing = false;
            if (GUI.enabled && ((e.type == EventType.MouseDown && e.button == 0 && ruler.Contains(e.mousePosition)) ||
                (scrubbing && e.type == EventType.MouseDrag)))
            {
                scrubbing = true;
                Seek(seek, NoteStrip(span) ?? Document.Timing.TimeAtBeat(Quantize(mouseBeat)));
                GUI.FocusControl(null);
                e.Use();
            }
            if (moving != null && (e.type == EventType.MouseDrag || scroll || e.rawType == EventType.MouseUp))
            {
                bool release = e.rawType == EventType.MouseUp;
                if (!release)
                {
                    dragStarted = true;
                    UpdateDrag(mouseBeat,dragFree);
                }
                else
                {
                    moving = null;
                    eventEdges = null;
                    guide = default;
                    if (delta != 0)
                    {
                        if (duplicateDrag) DuplicatePicked(delta);
                        else Run(()=>ApplyBatch(DragFields,false));
                        display.Refresh(Gimmicks);
                    }
                    duplicateDrag = false;
                    delta = 0;
                }
                if (!scroll && e.type != EventType.Used) e.Use();
            }

            if (Tool(3,GridY-32,54,"分组",display.Grouped))
            {
                display.ToggleGroups();
                trackRow = 0;
                if (display.Grouped && picked.Count != 0) RevealPicked();
            }
            string order = display.Sorting switch
            {
                GimmickTracks.Order.Name => "名称",
                GimmickTracks.Order.Beat => "起拍",
                GimmickTracks.Order.Manual => "手动",
                _ => "原序"
            };
            if (Tool(60,GridY-32,57,order)) { display.CycleOrder(); trackRow=0; }
            if (Tool(121,GridY-32,25,"−")) ChangeRows(-4);
            if (Tool(149,GridY-32,25,"+")) ChangeRows(4);
            if (Tool(178,GridY-32,74,"全启用",display.Filtering,display.Filtering))
                display.ResetMix();
            DrawPlots(span);
            if (e.type == EventType.Repaint) NoteStrip(span);
            DrawReferences(span);
            int stride = beatWidth < 24 ? 4 : beatWidth < 48 ? 2 : 1;
            for (int tick = 0; tick <= span / stride; tick++)
            {
                double b = (Math.Ceiling(leftBeat / stride) + tick) * stride;
                if (b >= leftBeat + span) break;
                float x = GridX + (float)(b-leftBeat)*beatWidth;
                ui.PanelRect(ui.At(x, GridY-7, 1, GmkRows*RowH+7), ModernUi.Line);
                Label(b.ToString("0"), x+3, GridY-35, Math.Min(GridX+GridW-x, 70), 26, 14, ModernUi.TextDim);
            }
            if (tracks.Count == 0)
            {
                Label("按 Tab 搜索参数并添加到光标", GridX+22,GridY+10,550,34,18);
                Label("试试先添加 cam3d，再用 camrotx 让轨道后仰", GridX+22,GridY+46,590,28,15,ModernUi.TextDim);
            }
            Clip hit = null;
            bool grip = false;
            GimmickDocument.Track under = null;
            for (int i = 0; i < GmkRows && trackRow+i < tracks.Count; i++)
            {
                var row = tracks[trackRow+i];
                float y = GridY + i*RowH;
                var track = row.Track;
                if (track == null) { DrawGroup(row,y,span); continue; }
                ui.Divider(0, y, layout.TrackWidth);
                bool current = selectedClip != null && selectedClip.Name.Equals(track.Name, StringComparison.OrdinalIgnoreCase)
                    && selectedClip.Proxy == track.Proxy;
                ui.PanelRect(ui.At(0,y+1,GridX-1,RowH-1),current ? ModernUi.PanelRaised : ModernUi.Panel);
                Label("≡  "+track.Name, 7, y, track.Proxy < 0 ? GridX-116 : GridX-154, RowH, 15,
                    current ? ModernUi.Cyan : ModernUi.Text);
                if (track.Proxy >= 0) Label("P " + track.Proxy,GridX-146,y,39,RowH,13,ModernUi.TextDim);
                if (TrackControls(track,y)) return;
                bool locked = Gimmicks.Locked(track.Name,track.Proxy);
                bool dim = locked || (display.Filtering && !display.Audible(track.Name,track.Proxy));
                var plus = ui.At(GridX-28,y+(RowH-24)/2,25,24);
                if (!locked && GUI.enabled && e.type == EventType.MouseDown && e.button == 1 && plus.Contains(e.mousePosition))
                {
                    addTrack = track;
                    addBeat = Quantize(CursorBeat);
                    GUI.FocusControl(null);
                    e.Use();
                }
                if (ui.Button(plus,"+",false,false,!locked,17))
                {
                    NewClip(track.Name,Quantize(CursorBeat),track.Proxy,e.shift ? AddMode.Previous : AddMode.Auto);
                    return;
                }
                TrackHandle(track,y);
                if (ui.At(GridX,y,GridW,RowH).Contains(e.mousePosition)) under = track;
                if (!finishFrame && e.type != EventType.Repaint && e.type != EventType.MouseDown) continue;
                for (int j = track.FirstVisible((finishFrame ? Math.Min(leftBeat,frameBeat) : leftBeat)-16/beatWidth-(moving==null ? 0 : Math.Max(0,delta))); j < track.Events.Count; j++)
                {
                    var c = track.Events[j];
                    if (c.Beat >= (finishFrame ? Math.Max(leftBeat+span,frameBeat+16/beatWidth) :
                        leftBeat+span+(moving==null ? 0 : Math.Max(0,-delta)))) break;
                    double start = c.Beat, end = c.Last;
                    if (moving != null && picked.Contains(c))
                    {
                        if (duplicateDrag && e.type == EventType.Repaint)
                        {
                            float ox = Math.Max(GridX,GridX+(float)(start-leftBeat)*beatWidth);
                            float endX = Math.Min(GridX+GridW,GridX+(float)(Math.Max(start+16/beatWidth,end)-leftBeat)*beatWidth);
                            if (endX > ox) ui.PanelRect(ui.At(ox,y+3,endX-ox,RowH-6),ModernUi.PanelRaised,ModernUi.Line);
                        }
                        if (!resizeClip) start += delta;
                        end += resizeClip ? Math.Max(-c.Duration,delta) : delta;
                    }
                    float x = GridX + (float)(start-leftBeat)*beatWidth;
                    float right = Math.Max(x + 16, GridX + (float)(end-leftBeat)*beatWidth);
                    float l = Math.Max(GridX,x), r = Math.Min(GridX+GridW,right);
                    if (finishFrame && frameMoved && !locked &&
                        frameRect.Overlaps(ui.At(x,y+3,right-x,RowH-6))) framed.Add(c);
                    if (r <= l) continue;
                    Rect boxRect = ui.At(l,y+3,r-l,RowH-6);
                    bool intersect = !locked && framing && frameMoved && frameRect.Overlaps(boxRect);
                    if (finishFrame) continue;
                    bool active = intersect || (picked.Contains(c) && (!framing || additive || !frameMoved));
                    var accent = active ? ModernUi.Magenta : dim ? ModernUi.TextDim : ModernUi.Cyan;
                    ui.PanelRect(boxRect, active ? new Color(.30f,.10f,.21f) : new Color(.09f,.21f,.29f), accent);
                    if (right <= GridX+GridW && r-l >= 7) ui.PanelRect(ui.At(r-6,y+6,4,RowH-12),accent);
                    if (r-l > 45)
                        Label(c.Fields[3]+" → "+c.Fields[4]+(c.Count>1 ? " ×"+c.Count : "")+"   "+c.Fields[2],
                            l+6,y+3,r-l-13,RowH-6,14);
                    if (boxRect.Contains(e.mousePosition))
                    {
                        hit = c;
                        grip = right <= GridX+GridW && e.mousePosition.x >= boxRect.xMax - 7*ui.Scale;
                    }
                }
            }
            if (GUI.enabled && e.type == EventType.MouseDown && e.button == 1 && under != null && grid.Contains(e.mousePosition))
            {
                OpenTrackMenu(under,hit,Quantize(mouseBeat));
                return;
            }
            if (e.rawType == EventType.MouseUp) draggedTrack = null;
            if (finishFrame) FinishFrame(seek,mouseBeat);
            if (framing && frameMoved)
                ui.PanelRect(Rect.MinMaxRect(Math.Max(grid.x,frameRect.xMin),frameRect.yMin,
                    Math.Min(grid.xMax,frameRect.xMax),frameRect.yMax),new Color(.25f,.7f,1,.14f),ModernUi.Cyan);
            if (CursorBeat >= leftBeat && CursorBeat < leftBeat+span)
                ui.PanelRect(ui.At(GridX+(float)(CursorBeat-leftBeat)*beatWidth,GridY-rulerHeight,2,GmkRows*RowH+rulerHeight),ModernUi.Magenta);
            DrawGuide(rulerHeight);
            if (GUI.enabled && grid.Contains(e.mousePosition) && e.type == EventType.MouseDown && e.button == 0)
            {
                bool add = e.clickCount >= 2;
                bool extend = e.control || e.shift;
                e.Use();
                if (pendingFields) { CommitInspector(); return; }
                if (hit != null)
                {
                    if (Locked(hit)) { Report("轨道已锁定 · 右键可解锁"); return; }
                    objectsOpen=false;
                    if (extend)
                    {
                        if (!picked.Remove(hit)) picked.Add(hit);
                        SelectMany(picked);
                        return;
                    }
                    if (!picked.Contains(hit) || add) SelectClip(hit);
                    moving = hit;
                    dragStarted = false;
                    eventEdges = null;
                    duplicateDrag = e.alt;
                    resizeClip = grip && !duplicateDrag;
                    dragAnchor = mouseBeat;
                    delta = 0;
                    refreshLive = true;
                    GUI.FocusControl(null);
                }
                else if (add && under != null) NewClip(under.Name, Quantize(mouseBeat), under.Proxy);
                else
                {
                    frameBeat = mouseBeat;
                    frameStart = e.mousePosition;
                    framing = true;
                    additive = extend;
                    frameMoved = false;
                    GUI.FocusControl(null);
                }
            }
        }

        const int PageLines = 24;
        int sourcePage;
        bool mergeTyping;
        Vector2 sourceScroll;

        void DrawGmkSource()
        {
            var d = Gimmicks;
            int pages = Math.Max(1, (d.Lines.Count + PageLines - 1) / PageLines);
            int old = sourcePage;
            if (Tool(12, 50, 92, "上一页", false, sourcePage > 0)) sourcePage--;
            if (Tool(110, 50, 92, "下一页", false, sourcePage+1 < pages)) sourcePage++;
            sourcePage = Math.Clamp(sourcePage, 0, pages-1);
            if (!d.Dirty) mergeTyping = false;
            if (old != sourcePage) { mergeTyping = false; sourceScroll = Vector2.zero; }
            int first = sourcePage*PageLines;
            int start = d.Lines.Count == 0 ? d.Text.Length : d.Lines[first];
            int end = first+PageLines < d.Lines.Count ? d.Lines[first+PageLines] : d.Text.Length;
            Label($"第 {sourcePage+1} / {pages} 页     L{first+1} 起", 220,50,320,28,15);
            Label("源码修改直接进入草稿 · 保留未识别行 · Ctrl+S 保存", 550,50,640,28,15,ModernUi.TextDim);
            string page = d.Text.Substring(start,end-start);
            var style = ui.TextFieldStyle(16);
            style.alignment = TextAnchor.UpperLeft;
            style.wordWrap = false;
            var outer = ui.At(12,86,layout.Width-24,layout.Height-126);
            ui.PanelRect(outer, ModernUi.Panel, ModernUi.Line);
            var size = style.CalcSize(new GUIContent(page));
            var inner = new Rect(0,0,Math.Max(outer.width-20,size.x+70),Math.Max(outer.height-20,size.y+45));
            sourceScroll = GUI.BeginScrollView(outer,sourceScroll,inner);
            GUI.SetNextControlName("GmkSource");
            string next = GUI.TextArea(inner,page,style);
            GUI.EndScrollView();
            if (page != next)
            {
                try
                {
                    d.Change(d.Text.Remove(start,end-start).Insert(start,next),mergeTyping);
                    mergeTyping = true;
                }
                catch (InvalidOperationException ex) { Report(ex.Message); GUI.FocusControl(null); }
            }
        }
    }
}
