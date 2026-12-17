using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Pooled o_pt_diamonddust shower from plaudite_pburst. Each active continuous callback emits
    /// one particle per rendered frame; one-shot callbacks emit value2 particles immediately.
    /// </summary>
    public sealed class GimmickPlauditeBurstLayer
    {
        /// <summary>Values written outside the .vsm timeline (custom mpf scripts).</summary>
        public Play.ModValueStore Mods { get; set; }
        sealed class Particle
        {
            public SpriteRenderer Renderer;
            public bool Active;
            public double X;
            public double YDown;
            public double Speed;
            public double AgeSeconds;
            public float Alpha;
            public int Frame;
        }

        readonly Transform root;
        readonly SkinProvider skin;
        readonly Sprite[] frames = new Sprite[4];
        readonly List<Particle> pool = new List<Particle>(256);
        readonly List<VsmEvent> callbacks = new List<VsmEvent>(256);
        readonly Material jacketMaterial;
        BackgroundJacketCatalog jacketCatalog;
        Texture2D jacketTexture;
        VsmTimeline timeline;
        double previousMs = double.NaN;
        double continuousEndMs = double.NegativeInfinity;
        int nextCallback;
        long emissionSerial;
        bool visible;

        public GimmickPlauditeBurstLayer(Transform parent, SkinProvider skin)
        {
            var go = new GameObject("GimmickPlauditeBurst");
            go.transform.SetParent(parent, false);
            root = go.transform;
            this.skin = skin;
            Shader jacketShader = Shader.Find(
                "InfinityCreating/BackgroundJacketMask");
            if (jacketShader != null)
                jacketMaterial = new Material(jacketShader)
                    { name = "PlauditeBurstJacketMask" };
            else
                Debug.LogWarning("[Infinity/Creating] plaudite burst jacket "
                    + "shader missing; drawing unmasked dust");
            for (int i = 0; i < frames.Length; i++)
            {
                Sprite sprite = skin != null ? skin.Dust(i) : null;
                if (sprite == null) continue;
                frames[i] = sprite;
            }
        }

        public int ActiveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < pool.Count; i++)
                    if (pool[i].Active) count++;
                return count;
            }
        }

        public bool UsesJacketMask => jacketMaterial != null;
        public bool JacketTextureReady => jacketTexture != null;
        public bool ActiveParticlesUseJacketMask
        {
            get
            {
                if (jacketMaterial == null) return false;
                bool found = false;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (!pool[i].Active || pool[i].Renderer == null)
                        continue;
                    found = true;
                    if (pool[i].Renderer.sharedMaterial != jacketMaterial)
                        return false;
                }
                return found;
            }
        }

        public void SetChart(VsmTimeline value)
        {
            timeline = value;
            callbacks.Clear();
            if (value != null)
            {
                for (int i = 0; i < value.Events.Count; i++)
                {
                    VsmEvent e = value.Events[i];
                    if (e.Proxy == -1 && PlauditeBurstGimmick.IsSpawnEvent(e.Name))
                        callbacks.Add(e);
                }
            }
            Reset(timeMs: 0.0);
        }

        public void ConfigureJacket(BackgroundJacketCatalog catalog,
            VsmTimeline modTimeline)
        {
            jacketCatalog = catalog;
            timeline = modTimeline;
            UpdateJacketTexture(0.0);
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
            if (!value)
            {
                HideAll();
                previousMs = double.NaN;
            }
        }

        public void Clear() => HideAll();

        // Scrubbing crosses arbitrary numbers of callbacks. Replay just the lifetime of
        // the visible shower at a fixed cadence, without reading intermediate jackets.
        public void RenderPreview(VsmTimeline value, double timeMs)
        {
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (callbacks.Count != 0 && double.IsFinite(timeMs) &&
                (!double.IsFinite(previousMs) || timeMs < previousMs || timeMs - previousMs > 100))
            {
                Reset(timeMs - PlauditeBurstGimmick.LifetimeSeconds * 1000);
                for (int i = 119; i > 0; i--)
                {
                    double tick = timeMs - i * (1000.0 / 60);
                    bool started = ProcessCrossedCallbacks(tick);
                    if (started || IsContinuousActive(tick)) SpawnOne(tick);
                    UpdateParticles(1000.0 / 60);
                    previousMs = tick;
                }
            }
            Render(value, timeMs);
        }

        public void Render(VsmTimeline value, double timeMs)
        {
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (timeline == null || !visible || !double.IsFinite(timeMs))
            {
                HideAll();
                previousMs = double.NaN;
                return;
            }

            bool reset = !double.IsFinite(previousMs) || timeMs + 0.0001 < previousMs;
            double deltaMs = reset || timeMs <= previousMs
                ? 0.0
                : Math.Min(100.0, timeMs - previousMs);
            if (reset)
            {
                Reset(timeMs);
                if (IsContinuousActive(timeMs))
                    SpawnOne(timeMs);
            }
            else if (timeMs > previousMs)
            {
                bool startedContinuous = ProcessCrossedCallbacks(timeMs);
                if (startedContinuous || IsContinuousActive(timeMs))
                    SpawnOne(timeMs);
            }

            UpdateParticles(deltaMs);
            UpdateJacketTexture(timeMs);
            previousMs = timeMs;
            DrawParticles();
        }

        /// <summary>
        /// call_callback_mod("plaudite_pburst"). value1 &gt; 0 means "spray for value2 milliseconds,
        /// one particle per frame"; otherwise it is a single burst whose density is value2.
        /// </summary>
        public bool TriggerBurst(double startMs, double mode, double amount)
        {
            if (timeline == null || !double.IsFinite(startMs)) return false;
            if (double.IsFinite(mode) && mode > 0)
            {
                double duration = double.IsFinite(amount) && amount > 0 ? amount : 100.0;
                continuousEndMs = Math.Max(continuousEndMs, startMs + duration);
                return true;
            }
            int count = double.IsFinite(amount) && amount >= 1 ? (int)Math.Round(amount) : 1;
            SpawnMany(startMs, count, unchecked((int)emissionSerial++));
            return true;
        }
        void Reset(double timeMs)
        {
            HideAll();
            previousMs = double.NaN;
            continuousEndMs = double.NegativeInfinity;
            nextCallback = 0;
            emissionSerial = 0;
            while (nextCallback < callbacks.Count)
            {
                VsmEvent e = callbacks[nextCallback];
                if (e.StartMs > timeMs + 0.0001) break;
                if (PlauditeBurstGimmick.TryCreatePlan(e, out var plan) &&
                    plan.Continuous)
                {
                    continuousEndMs = e.StartMs + plan.DurationMs;
                }
                nextCallback++;
            }
        }

        bool ProcessCrossedCallbacks(double timeMs)
        {
            bool startedContinuous = false;
            while (nextCallback < callbacks.Count)
            {
                VsmEvent e = callbacks[nextCallback];
                if (e.StartMs > timeMs) break;
                nextCallback++;
                if (!PlauditeBurstGimmick.TryCreatePlan(e, out var plan))
                    continue;
                if (plan.Continuous)
                {
                    continuousEndMs = e.StartMs + plan.DurationMs;
                    startedContinuous |= plan.DurationMs > 0.0001;
                }
                else if (plan.Count > 0)
                {
                    SpawnMany(timeMs, plan.Count, e.Order);
                }
            }
            return startedContinuous;
        }

        bool IsContinuousActive(double timeMs)
            => timeMs < continuousEndMs - 0.0001;

        void SpawnMany(double timeMs, int count, int eventOrder)
        {
            double speedMultiplier = Play.ModRead.At(Mods, timeline, 
                "pburstspeed", timeMs, 1.0);
            int limit = Math.Min(count, PlauditeBurstGimmick.MaxCount);
            for (int i = 0; i < limit; i++)
            {
                uint seed = unchecked((uint)eventOrder * 65537u
                    + (uint)i * 257u);
                Spawn(timeMs, seed, speedMultiplier);
            }
        }

        void SpawnOne(double timeMs)
        {
            double speedMultiplier = Play.ModRead.At(Mods, timeline, 
                "pburstspeed", timeMs, 1.0);
            uint seed = unchecked((uint)emissionSerial++ * 2654435761u
                + (uint)Math.Floor(timeMs * 16.0));
            Spawn(timeMs, seed, speedMultiplier);
        }

        void Spawn(double timeMs, uint seed, double speedMultiplier)
        {
            Particle particle = Take();
            particle.Active = true;
            particle.X = PlauditeBurstGimmick.SpawnX(seed);
            particle.YDown = PlauditeBurstGimmick.SpawnYDown;
            particle.Speed = PlauditeBurstGimmick.Speed(seed, speedMultiplier);
            particle.AgeSeconds = 0.0;
            particle.Alpha = 1f;
            particle.Frame = PlauditeBurstGimmick.Frame(seed);
        }

        Particle Take()
        {
            for (int i = 0; i < pool.Count; i++)
                if (!pool[i].Active) return pool[i];
            var go = new GameObject("plaudite-burst" + pool.Count);
            go.transform.SetParent(root, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = RenderPriority.PlauditeBurst;
            if (jacketMaterial != null)
                renderer.sharedMaterial = jacketMaterial;
            renderer.enabled = false;
            var particle = new Particle { Renderer = renderer };
            pool.Add(particle);
            return particle;
        }

        void UpdateParticles(double deltaMs)
        {
            if (deltaMs <= 0.0) return;
            double deltaSeconds = deltaMs / 1000.0;
            for (int i = 0; i < pool.Count; i++)
            {
                Particle particle = pool[i];
                if (!particle.Active) continue;
                particle.AgeSeconds += deltaSeconds;
                particle.YDown += particle.Speed
                    * PlauditeBurstGimmick.PositionScale * deltaSeconds;
                particle.Alpha = PlauditeBurstGimmick.Alpha(particle.AgeSeconds);
                if (particle.Alpha <= 0.001f || particle.YDown > 230.0)
                {
                    particle.Active = false;
                    particle.Renderer.enabled = false;
                }
            }
        }

        void DrawParticles()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                Particle particle = pool[i];
                if (!particle.Active || particle.Renderer == null)
                {
                    if (particle.Renderer != null)
                        particle.Renderer.enabled = false;
                    continue;
                }
                Sprite sprite = frames[Mathf.Clamp(particle.Frame, 0, 3)];
                particle.Renderer.sprite = sprite;
                particle.Renderer.transform.localPosition = new Vector3(
                    (float)particle.X, (float)(180.0 - particle.YDown),
                    -i * 0.000001f);
                particle.Renderer.color = new Color(1f, 1f, 1f, particle.Alpha);
                particle.Renderer.enabled = sprite != null && particle.Alpha > 0.001f;
            }
        }

        void HideAll()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                if (pool[i].Renderer != null)
                    pool[i].Renderer.enabled = false;
            }
        }

        void UpdateJacketTexture(double timeMs)
        {
            Texture2D next = null;
            if (jacketCatalog != null)
            {
                var choice = jacketCatalog.Resolve(timeline, timeMs, Mods);
                next = choice.Kind == BackgroundJacketKind.Builtin
                    ? skin != null ? skin.BuiltinJacket(choice.Builtin) : null
                    : skin != null ? skin.Jacket(choice.Path) : null;
            }
            if (next == jacketTexture) return;
            jacketTexture = next;
            if (jacketMaterial != null)
                jacketMaterial.SetTexture("_JacketTex",
                    jacketTexture != null
                        ? jacketTexture
                        : Texture2D.whiteTexture);
        }
    }
}
