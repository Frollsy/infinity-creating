using System;
using UnityEngine;

namespace InfinityCreating.Audio
{
    // Build a peak envelope incrementally using the already decoded editor clip.
    // Retain only one value per block, never a second full PCM copy.
    public sealed class EditorWaveform
    {
        const int Block = 128, Chunk = Block * 256;
        readonly int rate, frames;
        readonly float[] peaks;
        float[] buffer;
        int next;
        public bool Failed { get; private set; }
        public bool Ready => next == frames;
        public int Progress => (int)(100L * next / frames);

        public EditorWaveform(int samples, int frequency)
        {
            frames = samples;
            rate = frequency;
            peaks = new float[(frames-1)/Block+1];
        }

        public void Advance(AudioClip clip)
        {
            if (Ready || Failed || clip == null || clip.loadState == AudioDataLoadState.Loading) return;
            buffer ??= new float[Math.Min(Chunk,frames)*clip.channels];
            if (clip.loadState != AudioDataLoadState.Loaded || !clip.GetData(buffer,next))
            {
                Failed = true;
                buffer = null;
                return;
            }
            Add(buffer,clip.channels);
        }

        public void Add(float[] data,int channels)
        {
            int count = Math.Min(frames-next,data.Length/channels);
            for (int i=0;i<count;i+=Block)
            {
                float max = 0;
                int end = Math.Min(count,i+Block)*channels;
                for (int j=i*channels;j<end;j++) max = Math.Max(max,Math.Abs(data[j]));
                peaks[(next+i)/Block] = max;
            }
            next += count;
            if (Ready) buffer = null;
        }

        public float Peak(double fromMs,double toMs)
        {
            if (toMs <= 0 || fromMs >= frames*1000.0/rate || toMs <= fromMs) return 0;
            double blocksPerMs = rate/(1000.0*Block);
            int first = (int)Math.Max(0,fromMs*blocksPerMs);
            int last = (int)Math.Min(peaks.Length,Math.Ceiling(toMs*blocksPerMs));
            float peak = 0;
            for (int i=first;i<last;i++) peak = Math.Max(peak,peaks[i]);
            return peak;
        }
    }
}
