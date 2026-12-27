using System;
using System.Collections.Generic;
using System.Linq;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        VscChart renderedChart;
        VscEvent[] renderedNotes, tempo;
        double[] latestEnd;
        int noteCount;
        double chartEnd;
        readonly List<VscEvent> visibleNotes = new List<VscEvent>();
        double visibleStart = double.NaN, visibleEnd;
        double MaxTime { get { IndexNotes(); return Math.Max(AudioLength, chartEnd); } }

        Rect TrackPanel => ui.At(541, 156, 741, 784);
        float Hit => TrackPanel.yMax - (float)NoteFieldLayout.JudgeY * Unit(TrackPanel);
        float Factor => .24f * zoom * ui.Scale;
        float Y(double ms) => Hit - (float)(ms - Cursor) * Factor;
        double TimeAt(float y) => Cursor + (Hit - y) / Factor;
        double MouseTime(float y, bool free) => free ? Math.Round(TimeAt(y), 2) :
            Document.Snap(TimeAt(y), Divisions[division]);
        static float Unit(Rect rect) => rect.height / (float)NoteFieldLayout.FieldHeight;
        static float WorldX(Rect field, double x) => field.x + (float)(x - NoteFieldLayout.TrackLeft) * Unit(field);
        static float LaneEdge(Rect field, int column) =>
            WorldX(field, NoteFieldLayout.BaseLaneX(0) + (column - .5) * NoteFieldLayout.LaneWidth);
        static float ColumnPosition(Rect field, float x) =>
            (x - LaneEdge(field, 0)) / ((float)NoteFieldLayout.LaneWidth * Unit(field));
        static int ColumnAt(Rect field, float x) =>
            Mathf.Clamp(Mathf.FloorToInt(ColumnPosition(field, x)), 0, NoteFieldLayout.KeyLaneCount - 1);

        static int DrawLane(VscEvent note)
        {
            int span = ChartDocument.Width(note.Type);
            if (span > 2) return NoteFieldLayout.LaneCount;
            return span == 2 ? NoteFieldLayout.KeyLaneCount + note.Lane : note.Lane;
        }

        // Only the drawing index collapses exact stacks. Source lines stay intact for
        // counting, box selection and edits. The topmost line wins single clicks.
        internal static IEnumerable<VscEvent> VisualNotes(VscChart chart)
        {
            var seen = new HashSet<(double, double, int, int, int)>();
            for (int i = chart.Events.Count - 1; i >= 0; i--)
            {
                var n = chart.Events[i];
                if (ChartDocument.IsNote(n.Type) && seen.Add((n.Ms, n.End, n.Lane, n.Type, n.GroupId)))
                    yield return n;
            }
        }

        void IndexNotes()
        {
            if (renderedChart == Document.Chart) return;
            var events = Document.Chart.Events;
            noteCount = 0;
            chartEnd = 10000;
            foreach (var n in events)
            {
                if (ChartDocument.IsNote(n.Type)) noteCount++;
                chartEnd = Math.Max(chartEnd, Math.Max(n.Ms, n.End) + 5000);
            }
            tempo = events.Where(n => n.Type == 3).OrderBy(n => n.Ms).ToArray();
            renderedNotes = VisualNotes(Document.Chart).Reverse().OrderBy(n => n.Ms).ToArray();
            latestEnd = new double[renderedNotes.Length];
            double last = double.NegativeInfinity;
            for (int i = 0; i < renderedNotes.Length; i++)
            {
                var n = renderedNotes[i];
                latestEnd[i] = last = Math.Max(last, n.Type == 2 ? n.End : n.Ms);
            }
            visibleStart = double.NaN;
            renderedChart = Document.Chart;
        }

        static int CompareDepth(VscEvent a, VscEvent b)
        {
            int layer = DrawLane(a).CompareTo(DrawLane(b));
            if (layer != 0) return layer;
            int time = a.Ms.CompareTo(b.Ms);
            return time != 0 ? time : a.SourceLine.CompareTo(b.SourceLine);
        }

        List<VscEvent> RenderedNotes(Rect field)
        {
            IndexNotes();
            float pad = Unit(field) * (float)NoteFieldLayout.NoteHeight * .5f;
            double start = TimeAt(field.yMax + pad), end = TimeAt(field.y - pad);
            if (start == visibleStart && end == visibleEnd) return visibleNotes;
            visibleStart = start;
            visibleEnd = end;
            visibleNotes.Clear();
            int lo = 0, hi = latestEnd.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (latestEnd[mid] < start) lo = mid + 1;
                else hi = mid;
            }
            for (int i = lo; i < renderedNotes.Length && renderedNotes[i].Ms <= end; i++)
            {
                var n = renderedNotes[i];
                if (n.Ms >= start || n.Type == 2 && n.End >= start) visibleNotes.Add(n);
            }
            visibleNotes.Sort(CompareDepth);
            return visibleNotes;
        }

        void DrawField(Action<double> seek)
        {
            Rect panel = TrackPanel;
            float unit = Unit(panel);
            float trackWidth = (float)NoteFieldLayout.TrackWidth * unit;
            var field = new Rect(panel.center.x - trackWidth * .5f, panel.y, trackWidth, panel.height);
            ui.PanelRect(panel, new Color32(12, 15, 23, 255), ModernUi.Line);
            var overlay = skin.LaneOverlay();
            if (overlay != null)
            {
                // Crop only the transparent sides of the gameplay texture; the full height and
                // its 36-pixel judgment zone use the same scale as the note sprites.
                bool canvasTexture = overlay.rect.width >= (float)NoteFieldLayout.CanvasWidth;
                var crop = new Rect((float)(NoteFieldLayout.TrackLeft / NoteFieldLayout.CanvasWidth), 0,
                    (float)(NoteFieldLayout.TrackWidth / NoteFieldLayout.CanvasWidth), 1);
                SpriteRect(field, overlay, Color.white, canvasTexture ? crop : null);
            }
            else
            {
                for (int i = 0; i < NoteFieldLayout.KeyLaneCount; i++)
                {
                    float left = LaneEdge(field, i);
                    ui.PanelRect(new Rect(left, field.y, LaneEdge(field, i + 1) - left, field.height),
                        i < 2 ? new Color32(24, 38, 67, 255) : new Color32(66, 28, 53, 255), ModernUi.Line);
                }
            }
            var band = new Rect(field.x, Hit, field.width, field.yMax - Hit);
            var holdOverlay = skin.HoldOverlay();
            if (holdOverlay != null) SpriteRect(band, holdOverlay, Color.white);
            else ui.PanelRect(band, new Color(.03f, .04f, .08f, .85f));

            if (Event.current.type == EventType.Repaint)
            {
                Grid(field, holdOverlay == null);
                var notes = RenderedNotes(field);
                foreach (var note in notes) DrawNote(field, unit, note);
                if (selection.Count > 0)
                    foreach (var note in notes)
                        if (selection.Contains(note.SourceLine)) DrawSelection(field, note);
                var pointer = Event.current.mousePosition;
                if (field.Contains(pointer) && !box)
                {
                    if (paste || dragging.Length > 0)
                        foreach (var note in Placement(field, pointer)) DrawNote(field, unit, note, .5f);
                    else if (width > 0 && (hold.HasValue || !Pick(field, pointer).HasValue))
                        DrawNote(field, unit, Proposed(field, pointer, Event.current.alt), .52f);
                }
                if (box) ui.PanelRect(SelectionRect(mouseDown, pointer), new Color(.38f, .8f, 1f, .16f), ModernUi.Cyan);
            }
            if (Event.current.type == EventType.ScrollWheel && panel.Contains(Event.current.mousePosition))
            {
                var ev = Event.current;
                if (ev.control) NoteZoom = zoom * Mathf.Pow(1.12f, -ev.delta.y);
                else if (ev.alt) StepDivision(ev.delta.y > 0 ? -1 : 1);
                else Seek(seek, Cursor - ev.delta.y * 150 / zoom);
                ev.Use();
            }
            Pointer(field, seek);
        }

        // Unlimited-Void's default bar levels, indexed by subdivision of a measure.
        static readonly int[] BarDivisions = { 1, 4, 8, 16, 32, 48, 64 };
        static readonly Color32[] BarColors =
        {
            new Color32(255,255,255,255), new Color32(122,251,255,255),
            new Color32(139,255,102,255), new Color32(74,93,255,255),
            new Color32(246,78,255,255), new Color32(255,240,78,255), new Color32(78,234,255,255)
        };

        public static Color32 GridColor(long tick, int snap)
        {
            int meter = snap * 4;
            long offset = tick % meter;
            for (int i = 0; i < BarDivisions.Length; i++)
                if (BarDivisions[i] > meter || offset * BarDivisions[i] % meter == 0) return BarColors[i];
            return BarColors[BarColors.Length - 1];
        }

        void Grid(Rect field, bool fallbackJudge)
        {
            int snap = Divisions[division];
            long first = (long)Math.Ceiling(Document.Timing.BeatAtTime(TimeAt(field.yMax)) * snap);
            long last = (long)Math.Floor(Document.Timing.BeatAtTime(TimeAt(field.y)) * snap);
            int step = last - first > 450 ? snap : 1;
            if (step > 1) first = (long)Math.Ceiling((double)first / step) * step;
            for (long tick = first; tick <= last && (tick - first) / step < 900; tick += step)
            {
                double beat = (double)tick / snap;
                float y = Y(Document.Timing.TimeAtBeat(beat));
                bool measure = tick % (snap * 4) == 0;
                bool whole = tick % snap == 0;
                if (measure)
                {
                    // Keep the measure number and end marks visible even under a note or at the cursor.
                    Color gold = new Color32(255, 211, 84, 255);
                    float thickness = Mathf.Max(2f, Mathf.Round(ui.Px(4)));
                    float edge = Mathf.Max(1f, Mathf.Round(ui.Px(1)));
                    float top = Mathf.Round(y - thickness * .5f);
                    if (Math.Abs(y - Hit) > thickness * .5f + edge + Unit(field))
                    {
                        ui.PanelRect(new Rect(field.x, top - edge, field.width, thickness + 2 * edge),
                            new Color32(31, 21, 7, 255));
                        ui.PanelRect(new Rect(field.x, top, field.width, thickness), GridColor(tick, snap));
                    }
                    ui.PanelRect(new Rect(field.x - ui.Px(63), top, ui.Px(55), thickness), gold);
                    ui.PanelRect(new Rect(field.xMax + ui.Px(8), top, ui.Px(25), thickness), gold);
                    ui.Label($"小节 {beat / 4 + 1:0}", new Rect(field.x - ui.Px(151), y - ui.Px(15),
                        ui.Px(81), ui.Px(30)), 18, gold, true, TextAnchor.MiddleRight);
                }
                else if (Math.Abs(y - Hit) >= ui.Px(2))
                {
                    float width = Mathf.Max(1, Mathf.Round(ui.Px(whole ? 2.5f : 1.5f)));
                    ui.PanelRect(new Rect(field.x, Mathf.Round(y - width / 2), field.width, width),
                        GridColor(tick, snap));
                }
            }
            foreach (var point in Tempo)
            {
                if (point.Type != 3) continue;
                float y = Y(point.Ms);
                if (y >= field.y && y < field.yMax)
                    ui.Label($"{point.Bpm:G} BPM", new Rect(field.xMax + ui.Px(44), y - ui.Px(14),
                        ui.Px(112), ui.Px(28)), 17, ModernUi.Magenta);
            }
            if (fallbackJudge)
            {
                float left = WorldX(field, NoteFieldLayout.JudgeLineCenterX - NoteFieldLayout.JudgeLineHalfWidth);
                ui.PanelRect(new Rect(left, Hit, (float)(2 * NoteFieldLayout.JudgeLineHalfWidth) * Unit(field),
                    Unit(field)), Color.white);
            }
        }

        void DrawNote(Rect field, float u, VscEvent note, float opacity = 1)
        {
            int span = ChartDocument.Width(note.Type), col = ChartDocument.Column(note);
            if (col < 0 || col + span > NoteFieldLayout.KeyLaneCount) return;
            float y = Y(note.Ms), end = note.Type == 2 ? Y(note.End) : y;
            float h = u * (float)NoteFieldLayout.NoteHeight;
            if (Math.Min(y, end) - h / 2 > field.yMax || Math.Max(y, end) + h / 2 < field.y) return;
            float x = NoteX(field, note);

            var tint = new Color(1, 1, 1, opacity * (note.GroupId == group ? 1f : .38f));
            var baseColor = col < 2 ? ModernUi.Cyan : ModernUi.Magenta;
            baseColor.a = tint.a;
            float capWidth = (float)(span * NoteFieldLayout.LaneWidth - 1);
            Sprite image;
            if (note.Type == 2)
            {
                int side = col < 2 ? 0 : 1;
                image = skin.Chip(side);
                float bodyWidth = (image != null ? image.rect.width : capWidth) * u;
                float top = Mathf.Max(field.y, Math.Min(end, y));
                float bottom = Mathf.Min(field.yMax, Math.Max(end, y));
                if (bottom > top)
                {
                    var body = new Rect(x - bodyWidth / 2, top, bodyWidth, bottom - top);
                    var imageBody = skin.HoldBody(side);
                    if (imageBody != null) SpriteRect(body, imageBody, tint);
                    else ui.PanelRect(body, baseColor);
                }
                Cap(field, image, x, end, u, capWidth, tint, baseColor);
            }
            else if (span > 2)
            {
                int mask = WideBumper.MaskFor(note.Type, note.Lane);
                bool mine = WideBumper.IsMineType(note.Type);
                image = mine ? skin.WideMine(mask) :
                    skin.WideBumper(mask, WideBumper.IsStrictType(note.Type));
                baseColor = mine ? new Color(.95f, .1f, .16f, .95f * tint.a) :
                    PlayfieldView.WideBumperColor(mask, tint.a);
                if (image != null) x += (image.rect.width * .5f - image.pivot.x) * u;
            }
            else if (span == 2)
            {
                int set = note.Type == 8 ? 1 : note.Type == 7 ? 2 : 0;
                image = skin.Bumper(set, col);
                baseColor = PlayfieldView.BumperColor(col);
                baseColor.a = tint.a;
                if (image != null) x += PlayfieldView.BumperSpriteCenterOffset(image, set) * u;
            }
            else
            {
                image = note.Type == 6 ? skin.Mine() : skin.Chip(col < 2 ? 0 : 1);
                if (note.Type == 6) baseColor = new Color(.95f, .1f, .16f, tint.a);
            }

            Cap(field, image, x, y, u, capWidth, tint, baseColor);
        }

        static float NoteX(Rect field, VscEvent note)
        {
            int span = ChartDocument.Width(note.Type);
            if (span <= 2)
            {
                int lane = DrawLane(note);
                // The editor chip artwork on the second and fourth key lanes needs a one-pixel
                // correction. Hold caps and the gameplay anchors retain their own placement.
                double chipOffset = note.Type == 0 && (lane == 1 || lane == 3) ? -0.01 : 0;
                return WorldX(field, NoteFieldLayout.BaseLaneX(lane) + chipOffset);
            }
            int mask = WideBumper.MaskFor(note.Type, note.Lane);
            return WorldX(field, NoteFieldLayout.BaseLaneX(WideBumper.First(mask)) + WideBumper.CenterOffset(mask));
        }

        void DrawSelection(Rect field, VscEvent note)
        {
            float y = Y(note.Ms);
            float height = Unit(field) * (float)NoteFieldLayout.NoteHeight;
            if (y - height / 2 < field.y || y + height / 2 > field.yMax) return;
            int left = ChartDocument.Column(note);
            float x = LaneEdge(field, left);
            float end = LaneEdge(field, left + ChartDocument.Width(note.Type));
            ui.DrawBorder(new Rect(x, y - height / 2, end - x, height), ModernUi.Cyan, 2);
        }

        void Cap(Rect field, Sprite image, float x, float y, float u, float fallback, Color tint, Color color)
        {
            float w = (image != null ? image.rect.width : fallback) * u;
            float h = (image != null ? image.rect.height : 7f) * u;
            float top = y - h / 2;
            float lo = Mathf.Max(top, field.y), hi = Mathf.Min(top + h, field.yMax);
            if (hi <= lo) return;
            var dest = new Rect(x - w / 2, lo, w, hi - lo);
            if (image != null) SpriteRect(dest, image, tint, new Rect(0, 1 - (hi - top) / h, 1, (hi - lo) / h));
            else ui.PanelRect(dest, color);
        }

        static void SpriteRect(Rect dest, Sprite image, Color color, Rect? crop = null)
        {
            Rect a = image.textureRect, c = crop ?? new Rect(0, 0, 1, 1);
            var uv = new Rect((a.x + c.x * a.width) / image.texture.width,
                (a.y + c.y * a.height) / image.texture.height,
                a.width * c.width / image.texture.width, a.height * c.height / image.texture.height);
            GUI.color = color;
            GUI.DrawTextureWithTexCoords(dest, image.texture, uv);
            GUI.color = Color.white;
        }

        void Pointer(Rect field, Action<double> seek)
        {
            var ev = Event.current;
            var point = ev.mousePosition;
            bool inside = field.Contains(point);
            if (ev.type == EventType.MouseDown && inside)
            {
                GUI.FocusControl(null);
                var picked = Pick(field, point);
                if (ev.button == 2) Seek(seek, MouseTime(point.y, ev.alt));
                else if (ev.button == 1)
                {
                    if (hold.HasValue || paste) { hold = null; paste = false; }
                    else if (picked.HasValue) Change(new[] { picked.Value.SourceLine }, Array.Empty<VscEvent>());
                }
                else if (ev.button == 0)
                {
                    mouseDown = point;
                    if (paste) { Change(Array.Empty<int>(), Placement(field, point)); paste = false; }
                    else if (hold.HasValue) Place(field, point, ev.alt);
                    else if (picked.HasValue)
                    {
                        int line = picked.Value.SourceLine;
                        if (ev.control)
                        {
                            if (!selection.Add(line)) selection.Remove(line);
                        }
                        else
                        {
                            if (!selection.Contains(line)) { selection.Clear(); selection.Add(line); }
                            dragging = Selected();
                            dragTime = MouseTime(point.y, ev.alt);
                            dragColumn = ColumnAt(field, point.x);
                        }
                    }
                    else if (width == 0 || ev.control)
                    {
                        box = true;
                        if (!ev.control) selection.Clear();
                    }
                    else Place(field, point, ev.alt);
                }
                ev.Use();
            }
            else if (ev.type == EventType.MouseUp && ev.button == 0 && (box || dragging.Length > 0))
            {
                if (box)
                {
                    Rect rect = SelectionRect(mouseDown, point);
                    foreach (var note in Document.Chart.Events)
                    {
                        if (!ChartDocument.IsNote(note.Type) || note.GroupId != group) continue;
                        float x = NoteX(field, note);
                        if (rect.Contains(new Vector2(x, Y(note.Ms)))) selection.Add(note.SourceLine);
                    }
                }
                else if (inside && Vector2.Distance(mouseDown, point) >= ui.Px(4))
                    Change(selection, Placement(field, point));
                box = false;
                dragging = Array.Empty<VscEvent>();
                ev.Use();
            }
        }

        static Rect SelectionRect(Vector2 a, Vector2 b) => Rect.MinMaxRect(Math.Min(a.x, b.x), Math.Min(a.y, b.y),
            Math.Max(a.x, b.x), Math.Max(a.y, b.y));

        VscEvent? Pick(Rect field, Vector2 point)
        {
            var notes = RenderedNotes(field);
            float halfHeight = Unit(field) * (float)NoteFieldLayout.NoteHeight * .5f;
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                var note = notes[i];
                if (note.GroupId != group) continue;
                int col = ChartDocument.Column(note), span = ChartDocument.Width(note.Type);
                if (col < 0 || col + span > NoteFieldLayout.KeyLaneCount) continue;
                float lo = LaneEdge(field, col), hi = LaneEdge(field, col + span);
                float y = Y(note.Ms);
                float end = note.Type == 2 ? Y(note.End) : y;
                if (point.x < lo || point.x > hi || point.y < Math.Min(y, end) - halfHeight ||
                    point.y > Math.Max(y, end) + halfHeight) continue;
                return note;
            }
            return null;
        }

        VscEvent Proposed(Rect field, Vector2 point, bool free)
        {
            double ms = MouseTime(point.y, free);
            if (hold.HasValue)
            {
                var start = hold.Value;
                start.End = Math.Max(start.Ms, ms);
                start.Ms = Math.Min(start.Ms, ms);
                return start;
            }

            int type = kind == 3 ? 2 : width == 1 ? (kind == 1 ? 6 : 0)
                : width == 2 ? (kind == 1 ? 7 : kind == 2 ? 8 : 1)
                : (kind == 1 ? 13 : kind == 2 ? 11 : 9) + width - 3;
            float column = ColumnPosition(field, point.x) - width * .5f;
            int left = Mathf.Clamp(Mathf.RoundToInt(column), 0, NoteFieldLayout.KeyLaneCount - width);
            return new VscEvent { Ms = ms, End = ms, GroupId = group, Type = type, Lane = ChartDocument.Lane(type, left) };
        }

        void Place(Rect field, Vector2 point, bool free)
        {
            var note = Proposed(field, point, free);
            if (kind == 3 && !hold.HasValue) { hold = note; return; }
            if (note.Type == 2 && note.End <= note.Ms) return;
            Change(Array.Empty<int>(), new[] { note });
            hold = null;
        }

        VscEvent[] Selected() => Document.Chart.Events.Where(e => selection.Contains(e.SourceLine)).ToArray();

        IEnumerable<VscEvent> Placement(Rect field, Vector2 point)
        {
            var source = paste ? clipboard : dragging;
            if (source.Length == 0) yield break;
            int left = source.Min(ChartDocument.Column);
            int right = source.Max(e => ChartDocument.Column(e) + ChartDocument.Width(e.Type));
            int move = Math.Clamp(ColumnAt(field, point.x) - (paste ? left : dragColumn), -left,
                NoteFieldLayout.KeyLaneCount - right);
            double delta = MouseTime(point.y, Event.current.alt) - (paste ? source.Min(e => e.Ms) : dragTime);
            foreach (var item in source)
            {
                var note = item;
                note.Ms += delta;
                if (note.Type == 2) note.End += delta;
                note.Lane = ChartDocument.Lane(note.Type, ChartDocument.Column(item) + move);
                if (paste) { note.SourceLine = 0; note.GroupId = group; }
                yield return note;
            }
        }

        void Change(IReadOnlyCollection<int> remove, IEnumerable<VscEvent> notes)
        {
            Run(() => Document.ChangeNotes(remove, notes));
            selection.Clear();
        }

        void History(bool redo)
        {
            if (redo) Document.Redo();
            else Document.Undo();
            Group(Document.Chart.GroupOrNull(group) == null ? 0 : group);
            bpmIndex = 0;
            ReadBpm();
        }

        void SetWidth(int value)
        {
            width = width == value ? 0 : value;
            if (width == 1 && kind == 2 || width != 1 && kind == 3) kind = 0;
            hold = null;
            paste = false;
        }

        void SetKind(int value)
        {
            kind = kind == value ? 0 : value;
            if (kind == 2 && width < 2) width = 2;
            if (kind == 3 || kind == 1 && width == 0) width = 1;
            hold = null;
            paste = false;
        }

        void StepDivision(int step) => division = Mathf.Clamp(division + step, 0, Divisions.Length - 1);
        void Seek(Action<double> seek, double value) => seek(Math.Clamp(value, -3000, MaxTime));

        void Keys(Action back, Action save, Action audio, Action<double> seek)
        {
            var ev = Event.current;
            if (ev.type != EventType.KeyDown) return;
            if (ev.control && ev.keyCode == KeyCode.S) { save(); ev.Use(); return; }
            if (!string.IsNullOrEmpty(GUI.GetNameOfFocusedControl())) return;
            if (ev.control)
            {
                switch (ev.keyCode)
                {
                    case KeyCode.Z: History(false); break;
                    case KeyCode.Y: History(true); break;
                    case KeyCode.C:
                    case KeyCode.X:
                        clipboard = Selected();
                        if (ev.keyCode == KeyCode.X) Change(selection, Array.Empty<VscEvent>());
                        break;
                    case KeyCode.V: paste = clipboard.Length > 0; hold = null; break;
                    case KeyCode.R: ReadBpm(); Report("已刷新编辑视图"); break;
                    default: return;
                }
            }
            else
            {
                switch (ev.keyCode)
                {
                    case KeyCode.Alpha1: SetWidth(1); break;
                    case KeyCode.Alpha2: SetWidth(2); break;
                    case KeyCode.Alpha3: SetWidth(3); break;
                    case KeyCode.Alpha4: SetWidth(4); break;
                    case KeyCode.Q: SetKind(2); break;
                    case KeyCode.W: SetKind(1); break;
                    case KeyCode.E: SetKind(3); break;
                    case KeyCode.Space: audio(); break;
                    case KeyCode.P: tab = tab == 0 ? 1 : 0; break;
                    case KeyCode.Tab: tab = (tab + 1) % 3; break;
                    case KeyCode.Delete: Change(selection, Array.Empty<VscEvent>()); break;
                    case KeyCode.UpArrow:
                    case KeyCode.DownArrow:
                        double beat = Document.Timing.BeatAtTime(Cursor) * Divisions[division];
                        beat = ev.keyCode == KeyCode.UpArrow ? Math.Floor(beat + 1e-7) + 1 : Math.Ceiling(beat - 1e-7) - 1;
                        Seek(seek, Document.Timing.TimeAtBeat(beat / Divisions[division]));
                        break;
                    case KeyCode.Escape:
                        if (paste || hold.HasValue) { paste = false; hold = null; }
                        else back();
                        break;
                    default: return;
                }
            }
            ev.Use();
        }
    }
}
