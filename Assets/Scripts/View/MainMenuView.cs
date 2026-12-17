using System;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed class MainMenuView
    {
        readonly ModernUi ui = new ModernUi();
        readonly float[] hoverScale = { 1f, 1f, 1f, 1f, 1f };
        int focus;

        public void Draw(MenuAtmosphere atmosphere, SongEntry lastPlayed, string difficulty, SkinProvider skin, bool hasLast,
            string error, Action continueAction, Action songSelectAction, Action settingsAction,
            Action editorAction, Action exitAction)
        {
            ui.Begin();

            ui.Label("INFINITY / CREATING", ui.At(118, 72, 1100, 82), 54f, ModernUi.Text, true);
            ui.Label("VIVID STASIS 自定义谱面播放器", ui.At(124, 156, 900, 40), 22f, ModernUi.TextDim);
            ui.Label(App.BuildInfo.DisplayVersion, ui.At(1510, 82, 280, 34), 17f, ModernUi.TextDim,
                false, TextAnchor.MiddleRight);

            ui.Label("上次游玩", ui.At(120, 246, 300, 34), 19f, ModernUi.Cyan, true);
            var card = ui.At(120, 294, 980, 470);
            ui.PanelRect(card, ModernUi.MenuPanel,
                new Color(1f, 1f, 1f, 0.15f));
            Color side = Color.white;
            GUI.color = side;
            GUI.DrawTexture(ui.At(120, 294, 5, 470), Texture2D.whiteTexture);
            GUI.color = Color.white;

            var jacket = ui.At(168, 342, 360, 360);
            ui.DrawJacket(jacket, lastPlayed, skin);
            if (lastPlayed != null)
            {
                ui.Label(lastPlayed.Title, ui.At(570, 344, 470, 100), 42f, ModernUi.Text, true,
                    TextAnchor.UpperLeft, true);
                ui.Label(lastPlayed.Artist, ui.At(572, 450, 470, 45), 23f, ModernUi.TextDim,
                    false, TextAnchor.UpperLeft);
                ui.Divider(572, 520, 430);
                ui.Label("难度", ui.At(572, 546, 90, 32), 17f, ModernUi.TextDim);
                string shown = lastPlayed.DifficultyDisplay.TryGetValue(difficulty ?? string.Empty, out var display)
                    ? display : difficulty;
                ui.Label(difficulty + "   " + shown, ui.At(572, 586, 430, 46), 27f, ModernUi.Cyan, true);
                ui.Label("BPM " + lastPlayed.BpmDisplay, ui.At(572, 648, 430, 38), 19f, ModernUi.TextDim);
            }
            else
            {
                ui.Label("还没有游玩记录", ui.At(570, 390, 470, 58), 34f, ModernUi.Text, true);
                ui.Label("从曲库中选择第一张谱面。", ui.At(572, 462, 460, 60), 21f, ModernUi.TextDim,
                    false, TextAnchor.UpperLeft, true);
            }

            string[] labels = { "继续上次游玩", "选择歌曲", "设置", "ICE · 新建谱面", "退出游戏" };
            bool[] enabled = { hasLast, true, true, true, true };
            if (!enabled[focus]) focus = 1;
            int oldFocus = focus;
            HandleKeyboard(enabled, continueAction, songSelectAction, settingsAction, editorAction, exitAction);
            for (int i = 0; i < labels.Length; i++)
            {
                var rect = ui.At(1210, 294 + i * 95, 560, 78);
                if (rect.Contains(Event.current.mousePosition) &&
                    (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown))
                    focus = i;
                bool hovered = enabled[i] && rect.Contains(Event.current.mousePosition);
                float target = hovered ? 1.035f : 1f;
                if (Event.current.type == EventType.Repaint)
                    hoverScale[i] = Mathf.MoveTowards(hoverScale[i], target,
                        Time.unscaledDeltaTime * 0.22f);
                float scale = hoverScale[i];
                var visual = new Rect(rect.center.x - rect.width * scale * 0.5f,
                    rect.center.y - rect.height * scale * 0.5f,
                    rect.width * scale, rect.height * scale);
                atmosphere.DrawGlass(visual, focus == i, enabled[i]);
                ui.Label(labels[i], visual, i == 0 ? 28f : 25f,
                    enabled[i] ? Color.white : new Color(1f, 1f, 1f, 0.35f),
                    i == 0, TextAnchor.MiddleCenter);
                if (GUI.Button(rect, GUIContent.none, GUIStyle.none) && enabled[i])
                {
                    Activate(i, enabled, continueAction, songSelectAction, settingsAction, editorAction, exitAction);
                    Event.current.Use();
                }
            }

            if (focus != oldFocus && !enabled[focus])
            {
                for (int i = 1; i < enabled.Length; i++)
                    if (enabled[i]) { focus = i; break; }
            }

            if (!string.IsNullOrEmpty(error))
            {
                ui.PanelRect(ui.At(118, 814, 1652, 66), new Color(0.25f, 0.06f, 0.09f, 0.92f),
                    new Color(ModernUi.Danger.r, ModernUi.Danger.g, ModernUi.Danger.b, 0.7f));
                ui.Label(error, ui.At(142, 826, 1600, 42), 18f, ModernUi.Danger);
            }

            ui.Divider(120, 942, 1650);
            ui.Label("↑ ↓ 选择   Enter 确认   鼠标可点击", ui.At(120, 966, 800, 34), 16f, ModernUi.TextDim);
            ui.Label("本地曲目 · 不提交成绩", ui.At(1270, 966, 500, 34), 16f, ModernUi.TextDim,
                false, TextAnchor.MiddleRight);
        }

        void HandleKeyboard(bool[] enabled, Action continueAction, Action songSelectAction,
            Action settingsAction, Action editorAction, Action exitAction)
        {
            Event ev = Event.current;
            if (ev.type != EventType.KeyDown) return;
            if (ev.keyCode == KeyCode.DownArrow || ev.keyCode == KeyCode.UpArrow)
            {
                int dir = ev.keyCode == KeyCode.DownArrow ? 1 : -1;
                for (int step = 1; step <= enabled.Length; step++)
                {
                    int next = (focus + dir * step + enabled.Length * 4) % enabled.Length;
                    if (!enabled[next]) continue;
                    focus = next;
                    ev.Use();
                    return;
                }
            }
            if ((ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter) && enabled[focus])
            {
                Activate(focus, enabled, continueAction, songSelectAction, settingsAction, editorAction, exitAction);
                ev.Use();
            }
        }

        static void Activate(int index, bool[] enabled, Action continueAction, Action songSelectAction,
            Action settingsAction, Action editorAction, Action exitAction)
        {
            if (!enabled[index]) return;
            switch (index)
            {
                case 0: continueAction?.Invoke(); break;
                case 1: songSelectAction?.Invoke(); break;
                case 2: settingsAction?.Invoke(); break;
                case 3: editorAction?.Invoke(); break;
                default: exitAction?.Invoke(); break;
            }
        }
    }
}
