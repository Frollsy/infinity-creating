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
    }

    public enum PauseAction
    {
        None,
        Resume,
        Restart,
        Exit,
    }

    /// <summary>Pause overlay with exactly the three actions exposed by the main flow.</summary>
    public sealed class PauseView
    {
        readonly ModernUi ui = new ModernUi();
        int focus;

        public PauseAction Draw(in PauseState s)
        {
            ui.Begin();
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            var panel = ui.At(620, 180, 680, 690);
            ui.PanelRect(panel, new Color(0.055f, 0.07f, 0.095f, 0.98f), ModernUi.Line);
            GUI.color = ModernUi.Cyan;
            GUI.DrawTexture(ui.At(620, 180, 7, 690), Texture2D.whiteTexture);
            GUI.color = Color.white;

            ui.Label("暂停", ui.At(680, 238, 520, 74), 44f, ModernUi.Text, true);
            ui.Label(s.Title ?? string.Empty, ui.At(682, 326, 560, 38), 21f, ModernUi.TextDim);
            ui.Label(s.Difficulty ?? string.Empty, ui.At(682, 374, 220, 30), 16f, ModernUi.Cyan);
            string time = TimeSpan.FromMilliseconds(Math.Max(0, s.NowMs)).ToString(@"m\:ss\.f")
                          + " / " + TimeSpan.FromMilliseconds(Math.Max(0, s.DurationMs)).ToString(@"m\:ss");
            ui.Label(time, ui.At(960, 370, 280, 34), 16f, ModernUi.TextDim,
                false, TextAnchor.MiddleRight);

            Event ev = Event.current;
            if (ev.type == EventType.KeyDown)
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
                    return (PauseAction)(focus + 1);
                }
            }

            string[] labels = { "继续", "重来", "退出到选曲" };
            for (int i = 0; i < labels.Length; i++)
            {
                var rect = ui.At(700, 444 + i * 102, 520, 74);
                if (rect.Contains(ev.mousePosition)) focus = i;
                if (ui.Button(rect, labels[i], focus == i, i == 0, true, 23f))
                {
                    ev.Use();
                    return (PauseAction)(i + 1);
                }
            }

            ui.Divider(680, 784, 560);
            if (!string.IsNullOrEmpty(s.Error))
            {
                GUI.color = new Color(0.26f, 0.06f, 0.09f, 0.94f);
                GUI.DrawTexture(ui.At(680, 736, 560, 48), Texture2D.whiteTexture);
                GUI.color = Color.white;
                ui.Label(s.Error, ui.At(700, 744, 520, 32), 14f, ModernUi.Danger,
                    false, TextAnchor.UpperLeft, true);
            }
            ui.Label("Space / Esc 继续   R 重来   Q 退出",
                ui.At(680, 806, 560, 30), 15f, ModernUi.TextDim, false, TextAnchor.MiddleCenter);
            return PauseAction.None;
        }
    }
}
