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
            public int Tier;
            public SpriteRenderer Renderer;
            public float NativeSize = 4f;
            public bool Alive;
        }

        readonly Transform root;
        readonly List<Particle> pool = new List<Particle>();
        readonly Sprite[] sparks;    // sp_noteparticle 0..4
        readonly Sprite[] dust;      // pt_diamonddust 0..3

        public HitParticles(Transform parent, Sprite[] sparkFrames, Sprite[] dustShapes, int capacity = 900)
        {
            var go = new GameObject("HitParticles");
            go.transform.SetParent(parent, false);
            root = go.transform;
            sparks = sparkFrames;
            dust = dustShapes;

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

        // ------------------------------------------------------------------ emit
        /// <summary>
        /// One judged note. <paramref name="lane"/> is 0..6; a wide (bumper) hit fans out over three
        /// lanes and throws its dust sideways, exactly like the GML branches.
        /// </summary>
        public void EmitHit(float cx, float cy, int tier, bool wide, int lane, double timeMs,
            bool emitSparks = true, bool emitDust = true)
        {
            uint seed = unchecked((uint)(long)System.Math.Round(timeMs) * 131u + (uint)lane * 17u);
            Color tint = TierColors[Mathf.Clamp(tier, 0, 4)];

            if (wide)
            {
                if (emitSparks)
                    for (int cluster = -1; cluster <= 1; cluster++)
                        Sparks(cx + cluster * 22f, cy, timeMs, seed + (uint)(cluster + 1) * 64, tier);

                // lane 4/5/6 shoot outward: (dx, vx, vy)
                if (emitDust)
                {
                    float[] d = BumperBursts(lane);
                    Dust(cx + d[0], cy, timeMs, seed + 8u * 64u, d[1], d[2], WideDustLife, tint, DustCount, DustAlpha);
                    Dust(cx + d[3], cy, timeMs, seed + 9u * 64u, d[4], d[5], WideDustLife, tint, DustCount, DustAlpha);
                }
            }
            else
            {
                if (emitSparks)
                {
                    Sparks(cx - 11f, cy, timeMs, seed, tier);
                    Sparks(cx + 11f, cy, timeMs, seed + 64u, tier);
                }
                if (emitDust)
                {
                    Dust(cx - 11f, cy, timeMs, seed + 128u, -0.4f, -1.3f, DustLife, tint, DustCount, DustAlpha);
                    Dust(cx + 11f, cy, timeMs, seed + 192u, 0.4f, -1.3f, DustLife, tint, DustCount, DustAlpha);
                }
            }
        }

        /// <summary>Hold body ticks only get the two dust clusters (no box, no sparks).</summary>
        public void EmitHoldTick(float cx, float cy, int tier, double timeMs, int lane)
        {
            uint seed = unchecked((uint)(long)System.Math.Round(timeMs) * 131u + (uint)lane * 17u);
            Color tint = TierColors[Mathf.Clamp(tier, 0, 4)];
            Dust(cx - 11f, cy, timeMs, seed + 128u, -0.4f, -1.3f, DustLife, tint, DustCount, DustAlpha);
            Dust(cx + 11f, cy, timeMs, seed + 192u, 0.4f, -1.3f, DustLife, tint, DustCount, DustAlpha);
        }

        /// <summary>The four clusters o_combodisplay spits out on every hit (white, y = 16).</summary>
        public void EmitComboDust(float halfWidth, double timeMs)
        {
            uint seed = unchecked((uint)(long)System.Math.Round(timeMs) * 977u);
            for (int burst = 0; burst < 4; burst++)
            {
                float vx = burst < 2 ? -1f : 1f;
                float vy = (burst % 2 == 0 ? -1f : 1f) * 0.4f;
                Dust(160f + vx * halfWidth, (float)ComboDustY, timeMs, seed + (uint)burst * 64u,
                    vx, vy, ComboDustLife, Color.white, ComboDustCount, ComboDustAlpha);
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
                p.Renderer.sprite = sparks[p.Tier];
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
                p.Renderer.sprite = dust[frame];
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
                double fade = 240.0 / p.LifeUnits;
                double alpha = p.StartAlpha - age * fade;
                if (alpha <= 0)
                {
                    p.Alive = false;
                    p.Renderer.enabled = false;
                    continue;
                }

                float travel;
                float size;
                if (p.Kind == Kind.Spark)
                {
                    travel = (float)(240 * age);
                    size = (float)(8 * alpha);                  // 4px sprite scaled by 2*alpha
                }
                else
                {
                    // ∫ (start - fade*s) ds * 240: the dust slows down as it fades
                    travel = (float)(240 * (p.StartAlpha * age - fade * age * age / 2));
                    size = 9f;
                }

                float x = p.Cx + p.Vx * travel;
                float y = p.Cy + p.Vy * travel;

                var c = p.Renderer.color;
                c.a = (float)alpha;
                p.Renderer.color = c;
                p.Renderer.transform.localPosition = new Vector3(x, 180f - y, 0f);
                float s = size / Mathf.Max(1f, p.NativeSize);
                p.Renderer.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>Drops every live particle (song switch, restart, or any clock jump backwards).</summary>
        public void Clear()
        {
            foreach (var p in pool)
            {
                if (!p.Alive) continue;
                p.Alive = false;
                p.Renderer.enabled = false;
            }
        }

        Particle Take()
        {
            foreach (var p in pool) if (!p.Alive) return p;
            return null;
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
