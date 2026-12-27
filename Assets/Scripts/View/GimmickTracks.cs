using System;
using System.Collections.Generic;
using System.Linq;
using Track = InfinityCreating.GimmickDocument.Track;

namespace InfinityCreating.View
{
    // The workspace owns the display order. VSM file order still decides simultaneous writes.
    public sealed class GimmickTracks
    {
        public enum Order { Source, Name, Beat, Manual }
        public sealed class Row
        {
            public string Group;
            public Track Track;
            public Track[] Members;
        }

        public readonly List<Row> Rows = new List<Row>();
        readonly HashSet<string> folded = new HashSet<string>();
        readonly Dictionary<(string,int),int> ranks = new Dictionary<(string,int),int>();
        public Order Sorting { get; private set; }
        public bool Grouped { get; private set; } = true;
        int revision = -1;
        GimmickDocument document;

        public static string Category(Track t)
        {
            if (t.Proxy >= 0) return "Proxy " + t.Proxy;
            string n = t.Name.ToLowerInvariant();
            if (n.StartsWith("cam")) return "相机";
            if (n.StartsWith("fx_") || n.StartsWith("glitch") || n.StartsWith("barrel") ||
                n == "bloom" || n == "gray" || n == "vig" || n == "fish") return "特效";
            if (n.StartsWith("text") || n.StartsWith("ui")) return "文字与界面";
            if (n.StartsWith("img") || n.StartsWith("image") || n.StartsWith("bg")) return "图片与背景";
            if (n.StartsWith("particle") || n.StartsWith("pburst") || n.StartsWith("star")) return "粒子";
            if (n.StartsWith("note") || n.StartsWith("field") || n.StartsWith("velocity") ||
                n.StartsWith("wave") || n.StartsWith("xoffset") || n.StartsWith("yoffset") ||
                n.StartsWith("pos") || n.StartsWith("scroll") || n.StartsWith("boost") ||
                n.StartsWith("driven") || n.StartsWith("drawuntil") || n.StartsWith("hold")) return "音符与轨道";
            return "其他";
        }

        public bool Folded(string group) => folded.Contains(group);
        public void Fold(string group, bool hide)
        {
            if (hide) folded.Add(group);
            else folded.Remove(group);
            revision = -1;
        }

        public void ToggleGroups() { Grouped = !Grouped; revision = -1; }
        public void CycleOrder()
        {
            Sorting = Sorting == Order.Source ? Order.Name : Sorting == Order.Name ? Order.Beat : Order.Source;
            revision = -1;
        }

        static (string,int) Key(Track t) => (t.Name.ToLowerInvariant(),t.Proxy);
        readonly HashSet<(string,int)> muted = new(), solo = new();
        public int MixRevision { get; private set; }
        public bool Filtering => muted.Count + solo.Count > 0;
        public bool Muted(Track track) => muted.Contains(Key(track));
        public bool Solo(Track track) => solo.Contains(Key(track));
        public bool Audible(string name, int proxy)
        {
            var key = (name.ToLowerInvariant(),proxy);
            return !muted.Contains(key) && (solo.Count == 0 || solo.Contains(key));
        }
        public void Mix(Track track, bool isolate)
        {
            var key = Key(track);
            var set = isolate ? solo : muted;
            if (!set.Remove(key))
            {
                (isolate ? muted : solo).Remove(key);
                set.Add(key);
            }
            MixRevision++;
        }
        public void ResetMix()
        {
            muted.Clear();
            solo.Clear();
            MixRevision++;
        }

        List<Track> ordered;
        public void Move(Track from, Track to)
        {
            if (from == to || Grouped && Category(from) != Category(to)) return;
            int target = ordered.IndexOf(to);
            if (target < 0 || !ordered.Remove(from)) return;
            ordered.Insert(target,from);
            ranks.Clear();
            for (int i=0; i<ordered.Count; i++) ranks[Key(ordered[i])] = i;
            Sorting = Order.Manual;
            revision = -1;
        }

        public void Refresh(GimmickDocument doc)
        {
            if (document == doc && revision == doc.Revision) return;
            document = doc;
            revision = doc.Revision;
            Rows.Clear();
            if (Filtering)
            {
                var keys = new HashSet<(string,int)>(doc.Tracks.Select(Key));
                if (muted.RemoveWhere(k=>!keys.Contains(k)) + solo.RemoveWhere(k=>!keys.Contains(k)) > 0)
                    MixRevision++;
            }
            IEnumerable<Track> tracks = doc.Tracks;
            if (Sorting == Order.Name)
                tracks = tracks.OrderBy(t=>t.Name,StringComparer.OrdinalIgnoreCase).ThenBy(t=>t.Proxy);
            else if (Sorting == Order.Beat) tracks = tracks.OrderBy(t=>t.Events[0].Beat);
            else if (Sorting == Order.Manual)
                tracks = tracks.OrderBy(t=>ranks.TryGetValue(Key(t),out int rank) ? rank : int.MaxValue);
            ordered = tracks.ToList();
            if (!Grouped)
            {
                foreach (var track in ordered) Rows.Add(new Row { Track=track });
                return;
            }
            // Group locations follow the first source occurrence even when members are sorted.
            var byGroup = ordered.ToLookup(Category);
            foreach (string group in doc.Tracks.Select(Category).Distinct())
            {
                var members = byGroup[group].ToArray();
                Rows.Add(new Row { Group=group, Members=members });
                if (!Folded(group)) foreach (var track in members)
                    Rows.Add(new Row { Group=group, Track=track });
            }
        }
    }
}
