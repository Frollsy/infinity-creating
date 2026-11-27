using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Side strips, their deterministic particle showers, and Astellion's paired screen sparks.
    /// Every effect is rebuilt from elapsed chart time; no per-frame random state is retained.
    /// </summary>
    public sealed class GimmickSideThingLayer
    {
        const int MaxRenderers = 4096;

        readonly Transform root;
        readonly List<VsmEvent> callbacks = new List<VsmEvent>(1024);
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>(1024);
        readonly Sprite sidebar3;
        readonly Sprite sidebar4;
        readonly Sprite[] lorelei = new Sprite[2];
        readonly Sprite trailParticle;
        readonly Sprite astellionSpark;
        VsmTimeline timeline;
        bool visible = true;
        int used;

        public GimmickSideThingLayer(Transform parent, SkinProvider skin)
        {
            var go = new GameObject("GimmickSideThings");
            go.transform.SetParent(parent, false);
            root = go.transform;

            sidebar3 = CreateSprite(skin?.Sidebar3(), "Sidebar3");
            sidebar4 = CreateSprite(skin?.Sidebar4(), "Sidebar4");
            lorelei[0] = CreateSprite(skin?.LoreleiSide(0), "LoreleiSideBlue");
            lorelei[1] = CreateSprite(skin?.LoreleiSide(1), "LoreleiSideRed");
            trailParticle = CreateSprite(skin?.SideTrailParticle(), "SideTrailParticle");
            astellionSpark = CreateSprite(skin?.AstellionSpark(), "AstellionSpark");
            root.gameObject.SetActive(false);
        }

        public bool HasArtwork => sidebar3 != null && sidebar4 != null
            && lorelei[0] != null && lorelei[1] != null
            && trailParticle != null && astellionSpark != null;

        public int ActiveCount => used;

        public void SetVisible(bool value)
        {
            visible = value;
            if (!value)
            {
                HideFrom(0);
                root.gameObject.SetActive(false);
            }
        }

        public void SetChart(VsmTimeline value)
        {
            timeline = value;
            callbacks.Clear();
            if (timeline != null)
            {
                for (int i = 0; i < timeline.Events.Count; i++)
                {
                    VsmEvent e = timeline.Events[i];
                    if (e.Proxy == -1 &&
                        SideThingGimmick.TryResolve(e.Name, out _))
                        callbacks.Add(e);
                }
            }
            HideFrom(0);
            used = 0;
        }

        public void Render(VsmTimeline value, double timeMs)
        {
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (!visible || timeline == null || !double.IsFinite(timeMs))
            {
                HideFrom(0);
                used = 0;
                return;
            }

            int first = LowerBound(timeMs - SideThingGimmick.CallbackLifetimeMs);
            used = 0;
            for (int i = first; i < callbacks.Count; i++)
            {
                VsmEvent e = callbacks[i];
                if (e.StartMs > timeMs + 0.0001) break;
                double age = (timeMs - e.StartMs) / 1000.0;
                if (age < 0.0 || age >= SideThingGimmick.CallbackLifetimeMs / 1000.0)
                    continue;
                if (!SideThingGimmick.TryResolve(e.Name, out SideThingKind kind))
                    continue;
                DrawCallback(kind, e.Order, age);
                if (used >= MaxRenderers) break;
            }

            if (!ReferenceEquals(scriptedTimeline, timeline))
            {
                scripted.Clear();
                scriptedTimeline = timeline;
            }
            for (int i = scripted.Count - 1; i >= 0; i--)
                if (timeMs - scripted[i].StartMs > SideThingGimmick.CallbackLifetimeMs)
                    scripted.RemoveAt(i);
            for (int i = 0; i < scripted.Count; i++)
            {
                ScriptedSideThing entry = scripted[i];
                double age = (timeMs - entry.StartMs) / 1000.0;
                if (age < 0.0 || age >= SideThingGimmick.CallbackLifetimeMs / 1000.0)
                    continue;
                if (used >= MaxRenderers) break;
                DrawCallback(entry.Kind, entry.Order, age);
            }

            HideFrom(used);
            root.gameObject.SetActive(used > 0);
        }

        struct ScriptedSideThing
        {
            public SideThingKind Kind;
            public int Order;
            public double StartMs;
        }

        readonly List<ScriptedSideThing> scripted = new List<ScriptedSideThing>();
        VsmTimeline scriptedTimeline;
        int scriptedCounter;

        /// <summary>
        /// call_callback_mod for the sidething family: unraveling / astellion / apocalypse and the
        /// four lr_sides variants. Returns false when the name is not a sidething gimmick.
        /// </summary>
        public bool TriggerSideThing(string name, double startMs)
        {
            if (!SideThingGimmick.TryResolve(name, out SideThingKind kind)) return false;
            if (!double.IsFinite(startMs)) return false;
            scripted.Add(new ScriptedSideThing
            {
                Kind = kind, Order = scriptedCounter++, StartMs = startMs,
            });
            return true;
        }

        /// <summary>Drops script state; call when a chart starts or restarts.</summary>
        public void ResetScriptTriggers()
        {
            scripted.Clear();
            scriptedTimeline = null;
            scriptedCounter = 0;
        }
        void DrawCallback(SideThingKind kind, int eventOrder, double age)
        {
            if (SideThingGimmick.IsLorelei(kind))
            {
                DrawLorelei(kind, age);
                return;
            }

            if (kind == SideThingKind.Astellion)
            {
                DrawAstellion(kind, eventOrder, age);
                return;
            }

            DrawTrail(kind, eventOrder, age);
            DrawSide(kind, age);
        }

        void DrawLorelei(SideThingKind kind, double age)
        {
            double lifetime = SideThingGimmick.SideLifetimeSeconds(kind);
            if (age < 0.0 || age > lifetime) return;
            Sprite sprite = lorelei[SideThingGimmick.LoreleiFrame(kind)];
            if (sprite == null) return;

            for (int direction = -1; direction <= 1; direction += 2)
            {
                float x = (float)SideThingGimmick.SideX(kind, direction, age);
                float alpha = SideThingGimmick.SideAlpha(kind, age);
                Draw(sprite, RenderPriority.SideThing, x, 90f,
                    new Vector3(direction, 1f, 1f), 0f,
                    new Color(1f, 1f, 1f, alpha));
            }
        }

        void DrawAstellion(SideThingKind kind, int eventOrder, double age)
        {
            if (age < 0.25 && astellionSpark != null)
            {
                float size = 34f * Mathf.Min(1f, (float)age / 0.125f);
                float alpha = age <= 0.125
                    ? 1f
                    : 1f - ((float)age - 0.125f) / 0.125f;
                if (alpha > 0f)
                {
                    for (int direction = -1; direction <= 1; direction += 2)
                    {
                        SideThingGimmick.TrySampleSpark(eventOrder, direction,
                            out SideSparkSample spark);
                        Draw(astellionSpark, RenderPriority.SideSpark,
                            spark.X, spark.Y, Vector3.one * (size / 34f), 0f,
                            Color.HSVToRGB(spark.Hue, 1f, 1f, false)
                                .WithAlpha(alpha));
                    }
                }
            }
            DrawSide(kind, age);
        }

        void DrawTrail(SideThingKind kind, int eventOrder, double age)
        {
            if (trailParticle == null) return;
            int count = SideThingGimmick.TrailEmissionCount(kind);
            for (int direction = -1; direction <= 1; direction += 2)
            {
                for (int emission = 0; emission < count; emission++)
                {
                    if (!SideThingGimmick.TrySampleTrail(kind, eventOrder, direction,
                            emission, age, out SideTrailSample sample))
                        continue;
                    Draw(trailParticle, RenderPriority.SideTrail,
                        sample.X, sample.Y,
                        Vector3.one * (sample.Size / 32f),
                        sample.Angle,
                        Color.HSVToRGB(sample.Hue, 1f, 1f, false)
                            .WithAlpha(sample.Alpha));
                    if (used >= MaxRenderers) return;
                }
            }
        }

        void DrawSide(SideThingKind kind, double age)
        {
            double lifetime = SideThingGimmick.SideLifetimeSeconds(kind);
            if (age < 0.0 || age > lifetime) return;
            Sprite sprite = kind == SideThingKind.Astellion ? sidebar4 : sidebar3;
            if (sprite == null) return;

            for (int direction = -1; direction <= 1; direction += 2)
            {
                float x = (float)SideThingGimmick.SideX(kind, direction, age);
                float alpha = SideThingGimmick.SideAlpha(kind, age);
                if (alpha <= 0f) continue;
                Draw(sprite, RenderPriority.SideThing, x, 90f,
                    new Vector3(direction, 1f, 1f), 0f,
                    new Color(1f, 1f, 1f, alpha));
            }
        }

        void Draw(Sprite sprite, int sortingOrder, float x, float yDown,
            Vector3 scale, float angle, Color color)
        {
            if (sprite == null || color.a <= 0f || used >= MaxRenderers) return;
            EnsurePool(used + 1);
            SpriteRenderer renderer = pool[used++];
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            renderer.color = color;
            renderer.enabled = true;
            renderer.transform.localPosition = new Vector3(
                x, 180f - yDown, -used * 0.000001f);
            renderer.transform.localScale = scale;
            renderer.transform.localRotation =
                Quaternion.Euler(0f, 0f, angle);
        }

        void EnsurePool(int required)
        {
            required = Math.Min(MaxRenderers, required);
            while (pool.Count < required)
            {
                var renderer = new GameObject("side" + pool.Count)
                    .AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(root, false);
                renderer.enabled = false;
                pool.Add(renderer);
            }
        }

        int LowerBound(double startMs)
        {
            int low = 0, high = callbacks.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (callbacks[mid].StartMs < startMs) low = mid + 1;
                else high = mid;
            }
            return low;
        }

        void HideFrom(int first)
        {
            for (int i = Math.Max(0, first); i < pool.Count; i++)
                if (pool[i].enabled) pool[i].enabled = false;
        }

        static Sprite CreateSprite(Texture2D texture, string name)
        {
            if (texture == null) return null;
            var sprite = Sprite.Create(texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }
    }

    static class SideColorExtensions
    {
        public static Color WithAlpha(this Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
