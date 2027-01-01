using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Clip = InfinityCreating.GimmickDocument.Clip;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        enum Advanced { Closed, Presets, Color, Math }
        Advanced advanced;
        GimmickPresets library;
        GimmickPreset chosen, deleting;
        Clip[] sample;
        string presetName = "", query = "", factor = "1", operand = "1", hex = "FFFFFF";
        string advancedError, loadError;
        bool confirmRgb, fireworkOnly, unknownRgb;
        int page, channel = 4, operation, mathField = 5;
        string LibraryPath => Path.Combine(Path.GetDirectoryName(workspacePath),"gmk-presets.json");

        void Choose(GimmickPreset entry)
        {
            chosen = entry;
            sample = entry?.Read();
            deleting = null;
        }

        void OpenAdvanced(Advanced tab)
        {
            if (!CommitInspector()) return;
            advanced = tab;
            advancedError = loadError = null;
            GUI.FocusControl(null);
            presetName = picked.Count==1 ? selectedClip.Name : "";
            query = "";
            page = 0;
            factor = "1";
            Choose(null);
            try
            {
                library = GimmickPresets.Load(LibraryPath);
                Choose(library.items.FirstOrDefault());
            }
            catch (Exception ex) { library = null; loadError = "预设读取失败，已禁止覆盖 · "+ex.Message; }
            fireworkOnly = picked.Count>0 && picked.All(c=>Play.FireworkGimmick.IsColorEvent(c.Name));
            SetChannel(4);
        }

        void CloseAdvanced()
        {
            advanced = Advanced.Closed;
            GUI.FocusControl(null);
        }

        void AdvancedAction(Action run)
        {
            try { advancedError = null; run(); }
            catch (Exception ex) { advancedError = ex.Message; }
        }

        string AdvancedField(string id,string text,float x,float y,float w,int length=32)
        {
            var r = ui.At(x,y,w,28);
            ui.PanelRect(r,ModernUi.Background,GUI.GetNameOfFocusedControl()==id ? ModernUi.Cyan : ModernUi.Line);
            GUI.SetNextControlName(id);
            return GUI.TextField(r,text,length,CompactField());
        }

        void DrawAdvanced()
        {
            var e = Event.current;
            float x=(layout.Width-640)/2, y=(layout.Height-456)/2;
            var box=ui.At(x,y,640,456);
            ui.PanelRect(ui.At(0,0,layout.Width,layout.Height),new Color(0,0,0,.6f));
            ui.PanelRect(box,ModernUi.PanelRaised,ModernUi.Line);
            if ((e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape) ||
                (e.type==EventType.MouseDown && !box.Contains(e.mousePosition)))
            { e.Use(); CloseAdvanced(); return; }
            if (Tool(x+586,y+12,38,"×")) { CloseAdvanced(); return; }
            x+=16; y+=12;
            void Tab(Advanced tab,string title,int offset)
            {
                if (!Tool(x+offset,y,128,title,advanced==tab)) return;
                advanced=tab; deleting=null; advancedError=null;
            }
            Tab(Advanced.Presets,"模板与组合",0);
            Tab(Advanced.Color,"颜色选择器",134);
            Tab(Advanced.Math,"批量运算",268);
            Label($"选中 {picked.Count} 条",x+416,y,142,28,15,ModernUi.TextDim);
            if (advanced==Advanced.Presets) DrawLibrary(x,y+46);
            else if (selectedClip==null) Label("请先选择要编辑的事件",x,y+70,600,28,16);
            else if (advanced==Advanced.Color) DrawColorTools(x,y+46);
            else DrawMathTools(x,y+46);
            if (advancedError!=null) Label(advancedError,x,y+402,608,30,14,ModernUi.Magenta);
        }

        void DrawLibrary(float x,float y)
        {
            if (library==null) { Label(loadError,x,y,600,32,15,ModernUi.Magenta); return; }
            Label("名称",x,y,44,28,15);
            presetName=AdvancedField("preset.name",presetName,x+48,y,360,24);
            if (Tool(x+416,y,192,picked.Count>1 ? "保存选区为组合" : "保存所选为模板",false,picked.Count>0))
                AdvancedAction(()=>
                {
                    var p=GimmickPreset.Capture(presetName,picked);
                    library.Store(LibraryPath,p);
                    query=""; page=0; Choose(p);
                });
            Label("搜索",x,y+42,44,28,15);
            string filter=AdvancedField("preset.query",query,x+48,y+42,218);
            if (filter!=query) { query=filter; page=0; }
            var hits=library.items.Where(p=>p.name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
                p.rows.Any(row=>row.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
            int pages=Math.Max(1,(hits.Count+6)/7);
            page=Math.Min(page,pages-1);
            if (!hits.Contains(chosen)) Choose(hits.FirstOrDefault());
            for(int i=0;i<7 && page*7+i<hits.Count;i++)
            {
                var p=hits[page*7+i];
                string title=p.name.Length>14 ? p.name.Substring(0,13)+"…" : p.name;
                if (Tool(x,y+80+i*33,266,$"{title}  ·  {p.rows.Length} 条",p==chosen)) Choose(p);
            }
            if (Tool(x,y+316,52,"‹",false,page>0)) page--;
            Label($"{page+1} / {pages}   共 {hits.Count} 项",x+64,y+316,144,28,14);
            if (Tool(x+214,y+316,52,"›",false,page+1<pages)) page++;
            x+=288;
            if (chosen==null)
            {
                Label(library.items.Count==0 ? "单选存模板，多选存组合" : "没有匹配的预设",x,y+50,320,28,16);
                Label("预设保存在本机，可跨谱面复用",x,y+86,320,28,14,ModernUi.TextDim);
                return;
            }
            Label(chosen.name,x,y+42,320,28,16,ModernUi.Cyan);
            Label($"{sample.Length} 条  ·  跨度 {sample.Max(c=>c.Last):0.####} 拍",x,y+73,320,26,15);
            for(int i=0;i<Math.Min(4,sample.Length);i++)
            {
                var c=sample[i];
                Label($"+{c.Beat:0.###}   {c.Name}   {c.Fields[3]} → {c.Fields[4]}",x,y+101+i*24,320,23,14,ModernUi.TextDim);
            }
            Label("时间倍率",x,y+206,84,28,15);
            factor=AdvancedField("preset.scale",factor,x+86,y+206,88);
            if (Tool(x+182,y+206,42,"½")) factor="0.5";
            if (Tool(x+230,y+206,42,"1")) factor="1";
            if (Tool(x+278,y+206,42,"2")) factor="2";
            if (Tool(x,y+246,320,"插入到播放头",true))
            {
                AdvancedAction(()=>
                {
                    if (!ChartDocument.TryNumber(factor,out double scale)) throw new FormatException("请输入时间倍率");
                    SelectMany(Gimmicks.Append(chosen.Insert(Quantize(CursorBeat),scale)));
                    RevealPicked();
                    CloseAdvanced();
                    Report($"已插入 {picked.Count} 条 · Ctrl+Z 撤销");
                });
                return;
            }
            if (Tool(x,y+281,320,"仅套用参数到同名选区",false,sample.Length==1 && picked.Count>0))
                AdvancedAction(()=>{ ApplyBatch(c=>GimmickPreset.Parameters(sample[0],c),false); CloseAdvanced(); });
            if (Tool(x,y+316,320,deleting==chosen ? "确认删除该预设" : "删除预设"))
            {
                if (deleting!=chosen) deleting=chosen;
                else AdvancedAction(()=>{ library.Store(LibraryPath,null,chosen); Choose(null); });
            }
        }

        void SetChannel(int index)
        {
            channel=index;
            confirmRgb=false;
            unknownRgb=picked.Any(c=>!c.Name.EndsWith("_rgb",StringComparison.OrdinalIgnoreCase) &&
                !Play.FireworkGimmick.IsColorEvent(c.Name) && !(index==4 && Play.SlashGimmick.IsColorEvent(c.Name)));
            hex=selectedClip!=null && ChartDocument.TryNumber(selectedClip.Fields[index],out double n)
                && n>=0 && n<=0xffffff && n!=VsmTimeline.OriginalFrom ? ((int)Math.Round(n)).ToString("X6") : "FFFFFF";
        }

        public static bool ParseRgb(string text,out int rgb)
        {
            text=text.Trim();
            if (text.StartsWith("#")) text=text.Substring(1);
            rgb=0;
            return text.Length==6 && int.TryParse(text,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out rgb);
        }

        static readonly int[] Swatches = { 0xffffff,0xc0c0c0,0x808080,0,0xff3355,0xff8833,0xffdd44,0x43dd77,
            0x00ffcc,0x36dfff,0x3388ff,0x6644ff,0xaa66ff,0xff44aa,0xffaacc,0xbbeeff };

        void DrawColorTools(float x,float y)
        {
            if (Tool(x,y,104,fireworkOnly ? "升空 From" : "From",channel==3)) SetChannel(3);
            if (Tool(x+110,y,104,fireworkOnly ? "爆炸 To" : "To",channel==4)) SetChannel(4);
            Label("HEX",x+254,y,50,28,15);
            hex=AdvancedField("preset.hex",hex,x+304,y,142,7);
            bool valid=ParseRgb(hex,out int rgb);
            int next=0;
            for(int i=0;i<3;i++)
            {
                float top=y+58+i*43;
                int shift=16-i*8;
                int n=(rgb>>shift)&255;
                Label("RGB"[i].ToString(),x,top,30,28,16);
                int v=Mathf.RoundToInt(GUI.HorizontalSlider(ui.At(x+36,top+6,320,20),n,0,255));
                Label(v.ToString(),x+374,top,54,28,15);
                next|=v<<shift;
            }
            if (next!=rgb) { rgb=next; valid=true; hex=rgb.ToString("X6"); }
            ui.PanelRect(ui.At(x+448,y+50,160,120),Play.GimmickColorise.TintColor(rgb,1),ModernUi.Line);
            Label(valid ? rgb.ToString() : "请输入 RRGGBB",x+458,y,150,28,14,ModernUi.Cyan);
            for(int i=0;i<Swatches.Length;i++)
            {
                var r=ui.At(x+i*38,y+202,34,32);
                ui.PanelRect(r,Play.GimmickColorise.TintColor(Swatches[i],1),ModernUi.Line);
                if (GUI.Button(r,GUIContent.none,GUIStyle.none)) hex=Swatches[i].ToString("X6");
            }
            Label("按 0xRRGGBB 转十进制写入。透明度需单独编辑。",x,y+250,608,28,15);
            Label(unknownRgb ? "选区包含未识别为 RGB 的字段。请确认不会覆盖位置、数量等普通数值。" :
                "色值会应用到所有选中事件。斩击颜色回调读取 To。",x,y+278,608,26,14,unknownRgb ? ModernUi.Magenta : ModernUi.TextDim);
            string caption = confirmRgb ? "确认将数值写入整个选区" :
                $"将颜色写入 {picked.Count} 条事件的 "+(channel==3?"From":"To");
            if (!Tool(x,y+316,608,caption,true,valid)) return;
            if (unknownRgb && !confirmRgb) { confirmRgb=true; return; }
            AdvancedAction(()=>
                {
                if (rgb==VsmTimeline.OriginalFrom) throw new FormatException("此颜色与 VSM 继承值冲突，请微调一个通道");
                ApplyBatch(c=>{ var f=(string[])c.Fields.Clone(); f[channel]=rgb.ToString(); return f; },false);
                CloseAdvanced();
            });
        }

        static readonly string[] MathLabels = { "时间轴","时长","","From","To","起止值" };
        void DrawMathTools(float x,float y)
        {
            int col=0;
            for(int i=0;i<MathLabels.Length;i++)
            {
                if(i==2) continue;
                if(Tool(x+col++*122,y,116,MathLabels[i],mathField==i)) mathField=i;
            }
            for(int i=0;i<4;i++)
                if(Tool(x+76*i,y+52,70,"+−×÷"[i].ToString(),operation==i)) operation=i;
            operand=AdvancedField("preset.operand",operand,x+316,y+52,292);
            Label(mathField==0 ? "加减整体平移。乘除以选区最早起拍为中心，连同时长、循环间隔一起缩放。" :
                "逐条运算，保留继承值 _ 。修改时长不会改变循环间隔。",x,y+106,608,28,14,ModernUi.TextDim);
            if (!ChartDocument.TryNumber(operand,out double value))
            { Label("请输入有限数值",x,y+164,608,28,16,ModernUi.Magenta); return; }
            double anchor=picked.Min(c=>c.Beat);
            string[] Transform(Clip c)=>GimmickPreset.Compute(c,mathField,operation,value,anchor);
            try
            {
                int row=0;
                foreach(var c in picked.Take(4))
                {
                    string[] result=Transform(c);
                    string Summary(string[] f)=>mathField==0 ? f[0]+"  /  "+f[1] :
                        mathField==5 ? f[3]+" , "+f[4] : f[mathField];
                    Label($"{c.Name}   {Summary(c.Fields)}    →    {Summary(result)}",x,y+158+row++*32,608,30,15,ModernUi.Cyan);
                }
            }
            catch(FormatException ex) { Label(ex.Message,x,y+288,608,24,14,ModernUi.Magenta); return; }
            if(Tool(x,y+316,608,$"应用到 {picked.Count} 条事件    ·    Ctrl+Z 整组撤销",true))
                AdvancedAction(()=>{ ApplyBatch(Transform,true); CloseAdvanced(); });
        }
    }
}
