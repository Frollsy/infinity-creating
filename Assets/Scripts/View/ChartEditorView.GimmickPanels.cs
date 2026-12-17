using System;
using System.Collections.Generic;
using System.Linq;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        GUIStyle CompactField()
        {
            var style = ui.TextFieldStyle(15);
            style.padding = new RectOffset(ui.Px(6),ui.Px(6),0,0);
            return style;
        }

        void DrawGmkInspector(Rect panel)
        {
            ui.PanelRect(Area(panel),ModernUi.Panel,ModernUi.Line);
            if (picked.Count > 1) { DrawBatchInspector(panel); return; }
            float x = panel.x+10, y = panel.y+6, w = panel.width-20;
            Label(selectedClip == null ? "事件属性" : $"事件属性    L{selectedClip.Line}",
                x,y,w-86,28,16,ModernUi.Cyan);
            if (selectedClip == null)
            {
                Label("点击时间轴片段查看属性",x,y+40,w,30,17);
                Label("拖空白框选，Ctrl 点选，拖右端调时长",x,y+76,w,26,15,ModernUi.TextDim);
                Label("双击空白添加，双击轨道名全选该轨",x,y+104,w,26,15,ModernUi.TextDim);
                Label("Alt 暂停吸附，Shift + 滚轮平移",x,y+132,w,26,15,ModernUi.TextDim);
                Label("拖轨道名排序，点组名折叠",x,y+160,w,26,15,ModernUi.TextDim);
                if (Tool(x,y+206,w,"+  搜索参数    Tab")) OpenPalette();
                return;
            }
            void Adjacent(int direction)
            {
                if (!CommitInspector()) return;
                var row = Gimmicks.Tracks.First(t => t.Events.Contains(selectedClip));
                int next = (row.Events.IndexOf(selectedClip)+direction+row.Events.Count)%row.Events.Count;
                SelectClip(row.Events[next]);
                leftBeat = selectedClip.Beat-1;
            }
            if (selectedClip.Count>1 && Tool(x+w-168,y,86,"拆循环",false,!pendingFields))
            {
                Run(()=>
                {
                    SelectMany(Gimmicks.SplitLoop(selectedClip));
                    Report($"循环已拆为 {picked.Count} 个片段");
                });
                return;
            }
            if (Tool(x+w-76,y,35,"‹")) Adjacent(-1);
            if (Tool(x+w-35,y,35,"›")) Adjacent(1);
            var style = CompactField();
            void InputField(int i,string title,float left,float top,float width,float caption)
            {
                NumericLabel(title,i,left,top,caption);
                string id = "GMK."+i;
                var boxRect = ui.At(left+caption,top,width-caption,28);
                ui.PanelRect(boxRect,ModernUi.Background,GUI.GetNameOfFocusedControl()==id ? ModernUi.Cyan : ModernUi.Line);
                GUI.SetNextControlName(id);
                string next = GUI.TextField(boxRect,values[i],style);
                if (next != values[i]) { notice = null; values[i]=next; pendingFields=refreshLive=true; }
            }
            float col = w*.56f;
            InputField(5,"参数",x,y+34,w,46);
            InputField(0,"起拍",x,y+68,col-8,46);
            InputField(1,"时长",x+col,y+68,w-col,48);
            InputField(3,"From",x,y+102,col-8,46);
            InputField(4,"To",x+col,y+102,w-col,48);
            InputField(2,"缓动",x,y+136,col-8,46);
            InputField(6,"Proxy",x+col,y+136,w-col,48);
            void Cycle(int step)
            {
                var names = ModEasing.Names;
                int i = 0;
                while (i < names.Count && names[i] != ModEasing.Normalize(values[2])) i++;
                values[2] = names[(i+step+names.Count)%names.Count];
                pendingFields = refreshLive = true;
            }
            if (Tool(x,y+170,36,"‹")) Cycle(-1);
            if (Tool(x+40,y+170,36,"›")) Cycle(1);
            if (Tool(x+w-80,y+170,80,"全局 -1")) { values[6]="-1"; pendingFields=refreshLive=true; }
            float extra = Math.Min(130,panel.height-286);
            string ease = ModEasing.Normalize(values[2]);
            if (ease == null) Label("未知缓动 · linear",x+82,y+170,w-168,28,13,ModernUi.Magenta);
            else
            {
                float length = w-170;
                float height = 15+extra*.65f;
                for (int i=0;i<=100;i++)
                {
                    float v = Mathf.Clamp((float)ModEasing.Eval(ease,i/100.0),-.25f,1.25f);
                    ui.PanelRect(ui.At(x+82+i*length/100,y+184+extra/2+(.5f-v)*height,length/100+1,2),ModernUi.Cyan);
                }
            }
            float actions = y+206+extra;
            if (Tool(x,actions,w-90,"应用    Enter",pendingFields)) CommitInspector();
            if (Tool(x+w-84,actions,84,"重置")) SelectClip(selectedClip);
            if (Tool(x,actions+34,76,"复制") && CommitInspector()) CopyPicked();
            if (Tool(x+82,actions+34,w-172,"粘贴到光标",false,clipBuffer.Length > 0)) PastePicked();
            if (Tool(x+w-84,actions+34,84,"删除")) DeleteClip();
            if (panel.height > 460)
                Label("拖动数值标签 · Shift 微调 · Ctrl 取整",x,actions+72,w,26,14,ModernUi.TextDim);
        }

        static readonly Dictionary<string,string> Descriptions = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
        {
            ["cam3d"]="启用透视相机", ["camx"]="相机水平移动", ["camy"]="相机垂直移动", ["camz"]="相机深度移动",
            ["camrotx"]="相机 X 轴旋转", ["camroty"]="相机 Y 轴旋转", ["camrotz"]="相机 Z 轴旋转",
            ["camzoom"]="相机缩放", ["camfov"]="相机视野角度", ["fieldrot"]="轨道旋转",
            ["fx_invert"]="画面反色", ["velocity"]="音符速度", ["fx_glow"]="发光"
        };
        int choice;
        readonly List<string> recent = new List<string>();

        void OpenPalette()
        {
            if (!CommitInspector()) return;
            palette = focusSearch = true;
            searchGmk = "";
            lastSearch = null;
            choice = libraryRow = 0;
            GUI.FocusControl(null);
        }

        void ClosePalette(string name = null)
        {
            palette = false;
            GUI.FocusControl(null);
            if (string.IsNullOrWhiteSpace(name)) return;
            NewClip(name,Quantize(CursorBeat));
            recent.Remove(name);
            recent.Insert(0,name);
            if (recent.Count > 8) recent.RemoveAt(8);
            if (focus == GimmickFocus.Preview) focus = GimmickFocus.Normal;
        }

        void DrawPalette()
        {
            var e = Event.current;
            float x = (layout.Width-500)/2, y = (layout.Height-468)/2;
            var panel = ui.At(x,y,500,468);
            ui.PanelRect(ui.At(0,0,layout.Width,layout.Height),new Color(0,0,0,.63f));
            ui.PanelRect(panel,ModernUi.PanelRaised,ModernUi.Line);
            if (e.type == EventType.MouseDown && !panel.Contains(e.mousePosition))
            {
                e.Use();
                ClosePalette();
                return;
            }
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Tab)
                { e.Use(); ClosePalette(); return; }
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    e.Use();
                    ClosePalette(choice < matchesGmk.Length ? matchesGmk[choice] : searchGmk.Trim());
                    return;
                }
                if (e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow)
                {
                    choice = Mathf.Clamp(choice+(e.keyCode == KeyCode.UpArrow ? -1 : 1),0,Math.Max(0,matchesGmk.Length-1));
                    libraryRow = Mathf.Clamp(libraryRow,choice-LibraryRows+1,choice);
                    e.Use();
                }
            }
            Label($"添加到第 {CursorBeat:F3} 拍",x+14,y+8,290,28,16,ModernUi.Cyan);
            Label("方向键选择 · Enter 添加 · Esc 关闭",x+251,y+8,240,28,13,ModernUi.TextDim);
            var input = ui.At(x+14,y+44,472,34);
            ui.PanelRect(input,ModernUi.Background,ModernUi.Cyan);
            GUI.SetNextControlName("GMK.Search");
            searchGmk = GUI.TextField(input,searchGmk,CompactField());
            if (focusSearch) { GUI.FocusControl("GMK.Search"); focusSearch = false; }
            if (lastSearch != searchGmk || libraryVersion != Gimmicks.Revision)
            {
                string query = searchGmk.Trim();
                libraryVersion = Gimmicks.Revision;
                lastSearch = searchGmk;
                choice = libraryRow = 0;
                matchesGmk = recent.Concat(ModDefaults.Names.Concat(ProxyNames)
                    .Concat(Gimmicks.Tracks.Select(t=>t.Name)).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(n=>n.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
                        Descriptions.TryGetValue(n,out string d) && d.Contains(query))
                    .OrderByDescending(n=>n.Equals(query,StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(n=>n.StartsWith(query,StringComparison.OrdinalIgnoreCase)).ToArray();
            }
            if (e.type == EventType.ScrollWheel)
            {
                libraryRow = Mathf.Clamp(libraryRow+Math.Sign(e.delta.y)*3,0,Math.Max(0,matchesGmk.Length-LibraryRows));
                choice = libraryRow;
                e.Use();
            }
            for (int i=0;i<LibraryRows && i+libraryRow<matchesGmk.Length;i++)
            {
                int j = i+libraryRow;
                string name = matchesGmk[j];
                string title = Descriptions.TryGetValue(name,out string hint) ? name+"    "+hint : name;
                if (Tool(x+14,y+88+i*33,472,title,j==choice))
                { ClosePalette(name); return; }
            }
            Label($"{matchesGmk.Length} 项  ·  可搜索英文名或常用中文释义",x+14,y+426,310,28,13,ModernUi.TextDim);
            if (Tool(x+322,y+426,164,"按输入名称添加",false,searchGmk.Trim().Length>0))
                ClosePalette(searchGmk.Trim());
        }
    }
}
