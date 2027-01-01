using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        bool objectsOpen,creatingObject;
        int objectTop;
        string objectFilter="",objectName="",objectValue="",objectLayer="ICE",removeId,objectMessage,lastObject;
        readonly HashSet<(CanvasLayer,string)> hiddenObjects=new(),frozenObjects=new();
        readonly List<(string id,string group)> objectRows=new();
        readonly HashSet<string> foldedLayers=new();
        CanvasFiles listedAssets;
        CanvasLayer listedLayer;
        int listedCount=-1;
        string listedFilter;

        void ResetObjects()
        {
            foldedLayers.Clear();
            hiddenObjects.Clear();
            frozenObjects.Clear();
            objectsOpen=creatingObject=false;
            objectLayer="ICE";
            listedAssets=null;
            ResetObjectSearch();
        }

        void ResetObjectSearch()
        {
            objectTop=0;
            objectFilter=objectName=objectValue="";
            removeId=objectMessage=lastObject=null;
            creatingObject=false;
        }

        bool IsHidden(string id) => hiddenObjects.Contains((canvasLayer,id));
        bool IsFrozen(string id) => frozenObjects.Contains((canvasLayer,id));
        bool HideCanvasProxy(int index) => canvasLayer==CanvasLayer.Proxy && IsHidden(index.ToString());
        void InvalidateObjectDisplay()
        {
            PreviewComposite?.InvalidateCanvas();
        }

        void SwitchCanvas(CanvasLayer layer)
        {
            canvasLayer=layer;
            canvasId=null;
            ResetViewport();
            ResetObjectSearch();
            InvalidateObjectDisplay();
            if (layer==CanvasLayer.Off) objectsOpen=false;
        }

        void ToggleObjects()
        {
            if (!CommitInspector()) return;
            if (objectsOpen && layout.Inspector.width>0) { objectsOpen=false; return; }
            if (canvasLayer==CanvasLayer.Off) SwitchCanvas(CanvasLayer.Images);
            prefs.inspector=prefs.preview=true;
            focus=GimmickFocus.Normal;
            objectsOpen=true;
            SaveWorkspace();
        }

        void ListObjects(int count)
        {
            var files=Gimmicks.Assets;
            if (listedAssets!=files || listedCount!=count) removeId=null;
            if (listedAssets==files && listedCount==count && listedLayer==canvasLayer && listedFilter==objectFilter) return;
            objectRows.Clear();
            void Add(string id,string group)
            {
                if (objectFilter.Length==0 || id.IndexOf(objectFilter,StringComparison.OrdinalIgnoreCase)>=0 ||
                    group.IndexOf(objectFilter,StringComparison.OrdinalIgnoreCase)>=0) objectRows.Add((id,group));
            }
            if (canvasLayer==CanvasLayer.Images)
            {
                var images=files.Images.Images;
                foreach (var group in images.Reverse().GroupBy(image=>image.Layer))
                {
                    int start=objectRows.Count;
                    foreach (var image in group) Add(image.Id,image.Layer);
                    if (objectRows.Count==start) continue;
                    if (foldedLayers.Contains(group.Key) && objectFilter.Length==0)
                        objectRows.RemoveRange(start,objectRows.Count-start);
                    objectRows.Insert(start,(null,group.Key));
                }
            }
            else if (canvasLayer==CanvasLayer.Text)
            {
                foreach (var t in files.Texts.Tracks) Add(t.Legacy?"":t.Id,t.Legacy?"传统字幕":"字幕");
            }
            else for (int i=0;i<count;i++) Add(i.ToString(),"Proxy");
            if (listedCount!=count && canvasLayer==CanvasLayer.Proxy) lastObject=null;
            listedAssets=files; listedLayer=canvasLayer; listedCount=count; listedFilter=objectFilter;
        }

        void CreateObject(int count)
        {
            string id=objectName.Trim();
            var files=Gimmicks.Assets;
            if (canvasLayer==CanvasLayer.Images)
                Gimmicks.ChangeObjects(files.AddImage(id,objectValue,objectLayer.Trim()));
            else if (canvasLayer==CanvasLayer.Text)
            {
                var next=files.AddText(id,objectValue,CursorBeat);
                var keys=new List<string[]>();
                foreach (string axis in new[]{"x","y"})
                {
                    var name=CanvasChannel(canvasLayer,id,axis);
                    if (!Gimmicks.Tracks.Any(t=>t.Name.Equals(name,StringComparison.OrdinalIgnoreCase)))
                        keys.Add(CanvasKey(CursorBeat,name,-1,axis=="x"?160:90));
                }
                Gimmicks.ChangeObjects(next,Gimmicks.AppendedText(keys,out _));
            }
            else { id=count.ToString(); Gimmicks.AddProxy(count,CursorBeat); }
            ResetObjectSearch();
            hiddenObjects.Remove((canvasLayer,id));
            frozenObjects.Remove((canvasLayer,id));
            if (canvasLayer==CanvasLayer.Images) foldedLayers.Remove(objectLayer.Trim());
            canvasId=id;
            SelectClip(null);
            objectMessage="已创建 "+id+" · Ctrl+Z 撤销";
        }

        void RemoveObject(string id,int count)
        {
            if (IsFrozen(id)) throw new InvalidOperationException("对象已锁定");
            if (canvasLayer==CanvasLayer.Images) Gimmicks.ChangeObjects(Gimmicks.Assets.RemoveImage(id));
            else if (canvasLayer==CanvasLayer.Text) Gimmicks.ChangeObjects(Gimmicks.Assets.RemoveText(id));
            else
            {
                int index=int.Parse(id);
                if (frozenObjects.Any(k=>k.Item1==CanvasLayer.Proxy && int.Parse(k.Item2)>=index))
                    throw new InvalidOperationException("重排会影响已锁定的 Proxy");
                Gimmicks.RemoveProxy(index,count);
                hiddenObjects.RemoveWhere(k=>k.Item1==CanvasLayer.Proxy);
                InvalidateObjectDisplay();
            }
            removeId=canvasId=null;
            SelectClip(null);
            objectMessage="已移除 · Ctrl+Z 撤销";
        }

        void ObjectAction(Action apply)
        {
            try { apply(); }
            catch (Exception ex) { objectMessage=ex.Message; Report(ex.Message); }
        }

        void DrawObjects(Rect panel)
        {
            ui.PanelRect(Area(panel),ModernUi.Panel,ModernUi.Line);
            float x=panel.x+9,y=panel.y+5,w=panel.width-18;
            int count=canvasTimeline?.ProxyCount??0;
            var e=Event.current;
            if (e.type==EventType.KeyDown && GUI.enabled)
            {
                if (e.keyCode==KeyCode.Escape)
                {
                    creatingObject=false;
                    removeId=objectMessage=null;
                    GUI.FocusControl(null);
                    e.Use();
                }
                else if (e.keyCode==KeyCode.Delete && string.IsNullOrEmpty(GUI.GetNameOfFocusedControl()))
                {
                    if (!creatingObject && canvasId!=null && !IsFrozen(canvasId) && !Playing)
                        removeId=canvasId;
                    e.Use();
                }
            }
            bool editable=!Playing && canvasDrag==null && !pendingFields && !display.Filtering &&
                canvasFrameSource==Gimmicks.Text && canvasTimeline!=null;
            for (int i=1;i<=3;i++)
                if (Tool(x+(i-1)*66,y,63,CanvasNames[i],(int)canvasLayer==i)) SwitchCanvas((CanvasLayer)i);
            if (Tool(x+w-92,y,92,"事件属性")) { objectsOpen=false; return; }
            y+=33;
            if (creatingObject)
            {
                Label("新建 "+CanvasNames[(int)canvasLayer],x,y,w,26,16,ModernUi.Cyan);
                y+=30;
                string Field(string name,string value)
                {
                    Label(name,x,y,72,28,14);
                    ui.PanelRect(ui.At(x+74,y,w-74,28),ModernUi.Background,
                        GUI.GetNameOfFocusedControl()=="Object."+name?ModernUi.Cyan:ModernUi.Line);
                    GUI.SetNextControlName("Object."+name);
                    string next=GUI.TextField(ui.At(x+74,y,w-74,28),value,CompactField());
                    y+=33;
                    return next;
                }
                if (canvasLayer==CanvasLayer.Proxy)
                    Label($"新增 Proxy {count}，在播放头写入 pra = 1",x,y,w,30,14);
                else
                {
                    objectName=Field("对象 ID",objectName);
                    objectValue=Field(canvasLayer==CanvasLayer.Images?"图片路径":"字幕内容",objectValue);
                    if (canvasLayer==CanvasLayer.Images) objectLayer=Field("图层",objectLayer);
                }
                y+=32;
                Label(objectMessage??(canvasLayer==CanvasLayer.Images?"曲目相对路径，如 sb/star.png。新层优先级 400。":"保存前只修改编辑草稿。"),x,y,w,26,13,ModernUi.TextDim);
                if (Tool(x,panel.yMax-38,90,"取消")) { creatingObject=false; objectMessage=null; }
                if (Tool(x+w-104,panel.yMax-38,104,"创建",true,editable)) ObjectAction(()=>CreateObject(count));
                return;
            }
            ui.PanelRect(ui.At(x,y,w-157,28),ModernUi.Background,ModernUi.Line);
            GUI.SetNextControlName("Object.Filter");
            string filter=GUI.TextField(ui.At(x,y,w-157,28),objectFilter,CompactField());
            if (filter.Length==0 && GUI.GetNameOfFocusedControl()!="Object.Filter")
                Label("搜索 ID / 图层",x+6,y,w-165,27,13,ModernUi.TextDim);
            if (filter!=objectFilter) { objectFilter=filter; objectTop=0; removeId=null; }
            if (Tool(x+w-153,y,72,"显示全部")) { hiddenObjects.RemoveWhere(k=>k.Item1==canvasLayer); InvalidateObjectDisplay(); }
            if (Tool(x+w-78,y,78,"+ 新建",false,editable)) { creatingObject=true; objectMessage=removeId=null; }
            y+=33;
            ListObjects(count);
            int rows=Math.Max(1,(int)((panel.yMax-y-65)/31));
            if (canvasId!=lastObject)
            {
                lastObject=canvasId;
                int selected=canvasId==null?-1:objectRows.FindIndex(r=>r.id==canvasId);
                if (selected<0 && canvasId!=null && canvasLayer==CanvasLayer.Images)
                {
                    var image=Gimmicks.Assets.Images.Images.FirstOrDefault(i=>i.Id==canvasId);
                    if (image!=null && foldedLayers.Remove(image.Layer))
                    {
                        listedAssets=null;
                        ListObjects(count);
                        selected=objectRows.FindIndex(r=>r.id==canvasId);
                    }
                }
                if (selected>=0 && (selected<objectTop || selected>=objectTop+rows)) objectTop=selected;
                removeId=null;
            }
            if (GUI.enabled && e.type==EventType.ScrollWheel && Area(panel).Contains(e.mousePosition))
            { objectTop+=Math.Sign(e.delta.y)*3; e.Use(); }
            objectTop=Mathf.Clamp(objectTop,0,Math.Max(0,objectRows.Count-rows));
            for (int i=0;i<rows && objectTop+i<objectRows.Count;i++)
            {
                var row=objectRows[objectTop+i];
                string id=row.id;
                bool hidden=IsHidden(id),locked=IsFrozen(id);
                float top=y+31*i;
                if (id==null)
                {
                    var members=Gimmicks.Assets.Images.Images.Where(image=>image.Layer==row.group);
                    bool allHidden=members.All(image=>IsHidden(image.Id));
                    bool allLocked=members.All(image=>IsFrozen(image.Id));
                    string prefix=foldedLayers.Contains(row.group) && objectFilter.Length==0?"+ ":"− ";
                    if (Tool(x,top,w-137,prefix+row.group+"   "+members.Count(),true,objectFilter.Length==0))
                    {
                        if (!foldedLayers.Add(row.group)) foldedLayers.Remove(row.group);
                        listedAssets=null;
                    }
                    if (Tool(x+w-134,top,65,allHidden?"全显":"全隐",allHidden))
                    {
                        foreach (var image in members)
                            if (allHidden) hiddenObjects.Remove((canvasLayer,image.Id));
                            else hiddenObjects.Add((canvasLayer,image.Id));
                    }
                    if (Tool(x+w-66,top,66,allLocked?"全解":"全锁",allLocked))
                    {
                        foreach (var image in members)
                            if (allLocked) frozenObjects.Remove((canvasLayer,image.Id));
                            else frozenObjects.Add((canvasLayer,image.Id));
                        removeId=null;
                    }
                    continue;
                }
                string title=canvasLayer==CanvasLayer.Images?id:row.group+"  /  "+(id==""?"Legacy":id);
                if (Tool(x,top,w-137,title,canvasId==id))
                {
                    canvasId=lastObject=id;
                    removeId=null;
                    int ix=canvasItems.FindIndex(item=>item.id==id);
                    objectMessage=hidden?"画布已隐藏 · "+id:ix<0?"当前帧不可见 · "+id:id;
                    if (ix>=0 && !hidden && LocalCanvas)
                    {
                        var p=layout.Preview;
                        FitCanvas(ui.At(p.x,p.y+34,p.width,p.height-58),ix);
                    }
                }
                if (Tool(x+w-134,top,42,hidden?"显":"隐",hidden))
                {
                    if (hidden) hiddenObjects.Remove((canvasLayer,id)); else hiddenObjects.Add((canvasLayer,id));
                    InvalidateObjectDisplay();
                }
                if (Tool(x+w-89,top,42,locked?"解":"锁",locked))
                {
                    if (locked) frozenObjects.Remove((canvasLayer,id)); else frozenObjects.Add((canvasLayer,id));
                    removeId=null;
                }
                if (Tool(x+w-44,top,44,"删",false,editable&&!locked))
                { canvasId=lastObject=removeId=id; objectMessage=null; }
            }
            y=panel.yMax-63;
            if (removeId!=null)
            {
                Label(canvasLayer==CanvasLayer.Proxy?"移除该编号事件，后续编号前移。脚本引用需核对。":
                    canvasLayer==CanvasLayer.Text?"保存时备份并移除字幕文件，保留 VSM 轨道。":"只移除图片声明，保留图片文件和 VSM 轨道。",x,y,w,26,13,ModernUi.Magenta);
                if (Tool(x,y+28,w-80,"确认移除 "+(removeId==""?"Legacy":removeId),true,editable))
                    ObjectAction(()=>RemoveObject(removeId,count));
                if (Tool(x+w-76,y+28,76,"取消")) removeId=null;
            }
            else
            {
                Label(objectMessage??(editable?"搜索 ID / 图层 · 隐藏和锁定仅作用于画布":"暂停并解除静音、独奏后可增删"),x,y,w,25,13,ModernUi.TextDim);
                Label($"{Math.Min(objectRows.Count,objectTop+1)}–{Math.Min(objectRows.Count,objectTop+rows)} / {objectRows.Count}",x,y+27,w-142,28,14);
                if (Tool(x+w-136,y+28,66,"上页",false,objectTop>0)) objectTop-=rows;
                if (Tool(x+w-67,y+28,67,"下页",false,objectTop+rows<objectRows.Count)) objectTop+=rows;
            }
        }
    }
}
