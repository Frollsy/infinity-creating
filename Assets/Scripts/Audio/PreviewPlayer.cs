using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace InfinityCreating.Audio
{
    /// <summary>
    /// The song-select preview. One short-lived <see cref="AudioSource"/> that is created on first
    /// use and released the moment the selection leaves song select, so a 124-song library never
    /// keeps more than one decoded preview in memory.
    ///
    /// Faithful to the original (<c>o_songselect</c> <c>play_preview</c>):
    /// <list type="bullet">
    /// <item>loop = true, gain = <c>global.op_music_volume</c>, track position 0 for every song;</item>
    /// <item>re-selecting the same song keeps the playing preview (the original compares the sound
    /// id and skips <c>audio_stop_all</c>);</item>
    /// <item>changing songs hard-cuts the old preview and starts the new one from the top — there is
    /// no crossfade in the reference, so there is none here.</item>
    /// </list>
    /// </summary>
    public sealed class PreviewPlayer
    {
        readonly MonoBehaviour owner;
        readonly AudioSource source;

        AudioClip clip;
        Coroutine loading;
        string path = string.Empty;
        bool failed;

        /// <summary>Path of the clip that is loading, playing, or failed to load ("" when idle).</summary>
        public string CurrentPath => path;

        public bool HasClip => clip != null;
        public bool IsPlaying => source != null && source.isPlaying;
        public bool Failed => failed;

        /// <summary>Length of the loaded preview in ms (0 while nothing is loaded).</summary>
        public double LengthMs => clip != null ? clip.length * 1000.0 : 0.0;

        public PreviewPlayer(MonoBehaviour owner)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            this.owner = owner;

            source = owner.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.mute = false;
        }

        /// <summary><c>global.op_music_volume</c>: the preview shares the music volume slider.</summary>
        public void SetVolume(float volume)
        {
            if (source != null) source.volume = Mathf.Clamp01(volume);
        }

        /// <summary>
        /// Requests a preview. No-op when that path is already loading, playing, or known to be
        /// broken; otherwise stops the current preview and decodes the new file asynchronously.
        /// </summary>
        public void Play(string nextPath)
        {
            if (string.IsNullOrEmpty(nextPath)) { Stop(); return; }

            bool same = string.Equals(nextPath, path, StringComparison.OrdinalIgnoreCase);
            if (same && (loading != null || clip != null || failed)) return;

            Stop();
            path = nextPath;
            failed = false;
            loading = owner.StartCoroutine(LoadAndPlay(nextPath));
        }

        /// <summary>Stops playback and releases the decoded clip.</summary>
        public void Stop()
        {
            if (loading != null)
            {
                owner.StopCoroutine(loading);
                loading = null;
            }
            if (clip != null || !string.IsNullOrEmpty(path))
                Debug.Log($"[Infinity/Creating] preview stop {path}");
            path = string.Empty;
            failed = false;
            if (source != null)
            {
                source.Stop();
                source.clip = null;
            }
            if (clip != null)
            {
                DestroyClip();
            }
        }

        IEnumerator LoadAndPlay(string filePath)
        {
            string uri = new Uri(filePath).AbsoluteUri;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS))
            {
                yield return req.SendWebRequest();
                loading = null;

                if (req.result != UnityWebRequest.Result.Success)
                {
                    // a broken ogg must not retry every frame; keep the path and stay silent
                    failed = true;
                    Debug.LogWarning($"[Infinity/Creating] preview load failed: {filePath} ({req.error})");
                    yield break;
                }

                // the cursor may have moved on while the file decoded
                if (!string.Equals(filePath, path, StringComparison.OrdinalIgnoreCase)) yield break;

                AudioClip decoded = DownloadHandlerAudioClip.GetContent(req);
                if (decoded == null)
                {
                    failed = true;
                    yield break;
                }

                clip = decoded;
                source.clip = clip;
                source.loop = true;
                source.time = 0f;
                source.Play();

                string folder = Path.GetFileName(Path.GetDirectoryName(filePath) ?? string.Empty);
                Debug.Log($"[Infinity/Creating] preview {folder} file={Path.GetFileName(filePath)} "
                    + $"len={clip.length:0.0}s loop=True volume={source.volume:0.00} "
                    + $"dedicated={PreviewTrack.IsDedicatedPreview(filePath)}");
            }
        }

        void DestroyClip()
        {
            AudioClip dying = clip;
            clip = null;
            if (dying == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(dying);
            else UnityEngine.Object.DestroyImmediate(dying);
        }
    }
}
