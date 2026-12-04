using System;
using UnityEngine;

namespace InfinityCreating.View
{
    public struct FcAcState
    {
        public bool Active;
        public bool AllCritical;
        /// <summary>Milliseconds since the last note was judged.</summary>
        public double AgeMs;
        /// <summary><c>op_bgparticles</c>: 0 disables the burst, 1..3 scale its count.</summary>
        public int ParticleDensity;
    }

    /// <summary>
    /// The original's full-combo / all-critical celebration, created by
    /// <c>CreateFCIndicator</c> / <c>CreateACIndicator</c> the instant the last note is judged
    /// (cc_Step_1: <c>counts >= notecount</c>, miss-free, and no great/good for AC).
    ///
    /// <para>It is two things at once: 8 (FC) or 16 (AC) <c>o_rect_fcac</c> bands that grow out of
    /// the top and bottom edges with hue lerped across the stack, and one <c>o_fcac_2025</c>
    /// wordmark (sp_fullcombo / sp_allcrit) that fades in and scales from 2x wide / 0 tall. Half a
    /// second in, the original also flashes the screen white for 0.75s.</para>
    /// </summary>
    public sealed class FcAcOverlayView
    {
        /// <summary>Hue span and band count for each result (CreateFCIndicator).</summary>
        public const int FcBands = 8, AcBands = 16;
        public const float FcHueFrom = 128f, FcHueTo = 212f;
        public const float AcHueFrom = 0f, AcHueTo = 240f;
        /// <summary>draw_set_color(make_color_hsv(color, 215, 255)).</summary>
        public const float BandSaturation = 215f / 255f;
        /// <summary>Wordmark tween lengths: 0.25s fade, 0.5s scale.</summary>
        public const double WordFadeMs = 250.0, WordScaleMs = 500.0;
        /// <summary>The white flash starts at 0.5s and fades over 0.75s at half opacity.</summary>
        public const double FlashStartMs = 500.0, FlashFadeMs = 750.0;
        public const float FlashAlphaMax = 0.5f;
        /// <summary>Band growth runs for one second after its staggered start.</summary>
        public const double BandGrowMs = 1000.0;

        /// <summary>
        /// <c>spawn_particles_area(160, 90, ..., 100, -1.5, 1)</c> fires with the flash at 0.5s:
        /// 100 diamonds (divided by op_bgparticles) at the screen centre, each with a random
        /// velocity of ±1.5 px per 60 fps frame and an alpha that drops 0.5 per second.
        /// </summary>
        public const double ParticleStartMs = 500.0;
        public const double ParticleLifeMs = 2000.0;
        public const float ParticleSpeed = 1.5f;
        public const int ParticleBaseCount = 100;

        /// <summary><c>(100 / op_bgparticles) + 1</c> instances, zero when particles are off.</summary>
        public static int ParticleCount(int density)
        {
            if (density <= 0) return 0;
            return ParticleBaseCount / Math.Min(3, density) + 1;
        }

        /// <summary>Alpha drops by 0.5 per second from 1, so the diamonds live two seconds.</summary>
        public static float ParticleAlpha(double ageMs)
        {
            double t = (ageMs - ParticleStartMs) / ParticleLifeMs;
            return (float)Math.Clamp(1.0 - t, 0.0, 1.0);
        }

        /// <summary>Grid-space position of a diamond spawned with the given velocity.</summary>
        public static Vector2 ParticlePosition(float startX, float startY, float vx, float vy, double ageMs)
        {
            double t = Math.Max(0.0, (ageMs - ParticleStartMs) / 1000.0);
            return new Vector2(startX + (float)(vx * 60.0 * t), startY + (float)(vy * 60.0 * t));
        }

        /// <summary>
        /// make_color_hsv(random_range(a, b) * scale, 255, 255): the FC burst keeps to the
        /// green→violet arc while the all-critical one spans the wheel. GameMaker hue is 0..255.
        /// </summary>
        public static Color ParticleColor(bool allCritical, float random01)
        {
            float hue255 = allCritical
                ? (0f + 360f * random01) * 0.71f
                : (175f + (281f - 175f) * random01) * 0.7f;
            return Color.HSVToRGB(Mathf.Repeat(hue255 * 360f / 255f / 360f, 1f), 1f, 1f);
        }

        struct Particle
        {
            public float Vx, Vy;
            public int Frame;
            public Color Tint;
        }

        readonly System.Collections.Generic.List<Particle> particles =
            new System.Collections.Generic.List<Particle>(ParticleBaseCount + 1);
        bool spawned;

        /// <summary>
        /// Spawns the burst once, the first time the effect passes its 0.5s mark. Deterministic
        /// hashing keeps the pattern identical across replays.
        /// </summary>
        void EnsureParticles(in FcAcState s)
        {
            if (spawned || s.AgeMs < ParticleStartMs) return;
            spawned = true;
            int count = ParticleCount(s.ParticleDensity);
            if (count <= 0) return;
            for (int i = 0; i < count; i++)
            {
                float rx = Hash(i * 2 + 1);
                float ry = Hash(i * 2 + 2);
                particles.Add(new Particle
                {
                    Vx = (rx * 2f - 1f) * ParticleSpeed,
                    Vy = (ry * 2f - 1f) * ParticleSpeed,
                    Frame = (int)(Hash(i * 3 + 7) * 4f) % 4,
                    Tint = ParticleColor(s.AllCritical, Hash(i * 5 + 11)),
                });
            }
        }

        /// <summary>Drops the burst so the next run starts clean.</summary>
        public void Reset()
        {
            spawned = false;
            particles.Clear();
        }

        static float Hash(int n)
        {
            unchecked
            {
                uint x = (uint)(n * 2654435761u);
                x ^= x >> 15;
                x *= 2246822519u;
                x ^= x >> 13;
                return (x & 0xFFFFFF) / 16777216f;
            }
        }

        public static int BandCount(bool allCritical) => allCritical ? AcBands : FcBands;

        public static double BandDelayMs(bool allCritical, int index)
            => 1000.0 * index / BandCount(allCritical);

        /// <summary>Target height of band <paramref name="index"/>: <c>60 - i*(i/2)</c>.</summary>
        public static float BandMaxHeight(int index) => 60f - index * (index * 0.5f);

        public static Color BandColor(bool allCritical, int index)
        {
            int count = BandCount(allCritical);
            float from = allCritical ? AcHueFrom : FcHueFrom;
            float to = allCritical ? AcHueTo : FcHueTo;
            float hue = from + (to - from) * (index / (float)count);
            return Color.HSVToRGB(Mathf.Repeat(hue / 360f, 1f), BandSaturation, 1f);
        }

        /// <summary>Current height of a band; zero before its stagger delay elapses.</summary>
        public static float BandHeight(bool allCritical, int index, double ageMs)
        {
            double t = (ageMs - BandDelayMs(allCritical, index)) / BandGrowMs;
            if (t <= 0.0) return 0f;
            return BandMaxHeight(index) * EaseOutExpo(t);
        }

        public static float WordmarkAlpha(double ageMs)
            => (float)Math.Clamp(ageMs / WordFadeMs, 0.0, 1.0);

        /// <summary>image_xscale 2 -> 1 with EaseInExpo.</summary>
        public static float WordmarkScaleX(double ageMs)
            => 2f - EaseInExpo(ageMs / WordScaleMs);

        /// <summary>image_yscale 0 -> 1 with EaseInExpo.</summary>
        public static float WordmarkScaleY(double ageMs)
            => EaseInExpo(ageMs / WordScaleMs);

        public static float FlashAlpha(double ageMs)
        {
            if (ageMs < FlashStartMs) return 0f;
            double t = (ageMs - FlashStartMs) / FlashFadeMs;
            return t >= 1.0 ? 0f : FlashAlphaMax * (float)(1.0 - t);
        }

        static float EaseOutExpo(double t)
        {
            t = Math.Clamp(t, 0.0, 1.0);
            return t >= 1.0 ? 1f : (float)(1.0 - Math.Pow(2.0, -10.0 * t));
        }

        static float EaseInExpo(double t)
        {
            t = Math.Clamp(t, 0.0, 1.0);
            return t <= 0.0 ? 0f : (t >= 1.0 ? 1f : (float)Math.Pow(2.0, 10.0 * (t - 1.0)));
        }

        public void Draw(in FcAcState s, SkinProvider skin)
        {
            if (!s.Active || s.AgeMs < 0.0 || skin == null) return;

            float grid = Screen.height / 180f;
            float originX = (Screen.width - 320f * grid) * 0.5f;
            Rect G(float x, float y, float width, float height)
                => new Rect(originX + x * grid, y * grid, width * grid, height * grid);

            // ---- diamond dust, spawned with the flash at 0.5s
            EnsureParticles(in s);
            float particleAlpha = ParticleAlpha(s.AgeMs);
            if (particleAlpha > 0f)
            {
                for (int i = 0; i < particles.Count; i++)
                {
                    var p = particles[i];
                    var art = skin.Dust(p.Frame);
                    if (art == null) continue;
                    var position = ParticlePosition(160f, 90f, p.Vx, p.Vy, s.AgeMs);
                    GUI.color = new Color(p.Tint.r, p.Tint.g, p.Tint.b, particleAlpha);
                    GUI.DrawTexture(G(position.x - 4.5f, position.y - 4.5f, 9f, 9f),
                        art.texture, ScaleMode.StretchToFill, true);
                }
                GUI.color = Color.white;
            }

            // ---- bands growing in from the top and bottom edges
            int count = BandCount(s.AllCritical);
            for (int i = 0; i < count; i++)
            {
                float height = BandHeight(s.AllCritical, i, s.AgeMs);
                if (height <= 0.01f) continue;
                GUI.color = BandColor(s.AllCritical, i);
                GUI.DrawTexture(G(-1f, 181f - height, 322f, height), Texture2D.whiteTexture);
                GUI.DrawTexture(G(-1f, -1f, 322f, height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            // ---- wordmark centred on the playfield
            var word = skin.FcAcWordmark(s.AllCritical);
            if (word != null)
            {
                float sx = WordmarkScaleX(s.AgeMs);
                float sy = WordmarkScaleY(s.AgeMs);
                float w = word.width * sx;
                float h = word.height * sy;
                GUI.color = new Color(1f, 1f, 1f, WordmarkAlpha(s.AgeMs));
                GUI.DrawTexture(G(160f - w * 0.5f, 90f - h * 0.5f, w, h), word,
                    ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
            }

            // ---- white flash
            float flash = FlashAlpha(s.AgeMs);
            if (flash > 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, flash);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }
    }
}
