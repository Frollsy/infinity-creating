using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace InfinityCreating
{
    /// <summary>Editable source text. Untouched rows, comments and sidecars survive a save.</summary>
    public sealed class ChartDocument
    {
        const int HistoryLimit = 80;
        readonly List<string> undo = new List<string>();
        readonly List<string> redo = new List<string>();
        readonly string storage;
        string savedText;

        public string Path { get; }
        public string Text { get; private set; }
        public VscChart Chart { get; private set; }
        public VsmTimeline Timing { get; private set; }
        public bool Dirty => Text != savedText;
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        public double InitialBpm { get; }
        public string DraftPath => System.IO.Path.Combine(storage, "drafts",
            Hash(Path.ToUpperInvariant() + "\n" + savedText) + ".txt");

        public ChartDocument(string path, double initialBpm, string storage)
        {
            Path = System.IO.Path.GetFullPath(path);
            this.storage = storage;
            InitialBpm = initialBpm;
            savedText = Read(Path);
            Set(File.Exists(DraftPath) ? Read(DraftPath) : savedText);
            if (Dirty) undo.Add(savedText);
        }

        public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        public static bool TryNumber(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            double.IsFinite(value);

        static string Read(string path) => Encoding.UTF8.GetString(File.ReadAllBytes(path));

        void Set(string text)
        {
            Text = text;
            Chart = VscParser.Parse(text);
            Chart.Path = Path;
            Timing = VsmTimeline.Empty(Chart, InitialBpm);
        }

        public static bool IsNote(int type) => type == 0 || type == 1 || type == 2 || (type >= 6 && type <= 14);
        public static int Width(int type) => Play.WideBumper.IsWideType(type)
            ? Play.WideBumper.Count(Play.WideBumper.MaskFor(type, 0)) : type == 1 || type == 7 || type == 8 ? 2 : 1;

        public static int Column(VscEvent note) => Play.WideBumper.IsWideType(note.Type)
            ? Play.WideBumper.First(Play.WideBumper.MaskFor(note.Type, note.Lane)) : note.Lane;

        public static int Lane(int type, int column) => Width(type) == 3 && column == 1 ? 3 : column;

        public double Snap(double ms, int division) =>
            Timing.TimeAtBeat(Math.Round(Timing.BeatAtTime(ms) * division) / division);

        public void ChangeNotes(IReadOnlyCollection<int> remove, IEnumerable<VscEvent> additions)
        {
            var lines = Split();
            // Remove in reverse so references always point to the original source.
            var targets = additions.ToList();
            var removeSet = new HashSet<int>(remove);
            var retained = Chart.Events.Where(note => !removeSet.Contains(note.SourceLine) && IsNote(note.Type))
                .Select(note => (note.GroupId, note.Type, note.Lane, note.Ms)).ToHashSet();
            if (targets.Any(note => removeSet.Contains(note.SourceLine)) &&
                targets.Any(note => retained.Contains((note.GroupId, note.Type, note.Lane, note.Ms))))
                throw new InvalidOperationException("目标位置已有相同音符。");
            // Dragged notes retain their original payload and comment when they stay in the group.
            for (int i = 0; i < targets.Count; i++)
            {
                var note = targets[i];
                if (!removeSet.Contains(note.SourceLine)) continue;
                var before = Chart.Events.FirstOrDefault(e => e.SourceLine == note.SourceLine);
                if (before.GroupId != note.GroupId) continue;
                retained.Add((note.GroupId, note.Type, note.Lane, note.Ms));
                string line = lines[note.SourceLine - 1];
                lines[note.SourceLine - 1] = RewriteNote(line, note);
                removeSet.Remove(note.SourceLine);
                targets.RemoveAt(i--);
            }
            foreach (int line in removeSet.OrderByDescending(line => line)) lines.RemoveAt(line - 1);
            foreach (var notes in targets.GroupBy(note => note.GroupId))
            {
                var rows = notes.Where(note => retained.Add((note.GroupId, note.Type, note.Lane, note.Ms)))
                    .Select(FormatNote).ToArray();
                Insert(lines, notes.Key, rows);
            }
            Commit(lines);
        }

        public void PutBpm(double ms, double bpm, int replaceLine)
        {
            var lines = Split();
            if (replaceLine == 0)
                replaceLine = Chart.Events.LastOrDefault(e => e.Type == 3 && e.Ms == ms).SourceLine;
            if (replaceLine == 0)
            {
                Insert(lines, 0, new[] { $"{Number(ms)},3,0,b:{Number(bpm)}|t:{Number(ms)}|v:undefined|s:undefined" });
            }
            else
            {
                string line = lines[replaceLine - 1];
                var fields = Payload(line).Split(',');
                var parameters = (fields.Length > 3 ? fields[3] : "").Split('|').ToList();
                parameters.RemoveAll(p => p.TrimStart().StartsWith("b:", StringComparison.OrdinalIgnoreCase) ||
                    p.TrimStart().StartsWith("t:", StringComparison.OrdinalIgnoreCase) || p.Length == 0);
                parameters.Insert(0, "t:" + Number(ms));
                parameters.Insert(0, "b:" + Number(bpm));
                Array.Resize(ref fields, Math.Max(fields.Length, 4));
                fields[0] = Number(ms);
                fields[3] = string.Join("|", parameters);
                lines[replaceLine - 1] = WithComment(string.Join(",", fields), line);
            }
            Commit(lines);
        }

        public void RemoveBpm(int line)
        {
            if (line <= 0) return;
            var lines = Split();
            lines.RemoveAt(line - 1);
            Commit(lines);
        }

        public int AddGroup()
        {
            for (int id = 1; id <= 99; id++)
            {
                if (Chart.GroupOrNull(id) != null) continue;
                var lines = Split();
                Insert(lines, 0, new[] { $"timinggroup(id={id}, speed=1){{", "}" });
                Commit(lines);
                return id;
            }
            throw new InvalidOperationException("时间组编号已用完。");
        }

        public void PutGroup(int id, double speed, double? density, bool noInput)
        {
            var group = Chart.GroupOrNull(id);
            if (group == null || id == 0) return;
            var lines = Split();
            string attributes = $"id={id}, speed={Number(speed)}";
            if (density.HasValue) attributes += ", density=" + Number(density.Value);
            if (noInput) attributes += ", noinput";
            string original = lines[group.Line - 1];
            string header = Payload(original);
            int open = header.IndexOf('('), close = header.LastIndexOf(')');
            if (open >= 0 && close > open)
            {
                foreach (string raw in header.Substring(open + 1, close - open - 1).Split(','))
                {
                    string key = raw.Split('=')[0].Trim().ToLowerInvariant();
                    if (key == "" || key == "id" || key == "speed" || key == "density" ||
                        key == "noinput" || key == "noinoput") continue;
                    attributes += ", " + raw.Trim();
                }
            }
            lines[group.Line - 1] = WithComment($"timinggroup({attributes}){{", original);
            Commit(lines);
        }

        public void PutDensity(int id, double ms, double? bpm)
        {
            if (id == 0) return;
            var lines = Split();
            int index = GroupEnd(lines, id);
            int first = Chart.GroupOrNull(id).Line;
            for (int i = first; i < index; i++)
            {
                string payload = Payload(lines[i]).Trim();
                int separator = payload.IndexOf(',');
                if (!payload.StartsWith("density(", StringComparison.OrdinalIgnoreCase) ||
                    separator <= "density(".Length) continue;
                if (!TryNumber(payload.Substring("density(".Length, separator - "density(".Length), out double time) ||
                    time != ms) continue;
                if (bpm.HasValue)
                    lines[i] = WithComment($"  density({Number(ms)},{Number(bpm.Value)})", lines[i]);
                else
                    lines.RemoveAt(i);
                Commit(lines);
                return;
            }
            if (!bpm.HasValue) return;
            lines.Insert(index, $"  density({Number(ms)},{Number(bpm.Value)})");
            Commit(lines);
        }

        static string FormatNote(VscEvent note)
        {
            string row = $"{Number(note.Ms)},{note.Type},{note.Lane}";
            return note.Type == 2 ? row + "," + Number(note.End) : row;
        }

        static string RewriteNote(string original, VscEvent note)
        {
            string[] fields = Payload(original).Split(',');
            Array.Resize(ref fields, Math.Max(fields.Length, note.Type == 2 ? 4 : 3));
            string prefix = fields[0].Substring(0, fields[0].Length - fields[0].TrimStart().Length);
            fields[0] = prefix + Number(note.Ms);
            fields[1] = note.Type.ToString(CultureInfo.InvariantCulture);
            fields[2] = note.Lane.ToString(CultureInfo.InvariantCulture);
            if (note.Type == 2) fields[3] = Number(note.End);
            return WithComment(string.Join(",", fields), original);
        }

        List<string> Split() => Text.TrimStart('\uFEFF').Replace("\r\n", "\n").Split('\n').ToList();

        static string Payload(string row)
        {
            int start = row.IndexOf("//", StringComparison.Ordinal);
            return start < 0 ? row : row.Substring(0, start);
        }

        static string WithComment(string payload, string original)
        {
            int start = original.IndexOf("//", StringComparison.Ordinal);
            return start < 0 ? payload : payload.TrimEnd() + " " + original.Substring(start);
        }

        void Insert(List<string> lines, int group, IReadOnlyCollection<string> rows)
        {
            if (rows.Count == 0) return;
            if (group == 0)
            {
                int last = lines.Count;
                if (last > 0 && lines[last - 1].Length == 0) last--;
                lines.InsertRange(last, rows);
                return;
            }
            lines.InsertRange(GroupEnd(lines, group), rows.Select(row => "  " + row));
        }

        int GroupEnd(List<string> lines, int group)
        {
            // Reparse the edited text because earlier deletions may have shifted the block.
            var block = VscParser.Parse(string.Join("\n", lines)).GroupOrNull(group);
            if (block == null) throw new InvalidOperationException("找不到时间组 " + group);
            for (int i = block.Line; i < lines.Count; i++)
            {
                string line = Payload(lines[i]).Trim();
                if (line == "}" || line == "};") return i;
            }
            throw new InvalidOperationException("请先闭合时间组 " + group);
        }

        void Commit(List<string> lines)
        {
            string next = (Chart.HasBom ? "\uFEFF" : "") + string.Join(Chart.HasCrlf ? "\r\n" : "\n", lines);
            if (next == Text) return;
            undo.Add(Text);
            if (undo.Count > HistoryLimit) undo.RemoveAt(0);
            redo.Clear();
            Set(next);
        }

        public void Undo() => Restore(undo, redo);
        public void Redo() => Restore(redo, undo);

        void Restore(List<string> from, List<string> to)
        {
            if (from.Count == 0) return;
            to.Add(Text);
            Set(from[from.Count - 1]);
            from.RemoveAt(from.Count - 1);
        }

        public void WriteDraft()
        {
            string path = DraftPath;
            if (Dirty) WriteAtomic(path, Text);
            else if (File.Exists(path)) File.Delete(path);
        }

        public void Save()
        {
            if (!Dirty) return;
            if (Read(Path) != savedText)
                throw new IOException("磁盘上的谱面已经变化。当前修改已留在草稿中。");
            string draft = DraftPath;
            string backup = System.IO.Path.Combine(storage, "backups", Hash(Path.ToUpperInvariant()),
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture) + ".txt");
            WriteAtomic(backup, savedText);
            WriteAtomic(Path, Text);
            savedText = Text;
            if (File.Exists(draft)) File.Delete(draft);
        }

        internal static string Hash(string text)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        public static void WriteAtomic(string path, string text)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
