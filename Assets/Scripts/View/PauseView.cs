using System;
using UnityEngine;

namespace InfinityCreating.View
{
    public struct PauseState
    {
        public double NowMs;
        public double DurationMs;
        public string Title;
        public string Difficulty;
        public string Error;
        public bool EditorTest;
    }

    public enum PauseAction
    {
        None,
        Resume,
        Restart,
        Exit,
    }

    /// <summary>
    /// Pause overlay with exactly the three actions exposed by the main flow. It uses the same
    /// <see cref="MenuAtmosphere"/> glass buttons and panel language as the main menu and settings
    /// screen, and animates in and out instead of snapping.
    ///
    /// <para>The original's <c>o_2024pause</c> opens its bar with
    /// <c>TweenFire(..., EaseOutExpo, 0, 0.25, "barWidth", ...)</c> and its menu with a second
    /// EaseOutExpo tween delayed 0.2s; closing runs the same pair backwards in 0.25s. This port
    /// keeps the shape of that motion (fast start, long settle) but slides and fades the existing
    /// panel instead of scaling two sprites it does not have.</para>
    /// </summary>
    public sealed class PauseView
    {
        /// <summary>Background dim behind the panel.</summary>
        public const float DimAlpha = 0.72f;
        /// <summary>Slide-in duration; matches the original's 0.25s opening tweens.</summary>
        public const double OpenSeconds = 0.22;
        /// <summary>The dim reaches full in this much of the opening.</summary>
        public const double DimSeconds = 0.15;
        /// <summary>Closing runs faster than opening so resuming feels instant.</summary>
        public const double CloseSeconds = 0.16;
        /// <summary>How far the panel travels while animating, in 1920x1080 design units.</summary>
        public const float SlideDistance = 18f;

        readonly ModernUi ui = new ModernUi();
        int focus;
        PauseAction pending = PauseAction.None;
        double openedAt = -1.0;
        double closingAt = -1.0;

        /// <summary>Restarts the opening animation; Game calls this when the pause menu opens.</summary>
        public void Reset()
        {
            pending = PauseAction.None;
            openedAt = -1.0;
            closingAt = -1.0;
            focus = 0;
        }

        /// <summary>True while the closing animation runs; hotkeys must not cut it short.</summary>
        public bool IsClosing => pending != PauseAction.None;

        public static float OpenProgress(double ageSeconds)
        {
            double t = Math.Min(1.0, Math.Max(0.0, ageSeconds / OpenSeconds));
            return (float)(1.0 - (1.0 - t) * (1.0 - t) * (1.0 - t));
        }

        public static float DimProgress(double ageSeconds)
            => (float)Math.Min(1.0, Math.Max(0.0, ageSeconds / DimSeconds));

        public static float CloseProgress(double ageSeconds)
        {
            double t = Math.Min(1.0, Math.Max(0.0, ageSeconds / CloseSeconds));
            return (float)(1.0 - (1.0 - t) * (1.0 - t) * (1.0 - t));
        }

        /// <summary>Offset in design units: the panel starts this far from its resting place.</summary>
        public static float SlideOffset(float progress)
            => (1f - Mathf.Clamp01(progress)) * SlideDistance;

        public PauseAction Draw(in PauseState s, MenuAtmosphere atmosphere)
        {
            double now = Time.unscaledTime;
            if (openedAt < 0.0) openedAt = now;

            bool closing = pending != PauseAction.None;
            if (closing)
            {
                if (closingAt < 0.0) closingAt = now;
                if (now - closingAt >= CloseSeconds)
                {
                    PauseAction done = pending;
                    Reset();
                    return done;
                }
            }

            float open = OpenProgress(now - openedAt);
            float dim = closing ? DimAlpha * (1f - CloseProgress(now - closingAt))
                                : DimAlpha * DimProgress(now - openedAt);
            float dy = closing ? SlideOffset(1f - CloseProgress(now - closingAt)) : SlideOffset(open);

            ui.Begin(atmosphere);
            GUI.color = new Color(0f, 0f, 0f, dim);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Everything below moves as one block so the slide reads as a single panel.
            Rect P(float x, float y, float width, float height) => ui.At(x, y + dy, width, height);

            var panel = P(620, 180, 680, 690);
            ui.PanelRect(panel, ModernUi.MenuPanel, ModernUi.Line);
            GUI.color = ModernUi.Cyan;
            GUI.DrawTexture(P(620, 180, 7, 690), Texture2D.whiteTexture);
            GUI.color = Color.white;

            ui.Label("暂停", P(680, 238, 520, 74), 44f, ModernUi.Text, true);
            ui.Label(s.Title ?? string.Empty, P(682, 326, 560, 38), 21f, ModernUi.TextDim);
            ui.Label(s.Difficulty ?? string.Empty, P(682, 374, 220, 30), 16f, ModernUi.Cyan);
            string time = TimeSpan.FromMilliseconds(Math.Max(0, s.NowMs)).ToString(@"m\:ss\.f")
                          + " / " + TimeSpan.FromMilliseconds(Math.Max(0, s.DurationMs)).ToString(@"m\:ss");
            ui.Label(time, P(960, 370, 280, 34), 16f, ModernUi.TextDim,
                false, TextAnchor.MiddleRight);

            Event ev = Event.current;
            if (!closing && ev.type == EventType.KeyDown)
            {
                if (ev.keyCode == KeyCode.UpArrow || ev.keyCode == KeyCode.DownArrow)
                {
                    int dir = ev.keyCode == KeyCode.DownArrow ? 1 : -1;
                    focus = (focus + dir + 3) % 3;
                    ev.Use();
                }
                else if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
                {
                    ev.Use();
                    pending = (PauseAction)(focus + 1);
                }
            }

            string[] labels = { "继续", "重来", s.EditorTest ? "返回编辑器" : "退出到选曲" };
            for (int i = 0; i < labels.Length; i++)
            {
                var rect = P(700, 444 + i * 102, 520, 74);
                if (rect.Contains(ev.mousePosition)) focus = i;
                if (!closing && ui.Button(rect, labels[i], focus == i, i == 0, true, 23f))
                {
                    ev.Use();
                    pending = (PauseAction)(i + 1);
                }
            }

            ui.Divider(680, 784 + dy, 560);
            if (!string.IsNullOrEmpty(s.Error))
            {
                GUI.color = new Color(0.26f, 0.06f, 0.09f, 0.94f);
                GUI.DrawTexture(P(680, 736, 560, 48), Texture2D.whiteTexture);
                GUI.color = Color.white;
                ui.Label(s.Error, P(700, 744, 520, 32), 14f, ModernUi.Danger,
                    false, TextAnchor.UpperLeft, true);
            }
            ui.Label(s.EditorTest ? "Space 继续   R 重来   Esc 返回编辑器" : "Space / Esc 继续   R 重来   Q 退出",
                P(680, 806, 560, 30), 15f, ModernUi.TextDim, false, TextAnchor.MiddleCenter);
            return PauseAction.None;
        }
    }
}
