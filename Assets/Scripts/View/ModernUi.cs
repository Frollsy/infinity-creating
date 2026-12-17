using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Shared drawing primitives for the three non-gameplay screens. Layout is authored on a
    /// 1920x1080 canvas and scaled with letterboxing so mouse hit tests and keyboard focus agree.
    /// </summary>
    public sealed class ModernUi
    {
        public const float DesignWidth = 1920f;
        public const float DesignHeight = 1080f;

        // Scoped by Game.OnGUI so animation and hit rectangles use the same coordinates.
        internal static float PageOffsetX;

        public static readonly Color Background = new Color32(0x0B, 0x0E, 0x14, 0xFF);
        public static readonly Color Panel = new Color32(0x13, 0x18, 0x22, 0xFF);
        public static readonly Color PanelRaised = new Color32(0x19, 0x20, 0x2C, 0xFF);
        public static readonly Color MenuPanel = new Color(0.035f, 0.04f, 0.05f, 0.84f);
        public static readonly Color Line = new Color32(0x2B, 0x35, 0x45, 0xFF);
        public static readonly Color Cyan = new Color32(0x78, 0xD7, 0xFF, 0xFF);
        public static readonly Color Magenta = new Color32(0xFF, 0x58, 0xA8, 0xFF);
        public static readonly Color Text = new Color32(0xED, 0xF3, 0xFA, 0xFF);
        public static readonly Color TextDim = new Color32(0x8C, 0x99, 0xAB, 0xFF);
        public static readonly Color Danger = new Color32(0xFF, 0x69, 0x73, 0xFF);

        readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
        Font regularFont;
        Font boldFont;
        MenuAtmosphere atmosphere;

        public float Scale { get; private set; } = 1f;
        public float OriginX { get; private set; }
        public float OriginY { get; private set; }

        public void Begin(MenuAtmosphere menuAtmosphere = null)
        {
            atmosphere = menuAtmosphere;
            Scale = Mathf.Max(0.01f, Mathf.Min(Screen.width / DesignWidth, Screen.height / DesignHeight));
            OriginX = (Screen.width - DesignWidth * Scale) * 0.5f;
            OriginY = (Screen.height - DesignHeight * Scale) * 0.5f;
            EnsureFonts();
        }

        public void BeginWorkspace(float scale)
        {
            atmosphere = null;
            Scale = scale;
            OriginX = OriginY = 0;
            EnsureFonts();
        }

        public Rect At(float x, float y, float width, float height)
        {
            return new Rect(OriginX + x * Scale + PageOffsetX, OriginY + y * Scale,
                width * Scale, height * Scale);
        }

        public int Px(float value) => Mathf.RoundToInt(value * Scale);

        public void Backdrop()
        {
            GUI.color = Background;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);

            Color top = new Color32(0x10, 0x16, 0x21, 0xFF);
            for (int i = 0; i < 18; i++)
            {
                float t = i / 17f;
                GUI.color = Color.Lerp(top, Background, t);
                GUI.DrawTexture(At(0, i * 60f, DesignWidth, 61f), Texture2D.whiteTexture);
            }

            GUI.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.08f);
            GUI.DrawTexture(At(1180, -100, 600, 330), Texture2D.whiteTexture);
            GUI.color = new Color(Magenta.r, Magenta.g, Magenta.b, 0.055f);
            GUI.DrawTexture(At(-180, 760, 520, 360), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        public void PanelRect(Rect rect, Color fill, Color? border = null, float borderWidth = 1f)
        {
            GUI.color = fill;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            if (border.HasValue)
            {
                DrawBorder(rect, border.Value, borderWidth);
            }
            GUI.color = Color.white;
        }

        public void DrawBorder(Rect rect, Color color, float width = 1f)
        {
            float w = Mathf.Max(1f, width * Scale);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - w, rect.width, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.x, rect.y, w, rect.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(rect.xMax - w, rect.y, w, rect.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        public void Divider(float x, float y, float width, Color? color = null)
        {
            GUI.color = color ?? Line;
            GUI.DrawTexture(At(x, y, width, 1), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        public void Label(string text, Rect rect, float size, Color color, bool bold = false,
            TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
        {
            var style = Style(size, bold, align, wrap);
            style.normal.textColor = color;
            GUI.Label(rect, text ?? string.Empty, style);
        }

        public bool Button(Rect rect, string text, bool focused, bool primary = false, bool enabled = true,
            float size = 25f)
        {
            Event ev = Event.current;
            bool hover = enabled && rect.Contains(ev.mousePosition);
            if (atmosphere != null)
            {
                var visual = rect;
                if (hover) visual = new Rect(rect.x - rect.width * 0.0125f, rect.y - rect.height * 0.0125f,
                    rect.width * 1.025f, rect.height * 1.025f);
                atmosphere.DrawGlass(visual, focused || hover, enabled, primary);
                Label(text, visual, size, enabled ? (hover ? Cyan : Text) : TextDim,
                    primary, TextAnchor.MiddleCenter);
                return GUI.Button(rect, GUIContent.none, GUIStyle.none) && enabled;
            }

            Color fill = primary ? new Color(Cyan.r * 0.20f, Cyan.g * 0.25f, Cyan.b * 0.31f, 0.95f)
                                 : (hover ? PanelRaised : Panel);
            if (!enabled) fill = new Color(0.07f, 0.08f, 0.11f, 0.8f);
            PanelRect(rect, fill, focused ? Cyan : Line, focused ? 2f : 1f);

            if (primary && enabled)
            {
                GUI.color = Cyan;
                GUI.DrawTexture(new Rect(rect.x, rect.y, Px(4), rect.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            Label(text, rect, size, enabled ? (primary ? Text : (hover ? Cyan : Text)) : TextDim,
                primary, TextAnchor.MiddleCenter);

            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            return enabled && clicked;
        }

        public void DrawJacket(Rect rect, SongEntry song, SkinProvider skin)
        {
            DrawJacket(rect, song, skin, false);
        }

        public void DrawJacketThumbnail(Rect rect, SongEntry song, SkinProvider skin)
        {
            DrawJacket(rect, song, skin, true);
        }

        void DrawJacket(Rect rect, SongEntry song, SkinProvider skin, bool thumbnail)
        {
            if (Event.current.type != EventType.Repaint) return;
            PanelRect(rect, new Color32(0x0A, 0x0D, 0x13, 0xFF), Line);
            var texture = skin?.MenuJacket(song, thumbnail);
            if (texture != null)
            {
                GUI.DrawTexture(rect, texture, ScaleMode.ScaleAndCrop, true);
            }
            else
            {
                string seed = song != null ? (song.Title ?? song.FolderRel) : string.Empty;
                int hash = 17;
                unchecked
                {
                    for (int i = 0; i < seed.Length; i++) hash = hash * 31 + seed[i];
                }
                float hue = ((hash & 0x7FFFFFFF) % 360) / 360f;
                Color a = Color.HSVToRGB(hue, 0.62f, 0.42f);
                Color b = Color.HSVToRGB((hue + 0.10f) % 1f, 0.78f, 0.18f);
                GUI.color = a;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = b;
                GUI.DrawTexture(new Rect(rect.x, rect.y + rect.height * 0.55f, rect.width, rect.height * 0.45f),
                    Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, 0.09f);
                for (int i = -2; i < 6; i++)
                    GUI.DrawTexture(new Rect(rect.x + i * rect.width * 0.22f, rect.y,
                        rect.width * 0.08f, rect.height), Texture2D.whiteTexture);
                GUI.color = Color.white;

                string initial = FirstTextElement(seed);
                Label(initial, rect, Mathf.Min(rect.height * 0.42f, 150f), new Color(1f, 1f, 1f, 0.82f),
                    true, TextAnchor.MiddleCenter);
                if (song != null && !string.IsNullOrWhiteSpace(song.BpmDisplay))
                    Label("BPM " + song.BpmDisplay, new Rect(rect.x + Px(18), rect.yMax - Px(48),
                        rect.width - Px(36), Px(30)), 17f, new Color(1f, 1f, 1f, 0.72f));
            }

            DrawBorder(rect, new Color(1f, 1f, 1f, 0.16f), 1f);
            GUI.color = Color.white;
        }

        public GUIStyle TextFieldStyle(float size)
        {
            var style = new GUIStyle(Style(size, false, TextAnchor.MiddleLeft, false));
            style.padding = new RectOffset(Px(18), Px(18), Px(4), Px(4));
            style.normal.background = null;
            style.focused.background = null;
            style.normal.textColor = Text;
            style.focused.textColor = Text;
            style.hover.background = null;
            return style;
        }

        GUIStyle Style(float size, bool bold, TextAnchor align, bool wrap)
        {
            string key = Mathf.RoundToInt(size * 10f) + "|" + bold + "|" + (int)align + "|" + wrap;
            if (!styles.TryGetValue(key, out var style))
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    font = bold ? boldFont : regularFont,
                    fontSize = Mathf.Max(1, Px(size)),
                    fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    alignment = align,
                    wordWrap = wrap,
                    clipping = TextClipping.Clip,
                    richText = false,
                };
                styles[key] = style;
            }
            style.font = bold ? boldFont : regularFont;
            style.fontSize = Mathf.Max(1, Px(size));
            style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            return style;
        }

        void EnsureFonts()
        {
            if (regularFont == null)
            {
                try
                {
                    regularFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial" }, 32);
                }
                catch
                {
                    regularFont = null;
                }
            }
            if (regularFont == null) regularFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            boldFont = regularFont;
        }

        static string FirstTextElement(string text)
        {
            if (string.IsNullOrEmpty(text)) return "?";
            try
            {
                return StringInfo.GetNextTextElement(text);
            }
            catch
            {
                return text.Substring(0, 1);
            }
        }
    }
}
