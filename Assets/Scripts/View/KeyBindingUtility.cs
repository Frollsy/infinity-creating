using System;
using UnityEngine;
using InfinityCreating.App;

namespace InfinityCreating.View
{
    /// <summary>Unity KeyCode conversion and capture policy for the four play lanes.</summary>
    public static class KeyBindingUtility
    {
        public static KeyCode ToKeyCode(string name, int lane)
        {
            if (Enum.TryParse(name, true, out KeyCode key) && IsSupported(key))
                return key;
            return Enum.TryParse(LaneKeyBindings.Defaults[lane], true, out KeyCode fallback)
                ? fallback
                : KeyCode.None;
        }

        public static bool TryGetCapturedKey(KeyCode key, out string name)
        {
            name = null;
            if (!IsSupported(key)) return false;
            name = key.ToString();
            return !LaneKeyBindings.IsReserved(name);
        }

        public static string Label(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "—";
            switch (name)
            {
                case "Comma": return ",";
                case "Period": return ".";
                case "Slash": return "/";
                case "Semicolon": return ";";
                case "Quote": return "'";
                case "LeftBracket": return "[";
                case "RightBracket": return "]";
                case "Backslash": return "\\";
                case "Minus": return "-";
                case "Equals": return "=";
                case "BackQuote": return "`";
                case "KeypadDivide": return "小键盘 /";
                case "KeypadMultiply": return "小键盘 *";
                case "KeypadSubtract": return "小键盘 -";
                case "KeypadAdd": return "小键盘 +";
                case "KeypadPeriod": return "小键盘 .";
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
                case "LeftShift": return "左 Shift";
                case "RightShift": return "右 Shift";
                case "LeftControl": return "左 Ctrl";
                case "RightControl": return "右 Ctrl";
                case "LeftAlt": return "左 Alt";
                case "RightAlt": return "右 Alt";
            }
            if (name.StartsWith("Alpha", StringComparison.Ordinal))
                return name.Substring(5);
            if (name.StartsWith("Keypad", StringComparison.Ordinal))
                return "小键盘 " + name.Substring(6);
            return name;
        }

        static bool IsSupported(KeyCode key)
        {
            if (key == KeyCode.None) return false;
            string name = key.ToString();
            if (name.StartsWith("Mouse", StringComparison.Ordinal) ||
                name.StartsWith("Joystick", StringComparison.Ordinal))
                return false;
            return true;
        }
    }
}
