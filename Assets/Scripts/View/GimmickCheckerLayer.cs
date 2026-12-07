using System;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Draws o_angelstar_checker inside the gameplay camera. It stays opaque like the original
    /// surface: black cells obscure what is behind them, while white cells receive the red tint.
    /// </summary>
    public sealed class GimmickCheckerLayer
    {
        readonly SpriteRenderer renderer;
        readonly Texture2D surface;
        readonly Color32[] pixels =
            new Color32[GimmickChecker.SurfaceWidth * GimmickChecker.SurfaceHeight];
        readonly Texture2D[] frames = new Texture2D[3];
        readonly Color32[][] framePixels = new Color32[3][];
        readonly System.Random random = new System.Random(0x41C64E6D);

        VsmTimeline timeline;
        Sprite sprite;
        double previousMs = double.NegativeInfinity;
        int mode;
        float alpha;
        bool visible = true;
        bool backgroundOnly;
        bool initialized;

        public GimmickCheckerLayer(Transform parent, SkinProvider skin)
        {
            var go = new GameObject("AngelstarChecker");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(160f, 90f, 0f);

            renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = RenderPriority.AngelstarMode0;
            renderer.enabled = false;

            surface = new Texture2D(GimmickChecker.SurfaceWidth, GimmickChecker.SurfaceHeight,
                TextureFormat.RGBA32, false)
            {
                name = "AngelstarCheckerSurface",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            sprite = Sprite.Create(surface,
                new Rect(0f, 0f, GimmickChecker.SurfaceWidth, GimmickChecker.SurfaceHeight),
                new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            sprite.name = "AngelstarCheckerSurface";
            renderer.sprite = sprite;

            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = skin != null ? skin.AngelstarCheckerFrame(i) : null;
                framePixels[i] = frames[i] != null ? frames[i].GetPixels32() : null;
            }
        }

        public void SetChart(VsmTimeline value)
        {
            timeline = value;
            previousMs = double.NegativeInfinity;
            mode = 0;
            alpha = 0f;
            initialized = false;
            renderer.sortingOrder = RenderPriority.AngelstarMode0;
            renderer.color = new Color(1f, 0f, 0f, 0f);
            ApplyVisibility();
        }

        public void Render(VsmTimeline value, double timeMs,
            Play.ModValueStore store = null)
        {
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (timeline == null || !double.IsFinite(timeMs))
            {
                ApplyVisibility();
                return;
            }

            bool seekedBack = initialized && timeMs + 0.0001 < previousMs;
            if (seekedBack)
            {
                mode = 0;
                alpha = 0f;
                initialized = false;
            }

            bool firstFrame = false;
            if (!initialized)
            {
                Rebuild(true);
                initialized = true;
                firstFrame = true;
                if (!timeline.HasActiveEventAt("angelstar_checker_set", timeMs) &&
                    timeline.HasEventStartBetween(
                        "angelstar_checker_set", double.NegativeInfinity, timeMs))
                    Rebuild(false);
            }

            if (!firstFrame &&
                GimmickChecker.ShouldRefresh(timeline, previousMs, timeMs))
                Rebuild(false);

            if (GimmickChecker.TryResolveMode(
                    Play.ModRead.At(store, timeline, "angelstar_checker_mode", timeMs, 0.0), out int nextMode))
                mode = nextMode;
            renderer.sortingOrder = GimmickChecker.PriorityForMode(mode);
            alpha = GimmickChecker.Alpha(timeline, timeMs, store);
            // angelstar_checker_col (IC extension, decimal 0xRRGGBB) replaces the hardcoded red;
            // the default 0xFF0000 is what the reference's hue-0 tint draws.
            Color32 tint = GimmickChecker.ColorAt(timeline, timeMs, store);
            renderer.color = new Color32(tint.r, tint.g, tint.b,
                (byte)Mathf.RoundToInt(alpha * 255f));
            previousMs = timeMs;
            ApplyVisibility();
        }

        /// <summary>call_callback_mod("angelstar_checker_set") — reshuffles the checker surface.</summary>
        public bool TriggerRefresh()
        {
            if (timeline == null) return false;
            Rebuild(false);
            initialized = true;
            return true;
        }
        public void SetVisible(bool value)
        {
            visible = value;
            ApplyVisibility();
        }

        public void SetBackgroundOnly(bool value)
        {
            backgroundOnly = value;
            ApplyVisibility();
        }

        void Rebuild(bool initial)
        {
            for (int row = 0; row < GimmickChecker.Rows; row++)
            {
                for (int column = 0; column < GimmickChecker.Columns; column++)
                {
                    int frameIndex = initial
                        ? GimmickChecker.InitialFrame
                        : random.Next(GimmickChecker.RandomFrameCount);
                    CopyCell(frameIndex, column, row);
                }
            }
            surface.SetPixels32(pixels);
            surface.Apply(false, false);
        }

        void CopyCell(int frameIndex, int column, int row)
        {
            Texture2D source = frames[frameIndex];
            Color32[] sourcePixels = framePixels[frameIndex];
            if (source == null || sourcePixels == null) return;
            int sourceWidth = source.width;
            int sourceHeight = source.height;
            int targetX = column * GimmickChecker.CellSize;
            int targetY = row * GimmickChecker.CellSize;
            for (int y = 0; y < GimmickChecker.CellSize; y++)
            {
                int sy = Math.Min(y, sourceHeight - 1);
                int sourceRow = sy * sourceWidth;
                int targetRow = (targetY + y) * GimmickChecker.SurfaceWidth + targetX;
                for (int x = 0; x < GimmickChecker.CellSize; x++)
                    pixels[targetRow + x] = sourcePixels[sourceRow + Math.Min(x, sourceWidth - 1)];
            }
        }

        void ApplyVisibility()
        {
            bool backgroundAllows =
                !backgroundOnly || renderer.sortingOrder < RenderPriority.Track;
            renderer.enabled = visible && initialized && alpha > 0.001f && backgroundAllows;
        }
    }
}
