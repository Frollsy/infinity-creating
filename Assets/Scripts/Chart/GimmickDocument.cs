using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace InfinityCreating
{
    // Offsets refer to one source revision. Never serialize the expanded runtime events.
    public sealed class GimmickDocument
    {
        public sealed class Clip
        {
            internal object RevisionToken;
            public int Start, Length, Line, Count, Proxy;
            public double Beat, Duration, Step, End;
            public string[] Fields;
            public double Last => Beat + (Count - 1) * Step + Duration;
            public string Name => Fields[5];

            public string[] At(double beat)
            {
                var copy = (string[])Fields.Clone();
                var range = copy[0].Split(':');
                range[0] = ChartDocument.Number(beat);
                if (range.Length > 1 && range[1].Trim().Length > 0)
                    range[1] = ChartDocument.Number(End + (beat - Beat));
                string moved = string.Join(":", range).Replace("(", "").Replace(")", "");
                copy[0] = Fields[0].StartsWith("(") ? "(" + moved + ")" : moved;
                return copy;
            }
        }

        public sealed class Track
        {
            public readonly string Name;
            public readonly int Proxy;
            public readonly List<Clip> Events = new List<Clip>();
            double[] ends;

            public Track(Clip c) { Name = c.Name; Proxy = c.Proxy; }
            internal void Index()
            {
                Events.Sort((a,b) => a.Beat == b.Beat ? a.Line.CompareTo(b.Line) : a.Beat.CompareTo(b.Beat));
                ends = new double[Events.Count];
                for (int i = 0; i < ends.Length; i++)
                    ends[i] = i == 0 ? Events[i].Last : Math.Max(Events[i].Last, ends[i-1]);
            }
            public int FirstVisible(double beat)
            {
                int lo = 0, hi = ends.Length;
                while (lo < hi)
                {
                    int m = (lo + hi) / 2;
                    if (ends[m] < beat) lo = m + 1;
                    else hi = m;
                }
                return lo;
            }
        }

        const string Header = "!obj:obj_custom_gimmick\n";
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        readonly List<(string text,CanvasFiles files)> undo = new(), redo = new();
        public CanvasFiles Assets { get; private set; }
        readonly string storage, chartPath;
        string original, newline;
        bool endsInMpf;
        public readonly List<Track> Tracks = new List<Track>();
        public readonly List<int> Lines = new List<int>();
        public string Target { get; }
        public string Source { get; private set; }
        public string Text { get; private set; }
        public int Revision { get; private set; }
        public int Unparsed { get; private set; }
        public bool Shared => Source != null && !string.Equals(Source, Target, StringComparison.OrdinalIgnoreCase);
        public bool VsmDirty => Text != (original ?? Header);
        public bool Dirty => VsmDirty || Assets.Dirty;
        public bool CanUndo => undo.Count != 0;
        public bool CanRedo => redo.Count != 0;
        public string DraftPath { get; private set; }

        public GimmickDocument(string chartPath, string storage)
        {
            this.storage = storage;
            this.chartPath = Path.GetFullPath(chartPath);
            Target = Path.ChangeExtension(this.chartPath, ".vsm");
            Source = ChartLibrary.FindGimmickPath(this.chartPath);
            original = Source == null ? null : Read(Source);
            DraftPath = GetDraftPath();
            Set(File.Exists(DraftPath) ? Read(DraftPath) : original ?? Header);
            var initial=new CanvasFiles(this.chartPath,storage);
            Assets=initial.Restore();
            if (Dirty) undo.Add((original ?? Header,initial));
        }

        static string Read(string path) => Utf8.GetString(File.ReadAllBytes(path));
        string GetDraftPath() => Path.Combine(storage, "drafts",
            ChartDocument.Hash(Target.ToUpperInvariant() + "\n" + Source + "\n" + original) + ".vsm");

        static readonly char[] Invalid = { ',', '\r', '\n' };

        internal static Clip Parse(string[] f)
        {
            if (f.Length != 7 || f.Any(v => string.IsNullOrWhiteSpace(v) ||
                v.IndexOfAny(Invalid) >= 0 || v.Contains("//")) ||
                f[5].StartsWith("!") || f[5].StartsWith("\uFEFF", StringComparison.Ordinal) ||
                !VsmTimeline.TryBeatRange(f[0], out double beat, out double end, out double step, out int count) ||
                !ChartDocument.TryNumber(f[1], out double duration) || duration < 0 ||
                !VsmTimeline.TryEndpoint(f[3], out _) || !VsmTimeline.TryEndpoint(f[4], out _) ||
                !int.TryParse(f[6], out int proxy) || proxy < -1 || !double.IsFinite(end + duration))
                return null;
            return new Clip { Fields = f, Beat = beat, End = end, Step = step, Count = count,
                Duration = duration, Proxy = proxy };
        }

        readonly HashSet<(string,int)> locks = new();
        public bool Locked(string name, int proxy) => locks.Contains((name.ToLowerInvariant(),proxy));
        public void Lock(string name, int proxy, bool state)
        {
            var key = (name.ToLowerInvariant(),proxy);
            if (state) locks.Add(key);
            else locks.Remove(key);
        }
        public void UnlockAll() => locks.Clear();
        public int LockCount => locks.Count;

        object revisionToken;
        void Set(string value)
        {
            // Parse into temporary lists so a rejected source edit or undo leaves every clip valid.
            var token = new object();
            var tracks = new List<Track>();
            var lines = new List<int>(Lines.Count);
            bool mpf = false;
            int unparsed = 0;
            var byTrack = new Dictionary<(string,int),Track>();
            for (int i = value.StartsWith("\uFEFF", StringComparison.Ordinal) ? 1 : 0; i < value.Length;)
            {
                int start = i;
                lines.Add(start);
                while (i < value.Length && value[i] != '\r' && value[i] != '\n') i++;
                int length = i - start;
                if (i < value.Length && value[i++] == '\r' && i < value.Length && value[i] == '\n') i++;
                string body = value.Substring(start, length);
                int comment = body.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) body = body.Substring(0, comment);
                string row = body.Trim();
                if (row.Length == 0 || "!#;".IndexOf(row[0]) >= 0) continue;
                if (row.Equals("mpf", StringComparison.OrdinalIgnoreCase)) { mpf = true; continue; }
                if (row.Equals("mods", StringComparison.OrdinalIgnoreCase)) { mpf = false; continue; }
                if (mpf) continue;
                var clip = Parse(row.Split(',').Select(s => s.Trim()).ToArray());
                if (clip == null) { unparsed++; continue; }
                clip.RevisionToken = token;
                clip.Start = start;
                clip.Length = body.Length;
                clip.Line = lines.Count;
                var key = (clip.Name.ToLowerInvariant(), clip.Proxy);
                if (!byTrack.TryGetValue(key, out var track))
                {
                    track = new Track(clip);
                    byTrack.Add(key, track);
                    tracks.Add(track);
                }
                track.Events.Add(clip);
            }
            foreach (var track in tracks) track.Index();
            if (locks.Count > 0)
            {
                foreach (var old in Tracks)
                {
                    if (!Locked(old.Name,old.Proxy)) continue;
                    if (!byTrack.TryGetValue((old.Name.ToLowerInvariant(),old.Proxy),out var next)
                        || old.Events.Count != next.Events.Count)
                        throw new InvalidOperationException("轨道已锁定 · " + old.Name);
                    for (int i=0; i<old.Events.Count; i++)
                        if (!old.Events[i].Fields.SequenceEqual(next.Events[i].Fields))
                            throw new InvalidOperationException("轨道已锁定 · " + old.Name);
                }
            }
            revisionToken = token;
            Text = value;
            Revision++;
            Tracks.Clear();
            Tracks.AddRange(tracks);
            Lines.Clear();
            Lines.AddRange(lines);
            endsInMpf = mpf;
            Unparsed = unparsed;
            newline = value.Contains("\r\n") ? "\r\n" : value.Contains("\r") ? "\r" : "\n";
        }

        // A transient inspector edit must never enter undo history, autosave or test play.
        public string PreviewText(Clip clip, string[] fields)
        {
            var trimmed = fields.Select(v => v.Trim()).ToArray();
            if (Parse(trimmed) == null) return null;
            return Text.Remove(clip.Start, clip.Length).Insert(clip.Start, string.Join(",", trimmed));
        }

        static string[] Validate(string[] fields)
        {
            var f = fields.Select(v => v.Trim()).ToArray();
            if (Parse(f) == null)
                throw new FormatException("检查拍数、时长、起止值（数字或 _）和目标（-1 或 Proxy 编号）。");
            return f;
        }

        // Produce one source revision in file order. A null transform deletes the selected rows.
        // Validate everything before Change so a bad field cannot leave a partial edit.
        public string EditedText(IEnumerable<Clip> clips, Func<Clip,string[]> transform)
        {
            var text = new StringBuilder(Text.Length);
            int cursor = 0;
            foreach (var clip in clips.OrderBy(c => c.Start))
            {
                if (clip.RevisionToken != revisionToken || clip.Start < cursor)
                    throw new InvalidOperationException("片段已失效或重复，请重新选择。");
                text.Append(Text,cursor,clip.Start-cursor);
                cursor = clip.Start + clip.Length;
                var replacement = transform?.Invoke(clip);
                if (replacement == null)
                {
                    // Keep an inline comment on its own line.
                    if (cursor == Text.Length || Text[cursor] != '/')
                        cursor = clip.Line == Lines.Count ? Text.Length : Lines[clip.Line];
                    continue;
                }
                var fields = Validate(replacement);
                string[] parts = Text.Substring(clip.Start,clip.Length).Split(',');
                for (int i = 0; i < fields.Length; i++)
                {
                    if (clip.Fields[i] == fields[i]) continue;
                    string old = parts[i];
                    parts[i] = old.Substring(0,old.Length-old.TrimStart().Length)
                        + fields[i] + old.Substring(old.TrimEnd().Length);
                }
                text.Append(string.Join(",",parts));
            }
            return text.Append(Text,cursor,Text.Length-cursor).ToString();
        }

        public Clip[] Edit(IEnumerable<Clip> clips, Func<Clip,string[]> transform)
        {
            var selected = clips.ToArray();
            Change(EditedText(selected,transform == null ? null :
                c=>transform(c) ?? throw new FormatException("片段字段缺失。")));
            if (transform == null) return Array.Empty<Clip>();
            var lines = new HashSet<int>(selected.Select(c=>c.Line));
            return Tracks.SelectMany(t=>t.Events).Where(c=>lines.Contains(c.Line)).OrderBy(c=>c.Line).ToArray();
        }

        // Expand in place so equal-beat writes retain their source precedence.
        public Clip[] SplitLoop(Clip clip)
        {
            if (clip.RevisionToken != revisionToken || clip.Count < 2)
                throw new InvalidOperationException("请选择一个包含多次事件的循环。");
            string row = Text.Substring(clip.Start,clip.Length);
            int left = row.Length - row.TrimStart().Length;
            string indent = row.Substring(0,left);
            string tail = row.Substring(left+clip.Fields[0].Length);
            var result = new StringBuilder(Text.Length);
            result.Append(Text,0,clip.Start);
            for (int i=0;i<clip.Count;i++)
            {
                double beat = clip.Beat+i*clip.Step;
                if (!double.IsFinite(beat)) throw new FormatException("循环拍数超出范围。");
                if (i>0) result.Append(newline);
                result.Append(indent).Append(ChartDocument.Number(beat)).Append(tail);
            }
            int after = clip.Start+clip.Length;
            result.Append(Text,after,Text.Length-after);
            Change(result.ToString());
            return Tracks.SelectMany(t=>t.Events).Where(c=>c.Line>=clip.Line && c.Line<clip.Line+clip.Count)
                .OrderBy(c=>c.Line).ToArray();
        }

        public Clip MergeLoop(IEnumerable<Clip> clips)
        {
            var rows = clips.OrderBy(c=>c.Start).ToArray();
            if (rows.Length < 2 || rows.Length > 100000 || rows.Any(c=>c.RevisionToken != revisionToken))
                throw new InvalidOperationException("请选择 2 至 100000 个有效片段。");
            var first = rows[0];
            if (rows.Any(c=>c.Count != 1 || !c.Fields.Skip(1).SequenceEqual(first.Fields.Skip(1))))
                throw new InvalidOperationException("合并需要同轨、时长、缓动、起止值和目标一致的单次事件。");
            // Crossing another write on this track can change inheritance or same-beat precedence.
            var track = Tracks.First(t=>t.Events.Contains(first));
            if (track.Events.Count(c=>c.Start>=first.Start && c.Start<=rows.Last().Start) != rows.Length)
                throw new InvalidOperationException("中间有未选中的同轨事件，无法安全合并。");
            var ordered = rows.OrderBy(c=>c.Beat).ToArray();
            double start = ordered[0].Beat, end = ordered.Last().Beat;
            double step = (end-start)/(rows.Length-1);
            for (int i=1;i<ordered.Length;i++)
                if (ordered[i].Beat <= ordered[i-1].Beat || Math.Abs(ordered[i].Beat-(start+i*step))>1e-9)
                    throw new InvalidOperationException("合并需要不同起拍且等间距的片段。");
            var merged = (string[])first.Fields.Clone();
            merged[0] = ChartDocument.Number(start)+":"+ChartDocument.Number(end)+":"+ChartDocument.Number(step);
            if (Parse(merged)?.Count != rows.Length) throw new FormatException("循环间隔超出可用精度。");
            Change(EditedText(rows,c=>c==first ? merged : null));
            return Tracks.SelectMany(t=>t.Events).First(c=>c.Line==first.Line);
        }

        public string AppendedText(IEnumerable<string[]> rows, out int start)
        {
            var text = new StringBuilder(Text);
            if (Text.Length > 0 && !Text.EndsWith("\n") && !Text.EndsWith("\r")) text.Append(newline);
            if (endsInMpf) text.Append("mods").Append(newline);
            start = text.Length;
            foreach (var row in rows) text.Append(string.Join(",",Validate(row))).Append(newline);
            return start == text.Length ? Text : text.ToString();
        }

        // Reuse explicit instantaneous keys, but never flatten a tween or a loop.
        // Compute the mixed replacement + insertion as a single history entry.
        public Clip[] PutCanvasKeys(string[][] rows)
        {
            var replace = new Dictionary<Clip,string[]>();
            var insert = new List<string[]>();
            foreach (var row in rows)
            {
                var key = Parse(Validate(row));
                if (key.Duration != 0 || key.Count != 1 || Locked(key.Name,key.Proxy))
                    throw new InvalidOperationException("无法写入画布关键帧 · " + key.Name);
                var track = Tracks.FirstOrDefault(t=>t.Proxy==key.Proxy &&
                    t.Name.Equals(key.Name,StringComparison.OrdinalIgnoreCase));
                var last = track?.Events.LastOrDefault(c=>c.Beat==key.Beat);
                if (last == null || last.Duration!=0 || last.Count!=1 ||
                    track.Events.Any(c=>c.Count>1 && c.Line>last.Line && c.Beat<=key.Beat && c.Last>=key.Beat))
                    insert.Add(row);
                else replace.Add(last,row);
            }
            if (replace.Count==0) return Append(insert);
            string next = EditedText(replace.Keys,c=>replace[c]);
            int start = next.Length;
            if (insert.Count>0) next += AppendedText(insert,out _).Substring(Text.Length);
            var lines = new HashSet<int>(replace.Keys.Select(c=>c.Line));
            Change(next);
            return Tracks.SelectMany(t=>t.Events).Where(c=>c.Start>=start || lines.Contains(c.Line))
                .OrderBy(c=>c.Line).ToArray();
        }

        public Clip[] Append(IEnumerable<string[]> rows)
        {
            string next = AppendedText(rows,out int start);
            if (ReferenceEquals(next,Text)) return Array.Empty<Clip>();
            Change(next);
            return Tracks.SelectMany(t=>t.Events).Where(c=>c.Start>=start).OrderBy(c=>c.Start).ToArray();
        }

        public Clip Put(Clip previous, string[] fields) => previous == null
            ? Append(new[] { fields })[0] : Edit(new[] { previous }, _ => fields)[0];

        public void Delete(Clip clip) => Edit(new[] { clip }, null);

        public void Change(string value, bool merge = false) => ChangeRevision(value,Assets,merge);

        public void ChangeObjects(CanvasFiles files,string text=null) =>
            ChangeRevision(text??Text,files??throw new ArgumentNullException(nameof(files)),false);

        public void AddProxy(int count,double beat)
        {
            if (count<0 || count>=1024) throw new InvalidOperationException("Proxy 数量超出范围");
            var row=new[]{ChartDocument.Number(beat),"0","linear","1","1","pra",count.ToString()};
            Change(ProxyHeader(AppendedText(new[]{row},out _),count+1));
        }

        static string ProxyHeader(string source,int count) =>
            System.Text.RegularExpressions.Regex.Replace(source,@"(?im)^([﻿]?[ 	]*!proxies[ 	]*:[ 	]*)[0-9]+",
                m=>m.Groups[1].Value+count);

        public void RemoveProxy(int index,int count)
        {
            if (index<0 || index>=count || Unparsed>0) throw new InvalidOperationException("存在无法解析的事件或无效编号，无法安全重排");
            var affected=Tracks.Where(t=>t.Proxy>=index).SelectMany(t=>t.Events).ToArray();
            string source=EditedText(affected,c=>{
                if (c.Proxy==index) return null;
                var row=(string[])c.Fields.Clone();
                row[6]=(c.Proxy-1).ToString();
                return row;
            });
            Change(ProxyHeader(source,count-1));
        }

        void ChangeRevision(string value,CanvasFiles files,bool merge)
        {
            if (value == Text && files==Assets) return;
            var previous = (Text,Assets);
            bool record = !merge || !Dirty || undo.Count == 0 || redo.Count != 0;
            if (value!=Text) Set(value);
            Assets=files;
            if (record) undo.Add(previous);
            while (undo.Count > 1 && (undo.Count > 80 || undo.Sum(s => (long)s.text.Length+s.files.Bytes) > 16000000))
                undo.RemoveAt(0);
            redo.Clear();
        }

        public void History(bool forward)
        {
            var from = forward ? redo : undo;
            if (from.Count == 0) return;
            var previous = (Text,Assets);
            var next=from[from.Count-1];
            if (next.text!=Text) Set(next.text);
            Assets=next.files;
            (forward ? undo : redo).Add(previous);
            from.RemoveAt(from.Count - 1);
        }

        public void WriteDraft()
        {
            Assets.WriteDraft();
            if (VsmDirty) ChartDocument.WriteAtomic(DraftPath, Text);
            else if (File.Exists(DraftPath)) File.Delete(DraftPath);
        }

        public void Save()
        {
            if (!Dirty) return;
            WriteDraft();
            if (VsmDirty && (ChartLibrary.FindGimmickPath(chartPath) != Source || Source != null && Read(Source) != original))
                throw new IOException("磁盘 VSM 已变化，未覆盖。编辑内容已保留在草稿中。");
            Assets.Save();
            if (!VsmDirty) return;
            if (Source != null && !Shared)
                ChartDocument.WriteAtomic(Path.Combine(storage, "backups", ChartDocument.Hash(Target),
                    DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + ".vsm"), original);
            string draft = DraftPath;
            ChartDocument.WriteAtomic(Target, Text);
            Source = Target;
            original = Text;
            DraftPath = GetDraftPath();
            File.Delete(draft);
        }
    }
}
