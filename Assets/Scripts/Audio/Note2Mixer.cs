using InfinityCreating.App;
using System;
using System.Linq;
using UnityEngine;

namespace InfinityCreating.Audio
{
    // Mix tagged chips in short blocks on the main thread. One scheduled
    // source per block avoids voice stealing and preserves coincident hits.
    sealed class Note2Mixer
    {
        const int Rate = 48000, Block = 12000;
        readonly float[] buffer = new float[Block];
        readonly AudioSource[] players = new AudioSource[6];
        float[][] bank;
        VscEvent[] notes;
        long cursor;
        int first, player;

        internal static float[][] MakeBank(float[] raw)
        {
            // Match enhanced.py. Align the first attack across Vorbis decoders.
            int peak = 0;
            for (int i = 1; i < raw.Length; i++)
                if (Math.Abs(raw[i]) > Math.Abs(raw[peak])) peak = i;
            int origin = peak - 215;
            var basis = new float[1536];
            for (int i = 0; i < basis.Length; i++)
            {
                double sum = 0;
                for (int j = Math.Max(0, i - 24); j <= i + 23; j++)
                    if ((uint)(origin+j) < raw.Length) sum += raw[origin+j];
                basis[i] = (float)(sum / 48 * Math.Min(1, i / 99.0)
                    * Math.Min(1, (basis.Length-i) / 128.0));
            }
            var result = new float[8][];
            for (int b = 0; b < result.Length; b++)
            {
                var wave = result[b] = new float[(basis.Length*16) >> b];
                for (int i = 0; i < wave.Length; i++)
                {
                    double t = (i << b) / 16.0;
                    int j = (int)t;
                    if (j+1 < basis.Length)
                        wave[i] = (float)(basis[j] + (basis[j+1]-basis[j])*(t-j));
                    else if (t == j) wave[i] = basis[j];
                }
            }
            return result;
        }

        public void Begin(VscChart chart, AudioClip sample, double fromMs)
        {
            if (!chart.Events.Exists(n => n.Note2Band != 0)) return;
            if (bank == null)
            {
                if (!sample || sample.channels != 1 || sample.frequency != Rate
                    || sample.samples < 1600 || sample.samples > Rate)
                {
                    Debug.LogWarning("n2v1 requires the original 48 kHz mono Note 2");
                    return;
                }
                var raw = new float[sample.samples];
                if (!sample.GetData(raw, 0)) return;
                bank = MakeBank(raw);
            }
            notes = chart.Events.Where(n => n.Type == 0 && n.Note2Band != 0
                && chart.GroupOrNull(n.GroupId)?.NoInput != true).ToArray();
            if (notes.Length == 0) { notes = null; return; }
            for (int i = 1; i < notes.Length; i++)
                if (notes[i].Ms < notes[i-1].Ms)
                {
                    Array.Sort(notes, (a,b) => a.Ms.CompareTo(b.Ms));
                    break;
                }
            cursor = (long)Math.Round(fromMs*48);
            first = player = 0;
        }

        internal static int Mix(float[] dst, float[][] waves, VscEvent[] hits, int first, long start, long end)
        {
            Array.Clear(dst, 0, dst.Length);
            while (first < hits.Length && hits[first].Ms*48 < start-waves[0].Length-1) first++;
            long stop = Math.Min(end, start+dst.Length);
            for (int i = first; i < hits.Length; i++)
            {
                var hit = hits[i];
                long t = (long)Math.Round(hit.Ms*48);
                if (t >= stop) break;
                var wave = waves[hit.Note2Band-1];
                int pos = (int)(t-start);
                int len = (int)Math.Min(wave.Length, stop-t);
                for (int j = Math.Max(0, -pos); j < len; j++)
                    dst[pos+j] += wave[j]*hit.Note2Gain;
            }
            for (int j = 0; j < dst.Length; j++) dst[j] = Math.Clamp(dst[j], -1f, 1f);
            return first;
        }

        public void Queue(GameObject host, AudioClock clock, double now, double horizon, double endMs, float volume)
        {
            if (notes == null) return;
            long end = (long)Math.Round(endMs*48);
            double target = clock.DspTimeAt(cursor/48.0);
            if (target < now)
                cursor += (long)Math.Ceiling((now-target+.015)*Rate*clock.Speed);
            while (cursor < end && (target = clock.DspTimeAt(cursor/48.0)) <= horizon)
            {
                first = Mix(buffer, bank, notes, first, cursor, end);
                var source = players[player];
                if (!source)
                {
                    source = players[player] = host.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0;
                    source.clip = AudioClip.Create("ICE Note 2", Block, 1, Rate, false);
                }
                source.clip.SetData(buffer, 0);
                source.volume = volume;
                source.pitch = (float)clock.Speed;
                source.PlayScheduled(target);
                player = (player+1)%players.Length;
                cursor += Block;
            }
        }

        public void Stop()
        {
            notes = null;
            foreach (var source in players) if (source) source.Stop();
        }

        public void Dispose()
        {
            foreach (var source in players)
                if (source) { UnityEngine.Object.Destroy(source.clip); UnityEngine.Object.Destroy(source); }
        }
    }
}

