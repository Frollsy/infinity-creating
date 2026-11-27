using UnityEngine;

namespace InfinityCreating.App
{
    /// <summary>
    /// Maps the key codes custom mpf scripts pass to <c>input_keyboard_check_key</c> onto Unity
    /// keys.
    ///
    /// <para>The reference mod runs inside GameMaker, so charts pass GameMaker codes:
    /// <c>vk_shift</c> 16, <c>vk_space</c> 32, the arrow keys 37..40, <c>vk_</c> virtual codes for
    /// F-keys and the numpad, and plain <c>ord("M")</c> = 77 for letters. Unity's
    /// <see cref="KeyCode"/> uses a completely different set (A = 97, LeftShift = 304,
    /// UpArrow = 273), so passing the number straight through finds nothing for every key except
    /// Space — which is exactly why Shift+letter combinations did nothing.</para>
    ///
    /// <para>Modifier and duplicate keys resolve to two candidates; a caller treats the pair as
    /// "either one down". Unknown codes fall back to the raw value when it names a real
    /// <see cref="KeyCode"/>, so a chart written against Unity codes keeps working.</para>
    /// </summary>
    public static class CmpfKeyMap
    {
        public static bool TryMap(int code, out KeyCode primary, out KeyCode secondary)
        {
            secondary = KeyCode.None;
            switch (code)
            {
                // Modifiers and the virtual keys that are not shared with ASCII.
                case 8: primary = KeyCode.Backspace; return true;
                case 9: primary = KeyCode.Tab; return true;
                case 13: primary = KeyCode.Return; secondary = KeyCode.KeypadEnter; return true;
                case 16: primary = KeyCode.LeftShift; secondary = KeyCode.RightShift; return true;
                case 17: primary = KeyCode.LeftControl; secondary = KeyCode.RightControl; return true;
                case 18: primary = KeyCode.LeftAlt; secondary = KeyCode.RightAlt; return true;
                case 19: primary = KeyCode.Pause; return true;
                case 20: primary = KeyCode.CapsLock; return true;
                case 27: primary = KeyCode.Escape; return true;
                case 32: primary = KeyCode.Space; return true;
                case 33: primary = KeyCode.PageUp; return true;
                case 34: primary = KeyCode.PageDown; return true;
                case 35: primary = KeyCode.End; return true;
                case 36: primary = KeyCode.Home; return true;
                case 37: primary = KeyCode.LeftArrow; return true;
                case 38: primary = KeyCode.UpArrow; return true;
                case 39: primary = KeyCode.RightArrow; return true;
                case 40: primary = KeyCode.DownArrow; return true;
                case 45: primary = KeyCode.Insert; return true;
                case 46: primary = KeyCode.Delete; return true;
                // Numpad virtual keys.
                case 106: primary = KeyCode.KeypadMultiply; return true;
                case 107: primary = KeyCode.KeypadPlus; return true;
                case 109: primary = KeyCode.KeypadMinus; return true;
                case 110: primary = KeyCode.KeypadPeriod; return true;
                case 111: primary = KeyCode.KeypadDivide; return true;
                // OEM keys as GameMaker reports them on Windows.
                case 186: primary = KeyCode.Semicolon; return true;
                case 187: primary = KeyCode.Equals; return true;
                case 188: primary = KeyCode.Comma; return true;
                case 189: primary = KeyCode.Minus; return true;
                case 190: primary = KeyCode.Period; return true;
                case 191: primary = KeyCode.Slash; return true;
                case 192: primary = KeyCode.BackQuote; return true;
                case 219: primary = KeyCode.LeftBracket; return true;
                case 220: primary = KeyCode.Backslash; return true;
                case 221: primary = KeyCode.RightBracket; return true;
                case 222: primary = KeyCode.Quote; return true;
            }

            // ord("0")..ord("9") and ord("A")..ord("Z"). Lowercase is not mapped: GameMaker
            // charts use the uppercase ord value, and 97..105 would collide with the numpad
            // virtual keys below.
            if (code >= 48 && code <= 57)
            {
                primary = (KeyCode)((int)KeyCode.Alpha0 + (code - 48));
                return true;
            }
            if (code >= 65 && code <= 90)
            {
                primary = (KeyCode)((int)KeyCode.A + (code - 65));
                return true;
            }
            // GameMaker numpad0..9.
            if (code >= 96 && code <= 105)
            {
                primary = (KeyCode)((int)KeyCode.Keypad0 + (code - 96));
                return true;
            }
            // vk_f1..vk_f12.
            if (code >= 112 && code <= 123)
            {
                primary = (KeyCode)((int)KeyCode.F1 + (code - 112));
                return true;
            }

            // A chart that already speaks Unity codes.
            if (code > 0 && System.Enum.IsDefined(typeof(KeyCode), code))
            {
                primary = (KeyCode)code;
                return true;
            }

            primary = KeyCode.None;
            return false;
        }

        /// <summary>True when either mapped key matches <paramref name="state"/>.</summary>
        public static bool IsDown(int code, int state)
        {
            if (!TryMap(code, out KeyCode primary, out KeyCode secondary)) return false;
            if (Query(primary, state)) return true;
            return secondary != KeyCode.None && Query(secondary, state);
        }

        /// <summary>state: 0 just went down, 1 just went up, 2 currently held.</summary>
        static bool Query(KeyCode key, int state)
        {
            switch (state)
            {
                case 0: return Input.GetKeyDown(key);
                case 1: return Input.GetKeyUp(key);
                default: return Input.GetKey(key);
            }
        }
    }
}
