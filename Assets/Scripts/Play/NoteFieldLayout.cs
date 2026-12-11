namespace InfinityCreating.Play
{
    /// <summary>
    /// Playfield layout constants and the lane base position. Lives in the pure layer so the note
    /// renderer and the hit effects can share one definition (docs/ARCHITECTURE.md R1).
    /// </summary>
    public static class NoteFieldLayout
    {
        public const int LaneCount = NoteMotion.LaneCount;
        public const int KeyLaneCount = 4;
        public const double CanvasWidth = 320.0;
        public const double FieldHeight = 180.0;
        /// <summary>Original cc_Create_0 lane width.</summary>
        public const double LaneWidth = 23.0;
        public const double NoteHeight = 7.0;
        public const double HoldBodyWidth = 9.0;
        public const double JudgeLineHalfWidth = 52.0;
        /// <summary>Vertical sprite alignment used by the original note drawer.</summary>
        public const double NoteAlignmentOffset = 3.0;
        /// <summary>Judgement line Y in playfield space (180 - 144).</summary>
        public const double JudgeY = 36.0;
        /// <summary>Middle of the judgement line, the fieldrot pivot.</summary>
        public const double JudgeLineCenterX = 160.5;
        /// <summary>The visible 93-pixel strip inside the 320-pixel lane overlay texture.</summary>
        public const double TrackLeft = 114.0;
        public const double TrackWidth = 93.0;

        /// <summary>
        /// Original cc_Create_0 lane positions: keys 126/149/172/195 and bumpers 137/160/183.
        /// Bumper positions are integer pixels, not half-pixel seam coordinates.
        /// </summary>
        public static double BaseLaneX(int lane)
        {
            if (lane < KeyLaneCount) return 126 + LaneWidth * lane;
            return 137 + LaneWidth * (lane - KeyLaneCount);
        }

        /// <summary>Mirrors a GameMaker-space Y (downwards) into playfield space (upwards).</summary>
        public static double PlayfieldY(double gmY) => FieldHeight - gmY;
    }
}
