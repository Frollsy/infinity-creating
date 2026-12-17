using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>Modern master-detail song browser. All filtering/sorting lives in SongQuery.</summary>
    public sealed partial class SongSelectView
    {
        enum FocusZone
        {
            Search,
            List,
            Difficulty,
            Play,
            Settings,
        }

        readonly ModernUi ui = new ModernUi();
        readonly SongQuery query = new SongQuery();
        IReadOnlyList<SongEntry> library;
        List<string> difficulties;
        List<SongEntry> matches;
        (string search, string difficulty, string pack, SongSortMode sort, bool descending) lastFilter;

        // IMGUI runs layout, input and repaint separately. Only a changed query or library
        // needs another search and sort. AppController swaps the snapshot on every reload.
        List<SongEntry> Filter(IReadOnlyList<SongEntry> songs)
        {
            var key = (query.Search, query.Difficulty, query.PackId, query.SortMode, query.Descending);
            if (!ReferenceEquals(library, songs))
            {
                library = songs;
                difficulties = SongQuery.CollectDifficulties(songs);
                matches = null;
                statsIdentity = null;
            }
            if (matches == null || lastFilter != key)
            {
                matches = query.Apply(songs);
                lastFilter = key;
            }
            return matches;
        }

        readonly ChartStatsPanel chartStats = new ChartStatsPanel();
        ChartStatsQuery statsQuery;
        string statsIdentity;
        FocusZone focus = FocusZone.List;
        bool focusSearchNext;
        int selectedResult;
        int difficultyFocus;
        int scrollRow;
        bool revealSelectedNext;
        string errorMessage = string.Empty;
        string notice = string.Empty;
        float noticeUntil;

        public void RequestFocus(bool search)
        {
            focus = search ? FocusZone.Search : FocusZone.Play;
            focusSearchNext = search;
            revealSelectedNext = true;
        }

        public void RevealImportedSong(SongPackInfo pack)
        {
            query.Search = string.Empty;
            query.Difficulty = string.Empty;
            query.PackId = pack?.Id;
            RequestFocus(false);
        }

        public void Draw(MenuAtmosphere atmosphere, IReadOnlyList<SongEntry> songs, int selectedSongIndex, int selectedDifficultyIndex,
            SkinProvider skin, string externalError, Action<int> selectSong, Action<int> selectDifficulty,
            Action play, Action back, Action settings, Action refreshLibrary, Action edit,
            Action importPackage, bool importingPackage)
        {
            ui.Begin(atmosphere);
            errorMessage = externalError ?? string.Empty;

            if (choosingPack)
            {
                DrawPackPicker(songs);
                return;
            }

            var backRect = ui.At(120, 66, 150, 58);
            if (ui.Button(backRect, "‹ 返回", focus == FocusZone.Search, false, true, 19f))
                back();
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
            {
                back();
                Event.current.Use();
                return;
            }

            ui.Label("选择歌曲", ui.At(310, 54, 650, 72), 45f, ModernUi.Text, true);
            ui.Label("选择曲目与难度后开始游玩", ui.At(314, 122, 700, 32), 18f, ModernUi.TextDim);
            var importRect = ui.At(1100, 70, 220, 62);
            if (ui.Button(importRect, importingPackage ? "读取曲包中…" : "导入曲包",
                false, false, !importingPackage, 18f))
            {
                importPackage();
                Event.current.Use();
                return;
            }
            var refreshRect = ui.At(1340, 70, 220, 62);
            if (ui.Button(refreshRect, "刷新曲库", false, false, true, 18f) ||
                (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F5))
            {
                refreshLibrary();
                Event.current.Use();
            }
            var settingsRect = ui.At(1580, 70, 220, 62);
            if (ui.Button(settingsRect, "设置", focus == FocusZone.Settings, false, true, 20f))
            {
                settings();
                Event.current.Use();
            }

            var jacketRect = ui.At(1020, 226, 330, 330);
            var detailPanel = ui.At(990, 190, 810, 760);
            ui.PanelRect(detailPanel, ModernUi.MenuPanel, ModernUi.Line);

            DrawSearchAndFilters(songs);
            List<SongEntry> filtered = Filter(songs);
            bool selectionChanged = NormalizeSelection(filtered, songs, selectedSongIndex, selectSong);
            if (revealSelectedNext || selectionChanged)
            {
                EnsureVisible(filtered.Count);
                revealSelectedNext = false;
            }

            DrawSongList(atmosphere, songs, filtered, selectedSongIndex, skin, selectSong);
            if (filtered.Count == 0)
            {
                DrawNoResults();
                if (!string.IsNullOrEmpty(notice) && Time.unscaledTime < noticeUntil)
                    DrawNotice();
                DrawFooter();
                return;
            }

            SongEntry selected = filtered[Mathf.Clamp(selectedResult, 0, filtered.Count - 1)];
            int originalIndex = IndexOf(songs, selected);
            if (originalIndex != selectedSongIndex) selectSong(originalIndex);
            int diff = Mathf.Clamp(selectedDifficultyIndex, 0, Math.Max(0, selected.Difficulties.Count - 1));
            difficultyFocus = Mathf.Clamp(difficultyFocus, 0, Math.Max(0, selected.Difficulties.Count - 1));

            ui.DrawJacket(jacketRect, selected, skin);
            ui.Label(selected.Title, ui.At(1390, 226, 350, 100), 34f, ModernUi.Text, true,
                TextAnchor.UpperLeft, true);
            ui.Label(selected.Artist, ui.At(1392, 334, 340, 46), 21f, ModernUi.TextDim,
                false, TextAnchor.UpperLeft);
            ui.Divider(1392, 398, 330);
            ui.Label("BPM", ui.At(1392, 420, 90, 26), 15f, ModernUi.TextDim);
            ui.Label(selected.BpmDisplay, ui.At(1392, 450, 250, 36), 24f, ModernUi.Text, true);
            if (selected.Pack != null)
            {
                DrawPackColors(selected.Pack, 1392, 511, 4, 32);
                ui.Label(selected.Pack.Name, ui.At(1408, 511, 332, 32), 17f, ModernUi.TextDim);
            }
            ui.Label("难度", ui.At(1044, 594, 100, 30), 17f, ModernUi.TextDim, true);
            DrawDifficulties(selected, diff, selectedDifficultyIndex, selectDifficulty);
            DrawChartStats(selected, diff);

            var playRect = ui.At(1350, 748, 390, 78);
            bool playEnabled = selected.Difficulties.Count > 0;
            if (ui.Button(playRect, "开始游玩", focus == FocusZone.Play, true, playEnabled, 27f))
            {
                play();
                Event.current.Use();
            }
            if (ui.Button(ui.At(1350, 836, 390, 56), "ICE · 编辑当前难度", false, false, playEnabled, 23f))
            {
                edit();
                Event.current.Use();
            }
            HandleKeyboard(filtered, songs, diff, selectSong, selectDifficulty, play, back, settings);
            if (!string.IsNullOrEmpty(errorMessage))
                DrawError();
            if (!string.IsNullOrEmpty(notice) && Time.unscaledTime < noticeUntil)
                DrawNotice();
            DrawFooter();
        }

        public void ShowNotice(string message)
        {
            notice = message ?? string.Empty;
            noticeUntil = Time.unscaledTime + 3.5f;
            revealSelectedNext = true;
        }

        void DrawSearchAndFilters(IReadOnlyList<SongEntry> songs)
        {
            var panel = ui.At(120, 190, 810, 760);
            ui.PanelRect(panel, ModernUi.MenuPanel, ModernUi.Line);

            var searchRect = ui.At(148, 218, 510, 58);
            ui.PanelRect(searchRect, ModernUi.PanelRaised, focus == FocusZone.Search ? ModernUi.Cyan : ModernUi.Line,
                focus == FocusZone.Search ? 2f : 1f);
            GUI.SetNextControlName("SongSearchField");
            string next = GUI.TextField(searchRect, query.Search, 80, ui.TextFieldStyle(20f));
            if (focusSearchNext)
            {
                GUI.FocusControl("SongSearchField");
                focusSearchNext = false;
            }
            if (searchRect.Contains(Event.current.mousePosition) && Event.current.type == EventType.MouseDown)
                focus = FocusZone.Search;
            if (next != query.Search)
            {
                query.Search = next;
                selectedResult = 0;
                scrollRow = 0;
                revealSelectedNext = true;
            }
            if (string.IsNullOrEmpty(query.Search))
                GUI.Label(searchRect, "搜索曲名或作者", ui.TextFieldStyle(18f));

            var titleSort = ui.At(676, 218, 108, 58);
            var bpmSort = ui.At(792, 218, 110, 58);
            if (ui.Button(titleSort, "曲名" + DirectionMark(query.SortMode == SongSortMode.Title, query.Descending),
                    false, query.SortMode == SongSortMode.Title, true, 17f))
                ToggleSort(SongSortMode.Title);
            if (ui.Button(bpmSort, "BPM" + DirectionMark(query.SortMode == SongSortMode.Bpm, query.Descending),
                    false, query.SortMode == SongSortMode.Bpm, true, 17f))
                ToggleSort(SongSortMode.Bpm);

            ui.Label("难度筛选", ui.At(148, 294, 150, 28), 15f, ModernUi.TextDim);
            DrawPackFilter(songs);
        }

        void DrawSongList(MenuAtmosphere atmosphere, IReadOnlyList<SongEntry> songs, List<SongEntry> filtered, int selectedSongIndex,
            SkinProvider skin, Action<int> selectSong)
        {
            DrawFilterChips();
            var viewport = ui.At(142, 350, 766, 566);
            var rowCount = 6;
            int maxScroll = Mathf.Max(0, filtered.Count - rowCount);
            scrollRow = Mathf.Clamp(scrollRow, 0, maxScroll);

            if (viewport.Contains(Event.current.mousePosition) && Event.current.type == EventType.ScrollWheel)
            {
                scrollRow = Mathf.Clamp(scrollRow + (Event.current.delta.y > 0f ? 1 : -1), 0, maxScroll);
                Event.current.Use();
            }

            for (int row = 0; row < rowCount && scrollRow + row < filtered.Count; row++)
            {
                int resultIndex = scrollRow + row;
                SongEntry song = filtered[resultIndex];
                var rect = ui.At(148, 350 + row * 92, 744, 82);
                bool selected = song.FolderRel == (songs.Count > selectedSongIndex && selectedSongIndex >= 0
                    ? songs[selectedSongIndex].FolderRel : string.Empty);
                bool hover = rect.Contains(Event.current.mousePosition);
                atmosphere.DrawGlass(rect, selected || hover, true, selected);
                bool rowClicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
                if (rowClicked)
                {
                    selectedResult = resultIndex;
                    focus = FocusZone.List;
                    selectSong(IndexOf(songs, song));
                }

                var thumb = ui.At(158, 358 + row * 92, 66, 66);
                ui.DrawJacketThumbnail(thumb, song, skin);
                ui.Label(song.Title, ui.At(244, 360 + row * 92, 500, 34), 20f,
                    selected ? ModernUi.Text : new Color(0.86f, 0.9f, 0.95f), true);
                ui.Label(song.Artist + "   BPM " + song.BpmDisplay, ui.At(246, 395 + row * 92, 520, 24),
                    14f, ModernUi.TextDim);
                string badge = song.DifficultyDisplay.Count > 0 ? string.Join(" / ", song.DifficultyDisplay.Values) : "—";
                ui.Label(badge, ui.At(700, 365 + row * 92, 170, 30), 14f,
                    selected ? ModernUi.Cyan : ModernUi.TextDim, false, TextAnchor.MiddleRight);
            }

            if (filtered.Count > rowCount)
            {
                float trackX = 922;
                GUI.color = ModernUi.Line;
                GUI.DrawTexture(ui.At(trackX, 354, 3, 554), Texture2D.whiteTexture);
                float t = scrollRow / (float)Math.Max(1, maxScroll);
                float thumbH = Mathf.Max(70f, 554f * rowCount / filtered.Count);
                GUI.color = ModernUi.Cyan;
                GUI.DrawTexture(ui.At(trackX, 354 + t * (554 - thumbH), 3, thumbH), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        void DrawFilterChips()
        {
            var names = difficulties;
            float x = 148;
            var all = ui.At(x, 320, 76, 32);
            if (ui.Button(all, "全部", false, string.IsNullOrEmpty(query.Difficulty), true, 14f))
            {
                query.Difficulty = string.Empty;
                selectedResult = 0;
                    revealSelectedNext = true;
            }
            x += 86;
            for (int i = 0; i < names.Count && x < 880; i++)
            {
                float width = Mathf.Max(72f, names[i].Length * 16f + 24f);
                if (x + width > 900) break;
                var rect = ui.At(x, 320, width, 32);
                if (ui.Button(rect, names[i], false,
                        query.Difficulty.Equals(names[i], StringComparison.OrdinalIgnoreCase), true, 14f))
                {
                    query.Difficulty = query.Difficulty.Equals(names[i], StringComparison.OrdinalIgnoreCase)
                        ? string.Empty : names[i];
                    selectedResult = 0;
                    revealSelectedNext = true;
                }
                x += width + 8;
            }
        }

        void DrawDifficulties(SongEntry song, int selectedDifficulty, int appDifficulty, Action<int> selectDifficulty)
        {
            float x = 1042;
            for (int i = 0; i < song.Difficulties.Count; i++)
            {
                string name = song.Difficulties[i];
                float width = Mathf.Max(110f, name.Length * 15f + 34f);
                if (x + width > 1768)
                {
                    x = 1042;
                }
                var rect = ui.At(x, 628, width, 50);
                bool selected = i == selectedDifficulty;
                if (ui.Button(rect, name + DisplayLevel(song, name), selected,
                        selected, true, 16f))
                {
                    difficultyFocus = i;
                    focus = FocusZone.Difficulty;
                    if (i != appDifficulty) selectDifficulty(i);
                    Event.current.Use();
                }
                x += width + 10;
            }
        }

        /// <summary>
        /// Six-dimension block (original song select page 2: CHIP/TECH/STREAM/CHORD/BURST/GIMMICK).
        /// The scan runs on a worker thread, so a chart with millions of notes only delays the numbers.
        /// </summary>
        void DrawChartStats(SongEntry song, int difficultyIndex)
        {
            if (song == null || song.Difficulties.Count == 0) return;
            int index = Mathf.Clamp(difficultyIndex, 0, song.Difficulties.Count - 1);
            string difficulty = song.Difficulties[index];

            string identity = song.FolderRel + "|" + difficulty;
            if (identity != statsIdentity)
            {
                statsIdentity = identity;
                statsQuery = BuildStatsQuery(song, difficulty);
            }
            if (!string.IsNullOrEmpty(statsQuery.VscPath)) chartStats.Draw(ui, statsQuery);
        }

        ChartStatsQuery BuildStatsQuery(SongEntry song, string difficulty)
        {
            string chartPath = ChartLibrary.DifficultyPath(song, difficulty);
            string directory = Path.GetDirectoryName(chartPath);
            if (string.IsNullOrEmpty(directory)) return default;

            string vsmPath = ChartLibrary.FindGimmickPath(chartPath);

            // The original keys custom-chart stats by <LOCALAPPDATA>/VIVIDSTASIS/Custom Songs/<folder>/.
            // The .vmv written by the game also lives there, so the gimmick weight has to be looked up
            // in the mirror first and only then beside the chart.
            string cachePath = null;
            string vmvPath = Path.Combine(directory, difficulty + ".vmv");
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string mirroredFolder = Path.Combine(local, "VIVIDSTASIS", "Custom Songs",
                    song.FolderRel.Replace('/', Path.DirectorySeparatorChar));
                string mirroredStats = Path.Combine(mirroredFolder, difficulty + ".stats_custom");
                string besideStats = Path.Combine(directory, difficulty + ".stats_custom");
                cachePath = File.Exists(mirroredStats) ? mirroredStats
                    : (File.Exists(besideStats) ? besideStats : mirroredStats);

                string mirroredVmv = Path.Combine(mirroredFolder, difficulty + ".vmv");
                if (File.Exists(mirroredVmv)) vmvPath = mirroredVmv;
            }
            catch (ArgumentException)
            {
                cachePath = null;
            }

            return new ChartStatsQuery(chartPath, vmvPath, song.AudioPath,
                Path.GetFileName(song.FolderRel), ChartStats.InitialBpm(song.BpmDisplay),
                cachePath, vsmPath);
        }

        bool NormalizeSelection(List<SongEntry> filtered, IReadOnlyList<SongEntry> songs, int selectedSongIndex,
            Action<int> selectSong)
        {
            if (filtered.Count == 0)
            {
                selectedResult = 0;
                return false;
            }

            string selectedFolder = songs.Count > 0 && selectedSongIndex >= 0 && selectedSongIndex < songs.Count
                ? songs[selectedSongIndex].FolderRel : null;
            int index = -1;
            for (int i = 0; i < filtered.Count; i++)
                if (filtered[i].FolderRel == selectedFolder) { index = i; break; }
            if (index < 0)
            {
                index = Mathf.Clamp(selectedResult, 0, filtered.Count - 1);
                selectSong(IndexOf(songs, filtered[index]));
            }
            bool changed = selectedResult != index;
            selectedResult = index;
            return changed;
        }

        void EnsureVisible(int count)
        {
            int rowCount = 6;
            if (selectedResult < scrollRow) scrollRow = selectedResult;
            if (selectedResult >= scrollRow + rowCount) scrollRow = selectedResult - rowCount + 1;
            scrollRow = Mathf.Clamp(scrollRow, 0, Mathf.Max(0, count - rowCount));
        }

        void HandleKeyboard(List<SongEntry> filtered, IReadOnlyList<SongEntry> songs, int diff,
            Action<int> selectSong, Action<int> selectDifficulty, Action play, Action back, Action settings)
        {
            Event ev = Event.current;
            if (ev.type != EventType.KeyDown) return;

            if (ev.keyCode == KeyCode.Escape)
            {
                back();
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.Tab)
            {
                GUI.FocusControl(null);
                focus = (FocusZone)(((int)focus + 1) % 5);
                if (focus == FocusZone.Search) focusSearchNext = true;
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.F2)
            {
                settings();
                ev.Use();
                return;
            }
            if (ev.keyCode == KeyCode.Slash)
            {
                focus = FocusZone.Search;
                focusSearchNext = true;
                ev.Use();
                return;
            }

            bool searchFocused = GUI.GetNameOfFocusedControl() == "SongSearchField";
            if (searchFocused && focus == FocusZone.Search)
            {
                if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
                {
                    GUI.FocusControl(null);
                    focus = FocusZone.List;
                    ev.Use();
                }
                return;
            }
            if (ev.character == 's' || ev.character == 'S')
            {
                ToggleSort(query.SortMode);
                ev.Use();
                return;
            }
            if (ev.character == 'f' || ev.character == 'F')
            {
                CycleDifficultyFilter();
                ev.Use();
                return;
            }
            if (filtered.Count == 0) return;

            if (ev.keyCode == KeyCode.UpArrow || ev.keyCode == KeyCode.DownArrow)
            {
                int dir = ev.keyCode == KeyCode.DownArrow ? 1 : -1;
                selectedResult = (selectedResult + dir + filtered.Count) % filtered.Count;
                focus = FocusZone.List;
                selectSong(IndexOf(songs, filtered[selectedResult]));
                EnsureVisible(filtered.Count);
                ev.Use();
            }
            else if (ev.keyCode == KeyCode.LeftArrow || ev.keyCode == KeyCode.RightArrow)
            {
                SongEntry song = filtered[Mathf.Clamp(selectedResult, 0, filtered.Count - 1)];
                int count = song.Difficulties.Count;
                if (count > 0)
                {
                    int dir = ev.keyCode == KeyCode.RightArrow ? 1 : -1;
                    difficultyFocus = (difficultyFocus + dir + count) % count;
                    selectDifficulty(difficultyFocus);
                    focus = FocusZone.Difficulty;
                    ev.Use();
                }
            }
            else if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
            {
                if (focus == FocusZone.Settings) settings();
                else play();
                ev.Use();
            }
        }

        void CycleDifficultyFilter()
        {
            var names = difficulties;
            int current = string.IsNullOrEmpty(query.Difficulty)
                ? -1 : names.FindIndex(d => d.Equals(query.Difficulty, StringComparison.OrdinalIgnoreCase));
            current = (current + 1) % (names.Count + 1);
            query.Difficulty = current == 0 ? string.Empty : names[current - 1];
            selectedResult = 0;
            scrollRow = 0;
            revealSelectedNext = true;
        }

        void ToggleSort(SongSortMode mode)
        {
            if (query.SortMode == mode) query.Descending = !query.Descending;
            else
            {
                query.SortMode = mode;
                query.Descending = false;
            }
            selectedResult = 0;
            scrollRow = 0;
            revealSelectedNext = true;
        }

        void DrawNoResults()
        {
            ui.Label("没有符合条件的曲目", ui.At(166, 460, 720, 60), 30f, ModernUi.Text, true,
                TextAnchor.MiddleCenter);
            ui.Label("尝试清空搜索词，或切换曲包、难度筛选。", ui.At(166, 526, 720, 42), 18f,
                ModernUi.TextDim, false, TextAnchor.MiddleCenter);
        }

        void DrawError()
        {
            ui.PanelRect(ui.At(1020, 874, 780, 52), new Color(0.26f, 0.07f, 0.10f, 0.94f),
                new Color(ModernUi.Danger.r, ModernUi.Danger.g, ModernUi.Danger.b, 0.8f));
            ui.Label(errorMessage, ui.At(1040, 884, 740, 32), 16f, ModernUi.Danger);
        }

        void DrawFooter()
        {
            ui.Divider(120, 1002, 1680);
            ui.Label("↑ ↓ 曲目   ← → 难度   / 搜索   S 排序   F 筛选   P 曲包   F2 设置   F5 刷新   Enter 开始   Esc 返回",
                ui.At(120, 1020, 1120, 32), 15f, ModernUi.TextDim);
            ui.Label("鼠标：点击选择 · 滚轮浏览", ui.At(1330, 1020, 470, 32), 15f,
                ModernUi.TextDim, false, TextAnchor.MiddleRight);
        }

        static string DirectionMark(bool active, bool descending)
        {
            return active ? (descending ? " ↓" : " ↑") : string.Empty;
        }

        static string DisplayLevel(SongEntry song, string difficulty)
        {
            return song.DifficultyDisplay.TryGetValue(difficulty, out string level) && !string.IsNullOrEmpty(level)
                ? "  " + level
                : string.Empty;
        }

        static int IndexOf(IReadOnlyList<SongEntry> songs, SongEntry target)
        {
            for (int i = 0; i < songs.Count; i++)
                if (ReferenceEquals(songs[i], target)) return i;
            return 0;
        }

        void DrawNotice()
        {
            ui.PanelRect(ui.At(1070, 158, 640, 44), new Color(0.08f, 0.16f, 0.19f, 0.96f),
                new Color(ModernUi.Cyan.r, ModernUi.Cyan.g, ModernUi.Cyan.b, 0.7f));
            ui.Label(notice, ui.At(1092, 166, 596, 28), 15f, ModernUi.Cyan);
        }
    }
}
