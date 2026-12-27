using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Custom Gimmicks sc_firework. It rebuilds visible flights/fragments from chart time, then
    /// reproduces the renderer's per-colour inverse mask before normal alpha-compositing it.
    /// </summary>
    public sealed class GimmickFireworkLayer
    {
        const int Width = 320;
        const int Height = 180;
        const int PixelCount = Width * Height;

        VsmTimeline indexedTimeline;
        FireworkGimmick.Index index;

        sealed class DrawItem
        {
            public FireworkPlan Plan;
            public bool Burst;
            public bool HasColor;
            public int StarRgb;
            public int BurstRgb;
        }

        /// <summary>A firework spawned by call_callback_mod rather than by a chart event.</summary>
        sealed class ScriptedFirework
        {
            public FireworkPlan Plan;
            public bool HasColor;
            public int StarRgb;
            public int BurstRgb;
        }

        sealed class ColorGroup
        {
            public int Rgb;
            public readonly List<DrawItem> Items = new List<DrawItem>(32);
        }

        readonly Transform root;
        readonly SpriteRenderer output;
        readonly Texture2D outputTexture;
        readonly Sprite outputSprite;
        readonly Texture2D starTexture;
        // At 1:1 scale the coverage of each unrotated fragment is a translated sprite.
        readonly (int x, int y, Color32 pixel)[][] stamps = new (int, int, Color32)[4][];
        readonly Vector2Int[] fragmentSizes = new Vector2Int[4];
        readonly Color32[] starPixels;
        readonly Color32[][] fragmentPixels = new Color32[4][];
        readonly byte[] maskRed = new byte[PixelCount];
        readonly byte[] maskGreen = new byte[PixelCount];
        readonly float[] accumRed = new float[PixelCount];
        readonly float[] accumGreen = new float[PixelCount];
        readonly float[] accumBlue = new float[PixelCount];
        readonly float[] accumAlpha = new float[PixelCount];
        readonly Color32[] outputPixels = new Color32[PixelCount];
        readonly List<DrawItem> visible = new List<DrawItem>(64);
        readonly List<DrawItem> itemPool = new List<DrawItem>(64);
        readonly List<ColorGroup> groupPool = new List<ColorGroup>(8);
        readonly Dictionary<int, ColorGroup> groupByColor =
            new Dictionary<int, ColorGroup>();
        bool visibleState = true;

        public GimmickFireworkLayer(Transform parent, SkinProvider skin)
        {
            var go = new GameObject("GimmickFireworks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.00002f);
            root = go.transform;

            outputTexture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = "GimmickFireworkComposite",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            ClearOutputTexture();
            outputSprite = Sprite.Create(outputTexture,
                new Rect(0f, 0f, Width, Height), Vector2.zero, 1f, 0,
                SpriteMeshType.FullRect);
            outputSprite.name = "GimmickFireworkComposite";

            var outputObject = new GameObject("composite");
            outputObject.transform.SetParent(root, false);
            output = outputObject.AddComponent<SpriteRenderer>();
            output.sprite = outputSprite;
            output.color = Color.white;
            output.sortingOrder = RenderPriority.Fireworks;
            output.enabled = false;

            starTexture = skin != null ? skin.FireworkStar() : null;
            starPixels = starTexture != null ? starTexture.GetPixels32() : null;
            for (int i = 0; i < fragmentPixels.Length; i++)
            {
                var texture = skin != null ? skin.FireworkParticle(i) : null;
                if (texture == null) continue;
                fragmentPixels[i] = texture.GetPixels32();
                fragmentSizes[i] = new Vector2Int(texture.width, texture.height);
                int side = (int)FireworkGimmick.FragmentArtSize;
                if (texture.width != side || texture.height != side) continue;
                var stamp = new List<(int, int, Color32)>();
                for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    var pixel = fragmentPixels[i][(side - 1 - y) * side + x];
                    if (pixel.a > 1) stamp.Add((x - side/2, y - side/2, pixel));
                }
                stamps[i] = stamp.ToArray();
            }
            root.gameObject.SetActive(false);
        }

        public int VisibleCount { get; private set; }
        public int GroupCount { get; private set; }
        public int OpaquePixelCount { get; private set; }
        public bool HasArtwork => starPixels != null && fragmentPixels[0] != null;

        public void SetVisible(bool value)
        {
            visibleState = value;
            if (!value)
            {
                Hide();
                root.gameObject.SetActive(false);
            }
        }

        readonly List<ScriptedFirework> scripted = new List<ScriptedFirework>();
        VsmTimeline scriptedTimeline;
        uint scriptedSeed = 1u;
        int scriptedStarRgb = -1;
        int scriptedBurstRgb = -1;

        /// <summary>
        /// call_callback_mod("sc_firework"). value1 is the climb in beats (0 or less bursts right
        /// away) and value2 the burst height, with non-positive meaning "pick the random range".
        /// </summary>
        public bool TriggerFirework(VsmTimeline timeline, double startMs, double climbBeats,
            double burstY)
        {
            if (timeline == null || !double.IsFinite(startMs)) return false;
            if (!ReferenceEquals(scriptedTimeline, timeline))
            {
                scripted.Clear();
                scriptedTimeline = timeline;
            }

            FireworkPlan plan = FireworkGimmick.CreateScripted(timeline, startMs, climbBeats,
                burstY, scriptedSeed);
            scriptedSeed = unchecked(scriptedSeed * 1664525u + 1013904223u);
            scripted.Add(new ScriptedFirework
            {
                Plan = plan,
                HasColor = scriptedStarRgb >= 0 || scriptedBurstRgb >= 0,
                StarRgb = scriptedStarRgb >= 0 ? scriptedStarRgb : FireworkGimmick.DefaultColor,
                BurstRgb = scriptedBurstRgb >= 0 ? scriptedBurstRgb : FireworkGimmick.DefaultColor,
            });
            return true;
        }

        /// <summary>
        /// call_callback_mod("sc_firework_color"). Affects fireworks launched afterwards, matching
        /// the "adjusts the next firework" wording of the reference.
        /// </summary>
        public void SetScriptColors(double starRgb, double burstRgb)
        {
            if (double.IsFinite(starRgb) && starRgb >= 0)
                scriptedStarRgb = (int)Math.Clamp(Math.Round(starRgb), 0, 16777215);
            if (double.IsFinite(burstRgb) && burstRgb >= 0)
                scriptedBurstRgb = (int)Math.Clamp(Math.Round(burstRgb), 0, 16777215);
        }

        /// <summary>Drops script state; call when a chart starts or restarts.</summary>
        public void ResetScriptTriggers()
        {
            scripted.Clear();
            scriptedTimeline = null;
            scriptedStarRgb = -1;
            scriptedBurstRgb = -1;
            scriptedSeed = 1u;
        }
        public void Render(VsmTimeline timeline, double timeMs)
        {
            if (!visibleState || timeline == null || !double.IsFinite(timeMs) ||
                !string.Equals(timeline.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase) ||
                starPixels == null)
            {
                Hide();
                return;
            }

            visible.Clear();
            int itemCount = 0;
            if (!ReferenceEquals(indexedTimeline, timeline))
            {
                index = new FireworkGimmick.Index(timeline);
                indexedTimeline = timeline;
            }
            for (int i = index.FirstCandidate(timeMs); i < index.Count && itemCount < 64; i++)
            {
                var plan = index[i];
                if (plan.LaunchMs > timeMs) break;
                if (timeMs >= plan.BurstMs + FireworkGimmick.FragmentLifetimeMs)
                    continue;
                DrawItem item;
                if (itemCount < itemPool.Count)
                {
                    item = itemPool[itemCount];
                }
                else
                {
                    item = new DrawItem();
                    itemPool.Add(item);
                }
                itemCount++;
                item.Plan = plan;
                item.Burst = timeMs >= plan.BurstMs;
                item.HasColor = false;
                visible.Add(item);
            }

            if (!ReferenceEquals(scriptedTimeline, timeline))
            {
                scripted.Clear();
                scriptedTimeline = timeline;
            }
            for (int i = scripted.Count - 1; i >= 0; i--)
                if (timeMs >= scripted[i].Plan.BurstMs + FireworkGimmick.FragmentLifetimeMs)
                    scripted.RemoveAt(i);
            for (int i = 0; i < scripted.Count; i++)
            {
                ScriptedFirework entry = scripted[i];
                if (timeMs < entry.Plan.LaunchMs) continue;
                DrawItem item;
                if (itemCount < itemPool.Count) item = itemPool[itemCount];
                else
                {
                    item = new DrawItem();
                    itemPool.Add(item);
                }
                itemCount++;
                item.Plan = entry.Plan;
                item.Burst = timeMs >= entry.Plan.BurstMs;
                item.HasColor = entry.HasColor;
                item.StarRgb = entry.StarRgb;
                item.BurstRgb = entry.BurstRgb;
                visible.Add(item);
            }


            if (visible.Count == 0)
            {
                Hide();
                return;
            }
            if (visible.Count > 64)
                visible.RemoveRange(64, visible.Count - 64);
            visible.Sort(CompareDrawOrder);

            FireworkColors currentColors = index.At(timeMs);
            groupByColor.Clear();
            int groupCount = 0;
            for (int i = 0; i < visible.Count; i++)
            {
                DrawItem item = visible[i];
                int rgb = item.HasColor
                    ? (item.Burst ? item.BurstRgb : item.StarRgb)
                    : item.Burst
                        ? index.At(item.Plan.BurstMs).BurstRgb
                        : currentColors.StarRgb;
                if (!groupByColor.TryGetValue(rgb, out ColorGroup group))
                {
                    if (groupCount < groupPool.Count)
                    {
                        group = groupPool[groupCount];
                        group.Items.Clear();
                    }
                    else
                    {
                        group = new ColorGroup();
                        groupPool.Add(group);
                    }
                    groupCount++;
                    group.Rgb = rgb;
                    groupByColor.Add(rgb, group);
                }
                group.Items.Add(item);
            }

            if (groupCount == 1)
            {
                // No inter-group alpha compositing needed for a single tint.
                DrawGroup(groupPool[0], timeMs);
                Color32 tint = SlashGimmick.Color(groupPool[0].Rgb, false);
                OpaquePixelCount = 0;
                for (int i = 0; i < PixelCount; i++)
                {
                    byte alpha = maskGreen[i];
                    if (alpha == 0) { outputPixels[i] = default; continue; }
                    int red = maskRed[i];
                    outputPixels[i] = new Color32((byte)((tint.r * red + 127) / 255),
                        (byte)((tint.g * red + 127) / 255), (byte)((tint.b * red + 127) / 255), alpha);
                    OpaquePixelCount++;
                }
                Upload(groupCount);
                return;
            }

            Array.Clear(accumRed, 0, PixelCount);
            Array.Clear(accumGreen, 0, PixelCount);
            Array.Clear(accumBlue, 0, PixelCount);
            Array.Clear(accumAlpha, 0, PixelCount);

            for (int g = 0; g < groupCount; g++)
            {
                ColorGroup group = groupPool[g];
                DrawGroup(group,timeMs);
                CompositeMask(group.Rgb);
            }

            OpaquePixelCount = 0;
            for (int i = 0; i < PixelCount; i++)
            {
                float a = accumAlpha[i];
                if (a <= 0.0001f)
                {
                    outputPixels[i] = default;
                    continue;
                }
                float inverse = 1f / a;
                outputPixels[i] = new Color32(
                    Byte(accumRed[i] * inverse),
                    Byte(accumGreen[i] * inverse),
                    Byte(accumBlue[i] * inverse),
                    Byte(a));
                OpaquePixelCount++;
            }

            Upload(groupCount);
        }

        void DrawGroup(ColorGroup group, double timeMs)
        {
            Array.Clear(maskRed, 0, PixelCount);
            Array.Clear(maskGreen, 0, PixelCount);
            for (int i = 0; i < group.Items.Count; i++)
                DrawToMask(group.Items[i], timeMs);
        }

        void Upload(int groupCount)
        {
            outputTexture.SetPixels32(outputPixels);
            outputTexture.Apply(false, false);
            VisibleCount = visible.Count;
            GroupCount = groupCount;
            root.gameObject.SetActive(true);
            output.enabled = OpaquePixelCount > 0;
        }

        static int CompareDrawOrder(DrawItem a, DrawItem b)
        {
            int kind = a.Burst.CompareTo(b.Burst);
            if (kind != 0) return kind;
            double ta = a.Burst ? a.Plan.BurstMs : a.Plan.LaunchMs;
            double tb = b.Burst ? b.Plan.BurstMs : b.Plan.LaunchMs;
            return ta.CompareTo(tb);
        }

        void DrawToMask(DrawItem item, double timeMs)
        {
            if (!item.Burst)
            {
                double q = FireworkGimmick.FlightScale(item.Plan, timeMs);
                double y = FireworkGimmick.FlightPositionY(item.Plan, timeMs);
                float size = (float)(FireworkGimmick.StarArtSize * (2.0 - q));
                Rasterize(starPixels, starTexture.width, starTexture.height,
                    (float)item.Plan.X, (float)y, size, size,
                    (float)(360.0 * q), 1f);
                return;
            }

            for (int particle = 0; particle < FireworkGimmick.FragmentCount; particle++)
            {
                if (!FireworkGimmick.TrySampleFragment(item.Plan, particle, timeMs,
                        out float x, out float y, out int frame, out float alpha) ||
                    alpha <= 1f / 255f)
                    continue;
                var pixels = fragmentPixels[frame];
                if (pixels == null) continue;
                var stamp = stamps[frame];
                if (stamp != null)
                {
                    int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y);
                    // Near texel boundaries preserve the reference float rounding.
                    if (x-cx > .00001f && x-cx < .99999f && y-cy > .00001f && y-cy < .99999f)
                    {
                        foreach (var p in stamp)
                        {
                            int px = cx + p.x, py = cy + p.y;
                            if ((uint)px < Width && (uint)py < Height)
                                BlendPixel(p.pixel, (Height - 1 - py) * Width + px, alpha);
                        }
                        continue;
                    }
                }
                var size = fragmentSizes[frame];
                Rasterize(pixels, size.x, size.y, x, y,
                    FireworkGimmick.FragmentArtSize, FireworkGimmick.FragmentArtSize,
                    0f, alpha);
            }
        }

        void Rasterize(Color32[] source, int sourceWidth, int sourceHeight,
            float centerX, float centerY, float drawWidth, float drawHeight,
            float angleDegrees, float alphaScale)
        {
            if (source == null || sourceWidth <= 0 || sourceHeight <= 0 ||
                drawWidth <= 0f || drawHeight <= 0f || alphaScale <= 0f)
                return;

            if (angleDegrees == 0f)
            {
                // Fragments never rotate. Sample only the covered rectangle, one row at a time.
                int x0 = Math.Max(0, (int)Math.Floor(centerX - drawWidth * .5f));
                int x1 = Math.Min(Width, (int)Math.Ceiling(centerX + drawWidth * .5f));
                if (x0 >= x1) return;
                int y0 = Math.Max(0, (int)Math.Floor(centerY - drawHeight * .5f));
                int y1 = Math.Min(Height, (int)Math.Ceiling(centerY + drawHeight * .5f));
                for (int y = y0; y < y1; y++)
                {
                    float v = (y + .5f - centerY) / drawHeight + .5f;
                    if (v < 0 || v >= 1) continue;
                    int row = (sourceHeight - 1 - Math.Min(sourceHeight - 1, (int)(v * sourceHeight))) * sourceWidth;
                    for (int x = x0; x < x1; x++)
                    {
                        float u = (x + .5f - centerX) / drawWidth + .5f;
                        if (u < 0 || u >= 1) continue;
                        BlendPixel(source[row + Math.Min(sourceWidth - 1, (int)(u * sourceWidth))],
                            (Height - 1 - y) * Width + x, alphaScale);
                    }
                }
                return;
            }

            double radians = -angleDegrees * Math.PI / 180.0;
            float cos = (float)Math.Cos(radians);
            float sin = (float)Math.Sin(radians);
            float reach = 0.5f * Mathf.Sqrt(drawWidth * drawWidth + drawHeight * drawHeight) + 1f;
            int left = Mathf.Max(0, Mathf.FloorToInt(centerX - reach));
            int right = Mathf.Min(Width - 1, Mathf.CeilToInt(centerX + reach));
            int top = Mathf.Max(0, Mathf.FloorToInt(centerY - reach));
            int bottom = Mathf.Min(Height - 1, Mathf.CeilToInt(centerY + reach));

            for (int py = top; py <= bottom; py++)
            {
                float localY = py + 0.5f - centerY;
                for (int px = left; px <= right; px++)
                {
                    float localX = px + 0.5f - centerX;
                    float sourceX = localX * cos - localY * sin;
                    float sourceY = localX * sin + localY * cos;
                    float u = sourceX / drawWidth + 0.5f;
                    float v = sourceY / drawHeight + 0.5f;
                    if (u < 0f || u >= 1f || v < 0f || v >= 1f) continue;

                    int sx = Mathf.Min(sourceWidth - 1, Mathf.FloorToInt(u * sourceWidth));
                    int rowDown = Mathf.Min(sourceHeight - 1,
                        Mathf.FloorToInt(v * sourceHeight));
                    Color32 colour = source[(sourceHeight - 1 - rowDown) * sourceWidth + sx];
                    BlendPixel(colour, (Height - 1 - py) * Width + px, alphaScale);
                }
            }
        }

        void BlendPixel(Color32 colour, int index, float alphaScale)
        {
            float sourceAlpha = colour.a / 255f * alphaScale;
            if (sourceAlpha <= 1f / 255f) return;

            float destinationRed = maskRed[index] / 255f;
            float destinationGreen = maskGreen[index] / 255f;
            float sourceRed = colour.r / 255f;
            maskRed[index] = Byte(
                (1f - destinationRed) * sourceRed
                + (1f - sourceRed) * destinationRed);
            maskGreen[index] = Byte(
                (1f - destinationGreen) * sourceAlpha
                + (1f - sourceAlpha) * destinationGreen);
        }

        void CompositeMask(int rgb)
        {
            Color32 tint = SlashGimmick.Color(rgb, false);
            float tr = tint.r / 255f;
            float tg = tint.g / 255f;
            float tb = tint.b / 255f;

            for (int i = 0; i < PixelCount; i++)
            {
                float red = maskRed[i] / 255f;
                float sourceAlpha = maskGreen[i] / 255f;
                if (red <= 0f && sourceAlpha <= 0f) continue;
                float remain = 1f - sourceAlpha;
                accumRed[i] = tr * red * sourceAlpha + accumRed[i] * remain;
                accumGreen[i] = tg * red * sourceAlpha + accumGreen[i] * remain;
                accumBlue[i] = tb * red * sourceAlpha + accumBlue[i] * remain;
                accumAlpha[i] = sourceAlpha + accumAlpha[i] * remain;
            }
        }

        void Hide()
        {
            VisibleCount = 0;
            GroupCount = 0;
            OpaquePixelCount = 0;
            if (output != null) output.enabled = false;
        }

        void ClearOutputTexture()
        {
            for (int i = 0; i < outputPixels.Length; i++)
                outputPixels[i] = default;
            outputTexture.SetPixels32(outputPixels);
            outputTexture.Apply(false, false);
        }

        static byte Byte(float value)
            => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
    }
}
