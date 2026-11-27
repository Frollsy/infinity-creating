using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    public enum ProxyPostProcessKind
    {
        None = 0,
        CustomMain = 1,
        RamMain = 2,
    }

    /// <summary>
    /// Per-frame values for the two Custom Gimmicks final-screen shaders. The mod selects a
    /// different shader for obj_custom_gimmick and obj_ram_gimmick, so keeping the variant in this
    /// pure state object prevents the renderer from guessing from individual mod names.
    /// </summary>
    public readonly struct ProxyPostProcessSettings
    {
        public readonly ProxyPostProcessKind Kind;

        public readonly float Time;
        public readonly float Gray;
        public readonly float Barrel;
        public readonly float HorizontalDistortion;
        public readonly float VerticalDistortion;
        public readonly float FishEye;
        public readonly float Vignette;
        public readonly float Bloom;
        public readonly float AberrationX;
        public readonly float AberrationY;
        public readonly float BarrelAberrationX;
        public readonly float BarrelAberrationY;
        public readonly float Glitch;
        public readonly float GlitchOffset;
        public readonly float NoiseDisplacement;
        public readonly Vector2 Move;
        public readonly Vector3 Sin;
        public readonly Vector3 Cos;
        public readonly Vector3 Tan;
        public readonly Vector4[] Twist;
        public readonly bool ColoriseEnabled;
        public readonly float ColoriseIntensity;
        public readonly Color ColoriseTint;
        public readonly bool HueEnabled;
        public readonly float HueShift;
        public readonly float HueSaturation;
        public readonly bool RedEnabled;
        public readonly float RedIntensity;
        public readonly Color RedTint;
        public readonly bool FilmEnabled;
        public readonly float UnderwaterAmount;
        public bool UnderwaterEnabled => UnderwaterAmount != 0f;
        public readonly bool ChromaEnabled;
        public readonly float ChromaAmount;
        public readonly float ContrastMix;
        public readonly bool EdgeEnabled;
        public readonly bool PosterizeEnabled;
        public readonly float PosterizeLevels;
        public readonly float TwirlAngle;
        public readonly float ZoomIntensity;

        ProxyPostProcessSettings(ProxyPostProcessKind kind, float time,
            float gray, float barrel, float horizontalDistortion, float verticalDistortion,
            float fishEye, float vignette, float bloom, float aberrationX, float aberrationY,
            float barrelAberrationX, float barrelAberrationY, float glitch, float glitchOffset,
            float noiseDisplacement, Vector2 move, Vector3 sin, Vector3 cos, Vector3 tan,
            Vector4[] twist, bool coloriseEnabled, float coloriseIntensity,
            Color coloriseTint, bool hueEnabled, float hueShift, float hueSaturation,
            bool redEnabled, float redIntensity, Color redTint, bool filmEnabled,
            float underwaterAmount = 0f, bool chromaEnabled = false, float chromaAmount = 0.01f,
            float contrastMix = 0f, bool edgeEnabled = false, bool posterizeEnabled = false,
            float posterizeLevels = 32f, float twirlAngle = 0f, float zoomIntensity = 0f)
        {
            Kind = kind;
            Time = time;
            Gray = gray;
            Barrel = barrel;
            HorizontalDistortion = horizontalDistortion;
            VerticalDistortion = verticalDistortion;
            FishEye = fishEye;
            Vignette = vignette;
            Bloom = bloom;
            AberrationX = aberrationX;
            AberrationY = aberrationY;
            BarrelAberrationX = barrelAberrationX;
            BarrelAberrationY = barrelAberrationY;
            Glitch = glitch;
            GlitchOffset = glitchOffset;
            NoiseDisplacement = noiseDisplacement;
            Move = move;
            Sin = sin;
            Cos = cos;
            Tan = tan;
            Twist = twist ?? IdentityTwists();
            ColoriseEnabled = coloriseEnabled;
            ColoriseIntensity = float.IsFinite(coloriseIntensity)
                ? coloriseIntensity : 0f;
            ColoriseTint = coloriseTint;
            HueEnabled = hueEnabled;
            HueShift = float.IsFinite(hueShift) ? hueShift : 0f;
            HueSaturation = float.IsFinite(hueSaturation) ? hueSaturation : 1f;
            RedEnabled = redEnabled;
            RedIntensity = Mathf.Clamp01(redIntensity);
            RedTint = redTint;
            FilmEnabled = filmEnabled;
            UnderwaterAmount = float.IsFinite(underwaterAmount) ? underwaterAmount : 0f;
            ChromaEnabled = chromaEnabled;
            ChromaAmount = float.IsFinite(chromaAmount) ? chromaAmount : 0.01f;
            ContrastMix = float.IsFinite(contrastMix) ? contrastMix : 0f;
            EdgeEnabled = edgeEnabled;
            PosterizeEnabled = posterizeEnabled;
            PosterizeLevels = float.IsFinite(posterizeLevels) && posterizeLevels > 0f
                ? posterizeLevels : 1f;
            TwirlAngle = float.IsFinite(twirlAngle) ? twirlAngle : 0f;
            ZoomIntensity = float.IsFinite(zoomIntensity) ? zoomIntensity : 0f;
        }

        public static ProxyPostProcessSettings Identity => RoomOnly(0f, false, 0.01f);

        static ProxyPostProcessSettings RoomOnly(float time, bool chromaEnabled, float chromaAmount,
            float contrastMix = 0f)
            => new ProxyPostProcessSettings(
            ProxyPostProcessKind.None, time, 0f, 0f, 0f, 0f, 0f, 0f, 0f,
            0f, 0f, 0f, 0f, 0f, 0f, 0f, Vector2.zero,
            Vector3.zero, Vector3.zero, Vector3.zero, IdentityTwists(),
            false, 0f, Color.white,
            false, 0f, 1f,
            false, 0f, Color.white, false, 0f, chromaEnabled, chromaAmount, contrastMix);

        public bool UsesNoise => Kind != ProxyPostProcessKind.None
            && (Mathf.Abs(Glitch) > 0.00001f || Mathf.Abs(NoiseDisplacement) > 0.00001f);

        public bool HasVisibleEffect => ChromaEnabled || UnderwaterEnabled || FilmEnabled
            || ContrastMix != 0f || EdgeEnabled || PosterizeEnabled || TwirlAngle != 0f
            || HasMainEffect;

        public bool HasMainEffect => Kind != ProxyPostProcessKind.None
            && (Mathf.Abs(Gray) > 0.00001f
                || Mathf.Abs(Barrel) > 0.00001f
                || Mathf.Abs(HorizontalDistortion) > 0.00001f
                || Mathf.Abs(VerticalDistortion) > 0.00001f
                || Mathf.Abs(FishEye) > 0.00001f
                || Mathf.Abs(Vignette) > 0.00001f
                || Mathf.Abs(Bloom) > 0.00001f
                || Mathf.Abs(AberrationX) > 0.00001f
                || Mathf.Abs(AberrationY) > 0.00001f
                || Mathf.Abs(BarrelAberrationX) > 0.00001f
                || Mathf.Abs(BarrelAberrationY) > 0.00001f
                || Mathf.Abs(Glitch) > 0.00001f
                || Mathf.Abs(NoiseDisplacement) > 0.00001f
                || Move.sqrMagnitude > 0.0000001f
                || ColoriseEnabled
                    && Mathf.Abs(ColoriseIntensity) > 0.00001f
                || HueEnabled
                || RedEnabled && RedIntensity > 0.00001f
                || HasDisplacement(Sin)
                || HasDisplacement(Cos)
                || HasDisplacement(Tan)
                || HasTwist());

        public static ProxyPostProcessKind KindFor(string objectName)
        {
            if (string.Equals(objectName, "obj_custom_gimmick", StringComparison.OrdinalIgnoreCase))
                return ProxyPostProcessKind.CustomMain;
            if (string.Equals(objectName, "obj_ram_gimmick", StringComparison.OrdinalIgnoreCase))
                return ProxyPostProcessKind.RamMain;
            return ProxyPostProcessKind.None;
        }

        public static ProxyPostProcessSettings Sample(VsmTimeline timeline, double timeMs)
        {
            if (timeline == null) return Identity;
            ProxyPostProcessKind kind = KindFor(timeline?.ObjectName);
            float seconds = (float)(timeMs / 1000.0);
            // Global cc mod, independent of the custom/ram final-screen shader.
            // Custom Songs Mod changes cc's original zero default to .01.
            float chromaAmount = M(timeline, "fx_chroma_distort", timeMs, 0.01);
            float contrastMix = 1f - M(timeline, "fx_contrast", timeMs, 1.0);
            if (kind == ProxyPostProcessKind.None) return RoomOnly(seconds, true, chromaAmount, contrastMix);
            var sin = new Vector3(
                M(timeline, "sina", timeMs, 0.0),
                M(timeline, "sinp", timeMs, 1.0),
                M(timeline, "sino", timeMs, 0.0));
            var cos = new Vector3(
                M(timeline, "cosa", timeMs, 0.0),
                M(timeline, "cosp", timeMs, 1.0),
                M(timeline, "coso", timeMs, 0.0));
            var tan = new Vector3(
                M(timeline, "tana", timeMs, 0.0),
                M(timeline, "tanp", timeMs, 1.0),
                M(timeline, "tano", timeMs, 0.0));
            var twists = new Vector4[4];
            for (int i = 0; i < twists.Length; i++)
            {
                int number = i + 1;
                twists[i] = new Vector4(
                    M(timeline, "twx" + number, timeMs, 0.0),
                    M(timeline, "twy" + number, timeMs, 0.0),
                    M(timeline, "twa" + number, timeMs, 0.0) * 0.6f,
                    M(timeline, "twr" + number, timeMs, 0.4));
            }

            var move = new Vector2(
                M(timeline, "posx", timeMs, 0.0),
                M(timeline, "posy", timeMs, 0.0));
            bool redEnabled = Mathf.Abs(M(timeline, "fx_red", timeMs, 0.0)) > 0.00001f;
            float redIntensity = Mathf.Clamp01(
                M(timeline, "fx_red_intensity", timeMs, 1.0));
            Color redTint = GimmickRecolor.TintColor(
                GimmickRecolor.HueAt(timeline, timeMs));
            var colorise = GimmickColorise.Sample(timeline, timeMs);
            var hue = GimmickHue.Sample(timeline, timeMs);
            bool filmEnabled = Math.Abs(M(timeline, "fx_film", timeMs, 0.0)) > 0.00001f;
            if (kind == ProxyPostProcessKind.RamMain)
            {
                // obj_ram_gimmick_Create_0.shader___ applies these constants before uploading.
                tan.x *= 0.6f;
                return new ProxyPostProcessSettings(kind, seconds,
                    M(timeline, "gray", timeMs, 0.0) * 0.8f,
                    0f, 0f, 0f,
                    M(timeline, "fish", timeMs, 0.0) * 0.8f,
                    M(timeline, "vig", timeMs, 0.0),
                    M(timeline, "bloom", timeMs, 0.0),
                    0f, 0f, 0f, 0f,
                    M(timeline, "glitchamp", timeMs, 0.0) * 0.5f,
                    M(timeline, "glitchoffset", timeMs, 0.0),
                    0f, move, sin, cos, tan, twists,
                    false, 0f, Color.white,
                    false, 0f, 1f,
                    false, 0f, Color.white, false, 0f, true, chromaAmount, contrastMix);
            }

            return new ProxyPostProcessSettings(kind, seconds,
                M(timeline, "gray", timeMs, 0.0),
                M(timeline, "barrel", timeMs, 0.0) + M(timeline, "barrel2", timeMs, 0.0),
                M(timeline, "hdistort", timeMs, 0.0),
                M(timeline, "vdistort", timeMs, 0.0),
                M(timeline, "fish", timeMs, 0.0),
                M(timeline, "vig", timeMs, 0.0),
                M(timeline, "bloom", timeMs, 0.0),
                M(timeline, "abx", timeMs, 0.0),
                M(timeline, "aby", timeMs, 0.0),
                M(timeline, "barrelabx", timeMs, 0.0),
                M(timeline, "barrelaby", timeMs, 0.0),
                M(timeline, "glitchamp", timeMs, 0.0),
                M(timeline, "glitchoffset", timeMs, 0.0),
                M(timeline, "uhnoise", timeMs, 0.0),
                move, sin, cos, tan, twists,
                colorise.Enabled, colorise.Intensity, colorise.Tint,
                hue.Enabled, hue.HueShift, hue.Saturation,
                redEnabled, redIntensity, redTint, filmEnabled,
                M(timeline, "fx_underwater", timeMs, 0.01), true, chromaAmount, contrastMix,
                M(timeline, "fx_edge", timeMs, 0.0) >= 1f,
                M(timeline, "fx_posterize_vis", timeMs, 0.0) >= 1f,
                M(timeline, "fx_posterize", timeMs, 32.0),
                M(timeline, "fx_twirl", timeMs, 0.0), M(timeline, "fx_zoom", timeMs, 0.0));
        }

        static float M(VsmTimeline timeline, string name, double timeMs, double fallback)
            => (float)timeline.ValueAt(name, timeMs, fallback);

        static bool HasDisplacement(Vector3 value)
            => Mathf.Abs(value.x) > 0.00001f
               || Mathf.Abs(value.z) > 0.00001f;

        bool HasTwist()
        {
            for (int i = 0; i < Twist.Length; i++)
                if (Mathf.Abs(Twist[i].x) > 0.00001f
                    || Mathf.Abs(Twist[i].y) > 0.00001f
                    || Mathf.Abs(Twist[i].z) > 0.00001f) return true;
            return false;
        }

        static Vector4[] IdentityTwists()
        {
            var twists = new Vector4[4];
            twists[0] = new Vector4(0f, 0f, 0f, 0.4f);
            twists[1] = new Vector4(0f, 0f, 0f, 0.4f);
            twists[2] = new Vector4(0f, 0f, 0f, 0.4f);
            twists[3] = new Vector4(0f, 0f, 0f, 0.4f);
            return twists;
        }
    }
}
