using System;
using UnityEngine;

namespace InfinityCreating.Audio
{
    /// <summary>
    /// The calibration metronome. The original plays two SEs (`sound0` on beats 1-3, `select` on the
    /// fourth), so the sounds are synthesised here instead of depending on extracted assets: a
    /// 1.0 kHz tick and a 1.5 kHz target blip, both with a fast exponential decay.
    ///
    /// Clicks are scheduled with <see cref="AudioSource.PlayScheduled"/>, so the sample lands exactly
    /// on the beat instead of on the next frame — the measured offset is the player's, not the
    /// frame timer's.
    /// </summary>
    public sealed class CalibrationClick
    {
        const int SampleRate = 44100;

        readonly AudioSource source;
        readonly AudioClip tick;
        readonly AudioClip target;

        public CalibrationClick(GameObject host)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            tick = Create("calibration-tick", 1000f, 0.035f, 0.55f);
            target = Create("calibration-target", 1500f, 0.070f, 0.90f);
        }

        /// <summary>Schedules the click at an absolute DSP time (seconds).</summary>
        public void Schedule(double dspSeconds, bool isTarget)
        {
            AudioClip clip = isTarget ? target : tick;
            if (clip == null) return;
            source.clip = clip;
            double now = AudioSettings.dspTime;
            if (dspSeconds <= now) source.Play();
            else source.PlayScheduled(dspSeconds);
        }

        public void Stop()
        {
            if (source != null) source.Stop();
        }

        static AudioClip Create(string name, float hz, float seconds, float gain)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * seconds));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / SampleRate;
                float envelope = Mathf.Exp(-t * 90f);
                // short attack ramp keeps the first sample from clicking itself
                float attack = Mathf.Min(1f, t * 400f);
                data[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * envelope * attack * gain;
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
