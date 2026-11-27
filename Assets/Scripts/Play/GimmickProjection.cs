using System;
using UnityEngine;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Projects a local draw rectangle through a potentially non-affine matrix and exposes the
    /// inverse homography for shader-based trapezoid rendering. Unity's GUI.matrix ignores the
    /// perspective row, so the quad itself is drawn as its screen-space bounding rectangle.
    /// </summary>
    public readonly struct GimmickProjection
    {
        const float Epsilon = 1e-7f;

        readonly float a00, a01, a02;
        readonly float a10, a11, a12;
        readonly float a20, a21, a22;
        readonly float i00, i01, i02;
        readonly float i10, i11, i12;
        readonly float i20, i21, i22;

        public readonly Rect Bounds;
        public readonly bool Valid;

        GimmickProjection(Rect drawRect,
            float a00, float a01, float a02,
            float a10, float a11, float a12,
            float a20, float a21, float a22, Rect? horizonBounds)
        {
            this.a00 = a00;
            this.a01 = a01;
            this.a02 = a02;
            this.a10 = a10;
            this.a11 = a11;
            this.a12 = a12;
            this.a20 = a20;
            this.a21 = a21;
            this.a22 = a22;

            float determinant = a00 * (a11 * a22 - a12 * a21)
                - a01 * (a10 * a22 - a12 * a20)
                + a02 * (a10 * a21 - a11 * a20);
            Valid = Math.Abs(determinant) > Epsilon;
            if (!Valid)
            {
                i00 = i01 = i02 = i10 = i11 = i12 = i20 = i21 = i22 = 0f;
                Bounds = drawRect;
                return;
            }

            float inverse = 1f / determinant;
            i00 = (a11 * a22 - a12 * a21) * inverse;
            i01 = (a02 * a21 - a01 * a22) * inverse;
            i02 = (a01 * a12 - a02 * a11) * inverse;
            i10 = (a12 * a20 - a10 * a22) * inverse;
            i11 = (a00 * a22 - a02 * a20) * inverse;
            i12 = (a02 * a10 - a00 * a12) * inverse;
            i20 = (a10 * a21 - a11 * a20) * inverse;
            i21 = (a01 * a20 - a00 * a21) * inverse;
            i22 = (a00 * a11 - a01 * a10) * inverse;

            if (horizonBounds.HasValue)
            {
                Bounds = horizonBounds.Value;
                return;
            }

            Vector2 p00 = ProjectPoint(a00, a01, a02, a10, a11, a12, a20, a21, a22,
                0f, 0f, out bool ok00);
            Vector2 p10 = ProjectPoint(a00, a01, a02, a10, a11, a12, a20, a21, a22,
                1f, 0f, out bool ok10);
            Vector2 p01 = ProjectPoint(a00, a01, a02, a10, a11, a12, a20, a21, a22,
                0f, 1f, out bool ok01);
            Vector2 p11 = ProjectPoint(a00, a01, a02, a10, a11, a12, a20, a21, a22,
                1f, 1f, out bool ok11);
            Vector2 min = Vector2.Min(Vector2.Min(p00, p10), Vector2.Min(p01, p11));
            Vector2 max = Vector2.Max(Vector2.Max(p00, p10), Vector2.Max(p01, p11));
            Valid &= ok00 && ok10 && ok01 && ok11
                && float.IsFinite(min.x) && float.IsFinite(min.y)
                && float.IsFinite(max.x) && float.IsFinite(max.y);
            Bounds = new Rect(min.x, min.y, Math.Max(0f, max.x - min.x),
                Math.Max(0f, max.y - min.y));
        }

        public static GimmickProjection Build(in Matrix4x4 localToScreen, Rect drawRect,
            Rect? horizonBounds = null)
        {
            float w = drawRect.width;
            float h = drawRect.height;
            float x = drawRect.x;
            float y = drawRect.y;
            return new GimmickProjection(drawRect,
                localToScreen.m00 * w, localToScreen.m01 * h,
                localToScreen.m00 * x + localToScreen.m01 * y + localToScreen.m03,
                localToScreen.m10 * w, localToScreen.m11 * h,
                localToScreen.m10 * x + localToScreen.m11 * y + localToScreen.m13,
                localToScreen.m30 * w, localToScreen.m31 * h,
                localToScreen.m30 * x + localToScreen.m31 * y + localToScreen.m33, horizonBounds);
        }

        public Vector2 Inverse(Vector2 screen)
        {
            float z = i20 * screen.x + i21 * screen.y + i22;
            if (Math.Abs(z) <= Epsilon) return new Vector2(float.NaN, float.NaN);
            return new Vector2(
                (i00 * screen.x + i01 * screen.y + i02) / z,
                (i10 * screen.x + i11 * screen.y + i12) / z);
        }

        public Vector2 Project(float u, float v) => ProjectNormalized(u, v, out _);

        Vector2 ProjectNormalized(float u, float v, out bool valid)
            => ProjectPoint(a00, a01, a02, a10, a11, a12, a20, a21, a22, u, v, out valid);

        static Vector2 ProjectPoint(float a00, float a01, float a02,
            float a10, float a11, float a12, float a20, float a21, float a22,
            float u, float v, out bool valid)
        {
            float z = a20 * u + a21 * v + a22;
            valid = Math.Abs(z) > Epsilon;
            if (!valid) return Vector2.zero;
            return new Vector2(
                (a00 * u + a01 * v + a02) / z,
                (a10 * u + a11 * v + a12) / z);
        }

        public Vector4 InverseRow0 => new Vector4(i00, i01, i02, 0f);
        public Vector4 InverseRow1 => new Vector4(i10, i11, i12, 0f);
        public Vector4 InverseRow2 => new Vector4(i20, i21, i22, 0f);
    }
}
