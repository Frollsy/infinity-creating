using System;
using System.Collections.Generic;

namespace InfinityCreating.Play
{
    /// <summary>
    /// Mutable per-frame store for gimmick values written outside the .vsm timeline.
    ///
    /// <para>The original mod keeps every gimmick in a plain GameMaker instance variable
    /// (<c>cc.mod_&lt;name&gt;</c> for global tracks, a same-named field on each proxy instance for
    /// proxy tracks): a tween writes it on every frame while it runs, an mpf script writes it with
    /// <c>set_mod_val</c>, and once nobody writes it the last value simply stays. This port samples
    /// the timeline as a pure function of time, so an outside writer needs somewhere to live; this
    /// store is that place.</para>
    ///
    /// <para>Winning rule — last writer in the frame wins, and the script runs last:</para>
    /// <list type="number">
    /// <item>A stored value shadows the timeline. An empty store means every caller sees exactly
    /// the timeline value it always did, which is what makes the migration of the sampling call
    /// sites safe.</item>
    /// <item><see cref="Refresh"/> lets the timeline reclaim a key on every frame it is actually
    /// writing, so a live tween keeps animating underneath an earlier script write.</item>
    /// <item>A value written once and never again persists, which is what makes
    /// <c>::Init::</c>-style one-shot writes behave like the original.</item>
    /// </list>
    /// </summary>
    public sealed class ModValueStore
    {
        /// <summary>Proxy index used by global mods, i.e. <c>cc.mod_&lt;name&gt;</c>.</summary>
        public const int GlobalProxy = -1;

        readonly Dictionary<Key, double> values = new Dictionary<Key, double>();
        readonly List<Key> refreshBuffer = new List<Key>();

        readonly struct Key : IEquatable<Key>
        {
            public Key(string name, int proxy)
            {
                Name = name;
                Proxy = proxy;
            }

            public readonly string Name;
            public readonly int Proxy;

            public bool Equals(Key other)
                => Proxy == other.Proxy &&
                   string.Equals(Name, other.Name, StringComparison.Ordinal);

            public override bool Equals(object obj) => obj is Key other && Equals(other);

            public override int GetHashCode()
                => (StringComparer.Ordinal.GetHashCode(Name) * 397) ^ Proxy;
        }

        /// <summary>Distinct (name, proxy) keys currently shadowing the timeline.</summary>
        public int Count => values.Count;

        /// <summary>
        /// Writes a value. Later writes in the same frame win, which is how the script keeps the
        /// last word over the tween system.
        /// </summary>
        public void Write(string name, double value, int proxy = GlobalProxy)
        {
            if (string.IsNullOrEmpty(name) || !double.IsFinite(value)) return;
            if (proxy == GlobalProxy && value is not (0 or 1) &&
                name.Equals(VsmTimeline.ScreenInvertMod, StringComparison.OrdinalIgnoreCase)) return;
            values[new Key(name, proxy)] = value;
        }

        /// <summary>
        /// Seeds a value that has no timeline source, used by the script function
        /// <c>register_mod</c>. Refreshing never overwrites it because the timeline has no track
        /// for that name.
        /// </summary>
        public void Seed(string name, double value, int proxy = GlobalProxy)
            => Write(name, value, proxy);

        public bool TryRead(string name, out double value, int proxy = GlobalProxy)
        {
            if (!string.IsNullOrEmpty(name) && values.TryGetValue(new Key(name, proxy), out value))
                return true;
            value = 0.0;
            return false;
        }

        /// <summary>
        /// Reader for gimmick samplers: the stored value when one exists, otherwise the timeline
        /// value at <paramref name="timeMs"/>. Replacing
        /// <c>timeline.ValueAt(name, t, fallback)</c> with this call is behaviour preserving while
        /// nothing has written to the store.
        /// </summary>
        public double Read(VsmTimeline timeline, string name, double timeMs, double fallback,
            int proxy = GlobalProxy)
        {
            if (TryRead(name, out double stored, proxy)) return stored;
            if (timeline == null) return fallback;
            return proxy == GlobalProxy
                ? timeline.ValueAt(name, timeMs, fallback)
                : timeline.ProxyValueAt(name, timeMs, fallback, proxy);
        }

        /// <summary>
        /// Lets the timeline reclaim stored keys. Called once per frame before the script runs, so
        /// the script stays the last writer of the frame.
        ///
        /// <para>A key counts as "the timeline is writing it" when the tween is active now, was
        /// active on the previous frame, or an event started inside this frame. The previous-frame
        /// test is what carries a tween's settled end value into the store: on the frame the tween
        /// finishes it is no longer active, but it wrote its final value on the way out. The
        /// start-between test covers zero-duration set-style events, which are never "active".</para>
        /// </summary>
        public void Refresh(VsmTimeline timeline, double previousMs, double timeMs)
        {
            if (timeline == null || values.Count == 0 || !double.IsFinite(timeMs)) return;

            refreshBuffer.Clear();
            foreach (var pair in values) refreshBuffer.Add(pair.Key);

            bool havePrevious = double.IsFinite(previousMs);
            for (int i = 0; i < refreshBuffer.Count; i++)
            {
                Key key = refreshBuffer[i];
                bool writing = key.Proxy == GlobalProxy
                    ? timeline.HasActiveEventAt(key.Name, timeMs) ||
                      havePrevious && timeline.HasActiveEventAt(key.Name, previousMs) ||
                      havePrevious && timeline.HasEventStartBetween(key.Name, previousMs, timeMs)
                    : timeline.HasActiveProxyEventAt(key.Name, timeMs, key.Proxy) ||
                      havePrevious &&
                      timeline.HasActiveProxyEventAt(key.Name, previousMs, key.Proxy) ||
                      havePrevious &&
                      timeline.HasProxyEventStartBetween(key.Name, previousMs, timeMs, key.Proxy);
                if (!writing) continue;

                double live = key.Proxy == GlobalProxy
                    ? timeline.ValueAt(key.Name, timeMs, double.NaN)
                    : timeline.ProxyValueAt(key.Name, timeMs, double.NaN, key.Proxy);
                if (double.IsFinite(live)) values[key] = live;
            }
        }

        /// <summary>
        /// Drops every stored value. Used on chart load, restart and after <c>jumpto_beat</c> so a
        /// value written before the jump cannot leak into the rest of the chart. This is the one
        /// deliberate deviation from the original, which keeps the stale variable.
        /// </summary>
        public void Clear() => values.Clear();
    }

    /// <summary>
    /// Read helper for stateless gimmick samplers that may or may not be handed a store. Keeps
    /// the migration of the sampling call sites mechanical:
    /// <c>timeline.ValueAt(name, t, fallback)</c> becomes
    /// <c>ModRead.At(store, timeline, name, t, fallback)</c>, and a null store behaves exactly
    /// like the original call.
    /// </summary>
    public static class ModRead
    {
        public static double At(ModValueStore store, VsmTimeline timeline, string name,
            double timeMs, double fallback)
        {
            if (store != null && store.TryRead(name, out double stored)) return stored;
            return timeline != null ? timeline.ValueAt(name, timeMs, fallback) : fallback;
        }

        public static double AtProxy(ModValueStore store, VsmTimeline timeline, string name,
            double timeMs, double fallback, int proxy)
        {
            if (store != null && store.TryRead(name, out double stored, proxy)) return stored;
            return timeline != null
                ? timeline.ProxyValueAt(name, timeMs, fallback, proxy)
                : fallback;
        }
    }
}
