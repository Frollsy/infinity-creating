using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InfinityCreating.App;
using UnityEngine;
using UnityEngine.Networking;

namespace InfinityCreating.Audio
{
    /// <summary>Shared sample bank. ICE schedules ahead on the DSP clock, gameplay reacts to hits.</summary>
    sealed class EditorHitSound
    {
        const double LookaheadSeconds = .16;
        const int MaxVoices = 64;

        sealed class Voice
        {
            public AudioSource Source;
            public double EndDsp;
        }

        readonly GameObject host;
        readonly List<Voice> voices = new List<Voice>();
        readonly AudioClip[] samples = new AudioClip[3];
        int selected;
        AudioClip clip => samples[selected] ?? samples[0];
        VscChart queuedChart;
        double[] hitTimes = Array.Empty<double>();
        int next;
        readonly Note2Mixer mixer = new Note2Mixer();

        public EditorHitSound(GameObject host) => this.host = host;

        public bool IsLoading { get; private set; }
        public bool IsAvailable => clip != null;

        public IEnumerator Load(string playFolder, string notesFolder)
        {
            IsLoading = true;
            for (int i = 0; i < samples.Length; i++)
            {
                string path = i == 0 ? Path.Combine(playFolder, "editor-hit.wav")
                    : Path.Combine(notesFolder, $"Note {i}.ogg");
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"[Infinity/Creating] missing hit sample: {path}");
                    continue;
                }
                using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri,
                    i == 0 ? AudioType.WAV : AudioType.OGGVORBIS);
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[Infinity/Creating] hit sample {path} failed: {request.error}");
                    continue;
                }
                var sample = DownloadHandlerAudioClip.GetContent(request);
                if (sample == null) continue;
                samples[i] = sample;
                Debug.Log($"[Infinity/Creating] hit sample {Path.GetFileName(path)} ready ({sample.samples} samples at {sample.frequency} Hz)");
            }
            IsLoading = false;
            for (int i = voices.Count; i < 12; i++) AddVoice();
        }

        public void SelectEditorSample(int index)
        {
            if (selected == index) return;
            Stop();
            selected = index;
        }

        Voice FreeVoice(double now)
        {
            foreach (var candidate in voices)
                if (candidate.EndDsp <= now) return candidate;
            return voices.Count < MaxVoices ? AddVoice() : null;
        }

        public void PlayImmediate(int index, int percent)
        {
            var sample = samples[index];
            if (sample == null || percent <= 0) return;
            double now = AudioSettings.dspTime;
            var voice = FreeVoice(now);
            if (voice == null) return;
            voice.Source.clip = sample;
            voice.Source.volume = PreviewLatency.VoiceVolume(percent);
            voice.Source.Play();
            voice.EndDsp = now + (double)sample.samples / sample.frequency;
        }

        Voice AddVoice()
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            var voice = new Voice { Source = source };
            voices.Add(voice);
            return voice;
        }

        public void Update(VscChart chart, AudioClock clock, double now, double fromMs, double endMs, float volume)
        {
            if (clip == null) return;
            if (!ReferenceEquals(chart, queuedChart))
            {
                Stop();
                queuedChart = chart;
                mixer.Begin(chart, samples[2], fromMs);
                hitTimes = CollectTimes(chart);
                next = Array.BinarySearch(hitTimes, fromMs);
                if (next < 0) next = ~next;
            }

            double horizon = now + LookaheadSeconds;
            mixer.Queue(host, clock, now, horizon, endMs, volume);
            while (next < hitTimes.Length && hitTimes[next] < endMs)
            {
                double target = clock.DspTimeAt(hitTimes[next]);
                if (target > horizon) break;
                next++;
                // Skip expired samples after an unusually long frame instead of playing them late.
                if (target < now) continue;
                var voice = FreeVoice(now);
                if (voice == null) continue;
                voice.Source.clip = clip;
                voice.Source.volume = volume;
                voice.Source.PlayScheduled(target);
                voice.EndDsp = target + (double)clip.samples / clip.frequency;
            }
        }

        // As in s/v, one click for a chord, one at each hold head, and none for mines.
        static double[] CollectTimes(VscChart chart) => chart.Events
            .Where(note => (note.Type is 0 or 1 or 2 or 8 or 9 or 10 or 11 or 12) &&
                note.Note2Band == 0 && double.IsFinite(note.Ms) && chart.GroupOrNull(note.GroupId)?.NoInput != true)
            .Select(note => note.Ms).Distinct().OrderBy(ms => ms).ToArray();

        public void Stop()
        {
            if (queuedChart == null) return;
            queuedChart = null;
            mixer.Stop();
            foreach (var voice in voices)
            {
                voice.Source.Stop();
                voice.EndDsp = 0;
            }
        }

        public void Dispose()
        {
            Stop();
            mixer.Dispose();
            foreach (var sample in samples)
                if (sample != null) UnityEngine.Object.Destroy(sample);
        }
    }
}
