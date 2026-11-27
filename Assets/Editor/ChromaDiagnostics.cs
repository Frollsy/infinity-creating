using System;
using System.IO;
using InfinityCreating.Play;
using InfinityCreating.View;
using UnityEditor;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    public static class ChromaDiagnostics
    {
        public static void BuildValidated()
        {
            Run();
            UnderwaterDiagnostics.Run();
            FilmDiagnostics.Run();
            UnderwaterDiagnostics.Regression();
            BuildScript.Build();
        }

        public static void Run()
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms=0, Type=3, Bpm=120 });
            VsmTimeline Parse(string rows, string obj="obj_custom_gimmick")
                => VsmTimeline.Parse("!obj:"+obj+"\n"+rows,chart,120);
            foreach(var obj in new[] { "obj_custom_gimmick", "obj_base_gimmick", "obj_ram_gimmick" })
            {
                var state=ProxyPostProcessSettings.Sample(Parse("",obj),500);
                Require(state.ChromaEnabled && state.ChromaAmount==0.01f && state.Time==0.5f
                    && !state.HasMainEffect,"global default for "+obj);
            }
            Require(!ProxyPostProcessSettings.Sample(null,0).ChromaEnabled,"null/reset identity");
            var timeline=Parse("0,0,linear,0,0,fx_underwater,-1\n"
                + "0,4,linear,0.01,200,fx_chroma_distort,-1\n"
                + "4,2,linear,_,0,fx_chroma_distort,-1\n");
            Require(Mathf.Abs(ProxyPostProcessSettings.Sample(timeline,1000).ChromaAmount-100.005f)<0.001f,
                "interpolation retains 200-pixel corpus range");
            Require(ProxyPostProcessSettings.Sample(timeline,2500).ChromaAmount==100f,
                "underscore continuation");
            var zero=ProxyPostProcessSettings.Sample(timeline,3000);
            Require(zero.ChromaEnabled && zero.ChromaAmount==0f && zero.HasVisibleEffect && !zero.HasMainEffect,
                "zero keeps black-screen pass active");
            var composite=new ProxyCompositeView();
            try
            {
                Require(composite.BeginFrame(timeline,1000,true,true) && composite.FullSurfaceOnly,
                    "chroma-only full surface");
                Require(composite.BeginFrame(timeline,3000,true,true) && composite.FullSurfaceOnly,
                    "zero still captures");
                var proxy=Parse("!proxies:1\n0,0,linear,1,1,pra,0\n"
                    + "0,0,linear,0,0,proxyblackbg,-1\n"
                    + "0,0,linear,12,12,fx_chroma_distort,-1\n");
                Require(composite.BeginFrame(proxy,500,true,true) && !composite.FullSurfaceOnly
                    && composite.Transform(0).Alpha==1f && composite.BackgroundTexture!=null,
                    "visible proxy and nonblack background capture");
                Require(!composite.BeginFrame(proxy,500,true,false),"capture permission");
                composite.PostProcessEnabled=false;
                Require(!composite.BeginFrame(timeline,1000,true,true),"renderer bypass");
                composite.Clear();
                Require(!composite.PostProcess.ChromaEnabled,"reset clears chroma");
            }
            finally
            {
                foreach(var field in typeof(ProxyCompositeView).GetFields(
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic))
                    if(field.GetValue(composite) is UnityEngine.Object resource)
                        UnityEngine.Object.DestroyImmediate(resource);
                composite.Dispose();
            }

            var shader=Shader.Find("InfinityCreating/FxChromaDistort");
            Require(shader!=null && shader.isSupported,"shader support");
            foreach(var msg in ShaderUtil.GetShaderMessages(shader))
                Require(msg.severity!=UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,msg.message);
            var noise=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            noise.LoadImage(File.ReadAllBytes("Content/Play/_filter_underwater_noise_sprite_0.png"));
            noise.filterMode=FilterMode.Bilinear; noise.wrapMode=TextureWrapMode.Repeat;
            const int w=1280,h=720;
            var source=new Texture2D(w,h,TextureFormat.RGBA32,false,true)
                {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                pixels[y*w+x]=new Color(x/(w-1f),y/(h-1f),(x+y)/(w+h-2f),0.2f+0.8f*x/(w-1f));
            source.SetPixels32(pixels); source.Apply();
            var mat=new Material(shader);
            var rt=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            rt.Create();
            var readback=new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            var previous=RenderTexture.active;
            int samples=0;
            float maxError=0f;
            try
            {
                mat.SetTexture("_DistortTexture",noise);
                foreach(float time in new[] {0f,0.125f,37f,100f})
                foreach(float amount in new[] {0f,0.01f,1f,12f,200f,-5f})
                {
                    mat.SetFloat("_ChromaTime",time); mat.SetFloat("_ChromaAmount",amount);
                    Graphics.Blit(source,rt,mat);
                    RenderTexture.active=rt;
                    readback.ReadPixels(new Rect(0,0,w,h),0,0); readback.Apply();
                    for(int y=0;y<h;y+=47) for(int x=0;x<w;x+=53)
                    {
                        var uv=new Vector2((x+0.5f)/w,1f-(y+0.5f)/h);
                        // Original GLSL: only layer2 contributes; layer1 amount is zero.
                        var n=Noise(noise,new Vector2(uv.x*320f/256f/60f,
                            uv.y*180f/256f/35f+time*0.046f));
                        var offset=new Vector2((n.r-0.5f)*amount/320f,(n.g-0.5f)*amount/180f);
                        var r=Sample(source,uv+offset*4f);
                        var g=Sample(source,uv+offset*2.5f);
                        var b=Sample(source,uv+offset);
                        var expected=amount==0f ? new Color(0,0,0,r.a) : new Color(r.r,g.g,b.b,r.a);
                        var actual=readback.GetPixel(x,y);
                        for(int c=0;c<4;c++) maxError=Mathf.Max(maxError,Mathf.Abs(actual[c]-expected[c]));
                        samples++;
                    }
                }
                Require(maxError<0.008f,"GPU/GLSL reference max error="+maxError);
                Debug.Log($"CHROMA PASS samples={samples} maxError={maxError:F6} global/default/interpolation/zero/proxy/background/reset/bypass=PASS");
            }
            finally
            {
                RenderTexture.active=previous;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(mat);
                UnityEngine.Object.DestroyImmediate(readback);
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(noise);
            }
        }

        static Color Sample(Texture2D source,Vector2 uv)
            => source.GetPixel(Mathf.Clamp(Mathf.FloorToInt(uv.x*source.width),0,source.width-1),
                Mathf.Clamp(Mathf.FloorToInt((1f-uv.y)*source.height),0,source.height-1));

        static Color Noise(Texture2D texture,Vector2 uv)
        {
            float px=uv.x*256f-0.5f,py=uv.y*256f-0.5f;
            int x=((int)Mathf.Floor(px)%256+256)%256,y=((int)Mathf.Floor(py)%256+256)%256;
            return Color.Lerp(Color.Lerp(texture.GetPixel(x,255-y),texture.GetPixel((x+1)%256,255-y),px-Mathf.Floor(px)),
                Color.Lerp(texture.GetPixel(x,255-(y+1)%256),texture.GetPixel((x+1)%256,255-(y+1)%256),px-Mathf.Floor(px)),py-Mathf.Floor(py));
        }

        static void Require(bool condition,string message)
        {
            if(!condition) throw new Exception("Chroma diagnostic failed: "+message);
        }
    }
}
