using System;
using System.Collections.Generic;

namespace InfinityCreating.App
{
    /// <summary>
    /// Pure-data key names for the four note lanes. Unity's KeyCode conversion stays in the view
    /// layer so AppSettings remains independent from UnityEngine.
    /// </summary>
    public static class LaneKeyBindings
    {
        public static readonly string[] Defaults = { "D", "F", "J", "K" };
        public static readonly string[] LaneNames = { "左一", "左二", "右一", "右二" };

        static readonly HashSet<string> Reserved = new HashSet<string>(
            new[]
            {
                "Space", "Escape", "Backspace", "Delete",
            }, StringComparer.OrdinalIgnoreCase);

        public static string[] CreateDefaults()
        {
            return (string[])Defaults.Clone();
        }

        public static string LaneKey(string[] keys, int lane)
        {
            if (keys == null || lane < 0 || lane >= Defaults.Length)
                return Defaults[Math.Clamp(lane, 0, Defaults.Length - 1)];
            string key = keys[lane];
            return string.IsNullOrWhiteSpace(key) ? Defaults[lane] : key;
        }

        public static bool IsReserved(string key)
        {
            return !string.IsNullOrWhiteSpace(key) && Reserved.Contains(key.Trim());
        }

        /// <summary>
        /// Assigns a key and swaps with the lane that already owns it. This is the same operation
        /// exposed by the settings UI, kept pure so duplicate handling is testable.
        /// </summary>
        public static bool AssignWithSwap(string[] keys, int lane, string key)
        {
            if (keys == null || lane < 0 || lane >= Defaults.Length || string.IsNullOrWhiteSpace(key))
                return false;
            string next = key.Trim();
            if (IsReserved(next)) return false;
            for (int i = 0; i < keys.Length; i++)
            {
                if (string.Equals(keys[i], next, StringComparison.OrdinalIgnoreCase))
                {
                    if (i == lane) return false;
                    string previous = keys[lane];
                    keys[lane] = next;
                    keys[i] = previous;
                    Normalize(keys);
                    return true;
                }
            }
            keys[lane] = next;
            return true;
        }

        public static void Normalize(string[] keys)
        {
            if (keys == null) return;
            int count = Math.Min(keys.Length, Defaults.Length);
            for (int i = 0; i < count; i++)
            {
                string key = string.IsNullOrWhiteSpace(keys[i]) ? Defaults[i] : keys[i].Trim();
                if (IsReserved(key))
                    key = Defaults[i];
                bool duplicate = false;
                for (int j = 0; j < i; j++)
                    duplicate |= string.Equals(keys[j], key, StringComparison.OrdinalIgnoreCase);
                if (duplicate)
                    key = Defaults[i];
                keys[i] = key;
            }

            // A malformed save can make two default fallbacks collide. Resolve those deterministically.
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (!string.Equals(keys[i], keys[j], StringComparison.OrdinalIgnoreCase)) continue;
                    for (int d = 0; d < Defaults.Length; d++)
                    {
                        bool used = false;
                        for (int k = 0; k < count; k++)
                            used |= k != i && string.Equals(keys[k], Defaults[d], StringComparison.OrdinalIgnoreCase);
                        if (used) continue;
                        keys[i] = Defaults[d];
                        break;
                    }
                }
            }
        }
    }
}
