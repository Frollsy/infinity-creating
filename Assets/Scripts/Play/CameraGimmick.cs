using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// IC extension: a camera/3D transform for the gameplay layer.
    ///
    /// <para>The reference renders the playfield flat and puts every effect into a 2D composite.
    /// IC can additionally place the whole gameplay world in 3D in front of a perspective camera,
    /// which is what the <c>cam*</c> tracks drive. The transform is applied to a container that
    /// holds the playfield, hit boxes, press beams and hit particles; the HUD, the fixed combo dust
    /// and the slash layer stay outside so they keep looking flat.</para>
    ///
    /// <para>The camera itself is only switched to perspective while this is active (and only when
    /// the chart runs through the proxy composite), and the field of view is chosen so the z=0 plane
    /// still maps 1:1 to the 320x180 canvas. Charts that never write these tracks therefore render
    /// exactly as before.</para>
    /// </summary>
    public struct CameraState
    {
        /// <summary>Gate: <c>cam3d</c>. Non-zero opts the chart into the 3D path.</summary>
        public bool Enabled;
        /// <summary>World translation in 320x180 pixels; y is GameMaker-style (positive = down).</summary>
        public double X, Y;
        /// <summary>World depth in pixels; positive pushes the field away from the camera.</summary>
        public double Z;
        /// <summary>Clockwise degrees around each axis; positive X tips the top away, positive Y tips the right away.</summary>
        public double RotX, RotY, RotZ;
        /// <summary>Uniform scale.</summary>
        public double Zoom;
        /// <summary>Rotation/scale pivot in playfield coordinates (y up).</summary>
        public double PivotX, PivotY;

        public static CameraState Identity => new CameraState
        {
            Enabled = false,
            X = 0.0,
            Y = 0.0,
            Z = 0.0,
            RotX = 0.0,
            RotY = 0.0,
            RotZ = 0.0,
            Zoom = 1.0,
            PivotX = CameraGimmick.DefaultPivotX,
            PivotY = CameraGimmick.DefaultPivotY,
        };
    }

    /// <summary>Pure sampler for the camera tracks; rendering lives in Game/PlayfieldView.</summary>
    public static class CameraGimmick
    {
        /// <summary>Distance from the camera to the z=0 plane, in 320x180 pixels.</summary>
        public const double DefaultDistance = 720.0;

        /// <summary>Canvas centre; the camera sits here and is the default pivot.</summary>
        public const double DefaultPivotX = 160.0;
        public const double DefaultPivotY = 90.0;

        /// <summary>Half the canvas height: the field of view is derived from 90px at the plane.</summary>
        public const double HalfHeight = 90.0;

        public const double MinZoom = 0.25;
        public const double MaxZoom = 4.0;
        public const double MaxTiltDegrees = 75.0;
        public const double MaxOffset = 2000.0;
        public const double MinDepth = -300.0;
        public const double MaxDepth = 900.0;
        public const double MaxPivot = 400.0;

        public const string TrackEnabled = "cam3d";
        public const string TrackX = "camx";
        public const string TrackY = "camy";
        public const string TrackZ = "camz";
        public const string TrackRotX = "camrotx";
        public const string TrackRotY = "camroty";
        public const string TrackRotZ = "camrotz";
        public const string TrackZoom = "camzoom";
        public const string TrackPivotX = "campivotx";
        public const string TrackPivotY = "campivoty";

        /// <summary>
        /// Vertical field of view that keeps the z=0 plane filling exactly 180 pixels of height at
        /// <paramref name="distance"/>: the orthographic look is the identity case of this camera.
        /// </summary>
        public static double FieldOfView(double distance = DefaultDistance)
        {
            if (!double.IsFinite(distance) || distance <= 1.0) distance = DefaultDistance;
            return 2.0 * Math.Atan(HalfHeight / distance) * 180.0 / Math.PI;
        }

        /// <summary>Visible height at the z=0 plane for a fov/distance pair (test hook).</summary>
        public static double VisibleHeight(double fovDegrees, double distance)
            => 2.0 * distance * Math.Tan(fovDegrees * Math.PI / 180.0 * 0.5);

        public static CameraState Sample(VsmTimeline timeline, ModValueStore store, double timeMs)
        {
            var state = CameraState.Identity;
            if (timeline == null) return state;

            double Val(string name, double fallback)
                => ModRead.At(store, timeline, name, timeMs, fallback);

            state.Enabled = Val(TrackEnabled, 0.0) != 0.0;
            state.X = Clamp(Val(TrackX, 0.0), -MaxOffset, MaxOffset);
            state.Y = Clamp(Val(TrackY, 0.0), -MaxOffset, MaxOffset);
            state.Z = Clamp(Val(TrackZ, 0.0), MinDepth, MaxDepth);
            state.RotX = Clamp(Val(TrackRotX, 0.0), -MaxTiltDegrees, MaxTiltDegrees);
            state.RotY = Clamp(Val(TrackRotY, 0.0), -MaxTiltDegrees, MaxTiltDegrees);
            state.RotZ = WrapDegrees(Val(TrackRotZ, 0.0));
            state.Zoom = Clamp(Val(TrackZoom, 1.0), MinZoom, MaxZoom);
            state.PivotX = Clamp(Val(TrackPivotX, DefaultPivotX), -MaxPivot, MaxPivot);
            state.PivotY = Clamp(Val(TrackPivotY, DefaultPivotY), -MaxPivot, MaxPivot);
            return state;
        }

        /// <summary>
        /// True when the transform is the identity, i.e. nothing has to move. The pivot alone does
        /// not count: with no rotation or scale it has no effect, so a chart that only writes
        /// <c>campivotx</c> keeps the orthographic path.
        /// </summary>
        public static bool IsIdentity(in CameraState state)
            => state.Zoom == 1.0
               && state.X == 0.0 && state.Y == 0.0 && state.Z == 0.0
               && state.RotX == 0.0 && state.RotY == 0.0 && state.RotZ == 0.0;

        /// <summary>
        /// How much wider the visible world becomes at most. Used to relax the playfield culling
        /// thresholds so notes that would still land on screen are not dropped while zoomed out or
        /// tilted. Never below 1 (no change) and capped at 4.
        /// </summary>
        public static double CullingScale(in CameraState state)
        {
            double zoom = state.Zoom <= 0.0 ? 1.0 : state.Zoom;
            double cos = Math.Abs(Math.Cos(state.RotX * Math.PI / 180.0)
                * Math.Cos(state.RotY * Math.PI / 180.0));
            if (cos < 0.05) cos = 0.05;
            double scale = 1.0 / (zoom * cos);
            return Clamp(scale, 1.0, 4.0);
        }

        /// <summary>Clockwise-positive z rotation becomes a negative Unity z angle (y-up playfield).</summary>
        public static double UnityRotationZ(double degrees) => -degrees;

        /// <summary>GameMaker-style positive-down y becomes a negative Unity y offset.</summary>
        public static double UnityOffsetY(double gameMakerY) => -gameMakerY;

        static double Clamp(double value, double min, double max)
        {
            if (!double.IsFinite(value)) return min <= 0.0 && max >= 0.0 ? 0.0 : min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        static double WrapDegrees(double value)
        {
            if (!double.IsFinite(value)) return 0.0;
            value %= 360.0;
            if (value > 180.0) value -= 360.0;
            if (value < -180.0) value += 360.0;
            return value;
        }
    }
}
