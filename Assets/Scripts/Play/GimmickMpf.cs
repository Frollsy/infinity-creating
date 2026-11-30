using System;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Runtime callbacks attached to .vsm mpf entries. They mutate proxy fields after the normal
    /// timeline has been sampled and before the compositor draws the frame.
    /// </summary>
    public static class GimmickMpfSampler
    {
        const double Pi = Math.PI;

        enum BuiltIn { None, Quake, Spin3D, Wiggle, Swirl, RamQuake, RamWiggle, RamFlicker,
            SpinProxyZero, SpinProxyOne, SpinProxies }

        public static bool HasBuiltIn(string objectName, string name)
            => ResolveBuiltIn(objectName, name) != BuiltIn.None;

        static BuiltIn ResolveBuiltIn(string objectName, string name)
        {
            if (string.Equals(objectName, "obj_ram_gimmick", StringComparison.OrdinalIgnoreCase))
            {
                if (name.IndexOf("@195@", StringComparison.Ordinal) >= 0) return BuiltIn.RamQuake;
                if (name.IndexOf("@472@", StringComparison.Ordinal) >= 0) return BuiltIn.RamWiggle;
                if (name.IndexOf("@981@", StringComparison.Ordinal) >= 0) return BuiltIn.RamFlicker;
                return BuiltIn.None;
            }
            if (ProxyCompositionState.IsMode00Object(objectName))
            {
                if (name.Equals("spinProxyZero", StringComparison.OrdinalIgnoreCase)) return BuiltIn.SpinProxyZero;
                if (name.Equals("spinProxyOne", StringComparison.OrdinalIgnoreCase)) return BuiltIn.SpinProxyOne;
                if (name.Equals("spinProxies", StringComparison.OrdinalIgnoreCase)) return BuiltIn.SpinProxies;
                return BuiltIn.None;
            }
            if (name.Equals("quake", StringComparison.OrdinalIgnoreCase)) return BuiltIn.Quake;
            if (name.Equals("spin3D", StringComparison.OrdinalIgnoreCase)) return BuiltIn.Spin3D;
            if (name.Equals("wiggle", StringComparison.OrdinalIgnoreCase)) return BuiltIn.Wiggle;
            if (name.Equals("swirl", StringComparison.OrdinalIgnoreCase)) return BuiltIn.Swirl;
            return BuiltIn.None;
        }

        public static void Apply(VsmTimeline timeline, double timeMs,
            GimmickProxySnapshot[] proxies, int proxyCount, ModValueStore store = null)
        {
            if (timeline == null || proxies == null || proxies.Length == 0 ||
                proxyCount <= 0 || timeline.PerFrameEvents.Count == 0)
                return;
            proxyCount = Math.Min(proxyCount, proxies.Length);

            double beat = timeline.BeatAtTime(timeMs);
            for (int i = 0; i < timeline.PerFrameEvents.Count; i++)
            {
                var entry = timeline.PerFrameEvents[i];
                if (beat <= entry.StartBeat || beat >= entry.EndBeat) continue;

                switch (ResolveBuiltIn(timeline.ObjectName, entry.Name))
                {
                    case BuiltIn.RamQuake:
                        Quake(store, timeline, timeMs, beat, proxies, proxyCount, ram: true);
                        break;
                    case BuiltIn.RamWiggle:
                        RamWiggle(store, timeline, timeMs, beat, proxies, proxyCount);
                        break;
                    case BuiltIn.RamFlicker:
                        RamFlicker(store, timeline, timeMs, beat, proxies, proxyCount);
                        break;
                    case BuiltIn.SpinProxyZero:
                        Spin00Proxy(store, timeline, timeMs, beat, proxies, proxyCount, 0);
                        break;
                    case BuiltIn.SpinProxyOne:
                        Spin00Proxy(store, timeline, timeMs, beat, proxies, proxyCount, 1);
                        break;
                    case BuiltIn.SpinProxies:
                        Spin00Proxies(store, timeline, timeMs, beat, proxies, proxyCount);
                        break;
                    case BuiltIn.Quake:
                        Quake(store, timeline, timeMs, beat, proxies, proxyCount, ram: false);
                        break;
                    case BuiltIn.Spin3D:
                        Spin3D(store, timeline, timeMs, beat, proxies, proxyCount);
                        break;
                    case BuiltIn.Wiggle:
                        Wiggle(store, timeline, timeMs, beat, proxies, proxyCount);
                        break;
                    case BuiltIn.Swirl:
                        Swirl(store, timeline, timeMs, beat, proxies, proxyCount);
                        break;
                }
            }
        }

        static void Quake(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount, bool ram)
        {
            uint state = unchecked((uint)Math.Floor(beat * 32.0));
            int count = Math.Min(8, proxyCount);
            for (int i = 0; i < count; i++)
            {
                double vibration = Global(store, timeline, "prvib", timeMs, 0.0);
                state = NextRandom(state);
                double random = (state & 0x00FFFFFFu) / 16777216.0;
                double prxd = random * vibration * 2.0 - vibration;
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "prxd", prxd, x: true);
            }
        }

        static void Spin3D(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount)
        {
            double radiusX = Global(store, timeline, "spinradiusx", timeMs, 0.0);
            double radiusZ = Global(store, timeline, "spinradiusz", timeMs, 0.0);
            double fakeZ = Global(store, timeline, "fakezy", timeMs, 0.0);
            double fakeZY = Global(store, timeline, "fakezyb", timeMs, 0.0);
            double floatValue = Global(store, timeline, "float", timeMs, 0.0);
            double rotationDirection = Global(store, timeline, "rotdir", timeMs, 1.0);
            int count = Math.Min(4, proxyCount);
            for (int i = 0; i < count; i++)
            {
                double angle = 50.26548245743669 + ((beat - 180.0) * Pi / 12.0);
                double quadrant = Pi * 0.5 * i + Pi;
                double finalAngle = Mod(angle - quadrant, Pi * 0.5) + quadrant;
                double xp = Math.Cos(finalAngle);
                double zp = Math.Sin(finalAngle);
                double prx = xp * radiusX + 20.0 * floatValue * Math.Sin(finalAngle * 2.0);
                double pry = 20.0 * floatValue * Math.Cos(finalAngle * 2.0);
                double przm = 1.0 - zp * radiusZ;
                bool alternate = ((i % 2 == 0 && Mod(beat, 12.0) < 6.0)
                    || (i % 2 == 1 && Mod(beat, 12.0) >= 6.0));
                double przy = (alternate ? fakeZ : 1.0) * fakeZY;
                double prrz = 10.0 * floatValue * Math.Sin(finalAngle * 2.0);

                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "prx", prx, x: true);
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "pry", pry, x: false);
                SetScaleAndRotation(store, proxies[i], timeline, timeMs, i, przm, przy,
                    rotationDirection, angleOverride: prrz, extraAngle: null);
            }
        }

        static void Wiggle(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount)
        {
            double radiusX = Global(store, timeline, "spinradiusx", timeMs, 0.0);
            double floatValue = Global(store, timeline, "float", timeMs, 0.0);
            double amount = Global(store, timeline, "wiggly", timeMs, 0.0)
                * (0.55 + 0.45 * Math.Cos(beat * Pi * 0.5));
            double speed = beat > 380.0 ? 4.0 : 3.0;
            double rotationDirection = Global(store, timeline, "rotdir", timeMs, 1.0);
            int count = Math.Min(4, proxyCount);
            for (int i = 0; i < count; i++)
            {
                double angle = (beat - 324.0) * Pi * speed + Pi * 0.5 * i;
                double xr = Math.Cos(angle);
                double yr = Math.Sin(angle);
                double prxc = radiusX * (-1.5 + i)
                    * (0.5 + 0.5 * Math.Cos(beat * Pi * 0.5))
                    + floatValue * (-1.5 + i);
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "prxc", prxc, x: true);
                SetScaleAndRotation(store, proxies[i], timeline, timeMs, i, null, null,
                    rotationDirection, rotationXOverride: xr * amount,
                    rotationYOverride: yr * amount,
                    extraAngleOverride: xr * amount * 0.25);
            }
        }

        static void Swirl(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount)
        {
            double radiusX = Global(store, timeline, "spinradiusx", timeMs, 0.0);
            double floatValue = Global(store, timeline, "float", timeMs, 0.0);
            double rotationDirection = Global(store, timeline, "rotdir", timeMs, 1.0);
            int pairs = Math.Min(4, proxyCount / 2);
            for (int i = 0; i < pairs; i++)
            {
                double angle = 2.0734511513692637 * i;
                double floatX = floatValue * ((0.8 * Math.Sin(angle + beat * Pi * 0.25))
                    + (0.4 * Math.Sin(angle + beat * Pi * 0.8 * 0.2)));
                double floatY = floatValue * ((0.6 * Math.Cos(angle + beat * Pi * 0.18))
                    + (0.47 * Math.Cos(angle + beat * Pi * 0.8 * 0.23)));
                double floatZ = floatValue * ((0.4 * Math.Sin(angle + beat * Pi * 0.13))
                    + (0.2 * Math.Cos(angle + beat * Pi * 0.8 * 0.16)));
                double angleA = 1.0367255756846319 * (i / 4.0);
                double angleB = 1.0367255756846319 * ((i + 0.5) / 4.0);
                double swirlXA = radiusX * 0.8 * Math.Sin(angleA + beat * Pi * 0.125);
                double swirlYA = radiusX * 0.6 * Math.Cos(angleA + beat * Pi * 0.25);
                double swirlXB = radiusX * 0.8 * Math.Sin(angleB + beat * Pi * 0.125);
                double swirlYB = radiusX * 0.6 * Math.Cos(angleB + beat * Pi * 0.25);
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "prxc", floatX + swirlXA, x: true);
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "pryc", floatY + swirlYA, x: false);
                SetScaleAndRotation(store, proxies[i], timeline, timeMs, i, null, null,
                    rotationDirection, extraAngleOverride: floatZ);
                int other = i + 4;
                ReplaceChannel(store, proxies[other], timeline, timeMs, other,
                    "prxc", floatX + swirlXB, x: true);
                ReplaceChannel(store, proxies[other], timeline, timeMs, other,
                    "pryc", floatY + swirlYB, x: false);
                SetScaleAndRotation(store, proxies[other], timeline, timeMs, other, null, null,
                    rotationDirection, extraAngleOverride: floatZ);
            }
        }

        static void RamWiggle(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount)
        {
            double radiusX = Global(store, timeline, "spinradiusx", timeMs, 0.0);
            double floatValue = Global(store, timeline, "float", timeMs, 0.0);
            double amount = Global(store, timeline, "wiggly", timeMs, 0.0) * 0.75;
            const double speed = 3.0;
            double rotationDirection = Global(store, timeline, "rotdir", timeMs, 1.0);
            int count = Math.Min(4, proxyCount);
            for (int i = 0; i < count; i++)
            {
                double angle = (beat - 324.0) * Pi * speed + Pi * 0.5 * i;
                double xr = Math.Cos(angle);
                double yr = Math.Sin(angle);
                double prxc = radiusX * (-1.5 + i)
                    * (0.5 + 0.5 * Math.Cos(beat * Pi * 0.5))
                    + floatValue * (-1.5 + i);
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "prxc", prxc, x: true);
                SetScaleAndRotation(store, proxies[i], timeline, timeMs, i, null, null,
                    rotationDirection, rotationXOverride: xr * amount,
                    rotationYOverride: yr * amount,
                    extraAngleOverride: xr * amount * 0.25);
            }
        }

        static void RamFlicker(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount)
        {
            double radiusX = Global(store, timeline, "spinradiusx", timeMs, 0.0);
            double toggle = (long)Math.Floor(beat * 60.0) % 2 == 0 ? 1.0 : -1.0;
            int count = Math.Min(4, proxyCount);
            for (int i = 0; i < count; i++)
                ReplaceChannel(store, proxies[i], timeline, timeMs, i,
                    "prxc", radiusX * toggle, x: true);
        }

        static void Spin00Proxy(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount, int proxy)
        {
            if (proxy >= proxyCount) return;
            double radius = Global(store, timeline, "spinradius", timeMs, 0.0);
            double x = 90.0 * Math.Sin(beat * Pi / 16.0) * radius;
            double y = 60.0 * Math.Cos(beat * Pi / 8.0) * radius;
            string xChannel = proxy == 0 ? "prx" : "prxb";
            string yChannel = proxy == 0 ? "pry" : "pryb";
            string rotationChannel = proxy == 0 ? "prrz" : "prrzb";
            ReplaceChannel(store, proxies[proxy], timeline, timeMs, proxy, xChannel, x, true);
            ReplaceChannel(store, proxies[proxy], timeline, timeMs, proxy, yChannel, y, false);
            double oldRotation = Proxy(store, timeline, rotationChannel, timeMs, proxy);
            double newRotation = y / 3.0;
            double rotationDirection = Global(store, timeline, "rotdir", timeMs, 1.0);
            proxies[proxy].Transform.RotationDeg +=
                (float)((newRotation - oldRotation) * rotationDirection);
        }

        static void Spin00Proxies(ModValueStore store, VsmTimeline timeline, double timeMs, double beat,
            GimmickProxySnapshot[] proxies, int proxyCount)
        {
            double radius = Global(store, timeline, "spinradius", timeMs, 0.0);
            double spiny = Global(store, timeline, "spiny", timeMs, 0.0);
            int count = Math.Min(4, proxyCount);
            for (int i = 0; i < count; i++)
            {
                double x = 90.0 * Math.Sin(beat * Pi / 16.0 + i * Pi * 0.5) * radius;
                double y = (-90.0 * spiny
                    + 90.0 * Math.Cos(beat * Pi / 16.0 + i * Pi * 0.5)) * radius;
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "prx", x, true);
                ReplaceChannel(store, proxies[i], timeline, timeMs, i, "pry", y, false);
            }
        }

        static void ReplaceChannel(ModValueStore store, GimmickProxySnapshot proxy, VsmTimeline timeline,
            double timeMs, int index, string channel, double value, bool x)
        {
            double oldValue = Proxy(store, timeline, channel, timeMs, index);
            double delta = value - oldValue;
            if (x) proxy.Transform.OffsetX += (float)delta;
            else proxy.Transform.OffsetY += (float)delta;
        }

        static void SetScaleAndRotation(ModValueStore store, GimmickProxySnapshot proxy, VsmTimeline timeline,
            double timeMs, int index, double? przm, double? przy,
            double rotationDirection, double? angleOverride = null,
            double? rotationXOverride = null, double? rotationYOverride = null,
            double? extraAngle = null, double? extraAngleOverride = null)
        {
            double scale = (przm ?? Proxy(store, timeline, "przm", timeMs, index))
                * Proxy(store, timeline, "przmb", timeMs, index)
                * Proxy(store, timeline, "przmc", timeMs, index);
            double rx = rotationXOverride ?? Proxy(store, timeline, "prrx", timeMs, index);
            double ry = rotationYOverride ?? Proxy(store, timeline, "prry", timeMs, index);
            proxy.Transform.ScaleX = (float)(scale
                * Proxy(store, timeline, "przx", timeMs, index) * Math.Cos(rx * Pi / 180.0));
            proxy.Transform.ScaleY = (float)(scale
                * (przy ?? Proxy(store, timeline, "przy", timeMs, index))
                * Math.Cos(ry * Pi / 180.0));
            double angle = angleOverride ?? Proxy(store, timeline, "prrz", timeMs, index);
            double extra = extraAngleOverride ?? extraAngle
                ?? Proxy(store, timeline, "prrzb", timeMs, index);
            proxy.Transform.RotationDeg = (float)((angle + extra) * rotationDirection);
        }

        static void UpdateRotation(ModValueStore store, GimmickProxySnapshot proxy, VsmTimeline timeline,
            double timeMs, int index)
        {
            double rotationDirection = Global(store, timeline, "rotdir", timeMs, 1.0);
            double prrz = Proxy(store, timeline, "prrz", timeMs, index);
            double prrzb = Proxy(store, timeline, "prrzb", timeMs, index);
            proxy.Transform.RotationDeg = (float)((prrz + prrzb) * rotationDirection);
        }

        static double Proxy(ModValueStore store, VsmTimeline timeline, string name,
            double timeMs, int index)
            => ModRead.AtProxy(store, timeline, name, timeMs,
                VsmProxyDefaults.Value(name), index);

        static double Global(ModValueStore store, VsmTimeline timeline, string name, double timeMs,
            double fallback)
            => ModRead.At(store, timeline, name, timeMs, fallback);

        static double Mod(double value, double divisor)
        {
            double result = value - Math.Floor(value / divisor) * divisor;
            return result;
        }

        static uint NextRandom(uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }
}
