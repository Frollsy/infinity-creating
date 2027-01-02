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

        void DrawGmkInspector(Rect panel, Action<double> seek)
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
                Label("Alt 拖片段复制 · [ ] 跳转 · 右键菜单",x,y+132,w,26,15,ModernUi.TextDim);
                Label("轨道 + 添加，Shift 复用前一条，右键选模板",x,y+160,w,26,15,ModernUi.TextDim);
                if (Tool(x,y+206,w,"+  搜索参数    Tab")) OpenPalette();
                return;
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
            if (Tool(x+w-76,y,35,"‹")) JumpEvent(seek,-1);
            if (Tool(x+w-35,y,35,"›")) JumpEvent(seek,1);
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
            InputField(5,"参数",x,y+34,w-108,46);
            if (Tool(x+w-102,y+34,48,"颜色")) OpenAdvanced(Advanced.Color);
            if (Tool(x+w-50,y+34,50,"运算")) OpenAdvanced(Advanced.Math);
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
            ["bgparticles200"]="旧版背景粒子 0 曲绘 / 1 原色", ["uimode"]="界面 0 现代 / 1 旧版 2.0.0", ["changeskin"]="音符皮肤 0 到 4，4 旧版 2.0.0",
            ["fx_crt"]="CRT 开关 ≥1 开启",
            ["fx_crt_tube"]="CRT 屏幕弧度",
            ["fx_crt_scanline"]="CRT 扫描线 0 到 1",
            ["fx_crt_noise"]="CRT 噪点 正混入 / 负乘暗",
            ["fx_crt_chromatic"]="CRT 色散",
            ["fx_crt_distortion"]="CRT 横向扭曲",
            ["fx_crt_bleeding"]="CRT 色渗",
            ["fx_crt_sharpness"]="CRT 负柔化 / 正锐化",
            ["fx_crt_dirt"]="CRT 脏屏",
            ["fx_inv"]="连续反色 强度 0 原色 / 1 反色", ["fx_invert"]="画面反色", ["velocity"]="音符速度", ["fx_glow"]="发光 辉光", ["wflash"]="白闪 闪白", ["static"]="雪花屏 噪点",
            ["cover1"]="全屏遮盖 黑屏", ["cover2"]="轨道外遮盖", ["cover3"]="轨道内遮盖",
            ["uhnoise"]="水平噪声 故障 glitch", ["glitchamp"]="故障强度",
            ["sc_firework"]="烟花", ["sc_firework_color"]="烟花颜色",
            ["pburstleft"]="左侧粒子喷射", ["pburstright"]="右侧粒子喷射", ["pburstspeed"]="粒子速度",
            ["lr_slash"]="左右斩击", ["slash_anycol"]="横向斩击", ["slash_anycol_new"]="多重斩击",
            ["BG_ditortAmount"]="背景扭曲强度", ["BG_ditortScale"]="背景扭曲缩放",
            ["ditortedBG_alp"]="扭曲背景透明度", ["ditortedBG_col_rgb"]="扭曲背景颜色",
            ["scrollspeed"]="流速", ["notealp"]="音符透明度", ["uialpha"]="界面透明度",
            ["sg_endblip"]="闭幕", ["fx_particleglow"]="粒子发光", ["hide_combo"]="隐藏连击"
        };
        // Callback-only names and dynamic families are not listed by the runtime default table.
        static readonly string[] ExtraNames = ("playspeed jumpto_beat jumpto_s enable_hue fx_colorise_col_alpha " +
            "fx_colorise_col_rgb fx_colorise_intensity fx_hue_hue fx_hue_saturation sg_endblip_destroy " +
            "lr_sides_blue lr_sides_red lr_sides_rev_blue lr_sides_rev_red sides recolor scorealph " +
            "apocalypse_sidething astellion_sidething unraveling_sidething df_sideline2 chorus_greenleft_overlay " +
            "BG_blurRadius ditortedBG_col textX textY").Split(' ');
        static readonly string[] LaneFamilies = ("scrollind notealpind boost_timeind xoffsetind yoffsetind " +
            "yoffsetindb xoffsetindb boost_distanceind fieldrotind").Split(' ');
        VscChart catalogChart;
        string[] catalog;
        static string SearchKey(string name) => new string(name.Where(char.IsLetterOrDigit).ToArray())
            .ToLowerInvariant().Replace("distort","ditort");

        public static string[] GimmickCatalog(VscChart chart,IEnumerable<string> existing)
        {
            var names = ModDefaults.Names.Concat(ProxyNames).Concat(Descriptions.Keys).Concat(ExtraNames)
                .Concat(LaneFamilies.SelectMany(f=>Enumerable.Range(0,10).Select(i=>f+i)))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var grouped = chart.Groups.Where(g=>g.Id > 0).SelectMany(g=>
                names.Where(GroupModSuffix.IsSupportedBase).Select(n=>n+"group"+g.Id));
            return names.Concat(grouped).Concat(existing).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static string[] SearchGimmicks(IEnumerable<string> names,string query)
        {
            string key = SearchKey(query);
            return names.Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(n=>(name:n,key:SearchKey(n)))
                .Where(item=>item.key.Contains(key) ||
                    Descriptions.TryGetValue(item.name,out string hint) && SearchKey(hint).Contains(key))
                .OrderByDescending(item=>item.name.Equals(query,StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(item=>item.key==key).ThenByDescending(item=>item.key.StartsWith(key,StringComparison.Ordinal))
                .Select(item=>item.name).ToArray();
        }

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
            if (catalogChart != Document.Chart || libraryVersion != Gimmicks.Revision)
            {
                catalogChart = Document.Chart;
                libraryVersion = Gimmicks.Revision;
                catalog = GimmickCatalog(catalogChart,Gimmicks.Tracks.Select(t=>t.Name));
                lastSearch = null;
            }
            if (lastSearch != searchGmk)
            {
                lastSearch = searchGmk;
                choice = libraryRow = 0;
                matchesGmk = SearchGimmicks(recent.Concat(catalog),searchGmk.Trim());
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
