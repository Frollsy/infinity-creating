namespace InfinityCreating.View
{
    /// <summary>
    /// Shared front-to-back ordering for SpriteRenderer gameplay visuals. Larger values draw in
    /// front. These are the image-layer priorities, not raw GameMaker depths:
    /// GameMaker uses depth = -priority.
    ///
    /// Core gameplay values come from cc_Create_0: lane 200, pressed holds 150, hold overlay 0,
    /// note -350, press indicator -360 and judgement display -1000. Hit particles are created at
    /// depth -375 in handle_judgement.gml. VSP images use their #Layer priority directly.
    /// </summary>
    public static class RenderPriority
    {
        public const int ParticleMask = -1000;
        public const int BackgroundParticle = -800;
        public const int MaskedStars = -749;
        public const int PlauditeBurst = -701;
        public const int AngelstarMode0 = -720;
        public const int GlowBack = -600;
        public const int GlowFront = -500;
        public const int AngelstarMode1 = -301;
        public const int SideTrail = -261;
        public const int SideThing = -260;
        public const int SideSpark = -259;
        public const int Slash = -255;
        public const int Fireworks = -250;
        public const int DfGrid = -250;
        public const int DfWhiteBackground = DfGrid;
        public const int DfSideLine = DfGrid;
        public const int Track = -200;
        public const int DrivenLine = Track + 1;
        public const int PressedHold = -150;
        public const int GradientStars = -101;
        public const int HoldOverlay = 0;
        public const int Text = 10;
        public const int AngelstarMode2 = 50;
        public const int BloodBar = 200;
        public const int Note = 350;
        public const int PressIndicator = 360;
        public const int HitParticles = 375;
        public const int JudgmentDisplay = 1000;
        public const int ImageUi = 1001;
        public const int FixedHud = 2000;

        public static int Hold(bool pressed) => pressed ? PressedHold : Note;

        /// <summary>
        /// Stable order inside one global priority band. The original loops lanes 0..6 and notes
        /// from nextNote upward, then draws Hold body/head/tail in that order. Unity needs distinct
        /// z values for equal sortingOrder or overlapping renderers can flicker.
        /// </summary>
        public static float StableNoteDepth(int lane, int noteIndex, int part)
        {
            return -lane * 0.001f - (noteIndex % 100000) * 0.0000001f
                - (part % 8) * 0.00000001f;
        }

        public static int ClampVsp(double priority)
        {
            if (priority <= short.MinValue) return short.MinValue;
            if (priority >= short.MaxValue) return short.MaxValue;
            return (int)System.Math.Round(priority, System.MidpointRounding.AwayFromZero);
        }
    }
}
