using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>Custom Gimmicks distorted-fate grid, white side lines, and fixed GUI impulses.</summary>
    public sealed class GimmickDfLayer
    {
        sealed class GuiLine
        {
            public bool Right;
            public bool Active;
            public double StartMs;
        }

        readonly Transform root;
        readonly Texture2D sideTexture;
        readonly Texture2D gridTexture;
        readonly Sprite sideSprite;
        readonly Sprite whiteSprite;
        readonly SpriteRenderer leftLine;
        readonly SpriteRenderer rightLine;
        readonly SpriteRenderer whiteBackground;
        readonly Mesh gridMesh;
        readonly MeshRenderer gridRenderer;
        readonly Material gridMaterial;
        readonly List<VsmEvent> sideBursts = new List<VsmEvent>(16);
        readonly List<GuiLine> guiPool = new List<GuiLine>(8);
        readonly Vector3[] gridVertices = new Vector3[4];
        readonly Vector2[] gridUvs = new Vector2[4];
        readonly int[] gridTriangles = { 0, 2, 1, 0, 3, 2 };
        VsmTimeline timeline;
        int nextSideBurst;
        double previousGuiMs = double.NaN;
        float lastGridTop = float.NaN;
        float lastGridBottom = float.NaN;
        bool visible;

        public GimmickDfLayer(Transform parent, SkinProvider skin)
        {
            var go = new GameObject("DistortedFateOverlay");
            go.transform.SetParent(parent, false);
            root = go.transform;

            sideTexture = skin != null ? skin.DfSideLine() : null;
            gridTexture = skin != null ? skin.DfGrid() : null;
            sideSprite = sideTexture != null
                ? Sprite.Create(sideTexture, new Rect(0, 0, sideTexture.width, sideTexture.height),
                    new Vector2(0f, 1f), 1f, 0, SpriteMeshType.FullRect)
                : null;
            var whiteTexture = Texture2D.whiteTexture;
            whiteSprite = Sprite.Create(whiteTexture, new Rect(0, 0, 1, 1),
                new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);

            leftLine = CreateSideLine("df-left");
            rightLine = CreateSideLine("df-right");
            whiteBackground = CreateWhiteBackground();
            gridMesh = new Mesh { name = "DfGridMesh" };
            gridMesh.MarkDynamic();
            var gridGo = new GameObject("df-grid");
            gridGo.transform.SetParent(root, false);
            gridGo.AddComponent<MeshFilter>().sharedMesh = gridMesh;
            gridRenderer = gridGo.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Sprites/Default");
            gridMaterial = null;
            if (shader != null)
            {
                gridMaterial = new Material(shader)
                {
                    name = "DfGrid",
                    mainTexture = gridTexture,
                };
                gridRenderer.sharedMaterial = gridMaterial;
            }
            gridRenderer.sortingOrder = RenderPriority.DfGrid;
            gridRenderer.enabled = false;
        }

        public void SetChart(VsmTimeline value)
        {
            timeline = value;
            nextSideBurst = 0;
            previousGuiMs = double.NaN;
            sideBursts.Clear();
            if (value != null)
            {
                for (int i = 0; i < value.Events.Count; i++)
                {
                    var e = value.Events[i];
                    if (e.Proxy == -1 &&
                        e.Name.Equals("df_sideline2", StringComparison.OrdinalIgnoreCase))
                        sideBursts.Add(e);
                }
            }
            HideGuis();
            if (gridRenderer != null) gridRenderer.enabled = false;
            if (leftLine != null) leftLine.enabled = false;
            if (rightLine != null) rightLine.enabled = false;
            if (whiteBackground != null) whiteBackground.enabled = false;
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
            if (!value) HideGuis();
        }

        public void Render(VsmTimeline value, double timeMs,
            Play.ModValueStore store = null)
        {
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (timeline == null || gridRenderer == null || !visible ||
                !double.IsFinite(timeMs))
                return;

            double side = Math.Clamp(Play.ModRead.At(store, timeline, "df_sideline", timeMs, 0.0), 0.0, 1.0);
            float sideAlpha = Mathf.Clamp01((float)Play.ModRead.At(store, timeline, 
                "df_sideline_alpha", timeMs, 1.0));
            leftLine.transform.localPosition = new Vector3(
                DistortedFateGimmick.SideLineX(side, false), 180f, 0f);
            rightLine.transform.localPosition = new Vector3(
                DistortedFateGimmick.SideLineX(side, true), 180f, 0f);
            leftLine.color = new Color(1f, 1f, 1f, sideAlpha);
            rightLine.color = new Color(1f, 1f, 1f, sideAlpha);
            leftLine.enabled = sideSprite != null && sideAlpha > 0.001f;
            rightLine.enabled = sideSprite != null && sideAlpha > 0.001f;

            float whiteAlpha = Mathf.Clamp01((float)Play.ModRead.At(store, timeline, 
                "df_whitebg", timeMs, 0.0));
            whiteBackground.color = new Color(1f, 1f, 1f, whiteAlpha);
            whiteBackground.enabled = whiteAlpha > 0.001f;

            float gridAlpha = Mathf.Clamp01((float)Play.ModRead.At(store, timeline, 
                "df_grid_alpha", timeMs, 0.0));
            float topValue = (float)Play.ModRead.At(store, timeline, "df_grid_top", timeMs, 0.0);
            float bottomValue = (float)Play.ModRead.At(store, timeline, "df_grid_bottom", timeMs, 0.0);
            float top = 0f;
            float bottom = 0f;
            bool hasGrid = gridAlpha > 0.001f &&
                gridMaterial != null &&
                DistortedFateGimmick.GridBounds(topValue, bottomValue, out top, out bottom);
            gridRenderer.enabled = hasGrid;
            if (hasGrid)
            {
                UpdateGridMesh(top, bottom);
                int rgb = (int)Math.Round(Play.ModRead.At(store, timeline, 
                    "df_grid_col", timeMs, DistortedFateGimmick.DefaultColor));
                Color32 c = SlashGimmick.Color(rgb, false);
                gridMaterial.color = new Color(c.r / 255f, c.g / 255f, c.b / 255f, gridAlpha);
            }
        }

        public void DrawFixed(VsmTimeline value, double timeMs)
        {
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (!visible || timeline == null || !double.IsFinite(timeMs))
            {
                HideGuis();
                return;
            }

            if (!double.IsFinite(previousGuiMs) || timeMs + 0.0001 < previousGuiMs)
            {
                HideGuis();
                nextSideBurst = 0;
                while (nextSideBurst < sideBursts.Count &&
                       sideBursts[nextSideBurst].StartMs <= timeMs + 0.0001)
                    nextSideBurst++;
                previousGuiMs = timeMs;
                return;
            }

            while (nextSideBurst < sideBursts.Count)
            {
                var e = sideBursts[nextSideBurst];
                if (e.StartMs > timeMs + 0.0001) break;
                nextSideBurst++;
                SpawnGui(false, e.StartMs);
                SpawnGui(true, e.StartMs);
            }
            previousGuiMs = timeMs;

            float g = Screen.height / 180f;
            float ox = (Screen.width - 320f * g) * 0.5f;
            for (int i = 0; i < guiPool.Count; i++)
            {
                var line = guiPool[i];
                if (!line.Active) continue;
                double age = timeMs - line.StartMs;
                float alpha = DistortedFateGimmick.SideBurstAlpha(age);
                if (alpha <= 0.001f)
                {
                    line.Active = false;
                    continue;
                }
                float x = DistortedFateGimmick.SideBurstX(line.Right, age);
                GUI.color = new Color(0f, 0f, 0f, alpha);
                GUI.DrawTexture(new Rect(ox + x * g, 0f, Mathf.Max(1f, g),
                    180f * g), sideTexture, ScaleMode.StretchToFill, true);
            }
            GUI.color = Color.white;
        }

        SpriteRenderer CreateSideLine(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sideSprite;
            renderer.sortingOrder = RenderPriority.DfSideLine;
            renderer.enabled = false;
            return renderer;
        }

        SpriteRenderer CreateWhiteBackground()
        {
            var go = new GameObject("df-white");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(160f, 90f, 0.0001f);
            go.transform.localScale = new Vector3(320f, 180f, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = whiteSprite;
            renderer.sortingOrder = RenderPriority.DfWhiteBackground;
            renderer.enabled = false;
            return renderer;
        }

        void UpdateGridMesh(float top, float bottom)
        {
            if (Math.Abs(top - lastGridTop) < 0.0001f &&
                Math.Abs(bottom - lastGridBottom) < 0.0001f)
                return;
            lastGridTop = top;
            lastGridBottom = bottom;
            float yLow = 180f - bottom;
            float yHigh = 180f - top;
            gridVertices[0] = new Vector3(0f, yLow, 0f);
            gridVertices[1] = new Vector3(320f, yLow, 0f);
            gridVertices[2] = new Vector3(320f, yHigh, 0f);
            gridVertices[3] = new Vector3(0f, yHigh, 0f);
            gridMesh.vertices = gridVertices;
            gridMesh.triangles = gridTriangles;
            float vLow = 1f - bottom / 180f;
            float vHigh = 1f - top / 180f;
            gridUvs[0] = new Vector2(0f, vLow);
            gridUvs[1] = new Vector2(1f, vLow);
            gridUvs[2] = new Vector2(1f, vHigh);
            gridUvs[3] = new Vector2(0f, vHigh);
            gridMesh.uv = gridUvs;
            gridMesh.RecalculateBounds();
        }

        /// <summary>call_callback_mod("df_sideline2") — spawns the outward moving pair of lines.</summary>
        public bool TriggerSideLine2(double startMs)
        {
            if (timeline == null || !double.IsFinite(startMs)) return false;
            SpawnGui(false, startMs);
            SpawnGui(true, startMs);
            return true;
        }
        void SpawnGui(bool right, double startMs)
        {
            GuiLine line = null;
            for (int i = 0; i < guiPool.Count; i++)
                if (!guiPool[i].Active) { line = guiPool[i]; break; }
            if (line == null)
            {
                line = new GuiLine();
                guiPool.Add(line);
            }
            line.Right = right;
            line.StartMs = startMs;
            line.Active = true;
        }

        void HideGuis()
        {
            for (int i = 0; i < guiPool.Count; i++)
                guiPool[i].Active = false;
        }
    }
}
