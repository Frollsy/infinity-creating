using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        public enum CanvasLayer { Off, Images, Text, Proxy }
        enum Gesture { Move, Rotate, Scale }
        static readonly string[] CanvasNames = { "预览", "图片", "文字", "Proxy" };
        CanvasLayer canvasLayer;
        bool LocalCanvas => canvasLayer==CanvasLayer.Images || canvasLayer==CanvasLayer.Text;
        float canvasZoom=1;
        Vector2 canvasPan;
        int panControl;

        internal static void DrawCanvasSprite(Sprite sprite,Rect box,Color tint)
        {
            if (sprite==null) return;
            var tex=sprite.texture;
            var r=sprite.rect;
            var old=GUI.color;
            GUI.color=tint;
            GUI.DrawTextureWithTexCoords(box,tex,new Rect(r.x/tex.width,r.y/tex.height,
                r.width/tex.width,r.height/tex.height));
            GUI.color=old;
        }

        RenderTexture imageCanvas;
        Material canvasMaterial;

        void ReleaseImageCanvas()
        {
            if (imageCanvas!=null)
            {
                imageCanvas.Release();
                UnityEngine.Object.Destroy(imageCanvas);
                imageCanvas=null;
            }
            if (canvasMaterial!=null) UnityEngine.Object.Destroy(canvasMaterial);
            canvasMaterial=null;
        }

        // IMGUI clips in the untransformed GUI space. Rasterize transformed quads into
        // the viewport instead, so even a one-pixel sprite scaled to fill the stage is safe.
        void DrawImageCanvas(Rect clip,Vector2 origin,float scale)
        {
            int w=Mathf.Max(1,Mathf.RoundToInt(clip.width)), h=Mathf.Max(1,Mathf.RoundToInt(clip.height));
            if (imageCanvas==null || imageCanvas.width!=w || imageCanvas.height!=h)
            {
                ReleaseImageCanvas();
                imageCanvas=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32)
                    { name="ICE image canvas",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
                canvasMaterial=new Material(Shader.Find("Sprites/Default")) { name="ICE canvas sprites" };
            }
            if (!imageCanvas.IsCreated()) imageCanvas.Create();
            var previous=RenderTexture.active;
            GL.PushMatrix();
            try
            {
                RenderTexture.active=imageCanvas;
                GL.Clear(false,true,ModernUi.Background);
                GL.LoadPixelMatrix(0,clip.width,clip.height,0);
                canvasMaterial.mainTexture=Texture2D.whiteTexture;
                canvasMaterial.SetPass(0);
                GL.Begin(GL.QUADS);
                void Fill(float x,float y,float width,float height,Color color)
                {
                    GL.Color(color);
                    GL.Vertex3(x,y,0); GL.Vertex3(x+width,y,0);
                    GL.Vertex3(x+width,y+height,0); GL.Vertex3(x,y+height,0);
                }
                Fill(origin.x,origin.y,320*scale,180*scale,ModernUi.Panel);
                for (int x=0;x<=320;x+=20)
                    Fill(origin.x+x*scale,origin.y,1,180*scale,x==0||x==320?ModernUi.TextDim:ModernUi.Line);
                for (int y=10;y<180;y+=20)
                    Fill(origin.x,origin.y+y*scale,320*scale,1,ModernUi.Line);
                GL.End();
                for (int i=0;i<canvasItems.Count;i++)
                {
                    var item=canvasItems[i];
                    Rect box=item.box;
                    Vector2 a=origin+item.Point(box.xMin,box.yMin)*scale;
                    Vector2 b=origin+item.Point(box.xMax,box.yMin)*scale;
                    Vector2 c=origin+item.Point(box.xMax,box.yMax)*scale;
                    Vector2 d=origin+item.Point(box.xMin,box.yMax)*scale;
                    if (!float.IsFinite(a.x+a.y+b.x+b.y+c.x+c.y+d.x+d.y)) continue;
                    var sprite=canvasImages.CanvasSprite(item.slot);
                    if (sprite==null) continue;
                    var tex=sprite.texture;
                    var r=sprite.rect;
                    var s=canvasImages.CanvasImage(item.slot);
                    canvasMaterial.mainTexture=tex;
                    canvasMaterial.SetPass(0);
                    GL.Begin(GL.QUADS);
                    GL.Color(new Color(s.Red/255f,s.Green/255f,s.Blue/255f,Mathf.Clamp01((float)s.Alpha)));
                    GL.TexCoord2(r.xMin/tex.width,r.yMax/tex.height); GL.Vertex3(a.x,a.y,0);
                    GL.TexCoord2(r.xMax/tex.width,r.yMax/tex.height); GL.Vertex3(b.x,b.y,0);
                    GL.TexCoord2(r.xMax/tex.width,r.yMin/tex.height); GL.Vertex3(c.x,c.y,0);
                    GL.TexCoord2(r.xMin/tex.width,r.yMin/tex.height); GL.Vertex3(d.x,d.y,0);
                    GL.End();
                }
            }
            finally
            {
                RenderTexture.active=previous;
                GL.PopMatrix();
            }
            GUI.DrawTexture(new Rect(Vector2.zero,clip.size),imageCanvas,ScaleMode.StretchToFill,false);
        }

        void DrawLocalObjects(Rect clip,Vector2 origin,float scale)
        {
            var old=GUI.matrix;
            var basis=old*Matrix4x4.Translate(clip.position+origin)*Matrix4x4.Scale(new Vector3(scale,scale,1));
            try
            {
                for (int i=0;i<canvasItems.Count;i++)
                {
                    var item=canvasItems[i];
                    if (!float.IsFinite(item.matrix.determinant) || Mathf.Abs(item.matrix.determinant)<1e-10f) continue;
                    GUI.matrix=basis*item.matrix*Matrix4x4.Translate(-clip.center);
                    canvasTexts.DrawCanvasText(item.slot,ui,clip.size*.5f);
                }
            }
            finally { GUI.matrix=old; }
        }

        void ResetViewport()
        {
            canvasZoom=1;
            canvasPan=Vector2.zero;
            panControl=0;
        }

        // Fit transformed corners, including artwork intentionally placed outside the stage.
        void FitCanvas(Rect clip,int selected)
        {
            Vector2 min=Vector2.positiveInfinity,max=Vector2.negativeInfinity;
            void Include(Vector2 point)
            {
                if (!float.IsFinite(point.x+point.y)) return;
                min=Vector2.Min(min,point);
                max=Vector2.Max(max,point);
            }
            for (int i=0;i<canvasItems.Count;i++)
            {
                if (selected>=0 && i!=selected) continue;
                var item=canvasItems[i];
                if (canvasLayer==CanvasLayer.Images && canvasImages.CanvasSprite(item.slot)==null) continue;
                Rect b=item.box;
                Include(item.Point(b.xMin,b.yMin));
                Include(item.Point(b.xMax,b.yMin));
                Include(item.Point(b.xMax,b.yMax));
                Include(item.Point(b.xMin,b.yMax));
            }
            if (!float.IsFinite(min.x+min.y+max.x+max.y)) return;
            var size=max-min;
            float fit=Mathf.Min(clip.width/320,clip.height/180);
            float scale=Mathf.Min(clip.width/Mathf.Max(.01f,size.x),clip.height/Mathf.Max(.01f,size.y));
            canvasZoom=Mathf.Clamp(.9f*scale/fit,.001f,8);
            canvasPan=(new Vector2(160,90)-(min+max)*.5f)*canvasZoom;
        }

        Rect LocalViewport(Rect clip,int control)
        {
            float fit=Mathf.Min(clip.width/320,clip.height/180);
            var e=Event.current;
            if (panControl!=0 && (GUIUtility.hotControl!=panControl || e.type==EventType.Ignore ||
                e.type==EventType.MouseUp || (e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape)))
            {
                if (GUIUtility.hotControl==panControl) GUIUtility.hotControl=0;
                panControl=0;
                if (e.type!=EventType.Ignore) e.Use();
            }
            if (panControl!=0 && e.type==EventType.MouseDrag)
            {
                canvasPan+=e.delta/fit;
                e.Use();
            }
            if (GUI.enabled && GUIUtility.hotControl==0 && clip.Contains(e.mousePosition))
            {
                if (e.type==EventType.ScrollWheel && e.control)
                {
                    float z=Mathf.Clamp(canvasZoom*Mathf.Pow(1.12f,-e.delta.y),.001f,8);
                    Vector2 pointer=(e.mousePosition-clip.center)/fit;
                    canvasPan=pointer-(pointer-canvasPan)*(z/canvasZoom);
                    canvasZoom=z;
                    e.Use();
                }
                else if (e.type==EventType.MouseDown && e.button==2)
                {
                    if (e.clickCount>=2) ResetViewport();
                    else GUIUtility.hotControl=panControl=control;
                    e.Use();
                }
            }
            Vector2 size=new Vector2(320,180)*(fit*canvasZoom);
            return new Rect(clip.center+canvasPan*fit-size*.5f,size);
        }

        GimmickImageView canvasImages;
        TextLayer canvasTexts;
        VsmTimeline canvasTimeline;
        double canvasTime;
        string canvasFrameSource, canvasSource, canvasId;
        readonly List<CanvasItem> canvasItems = new();
        CanvasDrag canvasDrag;

        struct CanvasItem
        {
            public string id;
            public int proxy,slot;
            public Matrix4x4 matrix;
            public Rect box;
            public Vector2 pivot;
            public float depth;
            public Vector2 Point(float x,float y) => matrix.MultiplyPoint(new Vector3(x,y));
            public bool Hit(Vector2 p)
            {
                if ((p-pivot).sqrMagnitude < 9) return true;
                if (Mathf.Abs(matrix.determinant)<1e-8f) return false;
                var local = matrix.inverse.MultiplyPoint(p);
                return box.Contains(local) && (Point(local.x,local.y)-p).sqrMagnitude < .1f;
            }
        }

        sealed class CanvasDrag
        {
            public CanvasItem item;
            public Gesture gesture;
            public Vector2 start;
            public Rect area;
            public double beat, time, x, y, angle, sx, sy, direction;
            public float lastAngle, rotation;
            public bool nearPivot;
            public string original;
            public string[][] rows;
            public int control;
        }

        internal void SetCanvasFrame(GimmickImageView images, TextLayer texts,VsmTimeline timeline,double ms,string source)
        {
            canvasImages=images;
            canvasTexts=texts;
            canvasTimeline=timeline;
            canvasTime=ms;
            canvasFrameSource=source;
            if (timeline == null) { CancelCanvas(); ReleaseImageCanvas(); }
        }

        void ResetCanvas()
        {
            ResetObjects();
            SetCanvasFrame(null,null,null,0,null);
            ResetViewport();
            canvasLayer=CanvasLayer.Off;
            canvasId=null;
            canvasItems.Clear();
        }

        void CancelCanvas()
        {
            if (panControl!=0 && Event.current!=null && GUIUtility.hotControl==panControl) GUIUtility.hotControl=0;
            panControl=0;
            if (canvasDrag != null && Event.current != null && GUIUtility.hotControl == canvasDrag.control)
                GUIUtility.hotControl=0;
            canvasDrag=null;
            canvasSource=null;
        }

        void GatherCanvas()
        {
            canvasItems.Clear();
            if (canvasTimeline == null) return;
            if (canvasLayer == CanvasLayer.Images)
            {
                for (int i=0;i<canvasImages.CanvasCount;i++)
                {
                    var s=canvasImages.CanvasImage(i);
                    if (IsHidden(s.Image.Id)) continue;
                    var m=GimmickImageView.ShearMatrix(s);
                    var pivot=new Vector2((float)s.X,(float)s.Y);
                    var matrix=Matrix4x4.Translate(pivot);
                    matrix.m00=m.x; matrix.m01=-m.y;
                    matrix.m10=-m.z; matrix.m11=m.w;
                    float w=(float)s.FramePixelWidth,h=(float)s.FramePixelHeight;
                    canvasItems.Add(new CanvasItem { id=s.Image.Id,slot=i, proxy=-1, matrix=matrix,
                        box=new Rect(-w/2,-h/2,w,h),pivot=pivot,depth=1 });
                }
            }
            else if (canvasLayer == CanvasLayer.Text)
            {
                for (int i=0;i<canvasTexts.CanvasCount;i++)
                {
                    var s=canvasTexts.CanvasText(i,out var box);
                    if (IsHidden(s.Legacy?"":s.Id)) continue;
                    var pivot=new Vector2((float)s.X,(float)s.Y);
                    var matrix=Matrix4x4.TRS(pivot,Quaternion.Euler(0,0,(float)s.RotationDeg),
                        new Vector3((float)s.Scale,(float)s.Scale,1));
                    canvasItems.Add(new CanvasItem { id=s.Legacy ? "" : s.Id,slot=i,proxy=-1,
                        matrix=matrix,box=box,pivot=pivot,depth=1 });
                }
            }
            else if (canvasLayer == CanvasLayer.Proxy && PreviewComposite != null)
            {
                for (int i=PreviewComposite.Count-1;i>=0;i--)
                {
                    if (HideCanvasProxy(i)) continue;
                    var t=PreviewComposite.Transform(i);
                    var c=PreviewComposite.Crop(i);
                    var matrix=ProxyCompositeView.DepthMatrix(t.Depth)*ProxyCompositeView.ComposeAffineMatrix(t);
                    canvasItems.Add(new CanvasItem { id=i.ToString(),proxy=i,matrix=matrix,
                        pivot=matrix.MultiplyPoint(new Vector3(47,82)),depth=(float)ProxyStage.DepthScale(t.Depth),
                        box=new Rect(c.DestinationLeft(113-t.WaveAmpX),c.Top,c.AbsWidth,c.Height) });
                }
            }
        }

        // A drag changes the primary channel only. Additional offsets and time-driven terms stay intact.
        public static string CanvasChannel(CanvasLayer kind,string id,string axis)
        {
            if (kind==CanvasLayer.Proxy) return axis switch { "rot"=>"prrz", "scale"=>"przm", _=>"pr"+axis };
            if (kind==CanvasLayer.Images) return "img"+axis+"_"+id;
            return "text"+(axis=="x" ? "X" : axis=="y" ? "Y" : axis)+(id.Length==0 ? "" : "_"+id);
        }

        string Channel(CanvasItem item,string axis) => CanvasChannel(canvasLayer,item.id,axis);

        public static string[] CanvasKey(double beat,string name,int proxy,double value)
        {
            if (!double.IsFinite(value+beat)) throw new FormatException("画布数值无效");
            string n=ChartDocument.Number(Math.Round(value,5));
            return new[] {ChartDocument.Number(beat),"0","linear",n,n,name,proxy.ToString()};
        }

        static Vector2 World(Rect area,Vector2 pointer) => (pointer-area.position)*(320f/area.width);
        static float PointerAngle(Vector2 v) => Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;

        void BeginCanvas(CanvasItem item,Gesture gesture,Rect area,Vector2 p,int control)
        {
            if (IsFrozen(item.id)) { Report("画布对象已锁定 · "+item.id); return; }
            if (Playing || pendingFields || canvasTime!=Cursor || canvasFrameSource!=Gimmicks.Text || display.Filtering)
            {
                Report("请暂停、应用属性并解除静音和独奏，等预览同步后再拖动");
                return;
            }
            double Read(string axis,double fallback)
            {
                string key=Channel(item,axis);
                return item.proxy<0 ? canvasTimeline.ValueAt(key,Cursor,fallback)
                    : canvasTimeline.ProxyValueAt(key,Cursor,fallback,item.proxy);
            }
            bool image=canvasLayer==CanvasLayer.Images;
            bool centered=image || (canvasLayer==CanvasLayer.Text && item.id=="");
            canvasDrag=new CanvasDrag { item=item,gesture=gesture,area=area,start=p,
                beat=CursorBeat,time=Cursor,original=Gimmicks.Text,control=control,
                x=Read("x",centered?160:0),y=Read("y",centered?90:0),angle=Read("rot",0),
                sx=Read(image?"scalex":"scale",1),sy=image?Read("scaley",1):1,
                direction=item.proxy<0?1:canvasTimeline.ValueAt("rotdir",Cursor,1),
                nearPivot=(p-item.pivot).magnitude*area.width/320 < 12*ui.Scale,
                lastAngle=PointerAngle(p-item.pivot) };
            GUI.FocusControl(null);
            GUIUtility.hotControl=control;
        }

        void UpdateCanvas(CanvasDrag d,Vector2 p,bool snap)
        {
            string[] Key(string axis,double value)
            {
                string name=Channel(d.item,axis);
                if (Gimmicks.Locked(name,d.item.proxy)) throw new InvalidOperationException("轨道已锁定 · "+name);
                return CanvasKey(d.beat,name,d.item.proxy,value);
            }
            Vector2 diff=(p-d.start)/d.item.depth;
            if (d.gesture==Gesture.Move)
            {
                if (snap) diff=new Vector2(Mathf.Round(diff.x),Mathf.Round(diff.y));
                d.rows=new[]{Key("x",d.x+diff.x),Key("y",d.y+diff.y)};
            }
            else if (d.gesture==Gesture.Rotate)
            {
                float a=PointerAngle(p-d.item.pivot);
                if (d.nearPivot) d.rotation=(p.x-d.start.x)*d.area.width/(320*ui.Scale);
                else d.rotation+=Mathf.DeltaAngle(d.lastAngle,a);
                d.lastAngle=a;
                if (Math.Abs(d.direction)<1e-6) throw new InvalidOperationException("rotdir 为 0，无法旋转");
                double angle=d.angle+d.rotation/d.direction;
                d.rows=new[]{Key("rot",snap?Math.Round(angle/15)*15:angle)};
            }
            else
            {
                // A radial ratio near the pivot would turn a tiny mouse motion into a huge zoom.
                float ratio=d.nearPivot
                    ? Mathf.Pow(2,Mathf.Clamp((p.x-d.start.x)*d.area.width/(320*100*ui.Scale),-8,8))
                    : (p-d.item.pivot).magnitude/(d.start-d.item.pivot).magnitude;
                if (snap) ratio=Mathf.Round(ratio*10)/10;
                ratio=Mathf.Max(.01f,ratio);
                d.rows=canvasLayer==CanvasLayer.Images
                    ? new[]{Key("scalex",d.sx*ratio),Key("scaley",d.sy*ratio)}
                    : new[]{Key("scale",d.sx*ratio)};
            }
            canvasSource=Gimmicks.AppendedText(d.rows,out _);
        }

        void HandleCanvasCapture()
        {
            var d=canvasDrag;
            if (d==null) return;
            var e=Event.current;
            if (Playing || !ShowPreview || Cursor!=d.time || Gimmicks.Text!=d.original ||
                e.type==EventType.Ignore || GUIUtility.hotControl!=d.control ||
                (e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape))
            {
                CancelCanvas();
                if (e.type==EventType.KeyDown) { Report("画布操作已取消"); e.Use(); }
                return;
            }
            if (e.type==EventType.MouseDrag || e.type==EventType.MouseUp)
            {
                bool finish=e.type==EventType.MouseUp;
                try
                {
                    Vector2 p=World(d.area,e.mousePosition);
                    if ((p-d.start).magnitude*d.area.width/320>2) UpdateCanvas(d,p,e.shift);
                    else { d.rows=null; canvasSource=null; }
                    if (finish)
                    {
                        CancelCanvas();
                        if (d.rows!=null)
                        {
                            SelectMany(Gimmicks.PutCanvasKeys(d.rows));
                            RevealPicked();
                            Report("画布已写入 · Ctrl+Z 撤销");
                        }
                    }
                }
                catch (Exception error) { CancelCanvas(); Report(error.Message); }
                e.Use();
            }
            else if (e.isKey || e.isMouse || e.type==EventType.ScrollWheel) e.Use();
        }

        void CanvasLine(Vector2 a,Vector2 b,Color color,float width,Vector2 viewport)
        {
            Vector2 v=b-a;
            if (!float.IsFinite(v.x+v.y) || v.sqrMagnitude<.0001f) return;
            float lo=0,hi=1;
            bool ClipAxis(float start,float delta,float limit)
            {
                if (Mathf.Abs(delta)<1e-6f) return start>=0 && start<=limit;
                float first=-start/delta, last=(limit-start)/delta;
                lo=Mathf.Max(lo,Mathf.Min(first,last));
                hi=Mathf.Min(hi,Mathf.Max(first,last));
                return lo<=hi;
            }
            if (!ClipAxis(a.x,v.x,viewport.x) || !ClipAxis(a.y,v.y,viewport.y)) return;
            a+=v*lo;
            v*=hi-lo;
            var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(PointerAngle(v),a);
            ui.PanelRect(new Rect(a.x,a.y-width/2,v.magnitude,width),color);
            GUI.matrix=old;
        }

        void DrawCanvas(Rect area,Rect panel)
        {
            float right=panel.xMax;
            if (Tool(right-194,panel.y+4,98,"画布 "+CanvasNames[(int)canvasLayer],canvasLayer!=CanvasLayer.Off))
            {
                SwitchCanvas((CanvasLayer)(((int)canvasLayer+(Event.current.shift?3:1))%4));
            }
            if (Tool(right-475,panel.y+4,65,"对象",objectsOpen)) ToggleObjects();
            if (canvasLayer!=CanvasLayer.Images && imageCanvas!=null) ReleaseImageCanvas();
            if (canvasLayer==CanvasLayer.Off) return;
            GatherCanvas();
            int index=canvasItems.FindIndex(item=>item.id==canvasId);
            if (Tool(right-264,panel.y+4,32,"‹",false,canvasItems.Count>0))
                index=index<=0?canvasItems.Count-1:index-1;
            if (Tool(right-229,panel.y+4,32,"›",false,canvasItems.Count>0))
                index=(index+1)%canvasItems.Count;
            if (index>=0) canvasId=canvasItems[index].id;
            var e=Event.current;
            int control=GUIUtility.GetControlID(FocusType.Passive);
            Rect clip=area;
            if (LocalCanvas)
            {
                clip=ui.At(panel.x,panel.y+34,panel.width,panel.height-58);
                if (Tool(right-407,panel.y+4,68,"看全部",false,canvasItems.Count>0)) FitCanvas(clip,-1);
                if (Tool(right-336,panel.y+4,68,"看选中",false,index>=0)) FitCanvas(clip,index);
                area=LocalViewport(clip,control);
            }
            Vector2 origin=area.position-clip.position;
            float scale=area.width/320;
            Vector2 mouse=e.mousePosition-area.position;
            bool click=GUI.enabled && e.type==EventType.MouseDown && e.button==0 &&
                clip.Contains(e.mousePosition) && e.mousePosition.y>Area(panel).y+34*ui.Scale && GUIUtility.hotControl==0;
            int hit=-1;
            Gesture gesture=Gesture.Move;
            GUI.BeginGroup(clip);
            if (canvasLayer==CanvasLayer.Images && e.type==EventType.Repaint)
                DrawImageCanvas(clip,origin,scale);
            else if (LocalCanvas && e.type==EventType.Repaint)
            {
                ui.PanelRect(new Rect(origin,area.size),ModernUi.Panel,ModernUi.TextDim);
                for (int x=20;x<320;x+=20)
                    ui.PanelRect(new Rect(origin.x+x*scale,origin.y,1,area.height),ModernUi.Line);
                for (int y=10;y<180;y+=20)
                    ui.PanelRect(new Rect(origin.x,origin.y+y*scale,area.width,1),ModernUi.Line);
                DrawLocalObjects(clip,origin,scale);
            }
            for (int i=0;i<canvasItems.Count;i++)
            {
                var item=canvasItems[i];
                Rect box=item.box;
                Vector2 a=item.Point(box.xMin,box.yMin)*scale,b=item.Point(box.xMax,box.yMin)*scale,
                    c=item.Point(box.xMax,box.yMax)*scale,d=item.Point(box.xMin,box.yMax)*scale;
                a+=origin; b+=origin; c+=origin; d+=origin;
                Vector2 pivot=item.pivot*scale+origin;
                if (!float.IsFinite(a.x+a.y+b.x+b.y+c.x+c.y+d.x+d.y+pivot.x+pivot.y)) continue;
                bool selected=i==index;
                Vector2 top=(a+b)*.5f;
                Vector2 rot=top+(top-(c+d)*.5f).normalized*24*ui.Scale;
                if (click && gesture==Gesture.Move)
                {
                    if ((hit!=index || hit<0) && item.Hit(mouse/scale)) hit=i;
                    if (selected && Vector2.Distance(mouse+origin,rot)<10*ui.Scale) { hit=i; gesture=Gesture.Rotate; }
                    else if (selected && Vector2.Distance(mouse+origin,c)<10*ui.Scale) { hit=i; gesture=Gesture.Scale; }
                }
                if (e.type!=EventType.Repaint) continue;
                Color ink=IsFrozen(item.id)?ModernUi.TextDim:selected?ModernUi.Cyan:new Color(.7f,.85f,1,.45f);
                float width=selected?2:1;
                CanvasLine(a,b,ink,width,clip.size); CanvasLine(b,c,ink,width,clip.size);
                CanvasLine(c,d,ink,width,clip.size); CanvasLine(d,a,ink,width,clip.size);
                void Dot(Vector2 pos,Color color,float size)
                {
                    float r=size*ui.Scale;
                    ui.PanelRect(new Rect(pos.x-r,pos.y-r,2*r,2*r),color,ModernUi.Background);
                }
                Dot(pivot,ink,4);
                if (!selected || IsFrozen(item.id)) continue;
                CanvasLine(top,rot,ink,1,clip.size);
                Dot(rot,ModernUi.Magenta,6);
                Dot(c,ModernUi.Cyan,6);
            }
            GUI.EndGroup();
            if (click)
            {
                if (hit<0) canvasId=null;
                else
                {
                    canvasId=canvasItems[hit].id;
                    if (e.alt) gesture=Gesture.Rotate;
                    else if (e.control) gesture=Gesture.Scale;
                    BeginCanvas(canvasItems[hit],gesture,area,mouse/scale,control);
                }
                e.Use();
            }
            string info=canvasItems.Count==0?"当前帧没有可选对象":index<0?"点选对象或用 ‹ › 切换":
                $"{CanvasNames[(int)canvasLayer]} {(canvasId==""?"Legacy":canvasId)}   X {canvasItems[index].pivot.x:0.##}   Y {canvasItems[index].pivot.y:0.##}";
            if (canvasDrag?.rows!=null)
            {
                var rows=canvasDrag.rows;
                info=rows[0][5]+"  "+rows[0][4]+(rows.Length>1?"     "+rows[1][5]+"  "+rows[1][4]:"")+"    ·    松手写入 / Esc 取消";
            }
            else if (Playing) info+="   ·   试听中只读";
            else if (index>=0) info+="   ·   粉旋转 / 蓝缩放 / Shift 吸附";
            if (LocalCanvas && panel.width>860) info+="   ·   Ctrl 滚轮缩放 / 中键平移 / 双击中键复位";
            ui.PanelRect(ui.At(panel.x,panel.yMax-24,panel.width,24),ModernUi.MenuPanel);
            Label(info,panel.x+10,panel.yMax-24,panel.width-20,24,13,ModernUi.Text);
        }
    }
}
