using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// <c>set_resolution</c> (Custom Gimmicks): the render-resolution multiplier for the gameplay
    /// surface. In the reference it feeds <c>obj_resolution_handler.scale_res</c>, which sizes the
    /// application surface to <c>320 * scale</c> × <c>180 * scale</c>; the gmk value is rounded and
    /// clamped to 1..8.
    ///
    /// <para>Infinity/Creating renders the proxy chain at 1280×720, so the multiplier is applied on
    /// top of that: <b>1 (the default) is the current 720p</b>, 2 is 1440p, and so on. Charts that
    /// never write the track keep today's look exactly.</para>
    /// </summary>
    public static class GimmickResolution
    {
        public const int MinScale = 1;
        public const int MaxScale = 8;
        public const int DefaultScale = 1;

        /// <summary>Rounds and clamps a sampled value; non-finite input falls back to the default.</summary>
        public static int Normalize(double raw)
        {
            if (!double.IsFinite(raw)) return DefaultScale;
            return Math.Clamp((int)Math.Round(raw), MinScale, MaxScale);
        }
    }
}
