using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Pooled o_anycol_slash / o_lorelei_slash renderer. Slash instances are event-driven and
    /// live in the gameplay camera so proxy capture and screen effects see them exactly once.
    /// </summary>
    public sealed class GimmickSlashLayer
    {
        sealed class Instance
        {
            public LineRenderer Line;
            public SlashKind Kind;
            public double StartMs;
            public double CloseSeconds;
            public bool Active;
            public Vector2 A;
            public Vector2 B;
            public Color Color;
        }

        readonly Transform root;
        readonly List<Instance> pool = new List<Instance>(48);
        readonly List<VsmEvent> callbacks = new List<VsmEvent>(64);
        readonly System.Random random = new System.Random(0x5A17C0DE);
        Material normalMaterial;
        Material inverseMaterial;
        VsmTimeline timeline;
        double previousMs = double.NaN;
        int nextCallback;
        bool visible;
        int lrColor = SlashGimmick.DefaultColor;

        public GimmickSlashLayer(Transform parent)
        {
            var go = new GameObject("GimmickSlash");
            go.transform.SetParent(parent, false);
            root = go.transform;
            EnsureMaterials();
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

        public void SetChart(VsmTimeline value)
        {
            timeline = value;
            previousMs = double.NaN;
            nextCallback = 0;
            lrColor = SlashGimmick.DefaultColor;
            callbacks.Clear();
            if (value != null)
            {
                for (int i = 0; i < value.Events.Count; i++)
                {
                    var e = value.Events[i];
                    if (e.Proxy == -1 &&
                        SlashGimmick.IsCallbackEvent(e.Name))
                        callbacks.Add(e);
                }
            }
            HideAll();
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

        public void Render(VsmTimeline value, double timeMs)
        {
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (timeline == null || !double.IsFinite(timeMs))
            {
                HideAll();
                return;
            }
            if (!visible)
            {
                HideAll();
                return;
            }

            if (!double.IsFinite(previousMs) || timeMs + 0.0001 < previousMs)
            {
                ResetCursor(timeMs);
                previousMs = timeMs;
            }

            if (timeMs > previousMs)
            {
                SpawnCrossedCallbacks(timeMs);
                SpawnActiveAnyColor(previousMs, timeMs);
            }
            previousMs = timeMs;
            UpdateInstances(timeMs);
        }

        void SpawnCrossedCallbacks(double timeMs)
        {
            while (nextCallback < callbacks.Count)
            {
                var e = callbacks[nextCallback];
                if (e.StartMs > timeMs) break;
                nextCallback++;
                if (e.Name.Equals("lr_slash_color", StringComparison.OrdinalIgnoreCase) ||
                    e.Name.Equals("lr_slash_col", StringComparison.OrdinalIgnoreCase))
                {
                    lrColor = SlashGimmick.CallbackColor(e, lrColor);
                    continue;
                }
                if (e.Name.Equals("slash_anycol_new", StringComparison.OrdinalIgnoreCase))
                {
                    int color = SlashGimmick.CallbackColor(e, CurrentAnyColor(timeMs));
                    SpawnAnyColor(e.StartMs, SlashGimmick.CallbackCount(e), color);
                }
                else if (e.Name.Equals("lr_slash", StringComparison.OrdinalIgnoreCase))
                {
                    int color = SlashGimmick.CallbackColor(e, lrColor);
                    SpawnLeftRight(e.StartMs, SlashGimmick.CallbackCount(e), color);
                }
            }
        }

        void SpawnActiveAnyColor(double previous, double current)
        {
            bool active = timeline.HasActiveEventAt("slash_anycol", current);
            bool crossed = timeline.HasEventStartBetween("slash_anycol", previous, current);
            if (!active && !crossed) return;
            if (timeline.ValueAt("slash_anycol", current, 0.0) <= 0.0) return;
            SpawnAnyColor(current, 1, CurrentAnyColor(current));
        }

        int CurrentAnyColor(double timeMs)
        {
            int rgb = (int)Math.Round(timeline.ValueAt(
                "set_slash_col", timeMs, SlashGimmick.DefaultColor));
            bool swap = Math.Abs(timeline.ValueAt(
                "col_convertion", timeMs, 0.0)) > 0.0001;
            Color32 color = SlashGimmick.Color(rgb, swap);
            return (color.r << 16) | (color.g << 8) | color.b;
        }

        void ResetCursor(double timeMs)
        {
            HideAll();
            lrColor = SlashGimmick.DefaultColor;
            nextCallback = 0;
            while (nextCallback < callbacks.Count)
            {
                var e = callbacks[nextCallback];
                if (e.StartMs > timeMs + 0.0001) break;
                if (e.Name.Equals("lr_slash_color", StringComparison.OrdinalIgnoreCase) ||
                    e.Name.Equals("lr_slash_col", StringComparison.OrdinalIgnoreCase))
                    lrColor = SlashGimmick.CallbackColor(e, lrColor);
                nextCallback++;
            }
        }

        void SpawnAnyColor(double startMs, int count, int rgb)
        {
            for (int i = 0; i < count; i++)
            {
                var instance = Take();
                instance.Kind = SlashKind.AnyColor;
                instance.StartMs = startMs;
                instance.CloseSeconds = SlashGimmick.CloseSeconds(
                    timeline, "slash_anycol_close_time", startMs);
                instance.A = new Vector2(-6f, (float)(random.NextDouble() * 180.0));
                instance.B = new Vector2(326f, (float)(random.NextDouble() * 180.0));
                Configure(instance, rgb);
            }
        }

        void SpawnLeftRight(double startMs, int count, int rgb)
        {
            for (int i = 0; i < count; i++)
            {
                var instance = Take();
                instance.Kind = SlashKind.LeftRight;
                instance.StartMs = startMs;
                instance.CloseSeconds = SlashGimmick.CloseSeconds(
                    timeline, "lr_slash_close_time", startMs);
                float side = random.Next(2) == 0 ? 0f : 207f;
                instance.A = new Vector2(side + (float)(random.NextDouble() * 110.0), -10f);
                instance.B = new Vector2(side + (float)(random.NextDouble() * 110.0), 190f);
                Configure(instance, rgb);
            }
        }

        Instance Take()
        {
            for (int i = 0; i < pool.Count; i++)
                if (!pool[i].Active) return pool[i];
            var go = new GameObject("slash" + pool.Count);
            go.transform.SetParent(root, false);
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = false;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.textureMode = LineTextureMode.Stretch;
            line.sortingOrder = RenderPriority.Slash;
            line.enabled = false;
            var instance = new Instance { Line = line };
            pool.Add(instance);
            return instance;
        }

        void Configure(Instance instance, int rgb)
        {
            var c32 = SlashGimmick.Color(rgb, false);
            instance.Color = new Color(c32.r / 255f, c32.g / 255f, c32.b / 255f, 1f);
            instance.Line.material = rgb == 0 ? normalMaterial : inverseMaterial;
            instance.Line.startColor = instance.Color;
            instance.Line.endColor = instance.Color;
            instance.Active = true;
            instance.Line.enabled = true;
        }

        void UpdateInstances(double timeMs)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                var instance = pool[i];
                if (!instance.Active)
                {
                    instance.Line.enabled = false;
                    continue;
                }
                float width = SlashGimmick.CurrentWidth(
                    timeMs - instance.StartMs, instance.CloseSeconds);
                if (width <= 0.001f)
                {
                    instance.Active = false;
                    instance.Line.enabled = false;
                    continue;
                }
                var line = instance.Line;
                line.startWidth = width;
                line.endWidth = width;
                line.SetPosition(0, new Vector3(instance.A.x, 180f - instance.A.y, 0f));
                line.SetPosition(1, new Vector3(instance.B.x, 180f - instance.B.y, 0f));
                line.enabled = true;
            }
        }

        void HideAll()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                pool[i].Active = false;
                if (pool[i].Line != null) pool[i].Line.enabled = false;
            }
        }

        void EnsureMaterials()
        {
            var normal = Shader.Find("Sprites/Default");
            normalMaterial = normal != null ? new Material(normal) { name = "SlashNormal" } : null;
            var inverse = Shader.Find("InfinityCreating/SlashInvert");
            inverseMaterial = inverse != null ? new Material(inverse) { name = "SlashInvert" } : null;
            if (inverseMaterial == null)
            {
                Debug.LogWarning("[Infinity/Creating] slash invert shader missing; using normal blend");
                inverseMaterial = normalMaterial;
            }
        }
    }
}
