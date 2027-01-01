using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed class NoteSkinView
    {
        /// <summary>Values written outside the .vsm timeline (custom mpf scripts).</summary>
        public Play.ModValueStore Mods { get; set; }
        public enum Part { Chip, Head, Body, Tail, Mine, Bumper, Timing, BumperMine }

        static readonly string[][] Names =
        {
            new[] { "chip_stopmotion", "hold_start_stopmotion", "hold_stopmotion", "hold_end_stopmotion",
                "", "bumper_stopmotion", "", "" },
            new[] { "chip_extendnova", "chip_extendnova", "hold_extendnova", "chip_extendnova",
                null, "bumper_extendnova", null, null },
            new[] { "chip_stargazers", "hold_start_stargazers", "hold_stargazers", "hold_end_stargazers",
                "", "bumper_stargazers", "bumper_timing_stargazers", "" },
            new[] { "chip", "chip", "holdbody", "chip", "chip_mine", "bumper", "bumper_timing", "bumper_mine" },
            new[] { "chip_allison", "chip_allison", "hold_allison", "chip_allison",
                "", "bumper_allison", "bumper_timing_allison", "" },
        };

        readonly List<VsmEvent> skinEvents = new List<VsmEvent>();
        public bool LegacyUi { get; private set; }
        public const int Allison = 5;
        static double Destination(VsmEvent e) => e.To == VsmTimeline.OriginalFrom ? e.From : e.To;
        static int Latest(List<VsmEvent> events, double ms)
        {
            int low = 0, high = events.Count;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (events[mid].StartMs <= ms) low = mid + 1;
                else high = mid;
            }
            return low - 1;
        }
        VsmTimeline timeline;
        bool custom;
        public int Skin { get; private set; }
        /// <summary>Raw overlay alpha for the lane art.</summary>
        public float Green { get; private set; }
        /// <summary>Note mix held until the original 8-bit bake mark changes.</summary>
        public float AllisonMix { get; private set; }
        int allisonMark;

        int scriptSkin = -1;
        double scriptSkinMs = double.NegativeInfinity;

        /// <summary>
        /// call_callback_mod("changeskin"). A later chart event still wins, so the override is
        /// timestamped instead of latching forever. Ignored while ENABLE_SKIN_CHANGE is off.
        /// </summary>
        public bool TriggerSkinChange(double skinId, double timeMs, bool enabled)
        {
            if (!enabled || !double.IsFinite(timeMs)) return false;
            double rounded = Math.Round(skinId, MidpointRounding.AwayFromZero);
            if (rounded < 0 || rounded > 4) return false;
            scriptSkin = (int)rounded;
            scriptSkinMs = timeMs;
            return true;
        }

        /// <summary>Drops script state; call when a chart starts or restarts.</summary>
        public void ResetScriptTriggers()
        {
            scriptSkin = -1;
            scriptSkinMs = double.NegativeInfinity;
        }
        public void Sample(VsmTimeline next, double timeMs, bool enabled)
        {
            if (next != timeline)
            {
                timeline = next;
                custom = string.Equals(timeline?.ObjectName, "obj_custom_gimmick",
                    StringComparison.OrdinalIgnoreCase);
                skinEvents.Clear();
                allisonMark = 0;
                AllisonMix = 0f;
                if (custom)
                    foreach (var e in timeline.Events)
                    {
                        double value = Destination(e);
                        if (e.Proxy >= 0 || value == VsmTimeline.OriginalFrom) continue;
                        if (value >= 0 && value <= 4 && value == Math.Truncate(value)
                            && e.Name.Equals("changeskin", StringComparison.OrdinalIgnoreCase))
                            skinEvents.Add(e);
                    }
            }

            LegacyUi = false;
            Skin = 0;
            Green = 0f;
            if (!custom || !double.IsFinite(timeMs))
            {
                allisonMark = 0;
                AllisonMix = 0f;
                return;
            }
            LegacyUi = Play.ModRead.At(Mods, timeline, "uimode", timeMs, 0) >= .5;
            if (enabled)
            {
                int low = Latest(skinEvents, timeMs) + 1;
                // The newest write wins: a script trigger only applies until the chart sets the
                // skin again, which is how the original callback behaves.
                int chartSkin = low > 0 ? (int)Destination(skinEvents[low - 1]) : 0;
                double chartSkinMs = low > 0
                    ? skinEvents[low - 1].StartMs
                    : double.NegativeInfinity;
                Skin = scriptSkin >= 0 && scriptSkinMs >= chartSkinMs ? scriptSkin : chartSkin;
            }
            double green = Play.ModRead.At(Mods, timeline, "chorus_greenleft_overlay", timeMs, 0.0);
            if (double.IsFinite(green)) Green = Mathf.Clamp01((float)green);
            int mark = Mathf.RoundToInt(Green * 255f);
            if (mark != allisonMark)
            {
                allisonMark = mark;
                AllisonMix = mark == 0 ? 0f : mark == 255 ? 1f : Green;
            }
        }

        public Sprite Select(SkinProvider skin, int id, Part part, int frame, Sprite fallback)
        {
            if (id == 0) return fallback;
            string name = Names[id - 1][(int)part];
            if (name == null) return fallback;
            if (name.Length == 0) return skin.GimmickNoteSprite("sp_empty_0") ?? fallback;
            if (id == 4) return skin.GimmickNoteSprite("sp_lg_" + name + "_" + frame) ?? fallback;
            if (id == Allison) frame = 0;
            return skin.GimmickNoteSprite("sp_note_" + name + "_" + frame) ?? fallback;
        }
    }
}
