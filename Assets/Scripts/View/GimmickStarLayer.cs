using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// The two Custom Gimmicks star systems: mask particles behind the field and individually
    /// colored HSV-gradient stars in front of the track.
    /// </summary>
    public sealed class GimmickStarLayer
    {
        sealed class Star
        {
            public SpriteRenderer Renderer;
            public bool Mask;
            public bool Active;
            public double X;
            public double Y;
            public double Speed;
            public double AgeSeconds;
            public float Alpha;
            public int Frame;
            public int TopRgb;
            public int BottomRgb;
        }

        readonly Transform root;
        readonly SkinProvider skin;
        readonly Sprite[] frames = new Sprite[4];
        readonly List<Star> pool = new List<Star>(512);
        System.Random random = new System.Random(0x51A7C0DE);
        readonly Material maskJacketMaterial;
        Material defaultStarMaterial;
        VsmTimeline timeline;
        BackgroundJacketCatalog jacketCatalog;
        Texture2D jacketTexture;
        Texture2D readableTexture;
        Color32[] jacketPixels;
        int jacketWidth;
        int jacketHeight;
        double previousMs = double.NaN;
        double maskTimer;
        double colorTimer;
        bool visible;
        bool backgroundOnly;

        public GimmickStarLayer(Transform parent, SkinProvider skin)
        {
            var go = new GameObject("GimmickStars");
            go.transform.SetParent(parent, false);
            root = go.transform;
            this.skin = skin;
            Shader jacketShader = Shader.Find("InfinityCreating/BackgroundJacketMask");
            if (jacketShader != null)
                maskJacketMaterial = new Material(jacketShader) { name = "StarJacketMask" };
            else
                Debug.LogWarning("[Infinity/Creating] star jacket shader missing; using flat fallback");
            for (int i = 0; i < frames.Length; i++)
            {
                Texture2D texture = skin != null ? skin.StarFrame(i) : null;
                if (texture == null) continue;
                frames[i] = Sprite.Create(texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
                frames[i].name = "Star_" + i;
            }
        }

        public bool JacketSamplingReady => jacketPixels != null && jacketWidth > 0 && jacketHeight > 0;
        public bool MaskUsesPixelJacket => maskJacketMaterial != null;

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

        // Set by Render: the star spawn helpers read mods outside the render frame body.
        Play.ModValueStore mods;

        public void SetChart(VsmTimeline value)
        {
            timeline = value;
            previousMs = double.NaN;
            maskTimer = 0.0;
            colorTimer = 0.0;
            Clear();
        }

        public void ConfigureJacket(BackgroundJacketCatalog catalog, VsmTimeline modTimeline)
        {
            jacketCatalog = catalog;
            timeline = modTimeline;
            jacketTexture = null;
            readableTexture = null;
            jacketPixels = null;
            if (maskJacketMaterial != null)
                maskJacketMaterial.SetTexture("_JacketTex", Texture2D.whiteTexture);
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
            if (!value) Clear();
        }

        public void SetBackgroundOnly(bool value)
        {
            backgroundOnly = value;
            for (int i = 0; i < pool.Count; i++)
            {
                var star = pool[i];
                if (star.Renderer != null)
                    star.Renderer.enabled = star.Active &&
                        (!backgroundOnly || star.Mask);
            }
        }

        // Rebuild a bounded history when the editor seeks, including a first paused frame.
        public void RenderPreview(VsmTimeline value, double timeMs)
        {
            if (value != null && visible && double.IsFinite(timeMs) &&
                (!ReferenceEquals(timeline, value) || !double.IsFinite(previousMs) ||
                 timeMs < previousMs || timeMs - previousMs > 250))
            {
                SetChart(value);
                random = new System.Random(0x51A7C0DE);
                previousMs = timeMs - 2000;
                for (int i = 119; i > 0; i--)
                    Advance(timeMs - i * (1000.0 / 60));
            }
            Render(value, timeMs);
        }

        public void Render(VsmTimeline value, double timeMs,
            Play.ModValueStore store = null)
        {
            if (store != null) mods = store;
            if (!ReferenceEquals(timeline, value)) SetChart(value);
            if (timeline == null || !visible || !double.IsFinite(timeMs))
            {
                Clear();
                return;
            }
            if (!double.IsFinite(previousMs) || timeMs + 0.0001 < previousMs)
            {
                Clear();
                previousMs = timeMs;
                return;
            }

            Advance(timeMs);
            DrawCurrent(timeMs);
        }

        void Advance(double timeMs)
        {
            double deltaMs = timeMs - previousMs;
            if (deltaMs > 0.0001)
            {
                double deltaTicks = deltaMs / StarGimmick.TickMs;
                double deltaSeconds = deltaMs / 1000.0;
                double multiplier = Play.ModRead.At(mods, timeline, "starspd_multiplier", timeMs, 1.0);
                double maskAlphaScale = Play.ModRead.At(mods, timeline, "startrans_alpha", timeMs, 1.0);
                double colorAlphaScale = Play.ModRead.At(mods, timeline, "starchgcol_alpha", timeMs, 1.0);
                bool maskActive = Play.ModRead.At(mods, timeline, "active_startrans", timeMs, 0.0) > 0.0;
                bool colorActive = Play.ModRead.At(mods, timeline, "active_starchgcol", timeMs, 0.0) > 0.0;
                UpdateStars(deltaTicks, deltaSeconds, multiplier, maskAlphaScale,
                    colorAlphaScale, maskActive);
                double interval = Play.ModRead.At(mods, timeline, "starspawner_timer", timeMs, 0.0);
                if (interval > 0.0)
                {
                    if (maskActive)
                        SpawnWhileReady(true, ref maskTimer, interval, deltaTicks,
                            multiplier, timeMs);
                    if (colorActive)
                        SpawnWhileReady(false, ref colorTimer, interval, deltaTicks,
                            multiplier, timeMs);
                }
            }
            previousMs = timeMs;
        }

        void UpdateStars(double deltaTicks, double deltaSeconds, double multiplier,
            double maskAlphaScale, double colorAlphaScale, bool maskActive)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                var star = pool[i];
                if (!star.Active) continue;
                if (star.Mask && !maskActive) continue;
                star.Y += star.Speed * multiplier * deltaTicks;
                if (star.Mask)
                {
                    star.Alpha = StarGimmick.MaskAlpha(
                        star.Alpha, deltaSeconds, maskAlphaScale);
                    if (star.Alpha <= 0f || star.Y < -10.0 || star.Y > 190.0)
                        Deactivate(star);
                }
                else
                {
                    star.AgeSeconds += deltaSeconds;
                    star.Alpha = StarGimmick.ColorAlpha(
                        star.AgeSeconds, colorAlphaScale);
                    if (star.Alpha <= 0f || star.Y >= 185.0)
                        Deactivate(star);
                }
            }
        }

        void SpawnWhileReady(bool mask, ref double timer, double interval,
            double deltaTicks, double multiplier, double timeMs)
        {
            timer -= deltaTicks;
            int guard = 0;
            while (timer <= 0.0 && guard++ < 100)
            {
                Spawn(mask, multiplier, timeMs);
                timer += Math.Max(0.4, interval);
            }
        }

        void Spawn(bool mask, double multiplier, double timeMs)
        {
            Star star = null;
            for (int i = 0; i < pool.Count; i++)
                if (!pool[i].Active) { star = pool[i]; break; }
            if (star == null)
            {
                var go = new GameObject("star" + pool.Count);
                go.transform.SetParent(root, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                if (defaultStarMaterial == null)
                    defaultStarMaterial = renderer.sharedMaterial;
                star = new Star { Renderer = renderer };
                pool.Add(star);
            }
            star.Mask = mask;
            star.Active = true;
            int side = random.Next(2);
            star.X = Math.Floor(random.NextDouble() * 111.0) + side * 210.0;
            star.Y = StarGimmick.SpawnY(mask, multiplier);
            double low = Play.ModRead.At(mods, timeline, "starspd_low", timeMs, 0.0);
            double high = Play.ModRead.At(mods, timeline, "starspd_high", timeMs, 0.0);
            star.Speed = low + (high - low) * random.NextDouble();
            star.AgeSeconds = 0.0;
            star.Alpha = 1f;
            star.Frame = random.Next(4);
            star.TopRgb = (int)Math.Round(Play.ModRead.At(mods, timeline, 
                "starchgcol_up_rgb", timeMs, StarGimmick.DefaultColor));
            star.BottomRgb = (int)Math.Round(Play.ModRead.At(mods, timeline, 
                "starchgcol_down_rgb", timeMs, StarGimmick.DefaultColor));
            star.Renderer.sortingOrder = mask
                ? RenderPriority.MaskedStars
                : RenderPriority.GradientStars;
            star.Renderer.sharedMaterial = defaultStarMaterial;
        }

        void DrawCurrent(double timeMs)
        {
            // The old background skips the jacket multiply for every live mask star.
            bool raw = timeline.ObjectName == "obj_custom_gimmick" &&
                Play.ModRead.At(mods, timeline, "bgparticles200", timeMs, 0) >= .5;
            bool maskBound = false;
            for (int i = 0; i < pool.Count; i++)
            {
                var star = pool[i];
                if (!star.Active || star.Renderer == null)
                {
                    if (star.Renderer != null) star.Renderer.enabled = false;
                    continue;
                }
                if (backgroundOnly && !star.Mask)
                {
                    star.Renderer.enabled = false;
                    continue;
                }
                Sprite sprite = frames[Mathf.Clamp(star.Frame, 0, frames.Length - 1)];
                star.Renderer.sprite = sprite;
                star.Renderer.transform.localPosition = new Vector3(
                    (float)star.X, (float)(180.0 - star.Y),
                    -i * 0.000001f);
                // A chart can cycle large jackets without spawning a single masked star.
                // Resolve once per visible batch, including stars frozen by active_startrans.
                if (star.Mask)
                {
                    var material = raw || maskJacketMaterial == null ? defaultStarMaterial : maskJacketMaterial;
                    if (star.Renderer.sharedMaterial != material) star.Renderer.sharedMaterial = material;
                }
                if (star.Mask && !raw && !maskBound)
                {
                    UpdateJacketTexture(timeMs);
                    maskBound = true;
                }
                Color tint = star.Mask
                    ? raw || maskJacketMaterial != null ? Color.white : SampleJacketAt(star.X, star.Y)
                    : StarGimmick.GradientColor(star.TopRgb, star.BottomRgb, star.Y);
                tint.a *= star.Alpha;
                star.Renderer.color = tint;
                star.Renderer.enabled = sprite != null && star.Alpha > 0.001f;
            }
        }

        void Deactivate(Star star)
        {
            star.Active = false;
            if (star.Renderer != null) star.Renderer.enabled = false;
        }

        void Clear()
        {
            for (int i = 0; i < pool.Count; i++)
                Deactivate(pool[i]);
        }

        void UpdateJacketTexture(double timeMs)
        {
            if (skin == null || jacketCatalog == null) return;
            var choice = jacketCatalog.Resolve(timeline, timeMs, mods);
            if (maskJacketMaterial == null)
            {
                LoadPixels(choice);
                return;
            }

            // The shader samples the same GPU texture as dust and Plaudite bursts.
            // ReadableJacket would decode a second PNG on the main thread.
            var next = choice.Kind == BackgroundJacketKind.Builtin
                ? skin.BuiltinJacket(choice.Builtin) : skin.Jacket(choice.Path);
            if (next == jacketTexture) return;
            jacketTexture = next;
            jacketPixels = null;
            maskJacketMaterial.SetTexture("_JacketTex", next != null ? next : Texture2D.whiteTexture);
        }

        void LoadPixels(in BackgroundJacketSelection choice)
        {
            var next = skin.ReadableJacket(choice);
            if (next == readableTexture && jacketPixels != null) return;
            readableTexture = next;
            jacketPixels = next != null ? next.GetPixels32() : null;
            jacketWidth = next != null ? next.width : 0;
            jacketHeight = next != null ? next.height : 0;
        }

        /// <summary>Bilinear jacket colour for a point in the original 320x180, Y-down field.</summary>
        public Color SampleJacketAt(double x, double y)
        {
            if (jacketPixels == null && skin != null && jacketCatalog != null)
                LoadPixels(jacketCatalog.Resolve(timeline, double.IsFinite(previousMs) ? previousMs : 0, mods));
            if (jacketPixels == null || jacketWidth <= 0 || jacketHeight <= 0)
                return Color.white;
            float u = Mathf.Clamp01((float)(x / 320.0)) * (jacketWidth - 1);
            float v = Mathf.Clamp01((float)((180.0 - y) / 180.0)) * (jacketHeight - 1);
            int x0 = Mathf.FloorToInt(u);
            int y0 = Mathf.FloorToInt(v);
            int x1 = Mathf.Min(x0 + 1, jacketWidth - 1);
            int y1 = Mathf.Min(y0 + 1, jacketHeight - 1);
            float tx = u - x0;
            float ty = v - y0;
            Color32 c00 = jacketPixels[y0 * jacketWidth + x0];
            Color32 c10 = jacketPixels[y0 * jacketWidth + x1];
            Color32 c01 = jacketPixels[y1 * jacketWidth + x0];
            Color32 c11 = jacketPixels[y1 * jacketWidth + x1];
            Color top = Color.Lerp(c00, c10, tx);
            Color bottom = Color.Lerp(c01, c11, tx);
            return Color.Lerp(top, bottom, ty);
        }
    }
}
