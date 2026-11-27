using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// The expanding rectangle that flashes around a hit (obj_noteIndicatorNew / _WideNew).
    ///
    /// GML (obj_noteIndicatorNew_Create_0 / _Draw_0):
    ///   tint = judgement colour; dx: 0 -> 15 and dy: 0 -> 7 over 1/3s (EaseOutExpo);
    ///   alpha: 1 -> 0 from 1/6s over 1/3s; the outline is four 1px <c>sp_pixel</c> edges.
    ///
    /// Colours use GameMaker's BGR packing (65535 = yellow, 16776960 = aqua, ...).
    /// </summary>
    public sealed class HitBoxLayer
    {
        const float LifeSeconds = 0.5f;
        const float GrowSeconds = 1f / 3f;
        const float FadeStart = 1f / 6f;

        sealed class Box
        {
            public readonly SpriteRenderer[] Edges = new SpriteRenderer[4];
            public float X, Y;        // grid space (y down)
            public double BirthMs;
            public Color Tint;
            public bool Alive;
            public bool Wide;         // obj_noteIndicatorWideNew uses dx -> 27 and x +- dx
        }

        readonly Transform root;
        readonly List<Box> pool = new List<Box>();
        readonly Sprite pixel;
        bool visible = true;

        public HitBoxLayer(Transform parent, int capacity = 24)
        {
            var go = new GameObject("HitBoxes");
            go.transform.SetParent(parent, false);
            root = go.transform;
            pixel = MakePixel();

            for (int i = 0; i < capacity; i++)
            {
                var b = new Box();
                for (int e = 0; e < 4; e++)
                {
                    var sr = new GameObject("b" + i + "_" + e).AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(root, false);
                    sr.sprite = pixel;
                    sr.sortingOrder = RenderPriority.PressIndicator;
                    sr.enabled = false;
                    b.Edges[e] = sr;
                }
                pool.Add(b);
            }
        }

        public bool Active
        {
            get
            {
                foreach (var b in pool) if (b.Alive) return true;
                return false;
            }
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
        }

        /// <summary>Emits one indicator at a grid position (x, y) with the judgement's colour.</summary>
        public void Emit(float x, float y, int judgement, bool wide, double timeMs)
        {
            var b = Take();
            if (b == null) return;
            b.X = x;
            b.Y = y;
            b.BirthMs = timeMs;
            b.Tint = Tint(judgement);
            b.Wide = wide;
            b.Alive = true;
        }

        public void Update(double nowMs)
        {
            foreach (var b in pool)
            {
                if (!b.Alive) continue;
                double age = (nowMs - b.BirthMs) / 1000.0;
                if (age < 0 || age >= LifeSeconds)
                {
                    b.Alive = false;
                    foreach (var e in b.Edges) e.enabled = false;
                    continue;
                }

                float grow = Mathf.Clamp01((float)(age / GrowSeconds));
                grow = 1f - Mathf.Pow(1f - grow, 3f);        // EaseOutExpo-ish
                float dx = (b.Wide ? 27f : 15f) * grow;
                float dy = 7f * grow;

                float fade = AlphaAt(age);

                // grid (y down) -> unity (y up): vy = 180 - gy
                float x1 = Mathf.Round(b.X - dx);
                float x2 = Mathf.Round(b.Wide ? b.X + dx : b.X - 1f + dx);
                float y1 = Mathf.Round(b.Y - dy);
                float y2 = Mathf.Round(b.Y + dy);
                float w = x2 - x1 + 1f;
                float h = y2 - y1 + 1f;

                var c = b.Tint;
                c.a = fade;

                Place(b.Edges[0], x1, y1, w, 1f, 0.5f, 0.5f, c);   // top
                Place(b.Edges[1], x1, y2, w, 1f, 0.5f, 0.5f, c);   // bottom
                Place(b.Edges[2], x1, y1 + 1f, 1f, h - 2f, 0.5f, 0.5f, c);  // left
                Place(b.Edges[3], x2, y1 + 1f, 1f, h - 2f, 0.5f, 0.5f, c);  // right
            }
        }

        /// <summary>
        /// Original GML: CreateUiTween(1/6, 1/3, image_alpha, EaseOutExpo, 1, 0).
        /// EaseOutExpo drops the remaining alpha very quickly and then approaches zero.
        /// </summary>
        public static float AlphaAt(double ageSeconds)
        {
            if (ageSeconds <= FadeStart) return 1f;
            if (ageSeconds >= LifeSeconds) return 0f;

            float t = Mathf.Clamp01((float)((ageSeconds - FadeStart) / GrowSeconds));
            float eased = t >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * t);
            return 1f - eased;
        }

        static void Place(SpriteRenderer sr, float gx, float gy, float gw, float gh, float px, float py, Color c)
        {
            sr.enabled = gh > 0f && gw > 0f;
            if (!sr.enabled) return;
            sr.transform.localPosition = new Vector3(gx + gw * 0.5f, 180f - (gy + gh * 0.5f), 0f);
            sr.transform.localScale = new Vector3(gw, gh, 1f);
            sr.color = c;
        }

        /// <summary>Drops every live indicator (song switch / restart / backwards clock jump).</summary>
        public void Clear()
        {
            foreach (var b in pool)
            {
                if (!b.Alive) continue;
                b.Alive = false;
                foreach (var e in b.Edges) e.enabled = false;
            }
        }

        Box Take()
        {
            foreach (var b in pool) if (!b.Alive) return b;
            return null;
        }

        /// <summary>GameMaker colour (0xBBGGRR) -> Unity Color.</summary>
        public static Color FromGm(int c)
        {
            float r = (c & 0xFF) / 255f;
            float g = ((c >> 8) & 0xFF) / 255f;
            float b = ((c >> 16) & 0xFF) / 255f;
            return new Color(r, g, b, 1f);
        }

        static Color Tint(int judgement)
        {
            switch (judgement)
            {
                case 0:
                case 1: return FromGm(65535);      // yellow
                case 2: return FromGm(65280);      // lime
                case 3: return FromGm(16776960);   // aqua
                default: return FromGm(255);       // red
            }
        }

        static Sprite MakePixel()
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
