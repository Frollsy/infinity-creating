using System;
using System.Collections.Generic;

namespace InfinityCreating
{
    /// <summary>
    /// Group-scoped gmk tracks use a "...groupN" suffix, e.g. <c>xoffsetgroup3</c>. Group ids are
    /// 1..99 and are declared by <c>timinggroup(id=N)</c>; a name without a valid suffix is global
    /// and applies to every timinggroup.
    /// </summary>
    public static class GroupModSuffix
    {
        public const string Token = "group";
        public const int MinId = 1;
        public const int MaxId = 99;

        static readonly HashSet<string> SupportedBases =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "xoffset", "yoffset", "xoffsetb", "yoffsetb", "noterot",
                "notealp", "scrollspeed", "velocity", "fieldrot",
            };

        // Longest prefixes first: "xoffsetindb" must win over "xoffsetind".
        static readonly string[] LaneBaseOrder =
        {
            "xoffsetindb", "yoffsetindb", "xoffsetind", "yoffsetind",
            "notealpind", "scrollind",
        };

        /// <summary>
        /// Splits lane families such as <c>xoffsetind3</c> into family + lane 0..7. Slots 0..6 are
        /// the playfield lanes, 7 is the wide-bumper channel.
        /// </summary>
        public static bool TrySplitLaneBase(string baseName, out string family, out int lane)
        {
            family = null;
            lane = 0;
            if (string.IsNullOrEmpty(baseName)) return false;
            for (int i = 0; i < LaneBaseOrder.Length; i++)
            {
                string prefix = LaneBaseOrder[i];
                if (!baseName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string rest = baseName.Substring(prefix.Length);
                if (rest.Length != 1 || rest[0] < '0' || rest[0] > '9') continue;
                family = prefix;
                lane = rest[0] - '0';
                return true;
            }
            return false;
        }

        /// <summary>Splits <c>base + "group" + id</c>; false for global names or malformed suffixes.</summary>
        public static bool TrySplit(string name, out string baseName, out int groupId)
        {
            baseName = name;
            groupId = 0;
            if (string.IsNullOrEmpty(name)) return false;

            int at = name.LastIndexOf(Token, StringComparison.OrdinalIgnoreCase);
            if (at <= 0) return false;
            int digitsAt = at + Token.Length;
            int digitCount = name.Length - digitsAt;
            if (digitCount <= 0 || digitCount > 2) return false;

            int value = 0;
            for (int i = digitsAt; i < name.Length; i++)
            {
                char c = name[i];
                if (c < '0' || c > '9') return false;
                value = value * 10 + (c - '0');
            }
            if (value < MinId || value > MaxId) return false;

            baseName = name.Substring(0, at);
            groupId = value;
            return true;
        }

        /// <summary>True for the mod families that accept a group suffix today.</summary>
        public static bool IsSupportedBase(string baseName)
            => !string.IsNullOrEmpty(baseName)
                && (SupportedBases.Contains(baseName)
                    || TrySplitLaneBase(baseName, out _, out _));

        /// <summary>Suffix used when building track names, e.g. "group3".</summary>
        public static string Suffix(int groupId)
            => Token + groupId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
