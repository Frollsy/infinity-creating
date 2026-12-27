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
        Library,
    }

    public enum SettingsCommand
    {
        None,
        Back,
        /// <summary>Original "Timing Calibration" entry (define_options type 2): opens the
        /// calibration screen, which returns to this page.</summary>
        Calibrate,
        /// <summary>Rescan every song root after the folder list changed.</summary>
        ReloadLibrary,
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

        // The gameplay section needs thirteen rows, so it lays out in two columns; the other sections
        // keep the full-width single column. Row helpers read these.
        float rowX = 526f;
        float rowWidth = 1218f;
        float rowHeight = 94f;
        float rowStep = 116f;

        static readonly string[] SectionNames = { "游玩", "键位", "音频", "显示", "曲库" };

        // The gameplay section is the only two-column page: six rows on the left, seven on the
        // right (the seventh is the calibration entry point). Rows are shorter than the full-width
        // sections so thirteen of them fit inside the panel.
        public const float GameplayPanelX = 480f, GameplayPanelY = 220f;
        public const float GameplayPanelW = 1320f, GameplayPanelH = 730f;
        public const float GameplayLeftX = 526f, GameplayRightX = 1154f;
        public const float GameplayColumnW = 590f;
        public const float GameplayRowTop = 358f, GameplayRowH = 68f, GameplayRowStep = 72f;
        public const int GameplayRowCount = 15;
        public const int GameplayLeftRows = 7;

        // A column narrower than this uses the compact control layout instead of the full-width
        // fractions, so the toggle buttons and slider tracks stay inside the row.
        public const float NarrowRowThreshold = 900f;
        public const float NarrowLabelInset = 22f, NarrowDescWidth = 250f;
        public const float NarrowTrackX = 290f, NarrowTrackW = 150f;
        public const float NarrowValueX = 452f, NarrowValueW = 116f;
        public const float NarrowButtonX = 348f, NarrowButtonW = 220f;

        public static bool IsNarrowRow(float width) => width < NarrowRowThreshold;

        // Vertical anatomy of one row, shared by every helper so the gameplay rows can shrink
        // from 94 to 88 without spilling their controls.
        public const float RowLabelTop = 4f, RowLabelH = 30f;
        public const float RowDescTop = 34f, RowDescH = 30f;
        public const float RowControlTop = 8f, RowControlH = 52f;
        public const float RowSliderTop = 21f, RowSliderH = 26f;
        public const float RowValueTop = 10f, RowValueH = 48f;

        /// <summary>Design-space rect of one gameplay row; 0..6 sit left, 7..14 right.</summary>
        public static Rect GameplayRowRect(int index)
        {
            bool left = index < GameplayLeftRows;
            float row = left ? index : index - GameplayLeftRows;
            return new Rect(left ? GameplayLeftX : GameplayRightX,
                GameplayRowTop + row * GameplayRowStep, GameplayColumnW, GameplayRowH);
        }
        static readonly string[] BackgroundParticleNames = { "不显示", "强（默认）", "中", "弱" };
        static readonly string[] JudgementStyles = { "现代", "旧版", "图形" };
        static readonly string[] ComboDisplayNames =
        {
            "连击数", "EX 分数", "当前分数", "剩余分数", "准确率", "EX 准确率",
        };

        public SettingsResult Draw(MenuAtmosphere atmosphere, App.AppSettings current,
            IReadOnlyList<Vector2Int> resolutions, IReadOnlyList<string> detectedFolders = null)
        {
            ui.Begin(atmosphere);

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
            DrawContent(result, resolutions, detectedFolders);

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
            ui.PanelRect(panel, ModernUi.MenuPanel, ModernUi.Line);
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

            // Five sections end at y=718, so the footer moves below them.
            ui.Divider(154, 776, 250);
            ui.Label("设置仅影响本机", ui.At(154, 796, 230, 30), 15f, ModernUi.TextDim);
            ui.Label("音乐、显示与游玩输入", ui.At(154, 828, 230, 58), 15f, ModernUi.TextDim,
                false, TextAnchor.UpperLeft, true);
        }

        void DrawContent(SettingsResult result, IReadOnlyList<Vector2Int> resolutions,
            IReadOnlyList<string> detectedFolders)
        {
            if (!HandleBindingCapture(ref result))
                HandleNavigationKeys(ref result);

            var panel = ui.At(480, 220, 1320, 730);
            ui.PanelRect(panel, ModernUi.MenuPanel, ModernUi.Line);
            ui.Label(SectionNames[(int)section], ui.At(526, 258, 500, 52), 31f, ModernUi.Text, true);
            ui.Label(SectionDescription(), ui.At(528, 310, 1080, 34), 17f, ModernUi.TextDim);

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
                case SettingsSection.Library:
                    DrawLibrary(result, detectedFolders);
                    break;
                default:
                    DrawDisplay(result, resolutions);
                    break;
            }
        }

        void DrawGameplay(SettingsResult result)
        {
            rowX = GameplayLeftX;
            rowWidth = GameplayColumnW;
            rowHeight = GameplayRowH;
            rowStep = GameplayRowStep;
            float y = GameplayRowTop;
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

            double gimmick = result.Settings.GimmickOffsetMs;
            bool gimmickChanged = false, gimmickCommit = false;
            SliderRow(result, 2, ref y, "特效偏移", "调整特效出现的时机",
                ref gimmick, -300, 300, 1, ref gimmickChanged, ref gimmickCommit);
            if (gimmickChanged) result.Settings.GimmickOffsetMs = gimmick;
            result.Changed |= gimmickChanged;
            result.Commit |= gimmickCommit;

            double speed = result.Settings.NoteSpeed;
            bool changed = false, commit = false;
            SliderRowRaw(result, 3, ref y, "音符流速", "数值越高，音符滚动越快", ref speed, 1, 20, 1,
                (number) => ((int)Math.Round(number)).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ref changed, ref commit);
            if (changed) result.Settings.NoteSpeed = (int)Math.Round(speed);
            result.Changed |= changed;
            result.Commit |= commit;

            bool autoplay = result.Settings.Autoplay;
            changed = ToggleRow(4, ref y, "自动播放", "演示谱面时由系统自动击打", ref autoplay, out commit);
            if (changed) result.Settings.Autoplay = autoplay;
            result.Changed |= changed;
            result.Commit |= commit;

            int particles = result.Settings.BackgroundParticleDensity;
            changed = ChoiceRow(5, ref y, "背景粒子", "设置背景菱形粒子密度",
                ref particles, BackgroundParticleNames, out commit);
            if (changed) result.Settings.BackgroundParticleDensity = particles;
            result.Changed |= changed;
            result.Commit |= commit;

            int style = result.Settings.JudgementStyle;
            changed = ChoiceRow(6, ref y, "判定样式", "图形模式显示击打早晚", ref style, JudgementStyles, out commit);
            if (changed) result.Settings.JudgementStyle = style;
            result.Changed |= changed;
            result.Commit |= commit;

            // ---- right column: the HUD display options (op_fcacindicator / op_judgement_counter /
            // op_pacemaker / op_minusscore)
            rowX = GameplayRightX;
            y = GameplayRowTop;

            int comboDisplay = result.Settings.ComboDisplay - 1;
            changed = ChoiceRow(7, ref y, "连击显示", "连击数字位置显示的内容",
                ref comboDisplay, ComboDisplayNames, out commit);
            if (changed) result.Settings.ComboDisplay = comboDisplay + 1;
            result.Changed |= changed;
            result.Commit |= commit;

            bool fcAc = result.Settings.FcAcIndicator;
            changed = ToggleRow(8, ref y, "FC / AC 指示灯", "显示满连与全 A.Crit 标志",
                ref fcAc, out commit);
            if (changed) result.Settings.FcAcIndicator = fcAc;
            result.Changed |= changed;
            result.Commit |= commit;

            bool counter = result.Settings.JudgementCounter;
            changed = ToggleRow(9, ref y, "判定统计", "左下角显示各类判定数量",
                ref counter, out commit);
            if (changed) result.Settings.JudgementCounter = counter;
            result.Changed |= changed;
            result.Commit |= commit;

            bool pacemaker = result.Settings.Pacemaker;
            changed = ToggleRow(10, ref y, "评级预估", "实时显示当前评级与超出量",
                ref pacemaker, out commit);
            if (changed) result.Settings.Pacemaker = pacemaker;
            result.Changed |= changed;
            result.Commit |= commit;

            double beam = result.Settings.LaneBeamOpacity;
            changed = false;
            commit = false;
            SliderRowRaw(result, 11, ref y, "按下光束", "设置按键光束亮度", ref beam, 0, 100, 5,
                (number) => ((int)Math.Round(number)).ToString(System.Globalization.CultureInfo.InvariantCulture) + "%",
                ref changed, ref commit);
            if (changed) result.Settings.LaneBeamOpacity = (int)Math.Round(beam);
            result.Changed |= changed;
            result.Commit |= commit;

            bool pauseUnfocus = result.Settings.PauseUnfocus;
            changed = ToggleRow(12, ref y, "窗口失焦时暂停", "切到其他窗口时暂停游玩",
                ref pauseUnfocus, out commit);
            if (changed) result.Settings.PauseUnfocus = pauseUnfocus;
            result.Changed |= changed;
            result.Commit |= commit;

            bool text = result.Settings.TextJudgements;
            changed = ToggleRow(13, ref y, "底部文字判定", "显示判定名称与连击数", ref text, out commit);
            if (changed) result.Settings.TextJudgements = text;
            result.Changed |= changed;
            result.Commit |= commit;

            ActionRow(result, 14, ref y, "延迟校准", "测量判定与视觉偏移", "开始 ›");

            rowX = GameplayLeftX;
            rowWidth = 1218f;
            rowHeight = 94f;
            rowStep = 116f;
        }

        void DrawKeyBindings(SettingsResult result)
        {
            float y = 358;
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
            ui.Label("支持字母、数字、小键盘和功能键。Space、Esc、Backspace 和 Delete 为保留键。",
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
            RowText(row, App.LaneKeyBindings.LaneNames[lane], "主轨 " + (lane + 1) + " 的键盘输入");

            string key = App.LaneKeyBindings.LaneKey(result.Settings.LaneKeys, lane);
            string shown = bindingLane == lane ? "请按新键…" : KeyBindingUtility.Label(key);
            var button = RowButton(row);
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
            y += rowStep;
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

        static readonly string[] GameSamples = { "关闭", "Note 1", "Note 2" };
        static readonly string[] EditorSamples = { "默认", "Note 1", "Note 2" };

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

            int game = result.Settings.GameplayHitSound;
            changed = ChoiceRow(1, ref y, "游玩打击音", "击中音符和长条起点时播放", ref game, GameSamples, out commit);
            if (changed) result.Settings.GameplayHitSound = game;
            result.Changed |= changed;
            result.Commit |= commit;

            int editor = result.Settings.EditorHitSample;
            changed = ChoiceRow(2, ref y, "ICE 打击音", "编辑器试听使用的音色", ref editor, EditorSamples, out commit);
            if (changed) result.Settings.EditorHitSample = editor;
            result.Changed |= changed;
            result.Commit |= commit;

            volume = result.Settings.HitSoundVolume;
            changed = commit = false;
            SliderRowRaw(result, 3, ref y, "打击音音量", "游玩和 ICE 共用，独立于音乐音量", ref volume, 0, 100, 1,
                number => Math.Round(number) + "%", ref changed, ref commit);
            if (changed) result.Settings.HitSoundVolume = (int)volume;
            result.Changed |= changed;
            result.Commit |= commit;
        }

        string folderInput = string.Empty;
        int folderPage;

        /// <summary>
        /// Song library sources: what Steam's libraryfolders.vdf turned up, plus the folders the
        /// player added here. Adding or removing reloads the library immediately so the effect is
        /// visible without leaving the page.
        /// </summary>
        void DrawLibrary(SettingsResult result, IReadOnlyList<string> detectedFolders)
        {
            float y = 372f;

            ui.Label("自动检测（Steam）", ui.At(528, y, 700, 30), 18f, ModernUi.Text, true);
            y += 34f;
            int detectedCount = detectedFolders?.Count ?? 0;
            if (detectedCount == 0)
            {
                ui.Label("没有检测到 Steam 库；可以在下面手动添加谱面文件夹。",
                    ui.At(528, y, 1200, 28), 16f, ModernUi.TextDim);
                y += 30f;
            }
            else
            {
                for (int i = 0; i < detectedCount && i < 4; i++)
                {
                    ui.Label(detectedFolders[i], ui.At(528, y, 1240, 26), 15f, ModernUi.TextDim);
                    y += 26f;
                }
            }

            y += 14f;
            ui.Label("我的文件夹", ui.At(528, y, 400, 30), 18f, ModernUi.Text, true);
            ui.Label("排在 Steam 库之前：同一难度两边都有时，以你的文件夹为准。",
                ui.At(700, y + 4, 1000, 28), 15f, ModernUi.TextDim);
            y += 38f;

            string[] folders = result.Settings.ExtraChartFolders ?? Array.Empty<string>();
            const int perPage = 3;
            int pages = Math.Max(1, (folders.Length + perPage - 1) / perPage);
            folderPage = Mathf.Clamp(folderPage, 0, pages - 1);
            if (pages > 1)
            {
                if (ui.Button(ui.At(1440,y-44,48,38),"‹",false,false,folderPage > 0,20)) folderPage--;
                ui.Label($"{folderPage+1} / {pages}",ui.At(1488,y-44,94,38),17,ModernUi.Text,true,TextAnchor.MiddleCenter);
                if (ui.Button(ui.At(1582,y-44,48,38),"›",false,false,folderPage+1 < pages,20)) folderPage++;
            }
            int first = folderPage * perPage;
            for (int i = first; i < Math.Min(first + perPage, folders.Length); i++)
            {
                bool exists = System.IO.Directory.Exists(folders[i]);
                ui.Label(folders[i] + (exists ? string.Empty : "   （当前不存在，扫描时会被跳过）"),
                    ui.At(528, y + 8, 900, 30), 16f,
                    exists ? ModernUi.Text : ModernUi.TextDim);
                if (ui.Button(ui.At(1450, y, 180, 46), "移除", false, false, true, 18f))
                {
                    var kept = new List<string>(folders.Length - 1);
                    for (int k = 0; k < folders.Length; k++)
                        if (k != i) kept.Add(folders[k]);
                    result.Settings.ExtraChartFolders =
                        App.AppSettings.NormalizeFolders(kept.ToArray());
                    result.Changed = true;
                    result.Commit = true;
                    result.Command = SettingsCommand.ReloadLibrary;
                    folders = result.Settings.ExtraChartFolders;
                    i--;
                }
                y += 54f;
            }

            var field = ui.At(528, y + 6, 880, 48);
            GUI.SetNextControlName("chartFolderInput");
            bool fieldFocused = GUI.GetNameOfFocusedControl() == "chartFolderInput";
            // The shared text style has no background, so the box is drawn here: empty input would
            // otherwise be invisible against the panel.
            ui.PanelRect(field, ModernUi.Panel, fieldFocused ? ModernUi.Cyan : ModernUi.Line);
            if (!fieldFocused && folderInput.Length == 0)
                ui.Label("例如 D:\\Charts\\我的谱面", ui.At(546, y + 16, 700, 30), 16f,
                    ModernUi.TextDim);
            string typed = GUI.TextField(field, folderInput, ui.TextFieldStyle(18));
            if (typed != folderInput) folderInput = typed;
            bool submitted = Event.current.type == EventType.KeyDown
                && (Event.current.keyCode == KeyCode.Return
                    || Event.current.keyCode == KeyCode.KeypadEnter)
                && GUI.GetNameOfFocusedControl() == "chartFolderInput";
            if (ui.Button(ui.At(1430, y, 200, 52), "添加", false, true, true, 18f) || submitted)
            {
                string candidate = App.ChartRoots.Clean(folderInput);
                if (candidate.Length > 0)
                {
                    var grown = new List<string>(
                        result.Settings.ExtraChartFolders ?? Array.Empty<string>());
                    grown.Add(candidate);
                    result.Settings.ExtraChartFolders =
                        App.AppSettings.NormalizeFolders(grown.ToArray());
                    folderPage = Math.Max(0, (result.Settings.ExtraChartFolders.Length - 1) / perPage);
                    folderInput = string.Empty;
                    result.Changed = true;
                    result.Commit = true;
                    result.Command = SettingsCommand.ReloadLibrary;
                    GUI.FocusControl(null);
                }
            }
            y += 64f;

            ui.Label("粘贴完整路径（可以带引号）。程序旁 Charts/ 永远会被扫描，不需要在这里添加。",
                ui.At(528, y, 1240, 28), 15f, ModernUi.TextDim);
            y += 40f;

            if (ui.Button(ui.At(528, y, 300, 56), "重新扫描曲库", false, false, true, 19f))
            {
                result.Commit = true;
                result.Command = SettingsCommand.ReloadLibrary;
            }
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
            RowText(row, "分辨率", "选择窗口或全屏的显示尺寸");
            int current = FindResolution(resolutions, result.Settings.ResolutionWidth,
                result.Settings.ResolutionHeight);
            if (current < 0) current = 0;
            string value = result.Settings.ResolutionWidth + " × " + result.Settings.ResolutionHeight;
            var valueRect = RowButton(row);
            valueRect.x -= Px(64);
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
            y += rowStep;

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
            RowText(row, label, description, slider: true);
            float trackHeight = Px(RowSliderH), valueHeight = Px(RowValueH);
            var valueRect = new Rect(row.xMax - Px(22 + NarrowValueW), row.center.y - valueHeight / 2,
                Px(NarrowValueW), valueHeight);
            bool narrow = IsNarrowRow(rowWidth);
            float start = narrow ? row.x + Px(NarrowTrackX) : row.x + row.width * .56f;
            var track = new Rect(start, row.center.y - trackHeight / 2,
                narrow ? Px(NarrowTrackW) : valueRect.x - Px(28) - start, trackHeight);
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
            float thickness = Mathf.Max(2, Px(3));
            var line = new Rect(track.x, Mathf.Round(track.center.y - thickness / 2), track.width, thickness);
            GUI.color = ModernUi.Line;
            GUI.DrawTexture(line, Texture2D.whiteTexture);
            GUI.color = focused || dragging == section + ":" + index ? ModernUi.Cyan : new Color(0.45f, 0.62f, 0.72f);
            line.width *= center;
            GUI.DrawTexture(line, Texture2D.whiteTexture);
            GUI.color = Color.white;
            var thumb = new Rect(line.xMax - Px(14) * .5f, track.center.y - Px(22) * .5f, Px(14), Px(22));
            ui.PanelRect(thumb, focused ? ModernUi.Cyan : ModernUi.Text, ModernUi.Background);
            y += rowStep;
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
            RowText(row, label, description);

            bool changed = false;
            commit = false;
            string state = value ? "开启" : "关闭";
            var button = RowButton(row);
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
            y += rowStep;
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
            RowText(row, label, description);

            value = Mathf.Clamp(value, 0, options.Length - 1);
            var button = RowButton(row);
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
            y += rowStep;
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

        // Row bounds are already in screen pixels. Scale design-space insets only once.
        void RowText(Rect row, string label, string description, bool slider = false)
        {
            float width = IsNarrowRow(rowWidth)
                ? Px(slider ? NarrowDescWidth : NarrowButtonX - NarrowLabelInset - 12)
                : row.width * 0.50f;
            float x = row.x + Px(NarrowLabelInset);
            if (string.IsNullOrEmpty(description))
            {
                ui.Label(label, new Rect(x, row.y, width, row.height), 21, ModernUi.Text, true);
                return;
            }
            float top = row.center.y - GameplayRowH * ui.Scale * .5f;
            ui.Label(label, new Rect(x, top + Px(RowLabelTop), width, Px(RowLabelH)),
                21, ModernUi.Text, true);
            ui.Label(description, new Rect(x, top + Px(RowDescTop), width, Px(RowDescH)),
                17, ModernUi.TextDim);
        }

        Rect RowButton(Rect row)
        {
            float width = Px(NarrowButtonW), height = Px(RowControlH);
            return new Rect(row.xMax - Px(22) - width, row.center.y - height * .5f, width, height);
        }

        Rect RowRect(float y) => ui.At(rowX, y, rowWidth, rowHeight);

        int Px(float value) => ui.Px(value);

        void DrawRowBackground(Rect row, bool focused)
        {
            ui.PanelRect(row, focused ? new Color(0.10f, 0.14f, 0.19f, 0.78f) : ModernUi.MenuPanel,
                focused ? ModernUi.Cyan : ModernUi.Line, focused ? 2f : 1f);
        }

        /// <summary>Row that opens another screen instead of editing a value (calibration).</summary>
        void ActionRow(SettingsResult result, int index, ref float y, string label, string description,
            string buttonText)
        {
            var row = RowRect(y);
            bool hover = row.Contains(Event.current.mousePosition);
            if (hover && (Event.current.type == EventType.MouseMove ||
                          Event.current.type == EventType.MouseDown)) rowFocus = index;
            bool focused = !focusNavigation && rowFocus == index;
            DrawRowBackground(row, focused);

            RowText(row, label, description);
            var button = RowButton(row);
            bool activate = ui.Button(button, buttonText, focused, false, true, 20f);
            if (focused && Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return ||
                 Event.current.keyCode == KeyCode.KeypadEnter))
            {
                activate = true;
                Event.current.Use();
            }
            if (activate)
            {
                result.Command = SettingsCommand.Calibrate;
                Event.current.Use();
            }
            y += rowStep;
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

            int rowCount = section == SettingsSection.Gameplay ? GameplayRowCount :
                           section == SettingsSection.KeyBindings ? 4 :
                           section == SettingsSection.Display || section == SettingsSection.Audio ? 4 : 1;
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
                case SettingsSection.Gameplay: return "调整判定、视觉、流速与 HUD 显示内容。";
                case SettingsSection.KeyBindings: return "支持字母、数字、小键盘及特殊键；bumper 由相邻键组合触发。";
                case SettingsSection.Audio: return "切换打击音时会自动试听，游玩和 ICE 可分别选择。";
                case SettingsSection.Library: return "曲库来源：程序旁 Charts、你添加的文件夹、以及自动检测到的 Steam 库。";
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
