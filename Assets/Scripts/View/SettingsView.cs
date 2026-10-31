using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreating.View
{
    public enum SettingsSection
    {
        Gameplay,
        KeyBindings,
        Audio,
        Display,
    }

    public enum SettingsCommand
    {
        None,
        Back,
    }

    public sealed class SettingsResult
    {
        public App.AppSettings Settings;
        public bool Changed;
        public bool Commit;
        public SettingsCommand Command;
    }

    /// <summary>Modern settings screen with keyboard/mouse focus and immediate custom sliders.</summary>
    public sealed class SettingsView
    {
        readonly ModernUi ui = new ModernUi();
        SettingsSection section;
        int navFocus;
        int rowFocus;
        bool focusNavigation;
        string dragging;
        int bindingLane = -1;
        string bindingNotice;

        static readonly string[] SectionNames = { "游玩", "键位", "音频", "显示" };
        static readonly string[] BackgroundParticleNames = { "不显示", "强（默认）", "中", "弱" };

        public SettingsResult Draw(App.AppSettings current, IReadOnlyList<Vector2Int> resolutions)
        {
            ui.Begin();
            ui.Backdrop();

            var result = new SettingsResult { Settings = current.Clone() };
            result.Settings.Clamp();

            ui.Label("设置", ui.At(120, 66, 700, 74), 48f, ModernUi.Text, true);
            ui.Label("修改后即时生效并自动保存", ui.At(124, 142, 800, 34), 18f, ModernUi.TextDim);

            var backRect = ui.At(1580, 74, 220, 66);
            if (ui.Button(backRect, "返回  ESC", focusNavigation && navFocus == -1, false, true, 20f))
                result.Command = SettingsCommand.Back;
            if (backRect.Contains(Event.current.mousePosition) &&
                (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown))
                focusNavigation = true;

            DrawNavigation(result.Settings);
            DrawContent(result, resolutions);

            ui.Divider(120, 1000, 1680);
            ui.Label(bindingLane >= 0
                    ? "请按下新按键   Esc 取消   Backspace 恢复当前默认"
                    : "Tab 切换栏位   ↑ ↓ 选择   ← → 调整   Enter 确认   ESC 返回",
                ui.At(120, 1018, 1400, 34), 16f, ModernUi.TextDim);
            return result;
        }

        void DrawNavigation(App.AppSettings settings)
        {
            var panel = ui.At(120, 220, 320, 730);
            ui.PanelRect(panel, new Color(0.055f, 0.07f, 0.095f, 0.94f), ModernUi.Line);
            ui.Label("分类", ui.At(154, 252, 220, 34), 17f, ModernUi.TextDim, true);
            for (int i = 0; i < SectionNames.Length; i++)
            {
                var rect = ui.At(142, 310 + i * 86, 276, 64);
                bool hover = rect.Contains(Event.current.mousePosition);
                bool focused = focusNavigation && navFocus == i;
                if (hover && (Event.current.type == EventType.MouseMove ||
                              Event.current.type == EventType.MouseDown)) navFocus = i;
                if (ui.Button(rect, SectionNames[i], focused, (int)section == i, true, 22f))
                {
                    section = (SettingsSection)i;
                    rowFocus = 0;
                    focusNavigation = false;
                    bindingLane = -1;
                    bindingNotice = null;
                    Event.current.Use();
                }
            }

            ui.Divider(154, 676, 250);
            ui.Label("设置仅影响本机", ui.At(154, 696, 230, 30), 15f, ModernUi.TextDim);
            ui.Label("音乐、显示与游玩输入", ui.At(154, 728, 230, 58), 15f, ModernUi.TextDim,
                false, TextAnchor.UpperLeft, true);
        }

        void DrawContent(SettingsResult result, IReadOnlyList<Vector2Int> resolutions)
        {
            var panel = ui.At(480, 220, 1320, 730);
            ui.PanelRect(panel, new Color(0.065f, 0.08f, 0.11f, 0.94f), ModernUi.Line);
            ui.Label(SectionNames[(int)section], ui.At(526, 258, 500, 52), 31f, ModernUi.Text, true);
            ui.Label(SectionDescription(), ui.At(528, 310, 1080, 34), 17f, ModernUi.TextDim);

            if (!HandleBindingCapture(ref result))
                HandleNavigationKeys(ref result);

            switch (section)
            {
                case SettingsSection.Gameplay:
                    DrawGameplay(result);
                    break;
                case SettingsSection.KeyBindings:
                    DrawKeyBindings(result);
                    break;
                case SettingsSection.Audio:
                    DrawAudio(result);
                    break;
                default:
                    DrawDisplay(result, resolutions);
                    break;
            }
        }

        void DrawGameplay(SettingsResult result)
        {
            float y = 380;
            double timing = result.Settings.TimingOffsetMs;
            bool timingChanged = false, timingCommit = false;
            SliderRow(result, 0, ref y, "判定偏移", "正值会延后判定",
                ref timing, -300, 300, 1, ref timingChanged, ref timingCommit);
            if (timingChanged) result.Settings.TimingOffsetMs = timing;
            result.Changed |= timingChanged;
            result.Commit |= timingCommit;

            double visual = result.Settings.VisualOffsetMs;
            bool visualChanged = false, visualCommit = false;
            SliderRow(result, 1, ref y, "视觉偏移", "仅影响音符显示位置",
                ref visual, -300, 300, 1, ref visualChanged, ref visualCommit);
            if (visualChanged) result.Settings.VisualOffsetMs = visual;
            result.Changed |= visualChanged;
            result.Commit |= visualCommit;

            double speed = result.Settings.NoteSpeed;
            bool changed = false, commit = false;
            SliderRowRaw(result, 2, ref y, "音符流速", "数值越高，音符滚动越快", ref speed, 1, 20, 1,
                (number) => ((int)Math.Round(number)).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ref changed, ref commit);
            if (changed) result.Settings.NoteSpeed = (int)Math.Round(speed);
            result.Changed |= changed;
            result.Commit |= commit;

            bool autoplay = result.Settings.Autoplay;
            changed = ToggleRow(3, ref y, "自动播放", "演示谱面时由系统自动击打", ref autoplay, out commit);
            if (changed) result.Settings.Autoplay = autoplay;
            result.Changed |= changed;
            result.Commit |= commit;

            int particles = result.Settings.BackgroundParticleDensity;
            changed = ChoiceRow(4, ref y, "背景粒子", "切换游玩场景背景钻尘的密度",
                ref particles, BackgroundParticleNames, out commit);
            if (changed) result.Settings.BackgroundParticleDensity = particles;
            result.Changed |= changed;
            result.Commit |= commit;
        }

        void DrawKeyBindings(SettingsResult result)
        {
            float y = 380;
            for (int lane = 0; lane < App.LaneKeyBindings.Defaults.Length; lane++)
                KeyRow(result, lane, ref y);

            var reset = ui.At(526, y + 18, 220, 54);
            if (ui.Button(reset, "恢复默认", false, false, true, 19f))
            {
                result.Settings.LaneKeys = App.LaneKeyBindings.CreateDefaults();
                result.Changed = true;
                result.Commit = true;
                bindingLane = -1;
                bindingNotice = "已恢复 D / F / J / K";
                Event.current.Use();
            }
            if (!string.IsNullOrEmpty(bindingNotice))
                ui.Label(bindingNotice, ui.At(770, y + 24, 820, 38), 17f,
                    bindingNotice.Contains("保留") ? ModernUi.Danger : ModernUi.Cyan);
            ui.Label("支持字母、数字、小键盘和功能键；Space/Esc、Backspace/Delete 保留。",
                ui.At(526, y + 78, 1218, 28), 17f, ModernUi.TextDim);
        }

        void KeyRow(SettingsResult result, int lane, ref float y)
        {
            var row = RowRect(y);
            bool hover = row.Contains(Event.current.mousePosition);
            if (hover && (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown))
                rowFocus = lane;
            bool focused = !focusNavigation && rowFocus == lane;
            DrawRowBackground(row, focused);
            ui.Label(App.LaneKeyBindings.LaneNames[lane],
                new Rect(row.x + Px(22), row.y + Px(8), row.width * 0.52f, Px(30)),
                21f, ModernUi.Text, true);
            ui.Label("主轨 " + (lane + 1) + " 的键盘输入",
                new Rect(row.x + Px(22), row.y + Px(43), row.width * 0.52f, Px(30)),
                16f, ModernUi.TextDim);

            string key = App.LaneKeyBindings.LaneKey(result.Settings.LaneKeys, lane);
            string shown = bindingLane == lane ? "请按新键…" : KeyBindingUtility.Label(key);
            var button = new Rect(row.x + row.width * 0.72f, row.y + Px(19), Px(220), Px(58));
            if (ui.Button(button, shown, focused || bindingLane == lane, bindingLane == lane, true, 19f))
            {
                bindingLane = lane;
                bindingNotice = null;
                rowFocus = lane;
                focusNavigation = false;
                Event.current.Use();
            }

            if (focused && Event.current.type == EventType.KeyDown)
            {
                if (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                {
                    bindingLane = lane;
                    bindingNotice = null;
                    Event.current.Use();
                }
                else if (Event.current.keyCode == KeyCode.Backspace || Event.current.keyCode == KeyCode.Delete)
                {
                    App.LaneKeyBindings.AssignWithSwap(result.Settings.LaneKeys, lane,
                        App.LaneKeyBindings.Defaults[lane]);
                    result.Changed = true;
                    result.Commit = true;
                    bindingNotice = "已恢复 " + App.LaneKeyBindings.LaneNames[lane] + " 的默认键";
                    Event.current.Use();
                }
            }
            y += 116;
        }

        bool HandleBindingCapture(ref SettingsResult result)
        {
            Event ev = Event.current;
            if (bindingLane < 0 || ev.type != EventType.KeyDown) return bindingLane >= 0;
            if (ev.keyCode == KeyCode.Escape)
            {
                bindingLane = -1;
                bindingNotice = "已取消改键";
                ev.Use();
                return true;
            }
            if (ev.keyCode == KeyCode.Backspace || ev.keyCode == KeyCode.Delete)
            {
                App.LaneKeyBindings.AssignWithSwap(result.Settings.LaneKeys, bindingLane,
                    App.LaneKeyBindings.Defaults[bindingLane]);
                result.Changed = true;
                result.Commit = true;
                bindingNotice = "已恢复 " + App.LaneKeyBindings.LaneNames[bindingLane] + " 的默认键";
                bindingLane = -1;
                ev.Use();
                return true;
            }
            if (!KeyBindingUtility.TryGetCapturedKey(ev.keyCode, out string keyName))
            {
                bindingNotice = App.LaneKeyBindings.IsReserved(ev.keyCode.ToString())
                    ? "该键为界面保留键"
                    : "该键不可绑定";
                ev.Use();
                return true;
            }

            var keys = result.Settings.LaneKeys;
            int swappedLane = -1;
            for (int i = 0; i < keys.Length; i++)
                if (i != bindingLane && string.Equals(keys[i], keyName, StringComparison.OrdinalIgnoreCase))
                    swappedLane = i;
            App.LaneKeyBindings.AssignWithSwap(keys, bindingLane, keyName);
            result.Changed = true;
            result.Commit = true;
            bindingNotice = swappedLane >= 0
                ? "已与" + App.LaneKeyBindings.LaneNames[swappedLane] + "交换"
                : "已绑定 " + KeyBindingUtility.Label(keyName);
            bindingLane = -1;
            ev.Use();
            return true;
        }

        void DrawAudio(SettingsResult result)
        {
            float y = 380;
            double volume = result.Settings.MusicVolume;
            bool changed = false, commit = false;
            SliderRowRaw(result, 0, ref y, "音乐音量", "", ref volume, 0, 100, 1,
                (number) => Math.Round(number).ToString() + "%", ref changed, ref commit);
            if (changed) result.Settings.MusicVolume = Mathf.Clamp(Mathf.RoundToInt((float)volume), 0, 100);
            result.Changed |= changed;
            result.Commit |= commit;

            ui.Label("声音设置会立即应用到当前曲目的播放器。",
                ui.At(530, 520, 1200, 36), 17f, ModernUi.TextDim);
        }

        void DrawDisplay(SettingsResult result, IReadOnlyList<Vector2Int> resolutions)
        {
            float y = 380;
            bool fullscreen = result.Settings.Fullscreen;
            bool toggleChanged = ToggleRow(0, ref y, "全屏模式", "使用无边框全屏",
                ref fullscreen, out bool toggleCommit);
            if (toggleChanged) result.Settings.Fullscreen = fullscreen;
            result.Changed |= toggleChanged;
            result.Commit |= toggleCommit;

            var row = RowRect(y);
            bool hover = row.Contains(Event.current.mousePosition);
            if (hover && (Event.current.type == EventType.MouseMove ||
                          Event.current.type == EventType.MouseDown)) rowFocus = 1;
            DrawRowBackground(row, !focusNavigation && rowFocus == 1);
            ui.Label("分辨率", row, 22f, ModernUi.Text, true);
            int current = FindResolution(resolutions, result.Settings.ResolutionWidth,
                result.Settings.ResolutionHeight);
            if (current < 0) current = 0;
            string value = result.Settings.ResolutionWidth + " × " + result.Settings.ResolutionHeight;
            var valueRect = new Rect(row.x + row.width * 0.58f, row.y + Px(18),
                row.width * 0.38f, row.height - Px(36));
            ui.PanelRect(valueRect, ModernUi.Panel, ModernUi.Line);
            ui.Label(value, valueRect, 20f, ModernUi.Text, true, TextAnchor.MiddleCenter);
            var left = new Rect(valueRect.x - Px(64), valueRect.y, Px(48), valueRect.height);
            var right = new Rect(valueRect.xMax + Px(16), valueRect.y, Px(48), valueRect.height);
            if (ui.Button(left, "‹", !focusNavigation && rowFocus == 1, false, resolutions.Count > 1, 25f))
                ChangeResolution(result, resolutions, -1, ref current);
            if (ui.Button(right, "›", !focusNavigation && rowFocus == 1, false, resolutions.Count > 1, 25f))
                ChangeResolution(result, resolutions, 1, ref current);

            if (!focusNavigation && rowFocus == 1 && Event.current.type == EventType.KeyDown)
            {
                if (Event.current.keyCode == KeyCode.LeftArrow) ChangeResolution(result, resolutions, -1, ref current);
                if (Event.current.keyCode == KeyCode.RightArrow) ChangeResolution(result, resolutions, 1, ref current);
            }
            y += 116;

            int frameRateIndex = result.Settings.FrameRateIndex;
            bool fpsChanged = ChoiceRow(2, ref y, "FPS 调整", "歌曲游玩过程中的目标帧率",
                ref frameRateIndex, App.AppSettings.FrameRateLabels, out bool fpsCommit);
            if (fpsChanged) result.Settings.FrameRateIndex = frameRateIndex;
            result.Changed |= fpsChanged;
            result.Commit |= fpsCommit;

            bool vsync = result.Settings.VSync;
            bool vsyncChanged = ToggleRow(3, ref y, "垂直同步", "启用后由显示器刷新率限制画面输出",
                ref vsync, out bool vsyncCommit);
            if (vsyncChanged) result.Settings.VSync = vsync;
            result.Changed |= vsyncChanged;
            result.Commit |= vsyncCommit;

            ui.Label("可用分辨率来自当前显示器。全屏采用 FullScreenWindow。",
                ui.At(530, y, 1200, 60), 17f, ModernUi.TextDim, false, TextAnchor.UpperLeft, true);
        }

        void SliderRow(SettingsResult result, int index, ref float y, string label, string description,
            ref double value, double min, double max, double step, ref bool changed, ref bool commit)
        {
            SliderRowRaw(result, index, ref y, label, description, ref value, min, max, step,
                v => v.ToString("+0;-0;0"), ref changed, ref commit);
        }

        void SliderRowRaw(SettingsResult result, int index, ref float y, string label, string description,
            ref double value, double min, double max, double step, Func<double, string> format,
            ref bool changed, ref bool commit)
        {
            var row = RowRect(y);
            bool hover = row.Contains(Event.current.mousePosition);
            if (hover && (Event.current.type == EventType.MouseMove ||
                          Event.current.type == EventType.MouseDown)) rowFocus = index;
            bool focused = !focusNavigation && rowFocus == index;
            DrawRowBackground(row, focused);
            ui.Label(label, new Rect(row.x + Px(22), row.y + Px(8), row.width * 0.50f, Px(30)),
                21f, ModernUi.Text, true);
            if (!string.IsNullOrEmpty(description))
                ui.Label(description, new Rect(row.x + Px(22), row.y + Px(43), row.width * 0.48f, Px(30)),
                    16f, ModernUi.TextDim);

            var track = new Rect(row.x + row.width * 0.58f, row.y + Px(28),
                row.width * 0.28f, Px(26));
            var valueRect = new Rect(track.xMax + Px(42), row.y + Px(12), Px(128), Px(48));
            ui.Label(format(value), valueRect, 21f, focused ? ModernUi.Cyan : ModernUi.Text,
                true, TextAnchor.MiddleRight);

            bool mouseDown = Event.current.type == EventType.MouseDown &&
                             Event.current.button == 0 && track.Contains(Event.current.mousePosition);
            if (mouseDown)
            {
                dragging = section + ":" + index;
                focusNavigation = false;
                rowFocus = index;
                SetSliderValue(ref value, min, max, step, track, Event.current.mousePosition.x);
                changed = true;
                Event.current.Use();
            }
            else if ((Event.current.type == EventType.MouseDrag || Event.current.type == EventType.MouseMove) &&
                     dragging == section + ":" + index)
            {
                SetSliderValue(ref value, min, max, step, track, Event.current.mousePosition.x);
                changed = true;
            }
            if (Event.current.type == EventType.MouseUp && dragging == section + ":" + index)
            {
                dragging = null;
                commit = true;
            }

            if (focused && Event.current.type == EventType.KeyDown)
            {
                double delta = step * (Event.current.shift ? 5 : 1);
                if (Event.current.keyCode == KeyCode.LeftArrow) { value -= delta; changed = true; commit = true; }
                if (Event.current.keyCode == KeyCode.RightArrow) { value += delta; changed = true; commit = true; }
            }
            value = Math.Clamp(value, min, max);
            if (step > 0) value = Math.Round(value / step) * step;

            float center = (float)((value - min) / Math.Max(0.0001, max - min));
            GUI.color = ModernUi.Line;
            GUI.DrawTexture(new Rect(track.x, track.y + track.height * 0.5f - Px(1), track.width, Px(2)),
                Texture2D.whiteTexture);
            GUI.color = focused || dragging == section + ":" + index ? ModernUi.Cyan : new Color(0.45f, 0.62f, 0.72f);
            GUI.DrawTexture(new Rect(track.x, track.y + track.height * 0.5f - Px(1), track.width * center, Px(2)),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
            var thumb = new Rect(track.x + track.width * center - Px(7), track.y + Px(2), Px(14), Px(22));
            ui.PanelRect(thumb, focused ? ModernUi.Cyan : ModernUi.Text, ModernUi.Background);
            y += 116;
        }

        bool ToggleRow(int index, ref float y, string label, string description,
            ref bool value, out bool commit)
        {
            var row = RowRect(y);
            if (row.Contains(Event.current.mousePosition) &&
                (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown))
                rowFocus = index;
            bool focused = !focusNavigation && rowFocus == index;
            DrawRowBackground(row, focused);
            ui.Label(label, new Rect(row.x + Px(22), row.y + Px(8), row.width * 0.52f, Px(30)),
                21f, ModernUi.Text, true);
            ui.Label(description, new Rect(row.x + Px(22), row.y + Px(43), row.width * 0.52f, Px(30)),
                16f, ModernUi.TextDim);

            bool changed = false;
            commit = false;
            string state = value ? "开启" : "关闭";
            var button = new Rect(row.x + row.width * 0.72f, row.y + Px(24), Px(220), Px(52));
            if (ui.Button(button, state, focused, value, true, 19f))
            {
                value = !value;
                changed = commit = true;
            }
            if (focused && Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter ||
                 Event.current.keyCode == KeyCode.LeftArrow || Event.current.keyCode == KeyCode.RightArrow))
            {
                value = !value;
                changed = commit = true;
            }
            y += 116;
            return changed;
        }

        bool ChoiceRow(int index, ref float y, string label, string description,
            ref int value, string[] options, out bool commit)
        {
            var row = RowRect(y);
            if (row.Contains(Event.current.mousePosition) &&
                (Event.current.type == EventType.MouseMove || Event.current.type == EventType.MouseDown))
                rowFocus = index;
            bool focused = !focusNavigation && rowFocus == index;
            DrawRowBackground(row, focused);
            ui.Label(label, new Rect(row.x + Px(22), row.y + Px(8), row.width * 0.52f, Px(30)),
                21f, ModernUi.Text, true);
            ui.Label(description, new Rect(row.x + Px(22), row.y + Px(43), row.width * 0.52f, Px(30)),
                16f, ModernUi.TextDim);

            value = Mathf.Clamp(value, 0, options.Length - 1);
            var button = new Rect(row.x + row.width * 0.72f, row.y + Px(24), Px(220), Px(52));
            bool changed = ui.Button(button, options[value], focused, value != 0, true, 19f);
            if (changed)
            {
                value = (value + 1) % options.Length;
            }
            if (focused && Event.current.type == EventType.KeyDown)
            {
                if (Event.current.keyCode == KeyCode.RightArrow ||
                    Event.current.keyCode == KeyCode.Return ||
                    Event.current.keyCode == KeyCode.KeypadEnter)
                {
                    value = (value + 1) % options.Length;
                    changed = true;
                }
                else if (Event.current.keyCode == KeyCode.LeftArrow)
                {
                    value = (value - 1 + options.Length) % options.Length;
                    changed = true;
                }
            }

            commit = changed;
            y += 116;
            return changed;
        }

        void ChangeResolution(SettingsResult result, IReadOnlyList<Vector2Int> resolutions, int dir, ref int current)
        {
            if (resolutions == null || resolutions.Count == 0) return;
            current = (current + dir + resolutions.Count) % resolutions.Count;
            result.Settings.ResolutionWidth = resolutions[current].x;
            result.Settings.ResolutionHeight = resolutions[current].y;
            result.Changed = true;
            result.Commit = true;
        }

        static int FindResolution(IReadOnlyList<Vector2Int> values, int width, int height)
        {
            if (values == null) return -1;
            for (int i = 0; i < values.Count; i++)
                if (values[i].x == width && values[i].y == height) return i;
            return -1;
        }

        Rect RowRect(float y) => ui.At(526, y, 1218, 94);

        int Px(float value) => ui.Px(value);

        void DrawRowBackground(Rect row, bool focused)
        {
            ui.PanelRect(row, focused ? new Color(0.10f, 0.14f, 0.19f, 0.96f) : ModernUi.Panel,
                focused ? ModernUi.Cyan : ModernUi.Line, focused ? 2f : 1f);
        }

        void HandleNavigationKeys(ref SettingsResult result)
        {
            Event ev = Event.current;
            if (ev.type != EventType.KeyDown) return;
            if (ev.keyCode == KeyCode.Escape)
            {
                result.Command = SettingsCommand.Back;
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.Tab)
            {
                focusNavigation = !focusNavigation;
                ev.Use();
                return;
            }

            int rowCount = section == SettingsSection.Gameplay ? 5 :
                           section == SettingsSection.KeyBindings ? 4 :
                           section == SettingsSection.Audio ? 1 : 2;
            if (focusNavigation)
            {
                if (ev.keyCode == KeyCode.UpArrow || ev.keyCode == KeyCode.DownArrow)
                {
                    int dir = ev.keyCode == KeyCode.DownArrow ? 1 : -1;
                    navFocus = (navFocus + dir + SectionNames.Length) % SectionNames.Length;
                    section = (SettingsSection)navFocus;
                    rowFocus = 0;
                    bindingLane = -1;
                    bindingNotice = null;
                    ev.Use();
                }
                else if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter ||
                         ev.keyCode == KeyCode.RightArrow)
                {
                    focusNavigation = false;
                    ev.Use();
                }
            }
            else if (ev.keyCode == KeyCode.UpArrow || ev.keyCode == KeyCode.DownArrow)
            {
                int dir = ev.keyCode == KeyCode.DownArrow ? 1 : -1;
                rowFocus = (rowFocus + dir + rowCount) % rowCount;
                ev.Use();
            }
        }

        string SectionDescription()
        {
            switch (section)
            {
                case SettingsSection.Gameplay: return "调整判定、视觉和音符速度。";
                case SettingsSection.KeyBindings: return "支持字母、数字、小键盘及特殊键；bumper 由相邻键组合触发。";
                case SettingsSection.Audio: return "调整曲目播放音量。";
                default: return "调整窗口显示与分辨率。";
            }
        }

        static void SetSliderValue(ref double value, double min, double max, double step,
            Rect track, float mouseX)
        {
            float t = Mathf.Clamp01((mouseX - track.x) / Mathf.Max(1f, track.width));
            value = min + (max - min) * t;
            if (step > 0) value = Math.Round(value / step) * step;
        }
    }
}
