using System;

namespace InfinityCreating.Play
{
    // IC extension. Translation uses GM screen directions, pivots use playfield coordinates.
    public struct CameraGimmick
    {
        public const double DefaultFov = 53.13010235415598;
        public double X, Y, Z, RotX, RotY, RotZ, PivotX, PivotY, PivotZ, Zoom, Fov;
        public bool Active;
        public double Distance => 90 / Math.Tan(Fov * Math.PI / 360);

        public static CameraGimmick Sample(VsmTimeline timeline, ModValueStore mods, double ms)
        {
            if (!string.Equals(timeline?.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase)) return default;

            double Read(string name, double fallback = 0)
            {
                double value = ModRead.At(mods, timeline, name, ms, fallback);
                return double.IsFinite(value) ? value : fallback;
            }
            double Offset(string name, double fallback = 0)
                => Math.Clamp(Read(name, fallback), -10000, 10000);

            if (Read("cam3d") == 0) return default;
            var s = new CameraGimmick
            {
                X = Offset("camx"), Y = Offset("camy"), Z = Offset("camz"),
                RotX = Read("camrotx") % 360, RotY = Read("camroty") % 360,
                RotZ = Read("camrotz") % 360,
                PivotX = Offset("campivotx", 160), PivotY = Offset("campivoty", 90),
                PivotZ = Offset("campivotz"),
                Zoom = Math.Clamp(Read("camzoom", 1), 0.05, 20),
                Fov = Math.Clamp(Read("camfov", DefaultFov), 5, 150)
            };
            // FOV alone keeps the reference plane exactly 1:1. Skip the entire pass at rest.
            s.Active = s.X != 0 || s.Y != 0 || s.Z != 0 || s.Zoom != 1 ||
                s.RotX != 0 || s.RotY != 0 || s.RotZ != 0;
            return s;
        }
    }
}
