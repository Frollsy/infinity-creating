using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// <c>fieldrot</c> — Infinity/Creating extension: rotates the whole note layer as one rigid body
    /// around the judgement line's midpoint. The original has no such field; <c>noterot</c> only
    /// spins each note sprite in place.
    ///
    /// <para>Sign convention: <b>positive degrees rotate clockwise on screen</b>. Unity's Z rotation
    /// is counter-clockwise positive, so the sprite angle is the negated value and the position
    /// maths uses <c>-deg</c>.</para>
    ///
    /// <para>Note positions stay where the lane maths put them (judgement, culling and the scroll
    /// phase are untouched); only the drawn position/angle of the note sprites is transformed.</para>
    /// </summary>
    public static class NoteFieldRotation
    {
        /// <summary>Axis of rotation: the middle of the judgement line, in playfield space.</summary>
        public const double DefaultPivotX = 160.5;

        /// <summary>Judgement line Y in playfield space (180 - 144, see PlayfieldView.JudgeY).</summary>
        public const double DefaultPivotY = 36.0;

        /// <summary>
        /// Rotates <paramref name="x"/>,<paramref name="y"/> around the pivot. Non-finite or zero
        /// angles return the input untouched.
        /// </summary>
        public static void Rotate(double x, double y, double pivotX, double pivotY,
            double clockwiseDeg, out double outX, out double outY)
        {
            outX = x;
            outY = y;
            if (!double.IsFinite(clockwiseDeg) || Math.Abs(clockwiseDeg) < 1e-9) return;
            if (!double.IsFinite(pivotX) || !double.IsFinite(pivotY)) return;

            double radians = -clockwiseDeg * (Math.PI / 180.0);
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            double dx = x - pivotX;
            double dy = y - pivotY;
            outX = pivotX + dx * cos - dy * sin;
            outY = pivotY + dx * sin + dy * cos;
        }

        /// <summary>Sprite Z angle for a clockwise rotation value (Unity is CCW-positive).</summary>
        public static float SpriteAngle(double clockwiseDeg)
            => double.IsFinite(clockwiseDeg) ? (float)(-clockwiseDeg) : 0f;

        /// <summary>Original <c>TARGET_Y_POS</c> mirrored into playfield space: the current line Y.</summary>
        public static double PivotYOf(double judgementLineY) => 180.0 - judgementLineY;
    }
}
