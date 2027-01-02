using System;
using System.Collections.Generic;
using UnityEngine;
using InfinityCreating.Play;

namespace InfinityCreating.View
{
    /// <summary>
    /// Draw-only ambient diamond layer. It sits behind the lane overlay and is independent of
    /// hit effects, so a chord or passive miss cannot clear it.
    /// </summary>
    public sealed class BackgroundParticleView
    {
        /// <summary>Values written outside the .vsm timeline (custom mpf scripts).</summary>
        public Play.ModValueStore Mods { get; set; }
        const int MaxCapacity = 12000;

        readonly Transform root;
        readonly SkinProvider skin;
        readonly Sprite[] dust, oldDust;
        public bool LegacyBackground { get; private set; }
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>(256);
        readonly Material jacketMaterial;
        Texture2D jacketTexture;
        public Texture2D JacketTexture => jacketTexture;
        BackgroundJacketCatalog jacketCatalog;
        VsmTimeline timeline;
        BackgroundParticlePowerTrack powerTrack;
        readonly List<VsmEvent> bursts = new List<VsmEvent>();
        int density = BackgroundParticleField.Strong;
        int used;
        bool visible = true;

        public BackgroundParticleView(Transform parent, SkinProvider skinProvider, Sprite[] dustFrames)
        {
            var go = new GameObject("BackgroundParticles");
            go.transform.SetParent(parent, false);
            root = go.transform;
            skin = skinProvider;
            dust = dustFrames;
            oldDust = skinProvider?.LegacyParticles(true);
            var shader = Shader.Find("InfinityCreating/BackgroundJacketMask");
            if (shader != null)
                jacketMaterial = new Material(shader) { name = "BackgroundJacketMask" };
            else
                Debug.LogWarning("[Infinity/Creating] background jacket shader missing; drawing unmasked dust");

            EnsurePool(256);
        }

        public void ConfigureJacket(BackgroundJacketCatalog catalog, VsmTimeline modTimeline,
            double chartStartMs)
        {
            jacketCatalog = catalog;
            timeline = modTimeline;
            powerTrack = timeline == null
                ? null
                : new BackgroundParticlePowerTrack(timeline, chartStartMs) { Mods = Mods };
            bursts.Clear();
            if (timeline != null)
            {
                foreach (var e in timeline.Events)
                    if (e.Proxy == -1 && BackgroundParticleField.BurstGroups(e) > 0 &&
                        (e.Name.Equals("pburstleft", StringComparison.OrdinalIgnoreCase) ||
                         e.Name.Equals("pburstright", StringComparison.OrdinalIgnoreCase)))
                        bursts.Add(e);
                bursts.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
            }
            UpdateJacketTexture(double.NegativeInfinity);
        }

        public void SetDensity(int value)
        {
            density = BackgroundParticleField.ClampDensity(value);
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value) root.gameObject.SetActive(value);
            if (!value) HideFrom(0);
        }

        /// <summary>
        /// Rebuilds only the live two-second window. Nothing accumulates between frames, which
        /// keeps pause/seek/restart deterministic and makes a density change take effect at once.
        /// </summary>
        public void Render(double nowMs, double chartStartMs)
        {
            if (visible) UpdateJacketTexture(nowMs);
            if (!visible || density == BackgroundParticleField.Disabled ||
                !double.IsFinite(nowMs) || !double.IsFinite(chartStartMs))
            {
                HideFrom(0);
                return;
            }

            used = 0;
            long first = BackgroundParticleField.FirstLiveEmission(chartStartMs, nowMs);
            long last = BackgroundParticleField.LastStartedEmission(chartStartMs, nowMs);
            int perEmission = BackgroundParticleField.ParticlesPerEmission(density);
            double particleAlpha = timeline == null ? 1.0 : Play.ModRead.At(Mods, timeline, "particle_alpha", nowMs, 1.0);
            double rainbow = timeline == null ? 0.0 : Play.ModRead.At(Mods, timeline, "rainbow", nowMs, 0.0);
            float alphaScale = (float)Math.Clamp(particleAlpha, 0.0, 1.0);
            float saturation = (float)Math.Clamp(rainbow, 0.0, 1.0);
            powerTrack?.EnsureThrough(nowMs);

            for (long emission = first; emission <= last; emission++)
            {
                for (int particle = 0; particle < perEmission; particle++)
                {
                    if (!BackgroundParticleField.TrySample(chartStartMs, nowMs, emission, particle,
                            density, powerTrack, out var sample))
                        continue;
                    if (!DrawSample(sample, alphaScale, saturation)) break;
                }
                if (used >= Math.Min(pool.Count, MaxCapacity)) break;
            }

            DrawBursts(nowMs, alphaScale, saturation);
            HideFrom(used);
        }

        void DrawBursts(double nowMs, float alphaScale, float saturation)
        {
            if (bursts.Count == 0 || density == BackgroundParticleField.Disabled) return;
            double oldest = nowMs - BackgroundParticleField.BurstLifetimeMs;
            for (int i = 0; i < bursts.Count; i++)
            {
                var burst = bursts[i];
                if (burst.StartMs < oldest) continue;
                if (burst.StartMs > nowMs) break;
                int count = BackgroundParticleField.BurstParticleCount(burst, density);
                for (int particle = 0; particle < count; particle++)
                {
                    if (!BackgroundParticleField.TrySampleBurst(
                            burst, nowMs, density, powerTrack, particle, out var sample))
                        continue;
                    if (!DrawSample(sample, alphaScale, saturation)) return;
                }
            }
        }

        bool DrawSample(in BackgroundParticleSample sample, float alphaScale, float saturation)
        {
            var frame = dust != null && dust.Length > 0
                ? dust[Mathf.Clamp(sample.Frame, 0, dust.Length - 1)]
                : null;
            if (frame == null || used >= MaxCapacity) return false;
            EnsurePool(used + 1);
            var sr = pool[used++];
            sr.sprite = LegacyBackground && oldDust != null ? oldDust[Mathf.Clamp(sample.Frame, 0, 3)] ?? frame : frame;
            Color tint = sample.UsesRainbow
                ? Color.HSVToRGB(sample.Hue, saturation, 1f)
                : Color.white;
            tint.a = sample.Alpha * (sample.UsesParticleAlpha ? alphaScale : 1f);
            sr.color = tint;
            sr.transform.localPosition = new Vector3(sample.X, 180f - sample.Y, 0f);
            sr.transform.localRotation = Quaternion.identity;
            sr.transform.localScale = Vector3.one;
            sr.enabled = true;
            return true;
        }

        void EnsurePool(int required)
        {
            required = Math.Min(MaxCapacity, Math.Max(0, required));
            while (pool.Count < required)
            {
                var sr = new GameObject("bgp" + pool.Count).AddComponent<SpriteRenderer>();
                sr.gameObject.layer = ParticleGlowView.SourceLayer;
                sr.transform.SetParent(root, false);
                sr.sortingOrder = RenderPriority.BackgroundParticle;
                if (jacketMaterial != null) sr.sharedMaterial = jacketMaterial;
                sr.enabled = false;
                pool.Add(sr);
            }
        }

        void UpdateJacketTexture(double nowMs)
        {
            Texture2D next = null;
            LegacyBackground = timeline != null && timeline.ObjectName == "obj_custom_gimmick" &&
                double.IsFinite(nowMs) && Play.ModRead.At(Mods, timeline, "bgparticles200", nowMs, 0) >= .5;
            if (!LegacyBackground && jacketCatalog != null)
            {
                var choice = jacketCatalog.Resolve(timeline, nowMs, Mods);
                if (choice.Kind == BackgroundJacketKind.Builtin)
                    next = skin != null ? skin.BuiltinJacket(choice.Builtin) : null;
                else
                    next = skin != null ? skin.Jacket(choice.Path) : null;
            }
            if (next == jacketTexture) return;
            jacketTexture = next;
            UseRawParticles(false);
        }

        public void UseRawParticles(bool raw)
        {
            if (jacketMaterial != null)
                jacketMaterial.SetTexture("_JacketTex", raw || jacketTexture == null
                    ? Texture2D.whiteTexture : jacketTexture);
        }

        /// <summary>Drops the current frame; the next Render deterministically rebuilds it.</summary>
        public void Clear()
        {
            HideFrom(0);
            used = 0;
        }

        void HideFrom(int first)
        {
            for (int i = first; i < pool.Count; i++)
                if (pool[i].enabled) pool[i].enabled = false;
        }
    }
}
