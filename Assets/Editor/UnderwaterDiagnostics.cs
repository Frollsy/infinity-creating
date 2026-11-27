using System;
using System.IO;
using InfinityCreating.Play;
using InfinityCreating.View;
using UnityEditor;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    public static class UnderwaterDiagnostics
    {
        public static void BuildValidated()
        {
            Run();
            FilmDiagnostics.Run();
            BuildScript.Build();
        }

        public static void Run()
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            VsmTimeline Parse(string rows, string obj = "obj_custom_gimmick")
                => VsmTimeline.Parse("!obj:" + obj + "\n" + rows, chart, 120);
            var defaults = ProxyPostProcessSettings.Sample(Parse(""), 0);
            Require(defaults.UnderwaterAmount == 0.01f && defaults.HasVisibleEffect
                && !defaults.HasMainEffect, "default and bypass custom main");
            var timeline = Parse("0,4,linear,0,20,fx_underwater,-1\n"
                + "4,2,linear,_,0,fx_underwater,-1\n");
            Require(ProxyPostProcessSettings.Sample(timeline, 1000).UnderwaterAmount == 10f,
                "interpolation preserves pixel amounts above one");
            Require(ProxyPostProcessSettings.Sample(timeline, 2500).UnderwaterAmount == 10f,
                "underscore continues previous value");
            Require(!ProxyPostProcessSettings.Sample(timeline, 3000).UnderwaterEnabled, "zero disables underwater");
            Require(!ProxyPostProcessSettings.Sample(Parse("", "obj_ram_gimmick"), 0).UnderwaterEnabled
                && !ProxyPostProcessSettings.Sample(Parse("", "obj_base_gimmick"), 0).UnderwaterEnabled,
                "object scope");
            var composite = new ProxyCompositeView();
            try
            {
                Require(composite.BeginFrame(timeline, 1000, true, true) && composite.FullSurfaceOnly,
                    "no proxy capture");
                Require(composite.BeginFrame(timeline, 3000, true, true)
                    && !composite.PostProcess.UnderwaterEnabled && composite.PostProcess.ChromaEnabled,
                    "zero underwater preserves global chroma capture");
                Require(composite.BeginFrame(Parse("!proxies:1\n0,0,linear,0,0,prx,0\n"
                    + "0,0,linear,1,1,pra,0\n0,0,linear,20,20,fx_underwater,-1\n"),
                    0, true, true) && !composite.FullSurfaceOnly && composite.Count > 0
                    && composite.Transform(0).Alpha == 1f, "visible proxy capture");
                var combined = ProxyPostProcessSettings.Sample(Parse("0,0,linear,1,1,fx_film,-1\n"
                    + "0,0,linear,0.5,0.5,fx_colorise_intensity,-1\n"
                    + "0,0,linear,0.2,0.2,fx_hue_hue,-1\n"), 500);
                Require(combined.FilmEnabled && combined.UnderwaterEnabled && combined.HasMainEffect,
                    "independent film and colour state");
            }
            finally
            {
                foreach(var field in typeof(ProxyCompositeView).GetFields(
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
                    if(field.GetValue(composite) is UnityEngine.Object resource)
                        UnityEngine.Object.DestroyImmediate(resource);
                composite.Dispose();
            }

            var shader = Shader.Find("InfinityCreating/FxUnderwater");
            Require(shader != null && shader.isSupported, "shader support");
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                Require(message.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,
                    message.message);
            var noise = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            noise.LoadImage(File.ReadAllBytes("Content/Play/_filter_underwater_noise_sprite_0.png"));
            noise.filterMode = FilterMode.Bilinear;
            noise.wrapMode = TextureWrapMode.Repeat;
            var asset = new SkinProvider(SkinProvider.Mode.Placeholder, Path.GetFullPath("Content")).UnderwaterNoise();
            Require(asset.width == 256 && asset.height == 256
                && asset.wrapMode == TextureWrapMode.Repeat && asset.filterMode == FilterMode.Bilinear,
                "original texture including placeholder skin");
            const int w = 1280, h = 720;
            var source = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w*h];
            for (int y=0; y<h; y++) for (int x=0; x<w; x++)
                pixels[y*w+x] = new Color(x/(w-1f), y/(h-1f), (x+y)/(w+h-2f), 0.2f+0.8f*x/(w-1f));
            source.SetPixels32(pixels); source.Apply();
            var material = new Material(shader);
            var target = new RenderTexture(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            target.Create();
            var readback = new Texture2D(w,h,TextureFormat.RGBA32,false,true);
            var previous = RenderTexture.active;
            float maxError=0f;
            int samples=0;
            try
            {
                material.SetTexture("_DistortTexture",noise);
                foreach(float time in new[] {0f, 0.125f, 37f, 100f})
                foreach(float amount in new[] {0f, 0.01f, 1f, 20f, -5f})
                {
                    material.SetFloat("_UnderwaterTime",time);
                    material.SetFloat("_UnderwaterAmount",amount);
                    Graphics.Blit(source,target,material);
                    RenderTexture.active=target;
                    readback.ReadPixels(new Rect(0,0,w,h),0,0); readback.Apply();
                    for(int y=0;y<h;y+=47) for(int x=0;x<w;x+=53)
                    {
                        var uv=new Vector2((x+0.5f)/w,1f-(y+0.5f)/h);
                        var n1=Noise(noise, Vector2.Scale(uv,new Vector2(320f/256f/20f,180f/256f/2f))
                            + Vector2.up*(time*0.01f));
                        var n2=Noise(noise, Vector2.Scale(uv,new Vector2(320f/256f/100f,180f/256f/10f))
                            + Vector2.up*(time*0.03f));
                        var offset=new Vector2((n1.r+n2.r-1f)*amount/320f,(n1.g+n2.g-1f)*amount/180f);
                        var r=Sample(source,uv+offset*2f);
                        var g=Sample(source,uv+offset*1.5f);
                        var b=Sample(source,uv+offset);
                        var expected=new Color(r.r,g.g,b.b,r.a);
                        var actual=readback.GetPixel(x,y);
                        for(int c=0;c<4;c++) maxError=Mathf.Max(maxError,Mathf.Abs(actual[c]-expected[c]));
                        samples++;
                    }
                }
                Require(maxError < 0.006f,"GPU/GLSL reference error="+maxError);
                Debug.Log($"UNDERWATER PASS samples={samples} maxError={maxError:F6} defaults/interpolation/zero/scope/proxy/film/colour=PASS");
            }
            finally
            {
                RenderTexture.active=previous;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(readback);
                UnityEngine.Object.DestroyImmediate(material);
                UnityEngine.Object.DestroyImmediate(source);
                UnityEngine.Object.DestroyImmediate(noise);
            }
        }

        public static void Regression()
        {
            var report = new System.Text.StringBuilder();
            foreach(var name in new[] { "CheckProxyOuterComposition", "CheckProxyPostProcess",
                "CheckGimmickGlow", "CheckGimmickRecolor", "CheckGimmickColorise", "CheckGimmickHue" })
            {
                var method = typeof(ChartTests).GetMethod(name,
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Require(method != null, "regression method " + name);
                method.Invoke(null, new object[] { report });
            }
            Directory.CreateDirectory("TestArtifacts");
            File.WriteAllText("TestArtifacts/underwater-regression.txt", report.ToString());
            Debug.Log(report.ToString());
            foreach(string line in report.ToString().Split('\n'))
                if(line.Contains("checks failed=")) Require(line.Trim().EndsWith("=0"), line);
        }

        static Color Sample(Texture2D source,Vector2 uv)
            => source.GetPixel(Mathf.Clamp(Mathf.FloorToInt(uv.x*source.width),0,source.width-1),
                Mathf.Clamp(Mathf.FloorToInt((1f-uv.y)*source.height),0,source.height-1));

        static Color Noise(Texture2D texture,Vector2 uv)
        {
            // GL repeat/filter, with texture texel centres and the PNG's top-down origin.
            float px=uv.x*256f-0.5f, py=uv.y*256f-0.5f;
            int x=((int)Mathf.Floor(px)%256+256)%256, y=((int)Mathf.Floor(py)%256+256)%256;
            return Color.Lerp(Color.Lerp(texture.GetPixel(x,255-y),texture.GetPixel((x+1)%256,255-y),px-Mathf.Floor(px)),
                Color.Lerp(texture.GetPixel(x,255-(y+1)%256),texture.GetPixel((x+1)%256,255-(y+1)%256),px-Mathf.Floor(px)),py-Mathf.Floor(py));
        }

        static void Require(bool condition,string message)
        {
            if(!condition) throw new Exception("Underwater diagnostic failed: "+message);
        }
    }
}
