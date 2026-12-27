using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    // A read-only history for the editor cursor. Run the actual autoplay rules once
    // per note chart, independently of the gameplay and unconsumed drawing sessions.
    public sealed class EditorAutoplay
    {
        public readonly struct Frame
        {
            public readonly double Ms, Score, GameScore, MinusScore, Accuracy, XAccuracy, PacePercent;
            public readonly int Combo, MaxCombo, Acrit, Crit, Great, Good, Miss;
            public readonly JudgedHit Hit;

            public Frame(PlaySession session, double ms, JudgedHit hit)
            {
                Ms = ms;
                Hit = hit;
                Score = session.Score;
                GameScore = session.GameScore;
                MinusScore = session.MinusScore;
                Accuracy = session.Accuracy;
                XAccuracy = session.XAccuracy;
                PacePercent = session.PacePercent;
                Combo = session.Combo;
                MaxCombo = session.MaxCombo;
                Acrit = session.Acrit;
                Crit = session.Crit;
                Great = session.Great;
                Good = session.Good;
                Miss = session.Miss;
            }
        }

        readonly List<Frame> frames = new List<Frame>();
        public readonly int NoteCount;
        public Frame this[int index] => frames[index];

        public EditorAutoplay(VscChart chart, double bpm)
        {
            var session = new PlaySession { Autoplay = true };
            session.Build(chart, bpm);
            NoteCount = session.NoteCount;
            frames.Add(new Frame(session, double.NegativeInfinity, default));
            var schedule = new HashSet<double>();
            void Schedule(LaneNote note)
            {
                bool mine = note.Kind == NoteKind.MineKey || note.Kind == NoteKind.MineBumper ||
                    note.Kind == NoteKind.WideMine;
                double due = note.Ms;
                if (mine)
                {
                    double window = session.JudgeWindow(0);
                    due += window;
                    // Avoid landing a fraction of an ulp before the dodge window.
                    if (due - note.Ms < window) due += 1e-7;
                }
                schedule.Add(due);
                if (note.Kind != NoteKind.Hold) return;
                for (int piece = 1; piece <= note.Parts; piece++)
                    schedule.Add(note.Ms + piece * note.MsPerBeat);
                schedule.Add(note.End);
            }
            foreach (var lane in session.Lanes)
                foreach (var note in lane) Schedule(note);
            foreach (var note in session.WideNotes) Schedule(note);
            var times = new List<double>(schedule);
            times.Sort();
            foreach (double ms in times)
            {
                if (!double.IsFinite(ms)) continue;
                // Update consumes the entire due stack. Keep only the last identical
                // visual hit in each stack, with the final cumulative score.
                session.Update(ms, null, null);
                var hits = session.JudgementsThisUpdate;
                for (int i = 0; i < hits.Count; i++)
                {
                    var hit = hits[i];
                    if (i + 1 < hits.Count && hit.SameEffect(hits[i + 1])) continue;
                    frames.Add(new Frame(session, ms, hit));
                }
            }
        }

        // Frame zero is the empty score before the first judgement.
        public int At(double ms)
        {
            int lo = 0, hi = frames.Count;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) / 2;
                if (frames[mid].Ms <= ms) lo = mid;
                else hi = mid;
            }
            return lo;
        }
    }
}
