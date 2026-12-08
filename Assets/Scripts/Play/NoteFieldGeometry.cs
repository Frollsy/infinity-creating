namespace InfinityCreating.Play
{
    /// <summary>
    /// The single source of truth for "where is this note drawn right now".
    ///
    /// <para>Everything that has to sit on a note — the note sprites themselves and every hit
    /// effect (sparks, diamond dust, judgement boxes) — resolves its position through this
    /// function. Any gimmick that moves notes must therefore be expressed in
    /// <see cref="NoteMotionSnapshot.X"/>, <see cref="NoteMotionSnapshot.Y"/> or
    /// <see cref="NoteMotionSnapshot.FieldRotationFor"/>; nothing else has to be taught about it.
    /// That replaces the reference's duplicate effect formula
    /// (<c>obj_note_rendering_Step_0:55</c> passes <c>lane.position + gmlNoteModsX(...)</c>) with
    /// one shared implementation that also carries the <c>fieldrot</c> extension.</para>
    ///
    /// <para>Returns playfield space (x right, y up, judgement line at 36) <b>after</b> the
    /// fieldrot rotation, so callers must not rotate the result again.</para>
    /// </summary>
    public static class NoteFieldGeometry
    {
        /// <summary>
        /// Resolves a note anchor. <paramref name="distance"/> is the note's scroll distance in ms
        /// (0 = on the judgement line). Returns false for an invalid lane or a missing snapshot.
        /// </summary>
        public static bool TryScreen(NoteMotionSnapshot motion, int lane, int groupId,
            double distance, out double x, out double y, out float clockwiseDeg)
        {
            x = 0.0;
            y = 0.0;
            clockwiseDeg = 0f;
            if (motion == null || lane < 0 || lane >= NoteFieldLayout.LaneCount) return false;

            double unrotatedX = NoteFieldLayout.BaseLaneX(lane) + motion.X(distance, lane, groupId);
            double unrotatedY = NoteFieldLayout.PlayfieldY(
                NoteFieldLayout.NoteAlignmentOffset + motion.Y(distance, lane, groupId));
            clockwiseDeg = (float)motion.FieldRotationFor(lane, groupId);

            NoteFieldRotation.Rotate(unrotatedX, unrotatedY,
                NoteFieldLayout.JudgeLineCenterX,
                NoteFieldRotation.PivotYOf(motion.JudgementLineY),
                clockwiseDeg, out x, out y);
            return true;
        }

        /// <summary>
        /// Same rotation applied to an arbitrary playfield point; used by the hold drawer, whose
        /// body bounds and judge-line clipping are computed in unrotated space.
        /// </summary>
        public static void Rotate(NoteMotionSnapshot motion, double x, double y, int lane,
            int groupId, out double rotatedX, out double rotatedY)
        {
            if (motion == null)
            {
                rotatedX = x;
                rotatedY = y;
                return;
            }
            NoteFieldRotation.Rotate(x, y,
                NoteFieldLayout.JudgeLineCenterX,
                NoteFieldRotation.PivotYOf(motion.JudgementLineY),
                motion.FieldRotationFor(lane, groupId), out rotatedX, out rotatedY);
        }

        /// <summary>Same rotation for a wide bar, i.e. including its shape's <c>fieldrotind</c>.</summary>
        public static void RotateWide(NoteMotionSnapshot motion, double x, double y, int lane,
            int groupId, int mask, out double rotatedX, out double rotatedY)
        {
            if (motion == null)
            {
                rotatedX = x;
                rotatedY = y;
                return;
            }
            NoteFieldRotation.Rotate(x, y,
                NoteFieldLayout.JudgeLineCenterX,
                NoteFieldRotation.PivotYOf(motion.JudgementLineY),
                motion.FieldRotationWide(lane, groupId, mask), out rotatedX, out rotatedY);
        }

        /// <summary>
        /// The anchor a hit effect uses.
        ///
        /// <para>x follows the note at <paramref name="distance"/> (lane base plus the current
        /// <c>xoffset</c> family). <b>y is the note's zero-error position</b> — the Y it has when it
        /// is exactly on time (<c>distance = 0</c>) — instead of the distance at the moment of the
        /// press. That keeps two things true at once:</para>
        /// <list type="bullet">
        /// <item><c>yoffset</c> / <c>wave</c> / <c>beat</c> still move the effect with the note, so
        /// an offset chart keeps its visual layout;</item>
        /// <item>a human press anywhere inside the timing window does not drag the effect
        /// vertically (the reference avoids this by pinning <c>TARGET_Y_POS()</c>).</item>
        /// </list>
        /// </summary>
        public static bool TryJudgeAnchor(NoteMotionSnapshot motion, int lane, int groupId,
            double distance, out double x, out double y, out float clockwiseDeg)
            => TryJudgeAnchor(motion, lane, groupId, distance, 0.0,
                out x, out y, out clockwiseDeg);

        /// <summary>
        /// Same anchor with the lane pushed sideways by <paramref name="xShift"/> original pixels.
        /// A wide bumper is judged on its first covered column but must emit its effects on the
        /// middle of the bar (see <see cref="WideBumper.CenterOffset"/>).
        /// </summary>
        public static bool TryJudgeAnchor(NoteMotionSnapshot motion, int lane, int groupId,
            double distance, double xShift, out double x, out double y, out float clockwiseDeg)
        {
            x = 0.0;
            y = 0.0;
            clockwiseDeg = 0f;
            if (motion == null || lane < 0 || lane >= NoteFieldLayout.LaneCount) return false;

            double unrotatedX = NoteFieldLayout.BaseLaneX(lane) + xShift
                + motion.X(distance, lane, groupId);
            // zero-error y: same Y the note drawer uses, but sampled at distance 0
            double unrotatedY = NoteFieldLayout.PlayfieldY(motion.Y(0.0, lane, groupId));
            clockwiseDeg = (float)motion.FieldRotationFor(lane, groupId);

            NoteFieldRotation.Rotate(unrotatedX, unrotatedY,
                NoteFieldLayout.JudgeLineCenterX,
                NoteFieldRotation.PivotYOf(motion.JudgementLineY),
                clockwiseDeg, out x, out y);
            return true;
        }

        /// <summary>
        /// Anchor for a wide bar. The bar is judged on its first covered column but sits on the
        /// middle of the span, and it follows the wide channel (<c>...ind7</c>) deltas — the same
        /// numbers <c>PlayfieldView</c> draws with, so effects stay glued to the bar.
        /// </summary>
        public static bool TryWideJudgeAnchor(NoteMotionSnapshot motion, int mask, int lane,
            int groupId, double distance, out double x, out double y, out float clockwiseDeg)
        {
            x = 0.0;
            y = 0.0;
            clockwiseDeg = 0f;
            if (motion == null || lane < 0 || lane >= NoteFieldLayout.LaneCount) return false;

            double unrotatedX = NoteFieldLayout.BaseLaneX(lane) + WideBumper.CenterOffset(mask)
                + motion.XWide(distance, lane, groupId, mask);
            double unrotatedY = NoteFieldLayout.PlayfieldY(motion.YWide(0.0, lane, groupId, mask));
            clockwiseDeg = (float)motion.FieldRotationWide(lane, groupId, mask);

            NoteFieldRotation.Rotate(unrotatedX, unrotatedY,
                NoteFieldLayout.JudgeLineCenterX,
                NoteFieldRotation.PivotYOf(motion.JudgementLineY),
                clockwiseDeg, out x, out y);
            return true;
        }
    }
}
