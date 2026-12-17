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

        public static void Run()
        {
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
                var path = Path.Combine(dir, "ENCORE.icc");
                File.WriteAllText(path, "0,3,0,b:120|t:0|v:undefined|s:undefined\n10000,0,1,\n");
                File.WriteAllText(Path.Combine(dir, "info.json"), "{\"name\":\"Demo\",\"bpm_display\":\"120\"}");
                GimmickDocument Open() => new GimmickDocument(path, root);
                var d = Open();
                Check(!d.Dirty && !File.Exists(d.Target), "new");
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
