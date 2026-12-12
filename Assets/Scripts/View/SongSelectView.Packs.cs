using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class SongSelectView
    {
        const int VisiblePackRows = 8;
        const string AllSongsLabel = "全部曲目";
        const string UnpackedSongsLabel = "未分类";
        bool choosingPack;
        int packCursor;
        int packScroll;

        void DrawPackFilter(IReadOnlyList<SongEntry> songs)
        {
            string name = query.PackId == string.Empty ? UnpackedSongsLabel : AllSongsLabel;
            if (!string.IsNullOrEmpty(query.PackId))
            {
                SongPackInfo active = null;
                foreach (var song in songs)
                {
                    if (!query.PackId.Equals(song.Pack?.Id, StringComparison.OrdinalIgnoreCase)) continue;
                    active = song.Pack;
                    break;
                }
                if (active == null) query.PackId = null;
                else name = active.Name;
            }

            var ev = Event.current;
            bool shortcut = ev.type == EventType.KeyDown && ev.keyCode == KeyCode.P &&
                GUI.GetNameOfFocusedControl() != "SongSearchField";
            if (!shortcut && !ui.Button(ui.At(554, 282, 348, 34), $"曲包 · {name} ▾",
                false, query.PackId != null, true, 15f)) return;

            var packs = SongQuery.CollectPacks(songs);
            packCursor = query.PackId == null ? 0 : query.PackId.Length == 0 ? 1 :
                Math.Max(0, packs.FindIndex(pack => query.PackId.Equals(pack.Id, StringComparison.OrdinalIgnoreCase)) + 2);
            packScroll = Mathf.Max(0, packCursor - VisiblePackRows + 1);
            choosingPack = true;
            GUI.FocusControl(null);
            ev.Use();
        }

        void DrawPackPicker(IReadOnlyList<SongEntry> songs)
        {
            var ev = Event.current;
            if (ui.Button(ui.At(120, 66, 150, 58), "‹ 返回", false, false, true, 19f) ||
                (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape))
            {
                choosingPack = false;
                ev.Use();
                return;
            }

            ui.Label("选择曲包", ui.At(310, 54, 650, 72), 45f, ModernUi.Text, true);
            var packs = SongQuery.CollectPacks(songs);
            int count = packs.Count + 2;
            int maxScroll = Math.Max(0, count - VisiblePackRows);
            var panel = ui.At(120, 176, 1680, 790);
            ui.PanelRect(panel, ModernUi.MenuPanel, ModernUi.Line);
            packCursor = Mathf.Clamp(packCursor, 0, count - 1);
            packScroll = Mathf.Clamp(packScroll, 0, maxScroll);
            if (ev.type == EventType.ScrollWheel && panel.Contains(ev.mousePosition))
            {
                packScroll = Mathf.Clamp(packScroll + Math.Sign(ev.delta.y), 0, maxScroll);
                ev.Use();
            }
            if (ev.type == EventType.KeyDown)
            {
                if (ev.keyCode == KeyCode.UpArrow || ev.keyCode == KeyCode.DownArrow)
                {
                    packCursor = (packCursor + (ev.keyCode == KeyCode.DownArrow ? 1 : -1) + count) % count;
                    packScroll = Mathf.Clamp(packScroll, Math.Max(0, packCursor - VisiblePackRows + 1), packCursor);
                    ev.Use();
                }
                else if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)
                {
                    SelectPack(packCursor < 2 ? (packCursor == 0 ? null : string.Empty) : packs[packCursor - 2].Id);
                    return;
                }
            }

            for (int row = 0; row < VisiblePackRows && packScroll + row < count; row++)
            {
                int index = packScroll + row;
                var pack = index >= 2 ? packs[index - 2] : null;
                string id = index == 0 ? null : pack?.Id ?? string.Empty;
                string name = pack?.Name ?? (index == 0 ? AllSongsLabel : UnpackedSongsLabel);
                bool selected = string.Equals(query.PackId, id, StringComparison.OrdinalIgnoreCase);
                float y = 202 + row * 92;
                if (ui.Button(ui.At(148, y, 1618, 80), "", index == packCursor, selected))
                {
                    SelectPack(id);
                    return;
                }
                if (pack != null) DrawPackColors(pack, 162, y + 10, 6, 60);
                ui.Label(name, ui.At(184, y + 5, 1550, 39), 25f, ModernUi.Text, true);
                int packIndex = index - 2;
                bool sameName = pack != null && ((packIndex > 0 &&
                    StringComparer.OrdinalIgnoreCase.Equals(packs[packIndex - 1].Name, name)) ||
                    (packIndex + 1 < packs.Count &&
                    StringComparer.OrdinalIgnoreCase.Equals(packs[packIndex + 1].Name, name)));
                ui.Label(pack?.Description, ui.At(184, y + 42, sameName ? 920 : 1550, 29), 17f, ModernUi.TextDim);
                if (sameName)
                    ui.Label(pack.Id, ui.At(1120, y + 42, 614, 29), 17f, ModernUi.TextDim, false, TextAnchor.MiddleRight);
            }
            if (maxScroll > 0)
            {
                const float track = 724;
                float thumb = track * VisiblePackRows / count;
                ui.PanelRect(ui.At(1782, 202, 3, track), ModernUi.Line);
                ui.PanelRect(ui.At(1782, 202 + (track - thumb) * packScroll / maxScroll, 3, thumb), ModernUi.Cyan);
            }
            ui.Label("↑ ↓ 选择   Enter 确认   Esc 返回", ui.At(120, 1020, 800, 32), 15f, ModernUi.TextDim);
        }

        void SelectPack(string id)
        {
            query.PackId = id;
            choosingPack = false;
            selectedResult = scrollRow = 0;
            focus = FocusZone.List;
            revealSelectedNext = true;
            Event.current.Use();
        }

        void DrawPackColors(SongPackInfo pack, float x, float y, float width, float height)
        {
            // GameMaker packs the red byte first, with color1 at the top of the gradient.
            Color Rgb(int value) => new Color32((byte)value, (byte)(value >> 8), (byte)(value >> 16), 255);
            Color top = Rgb(pack.Color1), bottom = Rgb(pack.Color2);
            const int strips = 10;
            float step = height / strips;
            for (int i = 0; i < strips; i++)
                ui.PanelRect(ui.At(x, y + step * i, width, step), Color.Lerp(top, bottom, i / (strips - 1f)));
        }
    }
}
