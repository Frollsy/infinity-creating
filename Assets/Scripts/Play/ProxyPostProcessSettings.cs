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
        public readonly float Invert;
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
            float posterizeLevels = 32f, float twirlAngle = 0f, float zoomIntensity = 0f, float invert = 0f)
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
            Invert = invert;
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
            && (Invert != 0f || Mathf.Abs(Gray) > 0.00001f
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

        public static ProxyPostProcessSettings Sample(VsmTimeline timeline, double timeMs,
            ModValueStore store = null)
        {
            if (timeline == null) return Identity;
            // Every value read below goes through the store first, so a custom mpf write
            // shadows the .vsm timeline for exactly as long as nothing is animating it.
            float Val(string name, double fallback)
                => (float)ModRead.At(store, timeline, name, timeMs, fallback);
            ProxyPostProcessKind kind = KindFor(timeline?.ObjectName);
            float seconds = (float)(timeMs / 1000.0);
            // Global cc mod, independent of the custom/ram final-screen shader.
            // Custom Songs Mod changes cc's original zero default to .01.
            float chromaAmount = Val("fx_chroma_distort", 0.01);
            float contrastMix = 1f - Val("fx_contrast", 1.0);
            if (kind == ProxyPostProcessKind.None) return RoomOnly(seconds, true, chromaAmount, contrastMix);
            var sin = new Vector3(
                Val("sina", 0.0),
                Val("sinp", 1.0),
                Val("sino", 0.0));
            var cos = new Vector3(
                Val("cosa", 0.0),
                Val("cosp", 1.0),
                Val("coso", 0.0));
            var tan = new Vector3(
                Val("tana", 0.0),
                Val("tanp", 1.0),
                Val("tano", 0.0));
            var twists = new Vector4[4];
            for (int i = 0; i < twists.Length; i++)
            {
                int number = i + 1;
                twists[i] = new Vector4(
                    Val("twx" + number, 0.0),
                    Val("twy" + number, 0.0),
                    Val("twa" + number, 0.0) * 0.6f,
                    Val("twr" + number, 0.4));
            }

            var move = new Vector2(
                Val("posx", 0.0),
                Val("posy", 0.0));
            bool redEnabled = Mathf.Abs(Val("fx_red", 0.0)) > 0.00001f;
            float redIntensity = Mathf.Clamp01(
                Val("fx_red_intensity", 1.0));
            Color redTint = GimmickRecolor.TintColor(
                GimmickRecolor.HueAt(timeline, timeMs, store));
            var colorise = GimmickColorise.Sample(timeline, timeMs, store);
            var hue = GimmickHue.Sample(timeline, timeMs, store);
            bool filmEnabled = Math.Abs(Val("fx_film", 0.0)) > 0.00001f;
            if (kind == ProxyPostProcessKind.RamMain)
            {
                // obj_ram_gimmick_Create_0.shader___ applies these constants before uploading.
                tan.x *= 0.6f;
                return new ProxyPostProcessSettings(kind, seconds,
                    Val("gray", 0.0) * 0.8f,
                    0f, 0f, 0f,
                    Val("fish", 0.0) * 0.8f,
                    Val("vig", 0.0),
                    Val("bloom", 0.0),
                    0f, 0f, 0f, 0f,
                    Val("glitchamp", 0.0) * 0.5f,
                    Val("glitchoffset", 0.0),
                    0f, move, sin, cos, tan, twists,
                    false, 0f, Color.white,
                    false, 0f, 1f,
                    false, 0f, Color.white, false, 0f, true, chromaAmount, contrastMix);
            }

            return new ProxyPostProcessSettings(kind, seconds,
                Val("gray", 0.0),
                Val("barrel", 0.0) + Val("barrel2", 0.0),
                Val("hdistort", 0.0),
                Val("vdistort", 0.0),
                Val("fish", 0.0),
                Val("vig", 0.0),
                Val("bloom", 0.0),
                Val("abx", 0.0),
                Val("aby", 0.0),
                Val("barrelabx", 0.0),
                Val("barrelaby", 0.0),
                Val("glitchamp", 0.0),
                Val("glitchoffset", 0.0),
                Val("uhnoise", 0.0),
                move, sin, cos, tan, twists,
                colorise.Enabled, colorise.Intensity, colorise.Tint,
                hue.Enabled, hue.HueShift, hue.Saturation,
                redEnabled, redIntensity, redTint, filmEnabled,
                Val("fx_underwater", 0.01), true, chromaAmount, contrastMix,
                Val("fx_edge", 0.0) >= 1f,
                Val("fx_posterize_vis", 0.0) >= 1f,
                Val("fx_posterize", 32.0),
                Val("fx_twirl", 0.0), Val("fx_zoom", 0.0), Val("fx_inv", 0.0));
        }

        bool HasDisplacement(Vector3 value) => Kind == ProxyPostProcessKind.CustomMain
            ? value.x != 0f && value.y != 0f
            : Mathf.Abs(value.x) > 0.00001f || Mathf.Abs(value.z) > 0.00001f;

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
