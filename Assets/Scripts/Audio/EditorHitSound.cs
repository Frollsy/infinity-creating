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
    /// <summary>Schedules the editor's preloaded sample against the backing track's DSP clock.</summary>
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
        AudioClip clip;
        VscChart queuedChart;
        double[] hitTimes = Array.Empty<double>();
        int next;

        public EditorHitSound(GameObject host) => this.host = host;

        public bool IsLoading { get; private set; }
        public bool IsAvailable => clip != null;

        public IEnumerator Load(string path)
        {
            if (!File.Exists(path)) yield break;
            IsLoading = true;
            using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.WAV);
            yield return request.SendWebRequest();
            IsLoading = false;
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[Infinity/Creating] editor hit sample failed: {request.error}");
                yield break;
            }
            clip = DownloadHandlerAudioClip.GetContent(request);
            if (clip == null) yield break;
            for (int i = 0; i < 12; i++) AddVoice();
            Debug.Log($"[Infinity/Creating] editor hit sample ready ({clip.samples} samples at {clip.frequency} Hz)");
        }

        Voice AddVoice()
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.clip = clip;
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
                hitTimes = CollectTimes(chart);
                next = Array.BinarySearch(hitTimes, fromMs);
                if (next < 0) next = ~next;
            }

            double horizon = now + LookaheadSeconds;
            while (next < hitTimes.Length && hitTimes[next] < endMs)
            {
                double target = clock.DspTimeAt(hitTimes[next]);
                if (target > horizon) break;
                next++;
                // Skip expired samples after an unusually long frame instead of playing them late.
                if (target < now) continue;
                Voice voice = null;
                foreach (var candidate in voices)
                {
                    if (candidate.EndDsp > now) continue;
                    voice = candidate;
                    break;
                }
                if (voice == null && voices.Count < MaxVoices) voice = AddVoice();
                if (voice == null) continue;
                voice.Source.volume = volume;
                voice.Source.PlayScheduled(target);
                voice.EndDsp = target + (double)clip.samples / clip.frequency;
            }
        }

        // As in s/v, one click for a chord, one at each hold head, and none for mines.
        static double[] CollectTimes(VscChart chart) => chart.Events
            .Where(note => (note.Type is 0 or 1 or 2 or 8 or 9 or 10 or 11 or 12) &&
                double.IsFinite(note.Ms) && chart.GroupOrNull(note.GroupId)?.NoInput != true)
            .Select(note => note.Ms).Distinct().OrderBy(ms => ms).ToArray();

        public void Stop()
        {
            if (queuedChart == null) return;
            queuedChart = null;
            foreach (var voice in voices)
            {
                voice.Source.Stop();
                voice.EndDsp = 0;
            }
        }

        public void Dispose()
        {
            Stop();
            if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
