using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// World-space renderer for Custom Gimmicks chart text. The original creates
    /// o_text_displayer(_ext) at depth -10 with a normal Draw event, so this layer uses
    /// RenderPriority.Text and is intentionally captured by the gameplay camera.
    /// </summary>
    public sealed class TextLayer
    {
        sealed class TrackView
        {
            public GameObject Root;
            public string LayoutContent;
            public double LayoutMaxRowChars;
            public double LayoutLineSeparation;
            public TextHorizontalAlignment LayoutHorizontal;
            public TextVerticalAlignment LayoutVertical;
            public Rect LocalBounds;
            public bool HasLayout;
            public bool SeenThisFrame;
            public TextMesh FallbackText;
            public Renderer FallbackRenderer;
            public readonly List<SpriteRenderer> Glyphs = new List<SpriteRenderer>();
            public int ActiveGlyphs;
        }

        internal int CanvasCount { get; private set; }
        internal TextRenderSnapshot CanvasText(int i, out Rect bounds)
        {
            var sample = snapshotBuffer[i];
            bounds = views[sample.Id].LocalBounds;
            return sample;
        }

        internal void DrawCanvasText(int index,ModernUi ui,Vector2 anchor)
        {
            var s=snapshotBuffer[index];
            var view=views[s.Id];
            if (!view.Root.activeSelf) return;
            for (int i=0;i<view.ActiveGlyphs;i++)
            {
                var g=view.Glyphs[i];
                var p=g.transform.localPosition;
                Rect r=g.sprite.rect;
                ChartEditorView.DrawCanvasSprite(g.sprite,new Rect(anchor.x+p.x,anchor.y-p.y,r.width,r.height),g.color);
            }
            if (view.FallbackText!=null)
            {
                var dest=view.LocalBounds;
                dest.position+=anchor;
                ui.Label(view.FallbackText.text,dest,12/ui.Scale,view.FallbackText.color,
                    false,Anchor(s.HorizontalAlignment,s.VerticalAlignment));
            }
        }

        readonly Transform container;
        readonly BitmapFont bitmapFont;
        readonly Dictionary<char, Sprite> glyphSprites = new Dictionary<char, Sprite>();
        readonly Dictionary<string, TrackView> views =
            new Dictionary<string, TrackView>(StringComparer.OrdinalIgnoreCase);
        TextRenderSnapshot[] snapshotBuffer = Array.Empty<TextRenderSnapshot>();
        Font fallbackFont;
        TextCatalog catalog = TextCatalog.Empty();

        public TextLayer(Transform parent, string contentRoot)
        {
            var root = new GameObject("CustomGimmickText");
            root.transform.SetParent(parent, false);
            container = root.transform;
            if (!string.IsNullOrEmpty(contentRoot))
            {
                string fonts = Path.Combine(contentRoot, "fonts");
                bitmapFont = BitmapFont.Load(
                    Path.Combine(fonts, "fnt_monacovs.png"),
                    Path.Combine(fonts, "fnt_monacovs.txt"), false);
            }
        }

        public bool HasText => catalog.Tracks.Count > 0;
        public bool UsesBitmapFont => bitmapFont != null && bitmapFont.Valid;

        public void SetCatalog(TextCatalog textCatalog)
        {
            catalog = textCatalog ?? TextCatalog.Empty();
            if (snapshotBuffer.Length < catalog.Tracks.Count)
                Array.Resize(ref snapshotBuffer, catalog.Tracks.Count);
            ClearViews();
        }

        public void SetVisible(bool visible)
        {
            if (container != null && container.gameObject.activeSelf != visible)
                container.gameObject.SetActive(visible);
        }

        public void Render(VsmTimeline timeline, double timeMs,
            Play.ModValueStore store = null)
        {
            CanvasCount = 0;
            if (timeline == null || catalog.Tracks.Count == 0)
            {
                HideViews();
                return;
            }

            foreach (var pair in views)
                pair.Value.SeenThisFrame = false;

            double beat = timeline.BeatAtTime(timeMs);
            int count = catalog.SampleInto(timeline, beat, timeMs, snapshotBuffer, store);
            for (int i = 0; i < count; i++)
            {
                var snapshot = snapshotBuffer[i];
                if (!views.TryGetValue(snapshot.Id, out var view))
                {
                    view = new TrackView
                    {
                        Root = new GameObject("Text_" + snapshot.Id),
                    };
                    view.Root.transform.SetParent(container, false);
                    views.Add(snapshot.Id, view);
                }
                view.SeenThisFrame = true;
                UpdateView(view, snapshot);
                CanvasCount++;
            }

            foreach (var pair in views)
                if (!pair.Value.SeenThisFrame)
                    pair.Value.Root.SetActive(false);
        }

        void UpdateView(TrackView view, in TextRenderSnapshot snapshot)
        {
            view.Root.SetActive(true);
            var transform = view.Root.transform;
            transform.localPosition = new Vector3(
                (float)snapshot.X, 180f - (float)snapshot.Y,
                -snapshot.SourceOrder * 0.001f);
            transform.localRotation = Quaternion.Euler(0f, 0f,
                -(float)snapshot.RotationDeg);

            float scale = Math.Max(0f, (float)snapshot.Scale);
            float alpha = Mathf.Clamp01((float)snapshot.Alpha);
            if (scale <= 0.000001f || alpha <= 0.000001f ||
                string.IsNullOrEmpty(snapshot.Content))
            {
                view.Root.SetActive(false);
                return;
            }

            bool layoutChanged = !view.HasLayout
                || !string.Equals(view.LayoutContent, snapshot.Content, StringComparison.Ordinal)
                || view.LayoutMaxRowChars != snapshot.MaxRowChars
                || view.LayoutLineSeparation != snapshot.LineSeparation
                || view.LayoutHorizontal != snapshot.HorizontalAlignment
                || view.LayoutVertical != snapshot.VerticalAlignment;
            if (layoutChanged)
            {
                Rebuild(view, snapshot);
                view.LayoutContent = snapshot.Content;
                view.LayoutMaxRowChars = snapshot.MaxRowChars;
                view.LayoutLineSeparation = snapshot.LineSeparation;
                view.LayoutHorizontal = snapshot.HorizontalAlignment;
                view.LayoutVertical = snapshot.VerticalAlignment;
                view.HasLayout = true;
            }

            var color = ColorFrom(snapshot.ColorRgb, alpha);
            if (view.FallbackText != null)
            {
                view.FallbackText.color = color;
                view.FallbackRenderer.sortingOrder = RenderPriority.Text;
            }
            for (int i = 0; i < view.ActiveGlyphs; i++)
            {
                view.Glyphs[i].color = color;
                view.Glyphs[i].sortingOrder = RenderPriority.Text;
            }

            transform.localScale = new Vector3(scale, scale, 1f);
        }

        void Rebuild(TrackView view, in TextRenderSnapshot snapshot)
        {
            view.LocalBounds = default;
            if (UsesBitmapFont)
            {
                DestroyFallback(view);
                for (int i = 0; i < view.ActiveGlyphs; i++)
                    view.Glyphs[i].gameObject.SetActive(false);
                view.ActiveGlyphs = 0;
                BuildBitmap(view, snapshot);
            }
            else
            {
                DestroyChildren(view.Root.transform);
                view.FallbackText = null;
                view.FallbackRenderer = null;
                view.Glyphs.Clear();
                view.ActiveGlyphs = 0;
                BuildFallback(view, snapshot);
            }
        }

        void BuildBitmap(TrackView view, in TextRenderSnapshot snapshot)
        {
            var lines = WrapLines(snapshot.Content, bitmapFont, snapshot.MaxRowChars);
            float lineHeight = Mathf.Max(1f, bitmapFont.LineHeight);
            float pitch = Mathf.Max(1f, lineHeight + (float)snapshot.LineSeparation);
            float totalHeight = lineHeight + pitch * Mathf.Max(0, lines.Count - 1);
            float top = VerticalTop(snapshot.VerticalAlignment, totalHeight);

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                string line = lines[lineIndex];
                float width = MeasureBitmap(line);
                float penX = HorizontalLeft(snapshot.HorizontalAlignment, width);
                if (width > view.LocalBounds.width)
                    view.LocalBounds = new Rect(penX,top,width,totalHeight);
                float topY = top + lineIndex * pitch;
                for (int i = 0; i < line.Length; i++)
                {
                    char character = line[i];
                    if (!bitmapFont.TryGetGlyph(character, out _, out float advance,
                            out _))
                    {
                        penX += advance > 0f ? advance : 5f;
                        continue;
                    }

                    var sprite = GetGlyphSprite(character);
                    if (sprite == null)
                    {
                        penX += advance > 0f ? advance : 5f;
                        continue;
                    }
                    var renderer = AcquireGlyph(view);
                    renderer.gameObject.SetActive(true);
                    renderer.transform.localPosition = new Vector3(penX, -topY, 0f);
                    renderer.sprite = sprite;
                    renderer.sortingOrder = RenderPriority.Text;
                    penX += advance;
                }
            }
        }

        static SpriteRenderer AcquireGlyph(TrackView view)
        {
            int index = view.ActiveGlyphs++;
            if (index < view.Glyphs.Count) return view.Glyphs[index];
            var go = new GameObject("g");
            go.transform.SetParent(view.Root.transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            view.Glyphs.Add(renderer);
            return renderer;
        }

        static void DestroyFallback(TrackView view)
        {
            if (view.FallbackText == null) return;
            var go = view.FallbackText.gameObject;
            go.SetActive(false);
            UnityEngine.Object.Destroy(go);
            view.FallbackText = null;
            view.FallbackRenderer = null;
        }

        void BuildFallback(TrackView view, in TextRenderSnapshot snapshot)
        {
            EnsureFallbackFont();
            if (fallbackFont == null) return;

            string wrapped = WrapFallback(snapshot.Content, snapshot.MaxRowChars);
            var go = new GameObject("fallback-text");
            go.transform.SetParent(view.Root.transform, false);
            var text = go.AddComponent<TextMesh>();
            text.font = fallbackFont;
            text.fontSize = 10;
            text.characterSize = 1f;
            text.anchor = Anchor(snapshot.HorizontalAlignment, snapshot.VerticalAlignment);
            text.alignment = Alignment(snapshot.HorizontalAlignment);
            text.color = Color.white;
            text.text = wrapped;

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = fallbackFont.material;
            renderer.sortingOrder = RenderPriority.Text;
            float desiredLine = 14f;
            float desiredPitch = Mathf.Max(1f,
                desiredLine + (float)snapshot.LineSeparation);
            int lineCount = Mathf.Max(1, CountLines(wrapped));
            float desiredHeight = desiredLine + desiredPitch * (lineCount - 1);
            float naturalHeight = Mathf.Max(0.0001f, renderer.localBounds.size.y);
            float correction = desiredHeight / naturalHeight;
            text.characterSize = Mathf.Max(0.0001f, text.characterSize * correction);

            float width = renderer.localBounds.size.x;
            view.LocalBounds = new Rect(HorizontalLeft(snapshot.HorizontalAlignment,width),
                VerticalTop(snapshot.VerticalAlignment,desiredHeight),width,desiredHeight);
            view.FallbackText = text;
            view.FallbackRenderer = renderer;
        }

        void EnsureFallbackFont()
        {
            if (fallbackFont != null) return;
            try
            {
                fallbackFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Cascadia Mono", "Consolas", "Microsoft YaHei", "Arial" }, 10);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Infinity/Creating] dynamic text font unavailable: "
                    + ex.Message);
            }
        }

        Sprite GetGlyphSprite(char character)
        {
            if (glyphSprites.TryGetValue(character, out var existing))
                return existing;
            if (!bitmapFont.TryGetGlyph(character, out Rect rect, out _, out _))
                return null;
            var sprite = Sprite.Create(bitmapFont.Sheet, rect, new Vector2(0f, 1f), 1f,
                0, SpriteMeshType.FullRect);
            sprite.name = "TextGlyph_" + (int)character;
            glyphSprites[character] = sprite;
            return sprite;
        }

        float MeasureBitmap(string line)
        {
            float width = 0f;
            for (int i = 0; i < line.Length; i++)
            {
                if (bitmapFont.TryGetGlyph(line[i], out _, out float advance, out _))
                    width += advance;
                else
                    width += 5f;
            }
            return width;
        }

        List<string> WrapLines(string content, BitmapFont font, double maxRowChars)
        {
            bool unlimited = double.IsInfinity(maxRowChars) || double.IsNaN(maxRowChars)
                || maxRowChars >= 100000.0;
            float maxWidth = unlimited
                ? float.MaxValue
                : Mathf.Max(1f, (float)maxRowChars * (float)TextCatalog.GlyphCellWidth);
            var result = new List<string>();
            string[] explicitLines = (content ?? string.Empty)
                .Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ")
                .Split('\n');
            for (int i = 0; i < explicitLines.Length; i++)
            {
                string remaining = explicitLines[i];
                if (remaining.Length == 0)
                {
                    result.Add(string.Empty);
                    continue;
                }
                while (remaining.Length > 0)
                {
                    int take = 0;
                    int lastSpace = -1;
                    float width = 0f;
                    while (take < remaining.Length)
                    {
                        char c = remaining[take];
                        float advance = font.TryGetGlyph(c, out _, out float glyphAdvance, out _)
                            ? glyphAdvance
                            : 5f;
                        if (width + advance > maxWidth && take > 0) break;
                        if (c == ' ') lastSpace = take;
                        width += advance;
                        take++;
                    }
                    if (take >= remaining.Length)
                    {
                        result.Add(remaining);
                        break;
                    }
                    int split = lastSpace > 0 ? lastSpace : take;
                    result.Add(remaining.Substring(0, split).TrimEnd());
                    remaining = remaining.Substring(split).TrimStart(' ');
                }
            }
            if (result.Count == 0) result.Add(string.Empty);
            return result;
        }

        static string WrapFallback(string content, double maxRowChars)
        {
            int width = double.IsInfinity(maxRowChars) || double.IsNaN(maxRowChars)
                ? int.MaxValue
                : Mathf.Max(1, Mathf.RoundToInt((float)maxRowChars));
            var result = new StringBuilder();
            string[] lines = (content ?? string.Empty)
                .Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) result.Append('\n');
                string line = lines[i];
                int at = 0;
                while (at < line.Length)
                {
                    if (at > 0) result.Append('\n');
                    result.Append(line.Substring(at, Mathf.Min(width, line.Length - at)));
                    at += width;
                }
                if (line.Length == 0) { }
            }
            return result.ToString();
        }

        static int CountLines(string text)
        {
            int count = 1;
            for (int i = 0; i < text.Length; i++)
                if (text[i] == '\n') count++;
            return count;
        }

        static float VerticalTop(TextVerticalAlignment alignment, float totalHeight)
        {
            switch (alignment)
            {
                case TextVerticalAlignment.Middle: return -totalHeight * 0.5f;
                case TextVerticalAlignment.Bottom: return -totalHeight;
                default: return 0f;
            }
        }

        static float HorizontalLeft(TextHorizontalAlignment alignment, float width)
        {
            switch (alignment)
            {
                case TextHorizontalAlignment.Center: return -width * 0.5f;
                case TextHorizontalAlignment.Right: return -width;
                default: return 0f;
            }
        }

        static TextAnchor Anchor(TextHorizontalAlignment horizontal,
            TextVerticalAlignment vertical)
        {
            if (vertical == TextVerticalAlignment.Bottom)
                return horizontal == TextHorizontalAlignment.Left ? TextAnchor.LowerLeft
                    : horizontal == TextHorizontalAlignment.Right ? TextAnchor.LowerRight
                    : TextAnchor.LowerCenter;
            if (vertical == TextVerticalAlignment.Middle)
                return horizontal == TextHorizontalAlignment.Left ? TextAnchor.MiddleLeft
                    : horizontal == TextHorizontalAlignment.Right ? TextAnchor.MiddleRight
                    : TextAnchor.MiddleCenter;
            return horizontal == TextHorizontalAlignment.Left ? TextAnchor.UpperLeft
                : horizontal == TextHorizontalAlignment.Right ? TextAnchor.UpperRight
                : TextAnchor.UpperCenter;
        }

        static TextAlignment Alignment(TextHorizontalAlignment horizontal)
        {
            switch (horizontal)
            {
                case TextHorizontalAlignment.Center: return TextAlignment.Center;
                case TextHorizontalAlignment.Right: return TextAlignment.Right;
                default: return TextAlignment.Left;
            }
        }

        static Color ColorFrom(uint rgb, float alpha)
        {
            return new Color32(
                (byte)((rgb >> 16) & 0xFFu),
                (byte)((rgb >> 8) & 0xFFu),
                (byte)(rgb & 0xFFu),
                (byte)Mathf.RoundToInt(alpha * 255f));
        }

        void HideViews()
        {
            foreach (var view in views.Values)
                if (view.Root != null) view.Root.SetActive(false);
        }

        static void DestroyChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        void ClearViews()
        {
            foreach (var view in views.Values)
                if (view.Root != null)
                {
                    view.Root.SetActive(false);
                    UnityEngine.Object.Destroy(view.Root);
                }
            views.Clear();
        }

        public void Clear()
        {
            SetCatalog(TextCatalog.Empty());
        }

        public void Dispose()
        {
            ClearViews();
            foreach (var sprite in glyphSprites.Values)
                if (sprite != null)
                    UnityEngine.Object.Destroy(sprite);
            glyphSprites.Clear();
            if (bitmapFont != null && bitmapFont.Sheet != null)
                UnityEngine.Object.Destroy(bitmapFont.Sheet);
            if (fallbackFont != null)
            {
                UnityEngine.Object.Destroy(fallbackFont.material);
                UnityEngine.Object.Destroy(fallbackFont);
                fallbackFont = null;
            }
            if (container != null)
                UnityEngine.Object.Destroy(container.gameObject);
        }
    }
}
