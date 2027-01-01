using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    public static class GimmickEditorChecks
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("GE1 " + name);
        }

        static void CheckObjects(string root,string demo)
        {
            string dir=Directory.CreateDirectory(Path.Combine(root,"Objects")).FullName;
            string file=Path.Combine(dir,"Finale.vsc"), global=Path.Combine(dir,"GLOBAL.vsp");
            string vsp=Path.ChangeExtension(file,".vsp"), sub=Path.Combine(dir,"Finale_text_ice.txt");
            File.Copy(Path.Combine(demo,"jacket.png"),Path.Combine(dir,"jacket.png"));
            string shared="// keep\n#Layer\nbase,5\n#Image\nbase:\nstatic,old,jacket.png,0\n";
            File.WriteAllText(global,shared);
            GimmickDocument Open()=>new GimmickDocument(file,root);
            var d=Open();
            d.ChangeObjects(d.Assets.AddImage("star","jacket.png","new"));
            Check(d.Assets.Images.Images.Count==2 && !File.Exists(vsp),"object image staging");
            d.ChangeObjects(d.Assets.AddText("ice","Hello",4));
            d.History(false);
            Check(d.Assets.Texts.Tracks.Count==0 && d.Assets.Images.Images.Count==2,"object undo");
            d.History(true);
            Check(d.Assets.Texts.Tracks.Single().CueAtBeat(4).Content=="Hello","object redo");
            d.WriteDraft();
            d=Open();
            Check(d.Dirty && d.Assets.Images.Images.Count==2 && d.Assets.Texts.Tracks.Count==1,"object draft");
            d.Save();
            Check(!d.Dirty && !File.Exists(d.Target) && File.ReadAllText(global)==shared &&
                File.ReadAllText(vsp).StartsWith(shared) && File.Exists(sub),"object isolated save");
            d.ChangeObjects(d.Assets.RemoveText("ice"));
            d.ChangeObjects(d.Assets.RemoveImage("old"));
            Check(File.Exists(sub) && d.Assets.Images.Images.Single().Id=="star","object removal staged");
            d.Save();
            Check(!File.Exists(sub) && File.Exists(Path.Combine(dir,"jacket.png")) &&
                Directory.GetFiles(Path.Combine(root,"backups"),"Finale_text_ice.txt",SearchOption.AllDirectories).Length==1,"object backup");
            d.History(false);
            d.History(false);
            d.Save();
            Check(File.Exists(sub) && Open().Assets.Images.Images.Count==2,"undo after save");
            d.ChangeObjects(d.Assets.RemoveText("ice"));
            File.WriteAllText(sub,"0,external");
            try { d.Save(); throw new Exception("overwrote external subtitle"); }
            catch (IOException) { Check(File.ReadAllText(sub)=="0,external","object conflict"); }
            var recovered=Open();
            Check(recovered.Assets.RecoveryWarning!=null && recovered.Assets.Texts.Tracks.Single().Cues.Single().Content=="external",
                "stale draft retained without blocking editor");
            var proxy=new GimmickDocument(Path.Combine(dir,"Encore.vsc"),root);
            proxy.Change("!obj:obj_custom_gimmick\n!proxies:2\n0,0,linear,1,1,pra,0\n0,0,linear,3,3,prx,1\n");
            proxy.AddProxy(2,4);
            Check(proxy.Text.Contains("!proxies:3"),"proxy add");
            string before=proxy.Text;
            proxy.RemoveProxy(0,3);
            var timeline=VsmTimeline.Parse(proxy.Text,new VscChart(),120);
            Check(timeline.ProxyCount==2 && timeline.ProxyValueAt("prx",0,0,0)==3,"proxy renumber");
            proxy.History(false);
            Check(proxy.Text==before,"proxy restore");
            Debug.Log("GE3.2 object staging, draft, save, conflict, backup, undo and proxy checks passed");
        }

        static void CheckCanvas(GimmickDocument doc)
        {
            string before=doc.Text;
            var x=View.ChartEditorView.CanvasKey(2,"imgx_demo",-1,165);
            var y=View.ChartEditorView.CanvasKey(2,"imgy_demo",-1,77);
            doc.PutCanvasKeys(new[]{x});
            x=View.ChartEditorView.CanvasKey(2,"imgx_demo",-1,188);
            Check(doc.PutCanvasKeys(new[]{x,y}).Length==2 && doc.Tracks.Sum(t=>t.Events.Count)==2,"canvas coalesce");
            var proxy=View.ChartEditorView.CanvasKey(2,"prrz",1,-40);
            doc.PutCanvasKeys(new[]{proxy});
            var timeline=VsmTimeline.Parse(doc.Text,new VscChart(),120);
            Check(timeline.ValueAt("imgx_demo",1000,0)==188 && timeline.ValueAt("imgy_demo",1000,0)==77 &&
                timeline.ProxyValueAt("prrz",1000,0,1)==-40 && timeline.ProxyValueAt("prrz",1000,0,0)==0,"canvas playback");
            doc.History(false);
            string locked=doc.Text;
            doc.Lock("imgy_demo",-1,true);
            try { doc.PutCanvasKeys(new[]{x,y}); throw new Exception("canvas ignored lock"); }
            catch (InvalidOperationException) { Check(doc.Text==locked,"canvas atomic lock"); }
            doc.UnlockAll();
            doc.History(false);
            Check(doc.Tracks.Count==1 && doc.Tracks[0].Events[0].Fields[4]=="165","canvas grouped undo");
            doc.History(false);
            Check(doc.Text==before,"canvas undo");
            Check(View.ChartEditorView.CanvasChannel(View.ChartEditorView.CanvasLayer.Text,"","x")=="textX" &&
                View.ChartEditorView.CanvasChannel(View.ChartEditorView.CanvasLayer.Text,"abc","rot")=="textrot_abc" &&
                View.ChartEditorView.CanvasChannel(View.ChartEditorView.CanvasLayer.Proxy,"1","scale")=="przm","canvas channels");
            Debug.Log("GE3.1 canvas keys, playback, lock and undo passed");
        }

        static void CheckGroupsAndBatch(GimmickDocument d)
        {
            string before = d.Text;
            var rows = new View.GimmickTracks();
            rows.Refresh(d);
            Check(rows.Rows.Count == 3 && rows.Rows[0].Members.Length == 2,"camera grouping");
            var first = rows.Rows[1].Track;
            var second = rows.Rows[2].Track;
            rows.Move(second,first);
            rows.Refresh(d);
            Check(rows.Rows[1].Track == second && d.Text == before,"manual order");
            rows.Fold(rows.Rows[0].Group,true);
            rows.Refresh(d);
            Check(rows.Rows.Count == 1,"fold");
            rows.ToggleGroups();
            rows.CycleOrder();
            rows.Refresh(d);
            Check(rows.Rows.Count == 2 && rows.Rows[0].Track == first,"flat source order");
            rows.CycleOrder();
            rows.Refresh(d);
            Check(rows.Rows[0].Track == second,"alphabetical");
            rows.CycleOrder();
            rows.Refresh(d);
            Check(rows.Rows[0].Track == second && d.Text == before,"first beat");
            var clips = d.Tracks.SelectMany(t=>t.Events).Reverse().ToArray();
            int revision = d.Revision;
            string live = d.EditedText(clips,c=>c.At(c.Beat+2));
            Check(d.Text == before && d.Revision == revision && live.Contains("(4:8:2)"),"batch preview");
            try
            {
                d.Edit(clips,c=>c.Name == "cam3d" ? new[] {"bad"} : c.At(1));
                throw new Exception("invalid batch accepted");
            }
            catch (FormatException) { Check(d.Text == before && d.Revision == revision,"atomic validation"); }
            var changed = d.Edit(clips,c=>c.At(c.Beat+2));
            Check(d.Text == live && d.Revision == revision+1 && changed.Length == 2 &&
                d.Text.Contains(" 45 ,camrotx,-1 // test") && d.Text.Contains("opaque"),"batch commit");
            try { d.Edit(clips,null); throw new Exception("stale reference"); }
            catch (InvalidOperationException) { Check(d.Text == live,"revision guard"); }
            d.Edit(changed,null);
            Check(d.Tracks.Count == 0 && d.Text.Contains("// test") && d.Text.Contains("callback"),"batch delete");
            d.History(false);
            Check(d.Text == live,"undo delete");
            d.History(false);
            Check(d.Text == before,"one-step undo");
            d.History(true);
            Check(d.Text == live,"one-step redo");
            d.History(false);
            var copies = d.Append(clips.OrderBy(c=>c.Start).Select(c=>c.At(c.Beat+10)));
            Check(copies.Length==2 && copies[0].Beat == 12 && copies[1].Beat == 10,"relative paste");
            d.History(false);
            Check(d.Text == before,"undo paste");
        }

        static void CheckPlotsAndLoops(GimmickDocument d, VscChart chart)
        {
            var peaks = new Audio.EditorWaveform(257,1000);
            var stereo = new float[514];
            stereo[3] = -.75f;
            stereo[512] = .25f;
            peaks.Add(stereo,2);
            Check(peaks.Ready && peaks.Peak(-300,0)==0 && peaks.Peak(0,128)==.75f &&
                peaks.Peak(128,256)==0 && peaks.Peak(256,257)==.25f && peaks.Peak(257,900)==0,"wave channels and tail");
            foreach (float rows in new[] {26f,36f,64f})
            foreach (float height in new[] {42f,82f,102f,124f,184f})
            {
                var layout = new View.GimmickLayout(1200,660,1,1,390,true,true,View.GimmickFocus.Normal,rows,height);
                Check(layout.Rows>=1 && layout.Inspector.height>=286 && layout.GridY+layout.Rows*rows<=631,"plot space");
            }
            string before = d.Text;
            var clip = d.Tracks.SelectMany(t=>t.Events).Single(c=>c.Count>1);
            var split = d.SplitLoop(clip);
            Check(split.Length==3 && split[0].Beat==2 && split[1].Beat==4 && split[2].Beat==6 &&
                d.Text.Contains("// test") && d.Text.Contains("callback"),"expand loop");
            string expanded = d.Text;
            d.MergeLoop(split.Reverse());
            Check(d.Text.Contains("2:6:2") && d.Text.Contains("// test"),"merge loop with comment");
            var original = VsmTimeline.Parse(before.TrimStart('\uFEFF'),chart,120);
            foreach (string text in new[] {expanded,d.Text})
            {
                var timeline = VsmTimeline.Parse(text.TrimStart('\uFEFF'),chart,120);
                for (int ms=-100;ms<=4100;ms+=10)
                    Check(timeline.ValueAt("camrotx",ms,0)==original.ValueAt("camrotx",ms,0),"curve timing after split/merge");
                Check(timeline.TrackDefault("camzoom",-1)==1,"camera default");
            }
            d.History(false);
            Check(d.Text==expanded,"undo merge");
            d.History(false);
            Check(d.Text==before,"undo split");
            string row = ",1,outSine,_,20,camroty,-1\n";
            d.Change(before+"\n0"+row+"1"+row+"3"+row);
            var events = d.Tracks.Single(t=>t.Name=="camroty").Events;
            int rev = d.Revision;
            foreach (var bad in new[] { events.ToArray(), new[]{events[0],events[2]}, new[]{events[0],d.Tracks.First().Events[0]} })
            {
                bool rejected = false;
                try { d.MergeLoop(bad); } catch (InvalidOperationException) { rejected=true; }
                Check(rejected && d.Revision==rev,"unsafe merge");
            }
            d.History(false);
            Check(d.Text==before,"restore loop fixture");
        }

        static void CheckNoteStrip()
        {
            var notes = new VscChart();
            notes.Events.Add(new VscEvent { Type=3, Bpm=120 });
            notes.Events.Add(new VscEvent { Type=9, Lane=3, Ms=2000 });
            notes.Events.Add(new VscEvent { Type=2, Lane=0, Ms=-500, End=1500 });
            notes.Events.Add(new VscEvent { Type=0, Lane=1, Ms=250 });
            notes.Events.Add(new VscEvent { Type=14, Lane=0, Ms=3000 });
            notes.Events.Add(new VscEvent { Type=1, Lane=2, Ms=2000 });
            var index = new View.NoteStripIndex(notes, VsmTimeline.Empty(notes,120));
            var items = index.Items;
            View.Magnet snap = default;
            snap.Search(3.04,index.Edges,.08,View.SnapMode.Note);
            Check(snap.Target==3 && Math.Abs(snap.Correction+.04)<1e-9,"snap long tail");
            snap.Search(3.04,new[]{3.03,3.2},.08,View.SnapMode.Event);
            Check(snap.Target==3.03 && snap.Source==View.SnapMode.Event,"nearest across sources");
            snap = default;
            snap.Search(-1.1,index.Edges,.08,View.SnapMode.Note);
            Check(snap.Source==View.SnapMode.Grid,"reject beyond threshold");
            snap.Search(-.96,index.Edges,.08,View.SnapMode.Note);
            Check(snap.Target==-1,"negative head");
            snap.Consider(-.96,-.95,.08);
            Check(snap.Source==View.SnapMode.Marker,"nearest marker");
            Check(View.Magnet.Scroll(500,1000,1,.016f)==0 && View.Magnet.Scroll(2,1000,1,.016f)<0 &&
                View.Magnet.Scroll(999,1000,1,.016f)>View.Magnet.Scroll(980,1000,1,.016f),"edge scrolling");
            Debug.Log("GE2.8 snap targets and edge scrolling passed");
            Check(items.Length==5 && items[0].Head==-1 && items[0].Tail==3 && items[1].Head==.5, "note timing");
            Check(index.First(3)==0 && index.First(3.1)==2 && index.First(7)==5, "hold viewport");
            Check(items[2].Row==1 && items[2].Rows==3 && items[3].Rows==2 && items[4].Rows==4, "bumper lanes");
        }

        static void CheckPreviewParticles(string root, string dir)
        {
            var parent = new GameObject("GE background test");
            try
            {
                string path = Path.Combine(dir,"jacket.png");
                var pixels = new Texture2D(2,2);
                pixels.SetPixels(Enumerable.Repeat(Color.cyan,4).ToArray());
                pixels.Apply();
                File.WriteAllBytes(path,pixels.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(pixels);
                var catalog = BackgroundJacketCatalog.Load(new SongEntry
                    { Root=root, FolderRel="Demo", JacketPath=path }, "ENCORE");
                var skin = new View.SkinProvider(View.SkinProvider.Mode.Dev,Path.GetFullPath("Content"));
                var timeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n" +
                    "1,0,linear,0,5,plaudite_pburst,-1\n1,0,linear,0,1,pburstleft,-1\n" +
                    "1,0,linear,0,1,pburstright,-1\n",new VscChart(),120);
                var burst = new View.GimmickPlauditeBurstLayer(parent.transform,skin);
                burst.SetVisible(true);
                burst.SetChart(timeline);
                burst.ConfigureJacket(catalog,timeline);
                burst.RenderPreview(timeline,1000);
                Check(burst.ActiveCount==5 && burst.ActiveParticlesUseJacketMask && burst.JacketTextureReady,"masked seek");
                burst.RenderPreview(timeline,3000);
                Check(burst.ActiveCount==0,"expired burst");
                burst.RenderPreview(timeline,850);
                Check(burst.ActiveCount==5,"rewind burst");
                var dust = new View.BackgroundParticleView(parent.transform,skin,View.ProceduralSkinAssets.DustFrames());
                dust.ConfigureJacket(catalog,timeline,-1500);
                dust.Render(0,-1500);
                SpriteRenderer[] Visible() => parent.GetComponentsInChildren<SpriteRenderer>()
                    .Where(r=>r.enabled && r.gameObject.layer==View.ParticleGlowView.SourceLayer).ToArray();
                int ambient = Visible().Length;
                Check(ambient>0 && dust.JacketTexture!=null,"ambient diamonds");
                dust.Render(850,-1500);
                Check(Visible().Length>ambient && Visible().All(r=>r.sharedMaterial.GetTexture("_JacketTex")==dust.JacketTexture),
                    "masked left/right bursts");
                dust.SetDensity(0);
                dust.Render(900,-1500);
                Check(Visible().Length==0,"disabled ambient");
            }
            finally { UnityEngine.Object.DestroyImmediate(parent); }
        }

        static void CheckPreviewJudgements()
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Type=0, Ms=100, Lane=0 });
            chart.Events.Add(new VscEvent { Type=1, Ms=100, Lane=1 });
            chart.Events.Add(new VscEvent { Type=2, Ms=200, Lane=2, End=1000 });
            chart.Events.Add(new VscEvent { Type=9, Ms=1100, Lane=3 });
            chart.Events.Add(new VscEvent { Type=6, Ms=1200, Lane=1 });
            var run = new Play.EditorAutoplay(chart,120);
            Play.EditorAutoplay.Frame At(double ms) => run[run.At(ms)];
            Check(At(99).Combo==0 && At(100).Combo==2 && At(100).Score>0,"preview chord");
            Check(At(200).Combo==3 && At(700).Hit.Kind==Play.HitKind.HoldTick &&
                At(1000).Hit.Kind==Play.HitKind.HoldTail,"preview hold");
            Check(At(1100).Hit.Covered!=0 && At(1234).Combo==6 && At(1235).Combo==7,"preview wide and mine");
            Check(Math.Abs(At(2000).Score-1010000)<.001 && At(2000).GameScore==21 &&
                At(0).Score==0 && At(700).Combo==4 && At(2000).Combo==7,"preview score seek");
        }

        static void CheckAdvanced(GimmickDocument d,string root)
        {
            const string source = "5,0,linear,0,1,wflash,-1\n(1:5:2),1,outQuad,_,4,prx,2\n";
            d.Change(source);
            var clips=d.Tracks.SelectMany(t=>t.Events).ToArray();
            var p=GimmickPreset.Capture("闪白组合",clips.Reverse());
            string path=Path.Combine(root,"gmk-presets.json");
            var book=GimmickPresets.Load(path);
            book.Store(path,p);
            var single=GimmickPreset.Capture("移动",clips.Where(c=>c.Name=="prx"));
            book.Store(path,single);
            book=GimmickPresets.Load(path);
            Check(book.items.Count==2 && book.items[1].name=="闪白组合","preset persistence");
            try { book.Store(path,single); Check(false,"duplicate name"); } catch(InvalidOperationException ex)
            { Check(ex.Message.Contains("重名"),"reject duplicate"); }
            book.Store(path,null,book.items[0]);
            var rows=GimmickPresets.Load(path).items.Single().Insert(10,.5);
            Check(rows[0][0]=="12" && rows[1][0]=="(10:12:1)" && rows[1][1]=="0.5" &&
                rows[1][3]=="_" && rows[1][6]=="2","relative loop placement");
            d.Lock("prx",2,true);
            bool blocked=false;
            try { d.Append(rows); } catch(InvalidOperationException) { blocked=true; }
            Check(blocked && d.Text==source,"locked preset transaction");
            d.UnlockAll();
            var added=d.Append(rows);
            Check(added.Length==2 && added[1].Count==3,"insert preset");
            var param=GimmickPreset.Parameters(single.Read()[0],added[1]);
            Check(param[0]=="(10:12:1)" && param[1]=="1" && param[6]=="2","template parameters");
            d.History(false);
            Check(d.Text==source,"one undo");
            var edited=d.Edit(d.Tracks.SelectMany(t=>t.Events),c=>GimmickPreset.Compute(c,5,2,3,1));
            Check(edited[1].Fields[3]=="_" && edited[1].Fields[4]=="12","batch multiply");
            Check(GimmickPreset.Compute(edited[1],0,3,2,1)[0]=="(1:3:1)","time scale");
            string old=d.Text;
            bool bad=false;
            try { d.Edit(edited,c=>GimmickPreset.Compute(c,1,1,.5,1)); } catch(FormatException) { bad=true; }
            Check(bad && d.Text==old,"reject negative duration");
            bad=false;
            try { GimmickPreset.Compute(edited[1],3,3,0,1); } catch(FormatException) { bad=true; }
            Check(bad,"reject division by zero");
            Check(View.ChartEditorView.ParseRgb("#eE1188",out int rgb) && rgb==0xee1188 &&
                !View.ChartEditorView.ParseRgb("gg0000",out _),"rgb parsing");
            Debug.Log("GE2.9 presets, parameter templates, color and arithmetic passed");
        }

        static void CheckTrackTools(GimmickDocument doc)
        {
            var chart = new VscChart();
            chart.Groups.Add(new VscGroup { Id=3 });
            string[] names = View.ChartEditorView.GimmickCatalog(chart,new[]{"mine_custom"});
            foreach (var (query, target) in new[] { ("sc firework","sc_firework"),("烟花","sc_firework"),
                ("FXinvert","fx_invert"),("prtrX","prtrX"),("bg distort amount","BG_ditortAmount"),
                ("xoffsetind3group3","xoffsetind3group3"),("mine custom","mine_custom"),("scrollspeed","scrollspeed") })
                Check(View.ChartEditorView.SearchGimmicks(names,query).Contains(target),"catalog "+query);
            doc.Change("!obj:obj_custom_gimmick\n(1:3:1),0,linear,0,1,wflash,-1\n" +
                "1,0,linear,0,1,prx,0\n1,0,linear,0,2,prx,1\n2,0,linear,1,80,sc_firework,-1\n");
            var display = new View.GimmickTracks();
            display.Refresh(doc);
            var flash = doc.Tracks[0];
            var first = doc.Tracks[1];
            var second = doc.Tracks[2];
            string original = doc.Text;
            VsmTimeline Filter() => VsmTimeline.Parse(doc.Text,chart,120,1,display.Audible);
            var all = Filter();
            display.Mix(flash,false);
            Check(Filter().Events.Count == 3 && Filter().Events.Single(e=>e.Name=="sc_firework").Order ==
                all.Events.Single(e=>e.Name=="sc_firework").Order,
                "mute expanded loop without shifting callback seeds");
            display.Mix(first,true);
            Check(Filter().Events.Single().Proxy == 0,"isolated proxy");
            display.Mix(second,true);
            Check(Filter().Events.Count == 2 && doc.Text == original,"multi solo");
            display.ResetMix();
            Check(Filter().Events.Count == 6 && !display.Filtering,"restore preview");
            doc.Lock("PRX",0,true);
            void Reject(Action edit)
            {
                bool blocked = false;
                try { edit(); } catch (InvalidOperationException) { blocked = true; }
                Check(blocked && doc.Text == original && !doc.CanRedo && doc.Tracks[1] == first,"atomic lock");
            }
            Reject(()=>doc.Delete(first.Events[0]));
            Reject(()=>doc.Change(doc.Text.Replace("1,prx,0","4,prx,0")));
            Reject(()=>doc.History(false));
            Reject(()=>doc.Put(null,first.Events[0].At(2)));
            doc.Delete(second.Events[0]);
            doc.History(false);
            Check(doc.Text == original,"unrelated edits remain undoable");
            doc.UnlockAll();
            doc.History(false);
            var texture = View.SkinProvider.CreateDisplacementNoise();
            try
            {
                var pixels = texture.GetPixels32();
                double change = 0, energy = 0;
                for (int i=0;i<pixels.Length;i++)
                {
                    var p = pixels[i];
                    Check(p.r == p.g && p.g == p.b, "grayscale displacement");
                    change += Math.Abs(p.r-pixels[(i+1)%pixels.Length].r);
                    energy += (p.r-126)*(p.r-126);
                }
                double rms = Math.Sqrt(energy/pixels.Length);
                Check(rms > 25 && rms < 45 && change/pixels.Length < 6,"coherent displacement");
                Debug.Log($"GE2.7 track tools passed, noise rms={rms:F2} neighbor={change/pixels.Length:F2}");
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        static void CheckHitSamples()
        {
            var settings = new App.AppSettings();
            JsonUtility.FromJson<App.SaveData>("{\"musicVolume\":0}").WriteSettings(settings);
            Check(settings.GameplayHitSound == 0 && settings.EditorHitSample == 0, "legacy hit samples");
            settings.GameplayHitSound = 1;
            settings.EditorHitSample = 2;
            settings.HitSoundVolume = 68;
            var save = new App.SaveData();
            save.ReadSettings(settings.Clone());
            var restored = new App.AppSettings();
            JsonUtility.FromJson<App.SaveData>(JsonUtility.ToJson(save)).WriteSettings(restored);
            restored.Clamp();
            Check(restored.GameplayHitSound == 1 && restored.EditorHitSample == 2 &&
                restored.HitSoundVolume == 68 && restored.MusicVolume == 0, "independent hit sample persistence");
            restored.GameplayHitSound = -1;
            restored.EditorHitSample = 99;
            restored.Clamp();
            Check(restored.GameplayHitSound == 0 && restored.EditorHitSample == 0, "invalid hit samples");
            Debug.Log("Hit sample settings checks passed");
        }

        static void CheckEditorNoteZoom()
        {
            var settings = new App.AppSettings();
            JsonUtility.FromJson<App.SaveData>("{\"noteSpeed\":12}").WriteSettings(settings);
            Check(settings.EditorNoteZoom == 1 && settings.NoteSpeed == 12, "older save zoom");
            var editor = new View.ChartEditorView();
            editor.ApplyEditorTuning(60, 25, settings.EditorNoteZoom);
            Check(!editor.ConsumeEditorTuningChange(), "opening does not dirty zoom");
            editor.NoteZoom = 2.375f;
            Check(editor.ConsumeEditorTuningChange() && !editor.ConsumeEditorTuningChange(), "zoom dirty once");
            settings.EditorNoteZoom = editor.NoteZoom;
            var save = new App.SaveData();
            save.ReadSettings(settings.Clone());
            var restored = new App.AppSettings();
            JsonUtility.FromJson<App.SaveData>(JsonUtility.ToJson(save)).WriteSettings(restored);
            restored.Clamp();
            var reopened = new View.ChartEditorView();
            reopened.ApplyEditorTuning(60, 25, restored.EditorNoteZoom);
            Check(reopened.NoteZoom == 2.375f && restored.NoteSpeed == 12, "persistent independent zoom");
            reopened.NoteZoom = .01f;
            Check(reopened.NoteZoom == .3f, "minimum zoom");
            reopened.NoteZoom = 12;
            Check(reopened.NoteZoom == 8, "maximum zoom");
            reopened.NoteZoom = float.NaN;
            Check(reopened.NoteZoom == 1, "invalid zoom");
            Debug.Log("Note editor zoom checks passed");
        }

        static void CheckDenseChart()
        {
            var chart = new VscChart();
            for (int i = 0; i < 4096; i++)
                chart.Events.Add(new VscEvent { Ms = 100, Lane = 0, Type = 0, SourceLine = i + 1 });
            chart.Events.Add(new VscEvent { Ms = 101, Lane = 0, Type = 0 });
            chart.Events.Add(new VscEvent { Ms = 105, Lane = 0, Type = 6 });
            var session = new Play.PlaySession { Autoplay = true };
            session.Build(chart, 120);
            session.Update(104, null, null);
            Check(session.Acrit == 4097 && session.JudgementsThisUpdate.Count == 4097, "drain same lane");
            session.Update(140, null, null);
            Check(session.Acrit == 4098 && session.IsComplete(), "mine after stack");
            var strip = new View.NoteStripIndex(chart,VsmTimeline.Empty(chart,120));
            Check(strip.Items.Length == 3 && chart.Events.Count == 4098, "stack display only");
            var manual = new Play.PlaySession();
            manual.Build(chart, 120);
            bool[] keys = { true, false, false, false };
            manual.Update(100, keys, keys);
            Check(manual.Acrit == 1, "single physical press");
            Check(View.ChartEditorView.GridColor(4,4).g == 251 &&
                View.ChartEditorView.GridColor(2,4).r == 139 &&
                View.ChartEditorView.GridColor(1,4).b == 255, "grid palette");
        }

        static void CheckRendererGrowth()
        {
            var root = new GameObject("Dense chart render check");
            var field = new View.PlayfieldView();
            try
            {
                field.Init(root.transform, null);
                var chart = new VscChart();
                for (int i = 0; i < 640; i++)
                    chart.Events.Add(new VscEvent { Ms = 10 + i * .1, Lane = i % 4, Type = 0 });
                var session = new Play.PlaySession { Autoplay = true };
                session.Build(chart, 180);
                field.SetChart(session);
                int Visible(double ms)
                {
                    field.Render(ms);
                    field.EndFrame();
                    return root.GetComponentsInChildren<SpriteRenderer>().Count(r =>
                        r.name.StartsWith("n", StringComparison.Ordinal) && int.TryParse(r.name.Substring(1), out _));
                }
                int count = Visible(0);
                Check(count == 640, "renderer growth " + count);
                session.Update(100, null, null);
                Check(Visible(100) == 0, "clear consumed renderers");
                field.SetPreviewChart(session);
                Check(Visible(0) == 640 && Visible(100) == 0 && Visible(0) == 640, "preview rewind");
                Debug.Log("Dense renderer checks passed: 640 distinct simultaneous notes");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        public static void RunDensePlayback()
        {
            CheckRendererGrowth();
            Run();
            string file = Path.Combine("Build","Charts","d0fucked","Encore.vsc");
            if (!File.Exists(file)) throw new FileNotFoundException(file);
            var chart = VscParser.ParseFile(file);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var session = new Play.PlaySession { Autoplay = true };
            session.Build(chart, 180);
            long build = timer.ElapsedMilliseconds;
            var preview = new Play.EditorAutoplay(chart, 180);
            long history = timer.ElapsedMilliseconds - build;
            var strip = new View.NoteStripIndex(chart,VsmTimeline.Empty(chart,180));
            long stripTime = timer.ElapsedMilliseconds - build - history;
            int peak = 0;
            for (int ms = 0; ms <= 191000; ms += 50)
            {
                session.Update(ms, null, null);
                peak = Math.Max(peak,session.JudgementsThisUpdate.Count);
                Check(session.Acrit == preview[preview.At(ms)].Acrit, "preview desync at " + ms);
            }
            Debug.Log($"Dense test events={chart.Events.Count} count={session.NoteCount} acrit={session.Acrit} peak={peak} strip={strip.Items.Length} build={build}ms history={history}ms stripTime={stripTime}ms total={timer.ElapsedMilliseconds}ms");
            Check(session.IsComplete() && session.Acrit == session.NoteCount && session.Miss == 0, "stress score");
        }

        static void CheckAuthoringAndFireworks()
        {
            var chart = new VscChart();
            var timeline = VsmTimeline.FromSource("test.vsm",
                "!obj:obj_custom_gimmick\n0,4,linear,0,1,fx_glow,-1\n" +
                "0,0,linear,0,1,fx_invert,-1\n0,0,linear,10,80,sc_firework,-1\n" +
                "1,0,linear,0,40,sc_firework,-1\n1,0,linear,123,456,sc_firework_color,-1\n" +
                "1,0,linear,_,999,sc_firework_color,-1\n2,0,linear,321,_,sc_firework_color,-1",
                chart,120,1);
            var index = new Play.FireworkGimmick.Index(timeline);
            Check(index.Count == 2 && index.FirstCandidate(4000) == 0 &&
                index.FirstCandidate(7100) == 2 && index.FirstCandidate(0) == 0, "out-of-order expiries and seek");
            foreach (double ms in new double[] { 500, 4000, -1, 0, 499, 1000, 501 })
            {
                var reference = Play.FireworkGimmick.ColorsAt(timeline,ms);
                var actual = index.At(ms);
                Check(actual.StarRgb == reference.StarRgb && actual.BurstRgb == reference.BurstRgb,
                    "indexed firework colors");
            }
            string[] New(string name) => View.ChartEditorView.RecommendedClip(timeline,name,1,-1);
            Check(New("fx_glow")[3] == "0.25" && New("fx_glow")[4] == "0.5", "sample insertion point");
            Check(New("fx_invert")[1] == "0" && New("fx_invert")[4] == "0", "invert toggle");
            Check(New("sc_firework")[3] == "0.25" && New("sc_firework")[4] == "80", "callback defaults");
            Check(New("lr_slash")[4] == "_", "inherit slash color");
            foreach (var (text, expected) in new[] { ("465.625",232812.5),("156s",156000d),
                ("2:36.500",156500d),("+16",10000d),("-4",0d),("@128",254000d) })
                Check(View.ChartEditorView.TryGoto(text,timeline,2000,out double ms) &&
                    Math.Abs(ms-expected)<.001, "goto " + text);
            foreach (string text in new[] { "", "@0", "1:60", "NaN", "1e308s", "1:2:3" })
                Check(!View.ChartEditorView.TryGoto(text,timeline,2000,out _), "reject " + text);
            Debug.Log("GE2.5 / GE2.6 firework index, authoring and navigation checks passed");
        }

        public static void Run()
        {
            string storage = Path.Combine("TestArtifacts","GE210",Guid.NewGuid().ToString("N"));
            var cues = new View.ChartEditorView.CueSheet { a=123.5, b=900, times=new double[]{900,123.5,-1,900} };
            cues.Save(storage,"Encore.vsm");
            var savedCues = View.ChartEditorView.CueSheet.Load(storage,"encore.vsm");
            Check(savedCues.a==123.5 && savedCues.b==900 && savedCues.times.SequenceEqual(new[]{123.5,900}),"cue roundtrip");
            Check(View.ChartEditorView.CueSheet.Load(storage,"Finale.vsm").times.Length==0,"cue isolation");
            cues.times = Array.Empty<double>();
            cues.Save(storage,"Encore.vsm");
            Check(View.ChartEditorView.CueSheet.Load(storage,"Encore.vsm").times.Length==0,"cue removal");
            Debug.Log("GE2.10 workspace cues passed");
            CheckHitSamples();
            CheckAuthoringAndFireworks();
            CheckDenseChart();
            CheckEditorNoteZoom();
            CheckPreviewJudgements();
            CheckNoteStrip();
            foreach (var (width,height) in new[] { (854,480), (1280,720), (1920,1080), (3440,1440), (3840,2160) })
            foreach (float scale in new[] { 0f, .8f, 1.5f })
            foreach (float split in new[] { 0f, .47f, 1f })
            foreach (bool preview in new[] { false, true })
            foreach (View.GimmickFocus focus in Enum.GetValues(typeof(View.GimmickFocus)))
            {
                var panel = new View.GimmickLayout(width,height,scale,split,600,preview,true,focus,36);
                Check(panel.Width >= 1199 && panel.Height >= 659, "workspace fit");
                Check(panel.Inspector.width == 0 || panel.Inspector.height >= 286, "inspector bounds");
                Check(panel.ToolY + 40 <= panel.Height - 29, "transport bounds");
                Check(panel.Preview.xMax <= panel.Inspector.x, "split overlap");
                if (focus == View.GimmickFocus.Preview) Check(panel.Rows == 0, "preview focus");
                else Check(panel.Rows >= 4 && panel.GridY + panel.Rows*36 <= panel.Height - 29, "timeline bounds");
                if (preview || focus == View.GimmickFocus.Timeline)
                    Check(panel.TrackWidth == panel.Width, "full width timeline");
            }
            foreach (int sign in new[] { -1, 1 })
            {
                var vertical = new Vector2(0, sign * 3);
                var horizontal = new Vector2(sign * 3, 0);
                Check(View.ChartEditorView.GimmickWheel(vertical, true, false, false) == (sign, 0, 0), "shift pan");
                Check(View.ChartEditorView.GimmickWheel(horizontal, true, false, false) == (sign, 0, 0), "shift horizontal");
                Check(View.ChartEditorView.GimmickWheel(horizontal, false, false, false) == (sign, 0, 0), "horizontal pan");
                Check(View.ChartEditorView.GimmickWheel(vertical, false, false, true) == (sign, 0, 0), "ruler");
                Check(View.ChartEditorView.GimmickWheel(vertical, false, false, false) == (0, sign, 0), "tracks");
                Check(View.ChartEditorView.GimmickWheel(vertical, false, true, false) == (0, 0, sign), "zoom");
            }
            string root = Path.Combine(Path.GetTempPath(), "ic-ge1-" + Guid.NewGuid().ToString("N"));
            string dir = Directory.CreateDirectory(Path.Combine(root, "Demo")).FullName;
            try
            {
                CheckPreviewParticles(root,dir);
                CheckObjects(root,dir);
                var path = Path.Combine(dir, "ENCORE.icc");
                File.WriteAllText(path, "0,3,0,b:120|t:0|v:undefined|s:undefined\n10000,0,1,\n");
                File.WriteAllText(Path.Combine(dir, "info.json"), "{\"name\":\"Demo\",\"bpm_display\":\"120\"}");
                GimmickDocument Open() => new GimmickDocument(path, root);
                var d = Open();
                Check(!d.Dirty && !File.Exists(d.Target), "new");
                CheckCanvas(Open());
                CheckAdvanced(Open(),root);
                CheckTrackTools(d);
                string global = Path.Combine(dir, "global.vsm");
                string source = "\uFEFF!obj:obj_custom_gimmick\r\n# note\n  (1:5:2), 1,linear,_, 30 ,camrotx,-1 // test\r\n" +
                    "opaque\nmpf\n1,2,callback";
                File.WriteAllText(global, source, new System.Text.UTF8Encoding(false));
                d = Open();
                var clip = d.Tracks.Single().Events.Single();
                Check(clip.Count == 3 && clip.Last == 6 && d.Shared && d.Unparsed == 1, "loop");
                var fields = clip.At(2);
                fields[4] = "45";
                string live = d.PreviewText(clip, fields);
                Check(!d.Dirty && !d.CanUndo && d.Text == source && live.Contains("45,camrotx"), "live without history");
                var invalid = (string[])fields.Clone();
                invalid[4] = "-";
                Check(d.PreviewText(clip, invalid) == null && !d.Dirty, "partial input");
                Check(View.ChartEditorView.ValidLoop(0, 200, 200) &&
                    !View.ChartEditorView.ValidLoop(0, 199, 500) &&
                    !View.ChartEditorView.ValidLoop(50, 600, 500) &&
                    !View.ChartEditorView.ValidLoop(0, double.NaN, 500), "loop bounds");
                d.Put(clip, fields);
                Check(d.Text == source.Replace("1:5", "2:6").Replace(" 30 ", " 45 "), "lossless");
                d.History(false);
                Check(!d.Dirty && d.Text == source, "undo");
                d.History(true);
                var added = d.Put(null, "0,0,linear,1,1,cam3d,-1".Split(','));
                Check(d.Text.Contains("\r\nmods\r\n0,0"), "mpf boundary");
                d.Delete(added);
                d.History(false);
                CheckGroupsAndBatch(d);
                CheckPlotsAndLoops(d,VscParser.ParseFile(path));
                d.WriteDraft();
                var restored = Open();
                Check(restored.Text == d.Text && restored.Dirty, "draft");
                var app = new App.AppController(root);
                app.Boot("Demo", "ENCORE");
                var chart = VscParser.ParseFile(path);
                Check(app.StartEditorTest(app.CurrentSong, "ENCORE", chart, 100, true,
                    new App.EditorPreviewSources(restored)) && app.Vsm.HasTrack("cam3d"), "memory preview");
                Check(app.ReloadCurrentChart() && app.Vsm.HasTrack("cam3d"), "restart");
                app.OpenChartEditor();
                Check(app.StartEditorTest(app.CurrentSong, "ENCORE", chart, null, false)
                    && !app.Vsm.HasTrack("cam3d"), "disk preview");
                restored.Save();
                Check(!restored.Shared && !restored.Dirty && Open().Text == restored.Text &&
                    File.ReadAllBytes(global).SequenceEqual(System.Text.Encoding.UTF8.GetBytes(source)), "shared source");
                restored.Change(restored.Text + "# saved\n");
                restored.Save();
                Check(Directory.GetFiles(Path.Combine(root, "backups"), "*.vsm", SearchOption.AllDirectories).Length == 1, "backup");
                restored.Change("new");
                File.WriteAllText(restored.Target, "external");
                try { restored.Save(); throw new Exception("GE1 overwrote external change"); }
                catch (IOException) { Check(File.ReadAllText(restored.Target) == "external", "conflict"); }
                Debug.Log("GE1 / GE2 / GE2.1 / GE2.2 / GE2.3 / GE2.4 workspace and editor preview checks passed");
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
