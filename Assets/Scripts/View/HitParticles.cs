using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Hit effects, ported from KuroakiGimmick's <c>SceneRenderer.Judgment.cs</c>
    /// (which in turn documents the GML: <c>handle_judgement_normal</c> / <c>_wide</c>,
    /// <c>obj_noteIndicatorNew</c>, <c>spawn_square_note_particles</c>, <c>spawn_diamond_note_particles</c>).
    ///
    /// Everything is an <b>age closed form</b>: a particle stores its birth time, origin, velocity and
    /// seed, and every frame its position/scale/alpha is recomputed from <c>age</c>. Nothing integrates
    /// per frame, so pausing, seeking and re-rendering always reproduce the same picture.
    ///
    /// The original particle systems reduce alpha by <c>delta_s * 240 / lifetime</c> per frame, so a
    /// "lifetime" of 50 is 50/240 s — not 50 seconds.
    /// </summary>
    public sealed class HitParticles
    {
        // ---- constants, all from KG's SceneRenderer.Judgment.cs
        const double NoteParticleLife = 50;   // 0.208 s
        const double DustLife = 75;           // 0.3125 s
        const double WideDustLife = 70;
        const double DustAlpha = 0.8;
        const int NoteParticleCount = 7;
        const int DustCount = 4;
        const double ComboDustLife = 70;
        const double ComboDustAlpha = 0.5;
        const double ComboDustY = 16;
        const int ComboDustCount = 2;
        static readonly float[] BumperLeft = { 0f, -5f, -0.4f, 22f, -5f, 0.4f };
        static readonly float[] BumperMiddle = { 0f, -5f, -0.4f, 0f, 5f, -0.4f };
        static readonly float[] BumperRight = { 0f, 5f, -0.4f, -22f, 5f, 0.4f };

        /// <summary>Per tier: A.CRITICAL and CRITICAL share yellow, then lime, aqua, red.</summary>
        static readonly Color[] TierColors =
        {
            new Color32(0xFF, 0xFF, 0x00, 0xFF),
            new Color32(0xFF, 0xFF, 0x00, 0xFF),
            new Color32(0x00, 0xFF, 0x00, 0xFF),
            new Color32(0x00, 0xFF, 0xFF, 0xFF),
            new Color32(0xFF, 0x00, 0x00, 0xFF),
        };

        enum Kind { Spark, Dust }

        sealed class Particle
        {
            public Kind Kind;
            public double BirthMs;
            public float Cx, Cy;        // grid space (y down)
            public float Vx, Vy;
            public double LifeUnits;
            public double StartAlpha;
            public int Tier, Frame;
            public bool LegacyVisible, Combo;
            public Color Tint;
            public Sprite Native;
            public SpriteRenderer Renderer;
            public float NativeSize = 4f;
            public bool Alive;
        }

        sealed class FixedParticle
        {
            public double BirthMs;
            public float Cx, Cy;
            public float Vx, Vy;
            public double LifeUnits;
            public double StartAlpha;
            public Sprite Sprite;
            public bool Alive;
            public float X, Y, Size, Alpha;
        }

        readonly Transform root;
        int freeParticle, freeFixed;
        internal bool Full => freeParticle >= pool.Count || (sparks == null && dust == null);
        internal bool FixedFull => freeFixed >= 128 || dust == null || dust.Length == 0;
        readonly List<Particle> pool = new List<Particle>();
        readonly List<FixedParticle> fixedPool = new List<FixedParticle>();
        readonly Sprite[] sparks;    // sp_noteparticle 0..4
        readonly Sprite[] dust;      // pt_diamonddust 0..3
        bool visible = true;

        readonly Sprite[] oldSparks, oldDust;
        public bool LegacyUi { get; set; }

        public HitParticles(Transform parent, Sprite[] sparkFrames, Sprite[] dustShapes, int capacity = 900,
            SkinProvider skin = null)
        {
            var go = new GameObject("HitParticles");
            go.transform.SetParent(parent, false);
            root = go.transform;
            sparks = sparkFrames;
            dust = dustShapes;
            oldSparks = skin?.LegacyParticles(false);
            oldDust = skin?.LegacyParticles(true);

            for (int i = 0; i < capacity; i++)
            {
                var sr = new GameObject("hp" + i).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root, false);
                sr.enabled = false;
                sr.sortingOrder = RenderPriority.HitParticles;
                pool.Add(new Particle { Renderer = sr });
            }
        }

        public bool Active
        {
            get
            {
                foreach (var p in pool) if (p.Alive) return true;
                return false;
            }
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
        }

        // ------------------------------------------------------------------ emit
        /// <summary>
        /// One judged note. <paramref name="lane"/> is 0..6; a wide (bumper) hit fans out over three
        /// lanes and throws its dust sideways, exactly like the GML branches.
        /// <para><paramref name="rotationDeg"/> is the fieldrot angle (clockwise, playfield space);
        /// the cluster offsets and dust velocities rotate with it so the burst stays attached to the
        /// note's orientation.</para>
        /// </summary>
        public void EmitHit(float cx, float cy, int tier, bool wide, int lane, double timeMs,
            bool emitSparks = true, bool emitDust = true, float rotationDeg = 0f)
        {
            uint seed = unchecked((uint)(long)System.Math.Round(timeMs) * 131u + (uint)lane * 17u);
            Color tint = TierColors[Mathf.Clamp(tier, 0, 4)];

            if (wide)
            {
                if (emitSparks)
                    for (int cluster = -1; cluster <= 1; cluster++)
                    {
                        float ox = cluster * 22f, oy = 0f;
                        RotateGmVector(rotationDeg, ref ox, ref oy);
                        Sparks(cx + ox, cy + oy, timeMs, seed + (uint)(cluster + 1) * 64, tier);
                    }

                // lane 4/5/6 shoot outward: (dx, vx, vy)
                if (emitDust)
                {
                    float[] d = BumperBursts(lane);
                    DustRotated(cx, cy, timeMs, seed + 8u * 64u, d[0], d[1], d[2],
                        WideDustLife, tint, rotationDeg);
                    DustRotated(cx, cy, timeMs, seed + 9u * 64u, d[3], d[4], d[5],
                        WideDustLife, tint, rotationDeg);
                }
            }
            else
            {
                if (emitSparks)
                {
                    float ox = -11f, oy = 0f;
                    RotateGmVector(rotationDeg, ref ox, ref oy);
                    Sparks(cx + ox, cy + oy, timeMs, seed, tier);
                    ox = 11f; oy = 0f;
                    RotateGmVector(rotationDeg, ref ox, ref oy);
                    Sparks(cx + ox, cy + oy, timeMs, seed + 64u, tier);
                }
                if (emitDust)
                {
                    DustRotated(cx, cy, timeMs, seed + 128u, -11f, -0.4f, -1.3f,
                        DustLife, tint, rotationDeg);
                    DustRotated(cx, cy, timeMs, seed + 192u, 11f, 0.4f, -1.3f,
                        DustLife, tint, rotationDeg);
                }
            }
        }

        /// <summary>Hold body ticks only get the two dust clusters (no box, no sparks).</summary>
        public void EmitHoldTick(float cx, float cy, int tier, double timeMs, int lane,
            float rotationDeg = 0f)
        {
            uint seed = unchecked((uint)(long)System.Math.Round(timeMs) * 131u + (uint)lane * 17u);
            Color tint = TierColors[Mathf.Clamp(tier, 0, 4)];
            DustRotated(cx, cy, timeMs, seed + 128u, -11f, -0.4f, -1.3f, DustLife, tint, rotationDeg);
            DustRotated(cx, cy, timeMs, seed + 192u, 11f, 0.4f, -1.3f, DustLife, tint, rotationDeg);
        }

        /// <summary>A dust cluster whose spawn offset and velocity follow the field rotation.</summary>
        void DustRotated(float cx, float cy, double timeMs, uint seed, float offsetX,
            float vx, float vy, double life, Color tint, float rotationDeg)
        {
            float oy = 0f;
            RotateGmVector(rotationDeg, ref offsetX, ref oy);
            float rvx = vx, rvy = vy;
            RotateGmVector(rotationDeg, ref rvx, ref rvy);
            Dust(cx + offsetX, cy + oy, timeMs, seed, rvx, rvy, life, tint, DustCount, DustAlpha);
        }

        /// <summary>
        /// Rotates a GameMaker-space vector (y down) by a clockwise playfield angle. Keeping the
        /// conversion here means callers only ever deal with the same sign as <c>fieldrot</c>.
        /// </summary>
        static void RotateGmVector(float clockwiseDeg, ref float x, ref float y)
        {
            if (Mathf.Abs(clockwiseDeg) < 1e-4f) return;
            float radians = -clockwiseDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            float playfieldY = -y;
            float nx = x * cos - playfieldY * sin;
            float ny = x * sin + playfieldY * cos;
            x = nx;
            y = -ny;
        }

        /// <summary>The four clusters o_combodisplay spits out on every hit (white, y = 16).</summary>
        public void EmitComboDust(float halfWidth, double timeMs, bool screenFixed = false)
        {
            if (dust == null || dust.Length == 0) return;
            uint seed = unchecked((uint)(long)System.Math.Round(timeMs) * 977u);
            for (int burst = 0; burst < 4; burst++)
            {
                float vx = burst < 2 ? -1f : 1f;
                float vy = (burst % 2 == 0 ? -1f : 1f) * 0.4f;
                if (!screenFixed)
                {
                    Dust(160f + vx * halfWidth, (float)ComboDustY, timeMs,
                        seed + (uint)burst * 64u, vx, vy, ComboDustLife, Color.white,
                        ComboDustCount, ComboDustAlpha);
                    continue;
                }
                uint burstSeed = seed + (uint)burst * 64u;
                for (int i = 0; i < ComboDustCount; i++)
                {
                    var particle = TakeFixed();
                    if (particle == null) return;
                    particle.BirthMs = timeMs;
                    particle.Cx = 160f + vx * halfWidth;
                    particle.Cy = (float)ComboDustY;
                    particle.Vx = Hash(burstSeed + (uint)i * 2) * 0.5f * vx;
                    particle.Vy = Hash(burstSeed + (uint)i * 2 + 1) * 0.5f * vy;
                    particle.LifeUnits = ComboDustLife;
                    particle.StartAlpha = ComboDustAlpha;
                    int frame = (int)(Hash(burstSeed + (uint)i * 2 + 128) * 5f) % dust.Length;
                    particle.Sprite = dust[frame];
                    particle.Alive = true;
                }
            }
        }

        static float[] BumperBursts(int lane)
        {
            switch (lane)
            {
                case 4: return BumperLeft;
                case 5: return BumperMiddle;
                default: return BumperRight;
            }
        }

        // ------------------------------------------------------------------ spawn
        void Sparks(float cx, float cy, double timeMs, uint seed, int tier)
        {
            if (sparks == null || sparks.Length == 0) return;
            for (int i = 0; i < NoteParticleCount; i++)
            {
                var p = Take();
                if (p == null) return;
                p.Kind = Kind.Spark;
                p.BirthMs = timeMs;
                p.Cx = cx;
                p.Cy = cy;
                p.Vx = (Hash(seed + (uint)i * 2) * 2f - 1f) * 0.75f;
                p.Vy = (Hash(seed + (uint)i * 2 + 1) * 2f - 1f) * 0.4f;
                p.LifeUnits = NoteParticleLife;
                p.StartAlpha = 1.0;
                p.Tier = Mathf.Clamp(tier, 0, 4);
                p.Native = sparks[p.Tier];
                p.Frame = p.Tier;
                p.Tint = Color.white;
                p.Combo = false;
                p.LegacyVisible = true;
                p.Renderer.sprite = p.Native;
                p.Renderer.color = Color.white;   // a pooled renderer may still carry dust tint
                p.NativeSize = sparks[p.Tier] != null ? sparks[p.Tier].bounds.size.x : 4f;
                p.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                p.Renderer.enabled = true;
                p.Alive = true;
            }
        }

        void Dust(float cx, float cy, double timeMs, uint seed, float xspd, float yspd,
            double life, Color tint, int count, double start)
        {
            if (dust == null || dust.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                var p = Take();
                if (p == null) return;
                p.Kind = Kind.Dust;
                p.BirthMs = timeMs;
                p.Cx = cx;
                p.Cy = cy;
                p.Vx = Hash(seed + (uint)i * 2) * 0.5f * xspd;
                p.Vy = Hash(seed + (uint)i * 2 + 1) * 0.5f * yspd;
                p.LifeUnits = life;
                p.StartAlpha = start;
                p.Tier = -1;
                // irandom(image_number) is inclusive and GameMaker wraps 4 back to frame 0,
                // so frame 0 is twice as likely as the others.
                int frame = (int)(Hash(seed + (uint)i * 2 + 128) * 5f) % dust.Length;
                p.Native = dust[frame];
                p.Frame = (int)(Hash(seed + (uint)i * 2 + 128) * 4f) % 4;
                p.Tint = tint;
                p.Combo = start == ComboDustAlpha;
                p.LegacyVisible = i < 2;
                p.Renderer.sprite = p.Native;
                p.NativeSize = dust[frame] != null ? dust[frame].bounds.size.x : 9f;
                p.Renderer.color = tint;
                p.Renderer.transform.localRotation = Quaternion.identity;
                p.Renderer.enabled = true;
                p.Alive = true;
            }
        }

        // ----------------------------------------------------------------- update
        public void Update(double nowMs)
        {
            freeParticle = freeFixed = 0;
            foreach (var p in pool)
            {
                if (!p.Alive) continue;

                double age = (nowMs - p.BirthMs) / 1000.0;      // seconds
                if (age < 0)
                {
                    // the clock moved backwards (song switch / restart): the effect belongs to
                    // another timeline now, so drop it instead of computing a huge scale
                    p.Alive = false;
                    p.Renderer.enabled = false;
                    continue;
                }
                // Keep both presentations on the same seeded trajectory across live UI switches.
                bool old = LegacyUi && !p.Combo;
                bool spark = p.Kind == Kind.Spark;
                double rate = old ? 120 : 240;
                double start = old && !spark ? .6 : p.StartAlpha;
                double fade = rate / (old && !spark ? 75 : p.LifeUnits);
                double alpha = start - age * fade;
                if (alpha <= 0)
                {
                    p.Renderer.enabled = false;
                    if (!p.Combo && p.LegacyVisible && age < (spark ? 50.0 : 45.0) / 120) continue;
                    p.Alive = false;
                    continue;
                }

                p.Renderer.enabled = !old || p.LegacyVisible;
                if (!p.Renderer.enabled) continue;
                var frames = spark ? oldSparks : oldDust;
                p.Renderer.sprite = old && frames != null ? frames[p.Frame] ?? p.Native : p.Native;
                p.Renderer.sortingOrder = old ? RenderPriority.JudgmentDisplay : RenderPriority.HitParticles;
                float travel;
                float size;
                if (p.Kind == Kind.Spark)
                {
                    travel = (float)(rate * age);
                    size = (float)(8 * alpha);                  // 4px sprite scaled by 2*alpha
                }
                else
                {
                    // ∫ (start - fade*s) ds * 240: the dust slows down as it fades
                    travel = (float)(rate * (start * age - fade * age * age / 2));
                    size = 9f;
                }

                float x = p.Cx + p.Vx * travel;
                float y = p.Cy + p.Vy * travel;

                var c = old ? Color.white : p.Tint;
                c.a = (float)alpha;
                p.Renderer.color = c;
                p.Renderer.transform.localPosition = new Vector3(x, 180f - y, 0f);
                float s = size / Mathf.Max(1f, p.NativeSize);
                p.Renderer.transform.localScale = new Vector3(s, s, 1f);
            }
            foreach (var p in fixedPool)
            {
                if (!p.Alive) continue;
                double age = (nowMs - p.BirthMs) / 1000.0;
                if (age < 0)
                {
                    p.Alive = false;
                    continue;
                }
                double fade = 240.0 / p.LifeUnits;
                double alpha = p.StartAlpha - age * fade;
                if (alpha <= 0)
                {
                    p.Alive = false;
                    continue;
                }
                float travel = (float)(240 * (p.StartAlpha * age - fade * age * age / 2));
                p.X = p.Cx + p.Vx * travel;
                p.Y = p.Cy + p.Vy * travel;
                p.Size = 9f;
                p.Alpha = (float)alpha;
            }
        }

        /// <summary>Combo dust belongs to the fixed GUI layer and deliberately bypasses proxy capture.</summary>
        public void DrawFixedComboDust()
        {
            if (Event.current.type != EventType.Repaint) return;
            float grid = Screen.height / 180f;
            float originX = (Screen.width - 320f * grid) * 0.5f;
            for (int i = 0; i < fixedPool.Count; i++)
            {
                var p = fixedPool[i];
                if (!p.Alive || p.Sprite == null) continue;
                var texture = p.Sprite.texture;
                var rect = p.Sprite.rect;
                var uv = new Rect(rect.x / texture.width, rect.y / texture.height,
                    rect.width / texture.width, rect.height / texture.height);
                var dest = new Rect(originX + (p.X - p.Size * 0.5f) * grid,
                    (p.Y - p.Size * 0.5f) * grid, p.Size * grid, p.Size * grid);
                GUI.color = new Color(1f, 1f, 1f, p.Alpha);
                GUI.DrawTextureWithTexCoords(dest, texture, uv, true);
            }
            GUI.color = Color.white;
        }

        /// <summary>Drops every live particle (song switch, restart, or any clock jump backwards).</summary>
        public void Clear()
        {
            freeParticle = freeFixed = 0;
            foreach (var p in pool)
            {
                if (!p.Alive) continue;
                p.Alive = false;
                p.Renderer.enabled = false;
            }
            foreach (var p in fixedPool)
                p.Alive = false;
        }

        Particle Take()
        {
            // Only Update and Clear retire particles. Search each slot at most once
            // between updates, even when thousands of simultaneous hits exhaust the pool.
            while (freeParticle < pool.Count && pool[freeParticle].Alive) freeParticle++;
            return freeParticle < pool.Count ? pool[freeParticle] : null;
        }

        FixedParticle TakeFixed()
        {
            while (freeFixed < fixedPool.Count && fixedPool[freeFixed].Alive) freeFixed++;
            if (freeFixed < fixedPool.Count) return fixedPool[freeFixed];
            if (fixedPool.Count >= 128) return null;
            var created = new FixedParticle();
            fixedPool.Add(created);
            return created;
        }

        /// <summary>KG's Timeline.Hash — deterministic, so effects replay identically.</summary>
        static float Hash(uint n)
        {
            unchecked
            {
                n = (n ^ n >> 16) * 0x45d9f3b;
                n = (n ^ n >> 16) * 0x45d9f3b;
                return (n ^ n >> 16) / 4294967296f;
            }
        }
    }
}
