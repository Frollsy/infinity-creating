using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace InfinityCreating.Audio
{
    /// <summary>
    /// Loads a chart's <c>music.ogg</c> and keeps an <see cref="AudioSource"/> in step with the chart
    /// clock. All Unity audio I/O is confined here (the clock itself stays Unity-free).
    /// </summary>
    public sealed class TrackPlayer
    {
        readonly AudioSource source;
        AudioClip clip;

        public EditorWaveform ReadWaveform(EditorWaveform wave)
        {
            if (clip == null || clip.samples <= 0) return null;
            wave ??= new EditorWaveform(clip.samples,clip.frequency);
            wave.Advance(clip);
            return wave;
        }

        public bool HasClip => clip != null;
        public double LengthMs => clip != null ? clip.length * 1000.0 : 0.0;

        /// <summary>Playhead inside the clip, in ms (for drift diagnostics).</summary>
        public double PositionMs => clip != null ? source.time * 1000.0 : 0.0;

        public bool IsPlaying => source.isPlaying;

        public void SetVolume(float volume)
        {
            source.volume = Mathf.Clamp01(volume);
        }

        /// <summary>
        /// Matches the clip pitch to the chart speed set by the <c>playspeed</c> gmk. Chart time and
        /// clip position advance at the same rate, so <see cref="PlayFrom"/> keeps working unchanged.
        /// </summary>
        public void SetSpeed(float speed)
        {
            source.pitch = Mathf.Clamp(speed,
                (float)Play.PlaySpeedGimmick.MinSpeed, (float)Play.PlaySpeedGimmick.MaxSpeed);
        }

        public TrackPlayer(GameObject host)
        {
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
        }

        /// <summary>Coroutine: decode the ogg at <paramref name="path"/>. Silent no-op when missing.</summary>
        public IEnumerator Load(string path)
        {
            Unload();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) yield break;

            string uri = new Uri(path).AbsoluteUri;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[Infinity/Creating] audio load failed: {path} ({req.error})");
                    yield break;
                }
                clip = DownloadHandlerAudioClip.GetContent(req);
                source.clip = clip;
            }
        }

        /// <summary>
        /// Starts (or restarts) playback at the given chart position. A negative position means the
        /// chart has a pre-roll before the song starts (11 charts do), so playback is scheduled to
        /// begin exactly when the playhead reaches 0.
        /// </summary>
        public void PlayFrom(double ms)
        {
            if (clip == null) return;
            source.Stop();

            if (ms < 0)
            {
                source.time = 0f;
                source.PlayScheduled(AudioSettings.dspTime + (-ms) / 1000.0);
                return;
            }

            float t = Mathf.Clamp((float)(ms / 1000.0), 0f, Mathf.Max(0f, clip.length - 0.05f));
            source.time = t;
            source.Play();
        }

        public void Pause()
        {
            if (source.isPlaying) source.Pause();
        }

        /// <summary>Starts editor playback on the same DSP timeline as the hit sounds.</summary>
        public void PlayScheduledFrom(double ms, double startDsp)
        {
            if (clip == null) return;
            source.Stop();
            int firstSample = (int)Math.Clamp(Math.Round(ms * clip.frequency / 1000.0), 0, clip.samples - 1);
            source.timeSamples = firstSample;
            source.PlayScheduled(startDsp + Math.Max(0, -ms) / (1000.0 * source.pitch));
        }

        public void UnPause()
        {
            if (clip != null && !source.isPlaying) source.UnPause();
        }

        public void Stop()
        {
            if (source != null) source.Stop();
        }

        /// <summary>Releases the decoded OGG while remaining on menus/results.</summary>
        public void Unload()
        {
            Stop();
            if (clip == null) return;
            UnityEngine.Object.Destroy(clip);
            clip = null;
            source.clip = null;
        }

        /// <summary>Copies of the song's audio file live at <c>&lt;song&gt;/music.ogg</c>.</summary>
        public static string PathFor(string chartsRoot, string folderRel)
        {
            return Path.Combine(Path.Combine(chartsRoot, folderRel.Replace('/', Path.DirectorySeparatorChar)), "music.ogg");
        }
    }
}
