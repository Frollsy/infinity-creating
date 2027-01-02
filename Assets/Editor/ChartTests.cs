using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    /// <summary>
    /// Batch-mode verification:
    ///  1. parse every .vsc under Custom Songs and compare event/note counts against
    ///     StreamingAssets/oracle.tsv (produced by the Python reference reader);
    ///  2. run the headless autoplay simulation on a few charts and assert a perfect run
    ///     (all acrit, score == 1,010,000, combo == note count).
    /// </summary>
    public static class ChartTests
    {
        [MenuItem("Infinity/Creating/Run chart tests")]
        public static void RunAll()
        {
            var sb = new StringBuilder();
            int parsed = 0, parseErrors = 0, compared = 0, mismatches = 0;

            var songs = ChartLibrary.Scan(ChartLibrary.DefaultRoot);
            sb.AppendLine("songs=" + songs.Count);

            var oracle = LoadOracle();
            sb.AppendLine("oracle rows=" + oracle.Count);

            foreach (var song in songs)
            {
                double bpmDisplay = ParseBpm(song.BpmDisplay);
                foreach (var diff in song.Difficulties)
                {
                    string path = ChartLibrary.DifficultyPath(song, diff);
                    VscChart chart;
                    try
                    {
                        chart = VscParser.ParseFile(path);
                        parsed++;
                    }
                    catch (Exception ex)
                    {
                        parseErrors++;
                        sb.AppendLine("PARSE ERROR " + song.FolderRel + "/" + diff + ": " + ex.Message);
                        continue;
                    }

                    var session = new Play.PlaySession { Autoplay = true };
                    session.Build(chart, bpmDisplay > 1 ? bpmDisplay * 2 : 240);

                    string key = song.FolderRel + "/" + diff;
                    string warn = chart.Warnings.Count > 0 ? " warnings=" + chart.Warnings.Count : string.Empty;
                    if (warn.Length > 0) sb.AppendLine("WARN " + key + warn);

                    if (oracle.TryGetValue(key, out var expected))
                    {
                        compared++;
                        if (expected.Events != chart.Events.Count || expected.NoteCount != session.NoteCount)
                        {
                            mismatches++;
                            sb.AppendLine(string.Format(
                                "MISMATCH {0}: events {1}/{2} noteCount {3}/{4}",
                                key, chart.Events.Count, expected.Events, session.NoteCount, expected.NoteCount));
                        }
                    }
                }
            }

            sb.AppendLine($"parsed={parsed} parseErrors={parseErrors} compared={compared} mismatches={mismatches}");

            // ---- autoplay assertion on a handful of charts
            string[] probe = { "APO/ENCORE", "APO/Finale", "BLOM/FINALE", "Self/ENCORE" };
            foreach (string key in probe)
            {
                int slash = key.LastIndexOf('/');
                string folder = key.Substring(0, slash);
                string diff = key.Substring(slash + 1);
                var song = songs.Find(s => s.FolderRel == folder);
                if (song == null) { sb.AppendLine("PROBE SKIP " + key); continue; }

                var chart = VscParser.ParseFile(ChartLibrary.DifficultyPath(song, diff));
                double bpmDisplay = ParseBpm(song.BpmDisplay);
                var session = new Play.PlaySession { Autoplay = true };
                session.Build(chart, bpmDisplay > 1 ? bpmDisplay * 2 : 240);

                double maxT = 0;
                foreach (var e in chart.Events)
                {
                    maxT = Math.Max(maxT, e.Ms);
                    if (e.Type == 2) maxT = Math.Max(maxT, e.End);
                }

                for (double t = 0; t <= maxT + 3000; t += 1.0)
                    session.Update(t, new bool[4], new bool[4]);

                bool perfect = session.Miss == 0 && session.Good == 0 && session.Great == 0
                               && session.Crit == 0 && session.Acrit == session.NoteCount;
                sb.AppendLine(string.Format(
                    "PROBE {0}: notes={1} acrit={2} crit={3} great={4} good={5} miss={6} combo={7} score={8:F1} perfect={9}",
                    key, session.NoteCount, session.Acrit, session.Crit, session.Great, session.Good,
                    session.Miss, session.MaxCombo, session.Score, perfect));
            }

            CheckChartStats(sb);
            CheckChartEditor(sb);
            CheckGimmickOffset(sb);
            CheckGimmickCrop(sb);
            CheckGimmickProxySampling(sb);
            CheckRenderPriority(sb);
            CheckMineJudgement(sb);
            CheckHoldJudgement(sb);
            CheckMissEffectFlags(sb);
            CheckHoldVisualState(sb);
            CheckOffsetSign(sb);
            CheckComboDustOffsets(sb);
            CheckHudReference(sb);
            CheckPressIndicator(sb);
            CheckFocusPolicy(sb);
            CheckPauseTransition(sb);
            CheckEndSequence(sb);
            CheckFcAcEffect(sb);
            CheckHitIndicatorFade(sb);
            CheckMultiHitBatch(sb);
            CheckBumperLaneArbitration(sb);
            CheckWideBumper(sb);
            CheckWideBumperInd7(sb);
            CheckProxyDepth(sb);
            CheckChartRootsAndVdf(sb);
            CheckSongPackage(sb);
            CheckSongPackCategories(sb);
            CheckSourceTextEncoding(sb);
            CheckSongQuery(sb);
            CheckSettingsClamp(sb);
            CheckSettingsLayout(sb);
            CheckKeyBindings(sb);
            CheckExternalStorageSchema(sb);
            CheckResourceCachingAndAutoMode(sb);
            CheckBackgroundParticles(sb);
            CheckNoteMotionMods(sb);
            CheckPlayfieldAlphaMods(sb);
            CheckGimmickText(sb);
            CheckTextCorpus(sb);
            CheckProxyOuterComposition(sb);
            CheckProxyPostProcess(sb);
            CheckGimmickGlow(sb);
            CheckGimmickRecolor(sb);
            CheckGimmickColorise(sb);
            CheckGimmickHue(sb);
            CheckAngelstarChecker(sb);
            CheckGimmickSlash(sb);
            CheckGimmickSideThings(sb);
            CheckDistortedFateGimmick(sb);
            CheckGimmickStar(sb);
            CheckGimmickFirework(sb);
            CheckPlauditeBurst(sb);
            CheckGimmickScreenCover(sb);
            CheckScreenInvert(sb);
            CheckGameplayCamera(sb);
            GimmickEditorChecks.Run();
            sb.AppendLine("gimmick editor checks failed=0");
            CheckJumptoBeat(sb);
            CheckReusableSamplers(sb);
            CheckVsmJacketCompatibility(sb);
            CheckVsmModComments(sb);
            CheckVscTimingGroups(sb);
            CheckGroupScopedMods(sb);
            CheckVsmCorpus(sb);
            CheckNoteMotionCorpus(sb);
            CheckVspCatalogAndImages(sb);
            CheckVspCorpus(sb);
            CheckChartReloadAndLibrary(sb);
            CheckResultEndTime(sb);
            CheckAppFlow(sb);
            CheckCaptureArguments(sb);
            CheckAudioClockSmoothing(sb);
            CheckPreviewLatency(sb);
            CheckSongPreview(sb);
            CheckChartSources(sb);
            CheckCalibration(sb);
            CheckFieldRotation(sb);
            CheckNoteAnchor(sb);
            CheckSetResolution(sb);
            CheckGimmickMask(sb);
            CheckGimmickSine(sb);
            CheckGimmickTrapezoid(sb);
            CheckGimmickMpf(sb);

            string outPath = Path.Combine(Directory.GetCurrentDirectory(), "TestReport.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log("[Infinity/Creating] test report written to " + outPath + "\n" + sb);
        }

        public static void RunSongPackChecks()
        {
            var report = new StringBuilder();
            CheckSongPackage(report);
            CheckSongPackCategories(report);
            string results = report.ToString();
            Debug.Log("[Infinity/Creating] song pack checks\n" + results);
            if (results.Contains("-> FAIL")) throw new InvalidOperationException("Song pack checks failed.");
        }

        public static void RunCameraChecks()
        {
            var report = new StringBuilder();
            if (!CheckGameplayCamera(report) || !CheckScreenInvert(report))
                throw new InvalidOperationException(report.ToString());
            Debug.Log(report.ToString());
        }

        static bool CheckGameplayCamera(StringBuilder report)
        {
            var t = VsmTimeline.Parse("!obj:obj_custom_gimmick\n" +
                "0,0,linear,1,1,cam3d,-1\n0,4,linear,0,360,camroty,-1\n" +
                "2,0,linear,90,90,camfov,-1\n3,0,linear,0,0,cam3d,-1\n",
                new VscChart(), 120);
            var mods = new Play.ModValueStore();
            Play.CameraGimmick At(double ms) => Play.CameraGimmick.Sample(t, mods, ms);
            var middle = At(1000);
            bool ok = !t.HasProxyEvents && !At(0).Active && middle.Active &&
                Math.Abs(middle.Distance - 90) < 1e-6 && middle.RotY == 180 &&
                !At(1500).Active && At(500).RotY == 90 && Math.Abs(At(500).Distance - 180) < 1e-6;
            mods.Write("camzoom", 2);
            mods.Write("camfov", 180);
            ok &= At(500).Zoom == 2 && At(500).Fov == 150 &&
                Play.ModDefaults.TryGet("camzoom", out double zoom) && zoom == 1;
            foreach (double scroll in new[] { -2.0, 2.0 })
            {
                double Limit(double pad) => Play.NoteMotion.FutureDistance(0, 0, 0, 2,
                    scroll, 0, 0, 0, pad);
                ok &= Math.Abs(Limit(600) - Limit(0) - 3000) < 1e-5;
            }
            report.AppendLine($"gameplay camera sampling, rewind, script, projection and culling={ok}");
            return ok;
        }

        public static void RunScreenInvertChecks()
        {
            var report = new StringBuilder();
            bool ok = CheckScreenInvert(report);
            Debug.Log(report.ToString());
            if (!ok) throw new InvalidOperationException("Screen invert checks failed.");
        }

        static bool CheckScreenInvert(StringBuilder report)
        {
            var timeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n" +
                "0,0,linear,1,1,FX_invert,-1\n" +
                "1,0,linear,2,2,fx_invert,-1\n" +
                "2,1,linear,0.5,0,fx_invert,-1\n" +
                "4,0,linear,-1,-1,fx_invert,-1\n" +
                "5,0,linear,1,1,fx_invert,0\n", new VscChart(), 120);
            const string mod = VsmTimeline.ScreenInvertMod;
            bool timelineOk = timeline.ValueAt(mod, -1, 0) == 0 &&
                timeline.ValueAt(mod, 0, 0) == 1 && timeline.ValueAt(mod, 500, 0) == 1 &&
                timeline.ValueAt(mod, 1499, 0) == 1 && timeline.ValueAt(mod, 1500, 0) == 0 &&
                timeline.ValueAt(mod, 3000, 0) == 0;
            var mods = new Play.ModValueStore();
            mods.Write(mod, 1);
            mods.Write(mod, 0.5);
            bool retained = mods.Read(timeline, mod, 1200, 0) == 1;
            mods.Refresh(timeline, 1499, 1500);
            bool reset = mods.Read(timeline, mod, 1500, 0) == 0;
            report.AppendLine($"screen invert timeline={timelineOk} ignores invalid script writes={retained} end write={reset}");
            return timelineOk && retained && reset;
        }

        public static void RunCg3Checks()
        {
            RunCg2Checks();
            var sample = new View.NoteSkinView();
            var timeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n" +
                "1,4,linear,0,1,uimode,-1\n2,0,linear,_,4,changeskin,-1\n" +
                "3,0,linear,0,_,uimode,-1\n4,0,linear,_,0,changeskin,-1\n",new VscChart(),120);
            void Check(double ms, bool enabled, bool ui, int skin)
            {
                sample.Sample(timeline,ms,enabled);
                if (sample.LegacyUi != ui || sample.Skin != skin)
                    throw new InvalidOperationException($"CG3 {ms} UI={sample.LegacyUi} skin={sample.Skin}");
            }
            Check(499,true,false,0);
            Check(500,true,true,0);
            Check(1000,false,true,0);
            Check(1000,true,true,4);
            Check(1500,true,false,4);
            Check(2000,true,false,0);
            Check(1000,true,true,4);
            Check(0,true,false,0);
            var bg = VsmTimeline.Parse("!obj:obj_custom_gimmick\n1,4,linear,0,1,bgparticles200,-1\n" +
                "3,0,linear,0,_,bgparticles200,-1\n",new VscChart(),120);
            if (bg.ValueAt("bgparticles200", 500, 0) != 1 || bg.ValueAt("bgparticles200", 1500, 1) != 0)
                throw new InvalidOperationException("CG3 background callback");
            Debug.Log("CG3 checks passed");
        }

        public static void RunCg2Checks()
        {
            RunCg1Checks();
            var shader = Shader.Find("Hidden/InfinityCreating/Crt");
            if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("CRT shader");
            var view = new View.ProxyCompositeView();
            var timeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,2,linear,0,2,fx_crt,-1\n",new VscChart(),120);
            try
            {
                view.BeginFrame(timeline,499,true,true);
                if (view.CrtEnabled) throw new InvalidOperationException("CRT early");
                view.BeginFrame(timeline,500,true,true,false,true);
                if (!view.CrtEnabled) throw new InvalidOperationException("CRT threshold");
                view.BeginFrame(timeline,501,true,true,false,true,false);
                if (view.CrtEnabled) throw new InvalidOperationException("CRT non-base gate");
                view.PostProcessEnabled = false;
                view.BeginFrame(timeline,501,true,true);
                if (view.CrtEnabled) throw new InvalidOperationException("CRT preview gate");
            }
            finally { view.Dispose(); }
            Debug.Log("CG2 checks passed");
        }

        public static void RunCg1Checks()
        {
            void Require(bool ok,string item)
            {
                if (!ok) throw new InvalidOperationException("CG1 "+item);
            }
            Play.ProxyPostProcessSettings Sample(string body,double ms=0) =>
                Play.ProxyPostProcessSettings.Sample(VsmTimeline.Parse("!obj:obj_custom_gimmick\n"+body,new VscChart(),120),ms);
            Require(Math.Abs(Sample("0,2,linear,0,1,fx_inv,-1\n",500).Invert-.5f)<1e-5,"invert tween");
            Require(Sample("0,0,linear,2,2,fx_inv,-1\n").Invert==2,"unclamped invert");
            Require(Sample("0,0,linear,1,1,fx_invert,-1\n").Invert==0,"legacy isolation");
            foreach (var wave in new[]{"sin","cos","tan"})
            {
                string row="0,0,linear,1,1,"+wave+"a,-1\n";
                Require(Sample(row).HasMainEffect && !Sample(row+"0,0,linear,0,0,"+wave+"p,-1\n").HasMainEffect,wave);
            }
            var report=new StringBuilder();
            CheckProxyPostProcess(report);
            Debug.Log(report.ToString());
            Require(report.ToString().Contains("proxy post-process checks failed=0"),"postprocess regression");
            RunScreenInvertChecks();
            var shader=Shader.Find("InfinityCreating/ProxyPostProcess");
            Require(shader!=null && shader.isSupported && !UnityEditor.ShaderUtil.ShaderHasError(shader),"shader");
            var mat=new Material(shader);
            var src=new Texture2D(64,64,TextureFormat.RGBA32,false,true) { filterMode=FilterMode.Point };
            var dst=RenderTexture.GetTemporary(64,64,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            var read=new Texture2D(64,64,TextureFormat.RGBA32,false,true);
            var old=RenderTexture.active;
            try
            {
                for (int y=0;y<64;y++) for (int x=0;x<64;x++)
                    src.SetPixel(x,y,new Color(x/63f,y/63f,.25f));
                src.Apply();
                Color Pixel()
                {
                    Graphics.Blit(src,dst,mat);
                    RenderTexture.active=dst;
                    read.ReadPixels(new Rect(0,0,64,64),0,0);
                    return read.GetPixel(8,8);
                }
                var origin=Pixel();
                mat.SetFloat("_FxInv",.5f);
                var mid=Pixel();
                Require(Mathf.Abs(mid.r-.5f)+Mathf.Abs(mid.g-.5f)+Mathf.Abs(mid.b-.5f)<.02f,"half invert");
                mat.SetFloat("_FxInv",1);
                var inv=Pixel();
                Require(Mathf.Abs(inv.r+origin.r-1)<.01f && Mathf.Abs(inv.g+origin.g-1)<.01f,"full invert");
                mat.SetFloat("_FxInv",0);
                mat.SetVector("_Move",new Vector4(-1.25f,-1.25f,0,0));
                var neg=Pixel();
                mat.SetVector("_Move",new Vector4(.75f,.75f,0,0));
                var pos=Pixel();
                Require(neg.r>.8f && neg.g>.8f && (neg-pos).maxColorComponent<.01f &&
                    (pos-neg).maxColorComponent<.01f,"signed wrap");
                mat.SetVector("_Move",Vector4.zero);
                foreach (var wave in new[]{"_Sin","_Cos","_Tan"})
                {
                    mat.SetVector(wave,new Vector4(1,1,.18f,0));
                    var moved=Pixel();
                    Require(Mathf.Abs(moved.r-origin.r)+Mathf.Abs(moved.g-origin.g)>.01f,wave+" displacement");
                    mat.SetVector(wave,Vector4.zero);
                }
                Debug.Log("CG1 GPU inversion, signed wrap and wave displacement passed");
            }
            finally
            {
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(dst);
                UnityEngine.Object.DestroyImmediate(mat);
                UnityEngine.Object.DestroyImmediate(src);
                UnityEngine.Object.DestroyImmediate(read);
            }
        }

        public static void RunProxyPostProcessDiagnostics()
        {
            var shader = Shader.Find("InfinityCreating/ProxyPostProcess");
            Debug.Log($"[Infinity/Creating] proxy shader found={shader != null} "
                + $"supported={shader != null && shader.isSupported}");
            if (shader == null) return;
            foreach (var message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
            {
                Debug.Log($"[Infinity/Creating] proxy shader {message.platform} "
                    + $"{message.severity} {message.file}:{message.line}: {message.message}");
            }
        }

        public static void RunGimmickSineDiagnostics()
        {
            var sb = new StringBuilder();
            CheckGimmickSine(sb);
            Debug.Log("[Infinity/Creating] sine diagnostics\n" + sb);
        }

        public static void RunGimmickTrapezoidDiagnostics()
        {
            var sb = new StringBuilder();
            CheckGimmickProxySampling(sb);
            CheckGimmickTrapezoid(sb);
            Debug.Log("[Infinity/Creating] trapezoid diagnostics\n" + sb);
        }

        public static void BuildTrapezoidValidated()
        {
            var report = new StringBuilder();
            CheckGimmickProxySampling(report);
            CheckGimmickTrapezoid(report);
            string diagnostics = report.ToString();
            Debug.Log(diagnostics);
            if (!diagnostics.Contains("proxy trapezoid checks failed=0")
                || !diagnostics.Contains("angle trapezoid=PASS"))
                throw new InvalidOperationException("Proxy trapezoid regression.");
            BuildScript.Build();
        }

        public static void RunGimmickMpfDiagnostics()
        {
            var sb = new StringBuilder();
            CheckGimmickMpf(sb);
            Debug.Log("[Infinity/Creating] mpf diagnostics\n" + sb);
        }

        public static void RunGimmickRecolorDiagnostics()
        {
            var sb = new StringBuilder();
            CheckGimmickRecolor(sb);
            Debug.Log("[Infinity/Creating] recolor diagnostics\n" + sb);
        }

        public static void RunGimmickColoriseDiagnostics()
        {
            var sb = new StringBuilder();
            CheckGimmickColorise(sb);
            Debug.Log("[Infinity/Creating] colorise diagnostics\n" + sb);
        }

        public static void RunGimmickHueDiagnostics()
        {
            var sb = new StringBuilder();
            CheckGimmickHue(sb);
            Debug.Log("[Infinity/Creating] hue diagnostics\n" + sb);
        }

        public static void RunGimmickScreenCoverDiagnostics()
        {
            var sb = new StringBuilder();
            CheckGimmickScreenCover(sb);
            Debug.Log("[Infinity/Creating] screen cover diagnostics\n" + sb);
        }

        public static void RunPlauditeBurstDiagnostics()
        {
            var sb = new StringBuilder();
            CheckPlauditeBurst(sb);
            Debug.Log("[Infinity/Creating] plaudite burst diagnostics\n" + sb);
        }

        /// <summary>
        /// Mines (type 6/7) are dodges: letting go through the note is an A.CRITICAL, holding into it
        /// is a miss (obj_note_rendering_Step_0: last_held &lt; note.ms - timings[0]).
        /// </summary>
        static void CheckChartEditor(StringBuilder sb)
        {
            string root = Path.Combine(Path.GetTempPath(), "ic-editor-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string path = Path.Combine(root, "ENCORE.icc");
                string sidecar = Path.Combine(root, "ENCORE.vsm");
                const string source = "\uFEFF// source\r\n0,3,0,b:120|t:0|v:keep|s:keep\r\n" +
                    "250,2,0,1000 // early hold\r\n" +
                    "timinggroup(id=7,speed=1.4,noinput){ // group\r\n" +
                    "  density(400,240)\r\n  700,14,0 // fake wide mine\r\n}\r\n" +
                    "1000,11,3,keep // right wide strict\r\n";
                ChartDocument.WriteAtomic(path, source);
                ChartDocument.WriteAtomic(sidecar, "// untouched");
                var doc = new ChartDocument(path, 240, root);
                var moved = doc.Chart.Events.Single(e => e.Type == 11);
                double start = moved.Ms;
                moved.Ms += 500;
                doc.ChangeNotes(new[] { moved.SourceLine }, new[] { moved });
                doc.WriteDraft();
                var recovered = new ChartDocument(path, 240, root);
                bool beforeSave = File.ReadAllBytes(path).SequenceEqual(Encoding.UTF8.GetBytes(source)) &&
                    recovered.Dirty && recovered.Text == doc.Text;
                doc.Undo();
                bool undo = doc.Text == source;
                doc.Redo();
                doc.PutBpm(0, 150, doc.Chart.Events.First().SourceLine);
                doc.PutGroup(7, -1.5, null, true);
                doc.PutDensity(7, 400, 300);
                doc.Save();
                var saved = new ChartDocument(path, 240, root);
                var group = saved.Chart.GroupOrNull(7);
                var resumed = new Play.PlaySession { Autoplay = true };
                resumed.Build(saved.Chart, 240);
                resumed.SeekForEditor(start + 25);
                for (double t = start + 25; t <= 2000; t++)
                    resumed.Update(t, new bool[4], new bool[4]);
                bool ok = beforeSave && undo && !saved.Dirty && saved.Chart.Warnings.Count == 0 &&
                    saved.Text.StartsWith("\uFEFF// source\r\n", StringComparison.Ordinal) &&
                    saved.Text.Contains("b:150|t:0|v:keep|s:keep") && saved.Text.Contains("1500,11,3,keep // right wide strict") &&
                    saved.Chart.Events.Any(e => e.Type == 14 && e.GroupId == 7) &&
                    group.NoInput && group.Speed == -1.5 && group.DensityAt(500, 150) == 300 &&
                    File.ReadAllText(sidecar) == "// untouched" && resumed.NoteCount == 1 && resumed.Acrit == 1;
                sb.AppendLine("CHART EDITOR " + (ok ? "OK" : "FAIL") + " draft/undo/roundtrip/wide/group/suffix");
            }
            finally
            {
                foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.Delete(file);
                foreach (string child in Directory.GetDirectories(root, "*", SearchOption.AllDirectories)
                             .OrderByDescending(path => path.Length)) Directory.Delete(child);
                Directory.Delete(root);
            }
        }

        static void CheckMineJudgement(StringBuilder sb)
        {
            int fail = 0;

            Play.PlaySession Run(bool holdThrough)
            {
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 6, Lane = 0 });
                var s = new Play.PlaySession();
                s.Build(chart, 240);
                var held = new bool[4];
                var pressed = new bool[4];
                for (double t = 0; t <= 1500; t += 1.0)
                {
                    held[0] = holdThrough;
                    s.Update(t, held, pressed);
                    pressed[0] = false;
                }
                return s;
            }

            var dodge = Run(false);
            bool dodgeOk = dodge.Acrit == 1 && dodge.Miss == 0;
            if (!dodgeOk) fail++;
            sb.AppendLine($"MINE dodge (key released): {dodge.Acrit} acrit / {dodge.Miss} miss -> " + (dodgeOk ? "ok" : "FAIL"));

            var held = Run(true);
            bool heldOk = held.Miss == 1 && held.Acrit == 0;
            if (!heldOk) fail++;
            sb.AppendLine($"MINE held through: {held.Acrit} acrit / {held.Miss} miss -> " + (heldOk ? "ok" : "FAIL"));

            sb.AppendLine("mine checks failed=" + fail);
        }

        /// <summary>
        /// Hold structure (obj_pressed_holds_Step_0): a held hold is all acrit, and a hold dropped
        /// early still misses the remaining pieces (so the chart can finish).
        /// </summary>
        static void CheckHoldJudgement(StringBuilder sb)
        {
            int fail = 0;

            Play.PlaySession Run(double releaseAt)
            {
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 2, Lane = 0, End = 2000 });
                var s = new Play.PlaySession();
                s.Build(chart, 240);          // 240 BPM -> 250ms per beat -> parts = floor((1000-150)/250) = 3
                var held = new bool[4];
                var pressed = new bool[4];
                for (double t = 0; t <= 3000; t += 1.0)
                {
                    bool down = t >= 900 && t < releaseAt;
                    // emulate a key edge so the head press registers once
                    pressed[0] = down && !held[0];
                    held[0] = down;
                    s.Update(t, held, pressed);
                }
                return s;
            }

            var full = Run(3000);
            bool fullOk = full.Acrit == 5 && full.Miss == 0 && full.IsComplete();
            if (!fullOk) fail++;
            sb.AppendLine($"HOLD held through: acrit={full.Acrit} miss={full.Miss} complete={full.IsComplete()} -> " + (fullOk ? "ok" : "FAIL"));

            var dropped = Run(1400);
            bool droppedOk = dropped.Acrit == 2 && dropped.Good == 1 && dropped.Miss == 2 && dropped.IsComplete();
            if (!droppedOk) fail++;
            sb.AppendLine($"HOLD dropped early: acrit={dropped.Acrit} good={dropped.Good} miss={dropped.Miss} complete={dropped.IsComplete()} -> " + (droppedOk ? "ok" : "FAIL"));

            sb.AppendLine("hold checks failed=" + fail);
        }

        /// <summary>
        /// obj_note_rendering_Step_0 passes indicator=true, squares=false, dust=false for passive
        /// misses. A miss caused by an active but too-early press still passes all three flags.
        /// </summary>
        static void CheckMissEffectFlags(StringBuilder sb)
        {
            var passiveChart = new VscChart();
            passiveChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var passive = new Play.PlaySession();
            passive.Build(passiveChart, 240);
            passive.Update(1300, new bool[4], new bool[4]);
            bool passiveOk = passive.JudgementsThisUpdate.Count == 1
                             && passive.JudgementsThisUpdate[0].Judge == Play.Judge.Miss
                             && passive.JudgementsThisUpdate[0].Indicator
                             && !passive.JudgementsThisUpdate[0].Particles
                             && !passive.JudgementsThisUpdate[0].Dust;

            var activeChart = new VscChart();
            activeChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var active = new Play.PlaySession();
            active.Build(activeChart, 240);
            active.Update(800, new[] { true, false, false, false }, new[] { true, false, false, false });
            bool activeOk = active.JudgementsThisUpdate.Count == 1
                            && active.JudgementsThisUpdate[0].Judge == Play.Judge.Miss
                            && active.JudgementsThisUpdate[0].Indicator
                            && active.JudgementsThisUpdate[0].Particles
                            && active.JudgementsThisUpdate[0].Dust;

            int fail = (passiveOk ? 0 : 1) + (activeOk ? 0 : 1);
            sb.AppendLine($"MISS effects passive-indicator-only={passiveOk} active-full={activeOk}");
            sb.AppendLine("miss effect checks failed=" + fail);
        }

        static void CheckHoldVisualState(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 1000, Type = 2, Lane = 0, End = 2500 });
            var session = new Play.PlaySession();
            session.Build(chart, 240);
            var note = session.Lanes[0][0];

            session.Update(900, new bool[4], new bool[4]);
            bool brightBefore = !session.IsHoldDimmed(note);

            session.Update(1000, new[] { true, false, false, false }, new[] { true, false, false, false });
            bool brightHeld = !session.IsHoldDimmed(note);

            session.Update(1200, new bool[4], new bool[4]);
            bool dimmedAfterRelease = session.IsHoldDimmed(note);

            session.Update(1300, new[] { true, false, false, false }, new[] { true, false, false, false });
            bool remainsDimmed = session.IsHoldDimmed(note);

            bool ok = brightBefore && brightHeld && dimmedAfterRelease && remainsDimmed;
            if (!ok)
                sb.AppendLine($"HOLD visual before={brightBefore} held={brightHeld} "
                              + $"released={dimmedAfterRelease} reconnected={remainsDimmed} -> FAIL");
            else
                sb.AppendLine("HOLD visual bright -> dimmed on release -> remains dimmed after reconnect -> ok");
            sb.AppendLine("hold visual checks failed=" + (ok ? 0 : 1));
        }

        /// <summary>
        /// Offset sign, matching the game's cc.offset_ms: judgement reads
        /// <c>currentms - op_timing_offset</c>, so a positive timing offset delays the chart (what you
        /// need when the audio output lags). Visuals add op_visual_offset on top of that.
        /// </summary>
        static void CheckOffsetSign(StringBuilder sb)
        {
            int fail = 0;

            var fake = new FakeClock { NowMs = 1000 };
            var app = new App.AppController(ChartLibrary.DefaultRoot, fake)
            {
                TimingOffsetMs = 40,
                VisualOffsetMs = 10,
            };

            bool judgeOk = Math.Abs(app.JudgeTimeMs - 960) < 0.001;
            bool visualOk = Math.Abs(app.VisualTimeMs - 950) < 0.001;
            if (!judgeOk) fail++;
            if (!visualOk) fail++;
            sb.AppendLine($"OFFSET judge={app.JudgeTimeMs:F0} visual={app.VisualTimeMs:F0} -> "
                          + (judgeOk && visualOk ? "ok" : "FAIL"));

            // a hit 40ms late must be perfect once the timing offset is +40
            Play.PlaySession Hit(double offset)
            {
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
                var s = new Play.PlaySession();
                s.Build(chart, 240);
                var held = new bool[4];
                var pressed = new bool[4];
                s.Update(0, held, pressed);
                held[0] = true;
                pressed[0] = true;
                s.Update(1040 - offset, held, pressed);   // the press lands 40ms late
                return s;
            }

            var shifted = Hit(40);
            var raw = Hit(0);
            bool shiftOk = shifted.Acrit == 1 && raw.Acrit == 0 && raw.Crit == 1;
            if (!shiftOk) fail++;
            sb.AppendLine($"OFFSET late hit: +40 -> acrit={shifted.Acrit}; none -> acrit={raw.Acrit} crit={raw.Crit} "
                          + (shiftOk ? "ok" : "FAIL"));

            sb.AppendLine("offset checks failed=" + fail);
        }

        /// <summary>
        /// o_combodisplay's dust sits at 160 +/- (string_width(combo_text) / 2 + 6).
        /// The sprite font advance is 15 - 7 = 8px, including the trailing separation.
        /// </summary>
        static void CheckComboDustOffsets(StringBuilder sb)
        {
            int[] combos = { 1, 10, 482, 3236 };
            float[] expected = { 10f, 14f, 18f, 22f };
            int fail = 0;
            for (int i = 0; i < combos.Length; i++)
            {
                float actual = View.HudView.ComboDustOffset(combos[i]);
                bool ok = Math.Abs(actual - expected[i]) < 0.001f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "COMBO dust combo={0} offset={1:0.#} expected={2:0.#} -> {3}",
                    combos[i], actual, expected[i], ok ? "ok" : "FAIL"));
            }
            sb.AppendLine("combo dust checks failed=" + fail);
        }

        /// <summary>
        /// The HUD pieces ported from cc_Draw_0 / cc_Draw_64 / o_combodisplay / cc_Create_0:
        /// the EX score line, the FC / all-critical / autoplay lamps, the judgement tally, the
        /// pacemaker grade table and the op_minusscore combo content switch.
        /// </summary>
        static void CheckHudReference(StringBuilder sb)
        {
            int fail = 0;

            // ---- pace bands: cc_Create_0.pace_update reads ">= edge && < next edge"
            double[] percents = { 0.0, 59.99, 60.0, 79.99, 80.0, 85.0, 90.0, 95.0, 98.0, 99.0,
                100.0, 100.4, 100.8, 100.9, 101.0 };
            int[] bandIndex = { 0, 0, 1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 };
            string[] bandLabel = { "E", "E", "D", "D", "C", "B", "A", "AA", "S", "S+", "SS", "SS+",
                "V", "V+", "VS" };
            double[] bandBase = { 0.0, 0.0, 60.0, 60.0, 80.0, 85.0, 90.0, 95.0, 98.0, 99.0, 100.0,
                100.4, 100.8, 100.9, 101.0 };
            for (int i = 0; i < percents.Length; i++)
            {
                var band = Play.PaceGrade.Evaluate(percents[i]);
                string expected = string.Format(CultureInfo.InvariantCulture, "+{0:0.00}%",
                    percents[i] - bandBase[i]);
                string actual = Play.PaceGrade.DeltaText(percents[i], band);
                bool ok = band.Index == bandIndex[i] && band.Label == bandLabel[i]
                          && Math.Abs(band.Base - bandBase[i]) < 1e-9
                          && actual == expected;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "PACE {0:0.00}% -> {1} {2} expected {3}->{4} delta={5} -> {6}",
                    percents[i], band.Index, band.Label, bandIndex[i], bandLabel[i], actual,
                    ok ? "ok" : "FAIL"));
            }

            bool colourOk = Play.PaceGrade.Evaluate(101.0).Rgb == 16777215
                            && Play.PaceGrade.Evaluate(10.0).Rgb == 8421504
                            && Play.PaceGrade.Evaluate(70.0).Rgb == 6776317;
            if (!colourOk) fail++;
            sb.AppendLine("PACE colours VS=white E=gray D=6776317 -> " + (colourOk ? "ok" : "FAIL"));

            // ---- running percentage: weights 101 / 100 / 75 / 50 / 0
            double pacePercent = Play.PaceGrade.Percent(4, 3, 2, 1, 1, 11);
            double paceExpected = (4 * 101.0 + 3 * 100.0 + 2 * 75.0 + 50.0) / 11.0;
            bool paceOk = Math.Abs(pacePercent - paceExpected) < 1e-9
                          && Play.PaceGrade.Percent(0, 0, 0, 0, 0, 0) == 0.0;
            if (!paceOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "PACE percent 4/3/2/1/1={0:0.0000} expected={1:0.0000} empty=0 -> {2}",
                pacePercent, paceExpected, paceOk ? "ok" : "FAIL"));

            // ---- session aggregates: gamescore, x_accuracy, pace percent
            var session = new Play.PlaySession
            {
                Acrit = 3, EarlyCrit = 1, LateCrit = 1, EarlyGreat = 2, EarlyGood = 1, EarlyMiss = 1,
            };
            session.AccuracySum = 3 * 100.0 + 2 * 100.0 + 2 * 75.0 + 50.0;
            session.AccuracyCount = 10;

            double expectedGameScore = 3 * 3.0 + 2 * 2.0 + 2.0;              // 15
            double expectedXAccuracy = (3 * 101.0 + 2 * 100.0 + 2 * 75.0 + 50.0) / 1.01 / 10.0;
            double expectedPace = (3 * 101.0 + 2 * 100.0 + 2 * 75.0 + 50.0) / 10.0;
            bool sessionOk = Math.Abs(session.GameScore - expectedGameScore) < 1e-9
                             && Math.Abs(session.XAccuracy - expectedXAccuracy) < 1e-9
                             && Math.Abs(session.PacePercent - expectedPace) < 1e-9
                             && Math.Abs(session.Accuracy - 70.0) < 1e-9;
            if (!sessionOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "SESSION game={0} expected={1} xacc={2:0.0000} expected={3:0.0000} pace={4:0.000} expected={5:0.000} acc={6:0.000} -> {7}",
                session.GameScore, expectedGameScore, session.XAccuracy, expectedXAccuracy,
                session.PacePercent, expectedPace, session.Accuracy, sessionOk ? "ok" : "FAIL"));

            // ---- FC / AC / autoplay lamps (cc_Draw_0 lines 20-38)
            int[] lampMasks =
            {
                View.HudView.FcIndicatorFrames(true, 0, 0, 0, false),
                View.HudView.FcIndicatorFrames(true, 0, 0, 0, true),
                View.HudView.FcIndicatorFrames(true, 0, 1, 0, false),
                View.HudView.FcIndicatorFrames(true, 0, 0, 2, true),
                View.HudView.FcIndicatorFrames(true, 1, 0, 0, true),
                View.HudView.FcIndicatorFrames(false, 0, 0, 0, true),
                View.HudView.FcIndicatorFrames(false, 2, 1, 1, false),
            };
            // cc_Draw_0 also draws the all-critical frame whenever good and great are both zero.
            int[] lampExpected = { 3, 7, 1, 5, 4, 4, 0 };
            for (int i = 0; i < lampMasks.Length; i++)
            {
                bool ok = lampMasks[i] == lampExpected[i];
                if (!ok) fail++;
                sb.AppendLine("HUD lamps case=" + i + " mask=" + lampMasks[i]
                              + " expected=" + lampExpected[i] + " -> " + (ok ? "ok" : "FAIL"));
            }

            // ---- cc_Draw_64: the autoplay badge fades in as the HUD fades out
            float[] uialphas = { 0f, 0.25f, 0.5f, 1f };
            float[] badgeAlphas = { 1f, 0.75f, 0.5f, 0f };
            for (int i = 0; i < uialphas.Length; i++)
            {
                float actual = View.HudView.AutoplayFixedAlpha(uialphas[i]);
                bool ok = Math.Abs(actual - badgeAlphas[i]) < 1e-5f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "HUD autoplay uialpha={0:0.00} alpha={1:0.00} expected={2:0.00} -> {3}",
                    uialphas[i], actual, badgeAlphas[i], ok ? "ok" : "FAIL"));
            }

            // ---- op_minusscore combo content
            string[] comboTexts =
            {
                View.HudView.ComboDisplayText(1, 482, 999999.6, 15, 12345.4, 97.5, 100.0),
                View.HudView.ComboDisplayText(2, 482, 999999.6, 15, 12345.4, 97.5, 100.0),
                View.HudView.ComboDisplayText(3, 482, 999999.6, 15, 12345.4, 97.5, 100.0),
                View.HudView.ComboDisplayText(4, 482, 999999.6, 15, 12345.4, 97.5, 100.0),
                View.HudView.ComboDisplayText(5, 482, 999999.6, 15, 12345.4, 97.5, 100.0),
                View.HudView.ComboDisplayText(6, 482, 999999.6, 15, 12345.4, 97.5, 100.0),
            };
            string[] comboExpected = { "482", "15", "1000000", "12345", "97.50", "100.00" };
            for (int i = 0; i < comboTexts.Length; i++)
            {
                bool ok = comboTexts[i] == comboExpected[i];
                if (!ok) fail++;
                sb.AppendLine("HUD combo mode=" + (i + 1) + " text=" + comboTexts[i]
                              + " expected=" + comboExpected[i] + " -> " + (ok ? "ok" : "FAIL"));
            }
            bool digitsOk = View.HudView.ComboDigits("100.00") == "10000"
                            && View.HudView.ComboDigits("97.50") == "9750"
                            && View.HudView.ComboDigits("482") == "482";
            if (!digitsOk) fail++;
            sb.AppendLine("HUD combo glyph filter -> " + (digitsOk ? "ok" : "FAIL"));

            // The dust origin follows the text actually shown: string_width(text)/2 + 6, where each
            // glyph advances 15 - 7 = 8px and the trailing separation still counts.
            string scoreText = View.HudView.ComboDisplayText(3, 58, 1010000.0, 0, 0, 0, 0);
            float dustScore = View.HudView.ComboDustOffsetForText(scoreText);
            float dustCombo = View.HudView.ComboDustOffset(58);
            bool dustOk = Math.Abs(dustScore - 34f) < 1e-4f          // 7 digits
                          && Math.Abs(dustCombo - 14f) < 1e-4f       // 2 digits
                          && Math.Abs(View.HudView.ComboDustOffsetForText("100.00") - 26f) < 1e-4f
                          && Math.Abs(View.HudView.ComboDustOffsetForText(string.Empty)) < 1e-4f
                          && dustScore > dustCombo;
            if (!dustOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "HUD combo dust text={0} offset={1:0.#} comboOffset={2:0.#} -> {3}",
                scoreText, dustScore, dustCombo, dustOk ? "ok" : "FAIL"));

            // ---- layout constants, straight from cc_Draw_0's draw calls
            bool layoutOk =
                Math.Abs(View.HudView.ExBoxX - 259f) < 1e-4f && Math.Abs(View.HudView.ExBoxY - 18f) < 1e-4f
                && Math.Abs(View.HudView.ExValueX - 295f) < 1e-4f && Math.Abs(View.HudView.ExValueY - 19f) < 1e-4f
                && Math.Abs(View.HudView.EscapeX - 38f) < 1e-4f && Math.Abs(View.HudView.EscapeY - 4f) < 1e-4f
                && Math.Abs(View.HudView.FcIndicatorX - 209f) < 1e-4f
                && Math.Abs(View.HudView.FcIndicatorY - 2f) < 1e-4f
                && Math.Abs(View.HudView.FcIndicatorStep - 9f) < 1e-4f
                && Math.Abs(View.HudView.AutoplayFixedX - 311f) < 1e-4f
                && Math.Abs(View.HudView.AutoplayFixedY - 2f) < 1e-4f
                && Math.Abs(View.HudView.CounterLabelX - 5f) < 1e-4f
                && Math.Abs(View.HudView.CounterValueX - 88f) < 1e-4f
                && Math.Abs(View.HudView.CounterTopY - 119f) < 1e-4f
                && Math.Abs(View.HudView.CounterLineH - 9f) < 1e-4f
                && Math.Abs(View.HudView.PaceLabelY - 94f) < 1e-4f
                && Math.Abs(View.HudView.PaceValueX - 92f) < 1e-4f
                && Math.Abs(View.HudView.PaceStringY - 103f) < 1e-4f;
            if (!layoutOk) fail++;
            sb.AppendLine("HUD layout constants -> " + (layoutOk ? "ok" : "FAIL"));

            bool labelsOk = View.HudView.CounterLabels.Length == 5
                            && View.HudView.EscapeLabel == "Escape"
                            && Math.Abs(View.HudView.FcIndicatorX + 2f * View.HudView.FcIndicatorStep
                                        - 227f) < 1e-4f
                            && View.HudView.CounterLabels[0] == "A-CRIT"
                            && View.HudView.CounterLabels[4] == "FAILED"
                            && View.HudView.CounterRgb[0] == 0xFF9900
                            && View.HudView.CounterRgb[1] == 0xFFFF00
                            && View.HudView.CounterRgb[2] == 0x00FF00
                            && View.HudView.CounterRgb[3] == 0x00FFFF
                            && View.HudView.CounterRgb[4] == 0xFF0000;
            if (!labelsOk) fail++;
            sb.AppendLine("HUD tally labels/colours -> " + (labelsOk ? "ok" : "FAIL"));

            // ---- settings defaults and clamping for the four HUD options
            var settings = new App.AppSettings();
            bool defaultsOk = settings.ComboDisplay == 1 && settings.FcAcIndicator
                              && !settings.JudgementCounter && !settings.Pacemaker;
            settings.ComboDisplay = 0;
            settings.Clamp();
            defaultsOk &= settings.ComboDisplay == 1;
            settings.ComboDisplay = 9;
            settings.Clamp();
            defaultsOk &= settings.ComboDisplay == 6;
            var clone = new App.AppSettings { ComboDisplay = 5, FcAcIndicator = false, Pacemaker = true };
            var copy = clone.Clone();
            defaultsOk &= copy.ComboDisplay == 5 && !copy.FcAcIndicator && copy.Pacemaker;
            if (!defaultsOk) fail++;
            sb.AppendLine("HUD settings defaults/clamp/clone -> " + (defaultsOk ? "ok" : "FAIL"));

            sb.AppendLine("hud reference checks failed=" + fail);
        }

        /// <summary>
        /// o_pressindicator: press wipes image_yscale 0 -> 1 in 1/16 s, release collapses
        /// image_xscale 1 -> 0 in 0.25 s, both EaseOutCubic, and the draw event only sets
        /// image_alpha = 0.25 * op_lanebeamopacity * cc.mod_bgalph.
        /// </summary>
        static void CheckPressIndicator(StringBuilder sb)
        {
            int fail = 0;

            double[] pressAges = { 0.0, 15.625, 31.25, 62.5, 200.0 };
            float[] pressExpected = { 0f, 0.578125f, 0.875f, 1f, 1f };
            for (int i = 0; i < pressAges.Length; i++)
            {
                float actual = View.PressIndicatorLayer.PressScale(pressAges[i]);
                bool ok = Math.Abs(actual - pressExpected[i]) < 1e-4f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "PRESS open age={0:0.0}ms scale={1:0.0000} expected={2:0.0000} -> {3}",
                    pressAges[i], actual, pressExpected[i], ok ? "ok" : "FAIL"));
            }

            double[] releaseAges = { 0.0, 62.5, 125.0, 250.0, 900.0 };
            float[] releaseExpected = { 1f, 0.421875f, 0.125f, 0f, 0f };
            for (int i = 0; i < releaseAges.Length; i++)
            {
                float actual = View.PressIndicatorLayer.ReleaseScale(releaseAges[i]);
                bool ok = Math.Abs(actual - releaseExpected[i]) < 1e-4f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "PRESS close age={0:0.0}ms scale={1:0.0000} expected={2:0.0000} -> {3}",
                    releaseAges[i], actual, releaseExpected[i], ok ? "ok" : "FAIL"));
            }

            bool lanes = Math.Abs(View.PressIndicatorLayer.LaneX[0] - 126f) < 1e-4f
                         && Math.Abs(View.PressIndicatorLayer.LaneX[1] - 149f) < 1e-4f
                         && Math.Abs(View.PressIndicatorLayer.LaneX[2] - 172f) < 1e-4f
                         && Math.Abs(View.PressIndicatorLayer.LaneX[3] - 195f) < 1e-4f
                         && Math.Abs(View.PressIndicatorLayer.BeamY - 144f) < 1e-4f
                         && View.PressIndicatorLayer.FrameForLane(0) == 0
                         && View.PressIndicatorLayer.FrameForLane(1) == 0
                         && View.PressIndicatorLayer.FrameForLane(2) == 1
                         && View.PressIndicatorLayer.FrameForLane(3) == 1;
            if (!lanes) fail++;
            sb.AppendLine("PRESS lanes/frames -> " + (lanes ? "ok" : "FAIL"));

            var layerRoot = new GameObject("press-test");
            var layer = new View.PressIndicatorLayer(layerRoot.transform, null);
            layer.Opacity = 0.5f;
            layer.BackgroundAlpha = 1f;
            bool alphaOk = Math.Abs(layer.BeamAlpha() - 0.125f) < 1e-4f;
            layer.Opacity = 1f;
            alphaOk &= Math.Abs(layer.BeamAlpha() - 0.25f) < 1e-4f;
            layer.Opacity = 0f;
            alphaOk &= Math.Abs(layer.BeamAlpha()) < 1e-6f;
            layer.Opacity = 0.5f;
            layer.BackgroundAlpha = 0f;
            alphaOk &= Math.Abs(layer.BeamAlpha()) < 1e-6f;
            UnityEngine.Object.DestroyImmediate(layerRoot);
            if (!alphaOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "PRESS alpha 0.25*opacity*bgalph -> {0}", alphaOk ? "ok" : "FAIL"));

            var settings = new App.AppSettings();
            settings.Clamp();
            bool settingsOk = settings.LaneBeamOpacity == 50;
            settings.LaneBeamOpacity = 150;
            settings.Clamp();
            settingsOk &= settings.LaneBeamOpacity == 100;
            settings.LaneBeamOpacity = -5;
            settings.Clamp();
            settingsOk &= settings.LaneBeamOpacity == 0;
            var clone = new App.AppSettings { LaneBeamOpacity = 35 };
            settingsOk &= clone.Clone().LaneBeamOpacity == 35;
            if (!settingsOk) fail++;
            sb.AppendLine("PRESS settings default/clamp/clone -> " + (settingsOk ? "ok" : "FAIL"));

            sb.AppendLine("press indicator checks failed=" + fail);
        }

        /// <summary>
        /// op_pause_unfocus (cc_Step_1): with the option off a background window keeps playing, so
        /// audio must not be muted and the frame rate must stay at the gameplay value. It ships
        /// disabled, matching define_options.gml's default_value: 0.
        /// </summary>
        static void CheckFocusPolicy(StringBuilder sb)
        {
            int fail = 0;
            for (int mask = 0; mask < 4; mask++)
            {
                bool pauseUnfocus = (mask & 1) != 0;
                bool inPlay = (mask & 2) != 0;
                bool pause = App.FocusPolicy.ShouldPause(pauseUnfocus, inPlay);
                bool mute = App.FocusPolicy.ShouldMuteAudio(pauseUnfocus, inPlay);
                bool background = App.FocusPolicy.UseBackgroundFrameRate(pauseUnfocus, inPlay);

                bool pauseExpected = pauseUnfocus && inPlay;
                bool muteExpected = !inPlay || pauseUnfocus;
                bool backgroundExpected = !inPlay || pauseUnfocus;
                bool ok = pause == pauseExpected && mute == muteExpected
                          && background == backgroundExpected;
                if (!ok) fail++;
                sb.AppendLine($"FOCUS pauseUnfocus={pauseUnfocus} inPlay={inPlay} "
                              + $"pause={pause} mute={mute} bgRate={background} -> {(ok ? "ok" : "FAIL")}");
            }

            var settings = new App.AppSettings();
            settings.Clamp();
            bool defaultsOk = !settings.PauseUnfocus;
            settings.PauseUnfocus = true;
            var clone = settings.Clone();
            defaultsOk &= clone.PauseUnfocus;
            if (!defaultsOk) fail++;
            sb.AppendLine("FOCUS settings default/clone -> " + (defaultsOk ? "ok" : "FAIL"));
            sb.AppendLine("focus policy checks failed=" + fail);
        }

        /// <summary>
        /// The pause overlay animates in and out with the same shape as o_2024pause's EaseOutExpo
        /// tweens: slide plus dim on open, a faster reverse on close, and the chosen action only
        /// fires once the closing animation finished.
        /// </summary>
        static void CheckPauseTransition(StringBuilder sb)
        {
            int fail = 0;

            double open = View.PauseView.OpenSeconds;
            double[] ages = { 0.0, open * 0.5, open, open * 3 };
            float[] expected = { 0f, 0.875f, 1f, 1f };
            for (int i = 0; i < ages.Length; i++)
            {
                float actual = View.PauseView.OpenProgress(ages[i]);
                bool ok = Math.Abs(actual - expected[i]) < 1e-4f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "PAUSE open age={0:0.000}s progress={1:0.0000} expected={2:0.0000} -> {3}",
                    ages[i], actual, expected[i], ok ? "ok" : "FAIL"));
            }

            double dim = View.PauseView.DimSeconds;
            float dimMid = View.PauseView.DimProgress(dim * 0.5);
            bool dimOk = Math.Abs(View.PauseView.DimProgress(0.0)) < 1e-4f
                         && Math.Abs(dimMid - 0.5f) < 1e-4f
                         && Math.Abs(View.PauseView.DimProgress(dim) - 1f) < 1e-4f
                         && Math.Abs(View.PauseView.DimProgress(dim * 4) - 1f) < 1e-4f
                         && Math.Abs(View.PauseView.DimAlpha - 0.72f) < 1e-4f;
            if (!dimOk) fail++;
            sb.AppendLine("PAUSE dim ramp/alpha -> " + (dimOk ? "ok" : "FAIL"));

            double close = View.PauseView.CloseSeconds;
            bool closeOk = Math.Abs(View.PauseView.CloseProgress(0.0)) < 1e-4f
                           && Math.Abs(View.PauseView.CloseProgress(close) - 1f) < 1e-4f
                           && View.PauseView.CloseProgress(close * 0.5) > 0.8f
                           && View.PauseView.CloseSeconds < View.PauseView.OpenSeconds;
            if (!closeOk) fail++;
            sb.AppendLine("PAUSE close faster than open -> " + (closeOk ? "ok" : "FAIL"));

            bool slideOk = Math.Abs(View.PauseView.SlideOffset(0f) - View.PauseView.SlideDistance) < 1e-4f
                           && Math.Abs(View.PauseView.SlideOffset(0.5f)
                                       - View.PauseView.SlideDistance * 0.5f) < 1e-4f
                           && Math.Abs(View.PauseView.SlideOffset(1f)) < 1e-4f;
            if (!slideOk) fail++;
            sb.AppendLine("PAUSE slide offset -> " + (slideOk ? "ok" : "FAIL"));

            sb.AppendLine("pause transition checks failed=" + fail);
        }

        /// <summary>
        /// The closing sequence: the reaction window before the results screen and that screen's
        /// entrance, score roll and staggered judgement bars. There is no closing banner — the
        /// playfield simply keeps running so the last hits and the FC/AC celebration finish.
        /// </summary>
        static void CheckEndSequence(StringBuilder sb)
        {
            int fail = 0;

            bool timingOk = Math.Abs(App.AppController.EndReactionSeconds - 3.0) < 1e-9;
            if (!timingOk) fail++;
            sb.AppendLine($"END reaction={App.AppController.EndReactionSeconds}s "
                          + $"-> {(timingOk ? "ok" : "FAIL")}");

            bool entranceOk = Math.Abs(View.ResultsView.EntranceProgress(0.0)) < 1e-4f
                              && Math.Abs(View.ResultsView.EntranceProgress(View.ResultsView.EntranceSeconds) - 1f) < 1e-4f
                              && Math.Abs(View.ResultsView.ScoreProgress(0.0)) < 1e-4f
                              && Math.Abs(View.ResultsView.ScoreProgress(View.ResultsView.ScoreRollSeconds) - 1f) < 1e-4f;
            if (!entranceOk) fail++;
            sb.AppendLine("RESULTS entrance/score roll -> " + (entranceOk ? "ok" : "FAIL"));

            bool barsOk = true;
            for (int row = 0; row < 5; row++)
            {
                double start = row * View.ResultsView.BarStaggerSeconds;
                barsOk &= Math.Abs(View.ResultsView.BarProgress(start, row)) < 1e-4f;
                barsOk &= Math.Abs(View.ResultsView.BarProgress(
                    start + View.ResultsView.BarGrowSeconds, row) - 1f) < 1e-4f;
                barsOk &= Math.Abs(View.ResultsView.BarProgress(start - 0.01, row)) < 1e-4f;
            }
            if (!barsOk) fail++;
            sb.AppendLine("RESULTS staggered bars -> " + (barsOk ? "ok" : "FAIL"));
            sb.AppendLine("end sequence checks failed=" + fail);
        }

        /// <summary>
        /// CreateFCIndicator / CreateACIndicator: 8 or 16 hue-lerped bands growing in from the top
        /// and bottom edges, a wordmark that fades in and scales from 2x wide / 0 tall, and a white
        /// flash half a second in.
        /// </summary>
        static void CheckFcAcEffect(StringBuilder sb)
        {
            int fail = 0;

            bool countsOk = View.FcAcOverlayView.BandCount(false) == 8
                            && View.FcAcOverlayView.BandCount(true) == 16
                            && Math.Abs(View.FcAcOverlayView.BandDelayMs(false, 1) - 125.0) < 1e-6
                            && Math.Abs(View.FcAcOverlayView.BandDelayMs(true, 4) - 250.0) < 1e-6;
            if (!countsOk) fail++;
            sb.AppendLine("FCAC bands/delays -> " + (countsOk ? "ok" : "FAIL"));

            float[] heights = { 60f, 59.5f, 35.5f, 10f, -12f };
            int[] indexes = { 0, 1, 7, 10, 12 };
            for (int i = 0; i < indexes.Length; i++)
            {
                float actual = View.FcAcOverlayView.BandMaxHeight(indexes[i]);
                bool ok = Math.Abs(actual - heights[i]) < 1e-4f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "FCAC band {0} maxHeight={1:0.#} expected={2:0.#} -> {3}",
                    indexes[i], actual, heights[i], ok ? "ok" : "FAIL"));
            }

            float grownHalf = View.FcAcOverlayView.BandHeight(false, 0, 500.0);
            bool growOk = Math.Abs(View.FcAcOverlayView.BandHeight(false, 0, 0.0)) < 1e-4f
                          && Math.Abs(grownHalf - 58.125f) < 1e-3f
                          && Math.Abs(View.FcAcOverlayView.BandHeight(false, 0, 1000.0) - 60f) < 1e-3f
                          && Math.Abs(View.FcAcOverlayView.BandHeight(true, 4, 250.0)) < 1e-4f;
            if (!growOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "FCAC band growth t=500ms {0:0.###} (easeOutExpo of 60) -> {1}",
                grownHalf, growOk ? "ok" : "FAIL"));

            bool wordOk = Math.Abs(View.FcAcOverlayView.WordmarkAlpha(0.0)) < 1e-4f
                          && Math.Abs(View.FcAcOverlayView.WordmarkAlpha(250.0) - 1f) < 1e-4f
                          && Math.Abs(View.FcAcOverlayView.WordmarkScaleX(0.0) - 2f) < 1e-4f
                          && Math.Abs(View.FcAcOverlayView.WordmarkScaleX(500.0) - 1f) < 1e-4f
                          && Math.Abs(View.FcAcOverlayView.WordmarkScaleY(0.0)) < 1e-4f
                          && Math.Abs(View.FcAcOverlayView.WordmarkScaleY(500.0) - 1f) < 1e-4f;
            if (!wordOk) fail++;
            sb.AppendLine("FCAC wordmark fade/scale -> " + (wordOk ? "ok" : "FAIL"));

            bool flashOk = Math.Abs(View.FcAcOverlayView.FlashAlpha(0.0)) < 1e-4f
                           && Math.Abs(View.FcAcOverlayView.FlashAlpha(500.0) - 0.5f) < 1e-4f
                           && Math.Abs(View.FcAcOverlayView.FlashAlpha(875.0) - 0.25f) < 1e-4f
                           && Math.Abs(View.FcAcOverlayView.FlashAlpha(1250.0)) < 1e-4f;
            if (!flashOk) fail++;
            sb.AppendLine("FCAC flash ramp -> " + (flashOk ? "ok" : "FAIL"));

            Color acFirst = View.FcAcOverlayView.BandColor(true, 0);
            bool colourOk = acFirst.r > 0.95f && acFirst.g < 0.25f
                            && View.FcAcOverlayView.BandColor(false, 0) != View.FcAcOverlayView.BandColor(false, 7);
            if (!colourOk) fail++;
            sb.AppendLine("FCAC band colours -> " + (colourOk ? "ok" : "FAIL"));

            // spawn_particles_area(160, 90, ..., 100, -1.5, 1) at the flash mark.
            bool countOk = View.FcAcOverlayView.ParticleCount(0) == 0
                           && View.FcAcOverlayView.ParticleCount(1) == 101
                           && View.FcAcOverlayView.ParticleCount(2) == 51
                           && View.FcAcOverlayView.ParticleCount(3) == 34;
            if (!countOk) fail++;
            sb.AppendLine("FCAC dust count by density -> " + (countOk ? "ok" : "FAIL"));

            bool dustAlphaOk = Math.Abs(View.FcAcOverlayView.ParticleAlpha(500.0) - 1f) < 1e-4f
                               && Math.Abs(View.FcAcOverlayView.ParticleAlpha(1000.0) - 0.75f) < 1e-4f
                               && Math.Abs(View.FcAcOverlayView.ParticleAlpha(2000.0) - 0.25f) < 1e-4f
                               && Math.Abs(View.FcAcOverlayView.ParticleAlpha(2500.0)) < 1e-4f
                               && Math.Abs(View.FcAcOverlayView.ParticleAlpha(400.0) - 1f) < 1e-4f;
            if (!dustAlphaOk) fail++;
            sb.AppendLine("FCAC dust alpha ramp -> " + (dustAlphaOk ? "ok" : "FAIL"));

            var drift = View.FcAcOverlayView.ParticlePosition(160f, 90f, 1.5f, -1.5f, 1500.0);
            bool driftOk = Math.Abs(drift.x - 250f) < 1e-3f && Math.Abs(drift.y - 0f) < 1e-3f
                           && Math.Abs(View.FcAcOverlayView.ParticlePosition(160f, 90f, 0f, 0f, 0.0).x
                                       - 160f) < 1e-4f;
            if (!driftOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "FCAC dust drift 1s at 1.5px/frame -> ({0:0.#},{1:0.#}) expected (250,0) -> {2}",
                drift.x, drift.y, driftOk ? "ok" : "FAIL"));

            Color fcTint = View.FcAcOverlayView.ParticleColor(false, 0f);
            Color acTintA = View.FcAcOverlayView.ParticleColor(true, 0f);
            Color acTintB = View.FcAcOverlayView.ParticleColor(true, 1f);
            bool tintOk = fcTint.b > 0.5f && fcTint.g > 0.5f   // FC starts cyan-ish
                          && acTintA != acTintB;               // AC spans the wheel
            if (!tintOk) fail++;
            sb.AppendLine("FCAC dust tints -> " + (tintOk ? "ok" : "FAIL"));
            sb.AppendLine("fc/ac effect checks failed=" + fail);
        }

        /// <summary>
        /// obj_noteIndicatorNew fades image_alpha 1 -> 0 from 1/6s over 1/3s with EaseOutExpo.
        /// </summary>
        static void CheckHitIndicatorFade(StringBuilder sb)
        {
            double[] ages = { 1.0 / 6.0, 0.25, 1.0 / 3.0, 0.5 };
            float[] expected = { 1f, 0.1767767f, 0.03125f, 0f };
            int fail = 0;
            for (int i = 0; i < ages.Length; i++)
            {
                float actual = View.HitBoxLayer.AlphaAt(ages[i]);
                bool ok = Math.Abs(actual - expected[i]) < 0.0001f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "HITBOX fade age={0:0.000}s alpha={1:0.0000} expected={2:0.0000} -> {3}",
                    ages[i], actual, expected[i], ok ? "ok" : "FAIL"));
            }
            sb.AppendLine("hitbox fade checks failed=" + fail);
        }

        /// <summary>
        /// A four-key chord is processed inside one Update call. Every lane must remain in the
        /// event batch, rather than only the final LastJudge/LastJudgeLane value.
        /// </summary>
        static void CheckMultiHitBatch(StringBuilder sb)
        {
            var chart = new VscChart();
            for (int lane = 0; lane < 4; lane++)
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = lane });

            var session = new Play.PlaySession();
            session.Build(chart, 240);
            session.Update(999, new bool[4], new bool[4]);
            bool emptyBefore = session.JudgementsThisUpdate.Count == 0;

            session.Update(1000, new[] { true, true, true, true }, new[] { true, true, true, true });
            var hits = session.JudgementsThisUpdate;
            bool ok = emptyBefore && hits.Count == 4 && session.Acrit == 4;
            for (int i = 0; i < hits.Count; i++)
            {
                ok &= hits[i].Lane == i
                      && hits[i].Judge == Play.Judge.Acrit
                      && hits[i].Kind == Play.HitKind.Chip
                      && hits[i].ComboAfter == i + 1;
            }

            session.Update(1001, new[] { true, true, true, true }, new bool[4]);
            bool cleared = session.JudgementsThisUpdate.Count == 0;
            if (!ok || !cleared)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "MULTIHIT events={0} acrit={1} expected=4 lanes 0..3 cleared={2} -> FAIL",
                    hits.Count, session.Acrit, cleared));
            }
            else
            {
                sb.AppendLine("MULTIHIT four-key chord: 4 events / 4 acrit / lanes 0..3 / cleared -> ok");
            }
            sb.AppendLine("multihit checks failed=" + (ok && cleared ? 0 : 1));
        }

        /// <summary>
        /// A timing bumper and a key chip can share the same physical key. The original's default
        /// Note Judging Fix blocks the later lane so a press for the earlier note cannot consume the
        /// later note as an accidental early 150-200ms MISS.
        /// </summary>
        static void CheckBumperLaneArbitration(StringBuilder sb)
        {
            int fail = 0;

            bool Run(bool bumperFirst)
            {
                double bumperMs = bumperFirst ? 1000 : 1200;
                double chipMs = bumperFirst ? 1200 : 1000;
                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = bumperMs, Type = 8, Lane = 0 });
                chart.Events.Add(new VscEvent { Ms = chipMs, Type = 0, Lane = 1 });

                var session = new Play.PlaySession();
                session.Build(chart, 240);
                var held = new bool[4];
                var pressed = new bool[4];
                double firstMs = Math.Min(bumperMs, chipMs);
                double secondMs = Math.Max(bumperMs, chipMs);
                int firstLane = bumperFirst ? 4 : 1;
                int secondLane = bumperFirst ? 1 : 4;

                session.Update(firstMs - 1, held, pressed);
                held[1] = true;
                pressed[1] = true;
                session.Update(firstMs, held, pressed);
                bool firstOk = session.JudgementsThisUpdate.Count == 1
                               && session.JudgementsThisUpdate[0].Lane == firstLane
                               && session.Miss == 0;

                held[1] = false;
                pressed[1] = false;
                session.Update(firstMs + 1, held, pressed);

                held[1] = true;
                pressed[1] = true;
                session.Update(secondMs, held, pressed);
                bool secondOk = session.JudgementsThisUpdate.Count == 1
                                && session.JudgementsThisUpdate[0].Lane == secondLane
                                && session.Miss == 0;
                return firstOk && secondOk && session.Acrit == 2;
            }

            bool chipFirst = Run(false);
            bool bumperFirst = Run(true);
            if (!chipFirst) fail++;
            if (!bumperFirst) fail++;
            sb.AppendLine($"BUMPER arbitration chip-first={chipFirst} bumper-first={bumperFirst} -> "
                          + (fail == 0 ? "ok" : "FAIL"));
            sb.AppendLine("bumper arbitration checks failed=" + fail);
        }

        /// <summary>
        /// The C# sources are UTF-8. A GBK-based tool once rewrote the results title into mojibake
        /// (U+7F01 U+64B6 U+757B is "结算" read back through the wrong code page), and the compiler
        /// happily accepted it. This scans the sources so the trap cannot come back unnoticed.
        /// </summary>
        static void CheckSourceTextEncoding(StringBuilder sb)
        {
            var problems = new List<string>();
            var strict = new UTF8Encoding(false, true);
            foreach (string dir in new[]
                     {
                         Path.Combine(Application.dataPath, "Scripts"),
                         Path.Combine(Application.dataPath, "Editor"),
                     })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
                {
                    string text;
                    try
                    {
                        text = strict.GetString(File.ReadAllBytes(path));
                    }
                    catch (Exception)
                    {
                        problems.Add(Path.GetFileName(path) + ": not valid UTF-8");
                        continue;
                    }
                    // Fragments that only ever appear when UTF-8 Chinese was read as GBK.
                    foreach (string fragment in MojibakeFragments)
                        if (text.IndexOf(fragment, StringComparison.Ordinal) >= 0)
                            problems.Add(Path.GetFileName(path) + ": '" + fragment + "'");
                }
            }

            bool ok = problems.Count == 0;
            sb.AppendLine("SOURCE TEXT problems=" + problems.Count
                + (ok ? string.Empty : " -> " + string.Join("; ", problems))
                + " -> " + (ok ? "ok" : "FAIL"));
            sb.AppendLine("source text checks failed=" + (ok ? 0 : 1));
        }

        /// <summary>GBK round-trip artifacts of strings this project actually uses.</summary>
        static readonly string[] MojibakeFragments =
        {
            "\u7F01\u64B6\u757B",   // results title, read back through GBK by mistake
        };

        /// <summary>
        /// Song-root discovery: Steam's libraryfolders.vdf (both historical layouts) and the ordered
        /// root list built from the portable folder, the player's folders and the detected Steam
        /// libraries.
        /// </summary>
        static void CheckChartRootsAndVdf(StringBuilder sb)
        {
            int fail = 0;

            const string oldFormat =
                "\"LibraryFolders\"\n{\n"
                + "\t\"TimeNextStatsReport\"\t\"1\"\n"
                + "\t\"1\"\t\t\"D:\\\\SteamLibrary\"\n"
                + "\t\"2\"\t\t\"E:\\\\Games\\\\SteamLibrary\"\n"
                + "}\n";
            const string newFormat =
                "\"libraryfolders\"\n{\n"
                + "\t\"0\"\n\t{\n"
                + "\t\t\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n"
                + "\t\t\"label\"\t\t\"\"\n"
                + "\t\t\"apps\"\n\t\t{\n\t\t\t\"123\"\t\t\"42\"\n\t\t}\n"
                + "\t}\n"
                + "\t\"1\"\n\t{\n"
                + "\t\t\"path\"\t\t\"D:\\\\SteamLibrary\"\n"
                + "\t}\n"
                + "}\n";

            var oldLibraries = SteamLibraryScan.ParseLibraryFolders(oldFormat);
            var newLibraries = SteamLibraryScan.ParseLibraryFolders(newFormat);
            bool vdf = oldLibraries.Count == 2
                && oldLibraries[0].EndsWith("SteamLibrary", StringComparison.OrdinalIgnoreCase)
                && oldLibraries[1].EndsWith(Path.Combine("Games", "SteamLibrary"),
                    StringComparison.OrdinalIgnoreCase)
                && newLibraries.Count == 2
                && newLibraries[0].EndsWith("Steam", StringComparison.OrdinalIgnoreCase)
                && newLibraries[1].EndsWith("SteamLibrary", StringComparison.OrdinalIgnoreCase)
                && SteamLibraryScan.ParseLibraryFolders(string.Empty).Count == 0
                && SteamLibraryScan.ParseLibraryFolders("not a vdf at all").Count == 0;
            if (!vdf) fail++;
            sb.AppendLine($"CHART ROOTS vdf old={oldLibraries.Count} new={newLibraries.Count} -> "
                + (vdf ? "ok" : "FAIL"));

            string temp = Path.Combine(Path.GetTempPath(),
                "ic-roots-" + Guid.NewGuid().ToString("n").Substring(0, 8));
            try
            {
                string app = Path.Combine(temp, "app");
                string portable = Path.Combine(app, "Charts");
                string extra = Path.Combine(temp, "extra");
                string extra2 = Path.Combine(temp, "extra2");
                string steam = Path.Combine(temp, "steam");
                foreach (string dir in new[] { portable, extra, extra2, steam })
                    Directory.CreateDirectory(dir);

                var roots = App.ChartRoots.Build(app,
                    new[] { "\"" + extra + "\"", extra, "   ", Path.Combine(temp, "missing") },
                    steam, new[] { steam, extra2 });
                bool ordered = roots.Count == 4
                    && string.Equals(roots[0], Path.GetFullPath(portable),
                        StringComparison.OrdinalIgnoreCase)
                    && string.Equals(roots[1], Path.GetFullPath(extra),
                        StringComparison.OrdinalIgnoreCase)
                    && string.Equals(roots[2], Path.GetFullPath(steam),
                        StringComparison.OrdinalIgnoreCase)
                    && string.Equals(roots[3], Path.GetFullPath(extra2),
                        StringComparison.OrdinalIgnoreCase);
                if (!ordered) fail++;
                sb.AppendLine($"CHART ROOTS order={string.Join(" | ", roots)} -> "
                    + (ordered ? "ok" : "FAIL"));

                var folders = App.AppSettings.NormalizeFolders(new[]
                {
                    "  " + extra + "  ", extra.ToUpperInvariant(), string.Empty, extra2,
                });
                bool normalized = folders.Length == 2 && folders[0] == extra && folders[1] == extra2;
                if (!normalized) fail++;
                sb.AppendLine("CHART ROOTS normalize=" + normalized + " -> "
                    + (normalized ? "ok" : "FAIL"));

                var settings = new App.AppSettings();
                settings.ExtraChartFolders = new[] { extra };
                var clone = settings.Clone();
                bool cloned = clone.ExtraChartFolders.Length == 1
                    && clone.ExtraChartFolders[0] == extra
                    && !ReferenceEquals(clone.ExtraChartFolders, settings.ExtraChartFolders);
                if (!cloned) fail++;
                sb.AppendLine("CHART ROOTS clone=" + cloned + " -> " + (cloned ? "ok" : "FAIL"));
            }
            finally
            {
                try
                {
                    if (Directory.Exists(temp)) Directory.Delete(temp, true);
                }
                catch (Exception)
                {
                    // A locked temp folder must not fail the suite.
                }
            }

            sb.AppendLine("chart root checks failed=" + fail);
        }


        /// <summary>
        /// IC extension <c>prz</c>: a depth axis for proxy slices. Depth 0 must be the exact
        /// identity (scale 1, reference draw order), otherwise proxy charts would drift.
        /// </summary>
        static void CheckProxyDepth(StringBuilder sb)
        {
            int fail = 0;
            bool scale = Near((float)Play.ProxyStage.DepthScale(0.0), 1f)
                && Near((float)Play.ProxyStage.DepthScale(Play.ProxyStage.MaxDepth), 2f / 3f)
                && Near((float)Play.ProxyStage.DepthScale(Play.ProxyStage.MinDepth), 4f / 3f)
                && Near((float)Play.ProxyStage.DepthScale(1e9), 2f / 3f)     // clamped
                && Near((float)Play.ProxyStage.DepthScale(double.NaN), 1f)   // NaN = identity
                && Play.ProxyStage.ClampDepth(double.PositiveInfinity) == 0.0;
            if (!scale) fail++;
            sb.AppendLine($"PROXY DEPTH scale 0={Play.ProxyStage.DepthScale(0):F3} "
                + $"far={Play.ProxyStage.DepthScale(Play.ProxyStage.MaxDepth):F3} "
                + $"near={Play.ProxyStage.DepthScale(Play.ProxyStage.MinDepth):F3} -> "
                + (scale ? "ok" : "FAIL"));

            var mixed = Play.ProxyStage.DepthOrder(new[] { 0f, 100f, -50f }, 3);
            var flat = Play.ProxyStage.DepthOrder(new[] { 0f, 0f, 0f }, 3);
            bool order = mixed.Length == 3 && mixed[0] == 1 && mixed[1] == 0 && mixed[2] == 2
                && flat.Length == 3 && flat[0] == 2 && flat[1] == 1 && flat[2] == 0
                && !Play.ProxyStage.AnyDepth(new[] { 0f, 0f, 0f }, 3)
                && Play.ProxyStage.AnyDepth(new[] { 0f, 1f, 0f }, 3);
            if (!order) fail++;
            sb.AppendLine($"PROXY DEPTH order far-first={string.Join(",", mixed)} "
                + $"flat={string.Join(",", flat)} -> " + (order ? "ok" : "FAIL"));

            // The sampler has to carry "prz" and default to 0 for charts that never write it.
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            const string head = "!obj:obj_custom_gimmick\n!proxies:2\n";
            var withDepth = VsmTimeline.Parse(head
                + "0,0,linear,1,1,pra,0\n"
                + "0,0,linear,1,1,pra,1\n"
                + "0,0,linear,0,180,prz,1\n", chart, 120);
            var withoutDepth = VsmTimeline.Parse(head
                + "0,0,linear,1,1,pra,0\n"
                + "0,0,linear,1,1,pra,1\n", chart, 120);

            var a = Play.GimmickProxySampler.Sample(withDepth, 0, true);
            var b = Play.GimmickProxySampler.Sample(withoutDepth, 0, true);
            bool sampled = a.Count == 2 && b.Count == 2
                && Near(a[0].Transform.Depth, 0f)
                && Near(a[1].Transform.Depth, 180f)
                && Near(b[0].Transform.Depth, 0f) && Near(b[1].Transform.Depth, 0f)
                && Play.ProxyStage.AnyDepth(new[] { b[0].Transform.Depth, b[1].Transform.Depth }, 2)
                    == false;
            if (!sampled) fail++;
            sb.AppendLine($"PROXY DEPTH sampler pr z={a[1].Transform.Depth} "
                + $"default={b[1].Transform.Depth} -> " + (sampled ? "ok" : "FAIL"));

            sb.AppendLine("proxy depth checks failed=" + fail);
        }

        /// <summary>
        /// Slots 7..9 of the ind families are the wide-bumper channels, one per shape (7 = 3-wide
        /// left, 8 = 3-wide right, 9 = 4-wide). They are pure deltas only wide bars read, so the
        /// lanes must stay byte-identical and each shape must follow its own slot.
        /// </summary>
        static void CheckWideBumperInd7(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            chart.Events.Add(new VscEvent { Ms = 2000, Type = 3, Bpm = 240 });
            chart.Groups.Add(new VscGroup { Id = 0 });
            chart.Groups.Add(new VscGroup { Id = 2, Speed = 1.0 });

            const string head = "!obj:obj_custom_gimmick\n";
            var wide = VsmTimeline.Parse(head
                + "0,0,linear,-12,-12,xoffsetind7,-1\n"
                + "0,0,linear,-5,-5,xoffsetindb7,-1\n"
                + "0,0,linear,9,9,yoffsetind7,-1\n"
                + "0,0,linear,4,4,yoffsetindb7,-1\n"
                + "0,0,linear,2,2,scrollind7,-1\n"
                + "0,0,linear,0.5,0.5,notealpind7,-1\n"
                + "0,0,linear,30,30,fieldrotind7,-1\n"
                + "0,0,linear,-30,-30,xoffsetind8,-1\n"
                + "0,0,linear,-20,-20,xoffsetind9,-1\n"
                + "0,0,linear,0.25,0.25,notealpind9,-1\n"
                + "0,0,linear,-45,-45,fieldrotind8,-1\n"
                + "0,0,linear,20,20,xoffsetind7group2,-1\n"
                + "0,0,linear,5,5,xoffsetindb7group2,-1\n"
                + "0,0,linear,3,3,yoffsetind7group2,-1\n"
                + "0,0,linear,2,2,yoffsetindb7group2,-1\n"
                + "0,0,linear,1.5,1.5,scrollind7group2,-1\n"
                + "0,0,linear,0.5,0.5,notealpind7group2,-1\n"
                + "0,0,linear,10,10,fieldrotgroup2,-1\n"
                + "0,0,linear,-10,-10,xoffsetind8group2,-1\n"
                + "0,0,linear,0.5,0.5,notealpind8group2,-1\n"
                + "0,0,linear,-7,-7,xoffsetind9group2,-1\n"
                + "0,0,linear,2,2,scrollind9group2,-1\n"
                + "0,0,linear,7,7,xoffsetind0,-1\n", chart, 120);
            var control = VsmTimeline.Parse(head
                + "0,0,linear,7,7,xoffsetind0,-1\n", chart, 120);

            var s = Play.NoteMotionSampler.Sample(wide, 1000, 1, null, chart);
            var c = Play.NoteMotionSampler.Sample(control, 1000, 1, null, chart);
            int left = Play.WideBumper.Left3;
            int right = Play.WideBumper.Right3;
            int full = Play.WideBumper.Full4;

            bool values = Near((float)s.WideX(left, 0), -17f)     // xoffsetind7 + xoffsetindb7
                && Near((float)s.WideX(right, 0), -30f)           // its own slot, untouched
                && Near((float)s.WideX(full, 0), -20f)
                && Near((float)s.WideY(left, 0), 9f)
                && Near((float)s.WideYB(left, 0), 4f)
                && Near((float)s.WideScrollFor(left, 0), 2f)
                && Near((float)s.WideAlphaFor(left, 0), 0.5f)
                && Near((float)s.WideFieldRotationFor(left, 0), 30f)
                && Near((float)s.WideFieldRotationFor(right, 0), -45f)
                && Near((float)s.WideAlphaFor(full, 0), 0.25f)
                && Near((float)s.WideY(right, 0), 0f)
                && Near((float)s.WideScrollFor(full, 0), 1f);
            if (!values) fail++;
            sb.AppendLine($"WIDE IND7 values 3l={s.WideX(left, 0)} 3r={s.WideX(right, 0)} "
                + $"4w={s.WideX(full, 0)} y={s.WideY(left, 0)} yb={s.WideYB(left, 0)} "
                + $"scroll={s.WideScrollFor(left, 0)} alpha4={s.WideAlphaFor(full, 0)} "
                + $"rot3r={s.WideFieldRotationFor(right, 0)} -> " + (values ? "ok" : "FAIL"));

            // Group-2 series covers every track on every slot: offsets add, factors multiply.
            bool groups = Near((float)s.WideX(left, 2), 8f)        // -17 + 20 + 5
                && Near((float)s.WideY(left, 2), 12f)              // 9 + 3
                && Near((float)s.WideYB(left, 2), 6f)              // 4 + 2
                && Near((float)s.WideScrollFor(left, 2), 3f)       // 2 * 1.5
                && Near((float)s.WideAlphaFor(left, 2), 0.25f)     // 0.5 * 0.5
                && Near((float)s.WideFieldRotationFor(left, 2), 30f)   // no fieldrotind group series
                && Near((float)(s.FieldRotationWide(Play.WideBumper.First(left), 2, left)
                    - s.FieldRotationFor(Play.WideBumper.First(left), 2)), 30f)
                && Near((float)(s.FieldRotationFor(Play.WideBumper.First(left), 2)
                    - s.FieldRotationFor(Play.WideBumper.First(left), 0)), 10f)   // fieldrotgroup2
                && Near((float)s.WideX(right, 2), -40f)            // -30 - 10, no 3l leakage
                && Near((float)s.WideAlphaFor(right, 2), 0.5f)
                && Near((float)s.WideX(full, 2), -27f)             // -20 - 7
                && Near((float)s.WideScrollFor(full, 2), 2f)
                && Near((float)s.WideX(left, 0), -17f)             // main timeline untouched
                && Near((float)s.WideX(right, 0), -30f)
                && Near((float)s.WideX(full, 0), -20f);
            if (!groups) fail++;
            sb.AppendLine($"WIDE IND7 group scoping 3l={s.WideX(left, 2)} 3r={s.WideX(right, 2)} "
                + $"4w={s.WideX(full, 2)} alpha={s.WideAlphaFor(left, 2)} "
                + $"scroll={s.WideScrollFor(left, 2)} y={s.WideY(left, 2)} "
                + $"rot={s.WideFieldRotationFor(left, 2)} -> " + (groups ? "ok" : "FAIL"));

            // Every real lane must be identical to the run without the wide tracks.
            bool lanesUntouched = true;
            for (int lane = 0; lane < Play.NoteMotion.LaneCount; lane++)
            {
                lanesUntouched &= Near((float)s.X(500, lane), (float)c.X(500, lane))
                    && Near((float)s.Y(500, lane), (float)c.Y(500, lane))
                    && Near((float)s.Alpha(lane), (float)c.Alpha(lane))
                    && Near((float)s.FieldRotationFor(lane, 0), (float)c.FieldRotationFor(lane, 0))
                    && Near((float)s.ScrollForLane(lane), (float)c.ScrollForLane(lane))
                    && Near((float)s.FutureDistance(lane), (float)c.FutureDistance(lane));
            }
            if (!lanesUntouched) fail++;
            sb.AppendLine("WIDE IND7 lanes untouched=" + lanesUntouched + " -> "
                + (lanesUntouched ? "ok" : "FAIL"));

            // Each shape reads only its own slot, on its own anchor lane.
            bool shapes = true;
            foreach (int mask in new[] { left, right, full })
            {
                int anchor = Play.WideBumper.First(mask);
                double expected = mask == right ? -30.0 : mask == full ? -20.0 : -17.0;
                shapes &= Near((float)(s.XWide(500, anchor, 0, mask) - s.X(500, anchor, 0)),
                        (float)expected)
                    && Near((float)(s.AlphaWide(anchor, 0, mask) / s.Alpha(anchor, 0)),
                        (float)(mask == full ? 0.25 : mask == left ? 0.5 : 1.0))
                    && Near((float)(s.FieldRotationWide(anchor, 0, mask)
                        - s.FieldRotationFor(anchor, 0)),
                        (float)(mask == left ? 30 : mask == right ? -45 : 0));
            }
            if (!shapes) fail++;
            sb.AppendLine("WIDE IND7 shapes 3l/3r/4=" + shapes + " -> " + (shapes ? "ok" : "FAIL"));

            // Y goes through the same distance/offset/scroll funnel as a lane's ind offsets.
            const double distance = 500;
            int laneA = Play.WideBumper.First(left);
            double expectedY = Play.NoteMotion.ApplyBoost(
                Play.NoteMotion.YFromScroll(distance - s.WideYB(left, 0), s.WideY(left, 0), s.Driven,
                    s.BeatsPerSecond, s.ScrollForLane(laneA, 0) * s.WideScrollFor(left, 0), s.Wave),
                distance - s.WideYB(left, 0), s.LaneBoostTime(laneA), s.LaneBoostDistance(laneA),
                s.CustomBoost);
            bool yOk = Near((float)s.YWide(distance, laneA, 0, left), (float)expectedY);
            if (!yOk) fail++;
            sb.AppendLine($"WIDE IND7 y funnel wide={s.YWide(distance, laneA, 0, left):F3} "
                + $"expected={expectedY:F3} lane={s.Y(distance, laneA, 0):F3} -> "
                + (yOk ? "ok" : "FAIL"));

            // The renderer and the hit effects share one anchor, per shape.
            bool anchorOk = true;
            foreach (int mask in new[] { left, right, full })
            {
                int anchor = Play.WideBumper.First(mask);
                Play.NoteFieldRotation.Rotate(
                    Play.NoteFieldLayout.BaseLaneX(anchor)
                        + Play.WideBumper.CenterOffset(mask)
                        + s.XWide(0, anchor, 0, mask),
                    Play.NoteFieldLayout.PlayfieldY(s.YWide(0, anchor, 0, mask)),
                    Play.NoteFieldLayout.JudgeLineCenterX,
                    Play.NoteFieldRotation.PivotYOf(s.JudgementLineY),
                    s.FieldRotationWide(anchor, 0, mask), out double expectedX,
                    out double expectedAnchorY);
                anchorOk &= Play.NoteFieldGeometry.TryWideJudgeAnchor(s, mask, anchor, 0, 0,
                        out double wideX, out double wideY, out float wideDeg)
                    && Near((float)wideX, (float)expectedX)
                    && Near((float)wideY, (float)expectedAnchorY)
                    && Near(wideDeg, (float)(mask == left ? 30 : mask == right ? -45 : 0));
            }
            if (!anchorOk) fail++;
            sb.AppendLine("WIDE IND7 anchor per shape=" + anchorOk + " -> "
                + (anchorOk ? "ok" : "FAIL"));

            // Parsing plumbing: slots 7..9 have to look like lane families to ModDefaults / suffixes.
            bool plumbing = Play.ModDefaults.TryGet("xoffsetind7", out double def7) && def7 == 0.0
                && Play.ModDefaults.TryGet("scrollind8", out double def8) && def8 == 1.0
                && Play.ModDefaults.TryGet("notealpind9", out double def9) && def9 == 1.0
                && GroupModSuffix.TrySplitLaneBase("xoffsetind8", out _, out int slot8) && slot8 == 8
                && GroupModSuffix.TrySplit("xoffsetind9group3", out string baseName, out int group)
                && baseName == "xoffsetind9" && group == 3
                && GroupModSuffix.IsSupportedBase("notealpind7")
                && GroupModSuffix.IsSupportedBase("fieldrotind8") == false
                && Play.ModDefaults.TryGet("fieldrotind8", out double defRot) && defRot == 0.0
                && GroupModSuffix.IsSupportedBase("yoffsetindb9")
                && GroupModSuffix.IsSupportedBase("scrollind7")
                && Play.WideBumper.ModSlot(Play.WideBumper.Left3) == 7
                && Play.WideBumper.ModSlot(Play.WideBumper.Right3) == 8
                && Play.WideBumper.ModSlot(Play.WideBumper.Full4) == 9;
            if (!plumbing) fail++;
            sb.AppendLine("WIDE IND7 plumbing defaults/suffix/slots=" + plumbing + " -> "
                + (plumbing ? "ok" : "FAIL"));

            sb.AppendLine("wide ind7 checks failed=" + fail);
        }

        /// <summary>
        /// Custom Songs Mod wide bumpers (.vsc types 9..12): a bar spanning 3 or 4 key columns that
        /// any covered column's key hits. Covered-column math, the loose window for the normal
        /// types, the graded windows for the strict types and the auto-miss are all pure C#.
        /// </summary>
        static void CheckWideBumper(StringBuilder sb)
        {
            int fail = 0;

            bool masks = Play.WideBumper.MaskFor(9, 0) == Play.WideBumper.Left3
                && Play.WideBumper.MaskFor(9, 2) == Play.WideBumper.Left3
                && Play.WideBumper.MaskFor(9, 3) == Play.WideBumper.Right3
                && Play.WideBumper.MaskFor(10, 0) == Play.WideBumper.Full4
                && Play.WideBumper.MaskFor(11, 3) == Play.WideBumper.Right3
                && Play.WideBumper.MaskFor(12, 1) == Play.WideBumper.Full4
                && Play.WideBumper.MaskFor(1, 0) == 0
                && Play.WideBumper.IsWideType(9) && Play.WideBumper.IsWideType(12)
                && !Play.WideBumper.IsWideType(8)
                && Play.WideBumper.IsStrictType(11) && !Play.WideBumper.IsStrictType(10)
                && Play.WideBumper.Count(Play.WideBumper.Left3) == 3
                && Play.WideBumper.Count(Play.WideBumper.Full4) == 4
                && Play.WideBumper.Covers(Play.WideBumper.Left3, 2)
                && !Play.WideBumper.Covers(Play.WideBumper.Left3, 3)
                && Play.WideBumper.Covers(Play.WideBumper.Right3, 3);
            bool geometry = Play.WideBumper.First(Play.WideBumper.Right3) == 1
                && Play.WideBumper.Last(Play.WideBumper.Right3) == 3
                && Near((float)Play.WideBumper.CenterOffset(Play.WideBumper.Left3), 23f)
                && Near((float)Play.WideBumper.CenterOffset(Play.WideBumper.Right3), 23f)
                && Near((float)Play.WideBumper.CenterOffset(Play.WideBumper.Full4), 34.5f)
                && Near((float)Play.WideBumper.Width(Play.WideBumper.Left3), 69f)
                && Near((float)Play.WideBumper.Width(Play.WideBumper.Full4), 92f)
                && Play.WideBumper.ArtSuffix(Play.WideBumper.Left3) == "3l"
                && Play.WideBumper.ArtSuffix(Play.WideBumper.Right3) == "3r"
                && Play.WideBumper.ArtSuffix(Play.WideBumper.Full4) == "4"
                && Play.WideBumper.StrictArtSuffix(Play.WideBumper.Left3) == "3sl"
                && Play.WideBumper.StrictArtSuffix(Play.WideBumper.Right3) == "3sr"
                && Play.WideBumper.StrictArtSuffix(Play.WideBumper.Full4) == "4";
            if (!masks) fail++;
            if (!geometry) fail++;

            // ---- build: wide rows land in the wide cursor, not in a lane
            var chart = VscParser.Parse(
                "0,3,0,b:120\n"
                + "1000,9,0\n"
                + "2000,9,3\n"
                + "3000,10,0\n"
                + "4000,11,3\n"
                + "5000,12,1\n");
            var built = new Play.PlaySession();
            built.Build(chart, 240);
            bool buildOk = chart.Events.Count == 6
                && built.NoteCount == 5
                && built.WideLaneNotes.Count == 5
                && built.WideLaneNotes[0].Covered == Play.WideBumper.Left3
                && built.WideLaneNotes[1].Covered == Play.WideBumper.Right3
                && built.WideLaneNotes[2].Covered == Play.WideBumper.Full4
                && built.WideLaneNotes[3].Covered == Play.WideBumper.Right3
                && built.WideLaneNotes[3].Kind == Play.NoteKind.WideStrict
                && built.WideLaneNotes[4].Kind == Play.NoteKind.WideStrict
                && built.WideLaneNotes[4].Covered == Play.WideBumper.Full4
                && built.Lanes[0].Count == 0 && built.Lanes[4].Count == 0;
            if (!buildOk) fail++;
            sb.AppendLine($"WIDE BUMPER masks={masks} geometry={geometry} build={buildOk} "
                + $"notes={built.WideLaneNotes.Count} count={built.NoteCount} -> "
                + (buildOk ? "ok" : "FAIL"));

            // ---- one covered column is enough to hit a bar
            Play.PlaySession Press(string text, int lane, double atMs)
            {
                var session = new Play.PlaySession();
                session.Build(VscParser.Parse(text), 240);
                var held = new bool[4];
                var pressed = new bool[4];
                for (double t = 0; t <= atMs + 400; t += 1.0)
                {
                    bool down = t >= atMs && t < atMs + 1.0;
                    pressed[lane] = down;
                    held[lane] = down;
                    session.Update(t, held, pressed);
                }
                return session;
            }

            var hitByMiddle = Press("0,3,0,b:120\n1000,9,0\n", 2, 1000);
            var hitByOuter = Press("0,3,0,b:120\n1000,9,3\n", 3, 1000);
            var uncovered = Press("0,3,0,b:120\n1000,9,0\n", 3, 1000);
            var fullAny = Press("0,3,0,b:120\n1000,10,0\n", 3, 1000);
            bool coveredHits = hitByMiddle.Acrit == 1 && hitByMiddle.Miss == 0
                && hitByOuter.Acrit == 1 && hitByOuter.Miss == 0
                && fullAny.Acrit == 1 && fullAny.Miss == 0
                && uncovered.Acrit == 0 && uncovered.Miss == 1;
            if (!coveredHits) fail++;
            sb.AppendLine($"WIDE BUMPER covered-hit 3l/col2={hitByMiddle.Acrit} "
                + $"3r/col3={hitByOuter.Acrit} 4/col3={fullAny.Acrit} "
                + $"3l/col3(miss)={uncovered.Miss} -> " + (coveredHits ? "ok" : "FAIL"));

            // ---- normal types take the loose bumper window and score a.critical
            var early = Press("0,3,0,b:120\n1000,9,0\n", 0, 800);     // 200 ms early
            var late = Press("0,3,0,b:120\n1000,10,0\n", 1, 1150);    // 150 ms late
            bool loose = early.Acrit == 1 && early.Miss == 0
                && late.Acrit == 1 && late.Miss == 0;
            if (!loose) fail++;
            sb.AppendLine($"WIDE BUMPER loose window early200={early.Acrit}/{early.Miss} "
                + $"late150={late.Acrit}/{late.Miss} -> " + (loose ? "ok" : "FAIL"));

            // ---- strict types grade like a bumper timing note
            var strictCenter = Press("0,3,0,b:120\n1000,11,0\n", 1, 990);
            var strictCrit = Press("0,3,0,b:120\n1000,11,0\n", 1, 960);
            var strictGood = Press("0,3,0,b:120\n1000,12,0\n", 3, 1120);
            var strictEarlyMiss = Press("0,3,0,b:120\n1000,11,0\n", 2, 830);
            bool graded = strictCenter.Acrit == 1
                && strictCrit.Crit == 1 && strictCrit.Acrit == 0
                && strictGood.Good == 1 && strictGood.Miss == 0
                && strictEarlyMiss.Miss == 1 && strictEarlyMiss.Acrit == 0;
            if (!graded) fail++;
            sb.AppendLine($"WIDE BUMPER strict grade acrit={strictCenter.Acrit} "
                + $"crit={strictCrit.Crit} good={strictGood.Good} earlyMiss={strictEarlyMiss.Miss} -> "
                + (graded ? "ok" : "FAIL"));

            // ---- judgement carries the mask so effects can centre on the bar
            var anchored = new Play.PlaySession();
            anchored.Build(VscParser.Parse("0,3,0,b:120\n1000,10,0\n"), 240);
            anchored.Update(999, new bool[4], new bool[4]);
            anchored.Update(1000, new[] { true, false, false, false },
                new[] { true, false, false, false });
            bool hitFields = anchored.JudgementsThisUpdate.Count == 1
                && anchored.JudgementsThisUpdate[0].Kind == Play.HitKind.Wide
                && anchored.JudgementsThisUpdate[0].Lane == 0
                && anchored.JudgementsThisUpdate[0].Covered == Play.WideBumper.Full4;
            if (!hitFields) fail++;
            sb.AppendLine("WIDE BUMPER hit fields kind="
                + (anchored.JudgementsThisUpdate.Count > 0
                    ? anchored.JudgementsThisUpdate[0].Kind + "/lane" + anchored.JudgementsThisUpdate[0].Lane
                      + "/mask" + anchored.JudgementsThisUpdate[0].Covered
                    : "none")
                + " -> " + (hitFields ? "ok" : "FAIL"));

            // ---- autoplay clears the whole wide cursor
            var autoChart = VscParser.Parse(
                "0,3,0,b:120\n1000,9,0\n1100,9,3\n1300,10,0\n1500,11,3\n1700,12,0\n");
            var auto = new Play.PlaySession { Autoplay = true };
            auto.Build(autoChart, 240);
            var autoHit = new bool[4];
            for (double t = 0; t <= 3000; t += 1.0) auto.Update(t, autoHit, autoHit);
            bool autoplayOk = auto.Acrit == auto.NoteCount && auto.Miss == 0 && auto.IsComplete();
            if (!autoplayOk) fail++;
            sb.AppendLine($"WIDE BUMPER autoplay acrit={auto.Acrit}/{auto.NoteCount} "
                + $"miss={auto.Miss} complete={auto.IsComplete()} -> "
                + (autoplayOk ? "ok" : "FAIL"));

            // ---- noinput groups draw wide bars without judging them
            var fake = new Play.PlaySession();
            fake.Build(VscParser.Parse(
                "0,3,0,b:120\n"
                + "timinggroup(noinput){\n1000,10,0\n};\n"), 240);
            bool fakeOk = fake.NoteCount == 0 && fake.WideLaneNotes.Count == 0
                && fake.VisualWideLaneNotes.Count == 1
                && fake.VisualWideLaneNotes[0].Covered == Play.WideBumper.Full4;
            if (!fakeOk) fail++;
            sb.AppendLine($"WIDE BUMPER noinput judged={fake.WideLaneNotes.Count} "
                + $"visual={fake.VisualWideLaneNotes.Count} count={fake.NoteCount} -> "
                + (fakeOk ? "ok" : "FAIL"));

            // ---- one key press belongs to one bar, even when two bars overlap in their columns
            Play.PlaySession RunWide(string text, double untilMs, int[] lanes, double[] times)
            {
                var session = new Play.PlaySession();
                session.Build(VscParser.Parse(text), 240);
                var held = new bool[4];
                var pressed = new bool[4];
                for (double t = 0; t <= untilMs; t += 1.0)
                {
                    Array.Clear(pressed, 0, pressed.Length);
                    for (int i = 0; i < times.Length; i++)
                    {
                        bool down = t >= times[i] && t < times[i] + 1.0;
                        if (down) pressed[lanes[i]] = true;
                        held[lanes[i]] = down;
                    }
                    session.Update(t, held, pressed);
                }
                return session;
            }

            // 3-left then 3-right 150 ms later: the shared middle column used to judge both.
            const string pairText = "0,3,0,b:120\n1000,9,0\n1150,9,3\n";
            var onePress = RunWide(pairText, 1500, new[] { 1 }, new[] { 1010.0 });
            var twoPress = RunWide(pairText, 1500, new[] { 1, 1 }, new[] { 1010.0, 1150.0 });
            var chord = RunWide("0,3,0,b:120\n1000,9,0\n1000,9,3\n", 1500,
                new[] { 0, 3 }, new[] { 1000.0, 1000.0 });
            var wideThen = RunWide("0,3,0,b:120\n1000,10,0\n1080,9,0\n", 1500,
                new[] { 1 }, new[] { 1000.0 });
            bool singlePressOnly = onePress.Acrit == 1 && onePress.Miss == 1
                && twoPress.Acrit == 2 && twoPress.Miss == 0
                && chord.Acrit == 2 && chord.Miss == 0
                && wideThen.Acrit == 1 && wideThen.Miss == 1;
            if (!singlePressOnly) fail++;
            sb.AppendLine($"WIDE BUMPER one-press-one-bar overlap="
                + $"{onePress.Acrit}/{onePress.Miss} two-press={twoPress.Acrit}/{twoPress.Miss} "
                + $"chord={chord.Acrit}/{chord.Miss} wide-first={wideThen.Acrit}/{wideThen.Miss} -> "
                + (singlePressOnly ? "ok" : "FAIL"));

            // ---- wide mines (13/14) follow the original mine rule: let go to dodge, hold to step
            bool mineMasks = Play.WideBumper.MaskFor(13, 0) == Play.WideBumper.Left3
                && Play.WideBumper.MaskFor(13, 3) == Play.WideBumper.Right3
                && Play.WideBumper.MaskFor(14, 0) == Play.WideBumper.Full4
                && Play.WideBumper.IsMineType(13) && Play.WideBumper.IsMineType(14)
                && !Play.WideBumper.IsMineType(9) && !Play.WideBumper.IsStrictType(13)
                && Play.WideBumper.MineArtSuffix(Play.WideBumper.Left3) == "3b"
                && Play.WideBumper.MineArtSuffix(Play.WideBumper.Full4) == "4b";
            if (!mineMasks) fail++;

            var mineBuilt = new Play.PlaySession();
            mineBuilt.Build(VscParser.Parse("0,3,0,b:120\n1000,13,0\n2000,14,0\n"), 240);
            bool mineBuildOk = mineBuilt.NoteCount == 2
                && mineBuilt.WideLaneNotes.Count == 2
                && mineBuilt.WideLaneNotes[0].Kind == Play.NoteKind.WideMine
                && mineBuilt.WideLaneNotes[0].Covered == Play.WideBumper.Left3
                && mineBuilt.WideLaneNotes[1].Covered == Play.WideBumper.Full4;
            if (!mineBuildOk) fail++;
            sb.AppendLine($"WIDE MINE masks={mineMasks} build={mineBuildOk} -> "
                + (mineMasks && mineBuildOk ? "ok" : "FAIL"));

            Play.PlaySession RunMine(string text, int holdLane, double fromMs, double toMs,
                double untilMs)
            {
                var session = new Play.PlaySession();
                session.Build(VscParser.Parse(text), 240);
                var held = new bool[4];
                var pressed = new bool[4];
                for (double t = 0; t <= untilMs; t += 1.0)
                {
                    Array.Clear(held, 0, held.Length);
                    Array.Clear(pressed, 0, pressed.Length);
                    if (holdLane >= 0)
                    {
                        bool down = t >= fromMs && t <= toMs;
                        held[holdLane] = down;
                        pressed[holdLane] = down && t < fromMs + 1.0;
                    }
                    session.Update(t, held, pressed);
                }
                return session;
            }

            const string mine3 = "0,3,0,b:120\n1000,13,0\n";
            const string mine4 = "0,3,0,b:120\n1000,14,0\n";
            var dodged = RunMine(mine3, -1, 0, 0, 1400);
            var stepped = RunMine(mine3, 1, 980, 1040, 1400);
            var outsideColumn = RunMine(mine3, 3, 980, 1040, 1400);
            var steppedFull = RunMine(mine4, 3, 980, 1040, 1400);
            var notYet = RunMine(mine3, -1, 0, 0, 1030);
            bool minesOk = dodged.Acrit == 1 && dodged.Miss == 0
                && stepped.Miss == 1 && stepped.Acrit == 0
                && outsideColumn.Acrit == 1 && outsideColumn.Miss == 0
                && steppedFull.Miss == 1
                && notYet.AccuracyCount == 0;
            if (!minesOk) fail++;
            sb.AppendLine($"WIDE MINE dodge={dodged.Acrit}/{dodged.Miss} "
                + $"stepped={stepped.Acrit}/{stepped.Miss} "
                + $"outside-col={outsideColumn.Acrit}/{outsideColumn.Miss} "
                + $"4wide-stepped={steppedFull.Miss} early={notYet.AccuracyCount} -> "
                + (minesOk ? "ok" : "FAIL"));

            var mineAuto = new Play.PlaySession { Autoplay = true };
            mineAuto.Build(VscParser.Parse(mine3 + "1200,13,3\n1400,14,0\n"), 240);
            var mineAutoKeys = new bool[4];
            for (double t = 0; t <= 2000; t += 1.0) mineAuto.Update(t, mineAutoKeys, mineAutoKeys);
            bool mineAutoOk = mineAuto.Acrit == mineAuto.NoteCount && mineAuto.Miss == 0
                && mineAuto.IsComplete();
            if (!mineAutoOk) fail++;
            sb.AppendLine($"WIDE MINE autoplay acrit={mineAuto.Acrit}/{mineAuto.NoteCount} "
                + $"miss={mineAuto.Miss} complete={mineAuto.IsComplete()} -> "
                + (mineAutoOk ? "ok" : "FAIL"));

            // ---- a press belongs to one note across the lane pass and the wide cursor
            // Bumper lane 4 is hit by keys 0|1, and a 3-wide bar covers column 1: one press used to
            // judge both. The bar is due first, so it keeps the press and the bumper has to miss.
            var bumperSameBeat = RunWide("0,3,0,b:120\n1000,8,0\n1000,9,0\n", 1600,
                new[] { 1 }, new[] { 1000.0 });
            // Reversed order: the bumper is due first, so it keeps the press and the bar misses.
            var bumperEarlier = RunWide("0,3,0,b:120\n1000,8,0\n1200,9,0\n", 1600,
                new[] { 1 }, new[] { 1000.0 });
            // Two real presses still judge both (key 1 for the bar, key 0 for the bumper).
            var bumperTwoKeys = RunWide("0,3,0,b:120\n1000,8,0\n1000,9,0\n", 1600,
                new[] { 1, 0 }, new[] { 1000.0, 1010.0 });
            // A key chip on a covered column behaves the same way.
            var chipSameBeat = RunWide("0,3,0,b:120\n1000,0,1\n1000,9,0\n", 1600,
                new[] { 1 }, new[] { 1000.0 });
            bool laneConflict = bumperSameBeat.Acrit == 1 && bumperSameBeat.Miss == 1
                && bumperEarlier.Acrit == 1 && bumperEarlier.Miss == 1
                && bumperTwoKeys.Acrit == 2 && bumperTwoKeys.Miss == 0
                && chipSameBeat.Acrit == 1 && chipSameBeat.Miss == 1;
            if (!laneConflict) fail++;
            sb.AppendLine($"WIDE BUMPER vs lanes bumper-same={bumperSameBeat.Acrit}/"
                + $"{bumperSameBeat.Miss} bumper-first={bumperEarlier.Acrit}/"
                + $"{bumperEarlier.Miss} two-keys={bumperTwoKeys.Acrit}/"
                + $"{bumperTwoKeys.Miss} chip-same={chipSameBeat.Acrit}/{chipSameBeat.Miss} -> "
                + (laneConflict ? "ok" : "FAIL"));

            sb.AppendLine("wide bumper checks failed=" + fail);
        }

        static void CheckSongQuery(StringBuilder sb)
        {
            var songs = new List<SongEntry>
            {
                new SongEntry
                {
                    FolderRel = "alpha", Title = "中文曲目", Artist = "Artist A", BpmDisplay = "120",
                    Difficulties = { "FINALE", "ENCORE" },
                },
                new SongEntry
                {
                    FolderRel = "beta", Title = "Beta Song", Artist = "中文作者", BpmDisplay = "90-180",
                    Difficulties = { "OPENING" },
                },
                new SongEntry
                {
                    FolderRel = "gamma", Title = "Gamma", Artist = "Artist C", BpmDisplay = "Variable",
                    Difficulties = { "FINALE" },
                },
            };

            var query = new SongQuery();
            query.Search = "中文";
            var found = query.Apply(songs);
            bool searchOk = found.Count == 2 && found.Exists(s => s.FolderRel == "alpha")
                                            && found.Exists(s => s.FolderRel == "beta");

            query.Search = string.Empty;
            query.Difficulty = "FINALE";
            var filtered = query.Apply(songs);
            bool filterOk = filtered.Count == 2 && filtered.TrueForAll(s => s.Difficulties.Contains("FINALE"));

            query.Difficulty = string.Empty;
            query.SortMode = SongSortMode.Bpm;
            query.Descending = true;
            var byBpm = query.Apply(songs);
            bool bpmOk = byBpm.Count == 3 && byBpm[0].FolderRel == "alpha"
                                           && byBpm[1].FolderRel == "beta"
                                           && byBpm[2].FolderRel == "gamma";

            query.SortMode = SongSortMode.Title;
            query.Descending = true;
            var byTitle = query.Apply(songs);
            bool titleOk = byTitle.Count == 3 && byTitle[0].FolderRel == "alpha";

            query.Search = "definitely missing";
            bool emptyOk = query.Apply(songs).Count == 0;
            var difficulties = SongQuery.CollectDifficulties(songs);
            bool difficultyListOk = difficulties.Count == 3 && difficulties.Contains("FINALE")
                                    && difficulties.Contains("OPENING") && difficulties.Contains("ENCORE");

            int fail = 0;
            if (!searchOk) fail++;
            if (!filterOk) fail++;
            if (!bpmOk) fail++;
            if (!titleOk) fail++;
            if (!emptyOk) fail++;
            if (!difficultyListOk) fail++;
            sb.AppendLine($"SONG QUERY search={searchOk} filter={filterOk} bpm-sort={bpmOk} "
                          + $"title-sort={titleOk} empty={emptyOk} difficulties={difficultyListOk}");
            sb.AppendLine("song query checks failed=" + fail);
        }

        static void CheckSettingsClamp(StringBuilder sb)
        {
            var settings = new App.AppSettings
            {
                TimingOffsetMs = 999,
                VisualOffsetMs = -999,
                NoteSpeed = 40,
                MusicVolume = -12,
                BackgroundParticleDensity = 99,
                FrameRateIndex = 99,
                VSync = true,
                LaneKeys = new[] { "D", "D", "Space", "" },
                ResolutionWidth = 20,
                ResolutionHeight = 20,
            };
            settings.Clamp();
            bool ok = Math.Abs(settings.TimingOffsetMs - 300) < 0.001
                      && Math.Abs(settings.VisualOffsetMs + 300) < 0.001
                      && settings.NoteSpeed == 20
                      && settings.MusicVolume == 0
                      && settings.BackgroundParticleDensity == 3
                      && settings.FrameRateIndex == 4
                      && settings.VSync
                      && settings.GameplayFrameRate == 120
                      && settings.LaneKeys.Length == 4
                      && settings.LaneKeys[0] == "D"
                      && settings.LaneKeys[1] == "F"
                      && settings.LaneKeys[2] == "J"
                      && settings.LaneKeys[3] == "K"
                      && settings.ResolutionWidth == 640
                      && settings.ResolutionHeight == 360;
            var copy = settings.Clone();
            ok &= copy.TimingOffsetMs == settings.TimingOffsetMs
                  && copy.MusicVolume == settings.MusicVolume
                  && copy.BackgroundParticleDensity == settings.BackgroundParticleDensity
                  && copy.FrameRateIndex == settings.FrameRateIndex
                  && copy.VSync;
            ok &= App.AppSettings.FrameRateOptions.Length == 10
                  && App.AppSettings.FrameRateOptions[0] == 30
                  && App.AppSettings.FrameRateOptions[4] == 120
                  && App.AppSettings.FrameRateOptions[9] == 1000;
            var lowDensity = new App.AppSettings { BackgroundParticleDensity = -9 };
            lowDensity.Clamp();
            ok &= lowDensity.BackgroundParticleDensity == 0;
            sb.AppendLine($"SETTINGS clamp={ok}");
            sb.AppendLine("settings checks failed=" + (ok ? 0 : 1));
        }

        /// <summary>
        /// The gameplay settings page grew to nine rows (four of them HUD display options), so it
        /// lays out in two columns. Every row must stay inside the panel and the columns must not
        /// overlap, otherwise a row is unreachable with the mouse.
        /// </summary>
        static void CheckSettingsLayout(StringBuilder sb)
        {
            int fail = 0;
            var panel = new Rect(View.SettingsView.GameplayPanelX, View.SettingsView.GameplayPanelY,
                View.SettingsView.GameplayPanelW, View.SettingsView.GameplayPanelH);
            int rows = View.SettingsView.GameplayRowCount;
            for (int i = 0; i < rows; i++)
            {
                var row = View.SettingsView.GameplayRowRect(i);
                bool inside = row.x >= panel.x && row.y >= panel.y
                              && row.xMax <= panel.xMax && row.yMax <= panel.yMax;
                if (!inside) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "SETTINGS row {0} x={1:0} y={2:0} w={3:0} h={4:0} inside={5}",
                    i, row.x, row.y, row.width, row.height, inside));
            }

            bool ordered = true;
            for (int i = 1; i < View.SettingsView.GameplayLeftRows; i++)
                ordered &= View.SettingsView.GameplayRowRect(i - 1).yMax
                           <= View.SettingsView.GameplayRowRect(i).y;
            for (int i = View.SettingsView.GameplayLeftRows + 1; i < rows; i++)
                ordered &= View.SettingsView.GameplayRowRect(i - 1).yMax
                           <= View.SettingsView.GameplayRowRect(i).y;
            if (!ordered) fail++;

            var leftLast = View.SettingsView.GameplayRowRect(View.SettingsView.GameplayLeftRows - 1);
            var rightFirst = View.SettingsView.GameplayRowRect(View.SettingsView.GameplayLeftRows);
            bool gap = rightFirst.x >= leftLast.xMax + 8f;
            if (!gap) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "SETTINGS columns rows={0} ordered={1} leftMax={2:0} rightX={3:0} gap={4} -> {5}",
                rows, ordered, leftLast.xMax, rightFirst.x, gap, gap ? "ok" : "FAIL"));

            // A gameplay column is narrower than the full-width rows, so its controls switch to the
            // compact offsets; they must still end before the row's right edge and never overlap.
            float column = View.SettingsView.GameplayColumnW;
            bool narrow = View.SettingsView.IsNarrowRow(column);
            float labelEdge = View.SettingsView.NarrowLabelInset + View.SettingsView.NarrowDescWidth;
            bool controlsFit = narrow
                && View.SettingsView.NarrowTrackX + View.SettingsView.NarrowTrackW <= column
                && View.SettingsView.NarrowValueX + View.SettingsView.NarrowValueW <= column
                && View.SettingsView.NarrowButtonX + View.SettingsView.NarrowButtonW <= column
                && View.SettingsView.NarrowTrackX + View.SettingsView.NarrowTrackW
                   <= View.SettingsView.NarrowValueX
                && labelEdge <= View.SettingsView.NarrowButtonX
                && !View.SettingsView.IsNarrowRow(1218f);
            if (!controlsFit) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "SETTINGS controls narrow={0} trackEnd={1:0} valueEnd={2:0} buttonEnd={3:0} column={4:0} -> {5}",
                narrow,
                View.SettingsView.NarrowTrackX + View.SettingsView.NarrowTrackW,
                View.SettingsView.NarrowValueX + View.SettingsView.NarrowValueW,
                View.SettingsView.NarrowButtonX + View.SettingsView.NarrowButtonW,
                column, controlsFit ? "ok" : "FAIL"));

            // Rows shrank to fit eleven of them: every control must still end inside the row.
            float rowH = View.SettingsView.GameplayRowH;
            bool verticalFit =
                View.SettingsView.RowLabelTop + View.SettingsView.RowLabelH <= rowH
                && View.SettingsView.RowDescTop + View.SettingsView.RowDescH <= rowH
                && View.SettingsView.RowControlTop + View.SettingsView.RowControlH <= rowH
                && View.SettingsView.RowSliderTop + View.SettingsView.RowSliderH <= rowH
                && View.SettingsView.RowValueTop + View.SettingsView.RowValueH <= rowH;
            if (!verticalFit) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "SETTINGS vertical rowH={0:0} labelEnd={1:0} descEnd={2:0} controlEnd={3:0} -> {4}",
                rowH,
                View.SettingsView.RowLabelTop + View.SettingsView.RowLabelH,
                View.SettingsView.RowDescTop + View.SettingsView.RowDescH,
                View.SettingsView.RowControlTop + View.SettingsView.RowControlH,
                verticalFit ? "ok" : "FAIL"));
            sb.AppendLine("settings layout checks failed=" + fail);
        }

        static void CheckKeyBindings(StringBuilder sb)
        {
            int fail = 0;
            var keys = App.LaneKeyBindings.CreateDefaults();
            bool swapOk = App.LaneKeyBindings.AssignWithSwap(keys, 0, "J")
                          && keys[0] == "J" && keys[2] == "D";
            if (!swapOk) fail++;

            var beforeReserved = (string[])keys.Clone();
            bool reservedRejected = !App.LaneKeyBindings.AssignWithSwap(keys, 1, "Space")
                                    && keys[1] == beforeReserved[1];
            if (!reservedRejected) fail++;

            var malformed = new[] { "D", "D", "Space", "" };
            App.LaneKeyBindings.Normalize(malformed);
            bool normalizeOk = malformed[0] == "D" && malformed[1] == "F"
                               && malformed[2] == "J" && malformed[3] == "K";
            if (!normalizeOk) fail++;

            bool captureOk = View.KeyBindingUtility.TryGetCapturedKey(KeyCode.A, out string captured)
                             && captured == "A"
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.Alpha3, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.R, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.Alpha7, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.KeypadDivide, out _)
                             && !View.KeyBindingUtility.TryGetCapturedKey(KeyCode.Space, out _)
                             && View.KeyBindingUtility.TryGetCapturedKey(KeyCode.LeftShift, out _)
                             && View.KeyBindingUtility.ToKeyCode("J", 0) == KeyCode.J
                             && View.KeyBindingUtility.ToKeyCode("KeypadDivide", 0) == KeyCode.KeypadDivide
                             && View.KeyBindingUtility.ToKeyCode("not-a-key", 0) == KeyCode.D;
            if (!captureOk) fail++;

            var special = App.LaneKeyBindings.CreateDefaults();
            bool specialSetOk =
                App.LaneKeyBindings.AssignWithSwap(special, 0, "Alpha3")
                && App.LaneKeyBindings.AssignWithSwap(special, 1, "R")
                && App.LaneKeyBindings.AssignWithSwap(special, 2, "Alpha7")
                && App.LaneKeyBindings.AssignWithSwap(special, 3, "KeypadDivide")
                && special[0] == "Alpha3" && special[1] == "R"
                && special[2] == "Alpha7" && special[3] == "KeypadDivide";
            if (!specialSetOk) fail++;

            var settings = new App.AppSettings
            {
                LaneKeys = new[] { "A", "S", "L", "Semicolon" },
            };
            var copy = settings.Clone();
            copy.LaneKeys[0] = "Z";
            bool deepCopyOk = settings.LaneKeys[0] == "A" && copy.LaneKeys[0] == "Z";
            if (!deepCopyOk) fail++;

            sb.AppendLine($"KEYS swap={swapOk} reserved={reservedRejected} normalize={normalizeOk} "
                          + $"capture={captureOk} special-set={specialSetOk} deep-copy={deepCopyOk}");
            sb.AppendLine("key binding checks failed=" + fail);
        }

        static void CheckExternalStorageSchema(StringBuilder sb)
        {
            string root = Directory.GetCurrentDirectory();
            bool contentOk = File.Exists(Path.Combine(root, "Content", "Play", "sp_note_chip_normal_0.png"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_credits.png"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_credits.txt"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_monacovs.png"))
                             && File.Exists(Path.Combine(root, "Content", "Fonts", "fnt_monacovs.txt"));
            string[] plauditeMasks =
            {
                "transparent", "pyromania", "valor", "unraveling", "supernova", "libertia",
                "stopmotion", "convergence", "red", "plaudite", "astellion",
            };
            bool jacketMasksOk = true;
            foreach (string name in plauditeMasks)
                jacketMasksOk &= File.Exists(Path.Combine(root, "Content", "Play", "JacketMasks",
                    "song_" + name + "_0.png"));
            string contentFonts = Path.Combine(root, "Content", "Fonts");
            bool fontPathOk = string.Equals(View.HudView.ResolveFontsDirectory(Path.Combine(root, "Content")),
                                  contentFonts, StringComparison.OrdinalIgnoreCase)
                              && string.Equals(View.HudView.ResolveFontsDirectory(root),
                                  contentFonts, StringComparison.OrdinalIgnoreCase);
            var scoreFont = View.BitmapFont.Load(Path.Combine(contentFonts, "fnt_credits.png"),
                Path.Combine(contentFonts, "fnt_credits.txt"));
            var bodyFont = View.BitmapFont.Load(Path.Combine(contentFonts, "fnt_monacovs.png"),
                Path.Combine(contentFonts, "fnt_monacovs.txt"));
            bool fontGlyphsOk = scoreFont.Valid && scoreFont.Measure("1010000") > 0f
                                && bodyFont.Valid && bodyFont.Measure("Weavers") > 0f;

            var source = new App.AppSettings
            {
                TimingOffsetMs = 12,
                VisualOffsetMs = -7,
                NoteSpeed = 9,
                MusicVolume = 65,
                BackgroundParticleDensity = 3,
                LaneKeys = new[] { "A", "S", "L", "Semicolon" },
                Autoplay = true,
                Fullscreen = true,
                VSync = true,
                FrameRateIndex = 7,
                ResolutionWidth = 1920,
                ResolutionHeight = 1080,
            };
            var data = new App.SaveData
            {
                lastSong = "APO",
                lastDifficulty = "ENCORE",
            };
            data.ReadSettings(source);
            var roundTrip = JsonUtility.FromJson<App.SaveData>(JsonUtility.ToJson(data));
            var loaded = new App.AppSettings();
            roundTrip.WriteSettings(loaded);
            bool saveOk = Math.Abs(loaded.TimingOffsetMs - 12) < 0.001
                          && Math.Abs(loaded.VisualOffsetMs + 7) < 0.001
                          && loaded.NoteSpeed == 9
                          && loaded.MusicVolume == 65
                          && loaded.BackgroundParticleDensity == 3
                          && loaded.LaneKeys.Length == 4
                          && loaded.LaneKeys[0] == "A"
                          && loaded.LaneKeys[3] == "Semicolon"
                          && loaded.Autoplay
                          && loaded.Fullscreen
                          && loaded.VSync
                          && loaded.FrameRateIndex == 7
                          && loaded.GameplayFrameRate == 240
                          && loaded.ResolutionWidth == 1920
                          && roundTrip.lastSong == "APO"
                          && roundTrip.lastDifficulty == "ENCORE";

            var legacyData = JsonUtility.FromJson<App.SaveData>("{\"version\":1}");
            var legacySettings = new App.AppSettings { BackgroundParticleDensity = 0 };
            legacyData.WriteSettings(legacySettings);
            bool legacyDefaultOk = legacySettings.BackgroundParticleDensity == 1;
            legacySettings.Clamp();
            legacyDefaultOk &= legacySettings.LaneKeys.Length == 4
                               && !legacySettings.VSync
                               && legacySettings.FrameRateIndex == 4
                               && legacySettings.LaneKeys[0] == "D"
                               && legacySettings.LaneKeys[1] == "F"
                               && legacySettings.LaneKeys[2] == "J"
                               && legacySettings.LaneKeys[3] == "K";

            sb.AppendLine($"EXTERNAL storage content={contentOk} jackets={jacketMasksOk} fonts={fontPathOk}/{fontGlyphsOk} "
                          + $"save-json={saveOk} legacy-particles={legacyDefaultOk}");
            sb.AppendLine("external storage checks failed=" +
                          ((contentOk && jacketMasksOk && fontPathOk && fontGlyphsOk && saveOk && legacyDefaultOk) ? 0 : 1));
        }

        static void CheckResourceCachingAndAutoMode(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcCacheTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                byte[] png;
                var source = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                try
                {
                    var pixels = new Color[64 * 64];
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color(i / 4096f, 0.35f, 0.75f, 1f);
                    source.SetPixels(pixels);
                    source.Apply();
                    png = source.EncodeToPNG();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(source);
                }

                string firstPath = Path.Combine(root, "first.png");
                string secondPath = Path.Combine(root, "second.png");
                File.WriteAllBytes(firstPath, png);
                File.WriteAllBytes(secondPath, png);
                var first = new SongEntry { JacketPath = firstPath, FolderRel = "first", Title = "First" };
                var second = new SongEntry { JacketPath = secondPath, FolderRel = "second", Title = "Second" };
                var cache = new View.SkinProvider(View.SkinProvider.Mode.Auto, root, 1, 1024 * 1024);
                bool deferred = cache.MenuJacket(first, true) == null && cache.MenuJacket(first, false) == null
                    && cache.CachedThumbnailCount == 0 && cache.CachedJacketCount == 0;
                cache.ClearChartJacketCache();
                var thumb = cache.ChartJacketThumbnail(first);
                bool thumbOk = deferred && thumb != null && thumb.width <= 256 && thumb.height <= 256
                               && cache.CachedThumbnailBytes > 0;

                cache.Jacket(firstPath);
                cache.Jacket(secondPath);
                bool evictionOk = cache.CachedJacketCount == 1 && cache.CachedJacketBytes > 0
                    && cache.MenuJacket(first, true) == thumb && cache.MenuJacket(first, false) == thumb;
                cache.Jacket(firstPath);
                bool recentKept = cache.CachedJacketCount == 1 && cache.CachedJacketBytes > 0;
                cache.ClearChartJacketCache();
                bool clearOk = cache.CachedJacketBytes == 0 && cache.CachedJacketCount == 0
                               && cache.CachedThumbnailBytes == 0 && cache.CachedThumbnailCount == 0;

                string projectContent = Path.Combine(Directory.GetCurrentDirectory(), "Content");
                var auto = new View.SkinProvider(View.SkinProvider.Mode.Auto, projectContent);
                var fallback = new View.SkinProvider(View.SkinProvider.Mode.Placeholder, projectContent);
                bool autoModeOk = auto.Chip(0) != null && fallback.Chip(0) == null;
                if (!thumbOk) fail++;
                if (!evictionOk) fail++;
                if (!recentKept) fail++;
                if (!clearOk) fail++;
                if (!autoModeOk) fail++;
                sb.AppendLine($"CACHE thumb={thumbOk} eviction={evictionOk} recent={recentKept} "
                              + $"clear={clearOk} auto-content={autoModeOk}");
                sb.AppendLine("resource cache checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static void CheckBackgroundParticles(StringBuilder sb)
        {
            int fail = 0;
            bool densityOk = Play.BackgroundParticleField.ParticlesPerEmission(0) == 0
                             && Play.BackgroundParticleField.ParticlesPerEmission(1) == 2
                             && Play.BackgroundParticleField.ParticlesPerEmission(2) == 2
                             && Play.BackgroundParticleField.ParticlesPerEmission(3) == 1
                             && Play.BackgroundParticleField.ClampDensity(-1) == 0
                             && Play.BackgroundParticleField.ClampDensity(9) == 3;
            if (!densityOk) fail++;

            const double start = -3000.0;
            long emission = 300;
            double birth = Play.BackgroundParticleField.BirthMs(start, emission);
            bool firstOk = Play.BackgroundParticleField.TrySample(start, birth, emission, 0, 1,
                out var first);
            bool secondOk = Play.BackgroundParticleField.TrySample(start, birth, emission, 1, 1,
                out var second);
            bool repeatOk = Play.BackgroundParticleField.TrySample(start, birth, emission, 0, 1,
                out var repeated);
            bool pairOk = firstOk && secondOk
                          && first.X == second.X && first.Y == second.Y
                          && first.Frame >= 0 && first.Frame <= 3
                          && first.Alpha == 1f;
            bool deterministic = firstOk && repeated.X == first.X && repeated.Y == first.Y
                                 && repeated.VelocityX == first.VelocityX
                                 && repeated.VelocityY == first.VelocityY
                                 && repeated.Frame == first.Frame;
            bool velocityOk = firstOk
                              && Math.Abs(first.VelocityX) <= Play.BackgroundParticleField.SpeedPerTick + 0.0001f
                              && Math.Abs(first.VelocityY) <= Play.BackgroundParticleField.SpeedPerTick + 0.0001f;
            if (!pairOk) fail++;
            if (!deterministic) fail++;
            if (!velocityOk) fail++;

            double firstBirth = Play.BackgroundParticleField.BirthMs(start, 0);
            bool cadenceOk = !Play.BackgroundParticleField.TrySample(start, firstBirth - 0.01, 0, 0, 1, out _)
                             && Play.BackgroundParticleField.TrySample(start, firstBirth, 0, 0, 1, out _);
            int frameMask = 0;
            for (long i = 0; i < 64; i++)
            {
                if (Play.BackgroundParticleField.TrySample(start,
                        Play.BackgroundParticleField.BirthMs(start, i), i, 0, 1, out var sample))
                    frameMask |= 1 << sample.Frame;
            }
            bool framesOk = frameMask == 0xF;
            if (!cadenceOk || !framesOk) fail++;

            double later = birth + 6 * Play.BackgroundParticleField.TickMs;
            bool driftOk = Play.BackgroundParticleField.TrySample(start, later, emission, 0, 1,
                out var moved)
                           && Math.Abs(moved.X - (first.X + first.VelocityX * moved.AgeTicks)) < 0.001f
                           && Math.Abs(moved.Y - (first.Y + first.VelocityY * moved.AgeTicks)) < 0.001f;
            if (!driftOk) fail++;

            bool beforeBirthOk = !Play.BackgroundParticleField.TrySample(start, birth - 1, emission, 0, 1,
                out _);
            bool atLifetimeOk = !Play.BackgroundParticleField.TrySample(start,
                birth + Play.BackgroundParticleField.LifetimeMs, emission, 0, 1, out _);
            bool disabledOk = !Play.BackgroundParticleField.TrySample(start, birth, emission, 0, 0,
                out _);
            if (!beforeBirthOk || !atLifetimeOk || !disabledOk) fail++;

            bool midAlphaOk = false;
            for (long i = 0; i < 256 && !midAlphaOk; i++)
            {
                double at = Play.BackgroundParticleField.BirthMs(start, i)
                            + 60 * Play.BackgroundParticleField.TickMs;
                midAlphaOk = Play.BackgroundParticleField.TrySample(start, at, i, 0, 1, out var mid)
                             && Math.Abs(mid.Alpha - 0.5f) < 0.001f;
            }
            if (!midAlphaOk) fail++;

            bool outOfBoundsOk = false;
            for (long i = 0; i < 256 && !outOfBoundsOk; i++)
                outOfBoundsOk = !Play.BackgroundParticleField.TrySample(start,
                    Play.BackgroundParticleField.BirthMs(start, i) + 119 * Play.BackgroundParticleField.TickMs,
                    i, 0, 1, out _);
            if (!outOfBoundsOk) fail++;

            var motionChart = new VscChart();
            motionChart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var motionVsm = VsmTimeline.Parse(
                "0,4,linear,0,1,particlexpower,-1\n" +
                "0,4,linear,0,0.2,particleypower,-1\n" +
                "1,0,linear,0,2,pburstleft,-1\n" +
                "2,0,linear,0,1,pburstright,-1\n",
                motionChart, 120);
            var power = new Play.BackgroundParticlePowerTrack(motionVsm, start);
            var atOneSecond = power.OffsetAt(start + 1000);
            power.EnsureThrough(start + 3000);
            var seekBack = power.OffsetAt(start + 1000);
            bool powerDeterministicOk = atOneSecond.X == seekBack.X && atOneSecond.Y == seekBack.Y;
            double manualX = 0, manualY = 0;
            for (int tick = 1; tick <= 60; tick++)
            {
                double time = start + tick * Play.BackgroundParticleField.TickMs;
                manualX += motionVsm.ValueAt("particlexpower", time,
                    Play.BackgroundParticleField.DefaultPower);
                manualY += motionVsm.ValueAt("particleypower", time,
                    Play.BackgroundParticleField.DefaultPower);
            }
            bool powerIntegrationOk = Math.Abs(atOneSecond.X - manualX) < 1e-4
                                      && Math.Abs(atOneSecond.Y - manualY) < 1e-4;

            var leftBurst = motionVsm.Events.Find(e => e.Name == "pburstleft");
            bool burstAtBirthOk = Play.BackgroundParticleField.TrySampleBurst(
                leftBurst, leftBurst.StartMs, 1, power, 0, out var leftBirth)
                && Math.Abs(leftBirth.X - 130f) < 1e-4f;
            // A zero power interval keeps the callback offset at birth, but its own velocity must move it.
            bool burstMoveOk = Play.BackgroundParticleField.TrySampleBurst(
                leftBurst, leftBurst.StartMs + 500, 1, power, 0, out var leftMoved)
                && leftMoved.X <= leftBirth.X;
            bool burstCountOk = Play.BackgroundParticleField.BurstParticleCount(leftBurst, 1) == 4
                                && Play.BackgroundParticleField.BurstParticleCount(leftBurst, 3) == 2;
            var noForceVsm = VsmTimeline.Parse(
                "1,0,linear,0,1,pburstleft,-1\n", motionChart, 120);
            var noForcePower = new Play.BackgroundParticlePowerTrack(noForceVsm, start);
            var noForceBurst = noForceVsm.Events.Find(e => e.Name == "pburstleft");
            bool noForceBirth = Play.BackgroundParticleField.TrySampleBurst(
                noForceBurst, noForceBurst.StartMs, 1, noForcePower, 0, out var noForceStart);
            bool noForceLater = Play.BackgroundParticleField.TrySampleBurst(
                noForceBurst, noForceBurst.StartMs + 500, 1, noForcePower, 0,
                out var noForceEnd);
            bool burstNoGravity = noForceBirth && noForceLater
                && Math.Abs(noForceEnd.Y - noForceStart.Y) < 1e-4f;

            sb.AppendLine($"BACKGROUND particles density={densityOk} pair={pairOk} deterministic={deterministic} "
                          + $"velocity={velocityOk} cadence={cadenceOk} frames={framesOk} drift={driftOk} "
                          + $"lifetime={beforeBirthOk && atLifetimeOk} "
                          + $"alpha={midAlphaOk} disabled={disabledOk} cull={outOfBoundsOk} "
                          + $"power={powerDeterministicOk && powerIntegrationOk} "
                          + $"burst={burstAtBirthOk && burstMoveOk && burstCountOk} "
                          + $"burst-no-gravity={burstNoGravity}");
            if (!powerDeterministicOk || !powerIntegrationOk)
                sb.AppendLine($"POWER values at=({atOneSecond.X:F6},{atOneSecond.Y:F6}) "
                              + $"manual=({manualX:F6},{manualY:F6}) seek=({seekBack.X:F6},{seekBack.Y:F6})");
            if (!powerDeterministicOk || !powerIntegrationOk) fail++;
            if (!burstAtBirthOk || !burstMoveOk || !burstCountOk || !burstNoGravity) fail++;
            sb.AppendLine("background particle checks failed=" + fail);
        }

        public static void BuildEndBlipValidated()
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            const string events = "1,8,linear,_,_,sg_endblip,-1\n"
                + "4,0,linear,_,_,sg_endblip_destroy,-1\n"
                + "6,0,linear,_,_,!sg_endblip,-1\n"
                + "6,0,linear,_,_,!sg_endblip_destroy,-1\n"
                + "8,0,linear,_,_,sg_endblip_destroy,-1\n"
                + "8,0,linear,_,_,sg_endblip,-1\n";
            var custom = VsmTimeline.Parse("!obj:obj_custom_gimmick\n" + events, chart, 120);
            var other = VsmTimeline.Parse("!obj:obj_base_gimmick\n" + events, chart, 120);
            bool valid = !Play.GimmickEndBlip.TrySample(custom, 499, out _)
                && Play.GimmickEndBlip.TrySample(custom, 500, out float initial) && initial == 10f
                && Play.GimmickEndBlip.TrySample(custom, 1000, out float middle) && middle == 0.3125f
                && Play.GimmickEndBlip.TrySample(custom, 1500, out float closed) && closed == 0f
                && !Play.GimmickEndBlip.TrySample(custom, 2000, out _)
                && !Play.GimmickEndBlip.TrySample(custom, 3000, out _)
                && Play.GimmickEndBlip.TrySample(custom, 4000, out float respawn) && respawn == 10f
                && !Play.GimmickEndBlip.TrySample(custom, 0, out _)
                && !Play.GimmickEndBlip.TrySample(other, 500, out _);
            if (!valid) throw new InvalidOperationException("End blip lifecycle or curve regression.");
            Debug.Log("END BLIP PASS: trigger, outExpo, persistent blackout, destroy, same-beat order, seek, scope");
            BuildScript.Build();
        }

        public static void BuildSecondaryOffsetsValidated()
        {
            var report = new StringBuilder();
            CheckNoteMotionMods(report);
            Debug.Log(report.ToString());
            if (!report.ToString().Contains("note motion mod checks failed=0"))
                throw new InvalidOperationException("Note motion regression failed.");
            BuildScript.Build();
        }

        static bool CheckSecondaryOffsets(VscChart chart)
        {
            bool Close(double actual, double expected) => Math.Abs(actual - expected) < 1e-9;
            const string common = "0,0,linear,12,12,xoffset,-1\n0,0,linear,4,4,xoffsetind6,-1\n"
                + "0,0,linear,30,30,yoffset,-1\n0,0,linear,-20,-20,yoffsetind6,-1\n"
                + "0,0,linear,90,90,wave,-1\n0,0,linear,12,12,boost_distance,-1\n";
            var baseline = VsmTimeline.Parse(common, chart, 120);
            var withB = VsmTimeline.Parse(common
                + "0,0,linear,10,10,xoffsetb,-1\n0,2,linear,_,50,xoffsetb,-1\n"
                + "0,0,linear,40,40,yoffsetb,-1\n0,2,linear,_,200,yoffsetb,-1\n"
                + "0,0,linear,-6,-6,xoffsetindb6,-1\n0,0,linear,-100,-100,yoffsetindb6,-1\n"
                + "0,0,linear,900,900,xoffsetindb6,0\n",
                chart, 120);
            var before = Play.NoteMotionSampler.Sample(baseline, 500, 1);
            var actual = Play.NoteMotionSampler.Sample(withB, 500, 1);
            bool sampleOk = Close(actual.XOffset, 42) && Close(actual.YOffset, 150)
                && Close(actual.X(200, 0), 42) && Close(actual.X(200, 6), 40)
                && Close(actual.LaneYOffset(6), 30)
                && Close(actual.Y(200, 0), before.Y(80, 0))
                && Close(actual.Y(200, 6), before.Y(180, 6))
                && Close(actual.FutureDistance(6), before.FutureDistance(6) + 20);
            Play.NoteMotionSampler.SampleInto(actual, null, 500, 1);
            return sampleOk && Close(actual.X(200, 6), 0)
                && Close(actual.Y(200, 6), 120) && Close(actual.LaneYOffset(6), 0);
        }

        static void CheckNoteMotionMods(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            chart.Events.Add(new VscEvent { Ms = 1000, Type = 3, Bpm = 240 });
            bool secondaryOffsets = CheckSecondaryOffsets(chart);
            if (!secondaryOffsets) fail++;
            sb.AppendLine("secondary note offsets=" + (secondaryOffsets ? "PASS" : "FAIL"));
            var vsm = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "!proxies:0\n" +
                "0,4,linear,1,2,velocity,-1\n" +
                "0,4,linear,0,20,yoffset,-1\n" +
                "0,4,linear,0,50,wave,-1\n" +
                "0,4,linear,0,1,driven,-1\n" +
                "0,4,linear,0,10,boost_distance,-1\n" +
                "0,0,linear,0,0,scrollind0,-1\n" +
                "1,2,linear,1,0.5,scrollind1,-1\n" +
                "0,0,linear,0,-1,scrollind3,-1\n" +
                "0,0,linear,0,0,scrollind4,-1\n" +
                "0,0,linear,10,10,xoffset,-1\n" +
                "0,0,linear,2,2,xoffsetind1,-1\n" +
                "0,0,linear,100,100,beat,-1\n" +
                "0,0,linear,190,190,noterot,-1\n" +
                "0,0,linear,0.5,0.5,notealp,-1\n" +
                "0,0,linear,0.5,0.5,notealpind0,-1\n" +
                "0,0,linear,1600,1600,drawuntil,-1\n",
                chart, 120);

            var s = Play.NoteMotionSampler.Sample(vsm, 1000, 1);
            bool timelineOk = Math.Abs(vsm.BeatAtTime(1000) - 2) < 1e-9
                              && Math.Abs(vsm.BpmAtTime(1000) - 240) < 1e-9
                              && Math.Abs(vsm.TimeAtBeat(4) - 1500) < 1e-9;
            bool globalOk = Math.Abs(s.ScrollSpeed - 1.2) < 1e-9
                            && Math.Abs(s.Velocity - 1.5) < 1e-9
                            && Math.Abs(s.YOffset - 10) < 1e-9
                            && Math.Abs(s.Wave - 25) < 1e-9
                            && Math.Abs(s.Driven - 0.5) < 1e-9
                            && Math.Abs(s.BoostDistance - 5) < 1e-9
                            && Math.Abs(s.XOffset - 10) < 1e-9
                            && Math.Abs(s.BeatMotion - 100) < 1e-9
                            && Math.Abs(s.NoteRotation - 190) < 1e-9
                            && Math.Abs(s.NoteAlpha - 0.5) < 1e-9
                            && Math.Abs(s.DrawUntilMs - 1600) < 1e-9;
            bool lanesOk = s.LaneScroll(0) == 0
                           && Math.Abs(s.LaneScroll(1) - 0.75) < 1e-9
                           && s.LaneScroll(3) == -1
                           && Math.Abs(s.LaneYOffset(2) - 10) < 1e-9
                           && Math.Abs(s.LaneXOffset(1) - 12) < 1e-9
                           && Math.Abs(s.Alpha(0) - 0.25) < 1e-9
                           && Math.Abs(s.Alpha(1) - 0.5) < 1e-9;
            bool judgeOk = Math.Abs(s.JudgementLineY -
                (144 - 0.5 * 4 * 1.2 * 1.5 * 22)) < 1e-9;
            bool zeroScrollOk = double.IsPositiveInfinity(s.FutureDistance(4));
            bool negativeScrollOk = s.FutureDistance(3) > 0 && double.IsFinite(s.FutureDistance(3));

            double expectedY = Play.NoteMotion.ApplyBoost(
                Play.NoteMotion.YFromScroll(500, s.LaneYOffset(1), s.Driven,
                    s.BeatsPerSecond, s.ScrollForLane(1), s.Wave),
                500, s.LaneBoostTime(1), s.LaneBoostDistance(1), true);
            bool yOk = Math.Abs(s.Y(500, 1) - expectedY) < 1e-9;
            double expectedX = Play.NoteMotion.XFromValues(
                s.Beat, 500, s.LaneXOffset(1), s.BeatMotion);
            bool xOk = Math.Abs(s.X(500, 1) - expectedX) < 1e-9;
            var repeat = Play.NoteMotionSampler.Sample(vsm, 1000, 1);
            bool deterministicOk = s.Y(500, 1) == repeat.Y(500, 1)
                                   && s.FutureDistance(1) == repeat.FutureDistance(1);

            var ordered = VsmTimeline.Parse(
                "0,0,linear,1,2,scrollspeed,-1\n" +
                "0,0,linear,2,3,scrollspeed,-1\n" +
                "0,0,linear,4,4,yoffset,-1\n" +
                "2,2,linear,_,8,yoffset,-1\n",
                chart, 120);
            var orderedAtOne = Play.NoteMotionSampler.Sample(ordered, 1000, 1);
            bool lastWriteOk = Math.Abs(orderedAtOne.ScrollSpeed - 3) < 1e-9;
            var orderedAtTwo = Play.NoteMotionSampler.Sample(ordered, 1250, 1);
            bool sentinelOk = Math.Abs(orderedAtTwo.YOffset - 6) < 1e-9;
            var sentinelTo = VsmTimeline.Parse(
                "0,0,linear,10,10,yoffset,-1\n" +
                "4,2,linear,20,_,yoffset,-1\n",
                chart, 120);
            bool sentinelToOk = Math.Abs(Play.NoteMotionSampler.Sample(
                sentinelTo, 1750, 1).YOffset - 15) < 1e-9
                                && Math.Abs(Play.NoteMotionSampler.Sample(
                                    sentinelTo, 2000, 1).YOffset - 10) < 1e-9;

            var velocityDefault = VsmTimeline.Parse(
                "36,24,linear,_,0.01,velocity,-1\n", chart, 120);
            bool velocityDefaultOk = Math.Abs(Play.NoteMotionSampler.Sample(
                velocityDefault, 9500, 1).Velocity - 1) < 1e-9;

            bool baseZeroTimeOk = Math.Abs(Play.NoteMotion.ApplyBoost(
                144, 500, 0, 10, false) - 134) < 1e-9;
            bool customGateOk = Math.Abs(Play.NoteMotion.ApplyBoost(
                144, 500, 0, 0, true) - 144) < 1e-9;

            var offsetChart = new VscChart();
            offsetChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var offsetVsm = VsmTimeline.Parse("0,0,linear,2000,2000,yoffset,-1\n", offsetChart, 240);
            var offsetSession = new Play.PlaySession();
            offsetSession.Build(offsetChart, 240);
            var offsetNote = offsetSession.Lanes[0][0];
            var offsetMotion = Play.NoteMotionSampler.Sample(offsetVsm, 0, 1);
            bool offsetLifetimeOk = offsetMotion.Y(1000, 0) > 180
                                    && View.PlayfieldView.IsRenderable(offsetSession, 0, 0,
                                        Play.NoteKind.Chip, offsetNote);
            var noKeys = new bool[4];
            offsetSession.Update(1301, noKeys, noKeys);
            offsetLifetimeOk &= !View.PlayfieldView.IsRenderable(offsetSession, 0, 0,
                Play.NoteKind.Chip, offsetNote);

            var negativeChart = new VscChart();
            negativeChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var negativeVsm = VsmTimeline.Parse("0,0,linear,-1,-1,scrollind0,-1\n", negativeChart, 240);
            var negativeSession = new Play.PlaySession();
            negativeSession.Build(negativeChart, 240);
            var negativeNote = negativeSession.Lanes[0][0];
            var negativeMotion = Play.NoteMotionSampler.Sample(negativeVsm, 0, 1);
            bool negativeLifetimeOk = negativeMotion.Y(1000, 0) > 180
                                      && View.PlayfieldView.IsRenderable(negativeSession, 0, 0,
                                          Play.NoteKind.Chip, negativeNote);

            var holdChart = new VscChart();
            holdChart.Events.Add(new VscEvent { Ms = 1000, Type = 2, Lane = 0, End = 2000 });
            var holdSession = new Play.PlaySession { Autoplay = true };
            holdSession.Build(holdChart, 240);
            var holdNote = holdSession.Lanes[0][0];
            holdSession.Update(1001, noKeys, noKeys);
            var activeHoldMotion = Play.NoteMotionSampler.Sample(
                VsmTimeline.Parse("1,0,linear,0,-1,scrollind0,-1\n", holdChart, 240),
                1000, 1);
            bool activeHoldOk = !holdSession.IsNotePending(0, 0)
                                && holdSession.IsHoldTracked(holdNote)
                                && View.PlayfieldView.IsRenderable(holdSession, 0, 0,
                                    Play.NoteKind.Hold, holdNote)
                                && double.IsFinite(activeHoldMotion.Y(0, 0))
                                && double.IsFinite(activeHoldMotion.Y(1000, 0));
            bool activeHoldBodyOk = View.PlayfieldView.TryGetHoldBodyBounds(
                144, 174, true, out float activeBodyTop, out float activeBodyBottom)
                                  && activeBodyTop > activeBodyBottom;
            bool pendingHoldSwapOk = View.PlayfieldView.TryGetHoldBodyBounds(
                100, 150, false, out float pendingBodyTop, out float pendingBodyBottom)
                                     && pendingBodyTop > pendingBodyBottom;
            bool activeHoldReachesLine = View.PlayfieldView.TryGetHoldBodyBounds(
                140, 100, true, out float lineBodyTop, out float lineBodyBottom)
                                         && Math.Abs(lineBodyTop - 77f) < 1e-4f
                                         && Math.Abs(lineBodyBottom - 36f) < 1e-4f;
            float clippedTop = 80, clippedBottom = 10;
            bool crossingBodyClippedOk = View.PlayfieldView.ClipHoldBodyToJudgeLine(
                ref clippedTop, ref clippedBottom, 36f)
                && Math.Abs(clippedBottom - 36f) < 1e-4f;
            float hiddenTop = 20, hiddenBottom = 0;
            bool belowBodyHiddenOk = !View.PlayfieldView.ClipHoldBodyToJudgeLine(
                ref hiddenTop, ref hiddenBottom, 36f);
            bool endCapEdgeOk = View.PlayfieldView.IsHoldEndCapAboveJudgeLine(40f, 36f)
                                && !View.PlayfieldView.IsHoldEndCapAboveJudgeLine(38f, 36f);

            var freezeVsm = VsmTimeline.Parse("2,2,linear,1,0,freeze,-1\n", chart, 120);
            var frozen = Play.NoteMotionSampler.Sample(freezeVsm, 1250, 1);
            var unfrozen = Play.NoteMotionSampler.Sample(freezeVsm, 1500, 1);
            bool freezeOk = Math.Abs(frozen.FreezeTimeMs - 1000) < 1e-9
                            && Math.Abs(frozen.ScrollTimeMs - 1000) < 1e-9
                            && unfrozen.FreezeTimeMs == 0
                            && Math.Abs(unfrozen.ScrollTimeMs - 1500) < 1e-9;

            var freezeJudgeChart = new VscChart();
            freezeJudgeChart.Events.Add(new VscEvent { Ms = 1500, Type = 0, Lane = 0 });
            var freezeJudgeVsm = VsmTimeline.Parse("1,4,linear,1,0,freeze,-1\n", freezeJudgeChart, 120);
            var freezeJudgeSession = new Play.PlaySession();
            freezeJudgeSession.Build(freezeJudgeChart, 120);
            var freezeJudgeMotion = Play.NoteMotionSampler.Sample(freezeJudgeVsm, 1701, 1);
            freezeJudgeSession.Update(1701, noKeys, noKeys);
            bool freezeJudgeOk = Math.Abs(freezeJudgeMotion.ScrollTimeMs - 500) < 1e-9
                                  && freezeJudgeSession.NextNoteIndex(0) == 1;

            var deferred = VsmTimeline.Parse("0,0,linear,0,0,reset_scrollspeed,-1\n", chart, 120);
            bool deferredWarningOk = deferred.CompatibilityWarnings.Any(w => w.Contains("reset_scrollspeed"));

            string warningRoot = Path.Combine(Path.GetTempPath(), "IcVsvWarning_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(warningRoot);
            bool vsvWarningOk;
            try
            {
                string vsmPath = Path.Combine(warningRoot, "ENCORE.vsm");
                File.WriteAllText(vsmPath, "!obj:obj_custom_gimmick\n");
                File.WriteAllText(Path.ChangeExtension(vsmPath, ".vsv"), "");
                var withVsv = VsmTimeline.Load(vsmPath, chart, 120);
                vsvWarningOk = withVsv.CompatibilityWarnings.Any(w => w.Contains("VSV"));
            }
            finally
            {
                if (Directory.Exists(warningRoot)) Directory.Delete(warningRoot, true);
            }

            if (!timelineOk) fail++;
            if (!globalOk) fail++;
            if (!lanesOk) fail++;
            if (!judgeOk) fail++;
            if (!zeroScrollOk || !negativeScrollOk) fail++;
            if (!yOk || !deterministicOk) fail++;
            if (!lastWriteOk || !sentinelOk || !sentinelToOk || !velocityDefaultOk) fail++;
            if (!baseZeroTimeOk || !customGateOk) fail++;
            if (!xOk || !freezeOk || !freezeJudgeOk) fail++;
            if (!offsetLifetimeOk || !negativeLifetimeOk || !activeHoldOk ||
                !activeHoldBodyOk || !pendingHoldSwapOk) fail++;
            if (!activeHoldReachesLine) fail++;
            if (!crossingBodyClippedOk || !belowBodyHiddenOk || !endCapEdgeOk) fail++;
            if (!deferredWarningOk || !vsvWarningOk) fail++;

            sb.AppendLine($"NOTE MOTION timeline={timelineOk} global={globalOk} lanes={lanesOk} "
                          + $"judge={judgeOk} y={yOk} deterministic={deterministicOk} "
                          + $"x={xOk} freeze={freezeOk && freezeJudgeOk} "
                          + $"last-write={lastWriteOk} sentinel={sentinelOk} "
                          + $"sentinel-to={sentinelToOk} velocity-default={velocityDefaultOk} "
                          + $"negative={negativeScrollOk} zero={zeroScrollOk} "
                          + $"boost={baseZeroTimeOk && customGateOk} "
                          + $"lifetime={offsetLifetimeOk && negativeLifetimeOk && activeHoldOk} "
                          + $"hold-body={activeHoldBodyOk && pendingHoldSwapOk && activeHoldReachesLine} "
                          + $"hold-clip={crossingBodyClippedOk && belowBodyHiddenOk && endCapEdgeOk} "
                          + $"diagnostics={deferredWarningOk && vsvWarningOk}");
            sb.AppendLine("note motion mod checks failed=" + fail);
        }

        static void CheckPlayfieldAlphaMods(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "0,1,linear,1,0.25,bgalph,-1\n" +
                "0,2,linear,1,0.5,holdoverlayalpha,-1\n",
                chart, 120);
            var sentinelTimeline = VsmTimeline.Parse(
                "0,0,linear,1,_,bgalph,-1\n" +
                "0,0,linear,1,_,holdoverlayalpha,-1\n",
                chart, 120);
            var sample = Play.NoteMotionSampler.Sample(timeline, 500, 1);
            var sentinel = Play.NoteMotionSampler.Sample(sentinelTimeline, 0, 1);
            var defaults = Play.NoteMotionSampler.Sample(VsmTimeline.Empty(chart, 120), 0, 1);

            bool animated = Math.Abs(sample.BackgroundAlpha - 0.25) < 1e-6
                && Math.Abs(sample.HoldOverlayAlpha - 0.75) < 1e-6;
            bool fallback = Math.Abs(defaults.BackgroundAlpha - 1.0) < 1e-6
                && Math.Abs(defaults.HoldOverlayAlpha - 1.0) < 1e-6;
            bool sentinelOk = Math.Abs(sentinel.BackgroundAlpha - 1.0) < 1e-6
                && Math.Abs(sentinel.HoldOverlayAlpha - 1.0) < 1e-6;
            bool ok = animated && fallback && sentinelOk;
            sb.AppendLine($"PLAYFIELD ALPHA bg={sample.BackgroundAlpha:F3} "
                + $"hold={sample.HoldOverlayAlpha:F3} defaults={fallback} sentinel={sentinelOk}");
            sb.AppendLine("playfield alpha checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickText(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });

            string text =
                "\uFEFF0,First{n}line\n" +
                "4,Now{comma}value{t}end\n" +
                "2,Second{{x}}\n" +
                "bad,ignored\n";
            var track = TextCatalog.ParseText(text, "text1", false, 0);
            var catalog = TextCatalog.Empty();
            catalog.Tracks.Add(track);

            var timeline = VsmTimeline.Parse(
                "0,0,linear,_,40,textX_text1,-1\n" +
                "0,0,linear,_,2,textX_text1b,-1\n" +
                "0,0,linear,_,70,textY_text1,-1\n" +
                "0,1,linear,1,0.5,textalp_text1,-1\n" +
                "0,0,linear,_,2,textscale_text1,-1\n" +
                "0,0,linear,_,12,textsep_text1,-1\n" +
                "0,0,linear,_,3,textmaxwidth_text1,-1\n" +
                "0,0,linear,_,16711680,textcolrgb_text1,-1\n" +
                "0,0,linear,_,2,textalignh_text1,-1\n" +
                "0,0,linear,_,2,textalignv_text1,-1\n",
                chart, 120);
            var start = catalog.Sample(timeline, 0);
            var mid = catalog.Sample(timeline, 1000);
            var final = catalog.Sample(timeline, 2000);
            bool sorted = track.Cues.Count == 3
                && track.Cues[0].Beat == 0 && track.Cues[1].Beat == 2
                && track.Cues[2].Beat == 4;
            bool replacements = track.Cues[0].Content == "First\nline"
                && track.Cues[1].Content == "Second{x}"
                && track.Cues[2].Content == "Now,value\tend";
            bool sampled = start.Count == 1
                && start[0].Content == "First\nline"
                && Math.Abs(start[0].X - 42.0) < 1e-6
                && Math.Abs(start[0].Y - 70.0) < 1e-6
                && Math.Abs(start[0].Alpha - 1.0) < 1e-6
                && Math.Abs(start[0].Scale - 2.0) < 1e-6
                && Math.Abs(start[0].LineSeparation - 12.0) < 1e-6
                && Math.Abs(start[0].MaxRowChars - 3.0) < 1e-6
                && start[0].ColorRgb == 0xFF0000u
                && start[0].HorizontalAlignment == TextHorizontalAlignment.Right
                && start[0].VerticalAlignment == TextVerticalAlignment.Bottom;
            bool timed = mid[0].Content == "Second{x}"
                && Math.Abs(mid[0].Alpha - 0.5) < 1e-6
                && final[0].Content == "Now,value\tend";
            if (!sorted) fail++;
            if (!replacements) fail++;
            if (!sampled) fail++;
            if (!timed) fail++;

            var legacy = TextCatalog.ParseText(
                "0,A{n}B{comma}\n" +
                "4,C\n", "legacy", true, 0);
            var legacyCatalog = TextCatalog.Empty();
            legacyCatalog.Tracks.Add(legacy);
            var legacyTimeline = VsmTimeline.Parse(
                "0,0,linear,_,30,textX,-1\n" +
                "0,0,linear,_,40,textY,-1\n" +
                "0,0,linear,_,0.25,textalp,-1\n" +
                "0,0,linear,_,2,textscale,-1\n",
                chart, 120);
            var legacySample = legacyCatalog.Sample(legacyTimeline, 0);
            bool legacyOk = legacy.Cues[0].Content == "A\nB{comma}"
                && legacySample.Count == 1
                && Math.Abs(legacySample[0].X - 30.0) < 1e-6
                && Math.Abs(legacySample[0].Y - 40.0) < 1e-6
                && Math.Abs(legacySample[0].Alpha - 0.25) < 1e-6
                && Math.Abs(legacySample[0].Scale - 2.0) < 1e-6
                && legacySample[0].HorizontalAlignment == TextHorizontalAlignment.Center
                && legacySample[0].VerticalAlignment == TextVerticalAlignment.Top;
            if (!legacyOk) fail++;

            var emptyLegacy = legacyCatalog.Sample(
                VsmTimeline.Empty(chart, 120), 0);
            bool defaults = emptyLegacy.Count == 1
                && Math.Abs(emptyLegacy[0].X - TextCatalog.DefaultLegacyX) < 1e-6
                && Math.Abs(emptyLegacy[0].Y - TextCatalog.DefaultLegacyY) < 1e-6
                && Math.Abs(emptyLegacy[0].Alpha - 1.0) < 1e-6
                && Math.Abs(emptyLegacy[0].Scale - 1.0) < 1e-6;
            if (!defaults) fail++;

            bool sentinel = TextCatalog.TryDefaultModValue("textX_text1b", out double sx)
                && Math.Abs(sx) < 1e-6
                && TextCatalog.TryDefaultModValue("textalp_text1", out double sa)
                && Math.Abs(sa - 1.0) < 1e-6
                && TextCatalog.TryDefaultModValue("textsep_text1", out double ss)
                && Math.Abs(ss - 1.0) < 1e-6
                && TextCatalog.TryDefaultModValue("textalignh_text1", out double sh)
                && Math.Abs(sh - 1.0) < 1e-6;
            if (!sentinel) fail++;

            string linedelta = Path.Combine(ChartLibrary.DefaultRoot,
                "BreadmbANDBingshuangPack", "linedelta", "ENCORE.vsc");
            var linedeltaText = TextCatalog.Load(linedelta, "ENCORE");
            bool scan = linedeltaText.LoadedFiles == 1
                && linedeltaText.Tracks.Count == 1
                && linedeltaText.Tracks[0].Id.Equals("text2",
                    StringComparison.OrdinalIgnoreCase);
            if (!scan) fail++;

            string specialLove = Path.Combine(ChartLibrary.DefaultRoot,
                "Fk The Vivifiers 2026", "SpecialLove", "finale.vsc");
            var specialLoveText = TextCatalog.Load(specialLove, "finale");
            bool specialLoveOk = specialLoveText.LoadedFiles == 1
                && specialLoveText.Legacy
                && specialLoveText.Tracks.Count == 1
                && specialLoveText.Tracks[0].CueAtBeat(9.0).Content
                    == "在这个特别的日子里";
            if (!specialLoveOk) fail++;

            string xinghong = Path.Combine(ChartLibrary.DefaultRoot,
                "Fk The Vivifiers 2026", "xinghongsiwang", "ENCORE.vsc");
            var xinghongText = TextCatalog.Load(xinghong, "ENCORE");
            bool xinghongOk = xinghongText.LoadedFiles == 1
                && xinghongText.Legacy
                && xinghongText.Tracks.Count == 1
                && xinghongText.Tracks[0].CueAtBeat(8.0).Content == "现";
            if (!xinghongOk) fail++;

            sb.AppendLine($"TEXT sorted={sorted} replace={replacements} "
                + $"sample={sampled} timed={timed} legacy={legacyOk} defaults={defaults} "
                + $"sentinel={sentinel} linedelta={scan} speciallove={specialLoveOk} "
                + $"xinghong={xinghongOk}");
            sb.AppendLine("gimmick text checks failed=" + fail);
        }

        static void CheckTextCorpus(StringBuilder sb)
        {
            int files = 0;
            int tracks = 0;
            int warnings = 0;
            int errors = 0;
            var songs = ChartLibrary.Scan(ChartLibrary.DefaultRoot);
            foreach (var song in songs)
            {
                foreach (string difficulty in song.Difficulties)
                {
                    string chartPath = ChartLibrary.DifficultyPath(song, difficulty);
                    try
                    {
                        var catalog = TextCatalog.Load(chartPath, difficulty);
                        files += catalog.LoadedFiles;
                        tracks += catalog.Tracks.Count;
                        warnings += catalog.Warnings.Count;
                        for (int i = 0; i < catalog.Warnings.Count; i++)
                            sb.AppendLine("TEXT WARN " + song.FolderRel + "/" + difficulty
                                + ": " + catalog.Warnings[i]);
                    }
                    catch (Exception ex)
                    {
                        errors++;
                        sb.AppendLine("TEXT ERROR " + song.FolderRel + "/" + difficulty
                            + ": " + ex.Message);
                    }
                }
            }
            int failures = errors + (files == 0 ? 1 : 0);
            sb.AppendLine($"text corpus files={files} tracks={tracks} "
                + $"warnings={warnings} errors={errors}");
            sb.AppendLine("text corpus checks failed=" + failures);
        }

        static void CheckProxyOuterComposition(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,0.25,0.25,hom,-1\n" +
                "0,0,linear,0.4,0.4,uialpha,-1\n",
                chart, 120);
            var custom = Play.ProxyCompositionState.Sample(timeline, 0, timeline.ObjectName);
            var @base = Play.ProxyCompositionState.Sample(timeline, 0, "obj_base_gimmick");
            var native = Play.ProxyCompositionState.Sample(timeline, 0, "obj_other_gimmick");
            var defaults = Play.ProxyCompositionState.Sample(
                VsmTimeline.Empty(chart, 120), 0, "obj_custom_gimmick");
            var sentinelTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,0.5,_,uialpha,-1\n",
                chart, 120);
            var sentinel = Play.ProxyCompositionState.Sample(
                sentinelTimeline, 0, sentinelTimeline.ObjectName);
            var mode00Timeline = VsmTimeline.Parse(
                "!obj:obj_00_gimmick\n" +
                "0,0,linear,1,1,proxyblackbg,-1\n",
                chart, 120);
            var mode00 = Play.ProxyCompositionState.Sample(
                mode00Timeline, 0, mode00Timeline.ObjectName);
            var transparentTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,0,0,proxyblackbg,-1\n",
                chart, 120);
            var transparent = Play.ProxyCompositionState.Sample(
                transparentTimeline, 0, transparentTimeline.ObjectName);
            var transparentDefaultTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,_,_,proxyblackbg,-1\n",
                chart, 120);
            var transparentDefault = Play.ProxyCompositionState.Sample(
                transparentDefaultTimeline, 0, transparentDefaultTimeline.ObjectName);

            bool values = Near(custom.RestoreAlpha, 0.75f)
                && Near(custom.FooterMaskAlpha, 0.6f)
                && Near(custom.ChromeAlpha, 0.75f)
                && Near(custom.FeedbackAlpha, 0.24f)
                && Near(custom.FeedbackScale, 1.03f)
                && Near(Play.ProxyCompositionState.FeedbackScaleAt(0), 1.03f)
                && Near(Play.ProxyCompositionState.FeedbackScaleAt(3),
                    (float)Math.Pow(1.03, 4))
                && Near(@base.FooterMaskAlpha, 0.6f)
                && Near(native.FooterMaskAlpha, 0f);
            bool fallback = Near(defaults.RestoreAlpha, 1f)
                && Near(defaults.FooterMaskAlpha, 0f)
                && Near(sentinel.UiAlpha, 1f)
                && Near(sentinel.FooterMaskAlpha, 0f)
                && mode00.Mode00 && !mode00.ApplyFooterMask
                && mode00.BlackBackground
                && !transparent.BlackBackground
                && transparentDefault.BlackBackground
                && Near(transparent.FooterMaskAlpha, 0f);
            bool ok = values && fallback;
            sb.AppendLine($"PROXY OUTER hom={custom.Hom:F3} restore={custom.RestoreAlpha:F3} "
                + $"feedback={custom.FeedbackAlpha:F3} footer={custom.FooterMaskAlpha:F3} "
                + $"nativeFooter={native.FooterMaskAlpha:F3} "
                + $"mode00={mode00.Mode00} transparent={!transparent.BlackBackground} "
                + $"defaults={fallback}");
            sb.AppendLine("proxy outer composition checks failed=" + (ok ? 0 : 1));
        }

        static void CheckProxyPostProcess(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var customTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,0.2,0.2,gray,-1\n" +
                "0,0,linear,0.3,0.3,barrel,-1\n" +
                "0,0,linear,0.4,0.4,barrel2,-1\n" +
                "0,0,linear,0.5,0.5,glitchamp,-1\n" +
                "0,0,linear,_,_,barrelabx,-1\n" +
                "0,0,linear,_,_,sinp,-1\n" +
                "0,0,linear,_,_,twr1,-1\n",
                chart, 120);
            var custom = Play.ProxyPostProcessSettings.Sample(customTimeline, 500);

            var ramTimeline = VsmTimeline.Parse(
                "!obj:obj_ram_gimmick\n" +
                "0,0,linear,1,1,gray,-1\n" +
                "0,0,linear,1,1,fish,-1\n" +
                "0,0,linear,1,1,glitchamp,-1\n" +
                "0,0,linear,1,1,tana,-1\n" +
                "0,0,linear,1,1,sinp,-1\n",
                chart, 120);
            var ram = Play.ProxyPostProcessSettings.Sample(ramTimeline, 2000);
            var neutral = Play.ProxyPostProcessSettings.Sample(
                VsmTimeline.Parse("!obj:obj_base_gimmick\n", chart, 120), 0);
            var idleCustom = Play.ProxyPostProcessSettings.Sample(
                VsmTimeline.Parse("!obj:obj_custom_gimmick\n", chart, 120), 0);
            var placeholderSkin = new View.SkinProvider(View.SkinProvider.Mode.Placeholder);
            var fallbackNoise = placeholderSkin.ProxyPostProcessNoise();

            bool customOk = custom.Kind == Play.ProxyPostProcessKind.CustomMain
                && Near(custom.Time, 0.5f)
                && Near(custom.Gray, 0.2f)
                && Near(custom.Barrel, 0.7f)
                && Near(custom.Sin.y, 1f)
                && Near(custom.Twist[0].w, 0.4f)
                && custom.UsesNoise
                && custom.HasVisibleEffect;
            bool ramOk = ram.Kind == Play.ProxyPostProcessKind.RamMain
                && Near(ram.Time, 2f)
                && Near(ram.Gray, 0.8f)
                && Near(ram.FishEye, 0.8f)
                && Near(ram.Glitch, 0.5f)
                && Near(ram.Tan.x, 0.6f)
                && Near(ram.Sin.y, 1f)
                && ram.UsesNoise;
            bool neutralOk = neutral.Kind == Play.ProxyPostProcessKind.None
                && neutral.ChromaEnabled && !neutral.HasMainEffect
                && idleCustom.Kind == Play.ProxyPostProcessKind.CustomMain
                && idleCustom.UnderwaterEnabled && Near(idleCustom.UnderwaterAmount, 0.01f)
                && !idleCustom.HasMainEffect;
            var postShader = Shader.Find("InfinityCreating/ProxyPostProcess");
            bool shaderOk = postShader != null && postShader.isSupported;
            if (postShader != null)
            {
                foreach (var message in UnityEditor.ShaderUtil.GetShaderMessages(postShader))
                    sb.AppendLine($"PROXY SHADER MESSAGE {message.platform}: {message.message}");
            }
            bool compositionOk = View.ProxyCompositeView.CompositionWidth == 1280
                && View.ProxyCompositeView.CompositionHeight == 720;
            bool noiseOk = fallbackNoise != null
                && fallbackNoise.width == 512
                && fallbackNoise.height == 512
                && fallbackNoise.wrapMode == TextureWrapMode.Repeat;
            bool ok = customOk && ramOk && neutralOk && shaderOk && compositionOk && noiseOk;
            sb.AppendLine($"PROXY POST kind={custom.Kind} barrel={custom.Barrel:F2} "
                + $"ram-gray={ram.Gray:F2} ram-fish={ram.FishEye:F2} "
                + $"noise={fallbackNoise != null} shader={shaderOk} "
                + $"composition={compositionOk} neutral={neutralOk}");
            sb.AppendLine("proxy post-process checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickGlow(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,1,linear,_,0.4,fx_glow,-1\n",
                chart, 120);
            var idleTimeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n"
                + "0,0,linear,0,0,fx_underwater,-1\n", chart, 120);
            var sentinelTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,_,_,fx_glow,-1\n", chart, 120);
            var baseTimeline = VsmTimeline.Parse(
                "!obj:obj_base_gimmick\n" +
                "0,0,linear,1,1,fx_glow,-1\n", chart, 120);
            float startIntensity = Play.GimmickGlow.SampleIntensity(timeline, 0);
            float midIntensity = Play.GimmickGlow.SampleIntensity(timeline, 500);
            float idleIntensity = Play.GimmickGlow.SampleIntensity(idleTimeline, 0);
            float sentinelIntensity = Play.GimmickGlow.SampleIntensity(sentinelTimeline, 0);
            float baseIntensity = Play.GimmickGlow.SampleIntensity(baseTimeline, 0);

            bool sampled = Near(startIntensity, 0f)
                && Near(midIntensity, 0.4f)
                && !Play.GimmickGlow.IsVisible(startIntensity)
                && Play.GimmickGlow.IsVisible(midIntensity);
            bool defaults = Near(idleIntensity, 0f)
                && Near(sentinelIntensity, 0f)
                && !Play.GimmickGlow.IsVisible(sentinelIntensity);
            bool global = Near(baseIntensity, 1f)
                && Play.GimmickGlow.IsVisible(baseIntensity);
            bool radii = Play.GimmickGlow.PassCount == 5
                && Play.GimmickGlow.Samples == 36
                && Play.GimmickGlow.SurfaceWidth == 320
                && Play.GimmickGlow.SurfaceHeight == 180
                && Near(Play.GimmickGlow.Radius(0), 2.6905670699651423f)
                && Near(Play.GimmickGlow.Radius(1), -7.239151157980811f)
                && Near(Play.GimmickGlow.Radius(2), 19.477421720163196f)
                  && Near(Play.GimmickGlow.Radius(3), -52.40530948809492f)
                  && Near(Play.GimmickGlow.Radius(4), 141f)
                  && Near(Play.GimmickGlow.LiftLuma(0f), 0f)
                  && Near(Play.GimmickGlow.LiftLuma(0.01f), 0f)
                  && Play.GimmickGlow.LiftLuma(0.1f) > 0.1f
                  && Play.GimmickGlow.LiftLuma(0.1f) < 0.3f
                  && Play.GimmickGlow.LiftLuma(1f) == 1f
                  && Play.GimmickGlow.LumaScale(0.1f) > 1f
                  && Play.GimmickGlow.PassWeight(0) == 1f
                  && Play.GimmickGlow.PassWeight(4) < 0.2f
                  && Play.GimmickGlow.ScreenComposite(0f, 0f) == 0f
                  && Play.GimmickGlow.ScreenComposite(0.5f, 0.5f) > 0.5f
                  && Play.GimmickGlow.ScreenComposite(1f, 0.5f) == 1f
                  && Play.GimmickGlow.ResponseIntensity(0f) == 0f
                  && Play.GimmickGlow.ResponseIntensity(0.1f) > 0.25f
                  && Play.GimmickGlow.ResponseIntensity(0.1f) < 0.35f
                  && Play.GimmickGlow.ResponseIntensity(1f) == 1f
                && Play.GimmickGlow.ShouldUpdate(double.NegativeInfinity, 0, 0f, 0f)
                && !Play.GimmickGlow.ShouldUpdate(1000, 1001, 0.4f, 0.4f)
                && Play.GimmickGlow.ShouldUpdate(1000, 1017, 0.4f, 0.4f)
                && Play.GimmickGlow.ShouldUpdate(1000, 1001, 0.4f, 0.5f);
            var shader = Shader.Find("InfinityCreating/FxGlow");
            bool shaderOk = shader != null && shader.isSupported;
            bool shaderClean = shaderOk;
            if (shader != null)
            {
                foreach (var message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                {
                    sb.AppendLine($"FX_GLOW SHADER MESSAGE {message.platform}: {message.message}");
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        shaderClean = false;
                }
            }
            bool fullSurface;
            var composite = new View.ProxyCompositeView();
            try
            {
                fullSurface = composite.BeginFrame(timeline, 500, true, true)
                    && composite.Active
                    && composite.FullSurfaceOnly
                    && Near(composite.GlowIntensity, 0.4f);
                composite.Clear();
                fullSurface = fullSurface
                    && composite.BeginFrame(baseTimeline, 0, false, true)
                    && composite.Active
                    && composite.FullSurfaceOnly
                    && Near(composite.GlowIntensity, 1f);
                composite.Clear();
                fullSurface = fullSurface
                    && composite.BeginFrame(idleTimeline, 500, true, true)
                    && composite.PostProcess.ChromaEnabled && Near(composite.GlowIntensity, 0f);
            }
            finally
            {
                composite.Dispose();
            }
            bool ok = sampled && defaults && global && radii && shaderClean
                && fullSurface;
            sb.AppendLine($"FX GLOW start={startIntensity:F2} mid={midIntensity:F2} "
                + $"defaults={defaults} global={global} radii={radii} "
                + $"full-surface={fullSurface} shader={shaderClean}");
            sb.AppendLine("fx glow checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickRecolor(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,_,recolor,-1\n"
                + "0,0,linear,_,1,fx_red,-1\n"
                + "0,1,linear,_,0.4,fx_red_intensity,-1\n"
                + "2,0,linear,_,_,recolor,-1\n",
                chart, 120);
            int hue0 = Play.GimmickRecolor.HueAt(timeline, 0);
            int hue0Again = Play.GimmickRecolor.HueAt(timeline, 0);
            int hueLater = Play.GimmickRecolor.HueAt(timeline, 1000);
            Color tint0 = Play.GimmickRecolor.TintColor(hue0);
            var active = Play.ProxyPostProcessSettings.Sample(timeline, 1000);
            bool sequence = hue0 >= 0 && hue0 <= 255
                && hue0 == hue0Again && hueLater >= 0 && hueLater <= 255
                && active.Kind == Play.ProxyPostProcessKind.CustomMain
                && active.RedEnabled && Near(active.RedIntensity, 0.4f)
                && active.RedTint.r >= 0f && active.RedTint.r <= 1f
                && active.RedTint.g >= 0f && active.RedTint.g <= 1f
                && active.RedTint.b >= 0f && active.RedTint.b <= 1f
                && active.HasVisibleEffect;

            float tintLuma = tint0.r * 0.299f + tint0.g * 0.587f
                + tint0.b * 0.114f;
            Color midGray = new Color(tintLuma, tintLuma, tintLuma, 1f);
            Color mapped = Play.GimmickRecolor.Colorise(midGray, tint0, 1f);
            Color black = Play.GimmickRecolor.Colorise(Color.black, tint0, 1f);
            Color white = Play.GimmickRecolor.Colorise(Color.white, tint0, 1f);
            bool colourise = Near(mapped.r, tint0.r)
                && Near(mapped.g, tint0.g)
                && Near(mapped.b, tint0.b)
                && Near(black.r + black.g + black.b, 0f)
                && Near(white.r, 1f) && Near(white.g, 1f) && Near(white.b, 1f);

            var offTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,0,fx_red,-1\n",
                chart, 120);
            var off = Play.ProxyPostProcessSettings.Sample(offTimeline, 0);
            bool disabled = !off.RedEnabled && !off.HasMainEffect;

            var shader = Shader.Find("InfinityCreating/ProxyPostProcess");
            bool shaderOk = shader != null && shader.isSupported;
            bool fullSurface;
            var composite = new View.ProxyCompositeView();
            try
            {
                fullSurface = composite.BeginFrame(timeline, 1000, true, true)
                    && composite.Active && composite.FullSurfaceOnly
                    && composite.PostProcess.RedEnabled;
            }
            finally
            {
                composite.Dispose();
            }

            bool ok = sequence && colourise && disabled && shaderOk && fullSurface;
            sb.AppendLine($"GIMMICK RECOLOR hue={hue0}->{hueLater} "
                + $"sequence={sequence} colourise={colourise} disabled={disabled} "
                + $"shader={shaderOk} full-surface={fullSurface}");
            sb.AppendLine("gimmick recolor checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickColorise(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,16711680,fx_colorise_col_rgb,-1\n"
                + "0,0,linear,_,0.5,fx_colorise_col_alpha,-1\n"
                + "0,2,linear,-1,0.5,fx_colorise_intensity,-1\n"
                + "0,0,linear,_,1,fx_red,-1\n",
                chart, 120);
            var state = Play.GimmickColorise.Sample(timeline, 500);
            bool sampled = state.Enabled
                && Near(state.Intensity, -0.25f)
                && state.Tint.r > 0.99f
                && state.Tint.g < 0.01f
                && state.Tint.b < 0.01f
                && Near(state.Tint.a, 0.5f);
            var post = Play.ProxyPostProcessSettings.Sample(timeline, 500);
            bool sharedState = post.ColoriseEnabled
                && Near(post.ColoriseIntensity, -0.25f)
                && Near(post.ColoriseTint.r, 1f)
                && post.RedEnabled
                && post.HasVisibleEffect;

            var defaultsTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,_,fx_colorise_col_rgb,-1\n"
                + "0,0,linear,_,_,fx_colorise_col_alpha,-1\n"
                + "0,0,linear,_,_,fx_colorise_intensity,-1\n",
                chart, 120);
            var defaults = Play.GimmickColorise.Sample(defaultsTimeline, 0);
            bool fallback = !defaults.Enabled
                && Near(defaults.Tint.r, 1f)
                && Near(defaults.Tint.g, 1f)
                && Near(defaults.Tint.b, 1f)
                && Near(defaults.Tint.a, 1f)
                && Near(defaults.Intensity, 0f);

            Color tint = Play.GimmickColorise.TintColor(16711680, 1f);
            Color low = Play.GimmickColorise.Apply(
                new Color(0.1f, 0.1f, 0.1f, 0.7f), tint, 1f);
            Color high = Play.GimmickColorise.Apply(
                new Color(0.8f, 0.8f, 0.8f, 0.7f), tint, 1f);
            Color black = Play.GimmickColorise.Apply(Color.black, tint, 1f);
            Color white = Play.GimmickColorise.Apply(Color.white, tint, 1f);
            Color half = Play.GimmickColorise.Apply(
                new Color(0.1f, 0.1f, 0.1f, 1f), tint, 0.5f);
            Color extrapolated = Play.GimmickColorise.Apply(
                new Color(0.1f, 0.1f, 0.1f, 1f), tint, -1f);
            bool mapping = low.r > 0.3f && low.r < 0.4f
                && low.g < 0.01f && low.b < 0.01f
                && Near(low.a, 0.7f)
                && high.r > 0.99f && high.g > 0.7f && high.b > 0.7f
                && black.r < 0.01f && white.r > 0.99f
                && white.g > 0.99f && white.b > 0.99f
                && half.r > 0.2f && half.r < 0.24f
                && extrapolated.r < 0.1f;

            var shader = Shader.Find("InfinityCreating/ProxyPostProcess");
            bool shaderOk = shader != null && shader.isSupported;
            bool shaderClean = shaderOk;
            if (shader != null)
            {
                foreach (var message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                {
                    sb.AppendLine($"COLORISE SHADER MESSAGE {message.platform}: "
                        + message.message);
                    if (message.severity
                        == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        shaderClean = false;
                }
            }

            bool fullSurface;
            var composite = new View.ProxyCompositeView();
            try
            {
                fullSurface = composite.BeginFrame(timeline, 500, true, true)
                    && composite.Active
                    && composite.FullSurfaceOnly
                    && composite.PostProcess.ColoriseEnabled
                    && Near(composite.PostProcess.ColoriseIntensity, -0.25f);
            }
            finally
            {
                composite.Dispose();
            }

            bool ok = sampled && sharedState && fallback && mapping
                && shaderClean && fullSurface;
            sb.AppendLine($"GIMMICK COLORISE intensity={state.Intensity:F2} "
                + $"tint={state.Tint.r:F2},{state.Tint.g:F2},{state.Tint.b:F2} "
                + $"alpha={state.Tint.a:F2} red-shared={post.RedEnabled} "
                + $"mapping={mapping} defaults={fallback} shader={shaderClean} "
                + $"full-surface={fullSurface}");
            sb.AppendLine("gimmick colorise checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickHue(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,0.2,fx_hue_hue,-1\n"
                + "0,0,linear,_,0.8,fx_hue_saturation,-1\n",
                chart, 120);
            var state = Play.GimmickHue.Sample(timeline, 0);
            bool sampled = state.Enabled
                && Near(state.HueShift, 0.2f)
                && Near(state.Saturation, 0.8f);
            var post = Play.ProxyPostProcessSettings.Sample(timeline, 0);
            bool sharedState = post.HueEnabled
                && Near(post.HueShift, 0.2f)
                && Near(post.HueSaturation, 0.8f)
                && post.HasVisibleEffect;

            var defaultsTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,_,fx_hue_hue,-1\n"
                + "0,0,linear,_,_,fx_hue_saturation,-1\n",
                chart, 120);
            var defaults = Play.GimmickHue.Sample(defaultsTimeline, 0);
            bool fallback = !defaults.Enabled
                && Near(defaults.HueShift, 0f)
                && Near(defaults.Saturation, 1f);

            Color source = new Color(0.8f, 0.2f, 0.1f, 0.7f);
            Color identity = Play.GimmickHue.Apply(source, 0f, 1f);
            bool identityOk = Math.Abs(identity.r - source.r) < 0.01f
                && Math.Abs(identity.g - source.g) < 0.01f
                && Math.Abs(identity.b - source.b) < 0.01f
                && Near(identity.a, source.a);
            Color gray = Play.GimmickHue.Apply(source, 0f, 0f);
            bool grayscale = Near(gray.r, gray.g)
                && Near(gray.g, gray.b)
                && Near(gray.a, source.a);
            Color shifted = Play.GimmickHue.Apply(source, 0.25f, 1f);
            Color saturated = Play.GimmickHue.Apply(source, 0.25f, 1.5f);
            Color invertedChroma = Play.GimmickHue.Apply(source, 0.25f, -1f);
            bool hueMath = Mathf.Abs(shifted.r - identity.r) > 0.05f
                && Mathf.Abs(saturated.g - shifted.g) > 0.02f
                && Mathf.Abs(invertedChroma.b - shifted.b) > 0.05f
                && (shifted.r > 1f || shifted.g < 0f || shifted.b > 1f);

            var shader = Shader.Find("InfinityCreating/ProxyPostProcess");
            bool shaderOk = shader != null && shader.isSupported;
            bool shaderClean = shaderOk;
            if (shader != null)
            {
                foreach (var message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                {
                    sb.AppendLine($"HUE SHADER MESSAGE {message.platform}: "
                        + message.message);
                    if (message.severity
                        == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        shaderClean = false;
                }
            }

            bool fullSurface;
            var composite = new View.ProxyCompositeView();
            try
            {
                fullSurface = composite.BeginFrame(timeline, 0, true, true)
                    && composite.Active
                    && composite.FullSurfaceOnly
                    && composite.PostProcess.HueEnabled
                    && Near(composite.PostProcess.HueShift, 0.2f);
            }
            finally
            {
                composite.Dispose();
            }

            bool ok = sampled && sharedState && fallback && identityOk
                && grayscale && hueMath && shaderClean && fullSurface;
            sb.AppendLine($"GIMMICK HUE shift={state.HueShift:F2} "
                + $"saturation={state.Saturation:F2} identity={identityOk} "
                + $"gray={grayscale} math={hueMath} defaults={fallback} "
                + $"shader={shaderClean} full-surface={fullSurface}");
            sb.AppendLine("gimmick hue checks failed=" + (ok ? 0 : 1));
        }

        static void CheckAngelstarChecker(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,_,1,angelstar_checker_mode,-1\n" +
                "0,0,linear,_,1,angelstar_checker_alpha,-1\n" +
                "1,1,linear,_,1,angelstar_checker_set,-1\n",
                chart, 120);
            bool activeQuery = timeline.HasActiveEventAt("angelstar_checker_set", 500)
                && timeline.HasActiveEventAt("angelstar_checker_set", 999)
                && !timeline.HasActiveEventAt("angelstar_checker_set", 1000)
                && timeline.HasEventStartBetween("angelstar_checker_set", 499, 500)
                && !timeline.HasEventStartBetween("angelstar_checker_set", 1000, 1200);
            bool refresh = !Play.GimmickChecker.ShouldRefresh(timeline, -1, 0)
                && Play.GimmickChecker.ShouldRefresh(timeline, 499, 501)
                && Play.GimmickChecker.ShouldRefresh(timeline, 900, 916)
                && !Play.GimmickChecker.ShouldRefresh(timeline, 916, 916)
                && !Play.GimmickChecker.ShouldRefresh(timeline, 999, 1001);
            bool modes = Play.GimmickChecker.TryResolveMode(0, out int mode0)
                && Play.GimmickChecker.TryResolveMode(1, out int mode1)
                && Play.GimmickChecker.TryResolveMode(2, out int mode2)
                && !Play.GimmickChecker.TryResolveMode(0.5, out _)
                && mode0 == 0 && mode1 == 1 && mode2 == 2
                && Play.GimmickChecker.PriorityForMode(0)
                    == View.RenderPriority.AngelstarMode0
                && Play.GimmickChecker.PriorityForMode(1)
                    == View.RenderPriority.AngelstarMode1
                && Play.GimmickChecker.PriorityForMode(2)
                    == View.RenderPriority.AngelstarMode2
                && Near(Play.GimmickChecker.Alpha(timeline, 0), 1f);
            bool constants = Play.GimmickChecker.Columns == 32
                && Play.GimmickChecker.Rows == 18
                && Play.GimmickChecker.CellSize == 10
                && Play.GimmickChecker.SurfaceWidth == 320
                && Play.GimmickChecker.SurfaceHeight == 180
                && Play.GimmickChecker.InitialFrame == 2
                && Play.GimmickChecker.RandomFrameCount == 3;

            var skin = new View.SkinProvider(
                View.SkinProvider.Mode.Placeholder, Path.GetTempPath());
            Texture2D frame0 = skin.AngelstarCheckerFrame(0);
            Texture2D frame1 = skin.AngelstarCheckerFrame(1);
            Texture2D frame2 = skin.AngelstarCheckerFrame(2);
            bool fallbackFrames = frame0 != null && frame1 != null && frame2 != null
                && frame0.width == 10 && frame0.height == 10
                && frame0.GetPixel(5, 5).r < 0.01f
                && frame1.GetPixel(5, 5).r > 0.99f
                && frame2.GetPixel(5, 5).r < 0.01f
                && frame2.GetPixel(1, 1).r > 0.99f
                && frame0.GetPixel(5, 5).a > 0.99f;
            if (frame0 != null) UnityEngine.Object.DestroyImmediate(frame0);
            if (frame1 != null) UnityEngine.Object.DestroyImmediate(frame1);
            if (frame2 != null) UnityEngine.Object.DestroyImmediate(frame2);

            var colorTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,_,16711680,angelstar_checker_col,-1\n" +
                "4,0,linear,_,65280,angelstar_checker_col,-1\n" +
                "8,0,linear,_,20000000,angelstar_checker_col,-1\n" +
                "12,0,linear,_,-5,angelstar_checker_col,-1\n",
                chart, 120);
            var tweenTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,4,linear,16711680,0,angelstar_checker_col,-1\n",
                chart, 120);
            var store = new Play.ModValueStore();
            store.Write("angelstar_checker_col", 255);
            Color32 green = Play.GimmickChecker.ColorAt(colorTimeline, 2000);
            // default is the reference's hue-0 red, so charts without the track keep their look;
            // beat k sits at k * 500 ms at 120 BPM
            bool colorDefault = Play.GimmickChecker.RgbAt(timeline, 0)
                                == Play.GimmickChecker.DefaultColor
                                && Play.GimmickChecker.DefaultColor == 16711680;
            bool colorEvents = Play.GimmickChecker.RgbAt(colorTimeline, 0) == 16711680
                               && Play.GimmickChecker.RgbAt(colorTimeline, 1999) == 16711680
                               && Play.GimmickChecker.RgbAt(colorTimeline, 2000) == 65280
                               && green.r == 0 && green.g == 255 && green.b == 0 && green.a == 255
                               && Play.GimmickChecker.RgbAt(colorTimeline, 4000) == 16777215
                               && Play.GimmickChecker.RgbAt(colorTimeline, 6000) == 0;
            int tweenStart = Play.GimmickChecker.RgbAt(tweenTimeline, 0);
            int tweenMid = Play.GimmickChecker.RgbAt(tweenTimeline, 1000);
            int tweenEnd = Play.GimmickChecker.RgbAt(tweenTimeline, 2000);
            bool colorTween = tweenStart == 16711680 && tweenEnd == 0
                              && tweenMid > 0 && tweenMid < tweenStart;
            bool colorStore = Play.GimmickChecker.RgbAt(timeline, 0, store) == 255;

            bool ok = activeQuery && refresh && modes && constants && fallbackFrames
                      && colorDefault && colorEvents && colorTween && colorStore;
            sb.AppendLine($"ANGELSTAR CHECKER active={activeQuery} refresh={refresh} "
                + $"modes={modes} constants={constants} fallback={fallbackFrames}");
            sb.AppendLine($"ANGELSTAR CHECKER color default={colorDefault} events={colorEvents} "
                + $"tween={colorTween}({tweenStart}/{tweenMid}/{tweenEnd}) store={colorStore}");
            sb.AppendLine("angelstar checker checks failed=" + (ok ? 0 : 1));
        }

        static void CheckReusableSamplers(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "!proxies:2\n" +
                "0,0,linear,1,1,pra,0\n" +
                "0,0,linear,1,1,pra,1\n" +
                "0,0,linear,1,1,imgalp_a,-1\n",
                chart, 120);

            var notePool = new Play.NoteMotionSnapshot();
            var note1 = Play.NoteMotionSampler.SampleInto(notePool, timeline, 1000, 10);
            var note2 = Play.NoteMotionSampler.SampleInto(notePool, timeline, 1016, 10);
            bool notesReuse = ReferenceEquals(note1, note2)
                && ReferenceEquals(notePool, note1)
                && note2.TimeMs == 1016;

            var proxyPool = new[]
            {
                new Play.GimmickProxySnapshot(),
                new Play.GimmickProxySnapshot(),
            };
            var proxy0 = proxyPool[0];
            int proxyCount1 = Play.GimmickProxySampler.SampleInto(
                timeline, 1000, true, proxyPool);
            var proxy1 = proxyPool[0];
            int proxyCount2 = Play.GimmickProxySampler.SampleInto(
                timeline, 1016, true, proxyPool);
            bool proxiesReuse = proxyCount1 == 2 && proxyCount2 == 2
                && ReferenceEquals(proxy0, proxy1)
                && ReferenceEquals(proxyPool[0], proxy1);

            string checkerAsset = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "Content", "Play",
                "sp_angelstar_checker_0.png"));
            var imageCatalog = VspCatalog.Parse(
                "#Layer\nmain,0\n#Image\nmain:\nstatic,a,"
                + checkerAsset.Replace('\\', '/') + ",1,10,10,0\n",
                Path.Combine(Path.GetTempPath(), "pool.vsp"),
                Path.GetDirectoryName(checkerAsset),
                _ => new VspImageSize(10, 10));
            var imagePool = new[]
            {
                new Play.ImageMotionSnapshot(),
                new Play.ImageMotionSnapshot(),
            };
            var image0 = imagePool[0];
            int imageCount1 = Play.ImageMotionSampler.SampleInto(
                timeline, imageCatalog, notePool, 1000, imagePool);
            var image1 = imagePool[0];
            int imageCount2 = Play.ImageMotionSampler.SampleInto(
                timeline, imageCatalog, notePool, 1016, imagePool);
            bool imagesReuse = imageCount1 == 1 && imageCount2 == 1
                && ReferenceEquals(image0, image1)
                && ReferenceEquals(imagePool[0], image1)
                && imagePool[0].Image == imageCatalog.Images[0];

            var textCatalog = TextCatalog.Empty();
            textCatalog.Tracks.Add(TextCatalog.ParseText("0,Hello\n", "text1", false, 0));
            var textPool = new TextRenderSnapshot[1];
            int textCount1 = textCatalog.SampleInto(timeline, 0, 1000, textPool);
            int textCount2 = textCatalog.SampleInto(timeline, 2, 2000, textPool);
            bool textsReuse = textCount1 == 1 && textCount2 == 1
                && textPool[0].Id == "text1";

            for (int i = 0; i < 128; i++)
            {
                Play.NoteMotionSampler.SampleInto(notePool, timeline, 1000 + i, 10);
                Play.ImageMotionSampler.SampleInto(
                    timeline, imageCatalog, notePool, 1000 + i, imagePool);
                Play.GimmickProxySampler.SampleInto(timeline, 1000 + i, true, proxyPool);
                textCatalog.SampleInto(timeline, 0, 1000 + i, textPool);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2000; i++)
            {
                double time = 1000 + i * 0.016;
                Play.NoteMotionSampler.SampleInto(notePool, timeline, time, 10);
                Play.ImageMotionSampler.SampleInto(
                    timeline, imageCatalog, notePool, time, imagePool);
                Play.GimmickProxySampler.SampleInto(timeline, time, true, proxyPool);
                textCatalog.SampleInto(timeline, 0, time, textPool);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            bool noSteadyStateAlloc = allocated <= 4096;

            bool ok = notesReuse && proxiesReuse && imagesReuse && textsReuse
                && noSteadyStateAlloc;
            sb.AppendLine($"SAMPLER REUSE notes={notesReuse} proxies={proxiesReuse} "
                + $"images={imagesReuse} text={textsReuse} "
                + $"alloc={allocated}B");
            sb.AppendLine("sampler reuse checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickSlash(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,_,_,set_slash_col,-1\n" +
                "0,0,linear,_,16777215,lr_slash_color,-1\n" +
                "2,0,linear,3,_,lr_slash,-1\n",
                chart, 120);
            var lr = timeline.Events.Find(e =>
                e.Name.Equals("lr_slash", StringComparison.OrdinalIgnoreCase));
            var colorEvent = timeline.Events.Find(e =>
                e.Name.Equals("lr_slash_color", StringComparison.OrdinalIgnoreCase));
            bool callbacks = lr != null && colorEvent != null
                && Play.SlashGimmick.IsCallbackEvent("lr_slash")
                && Play.SlashGimmick.IsCallbackEvent("slash_anycol_new")
                && Play.SlashGimmick.CallbackCount(lr) == 3
                && Play.SlashGimmick.CallbackColor(colorEvent, 0) == 16777215;
            bool widths = Near(Play.SlashGimmick.CurrentWidth(0, 1), 12f)
                && Near(Play.SlashGimmick.CurrentWidth(500, 1), 3f)
                && Near(Play.SlashGimmick.CurrentWidth(1000, 1), 0f);
            var rgb = Play.SlashGimmick.Color(0x123456, false);
            var bgr = Play.SlashGimmick.Color(0x123456, true);
            bool colors = rgb.r == 0x12 && rgb.g == 0x34 && rgb.b == 0x56
                && bgr.r == 0x56 && bgr.g == 0x34 && bgr.b == 0x12
                && Near((float)timeline.ValueAt("set_slash_col", 0, 0), 16777215f);
            bool layer = View.RenderPriority.Slash > View.RenderPriority.GlowFront
                && View.RenderPriority.Slash < View.RenderPriority.Track;
            var shader = Shader.Find("InfinityCreating/SlashInvert");
            bool shaderOk = shader != null && shader.isSupported;
            var parent = new GameObject("slash-test");
            var slashLayer = new View.GimmickSlashLayer(parent.transform);
            var liveTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n0,0,linear,1,_,lr_slash,-1\n",
                chart, 120);
            var emptyTimeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n", chart, 120);
            slashLayer.SetVisible(true);
            slashLayer.SetChart(liveTimeline);
            slashLayer.Render(liveTimeline, -1);
            slashLayer.Render(liveTimeline, 1);
            bool spawned = slashLayer.ActiveCount == 1;
            slashLayer.SetChart(emptyTimeline);
            slashLayer.Render(emptyTimeline, 1);
            bool clearedOnChart = slashLayer.ActiveCount == 0;
            slashLayer.SetChart(liveTimeline);
            slashLayer.Render(liveTimeline, -1);
            slashLayer.Render(liveTimeline, 1);
            slashLayer.SetVisible(false);
            bool clearedOnHide = slashLayer.ActiveCount == 0;
            UnityEngine.Object.DestroyImmediate(parent);
            bool lifecycle = spawned && clearedOnChart && clearedOnHide;

            bool ok = callbacks && widths && colors && layer && shaderOk && lifecycle;
            sb.AppendLine($"GIMMICK SLASH callbacks={callbacks} widths={widths} "
                + $"colors={colors} layer={layer} shader={shaderOk} "
                + $"lifecycle={lifecycle}");
            sb.AppendLine("gimmick slash checks failed=" + (ok ? 0 : 1));
        }

        static void CheckDistortedFateGimmick(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,_,1,df_sideline,-1\n" +
                "0,0,linear,_,1,df_sideline_alpha,-1\n" +
                "0,0,linear,_,1,df_grid_alpha,-1\n" +
                "0,0,linear,_,20,df_grid_top,-1\n" +
                "0,0,linear,_,140,df_grid_bottom,-1\n" +
                "0,0,linear,_,_,df_grid_col,-1\n" +
                "1,0,linear,_,_,df_sideline2,-1\n",
                chart, 120);
            bool defaults = Near((float)timeline.ValueAt(
                    "df_sideline_alpha", 0, 0), 1f)
                && Near((float)timeline.ValueAt("df_grid_col", 0, 0), 16777215f);
            bool lines = Near(Play.DistortedFateGimmick.SideLineX(0, false), -1f)
                && Near(Play.DistortedFateGimmick.SideLineX(0, true), 320f)
                && Near(Play.DistortedFateGimmick.SideLineX(1, false), 113f)
                && Near(Play.DistortedFateGimmick.SideLineX(1, true), 206f);
            bool grid = Play.DistortedFateGimmick.GridBounds(
                    20, 140, out float top, out float bottom)
                && Near(top, 20f) && Near(bottom, 140f)
                && !Play.DistortedFateGimmick.GridBounds(180, 0, out _, out _);
            bool bursts = Near(Play.DistortedFateGimmick.SideBurstX(false, 0), 0f)
                && Near(Play.DistortedFateGimmick.SideBurstX(true, 0), 319f)
                && Near(Play.DistortedFateGimmick.SideBurstX(false, 750), 90f)
                && Near(Play.DistortedFateGimmick.SideBurstX(true, 750), 229f)
                && Near(Play.DistortedFateGimmick.SideBurstAlpha(750), 0f);
            bool callback = timeline.Events.Exists(e =>
                e.Name.Equals("df_sideline2", StringComparison.OrdinalIgnoreCase));
            bool layer = View.RenderPriority.DfGrid > View.RenderPriority.Slash
                && View.RenderPriority.DfGrid < View.RenderPriority.Track;
            bool ok = defaults && lines && grid && bursts && callback && layer;
            sb.AppendLine($"DISTORTED FATE defaults={defaults} lines={lines} "
                + $"grid={grid} bursts={bursts} callback={callback} layer={layer}");
            sb.AppendLine("distorted fate checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickSideThings(StringBuilder sb)
        {
            Play.SideThingKind unravel = default;
            Play.SideThingKind sides = default;
            Play.SideThingKind astellion = default;
            Play.SideThingKind apocalypse = default;
            Play.SideThingKind typo = default;
            Play.SideThingKind lorelei = default;
            bool names = Play.SideThingGimmick.TryResolve(
                    "unraveling_sidething", out unravel)
                && unravel == Play.SideThingKind.Unravel
                && Play.SideThingGimmick.TryResolve("sides", out sides)
                && sides == Play.SideThingKind.Unravel
                && Play.SideThingGimmick.TryResolve(
                    "astellion_sidething", out astellion)
                && astellion == Play.SideThingKind.Astellion
                && Play.SideThingGimmick.TryResolve(
                    "apocalypse_sidething", out apocalypse)
                && apocalypse == Play.SideThingKind.Apocalypse
                && Play.SideThingGimmick.TryResolve(
                    "apocalpyse_sidething", out typo)
                && typo == Play.SideThingKind.Apocalypse
                && Play.SideThingGimmick.TryResolve(
                    "lr_sides_rev_red", out lorelei)
                && lorelei == Play.SideThingKind.LoreleiReverseRed;

            bool positions = Near((float)Play.SideThingGimmick.SideX(
                    unravel, 1, 0.2), -10f)
                && Near((float)Play.SideThingGimmick.SideX(
                    unravel, -1, 0.2), 330f)
                && Near((float)Play.SideThingGimmick.SideX(
                    apocalypse, 1, 0.2), 26f)
                && Near((float)Play.SideThingGimmick.SideX(
                    lorelei, -1, 0.1), 61f)
                && Near(Play.SideThingGimmick.SideAlpha(unravel, 0.2), 0.4f)
                && Near(Play.SideThingGimmick.SideAlpha(apocalypse, 0.2), 0.4f)
                && Play.SideThingGimmick.LoreleiFrame(lorelei) == 1;

            bool trail = Play.SideThingGimmick.TrySampleTrail(
                    unravel, 7, 1, 0, 0.05, out var left)
                && Play.SideThingGimmick.TrySampleTrail(
                    unravel, 7, -1, 0, 0.05, out var right)
                && Near(left.X, 150f) && Near(right.X, 170f)
                && left.Size > 0f && left.Alpha > 0f
                && left.Hue >= 128f / 255f
                && left.Hue <= 170f / 255f
                && right.Hue >= 192f / 255f
                && right.Hue <= 224f / 255f
                && Play.SideThingGimmick.TrySampleTrail(
                    unravel, 7, 1, 0, 0.59, out var later)
                && later.Alpha < left.Alpha;
            bool sparkOk = Play.SideThingGimmick.TrySampleSpark(
                    11, 1, out var leftSpark)
                && Play.SideThingGimmick.TrySampleSpark(
                    11, -1, out var rightSpark)
                && leftSpark.X >= 0f && leftSpark.X <= 120f
                && rightSpark.X >= 200f && rightSpark.X <= 320f
                && leftSpark.Y >= 0f && leftSpark.Y <= 180f;
            bool layers = View.RenderPriority.SideTrail
                    < View.RenderPriority.SideThing
                && View.RenderPriority.SideThing
                    < View.RenderPriority.SideSpark
                && View.RenderPriority.SideSpark
                    < View.RenderPriority.Slash
                && View.RenderPriority.SideThing
                    < View.RenderPriority.Track;

            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "1,0,linear,_,1,unraveling_sidething,-1\n"
                + "2,0,linear,_,1,apocalpyse_sidething,-1\n"
                + "3,0,linear,_,1,astellion_sidething,-1\n"
                + "4,0,linear,_,1,lr_sides_blue,-1\n",
                chart, 120);
            var parent = new GameObject("side-thing-test");
            var skin = new View.SkinProvider(
                View.SkinProvider.Mode.Placeholder, Path.GetTempPath());
            var layer = new View.GimmickSideThingLayer(parent.transform, skin);
            layer.SetVisible(true);
            layer.SetChart(timeline);
            layer.Render(timeline, 550);
            bool rendered = layer.HasArtwork && layer.ActiveCount > 0;
            var empty = VsmTimeline.Parse("!obj:obj_custom_gimmick\n", chart, 120);
            layer.Render(empty, 550);
            bool cleared = layer.ActiveCount == 0;
            UnityEngine.Object.DestroyImmediate(parent);

            bool ok = names && positions && trail && sparkOk && layers
                && rendered && cleared;
            sb.AppendLine($"GIMMICK SIDE THINGS names={names} positions={positions} "
                + $"trail={trail} spark={sparkOk} layers={layers} "
                + $"rendered={rendered} cleared={cleared}");
            sb.AppendLine("gimmick side things checks failed=" + (ok ? 0 : 1));
        }

        public static void RunStarJacketChecks()
        {
            var report = new StringBuilder();
            CheckGimmickStar(report);
            Debug.Log(report.ToString());
            if (!report.ToString().Contains("gimmick star checks failed=0"))
                throw new InvalidOperationException(report.ToString());
        }

        static void CheckGimmickStar(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n" +
                "0,0,linear,_,1,starspawner_timer,-1\n" +
                "0,0,linear,_,5,starspd_low,-1\n" +
                "0,0,linear,_,10,starspd_high,-1\n" +
                "0,0,linear,_,1,starspd_multiplier,-1\n" +
                "0,4,linear,0,1,active_startrans,-1\n" +
                "0,4,linear,0,1,active_starchgcol,-1\n" +
                "0,0,linear,_,1,startrans_alpha,-1\n" +
                "0,0,linear,_,1,starchgcol_alpha,-1\n" +
                "0,0,linear,_,16711680,starchgcol_up_rgb,-1\n" +
                "0,0,linear,_,255,starchgcol_down_rgb,-1\n",
                chart, 120);
            bool instant = Near((float)timeline.ValueAt(
                    "active_startrans", 0, 0), 1f)
                && Near((float)timeline.ValueAt(
                    "active_starchgcol", 0, 0), 1f);
            var top = Play.StarGimmick.GradientColor(16711680, 255, 0);
            var middle = Play.StarGimmick.GradientColor(16711680, 255, 92.5);
            var bottom = Play.StarGimmick.GradientColor(16711680, 255, 185);
            bool gradient = top.r > 0.99f && top.g < 0.01f
                && middle.g > 0.99f && middle.r < 0.01f && middle.b < 0.01f
                && bottom.b > 0.99f && bottom.r < 0.01f;
            bool timing = Near(Play.StarGimmick.MaskAlpha(1, 1, 1), 0.5f)
                && Near(Play.StarGimmick.ColorAlpha(2, 1), 1f)
                && Near(Play.StarGimmick.ColorAlpha(3, 1), 0.5f)
                && Near(Play.StarGimmick.ColorAlpha(4, 1), 0f);
            bool layers = View.RenderPriority.MaskedStars
                    > View.RenderPriority.BackgroundParticle
                && View.RenderPriority.MaskedStars
                    < View.RenderPriority.AngelstarMode0
                && View.RenderPriority.GradientStars
                    > View.RenderPriority.Track
                && View.RenderPriority.GradientStars
                    < View.RenderPriority.HoldOverlay;

            var parent = new GameObject("star-test");
            var skin = new View.SkinProvider(
                View.SkinProvider.Mode.Placeholder, Path.GetTempPath());
            var layer = new View.GimmickStarLayer(parent.transform, skin);
            var empty = VsmTimeline.Parse("!obj:obj_custom_gimmick\n", chart, 120);
            layer.SetVisible(true);
            layer.SetChart(timeline);
            layer.Render(timeline, -1);
            layer.Render(timeline, 1);
            bool spawned = layer.ActiveCount > 0;
            layer.SetChart(empty);
            layer.Render(empty, 1);
            bool cleared = layer.ActiveCount == 0;
            UnityEngine.Object.DestroyImmediate(parent);

            string jacketRoot = Path.Combine(Path.GetTempPath(),
                "IcStarJacket_" + Guid.NewGuid().ToString("N"));
            string jacketDir = Path.Combine(jacketRoot, "Self");
            Directory.CreateDirectory(jacketDir);
            string jacketPath = Path.Combine(jacketDir, "jacket.png");
            var quad = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                quad.SetPixels32(new[]
                {
                    new Color32(255, 0, 0, 255),
                    new Color32(0, 255, 0, 255),
                    new Color32(0, 0, 255, 255),
                    new Color32(255, 255, 255, 255),
                });
                quad.Apply();
                File.WriteAllBytes(jacketPath, quad.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(quad);
            }

            var jacketParent = new GameObject("star-jacket-test");
            var jacketSkin = new View.SkinProvider(View.SkinProvider.Mode.Dev);
            var jacketLayer = new View.GimmickStarLayer(jacketParent.transform, jacketSkin);
            var jacketCatalog = BackgroundJacketCatalog.Load(new SongEntry
            {
                Root = jacketRoot,
                FolderRel = "Self",
                JacketPath = jacketPath,
            }, "ENCORE");
            jacketLayer.ConfigureJacket(jacketCatalog, empty);
            jacketLayer.SetVisible(true);
            jacketLayer.Render(empty, -1);
            jacketLayer.Render(empty, 1);
            bool idle = !jacketLayer.JacketSamplingReady && jacketSkin.CachedJacketCount == 0;
            var shared = jacketSkin.Jacket(jacketPath);
            jacketLayer.SetChart(timeline);
            jacketLayer.Render(timeline, -1);
            jacketLayer.Render(timeline, 1);
            bool jacketShader = jacketLayer.MaskUsesPixelJacket;
            bool sharedMask = shared != null && !jacketLayer.JacketSamplingReady &&
                jacketParent.GetComponentsInChildren<SpriteRenderer>().Any(r =>
                    r.enabled && r.sortingOrder == View.RenderPriority.MaskedStars &&
                    r.sharedMaterial.GetTexture("_JacketTex") == shared);
            Color bottomLeft = jacketLayer.SampleJacketAt(0, 180);
            bool jacketMaterial = jacketLayer.JacketSamplingReady;
            Color bottomRight = jacketLayer.SampleJacketAt(320, 180);
            Color topLeft = jacketLayer.SampleJacketAt(0, 0);
            Color topRight = jacketLayer.SampleJacketAt(320, 0);
            bool jacketSample = jacketMaterial
                && Math.Abs(bottomLeft.r - 1f) < 0.02f
                && Math.Abs(bottomLeft.g) < 0.02f
                && Math.Abs(bottomRight.g - 1f) < 0.02f
                && Math.Abs(bottomRight.r) < 0.02f
                && Math.Abs(topLeft.b - 1f) < 0.02f
                && Math.Abs(topLeft.r) < 0.02f
                && Math.Abs(topRight.r - 1f) < 0.02f
                && Math.Abs(topRight.g - 1f) < 0.02f;
            UnityEngine.Object.DestroyImmediate(jacketParent);
            jacketSkin.ClearChartJacketCache();
            Directory.Delete(jacketRoot, true);

            bool ok = instant && gradient && timing && layers && spawned && cleared
                && idle && sharedMask && jacketShader && jacketSample;
            sb.AppendLine($"GIMMICK STAR instant={instant} gradient={gradient} "
                + $"timing={timing} layers={layers} spawned={spawned} cleared={cleared} "
                + $"idle={idle} shared-mask={sharedMask} jacket-ready={jacketMaterial} jacket-shader={jacketShader} "
                + $"jacket-sample={jacketSample}");
            sb.AppendLine("gimmick star checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickFirework(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,16711680,65280,sc_firework_color,-1\n"
                + "1,99,outQuad,3,50,sc_firework,-1\n"
                + "4,0,linear,_,255,sc_firework_color,-1\n"
                + "10,0,linear,0,_,sc_firework,-1\n"
                + "12,0,linear,_,_,sc_firework,-1\n",
                chart, 120);
            VsmEvent first = timeline.Events.Find(e =>
                Play.FireworkGimmick.IsSpawnEvent(e.Name) && e.Beat == 1.0);
            bool planOk = Play.FireworkGimmick.TryCreate(first, timeline, out var plan)
                && Near((float)plan.LaunchMs, 500f)
                && Near((float)plan.FlightEndMs, 2000f)
                && Near((float)plan.BurstMs, 2000f)
                && Near((float)plan.TargetY, 50f)
                && (plan.X >= 10f && plan.X <= 104f
                    || plan.X >= 216f && plan.X <= 310f)
                && Near((float)Play.FireworkGimmick.FlightPositionY(plan, plan.LaunchMs), 190f)
                && Near((float)Play.FireworkGimmick.FlightPositionY(plan, plan.FlightEndMs), 50f)
                && Near((float)Play.FireworkGimmick.FlightScale(plan, plan.LaunchMs), 2f)
                && Near((float)Play.FireworkGimmick.FlightScale(plan, plan.FlightEndMs), 1f);

            var early = Play.FireworkGimmick.ColorsAt(timeline, 1000);
            var later = Play.FireworkGimmick.ColorsAt(timeline, 2500);
            bool colours = early.StarRgb == 16711680 && early.BurstRgb == 65280
                && later.StarRgb == 16711680 && later.BurstRgb == 255;

            VsmEvent instant = timeline.Events.Find(e =>
                Play.FireworkGimmick.IsSpawnEvent(e.Name) && e.Beat == 10.0);
            bool instantOk = Play.FireworkGimmick.TryCreate(instant, timeline, out var instantPlan)
                && Near((float)instantPlan.BurstMs, (float)instantPlan.LaunchMs)
                && Near((float)instantPlan.BurstY, 190f);
            VsmEvent randomY = timeline.Events.Find(e =>
                Play.FireworkGimmick.IsSpawnEvent(e.Name) && e.Beat == 12.0);
            bool randomOk = Play.FireworkGimmick.TryCreate(randomY, timeline, out var randomPlan)
                && randomPlan.TargetY >= 20f && randomPlan.TargetY <= 90f;
            bool fragment = Play.FireworkGimmick.TrySampleFragment(plan, 0, plan.BurstMs,
                    out float startX, out float startY, out int frame, out float startAlpha)
                && Near(startX, (float)plan.X)
                && Near(startY, (float)plan.BurstY)
                && frame >= 0 && frame <= 3
                && Near(startAlpha, 0f)
                && Play.FireworkGimmick.TrySampleFragment(plan, 0, plan.BurstMs + 1000,
                    out _, out _, out _, out float fullAlpha)
                && Near(fullAlpha, 1f);
            bool layers = View.RenderPriority.Fireworks == -250
                && View.RenderPriority.Fireworks > View.RenderPriority.Slash
                && View.RenderPriority.Fireworks < View.RenderPriority.Track;

            var parent = new GameObject("firework-test");
            var skin = new View.SkinProvider(
                View.SkinProvider.Mode.Placeholder, Path.GetTempPath());
            var layer = new View.GimmickFireworkLayer(parent.transform, skin);
            layer.SetVisible(true);
            layer.Render(timeline, 1500);
            bool spawned = layer.HasArtwork && layer.VisibleCount == 1
                && layer.GroupCount == 1 && layer.OpaquePixelCount > 0;
            var empty = VsmTimeline.Parse("!obj:obj_custom_gimmick\n", chart, 120);
            layer.Render(empty, 1500);
            bool cleared = layer.VisibleCount == 0 && layer.OpaquePixelCount == 0;
            UnityEngine.Object.DestroyImmediate(parent);

            bool ok = planOk && colours && instantOk && randomOk && fragment
                && layers && spawned && cleared;
            sb.AppendLine($"GIMMICK FIREWORK plan={planOk} colors={colours} "
                + $"instant={instantOk} random-y={randomOk} fragments={fragment} "
                + $"layers={layers} spawned={spawned} cleared={cleared}");
            sb.AppendLine("gimmick firework checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickScreenCover(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,1,linear,0.2,0.8,wflash,-1\n"
                + "0,1,linear,0,0.6,static,-1\n"
                + "0,1,linear,0,0.3,cover2,-1\n"
                + "0,1,linear,0,0.2,cover3,-1\n"
                + "0,1,linear,0,0.1,cover1,-1\n",
                chart, 120);
            var sampled = Play.GimmickScreenCover.Sample(timeline, 250, 0.5);
            bool values = Near(sampled.WhiteFlash, 0.5f)
                && Near(sampled.Static, 0.3f)
                && Near(sampled.OutsideCover, 0.15f)
                && Near(sampled.TrackCover, 0.1f)
                && Near(sampled.FullCover, 0.05f)
                && sampled.StaticFrame == 0
                && sampled.HasVisibleEffect;

            var clampedTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,5,5,cover2,-1\n"
                + "0,0,linear,5,5,wflash,-1\n",
                chart, 120);
            var clamped = Play.GimmickScreenCover.Sample(clampedTimeline, 0, 0);
            var empty = Play.GimmickScreenCover.Sample(
                VsmTimeline.Parse("!obj:obj_custom_gimmick\n", chart, 120), 0, 0);
            bool fallbackAndClamp = Near(clamped.OutsideCover, 1f)
                && Near(clamped.WhiteFlash, 1f)
                && !empty.HasVisibleEffect
                && Play.GimmickScreenCover.StaticFrameAt(0.5) == 0
                && Play.GimmickScreenCover.StaticFrameAt(0.5625) == 1
                && Play.GimmickScreenCover.StaticFrameAt(0.625) == 2
                && Play.GimmickScreenCover.StaticFrameAt(1) == 0;

            string contentRoot = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "Content"));
            var art = new View.SkinProvider(View.SkinProvider.Mode.Dev, contentRoot);
            Texture2D cover2 = art.ScreenOutsideCover();
            Texture2D cover3 = art.ScreenTrackCover();
            Texture2D cover1 = art.ScreenFullCover();
            Texture2D white = art.ScreenWhiteFlash();
            Texture2D[] noise = {
                art.StaticNoiseFrame(0),
                art.StaticNoiseFrame(1),
                art.StaticNoiseFrame(2),
                art.StaticNoiseFrame(3),
            };
            bool assetMapping = Play.GimmickScreenCover.Cover1Asset
                    .EndsWith("sp_cover4_0", StringComparison.OrdinalIgnoreCase)
                && cover2 != null && cover2.width == 1280 && cover2.height == 720
                && cover3 != null && cover3.width == 1280 && cover3.height == 720
                && cover1 != null && cover1.width == 1280 && cover1.height == 720
                && white != null && white.width == 320 && white.height == 180
                && noise.All(texture => texture != null
                    && texture.width == 64 && texture.height == 64);

            var placeholder = new View.SkinProvider(
                View.SkinProvider.Mode.Placeholder, Path.GetTempPath());
            Texture2D fallbackOutside = placeholder.ScreenOutsideCover();
            Texture2D fallbackTrack = placeholder.ScreenTrackCover();
            Texture2D fallbackFull = placeholder.ScreenFullCover();
            Texture2D fallbackNoise = placeholder.StaticNoiseFrame(1);
            bool proceduralFallback = fallbackOutside != null
                && fallbackOutside.width == 320 && fallbackOutside.height == 180
                && fallbackTrack != null
                && fallbackTrack.width == 320 && fallbackTrack.height == 180
                && fallbackFull != null
                && fallbackFull.width == 320 && fallbackFull.height == 180
                && fallbackNoise != null
                && fallbackNoise.width == 64 && fallbackNoise.height == 64;

            bool constants = Play.GimmickScreenCover.SourceWidth == 1280
                && Play.GimmickScreenCover.SourceHeight == 720
                && Near(Play.GimmickScreenCover.DrawScale, 0.25f)
                && Play.GimmickScreenCover.StaticTileWidth == 64
                && Play.GimmickScreenCover.StaticTileHeight == 64
                && Near(Play.GimmickScreenCover.StaticScaleX, 2.5f)
                && Near(Play.GimmickScreenCover.StaticScaleY, 1.40625f);

            bool ok = values && fallbackAndClamp && assetMapping
                && proceduralFallback && constants;
            sb.AppendLine($"GIMMICK SCREEN COVER flash={sampled.WhiteFlash:F2} "
                + $"static={sampled.Static:F2} outside={sampled.OutsideCover:F2} "
                + $"track={sampled.TrackCover:F2} full={sampled.FullCover:F2} "
                + $"mapping={assetMapping} fallback={proceduralFallback} "
                + $"frame={sampled.StaticFrame} "
                + $"cover2={cover2?.width}x{cover2?.height} "
                + $"cover3={cover3?.width}x{cover3?.height} "
                + $"cover1={cover1?.width}x{cover1?.height} "
                + $"white={white?.width}x{white?.height} "
                + $"noise={noise[0]?.width}x{noise[0]?.height}");
            sb.AppendLine("gimmick screen cover checks failed=" + (ok ? 0 : 1));
        }

        static void CheckPlauditeBurst(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "1,64,linear,200,200,plaudite_pburst,-1\n"
                + "2,0,linear,0,25,plaudite_pburst,-1\n"
                + "3,0,linear,1,1,plaudite_pburst,-1\n",
                chart, 120);
            var continuousEvent = timeline.Events.Find(e =>
                Play.PlauditeBurstGimmick.IsSpawnEvent(e.Name) && e.Beat == 1.0);
            var oneShotEvent = timeline.Events.Find(e =>
                Play.PlauditeBurstGimmick.IsSpawnEvent(e.Name) && e.Beat == 2.0);
            var oneFrameEvent = timeline.Events.Find(e =>
                Play.PlauditeBurstGimmick.IsSpawnEvent(e.Name) && e.Beat == 3.0);
            bool plans = Play.PlauditeBurstGimmick.TryCreatePlan(
                    continuousEvent, out var continuous)
                && continuous.Continuous
                && Near((float)continuous.DurationMs, 200f)
                && continuous.Count == 0
                && Play.PlauditeBurstGimmick.TryCreatePlan(
                    oneShotEvent, out var oneShot)
                && !oneShot.Continuous
                && oneShot.Count == 25
                && Play.PlauditeBurstGimmick.TryCreatePlan(
                    oneFrameEvent, out var oneFrame)
                && oneFrame.Continuous
                && Near((float)oneFrame.DurationMs, 1f);

            float speedA = (float)Play.PlauditeBurstGimmick.Speed(0x12345678u, 1.0);
            float speedB = (float)Play.PlauditeBurstGimmick.Speed(0x12345678u, 1.0);
            float speedFast = (float)Play.PlauditeBurstGimmick.Speed(0x12345678u, 2.0);
            bool motion = Near(speedA, speedB)
                && Near(speedFast, speedA * 2f)
                && speedA >= 0f && speedA <= 0.75f
                && Near((float)Play.PlauditeBurstGimmick.YDown(1.0, 0.5), 20f)
                && Near(Play.PlauditeBurstGimmick.Alpha(0.0), 1f)
                && Near(Play.PlauditeBurstGimmick.Alpha(1.0), 0.5f)
                && Near(Play.PlauditeBurstGimmick.Alpha(2.0), 0f)
                && Play.PlauditeBurstGimmick.Frame(0x12345678u) >= 0
                && Play.PlauditeBurstGimmick.Frame(0x12345678u) <= 3
                && Play.PlauditeBurstGimmick.SpawnX(0x12345678u) >= 0f
                && Play.PlauditeBurstGimmick.SpawnX(0x12345678u) <= 319f;

            string contentRoot = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "Content"));
            var skin = new View.SkinProvider(View.SkinProvider.Mode.Dev, contentRoot);
            var parent = new GameObject("plaudite-burst-test");
            var layer = new View.GimmickPlauditeBurstLayer(parent.transform, skin);
            layer.SetVisible(true);
            bool jacketShader = layer.UsesJacketMask;

            var oneShotTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "1,0,linear,0,5,plaudite_pburst,-1\n",
                chart, 120);
            string jacketRoot = Path.Combine(Path.GetTempPath(),
                "IcPlauditeJacket_" + Guid.NewGuid().ToString("N"));
            string jacketDir = Path.Combine(jacketRoot, "Self");
            Directory.CreateDirectory(jacketDir);
            string jacketPath = Path.Combine(jacketDir, "jacket.png");
            var quad = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                quad.SetPixels32(new[]
                {
                    new Color32(255, 0, 0, 255),
                    new Color32(0, 255, 0, 255),
                    new Color32(0, 0, 255, 255),
                    new Color32(255, 255, 255, 255),
                });
                quad.Apply();
                File.WriteAllBytes(jacketPath, quad.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(quad);
            }
            layer.ConfigureJacket(BackgroundJacketCatalog.Load(new SongEntry
            {
                Root = jacketRoot,
                FolderRel = "Self",
                JacketPath = jacketPath,
            }, "ENCORE"), oneShotTimeline);
            layer.SetChart(oneShotTimeline);
            layer.Render(oneShotTimeline, -1);
            layer.Render(oneShotTimeline, 500);
            bool oneShotSpawned = layer.ActiveCount == 5;
            bool jacketTexture = layer.JacketTextureReady;
            bool maskedParticles = layer.ActiveParticlesUseJacketMask;

            var continuousTimeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "1,0,linear,1,300,plaudite_pburst,-1\n",
                chart, 120);
            layer.SetChart(continuousTimeline);
            layer.Render(continuousTimeline, -1);
            layer.Render(continuousTimeline, 500);
            int afterStart = layer.ActiveCount;
            layer.Render(continuousTimeline, 516);
            int afterFrame = layer.ActiveCount;
            layer.Render(continuousTimeline, 816);
            bool continuousSpawned = afterStart == 1 && afterFrame == 2;
            layer.SetVisible(false);
            bool cleared = layer.ActiveCount == 0;
            UnityEngine.Object.DestroyImmediate(parent);
            skin.ClearChartJacketCache();
            Directory.Delete(jacketRoot, true);

            bool layerOk = View.RenderPriority.PlauditeBurst == -701
                && View.RenderPriority.PlauditeBurst
                    > View.RenderPriority.BackgroundParticle
                && View.RenderPriority.PlauditeBurst
                    > View.RenderPriority.MaskedStars
                && View.RenderPriority.PlauditeBurst
                    < View.RenderPriority.Track;
            bool ok = plans && motion && oneShotSpawned && continuousSpawned
                && cleared && layerOk && jacketShader && jacketTexture
                && maskedParticles;
            sb.AppendLine($"PLAUDITE PBURST plans={plans} motion={motion} "
                + $"one-shot={oneShotSpawned} continuous={continuousSpawned} "
                + $"cleared={cleared} layer={layerOk} mask={jacketShader} "
                + $"jacket={jacketTexture} masked={maskedParticles}");
            sb.AppendLine("plaudite pburst checks failed=" + (ok ? 0 : 1));
        }

        static void CheckJumptoBeat(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "2,0,linear,_,4,jumpto_beat,-1\n"
                + "3,0,linear,99,6,jumpto_beat,-1\n"
                + "4,0,linear,_,_,jumpto_beat,-1\n",
                chart, 120);
            bool crossed = Play.JumptoBeatGimmick.TryFindCrossing(
                timeline, 900, 1600, out var request);
            bool before = !Play.JumptoBeatGimmick.TryFindCrossing(
                timeline, 100, 900, out _);
            bool exactNotRepeated = !Play.JumptoBeatGimmick.TryFindCrossing(
                timeline, 1500, 1500.00001, out _);
            bool backwardsNoCross = !Play.JumptoBeatGimmick.TryFindCrossing(
                timeline, 1600, 900, out _);
            if (!crossed || !Near((float)request.TriggerMs, 1500f)
                || !Near((float)request.TargetMs, 3000f)) fail++;
            if (!before) fail++;
            if (!exactNotRepeated) fail++;
            if (!backwardsNoCross) fail++;

            var sessionChart = new VscChart();
            sessionChart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            sessionChart.Events.Add(new VscEvent { Ms = 500, Type = 0, Lane = 0 });
            sessionChart.Events.Add(new VscEvent { Ms = 1000, Type = 0, Lane = 0 });
            var session = new Play.PlaySession { Autoplay = true };
            session.Build(sessionChart, 120);
            var none = new bool[4];
            session.Update(500, none, none);
            bool beforeSeekJudged = session.Acrit == 1;
            session.SeekForDebug(1000);
            bool seekReset = session.Acrit == 0 && session.Miss == 0
                && session.Combo == 0 && session.MaxCombo == 0;
            session.Update(1000, none, none);
            bool resumedAtTarget = session.Acrit == 1 && session.Miss == 0;
            if (!beforeSeekJudged || !seekReset || !resumedAtTarget) fail++;

            string root = Path.Combine(Path.GetTempPath(),
                "IcJumpTest_" + Guid.NewGuid().ToString("N"));
            string songDir = Path.Combine(root, "JumpTest");
            try
            {
                Directory.CreateDirectory(songDir);
                File.WriteAllText(Path.Combine(songDir, "info.json"),
                    "{\"name\":\"JumpTest\",\"bpm_display\":\"120\"}");
                File.WriteAllText(Path.Combine(songDir, "ENCORE.vsc"),
                    "0.00,3,0,b:120|t:0.00|v:undefined|s:undefined\n"
                    + "500.00,0,0\n");
                File.WriteAllText(Path.Combine(songDir, "ENCORE.vsm"),
                    "!obj:obj_custom_gimmick\n"
                    + "2,0,linear,_,4,jumpto_beat,-1\n");

                var clock = new FakeClock();
                var app = new App.AppController(root, clock) { Autoplay = true };
                int raised = 0;
                double raisedMs = double.NaN;
                app.PlaybackJumped += ms => { raised++; raisedMs = ms; };
                app.Boot("JumpTest", "ENCORE");
                bool loaded = app.StartPlay();
                clock.NowMs = 900;
                app.Update(200, none, none);
                bool integrated = loaded && raised == 1
                    && Near((float)raisedMs, 2000f)
                    && Near((float)clock.NowMs, 2000f)
                    && Near((float)app.LastPlaybackJumpMs, 2000f)
                    && app.MusicControlEnabled
                    && app.Session.Miss == 0;
                if (!integrated) fail++;

                File.WriteAllText(Path.Combine(songDir, "ENCORE_cgmk_config.json"),
                    "{\"ENABLE_MUSIC_CONTROL\":false}");
                var disabledClock = new FakeClock();
                var disabled = new App.AppController(root, disabledClock)
                    { Autoplay = true };
                int disabledRaised = 0;
                disabled.PlaybackJumped += _ => disabledRaised++;
                disabled.Boot("JumpTest", "ENCORE");
                bool disabledLoaded = disabled.StartPlay();
                disabledClock.NowMs = 900;
                disabled.Update(200, none, none);
                bool disabledOk = disabledLoaded && !disabled.MusicControlEnabled
                    && disabledRaised == 0 && Near((float)disabledClock.NowMs, 1100f);
                if (!disabledOk) fail++;

                sb.AppendLine($"JUMPTO BEAT crossed={crossed} before={before} "
                    + $"exact={exactNotRepeated} reverse={backwardsNoCross} "
                    + $"session={beforeSeekJudged && seekReset && resumedAtTarget} "
                    + $"integrated={integrated} disabled={disabledOk}");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
            sb.AppendLine("jumpto beat checks failed=" + fail);
        }

        static void CheckAudioClockSmoothing(StringBuilder sb)
        {
            double dsp = 0.0;
            var clock = new App.AudioClock(() => dsp) { AudioDriven = true };
            clock.Start(0);
            double previous = clock.NowMs;
            double elapsed = 0.0;
            double nextAudioTick = 1000.0 / 48000.0 * 1024.0 / 1000.0;
            double minStep = double.PositiveInfinity;
            double maxStep = 0.0;
            double totalStep = 0.0;
            for (int i = 0; i < 1200; i++)
            {
                elapsed += 1000.0 / 120.0;
                while (nextAudioTick * 1000.0 <= elapsed)
                {
                    dsp += 1024.0 / 48000.0;
                    nextAudioTick += 1024.0 / 48000.0;
                }
                clock.Advance(1000.0 / 120.0);
                double now = clock.NowMs;
                double step = now - previous;
                minStep = Math.Min(minStep, step);
                maxStep = Math.Max(maxStep, step);
                totalStep += step;
                previous = now;
            }
            bool continuous = minStep > 5.5 && maxStep < 12.0
                && Math.Abs(totalStep / 1200.0 - 1000.0 / 120.0) < 0.05;

            dsp = 10.0;
            var manual = new App.AudioClock(() => dsp) { AudioDriven = false };
            manual.Start(0);
            manual.Advance(10.0);
            manual.Advance(10.0);
            bool fallback = Math.Abs(manual.NowMs - 20.0) < 0.001;

            bool ok = continuous && fallback;
            sb.AppendLine($"AUDIO CLOCK smooth={continuous} "
                + $"step={minStep:F3}..{maxStep:F3} manual={fallback}");
            sb.AppendLine("audio clock checks failed=" + (ok ? 0 : 1));
        }

        /// <summary>
        /// Editor preview latency: the playhead is drawn at <c>NowMs - offset</c> so the judgement
        /// line, the song and the scheduled hit click meet at the same instant, and the hit-sample
        /// gain is independent of the music volume.
        /// </summary>
        static void CheckPreviewLatency(StringBuilder sb)
        {
            int fail = 0;

            // 2 x 1024 samples at 48 kHz is the default Unity Windows buffer: 42.667 ms.
            double standard = App.PreviewLatency.EstimateMs(2, 1024, 48000);
            bool standardOk = Math.Abs(standard - 42.6666666) < 1e-5;
            if (!standardOk) fail++;
            double other = App.PreviewLatency.EstimateMs(3, 512, 44100);
            bool otherOk = Math.Abs(other - 34.8299319) < 1e-4;
            if (!otherOk) fail++;
            bool guards = App.PreviewLatency.EstimateMs(0, 1024, 48000) == 0
                && App.PreviewLatency.EstimateMs(2, 0, 48000) == 0
                && App.PreviewLatency.EstimateMs(2, 1024, 0) == 0
                && App.PreviewLatency.EstimateMs(-1, 1024, 48000) == 0;
            if (!guards) fail++;
            sb.AppendLine($"PREVIEW LATENCY estimate default={standard:F3} other={other:F3} guards={guards} -> "
                          + (standardOk && otherOk && guards ? "ok" : "FAIL"));

            bool clampOk = Math.Abs(App.PreviewLatency.Clamp(-5) - 0) < 1e-9
                && Math.Abs(App.PreviewLatency.Clamp(1e6) - App.PreviewLatency.MaxOffsetMs) < 1e-9
                && Math.Abs(App.PreviewLatency.Clamp(double.NaN)) < 1e-9
                && Math.Abs(App.PreviewLatency.Clamp(42.5) - 42.5) < 1e-9;
            if (!clampOk) fail++;
            sb.AppendLine($"PREVIEW LATENCY clamp negative=0 huge={App.PreviewLatency.Clamp(1e6):F0} "
                          + $"nan={App.PreviewLatency.Clamp(double.NaN):F0} -> " + (clampOk ? "ok" : "FAIL"));

            // A note whose chart time equals the audio position is drawn on the line only after the
            // compensation, and the compensation is exactly undone by advancing the audio clock.
            double playhead = App.PreviewLatency.PlayheadMs(1000.0, 42.6666666);
            double landing = App.PreviewLatency.PlayheadMs(1000.0 + 42.6666666, 42.6666666);
            bool playheadOk = Math.Abs(playhead - 957.3333334) < 1e-5
                && Math.Abs(landing - 1000.0) < 1e-6
                && Math.Abs(App.PreviewLatency.PlayheadMs(1000.0, -20) - 1000.0) < 1e-9;
            if (!playheadOk) fail++;
            sb.AppendLine($"PREVIEW LATENCY playhead={playhead:F3} note-at-line={landing:F3} -> "
                          + (playheadOk ? "ok" : "FAIL"));

            // Starting playback continues from the drawn playhead instead of snapping back by the
            // offset: the clip starts one offset further in, clamped to the end of the track.
            double startAt = App.PreviewLatency.StartPositionMs(1000.0, 133.0, 200000.0);
            bool startOk = Math.Abs(startAt - 1133.0) < 1e-9
                && Math.Abs(App.PreviewLatency.PlayheadMs(startAt, 133.0) - 1000.0) < 1e-9
                && Math.Abs(App.PreviewLatency.StartPositionMs(-500.0, 133.0, 200000.0) + 367.0) < 1e-9
                && Math.Abs(App.PreviewLatency.StartPositionMs(199900.0, 133.0, 200000.0) - 200000.0) < 1e-9
                && Math.Abs(App.PreviewLatency.StartPositionMs(0.0, 0.0, 200000.0)) < 1e-9;
            if (!startOk) fail++;
            sb.AppendLine($"PREVIEW LATENCY start={startAt:F3} shown={App.PreviewLatency.PlayheadMs(startAt, 133):F3} -> "
                          + (startOk ? "ok" : "FAIL"));

            // Seed: calibrated offsets win; otherwise the buffer estimate; negatives land on 0.
            double seededEstimate = App.PreviewLatency.SeedOffsetMs(0, 0, standard);
            double seededCalibrated = App.PreviewLatency.SeedOffsetMs(30, 12, standard);
            double seededNegative = App.PreviewLatency.SeedOffsetMs(20, -60, 40);
            bool seedOk = Math.Abs(seededEstimate - standard) < 1e-6
                && Math.Abs(seededCalibrated - 42) < 1e-6
                && Math.Abs(seededNegative) < 1e-9;
            if (!seedOk) fail++;
            sb.AppendLine($"PREVIEW LATENCY seed unset={seededEstimate:F3} calibrated={seededCalibrated:F0} "
                          + $"negative={seededNegative:F0} -> " + (seedOk ? "ok" : "FAIL"));

            // With the same calibration the editor playhead must equal gameplay's render clock.
            var fake = new FakeClock { NowMs = 1000 };
            var app = new App.AppController(ChartLibrary.DefaultRoot, fake)
            {
                TimingOffsetMs = 114,
                VisualOffsetMs = 19,
            };
            double preview = App.PreviewLatency.PlayheadMs(fake.NowMs, 133);
            bool matches = Math.Abs(preview - app.VisualTimeMs) < 1e-6;
            if (!matches) fail++;
            sb.AppendLine($"PREVIEW LATENCY matches gameplay editor={preview:F3} play={app.VisualTimeMs:F3} -> "
                          + (matches ? "ok" : "FAIL"));

            // Hit sample gain is its own slider, not a fraction of the music volume.
            bool volumeOk = App.PreviewLatency.VoiceVolume(-5) == 0f
                && App.PreviewLatency.VoiceVolume(0) == 0f
                && Math.Abs(App.PreviewLatency.VoiceVolume(50) - .5f) < 1e-6
                && App.PreviewLatency.VoiceVolume(100) == 1f
                && App.PreviewLatency.VoiceVolume(250) == 1f;
            if (!volumeOk) fail++;
            sb.AppendLine($"PREVIEW LATENCY hit volume 0/50/100/250="
                          + $"{App.PreviewLatency.VoiceVolume(0):F2}/{App.PreviewLatency.VoiceVolume(50):F2}"
                          + $"/{App.PreviewLatency.VoiceVolume(100):F2}/{App.PreviewLatency.VoiceVolume(250):F2} -> "
                          + (volumeOk ? "ok" : "FAIL"));

            // Settings round-trip: 100% + unseeded (-1) are the defaults, and Clamp keeps them legal.
            var settings = new App.AppSettings();
            bool defaultsOk = settings.HitSoundVolume == 100 && settings.EditorPreviewOffsetMs < 0;
            settings.HitSoundVolume = 400;
            settings.EditorPreviewOffsetMs = 9999;
            settings.Clamp();
            bool clampedOk = settings.HitSoundVolume == 100
                && Math.Abs(settings.EditorPreviewOffsetMs - App.PreviewLatency.MaxOffsetMs) < 1e-9;
            if (!defaultsOk || !clampedOk) fail++;
            sb.AppendLine($"PREVIEW LATENCY settings defaults={defaultsOk} clamped={clampedOk} "
                          + $"hit={settings.HitSoundVolume} offset={settings.EditorPreviewOffsetMs:F0} -> "
                          + (defaultsOk && clampedOk ? "ok" : "FAIL"));

            sb.AppendLine("preview latency checks failed=" + fail);
        }

        static void CheckVsmJacketCompatibility(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcVsmJacket_" + Guid.NewGuid().ToString("N"));
            string songDir = Path.Combine(root, "JacketCase");
            Directory.CreateDirectory(songDir);
            try
            {
                File.WriteAllText(Path.Combine(songDir, "jacket.png"), "default");
                File.WriteAllText(Path.Combine(songDir, "jacket[1.png"), "one");
                File.WriteAllText(Path.Combine(songDir, "jacket[2.jpg"), "two");
                File.WriteAllText(Path.Combine(songDir, "FINALE_cgmk_config.json"),
                    "{\"JACKET_MANAGE_MODE\":\"custom\"}");

                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
                chart.Events.Add(new VscEvent { Ms = 1000, Type = 3, Bpm = 240 });
                var vsm = VsmTimeline.Parse(
                    "!obj:obj_custom_gimmick\n" +
                    "!proxies:0\n" +
                    "0,0,linear,0,0,custom_jacket,-1\n" +
                    "2,4,linear,0,2,custom_jacket,-1\n" +
                    "4,0,linear,_,_,particle_alpha,-1\n" +
                    "8,0,linear,-1,-1,custom_jacket,-1\n",
                    chart, 120);
                bool timingOk = Math.Abs(vsm.TimeAtBeat(0)) < 0.001
                                && Math.Abs(vsm.TimeAtBeat(2) - 1000) < 0.001
                                && Math.Abs(vsm.TimeAtBeat(4) - 1500) < 0.001;
                bool easingOk = Math.Abs(vsm.ValueAt("custom_jacket", 1000, -1)) < 0.001
                                && Math.Abs(vsm.ValueAt("custom_jacket", 1500, -1) - 1) < 0.001
                                && Math.Abs(vsm.ValueAt("custom_jacket", 2000, -1) - 2) < 0.001
                                && Math.Abs(vsm.ValueAt("particle_alpha", 2000, -1) - 1) < 0.001;
                if (!timingOk || !easingOk) fail++;

                var song = new SongEntry
                {
                    Root = root,
                    FolderRel = "JacketCase",
                    JacketPath = Path.Combine(songDir, "jacket.png"),
                    Difficulties = { "FINALE" },
                };
                var jackets = BackgroundJacketCatalog.Load(song, "FINALE");
                var atStart = jackets.Resolve(vsm, 0);
                var atOne = jackets.Resolve(vsm, 1500);
                var atTwo = jackets.Resolve(vsm, 2000);
                var atNegative = jackets.Resolve(vsm, 2500);
                bool catalogOk = jackets.Mode == "custom" && jackets.CustomArrayLength == 3
                                 && atStart.Kind == BackgroundJacketKind.Default
                                 && atOne.Kind == BackgroundJacketKind.Custom && atOne.Id == 1
                                 && atTwo.Kind == BackgroundJacketKind.Custom && atTwo.Id == 2
                                 && atNegative.Kind == BackgroundJacketKind.Custom && atNegative.Id == 2;
                var jacketPaths = new List<string>(jackets.JacketPaths);
                bool pathsOk = jacketPaths.Count == 3
                    && jacketPaths[0].EndsWith("jacket.png", StringComparison.OrdinalIgnoreCase)
                    && jacketPaths[1].EndsWith("jacket[1.png", StringComparison.OrdinalIgnoreCase)
                    && jacketPaths[2].EndsWith("jacket[2.jpg", StringComparison.OrdinalIgnoreCase);
                if (!catalogOk || !pathsOk) fail++;

                File.Delete(Path.Combine(songDir, "FINALE_cgmk_config.json"));
                var plauditeCatalog = BackgroundJacketCatalog.Load(song, "FINALE");
                var plauditeDefault = plauditeCatalog.Resolve(null, 0);
                var transparent = VsmTimeline.Parse("0,0,linear,0,0,plaudite_jacket,-1\n", chart, 120);
                var transparentChoice = plauditeCatalog.Resolve(transparent, 0);
                bool plauditeOk = plauditeCatalog.Mode == "plaudite"
                                  && plauditeDefault.Kind == BackgroundJacketKind.Default
                                  && plauditeDefault.Id == 11
                                  && transparentChoice.Kind == BackgroundJacketKind.Builtin
                                  && transparentChoice.Builtin == "transparent";
                if (!plauditeOk) fail++;

                sb.AppendLine($"VSM/JACKET timing={timingOk} easing={easingOk} custom={catalogOk} paths={pathsOk} plaudite={plauditeOk} "
                              + $"values={vsm.ValueAt("custom_jacket", 1000, -1):0.###}/"
                              + $"{vsm.ValueAt("custom_jacket", 1500, -1):0.###}/"
                              + $"{vsm.ValueAt("custom_jacket", 2000, -1):0.###}/"
                              + $"{vsm.ValueAt("custom_jacket", 2500, -1):0.###} "
                              + $"alpha={vsm.ValueAt("particle_alpha", 2000, -1):0.###} "
                              + $"choices={atStart.Kind}:{atStart.Id}/{atOne.Kind}:{atOne.Id}/"
                              + $"{atTwo.Kind}:{atTwo.Id}/{atNegative.Kind}:{atNegative.Id}");
                sb.AppendLine("vsm jacket checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static void CheckVsmModComments(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "!proxies:2\n"
                + "0,0,linear,_,2,  !changeskin  ,-1\n"
                + "0,0,linear,_,_,!sg_endblip,-1\n"
                + "1,0,linear,_,1,changeskin,-1\n"
                + "1,0,linear,_,_,sg_endblip,-1\n"
                + "2,0,linear,_,3,!!changeskin,-1\n"
                + "2,0,linear,_,_,!sg_endblip_destroy,-1\n"
                + "3,0,linear,_,_,sg_endblip_destroy,-1\n"
                + "4,invalid,linear,_,_,!sg_endblip,-1\n"
                + "mpf\n"
                + "0,1,!script\n", chart, 120);

            bool directives = timeline.ObjectName == "obj_custom_gimmick" && timeline.ProxyCount == 2;
            bool modEvents = timeline.Events.Count == 3 && timeline.Warnings.Count == 0;
            bool mpf = timeline.PerFrameEvents.Count == 1 && timeline.PerFrameEvents[0].Name == "!script";

            var skin = new View.NoteSkinView();
            skin.Sample(timeline, 0, true);
            bool skinChange = skin.Skin == 0;
            skin.Sample(timeline, 500, true);
            skinChange &= skin.Skin == 1;
            skin.Sample(timeline, 1000, true);
            skinChange &= skin.Skin == 1;

            bool endBlip = !Play.GimmickEndBlip.TrySample(timeline, 0, out _)
                && Play.GimmickEndBlip.TrySample(timeline, 500, out float initial) && initial == 10f
                && Play.GimmickEndBlip.TrySample(timeline, 1000, out float middle) && middle == 0.3125f
                && !Play.GimmickEndBlip.TrySample(timeline, 1500, out _);

            sb.AppendLine($"VSM mod comments directives={directives} mod-events={modEvents} "
                + $"mpf={mpf} skin-change={skinChange} end-blip={endBlip}");
            sb.AppendLine("vsm mod comment checks failed="
                + (directives && modEvents && mpf && skinChange && endBlip ? 0 : 1));
        }

        static void CheckVscTimingGroups(StringBuilder sb)
        {
            var chart = VscParser.Parse(
                "// timinggroup grammar\n"
                + "0,3,0,b:120\n"
                + "500,0,0\n"
                + "timinggroup(speed=1.5, density=240){\n"
                + "  1000,0,1\n"
                + "  density(1500,480)\n"
                + "  2000,2,0,2600\n"
                + "  0,3,0,b:300\n"
                + "};\n"
                + "timinggroup(noinoput,speed=-0.5){\n"
                + "  3000,0,2\n"
                + "};\n"
                + "};\n"
                + "timinggroup(speed=0){\n"
                + "  4000,0,3\n"
                + "};\n");

            bool groups = chart.Groups.Count == 4
                && chart.Groups[1].Speed == 1.5 && chart.Groups[1].DensityBpm == 240
                && chart.Groups[1].Density.Count == 1
                && chart.Groups[1].Density[0].Ms == 1500
                && chart.Groups[1].Density[0].Bpm == 480
                && chart.Groups[2].NoInput && chart.Groups[2].Speed == -0.5
                && chart.Groups[3].Speed == 1.0;

            bool events = chart.Events.Count == 6 && chart.CountOf(3) == 1
                && chart.Events[0].GroupId == 0 && chart.Events[1].GroupId == 0
                && chart.Events[2].GroupId == 1 && chart.Events[3].GroupId == 1
                && chart.Events[4].GroupId == 2 && chart.Events[5].GroupId == 3;

            string warnings = string.Join(" | ", chart.Warnings);
            bool warned = warnings.Contains("BPM changes must stay outside")
                && warnings.Contains("speed must be nonzero")
                && warnings.Contains("'}' without a timinggroup")
                && !warnings.Contains("noinput");

            var nested = VscParser.Parse("timinggroup(){\n  timinggroup(){\n");
            bool nestedOk = nested.Warnings.Exists(w => w.Contains("nested"))
                && nested.Warnings.Exists(w => w.Contains("not closed"));

            var strayDensity = VscParser.Parse("density(0,120)\n");
            bool strayOk = strayDensity.Warnings.Exists(w => w.Contains("only allowed inside"));

            var holds = VscParser.Parse(
                "0,3,0,b:120\n"
                + "timinggroup(density=240){\n"
                + "  1000,2,0,3000\n"
                + "}\n"
                + "1000,2,1,3000\n");
            var session = new Play.PlaySession();
            session.Build(holds, 120);
            var denseHold = session.LaneNotes(0).First();
            var plainHold = session.LaneNotes(1).First();
            bool density = Math.Abs(denseHold.MsPerBeat - 250) < 1e-9 && denseHold.Parts == 7
                && Math.Abs(plainHold.MsPerBeat - 500) < 1e-9 && plainHold.Parts == 3
                && denseHold.GroupId == 1 && plainHold.GroupId == 0
                && session.NoteCount == (2 + 7) + (2 + 3);

            var points = VscParser.Parse(
                "0,3,0,b:120\n"
                + "timinggroup(density=240){\n"
                + "  density(1500,480)\n"
                + "  500,2,0,2500\n"
                + "  2000,2,1,4000\n"
                + "}\n");
            var pointSession = new Play.PlaySession();
            pointSession.Build(points, 120);
            var pointEarly = pointSession.LaneNotes(0).First();
            var pointLate = pointSession.LaneNotes(1).First();
            bool pointDensity = pointEarly.Parts == 7
                && Math.Abs(pointEarly.MsPerBeat - 250) < 1e-9
                && pointLate.Parts == 14
                && Math.Abs(pointLate.MsPerBeat - 125) < 1e-9;

            var duplicatePoints = VscParser.Parse(
                "0,3,0,b:120\n"
                + "timinggroup(){\n"
                + "  density(1000,240)\n"
                + "  density(1000,480)\n"
                + "  1500,2,0,2500\n"
                + "}\n");
            var duplicateSession = new Play.PlaySession();
            duplicateSession.Build(duplicatePoints, 120);
            bool duplicateDensity =
                Math.Abs(duplicateSession.LaneNotes(0).First().MsPerBeat - 125) < 1e-9;

            var fakeChart = VscParser.Parse(
                "0,3,0,b:120\n"
                + "timinggroup(noinput){\n"
                + "  1000,0,0\n"
                + "  1500,2,1,2500\n"
                + "}\n"
                + "2000,0,2\n");
            var fakeSession = new Play.PlaySession();
            fakeSession.Build(fakeChart, 120);
            fakeSession.Update(3000, null, null);
            bool fake = fakeSession.NoteCount == 1
                && !fakeSession.LaneNotes(0).Any() && !fakeSession.LaneNotes(1).Any()
                && fakeSession.LaneNotes(2).Count() == 1
                && fakeSession.VisualLaneNotes(0).Count() == 1
                && fakeSession.VisualLaneNotes(1).Count() == 1
                && fakeSession.Miss == 1;

            var motionChart = VscParser.Parse(
                "timinggroup(speed=2){\n  0,0,0\n}\n"
                + "timinggroup(speed=-1){\n  0,0,0\n}\n");
            var snapshot = new Play.NoteMotionSnapshot();
            Play.NoteMotionSampler.SampleInto(snapshot, null, 0, 1, null, motionChart);
            bool motionOk = Math.Abs(snapshot.Y(1000, 0, 0) - (144 - 1000 * 0.1 * 1.2)) < 1e-9
                && Math.Abs(snapshot.Y(1000, 0, 1) - (144 - 1000 * 0.2 * 1.2)) < 1e-9
                && Math.Abs(snapshot.Y(1000, 0, 2) - (144 + 1000 * 0.1 * 1.2)) < 1e-9
                && snapshot.GroupCount == 3;

            bool ok = groups && events && warned && nestedOk && strayOk && density
                && pointDensity && duplicateDensity && fake && motionOk;
            sb.AppendLine($"VSC timinggroups groups={groups} events={events} warnings={warned} "
                + $"nested={nestedOk} stray={strayOk} density={density} "
                + $"points={pointDensity} duplicate={duplicateDensity} fake={fake} motion={motionOk}");
            sb.AppendLine("vsc timinggroup checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGroupScopedMods(StringBuilder sb)
        {
            var ids = VscParser.Parse(
                "timinggroup(id=5){\n  0,0,0\n}\n"
                + "timinggroup(id=2){\n  0,0,1\n}\n"
                + "timinggroup(){\n  0,0,2\n}\n"
                + "timinggroup(id=5){\n  0,0,3\n}\n");
            bool idOk = ids.Groups.Count == 5
                && ids.Groups[1].Id == 5 && ids.Groups[2].Id == 2
                && ids.Groups[3].Id == 1 && ids.Groups[4].Id == 3
                && ids.GroupOrNull(5) != null && ids.GroupOrNull(4) == null
                && ids.Warnings.Exists(w => w.Contains("already used"));

            var chart = VscParser.Parse("timinggroup(id=3, speed=1.5){\n  0,0,0\n}\n");
            var vsm = VsmTimeline.Parse(
                "0,0,linear,40,40,xoffsetgroup3,-1\n"
                + "0,0,linear,30,30,yoffsetgroup3,-1\n"
                + "0,0,linear,0.5,0.5,notealpgroup3,-1\n"
                + "0,0,linear,15,15,noterotgroup3,-1\n", chart, 120, 1);
            var snap = new Play.NoteMotionSnapshot();
            Play.NoteMotionSampler.SampleInto(snap, vsm, 0, 1, null, chart);
            bool offsets = Math.Abs(snap.X(0, 0, 3) - 40) < 1e-9
                && Math.Abs(snap.Y(1000, 0, 3)
                    - (144 - (1000 - 30) * 0.1 * 1.2 * 1.5)) < 1e-9;
            bool style = Math.Abs(snap.Alpha(0, 3) - 0.5) < 1e-9
                && Math.Abs(snap.Rotation(3) - 15) < 1e-9;

            var fast = VsmTimeline.Parse(
                "0,0,linear,2,2,scrollspeedgroup3,-1\n"
                + "0,0,linear,1.2,1.2,velocitygroup3,-1\n", chart, 120, 1);
            var fastSnap = new Play.NoteMotionSnapshot();
            Play.NoteMotionSampler.SampleInto(fastSnap, fast, 0, 1, null, chart);
            bool scroll = Math.Abs(fastSnap.ScrollForLane(0, 3) - 1.2 * 1.5 * 2 * 1.2) < 1e-9;

            var missing = VsmTimeline.Parse("0,0,linear,0,0,xoffsetgroup9,-1\n", chart, 120, 1);
            bool missingWarn = missing.Warnings.Exists(w => w.Contains("missing timinggroup 9"));
            var laneScoped = VsmTimeline.Parse("0,0,linear,0,0,boost_timeind0group3,-1\n", chart, 120, 1);
            bool unsupportedWarn = laneScoped.Warnings.Exists(w => w.Contains("not a group-scoped mod"));

            var laneChart = VscParser.Parse("timinggroup(id=4, speed=1.5){\n  0,0,0\n}\n");
            var laneVsm = VsmTimeline.Parse(
                "0,0,linear,40,40,xoffsetgroup4,-1\n"
                + "0,0,linear,30,30,yoffsetgroup4,-1\n"
                + "0,0,linear,50,50,xoffsetind1group4,-1\n"
                + "0,0,linear,20,20,yoffsetind0group4,-1\n"
                + "0,0,linear,0.5,0.5,notealpgroup4,-1\n"
                + "0,0,linear,0.25,0.25,notealpind2group4,-1\n"
                + "0,0,linear,2,2,scrollind0group4,-1\n", laneChart, 120, 1);
            var laneSnap = new Play.NoteMotionSnapshot();
            Play.NoteMotionSampler.SampleInto(laneSnap, laneVsm, 0, 1, null, laneChart);
            bool laneOffsets = Math.Abs(laneSnap.X(0, 0, 4) - 40) < 1e-9
                && Math.Abs(laneSnap.X(0, 1, 4) - 90) < 1e-9
                && Math.Abs(laneSnap.Y(1000, 0, 4) - (144 - 950 * 0.1 * 3.6)) < 1e-9
                && Math.Abs(laneSnap.Y(1000, 1, 4) - (144 - 970 * 0.1 * 1.8)) < 1e-9;
            bool laneStyle = Math.Abs(laneSnap.Alpha(0, 4) - 0.5) < 1e-9
                && Math.Abs(laneSnap.Alpha(2, 4) - 0.125) < 1e-9
                && Math.Abs(laneSnap.ScrollForLane(0, 4) - 1.2 * 1.5 * 2) < 1e-9
                && Math.Abs(laneSnap.ScrollForLane(1, 4) - 1.2 * 1.5) < 1e-9;

            bool ok = idOk && offsets && style && scroll && missingWarn && unsupportedWarn
                && laneOffsets && laneStyle;
            sb.AppendLine($"GROUP MODS ids={idOk} offsets={offsets} style={style} "
                + $"scroll={scroll} missing={missingWarn} unsupported={unsupportedWarn} "
                + $"lane-offsets={laneOffsets} lane-style={laneStyle}");
            sb.AppendLine("group mod checks failed=" + (ok ? 0 : 1));
        }

        static void CheckVsmCorpus(StringBuilder sb)
        {
            int files = 0, events = 0, failures = 0;
            foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
            {
                double bpm = ParseBpm(song.BpmDisplay) * 2.0;
                foreach (string difficulty in song.Difficulties)
                {
                    string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                    string vsmPath = Path.ChangeExtension(vscPath, ".vsm");
                    if (!File.Exists(vsmPath)) continue;
                    try
                    {
                        var chart = VscParser.ParseFile(vscPath);
                        var vsm = VsmTimeline.Load(vsmPath, chart, bpm > 1 ? bpm : 240);
                        files++;
                        events += vsm.Events.Count;
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        sb.AppendLine("VSM ERROR " + song.FolderRel + "/" + difficulty + ": " + ex.Message);
                    }
                }
            }
            sb.AppendLine($"VSM CORPUS files={files} events={events} failures={failures}");
            sb.AppendLine("vsm corpus checks failed=" + failures);
        }

        static bool IsTargetNoteMotionMod(string name)
        {
            if (name == "scrollspeed" || name == "velocity" || name == "yoffset" ||
                name == "wave" || name == "driven" || name == "boost_time" ||
                name == "boost_distance" || name == "xoffset" || name == "beat" ||
                name == "noterot" || name == "notealp" || name == "freeze" ||
                name == "drawuntil")
                return true;
            for (int lane = 0; lane < 7; lane++)
            {
                if (name == "scrollind" + lane || name == "yoffsetind" + lane ||
                    name == "boost_timeind" + lane || name == "boost_distanceind" + lane ||
                    name == "xoffsetind" + lane || name == "notealpind" + lane)
                    return true;
            }
            return false;
        }

        static void CheckNoteMotionCorpus(StringBuilder sb)
        {
            int files = 0, rows = 0, samples = 0, failures = 0;
            foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
            {
                double initialBpm = ParseBpm(song.BpmDisplay) * 2.0;
                foreach (string difficulty in song.Difficulties)
                {
                    string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                    string vsmPath = System.IO.Path.ChangeExtension(vscPath, ".vsm");
                    if (!File.Exists(vsmPath)) continue;

                    var chart = VscParser.ParseFile(vscPath);
                    var vsm = VsmTimeline.Load(vsmPath, chart, initialBpm > 1 ? initialBpm : 240);
                    var targetEvents = vsm.Events.FindAll(e => e.Proxy == -1 && IsTargetNoteMotionMod(e.Name));
                    if (targetEvents.Count == 0) continue;
                    files++;
                    rows += targetEvents.Count;

                    var times = new List<double>();
                    foreach (var e in chart.Events)
                    {
                        if (e.Type == 3) times.Add(e.Ms);
                    }
                    foreach (var e in targetEvents)
                    {
                        times.Add(e.StartMs);
                        if (e.DurationMs > 0)
                        {
                            times.Add(e.StartMs + e.DurationMs * 0.5);
                            times.Add(e.StartMs + e.DurationMs);
                        }
                    }
                    double first = chart.Events.Count == 0 ? 0 : chart.Events.Min(e => e.Ms);
                    double last = chart.Events.Count == 0 ? 0 : chart.Events.Max(e =>
                        e.Type == 2 ? Math.Max(e.Ms, e.End) : e.Ms);
                    for (double t = first; t <= last; t += 100.0) times.Add(t);

                    foreach (double time in times)
                    {
                        var snap = Play.NoteMotionSampler.Sample(vsm, time, 1);
                        bool ok = double.IsFinite(snap.Beat)
                                  && double.IsFinite(snap.Bpm)
                                  && double.IsFinite(snap.ScrollSpeed)
                                  && double.IsFinite(snap.Velocity)
                                  && double.IsFinite(snap.Driven)
                                  && double.IsFinite(snap.Wave)
                                  && double.IsFinite(snap.JudgementLineY);
                        for (int lane = 0; lane < 7; lane++)
                        {
                            ok &= double.IsFinite(snap.LaneScroll(lane))
                                  && double.IsFinite(snap.LaneYOffset(lane))
                                  && double.IsFinite(snap.Y(500, lane));
                            double cutoff = snap.FutureDistance(lane);
                            ok &= !double.IsNaN(cutoff) && cutoff >= 0;
                        }
                        if (!ok)
                        {
                            failures++;
                            if (failures <= 8)
                                sb.AppendLine($"NOTE MOTION ERROR {song.FolderRel}/{difficulty} at {time:F3}ms");
                        }
                        samples++;
                    }
                }
            }
            sb.AppendLine($"NOTE MOTION CORPUS files={files} source-events={rows} samples={samples} failures={failures}");
            sb.AppendLine("note motion corpus checks failed=" + failures);
        }

        static void CheckVspCatalogAndImages(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcVsp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                WritePngHeader(Path.Combine(root, "a.png"), 40, 20);
                WritePngHeader(Path.Combine(root, "c.png"), 20, 20);
                WritePngHeader(Path.Combine(root, "strip.png"), 160, 40);

                var sizes = new Dictionary<string, VspImageSize>(StringComparer.OrdinalIgnoreCase)
                {
                    [Path.Combine(root, "a.png")] = new VspImageSize(40, 20),
                    [Path.Combine(root, "c.png")] = new VspImageSize(20, 20),
                    [Path.Combine(root, "strip.png")] = new VspImageSize(160, 40),
                };
                VspImageSize Size(string path) => sizes[path];

                const string vspText =
                    "#Layer\r\n" +
                    "back,10\r\n" +
                    "front,5\r\n" +
                    "#Image\r\n" +
                    "back:\r\n" +
                    "static,a,a.png,1,20,30,2\r\n" +
                    "static,b,a.png,2\r\n" +
                    "static,d,a.png,3\r\n" +
                    "front:\r\n" +
                    "static,c,c.png,1\r\n" +
                    "animated,anim,strip.png,3,4,100,50,3\r\n";
                var catalog = VspCatalog.Parse(vspText, Path.Combine(root, "ENCORE.vsp"), root, Size);
                bool schemaOk = catalog.Images.Count == 5
                                && catalog.Images[0].Id == "c"
                                && catalog.Images[1].Id == "anim"
                                && catalog.Images[2].Id == "a"
                                && catalog.Images[3].Id == "b"
                                && catalog.Images[4].Id == "d"
                                && catalog.Find("a").Width == 20
                                && catalog.Find("a").Height == 30
                                && catalog.Find("a").Lane == 2
                                && catalog.Find("anim").Frames == 4
                                && catalog.Find("anim").FramePixelWidth == 40
                                && catalog.Find("anim").AssetPixelHeight == 40;
                if (!schemaOk) { fail++; sb.AppendLine("VSP schema/sort ordering failed"); }

                bool defaultsOk = VspCatalog.Default("imgx") == 160
                                  && VspCatalog.Default("imgy") == 90
                                  && VspCatalog.Default("imgxtime") == VsmTimeline.OriginalFrom
                                  && VspCatalog.Default("imgscalex") == 1
                                  && VspCatalog.Default("imgcolrgb") == 16777215
                                  && VspCatalog.Default("imgalp") == 1;
                if (!defaultsOk) { fail++; sb.AppendLine("VSP defaults failed"); }

                var chart = new VscChart();
                chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
                var timeline = VsmTimeline.Parse(
                    "0,0,linear,10,10,imgx_a,-1\n" +
                    "0,0,linear,20,20,imgy_a,-1\n" +
                    "0,0,linear,30,30,imgrot_a,-1\n" +
                    "0,0,linear,2,2,imgscalex_a,-1\n" +
                    "0,0,linear,0.5,0.5,imgscaley_a,-1\n" +
                    "0,0,linear,0x00FF00,0x00FF00,imgcolrgb_a,-1\n" +
                    "0,0,linear,100,100,imgxtime_a,-1\n" +
                    "0,0,linear,200,200,imgytime_a,-1\n" +
                    "0,0,linear,100,100,imgscaleytime_a,-1\n" +
                    "0,2,linear,_,200,imgx_c,-1\n" +
                    "0,2,linear,_,_,imgalp_c,-1\n" +
                    "0,2,linear,_,2,imgscalex_c,-1\n" +
                    "0,0,linear,0,0,imgalp_d,-1\n" +
                    "0,0,linear,5.5,5.5,imgidx_anim,-1\n", chart, 120);
                var noteMotion = Play.NoteMotionSampler.Sample(timeline, 0, 1);
                var images = Play.ImageMotionSampler.Sample(timeline, catalog, noteMotion, 0);
                Play.ImageMotionSnapshot Find(string id) => images.FirstOrDefault(x => x.Image.Id == id);
                var a = Find("a");
                var b = Find("b");
                var c = Find("c");
                var anim = Find("anim");
                var d = Find("d");
                double expectedX = 10 + noteMotion.X(100, 2);
                double expectedY = 20 + noteMotion.Y(200, 2);
                double expectedTimeScale = noteMotion.Y(100, 2) - noteMotion.Y(0, 2) / 30.0;
                bool motionOk = a != null && b != null && c != null && anim != null && d == null
                                && Math.Abs(a.X - expectedX) < 1e-6
                                && Math.Abs(a.Y - expectedY) < 1e-6
                                && Math.Abs(a.Width - 40) < 1e-6
                                && Math.Abs(a.Height - 15 * expectedTimeScale) < 1e-6
                                && a.Rotation == 30 && a.Red == 0 && a.Green == 255 && a.Blue == 0
                                && Math.Abs(b.X - (160 + noteMotion.X(100, 0))) < 1e-6
                                && Math.Abs(b.Y - (90 + noteMotion.Y(200, 0))) < 1e-6
                                && Math.Abs(c.X - 160) < 1e-6 && Math.Abs(c.Y - 90) < 1e-6
                                && anim.FrameIndex == 2;
                if (!motionOk) { fail++; sb.AppendLine("ImageMotion values/layer scope/frame failed"); }

                var middleMotion = Play.NoteMotionSampler.Sample(timeline, 500, 1);
                var middleRows = Play.ImageMotionSampler.Sample(timeline, catalog, middleMotion, 500);
                var cMiddle = middleRows.FirstOrDefault(x => x.Image.Id == "c");
                bool imageSentinelDefaultsOk = cMiddle != null
                    && Math.Abs(cMiddle.X - 180.0) < 1e-6
                    && Math.Abs(cMiddle.Width - 30.0) < 1e-6
                    && Math.Abs(cMiddle.Alpha - 1.0) < 1e-9;
                if (!imageSentinelDefaultsOk)
                {
                    fail++;
                    sb.AppendLine("ImageMotion '_' first-event defaults failed");
                }

                // imgskewx is implemented, so a declared image's skew track is silent; only an
                // undeclared image id is reported.
                int warningsBefore = catalog.CompatibilityWarnings.Count;
                catalog.AddTimelineDiagnostics(VsmTimeline.Parse(
                    "0,0,linear,0,0,imgskewx_a,-1\n" +
                    "0,0,linear,0,0,imgx_missing,-1\n", chart, 120));
                var freshWarnings = catalog.CompatibilityWarnings.Skip(warningsBefore).ToList();
                bool diagnosticsOk = !freshWarnings.Any(w => w.Contains("imgskewx"))
                                     && freshWarnings.Any(w => w.Contains("missing"));
                if (!diagnosticsOk)
                {
                    fail++;
                    sb.AppendLine("VSP compatibility diagnostics failed");
                }

                string localPath = Path.Combine(root, "ENCORE.vsp");
                File.WriteAllText(localPath, "#Layer\nfront,5\n#Image\nfront:\nstatic,c,c.png,1\n");
                File.WriteAllText(Path.Combine(root, "ENCORE.vsc"), "");
                File.WriteAllText(Path.Combine(root, "GLOBAL.vsp"),
                    "#Layer\nfront,5\n#Image\nfront:\nstatic,a,a.png,1\n");
                var local = VspCatalog.LoadForChart(Path.Combine(root, "ENCORE.vsc"));
                File.Delete(localPath);
                var global = VspCatalog.LoadForChart(Path.Combine(root, "ENCORE.vsc"));
                bool fallbackOk = local.Find("c") != null && global.Find("a") != null;
                if (!fallbackOk) { fail++; sb.AppendLine("VSP difficulty/GLOBAL fallback failed"); }

                bool missingRejected = false;
                try
                {
                    VspCatalog.Parse("#Layer\nmain,0\n#Image\nmain:\nstatic,x,missing.png,1\n",
                        Path.Combine(root, "bad.vsp"), root, Size);
                }
                catch (InvalidDataException) { missingRejected = true; }
                if (!missingRejected) { fail++; sb.AppendLine("VSP missing asset was not rejected"); }

                bool badFramesRejected = false;
                try
                {
                    VspCatalog.Parse(
                        "#Layer\nmain,0\n#Image\nmain:\nanimated,x,strip.png,1,3\n",
                        Path.Combine(root, "bad.vsp"), root, Size);
                }
                catch (InvalidDataException) { badFramesRejected = true; }
                if (!badFramesRejected) { fail++; sb.AppendLine("VSP strip divisibility was not checked"); }

                sb.AppendLine($"VSP images schema={schemaOk} defaults={defaultsOk} "
                              + $"motion={motionOk} sentinels={imageSentinelDefaultsOk} "
                              + $"diagnostics={diagnosticsOk} fallback={fallbackOk}");
                sb.AppendLine("vsp image checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        static bool IsTargetImageMod(string name)
            => VspCatalog.TryImageMod(name, out _, out _);

        static void WritePngHeader(string path, int width, int height)
        {
            var bytes = new byte[24];
            bytes[0] = 0x89;
            bytes[1] = 0x50;
            bytes[2] = 0x4e;
            bytes[3] = 0x47;
            bytes[4] = 0x0d;
            bytes[5] = 0x0a;
            bytes[6] = 0x1a;
            bytes[7] = 0x0a;
            bytes[11] = 0x0d;
            bytes[12] = (byte)'I';
            bytes[13] = (byte)'H';
            bytes[14] = (byte)'D';
            bytes[15] = (byte)'R';
            bytes[16] = (byte)(width >> 24);
            bytes[17] = (byte)(width >> 16);
            bytes[18] = (byte)(width >> 8);
            bytes[19] = (byte)width;
            bytes[20] = (byte)(height >> 24);
            bytes[21] = (byte)(height >> 16);
            bytes[22] = (byte)(height >> 8);
            bytes[23] = (byte)height;
            File.WriteAllBytes(path, bytes);
        }

        static void CheckVspCorpus(StringBuilder sb)
        {
            int files = 0, images = 0, rows = 0, samples = 0, failures = 0;
            foreach (var song in ChartLibrary.Scan(ChartLibrary.DefaultRoot))
            {
                double initialBpm = ParseBpm(song.BpmDisplay) * 2.0;
                foreach (string difficulty in song.Difficulties)
                {
                    string vscPath = ChartLibrary.DifficultyPath(song, difficulty);
                    try
                    {
                        var catalog = VspCatalog.LoadForChart(vscPath);
                        if (catalog.Images.Count == 0) continue;
                        var chart = VscParser.ParseFile(vscPath);
                        string vsmPath = Path.ChangeExtension(vscPath, ".vsm");
                        var vsm = VsmTimeline.Load(vsmPath, chart, initialBpm > 1 ? initialBpm : 240);
                        var targetEvents = vsm.Events.FindAll(e => e.Proxy == -1 && IsTargetImageMod(e.Name));
                        catalog.AddTimelineDiagnostics(vsm);
                        files++;
                        images += catalog.Images.Count;
                        rows += targetEvents.Count;

                        var times = new List<double>();
                        foreach (var e in chart.Events)
                            if (e.Type == 3) times.Add(e.Ms);
                        foreach (var e in targetEvents)
                        {
                            times.Add(e.StartMs);
                            if (e.DurationMs > 0)
                            {
                                times.Add(e.StartMs + e.DurationMs * 0.5);
                                times.Add(e.StartMs + e.DurationMs);
                            }
                        }
                        double first = chart.Events.Count == 0 ? 0 : chart.Events.Min(e => e.Ms);
                        double last = chart.Events.Count == 0 ? 0 : chart.Events.Max(e =>
                            e.Type == 2 ? Math.Max(e.Ms, e.End) : e.Ms);
                        for (double t = first; t <= last; t += 100.0) times.Add(t);
                        foreach (double time in times)
                        {
                            var note = Play.NoteMotionSampler.Sample(vsm, time, 1);
                            var imageRows = Play.ImageMotionSampler.Sample(vsm, catalog, note, time);
                            for (int i = 0; i < imageRows.Count; i++)
                            {
                                var row = imageRows[i];
                                bool ok = double.IsFinite(row.X) && double.IsFinite(row.Y)
                                    && double.IsFinite(row.Width) && double.IsFinite(row.Height)
                                    && double.IsFinite(row.Rotation) && double.IsFinite(row.Alpha);
                                if (!ok)
                                {
                                    failures++;
                                    if (failures <= 8) sb.AppendLine(
                                        $"VSP ERROR {song.FolderRel}/{difficulty} {row.Image.Id} at {time:F3}ms");
                                }
                            }
                            samples++;
                        }
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        if (failures <= 8)
                            sb.AppendLine($"VSP CORPUS ERROR {song.FolderRel}/{difficulty}: {ex.Message}");
                    }
                }
            }
            sb.AppendLine($"VSP CORPUS files={files} images={images} source-events={rows} samples={samples} failures={failures}");
            sb.AppendLine("vsp corpus checks failed=" + failures);
        }

        static void CheckChartReloadAndLibrary(StringBuilder sb)
        {
            string root = Path.Combine(Path.GetTempPath(), "IcReloadTest_" + Guid.NewGuid().ToString("N"));
            string switchedRoot = Path.Combine(Path.GetTempPath(), "IcLibrarySwitch_" + Guid.NewGuid().ToString("N"));
            string songDir = Path.Combine(root, "ReloadCase");
            Directory.CreateDirectory(songDir);
            string switchedSongDir = Path.Combine(switchedRoot, "PortableCase");
            Directory.CreateDirectory(switchedSongDir);
            File.WriteAllText(Path.Combine(songDir, "info.json"),
                "{\"name\":\"Before\",\"artist\":\"Tester\",\"bpm_display\":\"120\"}");
            File.WriteAllText(Path.Combine(songDir, "ENCORE.vsc"), "0.00,0,0\n");
            File.WriteAllText(Path.Combine(switchedSongDir, "info.json"),
                "{\"name\":\"Portable\",\"artist\":\"Tester\",\"bpm_display\":\"180\"}");
            File.WriteAllText(Path.Combine(switchedSongDir, "FINALE.vsc"), "0.00,0,0\n");

            int fail = 0;
            try
            {
                var app = new App.AppController(root) { Autoplay = true };
                app.Boot("ReloadCase", "ENCORE");
                if (!app.StartPlay()) throw new InvalidOperationException("initial StartPlay failed");
                var oldSession = app.Session;
                var oldChart = app.Chart;
                app.TogglePause();

                File.Delete(Path.Combine(songDir, "ENCORE.vsc"));
                bool failedAsExpected = !app.ReloadCurrentChart();
                if (!failedAsExpected || !ReferenceEquals(app.Session, oldSession)
                    || !ReferenceEquals(app.Chart, oldChart) || app.IsRunning
                    || string.IsNullOrEmpty(app.LastError))
                {
                    fail++;
                    sb.AppendLine("RELOAD invalid chart: old session/state was not preserved");
                }

                File.WriteAllText(Path.Combine(songDir, "ENCORE.vsc"), "0.00,0,0\n1000.00,0,1\n");
                bool reloaded = app.ReloadCurrentChart();
                if (!reloaded || ReferenceEquals(app.Session, oldSession)
                    || app.Session.NoteCount != 2 || app.Session.Score > 0.01 || !app.IsRunning)
                {
                    fail++;
                    sb.AppendLine("RELOAD updated chart: new session was not built");
                }

                File.WriteAllText(Path.Combine(songDir, "info.json"),
                    "{\"name\":\"After\",\"artist\":\"Tester\",\"bpm_display\":\"140\"}");
                File.WriteAllText(Path.Combine(songDir, "FINALE.vsc"), "0.00,0,0\n");
                app.OpenSongSelect();
                var priorSongs = app.Songs;
                bool refreshed = app.ReloadLibrary();
                if (!refreshed || ReferenceEquals(priorSongs, app.Songs) || app.CurrentSong.Title != "After"
                    || app.CurrentSong.BpmDisplay != "140"
                    || app.CurrentDifficulty != "ENCORE"
                    || app.CurrentSong.Difficulties.Count != 2)
                {
                    fail++;
                    sb.AppendLine("LIBRARY refresh did not update metadata/difficulties or preserve selection");
                }

                File.Delete(Path.Combine(songDir, "ENCORE.vsc"));
                refreshed = app.ReloadLibrary();
                if (!refreshed || app.CurrentDifficulty != "FINALE"
                    || !app.LibraryRefreshMessage.Contains("回退"))
                {
                    fail++;
                    sb.AppendLine("LIBRARY refresh did not fall back after selected difficulty was removed");
                }

                bool switched = app.ReloadLibrary(switchedRoot);
                if (!switched || app.ChartsRoot != switchedRoot || app.Songs.Count != 1
                    || app.CurrentSong.Title != "Portable" || app.CurrentDifficulty != "FINALE")
                {
                    fail++;
                    sb.AppendLine("LIBRARY refresh did not switch to a newly available portable root");
                }

                sb.AppendLine($"RELOAD transactional={fail == 0} library-refresh={refreshed}");
                sb.AppendLine("chart reload checks failed=" + fail);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
                if (Directory.Exists(switchedRoot)) Directory.Delete(switchedRoot, true);
            }
        }

        static void CheckResultEndTime(StringBuilder sb)
        {
            int fail = 0;
            double Run(double chartEndMs, double musicEndMs, out double durationMs)
            {
                string root = Path.Combine(Path.GetTempPath(), "IcEndTime_" + Guid.NewGuid().ToString("N"));
                string songDir = Path.Combine(root, "EndCase");
                Directory.CreateDirectory(songDir);
                try
                {
                    File.WriteAllText(Path.Combine(songDir, "info.json"),
                        "{\"name\":\"End Test\",\"artist\":\"Tester\",\"bpm_display\":\"120\"}");
                    File.WriteAllText(Path.Combine(songDir, "ENCORE.vsc"),
                        "0.00,0,0\n"
                        + chartEndMs.ToString("F3", CultureInfo.InvariantCulture) + ",0,1\n");
                    var app = new App.AppController(root) { Autoplay = true };
                    app.Boot("EndCase", "ENCORE");
                    if (!app.StartPlay()) throw new InvalidOperationException("StartPlay failed");
                    app.SetMusicDurationMs(musicEndMs);
                    durationMs = app.DurationMs;
                    var none = new bool[4];
                    int guard = 0;
                    while (app.State == App.AppState.Play && guard++ < 20000)
                        app.Update(5.0, none, none);
                    if (app.State != App.AppState.Results) fail++;
                    return app.NowMs;
                }
                finally
                {
                    if (Directory.Exists(root)) Directory.Delete(root, true);
                }
            }

            double musicLaterMs = Run(5000, 10000, out double musicLaterDuration);
            double chartLaterMs = Run(12000, 6000, out double chartLaterDuration);
            bool musicLaterOk = Math.Abs(musicLaterDuration - 10000) < 1e-6
                                && musicLaterMs >= 10000;
            bool chartLaterOk = Math.Abs(chartLaterDuration - 12000) < 1e-6
                                && chartLaterMs >= 12000;
            if (!musicLaterOk) fail++;
            if (!chartLaterOk) fail++;
            sb.AppendLine($"END TIME music-later={musicLaterOk}@{musicLaterMs:F0}ms "
                          + $"chart-later={chartLaterOk}@{chartLaterMs:F0}ms");
            sb.AppendLine("result end time checks failed=" + fail);
        }

        sealed class FakeClock : App.ITimeSource
        {
            public double NowMs { get; set; }
            public bool IsRunning => true;
            public double Speed { get; private set; } = 1.0;
            public void SetSpeed(double value) { Speed = value; }
            public void Start(double startMs) { NowMs = startMs; }
            public void Pause() { }
            public void Resume() { }
            public void Seek(double ms) { NowMs = ms; }
            public void Advance(double deltaMs) { NowMs += deltaMs; }
        }

        /// <summary>
        /// Integration check of the M2 flow: boot straight into a chart, let autoplay run the whole
        /// song at 100ms steps, and assert the controller reaches Results with a perfect score.
        /// </summary>
        static void CheckAppFlow(StringBuilder sb)
        {
            int fail = 0;
            try
            {
                var app = new App.AppController(ChartLibrary.DefaultRoot) { Autoplay = true };
                app.Boot("APO", "ENCORE");
                if (app.State != App.AppState.MainMenu)
                {
                    fail++;
                    sb.AppendLine("FLOW boot: expected MainMenu, got " + app.State);
                }

                app.OpenSettings();
                if (app.State != App.AppState.Settings || app.SettingsReturnState != App.AppState.MainMenu)
                {
                    fail++;
                    sb.AppendLine("FLOW: main-menu settings round trip is invalid");
                }
                app.CloseSettings();
                if (app.State != App.AppState.MainMenu)
                {
                    fail++;
                    sb.AppendLine("FLOW: settings did not return to main menu");
                }

                app.OpenSongSelect();
                if (app.State != App.AppState.SongSelect)
                {
                    fail++;
                    sb.AppendLine("FLOW: song select did not open");
                }
                app.OpenSettings();
                app.CloseSettings();
                if (app.State != App.AppState.SongSelect)
                {
                    fail++;
                    sb.AppendLine("FLOW: settings did not return to song select");
                }
                if (!app.StartPlay() || app.State != App.AppState.Play)
                {
                    fail++;
                    sb.AppendLine("FLOW: play did not start from song select");
                }

                var none = new bool[4];
                // 5ms steps ~ 200fps: autoplay must land inside the +-35ms AC window
                int guard = 0;
                double endStartedAt = double.NaN;
                while (app.State == App.AppState.Play && guard++ < 120000)
                {
                    app.Update(5.0, none, none);
                    if (double.IsNaN(endStartedAt) && app.EndStarted) endStartedAt = app.NowMs;
                }

                if (app.State != App.AppState.Results) { fail++; sb.AppendLine("FLOW: expected Results after the last note, got " + app.State); }
                // obj_trackendresult holds the playfield for ~3s before the results screen.
                double reactionLength = double.IsNaN(endStartedAt) ? -1.0 : app.NowMs - endStartedAt;
                bool reactionOk = app.EndStarted && !double.IsNaN(endStartedAt)
                                && Math.Abs(reactionLength - App.AppController.EndReactionSeconds * 1000.0) <= 10.0;
                if (!reactionOk)
                {
                    fail++;
                    sb.AppendLine("FLOW: end reaction length = " + reactionLength.ToString("F1")
                                  + "ms, expected " + (App.AppController.EndReactionSeconds * 1000.0) + "ms");
                }
                sb.AppendLine($"FLOW end started={app.EndStarted} reaction={reactionLength:F0}ms "
                              + $"state={app.State}");
                if (app.Session == null || Math.Abs(app.Session.Score - 1010000.0) > 0.5)
                {
                    fail++;
                    sb.AppendLine("FLOW: autoplay score = " + (app.Session != null ? app.Session.Score.ToString("F1") : "null"));
                }

                // restart from Results must go back into Play with a fresh session
                app.Restart();
                if (app.State != App.AppState.Play) { fail++; sb.AppendLine("FLOW: restart from Results stayed in " + app.State); }
                if (app.Session == null || app.Session.Score > 0.01) { fail++; sb.AppendLine("FLOW: restart did not reset the score"); }

                sb.AppendLine("flow checks failed=" + fail);
            }
            catch (Exception ex)
            {
                sb.AppendLine("FLOW EXCEPTION: " + ex.Message);
            }
        }

        static void CheckCaptureArguments(StringBuilder sb)
        {
            bool normalLaunch = !App.CaptureArguments.TryParse(null, null, out double normalMs)
                && normalMs < 0.0;
            bool missingPath = !App.CaptureArguments.TryParse("25000", null, out double missingMs)
                && missingMs < 0.0;
            bool invalidTime = !App.CaptureArguments.TryParse("not-a-number", "shot.png",
                out double invalidMs) && invalidMs < 0.0;
            bool requested = App.CaptureArguments.TryParse("25000.5", "shot.png",
                out double requestedMs) && Math.Abs(requestedMs - 25000.5) < 1e-6;
            bool ok = normalLaunch && missingPath && invalidTime && requested;
            sb.AppendLine($"CAPTURE ARGUMENTS normal={normalLaunch} "
                + $"missing-path={missingPath} invalid={invalidTime} requested={requested}");
            sb.AppendLine("capture argument checks failed=" + (ok ? 0 : 1));
        }

        /// <summary>
        /// Pure check of the gimmick crop rule (docs/GIMMICK.md §11.11): the default is the lane
        /// strip, writing prcl/prcr replaces both edges as-is, and a negative source width is
        /// normalized into a positive destination rectangle without reversing track orientation.
        /// </summary>
        static void CheckGimmickCrop(StringBuilder sb)
        {
            int fail = 0;

            void Expect(string name, Play.GimmickCrop c, float l, float r, float t, float b)
            {
                bool ok = Math.Abs(c.Left - l) < 0.01f && Math.Abs(c.Right - r) < 0.01f
                          && Math.Abs(c.Top - t) < 0.01f && Math.Abs(c.Bottom - b) < 0.01f;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "CROP {0}: {1} [{2:0.#},{3:0.#} - {4:0.#},{5:0.#}] expected [{6:0.#},{7:0.#} - {8:0.#},{9:0.#}]",
                    name, ok ? "ok" : "FAIL", c.Left, c.Top, c.Right, c.Bottom, l, t, r, b));
            }

            var d = Play.GimmickCrop.FromMods(Play.GimmickCrop.UnsetSentinel, Play.GimmickCrop.UnsetSentinel);
            Expect("default=lanestrip", d, 113, 208, 0, 165);
            if (d.IncludesUi) { fail++; sb.AppendLine("CROP default must not include UI"); }

            var full = Play.GimmickCrop.FromMods(320, Play.GimmickCrop.UnsetSentinel);
            Expect("prcl=320 => signed full width", full, 320, 0.35f, 0, 165);
            float fullDest = full.DestinationLeft(113f);
            bool fullSigned = Math.Abs(full.Width + 319.65f) < 0.01f
                && Math.Abs(full.SourceLeft - 0.35f) < 0.01f
                && Math.Abs(full.SourceRight - 320f) < 0.01f
                && Math.Abs(fullDest + 112.65f) < 0.01f
                && Math.Abs(fullDest + full.AbsWidth - 207f) < 0.01f;
            if (!fullSigned)
            {
                fail++;
                sb.AppendLine($"CROP signed negative width mapping={fullSigned} "
                    + $"width={full.Width:0.##} dest={fullDest:0.##}");
            }
            if (!full.IncludesUi) { fail++; sb.AppendLine("CROP prcl=320 must include UI"); }

            var left = Play.GimmickCrop.FromMods(160, Play.GimmickCrop.UnsetSentinel);
            Expect("prcl=160 => signed 160..0.35", left, 160, 0.35f, 0, 165);
            if (left.Width >= 0f)
            {
                fail++;
                sb.AppendLine("CROP prcl=160 did not preserve its negative width");
            }

            var right = Play.GimmickCrop.FromMods(Play.GimmickCrop.UnsetSentinel, 108);
            Expect("prcr=108 => 0.35..108", right, 0.35f, 108, 0, 165);
            bool rightMapping = Math.Abs(right.DestinationLeft(113f) + 112.65f) < 0.01f
                && Math.Abs(right.Width - 107.65f) < 0.01f;
            if (!rightMapping)
            {
                fail++;
                sb.AppendLine("CROP prcr-only destination mapping changed");
            }

            var slice = Play.GimmickCrop.FromMods(114, 138);
            Expect("pair 114/138", slice, 114, 138, 0, 165);
            if (slice.IncludesUi || slice.DestinationLeft(113f) != 1f)
            {
                fail++;
                sb.AppendLine("CROP 24px slice lost its ordered mapping");
            }

            sb.AppendLine("gimmick crop checks failed=" + fail);
        }

        static void CheckGimmickMask(StringBuilder sb)
        {
            var mask = new Play.GimmickMask(
                left: 0.2f, right: 0.1f, top: 0.1f, bottom: 0.2f,
                featherLeft: 0.1f, featherRight: 0.1f,
                featherTop: 0.1f, featherBottom: 0.1f);

            bool left = Near(mask.AlphaAt(0.15f, 0.5f), 0f)
                && Near(mask.AlphaAt(0.3f, 0.5f), 1f);
            bool right = Near(mask.AlphaAt(0.9f, 0.5f), 0f)
                && Near(mask.AlphaAt(0.85f, 0.5f), 0.5f);
            bool top = Near(mask.AlphaAt(0.5f, 0.05f), 0f)
                && Near(mask.AlphaAt(0.5f, 0.15f), 0.5f);
            bool bottom = Near(mask.AlphaAt(0.5f, 0.8f), 0f)
                && Near(mask.AlphaAt(0.5f, 0.75f), 0.5f);
            bool hardEdge = Near(new Play.GimmickMask(
                0.5f, 0f, 0f, 0f, 0f, 0f, 0f, 0f).AlphaAt(0.49f, 0.5f), 0f);
            bool ok = left && right && top && bottom && hardEdge;
            sb.AppendLine($"PROXY MASK left={left} right={right} top={top} bottom={bottom} "
                + $"hard={hardEdge}");
            sb.AppendLine("gimmick mask checks failed=" + (ok ? 0 : 1));
        }

        static void CheckGimmickSine(StringBuilder sb)
        {
            var transform = Play.GimmickTransform.Identity;
            transform.WaveSpeedX = 0.2f;
            transform.WaveSpeedY = 0.2f;
            transform.WavePeriodX = 10f;
            transform.WavePeriodY = 10f;
            transform.WaveAmpX = 64f;
            transform.WaveAmpY = -90f;

            const double beat = 2.0;
            const float localU = 0.25f;
            const float localTopDownV = 0.5f;
            float expectedX = (float)(Math.Sin(beat * 0.2 * Math.PI
                + 180.0 * Math.PI * localTopDownV / 10.0) * 64.0 / 320.0);
            float expectedY = -(float)(Math.Cos(beat * 0.2 * Math.PI
                + 180.0 * Math.PI * localU / 10.0) * -90.0 / 180.0);
            var wave = Play.GimmickSineSampler.Sample(
                transform, beat, localU, localTopDownV);
            var idle = Play.GimmickSineSampler.Sample(
                Play.GimmickTransform.Identity, beat, localU, localTopDownV);
            var shader = Shader.Find("InfinityCreating/ProxyMask");

            bool values = Math.Abs(wave.X - expectedX) < 1e-7f
                && Math.Abs(wave.Y - expectedY) < 1e-7f;
            bool defaults = Math.Abs(idle.X) < 1e-9f && Math.Abs(idle.Y) < 1e-9f;
            bool shaderOk = shader != null && shader.isSupported;
            bool shaderValues = false;
            string shaderResult = "not-run";
            if (shaderOk)
            {
                Texture2D source = null;
                RenderTexture target = null;
                Texture2D readback = null;
                Material material = null;
                try
                {
                    source = new Texture2D(320, 180, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    var pixels = new Color32[320 * 180];
                    for (int y = 0; y < 180; y++)
                    for (int x = 0; x < 320; x++)
                    {
                        pixels[y * 320 + x] = new Color32(
                            (byte)Math.Round(x * 255.0 / 319.0),
                            (byte)Math.Round(y * 255.0 / 179.0),
                            128, 255);
                    }
                    source.SetPixels32(pixels);
                    source.Apply(false, true);

                    material = new Material(shader);
                    material.SetFloat("_ClipLeft", -1f);
                    material.SetFloat("_ClipRight", -1f);
                    material.SetFloat("_ClipTop", -1f);
                    material.SetFloat("_ClipBottom", -1f);
                    material.SetFloat("_FeatherLeft", 1f);
                    material.SetFloat("_FeatherRight", 1f);
                    material.SetFloat("_FeatherTop", 1f);
                    material.SetFloat("_FeatherBottom", 1f);
                    material.SetFloat("_WaveTime", (float)beat);
                    material.SetVector("_WaveSpeed",
                        new Vector2(transform.WaveSpeedX, transform.WaveSpeedY));
                    material.SetVector("_WavePeriod",
                        new Vector2(transform.WavePeriodX, transform.WavePeriodY));
                    material.SetVector("_WaveAmp",
                        new Vector2(transform.WaveAmpX, transform.WaveAmpY));
                    material.SetVector("_Texel", new Vector2(1f / 320f, 1f / 180f));
                    material.SetColor("_Color", Color.white);

                    target = RenderTexture.GetTemporary(320, 180, 0,
                        RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    Graphics.Blit(source, target, material);
                    RenderTexture.active = target;
                    readback = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                    readback.ReadPixels(new Rect(160, 90, 1, 1), 0, 0, false);
                    readback.Apply(false, false);
                    Color32 got = readback.GetPixel(0, 0);
                    material.SetVector("_WaveAmp", Vector2.zero);
                    Graphics.Blit(source, target, material);
                    RenderTexture.active = target;
                    readback.ReadPixels(new Rect(160, 90, 1, 1), 0, 0, false);
                    readback.Apply(false, false);
                    Color32 baseline = readback.GetPixel(0, 0);
                    int deltaR = baseline.r - got.r;
                    int deltaG = baseline.g - got.g;
                    shaderValues = deltaR >= 15 && deltaG >= 15;
                    shaderResult = $"r={got.r}->{baseline.r} g={got.g}->{baseline.g}";
                }
                catch (Exception ex)
                {
                    shaderResult = ex.GetType().Name + ": " + ex.Message;
                }
                finally
                {
                    RenderTexture.active = null;
                    if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
                    if (material != null) UnityEngine.Object.DestroyImmediate(material);
                    if (target != null) RenderTexture.ReleaseTemporary(target);
                    if (source != null) UnityEngine.Object.DestroyImmediate(source);
                }
            }
            bool ok = values && defaults && shaderOk && shaderValues;
            sb.AppendLine($"PROXY SINE x={wave.X:F6} y={wave.Y:F6} "
                + $"defaults={defaults} shader={shaderOk} gpu={shaderValues} {shaderResult}");
            sb.AppendLine("proxy sine checks failed=" + (ok ? 0 : 1));
        }

        static bool Near(float actual, float expected)
            => Math.Abs(actual - expected) < 1e-5f;

        static void CheckGimmickProxySampling(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!proxies:2\n" +
                "0,2,linear,_,10,prx,0\n" +
                "0,2,linear,_,1.5,przm,0\n" +
                "0,0,linear,_,0.5,pra,0\n" +
                "0,0,linear,_,113,prcl,0\n" +
                "0,0,linear,_,208,prcr,0\n" +
                "0,0,linear,_,90,prrz,0\n" +
                "0,0,linear,_,180,prrx,0\n" +
                "0,0,linear,_,180,prry,0\n" +
                "0,0,linear,_,0.25,prsx,0\n" +
                "0,0,linear,_,0.5,prsy,0\n" +
                "0,0,linear,_,0.1,prtrX,0\n" +
                "0,0,linear,_,0.05,prtrY,0\n" +
                "0,0,linear,1,1,pra,1\n" +
                "0,0,linear,_,320,prcl,1\n" +
                "0,0,linear,_,0.25,shcl,0\n" +
                "0,0,linear,_,0.2,shcr,0\n" +
                "0,0,linear,_,0.15,shct,0\n" +
                "0,0,linear,_,0.3,shcb,0\n" +
                "0,0,linear,_,0.05,shfl,0\n" +
                "0,0,linear,_,0.01,shfr,0\n" +
                "0,0,linear,_,0.02,shft,0\n" +
                "0,0,linear,_,0.03,shfb,0\n" +
                "0,0,linear,_,0.35,shxs,0\n" +
                "0,0,linear,_,12,shxp,0\n" +
                "0,0,linear,_,8,shxa,0\n" +
                "0,0,linear,_,-0.25,shys,0\n" +
                "0,0,linear,_,16,shyp,0\n" +
                "0,0,linear,_,-5,shya,0\n", chart, 120);
            var proxies = Play.GimmickProxySampler.Sample(timeline, 500, true);
            var positiveRotation = View.ProxyCompositeView.ComposeAffineMatrix(
                new Play.GimmickTransform
                {
                    ScaleX = 1f,
                    ScaleY = 1f,
                    Alpha = 1f,
                    RotationDeg = 90f,
                });
            Vector3 rotationOrigin = positiveRotation.MultiplyPoint3x4(Vector3.zero);
            Vector3 rotationRight = positiveRotation.MultiplyPoint3x4(Vector3.right);
            Vector3 rotatedX = rotationRight - rotationOrigin;
            bool rotationDirectionOk = Math.Abs(rotatedX.x) < 1e-4f
                && Math.Abs(rotatedX.y - 1f) < 1e-4f;
            bool tracksOk = timeline.HasProxyEvents && timeline.ProxyCount == 2
                && Math.Abs(timeline.ProxyValueAt("prx", 500, 0, 0) - 5) < 1e-6
                && Math.Abs(timeline.ProxyValueAt("przm", 500, 1, 0) - 1.25) < 1e-6
                && Math.Abs(timeline.ProxyValueAt("przm", 0, 1, 1) - 1) < 1e-6;
            var first = proxies.Count == 2 ? proxies[0] : null;
            var second = proxies.Count == 2 ? proxies[1] : null;
            bool samplingOk = first != null && first.Renderable
                && rotationDirectionOk
                && Math.Abs(first.Transform.OffsetX - 5) < 1e-4
                && Math.Abs(first.Transform.ScaleX + 1.25) < 1e-4
                && Math.Abs(first.Transform.ScaleY + 1.25) < 1e-4
                && Math.Abs(first.Transform.RotationDeg - 90) < 1e-4
                && Math.Abs(first.Transform.Alpha - 0.5) < 1e-4
                && Math.Abs(first.Transform.SkewX - 0.25) < 1e-4
                && Math.Abs(first.Transform.SkewY - 0.5) < 1e-4
                && Math.Abs(first.Transform.TrapezoidX - 0.1) < 1e-4
                && Math.Abs(first.Transform.TrapezoidY - 0.05) < 1e-4
                && Math.Abs(first.Crop.Left - 113) < 1e-4
                && Math.Abs(first.Crop.Right - 208) < 1e-4
                && Near(first.Mask.Left, 0.25f) && Near(first.Mask.Right, 0.2f)
                && Near(first.Mask.Top, 0.15f) && Near(first.Mask.Bottom, 0.3f)
                && Near(first.Mask.FeatherLeft, 0.05f) && Near(first.Mask.FeatherRight, 0.01f)
                && Near(first.Mask.FeatherTop, 0.02f) && Near(first.Mask.FeatherBottom, 0.03f)
                && Near(first.Transform.WaveSpeedX, 0.35f)
                && Near(first.Transform.WavePeriodX, 12f)
                && Near(first.Transform.WaveAmpX, 8f)
                && Near(first.Transform.WaveSpeedY, -0.25f)
                && Near(first.Transform.WavePeriodY, 16f)
                && Near(first.Transform.WaveAmpY, -5f)
                && second != null && second.Renderable
                && Math.Abs(second.Transform.Alpha - 1) < 1e-4
                && Math.Abs(second.Crop.Left - 320) < 1e-4
                && Math.Abs(second.Crop.Right - Play.GimmickCrop.UnsetSentinel) < 1e-4;
            if (!tracksOk || !samplingOk) fail++;
            sb.AppendLine($"GIMMICK PROXY tracks={tracksOk} sampling={samplingOk} count={proxies.Count}");
            sb.AppendLine("gimmick proxy checks failed=" + fail);
        }

        static void CheckGimmickTrapezoid(StringBuilder sb)
        {
            const float trX = 0.1f;
            const float trY = 0.05f;
            var trapezoid = View.ProxyCompositeView.ComposeTrapezoidMatrix(trX, trY);
            var transform = Play.GimmickTransform.Identity;
            transform.TrapezoidX = trX;
            transform.TrapezoidY = trY;
            Matrix4x4 composed = View.ProxyCompositeView.ComposeAffineMatrix(transform);

            Vector3 horizontal = composed.MultiplyPoint(new Vector3(147f, 82f, 0f));
            Vector3 vertical = composed.MultiplyPoint(new Vector3(47f, 182f, 0f));
            float expectedHorizontalX = 160f + 100f / (1f + 100f * trX);
            float expectedVerticalY = 82f + 100f / (1f + 100f * trY);
            bool bottomRow = Near(trapezoid.m30, trX) && Near(trapezoid.m31, trY);
            bool homogeneous = Math.Abs(horizontal.x - expectedHorizontalX) < 1e-3f
                && Math.Abs(horizontal.y - 82f) < 1e-3f
                && Math.Abs(vertical.x - 160f) < 1e-3f
                && Math.Abs(vertical.y - expectedVerticalY) < 1e-3f;
            var projection = Play.GimmickProjection.Build(
                composed, new Rect(0f, 0f, 94f, 165f));
            Vector2 projected = projection.Project(0.25f, 0.75f);
            Vector2 restored = projection.Inverse(projected);
            bool inverseOk = projection.Valid
                && Math.Abs(restored.x - 0.25f) < 1e-4f
                && Math.Abs(restored.y - 0.75f) < 1e-4f
                && projection.Bounds.width > 0f && projection.Bounds.height > 0f;
            bool defaults = View.ProxyCompositeView.ComposeTrapezoidMatrix(0f, 0f)
                == Matrix4x4.identity;
            bool angleOk = CheckAngleTrapezoid();
            bool ok = bottomRow && homogeneous && defaults && inverseOk && angleOk;
            sb.AppendLine("angle trapezoid=" + (angleOk ? "PASS" : "FAIL"));
            sb.AppendLine($"PROXY TRAPEZOID x={horizontal.x:F4}/{expectedHorizontalX:F4} "
                + $"y={vertical.y:F4}/{expectedVerticalY:F4} "
                + $"bottom={bottomRow} inverse={inverseOk} defaults={defaults}");
            sb.AppendLine("proxy trapezoid checks failed=" + (ok ? 0 : 1));
        }

        static bool CheckAngleTrapezoid()
        {
            var chart = new VscChart();
            var timeline = VsmTimeline.Parse("!obj:obj_custom_gimmick\n!proxies:2\n"
                + "0,0,linear,30,30,prtrX,0\n0,0,linear,60,60,prtrY,0\n"
                + "0,2,linear,_,160,prtrD,0\n", chart, 120);
            var current = Play.GimmickProxySampler.Sample(timeline, 500, true, true);
            var old = Play.GimmickProxySampler.Sample(timeline, 500, true, false);
            var m = View.ProxyCompositeView.ComposeAngleTrapezoidMatrix(30f, 60f, 240f);
            var zero = View.ProxyCompositeView.ComposeAngleTrapezoidMatrix(30f, 60f, 0f);
            var negative = View.ProxyCompositeView.ComposeAngleTrapezoidMatrix(30f, 60f, -240f);
            Vector3 point = View.ProxyCompositeView.ComposeAffineMatrix(current[0].Transform)
                .MultiplyPoint(new Vector3(87f, 92f, 0f));
            float w = 1f + (40f * Mathf.Sqrt(3f) * 0.5f + 5f) / 240f;
            return current[0].Transform.TrapezoidUsesAngles && current[0].Transform.TrapezoidDistance == 240f
                && current[1].Transform.TrapezoidDistance == 320f && !old[0].Transform.TrapezoidUsesAngles
                && Near(m.m00, 0.5f) && Near(m.m11, Mathf.Sqrt(3f) * 0.5f)
                && Math.Abs(point.x - (160f + 20f / w)) < 0.001f
                && Math.Abs(point.y - (82f + 5f * Mathf.Sqrt(3f) / w)) < 0.001f
                && zero.m30 == 0f && zero.m31 == 0f && zero.m00 == m.m00 && zero.m11 == m.m11
                && negative.m30 == -m.m30 && negative.m31 == -m.m31;
        }

        static void CheckGimmickMpf(StringBuilder sb)
        {
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var timeline = VsmTimeline.Parse(
                "!obj:obj___gimmick\n" +
                "!proxies:8\n" +
                "0,0,linear,1,1,pra,0\n" +
                "0,0,linear,1,1,pra,1\n" +
                "0,0,linear,1,1,pra,2\n" +
                "0,0,linear,1,1,pra,3\n" +
                "0,0,linear,1,1,pra,4\n" +
                "0,0,linear,1,1,pra,5\n" +
                "0,0,linear,1,1,pra,6\n" +
                "0,0,linear,1,1,pra,7\n" +
                "0,0,linear,5,5,prvib,-1\n" +
                "0,0,linear,20,20,spinradiusx,-1\n" +
                "0,0,linear,0.4,0.4,spinradiusz,-1\n" +
                "0,0,linear,1,1,fakezy,-1\n" +
                "0,0,linear,1,1,fakezyb,-1\n" +
                "0,0,linear,1,1,float,-1\n" +
                "0,0,linear,0.5,0.5,wiggly,-1\n" +
                "mpf\n" +
                "0,999,quake\n" +
                "180,276,spin3D\n" +
                "324,420,wiggle\n" +
                "420,640,swirl\n",
                chart, 120);

            var quakeA = Play.GimmickProxySampler.Sample(timeline, 1000, false);
            var quakeB = Play.GimmickProxySampler.Sample(timeline, 1000, false);
            var spin = Play.GimmickProxySampler.Sample(timeline, 100000, false);
            double delta = quakeA[0].Transform.OffsetX;
            bool parsed = timeline.PerFrameEvents.Count == 4
                && timeline.PerFrameEvents[0].Name == "quake"
                && timeline.PerFrameEvents[1].Name == "spin3D";
            bool quakeOk = Math.Abs(delta) <= 5.0001
                && Near(quakeA[0].Transform.OffsetX, quakeB[0].Transform.OffsetX)
                && quakeA[7] != null;
            bool spinOk = Math.Abs(spin[0].Transform.ScaleX - 1f) > 1e-4f
                || Math.Abs(spin[0].Transform.ScaleY - 1f) > 1e-4f
                || Math.Abs(spin[0].Transform.OffsetX) > 1e-4f;
            bool ok = parsed && quakeOk && spinOk;
            sb.AppendLine($"GIMMICK MPF events={timeline.PerFrameEvents.Count} "
                + $"quake={quakeA[0].Transform.OffsetX:F4} parsed={parsed} "
                + $"spin={spinOk}");
            sb.AppendLine("gimmick mpf checks failed=" + (ok ? 0 : 1));
        }

        static void CheckRenderPriority(StringBuilder sb)
        {
            int fail = 0;
            int[] ascending =
            {
                View.RenderPriority.ParticleMask,
                View.RenderPriority.BackgroundParticle,
                View.RenderPriority.MaskedStars,
                View.RenderPriority.AngelstarMode0,
                View.RenderPriority.GlowBack,
                View.RenderPriority.GlowFront,
                View.RenderPriority.AngelstarMode1,
                View.RenderPriority.SideTrail,
                View.RenderPriority.SideThing,
                View.RenderPriority.SideSpark,
                View.RenderPriority.Slash,
                View.RenderPriority.DfGrid,
                View.RenderPriority.Track,
                View.RenderPriority.PressedHold,
                View.RenderPriority.GradientStars,
                View.RenderPriority.HoldOverlay,
                View.RenderPriority.Text,
                View.RenderPriority.AngelstarMode2,
                View.RenderPriority.BloodBar,
                View.RenderPriority.Note,
                View.RenderPriority.PressIndicator,
                View.RenderPriority.HitParticles,
                View.RenderPriority.JudgmentDisplay,
                View.RenderPriority.ImageUi,
                View.RenderPriority.FixedHud,
            };
            bool ordered = true;
            for (int i = 1; i < ascending.Length; i++)
                ordered &= ascending[i - 1] < ascending[i];

            bool vspLayers = View.RenderPriority.Track < 0
                && View.RenderPriority.BackgroundParticle
                    < View.RenderPriority.AngelstarMode0
                && View.RenderPriority.SideTrail
                    > View.RenderPriority.AngelstarMode1
                && View.RenderPriority.SideTrail
                    < View.RenderPriority.SideThing
                && View.RenderPriority.SideThing
                    < View.RenderPriority.SideSpark
                && View.RenderPriority.SideSpark
                    < View.RenderPriority.Slash
                && View.RenderPriority.Fireworks == -250
                && View.RenderPriority.Fireworks > View.RenderPriority.Slash
                && View.RenderPriority.Fireworks < View.RenderPriority.Track
                && View.RenderPriority.Track < View.RenderPriority.DrivenLine
                && View.RenderPriority.DrivenLine < View.RenderPriority.HoldOverlay
                && View.RenderPriority.HoldOverlay < View.RenderPriority.Text
                && View.RenderPriority.Text < View.RenderPriority.AngelstarMode2
                && 0 < View.RenderPriority.AngelstarMode2
                && View.RenderPriority.AngelstarMode2 < View.RenderPriority.BloodBar
                && View.RenderPriority.BloodBar < View.RenderPriority.Note
                && View.RenderPriority.Note == 350
                && 500 > View.RenderPriority.HitParticles
                && View.RenderPriority.ImageUi > View.RenderPriority.JudgmentDisplay
                && View.RenderPriority.FixedHud > View.RenderPriority.ImageUi;
            bool holds = View.RenderPriority.Hold(false) == View.RenderPriority.Note
                && View.RenderPriority.Hold(true) == View.RenderPriority.PressedHold;
            bool clamps = View.RenderPriority.ClampVsp(-40000) == short.MinValue
                && View.RenderPriority.ClampVsp(40000) == short.MaxValue
                && View.RenderPriority.ClampVsp(-15999) == -15999
                && View.RenderPriority.ClampVsp(15999) == 15999
                && View.RenderPriority.ClampVsp(50.4) == 50;
            bool lanes = Math.Abs(View.PlayfieldView.BaseLaneX(0) - 126) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(3) - 195) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(4) - 137) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(5) - 160) < 1e-9
                && Math.Abs(View.PlayfieldView.BaseLaneX(6) - 183) < 1e-9;
            bool stableDepth = View.RenderPriority.StableNoteDepth(0, 1, 0)
                                   < View.RenderPriority.StableNoteDepth(0, 0, 0)
                && View.RenderPriority.StableNoteDepth(1, 0, 0)
                                   < View.RenderPriority.StableNoteDepth(0, 0, 0)
                && View.RenderPriority.StableNoteDepth(0, 0, 2)
                                   < View.RenderPriority.StableNoteDepth(0, 0, 0);
            bool autoplayIndependent =
                Near(View.HudView.AutoplayFixedAlpha(0f), 1f)
                && Near(View.HudView.AutoplayFixedAlpha(1f), 0f);
            if (!ordered || !vspLayers || !holds || !clamps || !lanes || !stableDepth
                || !autoplayIndependent)
                fail++;

            sb.AppendLine($"RENDER PRIORITY ordered={ordered} vsp={vspLayers} "
                          + $"holds={holds} clamp={clamps} lanes={lanes} stable={stableDepth} "
                          + $"autoplay={autoplayIndependent}");
            sb.AppendLine("render priority checks failed=" + fail);
        }

        /// <summary>
        /// Song-select six-dimension block: counters against a hand-built chart, the hostile-input
        /// fallbacks (an absurd chart must not crash or produce NaN), the note count against
        /// PlaySession for the whole library, and golden values from the reference implementation.
        /// </summary>
        static void CheckChartStats(StringBuilder sb)
        {
            int fail = 0;

            // ---- hand-built chart: counters, jacks, chains, multi, hold pieces, negative BURST
            const string sample =
                "0.00,3,0,b:150|t:0.00|v:undefined|s:undefined\n" +
                "1000.00,0,0\n" +
                "1200.00,0,0\n" +
                "1300.00,0,1\n" +
                "1600.00,1,0\n" +
                "2000.00,1,0\n" +
                "2000.00,0,2\n" +
                "3000.00,2,2,4500.00\n" +
                "4000.00,6,3\n";
            var sampleStats = ChartStats.FromText(sample, 10.0, 0.0, 240.0, "sample");
            bool counters = sampleStats.NoteCount == 12
                            && sampleStats.NormalNotes == 5
                            && sampleStats.HoldNotes == 1
                            && sampleStats.HoldPieces == 3
                            && sampleStats.Bumpers == 2
                            && sampleStats.MultiNotes == 1
                            && Math.Abs(sampleStats.PeakDensity - 7.15) < 1e-6
                            && Math.Abs(sampleStats.AverageDensity - 2.86) < 1e-6
                            && Math.Abs(sampleStats.JackStat - 800.0) < 1e-6
                            && Math.Abs(sampleStats.ChainStat - 700.0) < 1e-6;
            if (!counters) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "STATS sample notes={0} normal={1} hold={2} pieces={3} bumpers={4} multi={5} "
                + "peak={6:0.00} avg={7:0.00} jack={8:0} chain={9:0} -> {10}",
                sampleStats.NoteCount, sampleStats.NormalNotes, sampleStats.HoldNotes,
                sampleStats.HoldPieces, sampleStats.Bumpers, sampleStats.MultiNotes,
                sampleStats.PeakDensity, sampleStats.AverageDensity, sampleStats.JackStat,
                sampleStats.ChainStat, counters ? "ok" : "FAIL"));

            // a short, sparse chart: CHIP is positive but BURST is negative, and the bar must not go
            // backwards (the original draws a reversed rectangle there)
            var sparse = new StringBuilder();
            sparse.Append("0.00,3,0,b:150|t:0.00|v:undefined|s:undefined\n");
            for (int i = 0; i < 30; i++)
                sparse.Append((500.0 + i * 633.3).ToString("0.00", CultureInfo.InvariantCulture)
                              + ",0," + (i % 4) + "\n");
            var sparseStats = ChartStats.FromText(sparse.ToString(), 20.0, 0.0, 240.0, "sparse");
            string burstText = ChartStats.FormatValue(sparseStats.Values.Burst);
            bool burstNegative = sparseStats.Values.Chip > 0.0
                                 && sparseStats.Values.Burst < 0.0
                                 && ChartStats.BarFraction(sparseStats.Values.Burst) == 0f
                                 && burstText.StartsWith("-", StringComparison.Ordinal)
                                 && burstText.Length <= 4;
            if (!burstNegative) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "STATS negative burst chip={0:0.00} burst={1:0.00} fraction={2:0.000} text={3} -> {4}",
                sparseStats.Values.Chip, sparseStats.Values.Burst,
                ChartStats.BarFraction(sparseStats.Values.Burst), burstText,
                burstNegative ? "ok" : "FAIL"));

            // ---- fake notes are not counted, the judged set is what the dimensions describe
            const string fakeChart =
                "0.00,3,0,b:150\n" +
                "timinggroup(noinput){\n" +
                "1000.00,0,0\n" +
                "2000.00,2,0,3000.00\n" +
                "}\n" +
                "4000.00,0,0\n";
            var fake = ChartStats.FromText(fakeChart, 10.0, 0.0, 240.0, "fake");
            bool fakeOk = fake.NoteCount == 1;
            if (!fakeOk) fail++;
            sb.AppendLine("STATS fake notes excluded notes=" + fake.NoteCount + " -> "
                          + (fakeOk ? "ok" : "FAIL"));

            // ---- hostile inputs: nothing may throw, nothing may come back non-finite
            var hostile = new[]
            {
                "-5000.00,0,0\n0.00,3,0,b:150\n0.00,0,0\n",
                "1e15,0,0\n",
                "5000.00,0,0\n5000.00,1,1\n5000.00,2,2,1e18\n5000.00,7,3\n",
                "1000.00,2,0,500.00\n",
                "garbage\n,,,\n0,0\n",
                "\n\n\n",
            };
            bool hostileOk = true;
            foreach (string text in hostile)
            {
                ChartStatsResult stats;
                try
                {
                    stats = ChartStats.FromText(text, 0.0, double.NaN, 240.0, null);
                }
                catch (Exception ex)
                {
                    hostileOk = false;
                    sb.AppendLine("STATS hostile threw: " + ex.GetType().Name);
                    continue;
                }
                bool finite = true;
                for (int i = 0; i < ChartStatValues.Count; i++)
                {
                    double v = stats.Values[i];
                    if (!double.IsFinite(v)) finite = false;
                }
                if (!finite || stats.Values.Gimmick != 0.0)
                {
                    hostileOk = false;
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "STATS hostile non-finite or gimmick: {0}", stats));
                }
                // every displayed number must fit the value box
                for (int i = 0; i < ChartStatValues.Count; i++)
                {
                    string text2 = ChartStats.FormatValue(stats.Values[i]);
                    if (text2.Length > 12)
                    {
                        hostileOk = false;
                        sb.AppendLine("STATS hostile long text: " + text2);
                    }
                }
            }
            if (!hostileOk) fail++;
            sb.AppendLine("STATS hostile inputs -> " + (hostileOk ? "ok" : "FAIL"));

            // ---- display helpers
            bool helpers = ChartStats.FormatValue(double.NaN) == "\u2014"
                           && ChartStats.FormatValue(double.PositiveInfinity) == "\u2014"
                           && ChartStats.FormatValue(-6.0) == "-6"
                           && ChartStats.FormatValue(0.0) == "0"
                           && ChartStats.FormatValue(3199708.0) == "3199708"
                           && ChartStats.FormatValue(1e13) == "999G+"
                           && ChartStats.BarFraction(-26.0) == 0f
                           && Math.Abs(ChartStats.BarFraction(100.0) - 0.5f) < 1e-6
                           && ChartStats.BarFraction(1e6) == 1f
                           && Math.Abs(ChartStats.HueOf(0.0) - 55f) < 1e-4
                           && Math.Abs(ChartStats.HueOf(200.0) - 255f) < 1e-4
                           && Math.Abs(ChartStats.HueOf(1e6) - 255f) < 1e-4
                           && ChartStats.OverflowFraction(200.0) == 0f
                           && Math.Abs(ChartStats.OverflowFraction(300.0) - 0.5f) < 1e-6
                           && ChartStats.OverflowFraction(1e9) == 1f
                           && !ChartStats.ShowsGimmickRow(0.0)
                           && ChartStats.ShowsGimmickRow(112.0)
                           && Math.Abs(ChartStats.InitialBpm("204") - 408.0) < 1e-9
                           && Math.Abs(ChartStats.InitialBpm("") - 240.0) < 1e-9;
            if (!helpers) fail++;
            sb.AppendLine("STATS display helpers -> " + (helpers ? "ok" : "FAIL"));

            // ---- line scanner: oversized rows, CRLF, BOM, no trailing newline
            Directory.CreateDirectory(ArtifactDir);
            string scannerPath = Path.Combine(ArtifactDir, "stats_scanner.vsc");
            string big = new string('9', 5000) + "\n";
            File.WriteAllText(scannerPath,
                "\uFEFF" + big + "1000.00,0,0\r\n2000.00,0,1", new UTF8Encoding(true));
            int rows = 0;
            string firstRow = null, lastRow = null;
            using (var scanner = new VscLineScanner(scannerPath))
            {
                while (scanner.Next(out ReadOnlySpan<char> line))
                {
                    string text = line.ToString();
                    if (rows == 0) firstRow = text;
                    lastRow = text;
                    rows++;
                }
            }
            bool scannerOk = rows == 2 && firstRow == "1000.00,0,0" && lastRow == "2000.00,0,1";
            if (!scannerOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "STATS scanner rows={0} first='{1}' last='{2}' -> {3}",
                rows, firstRow, lastRow, scannerOk ? "ok" : "FAIL"));

            // ---- .vmv weight: the real file, and a synthetic one with the weight after the giant list
            string apoVmv = Path.Combine(ChartLibrary.DefaultRoot, "APO", "FINALE.vmv");
            if (File.Exists(apoVmv))
            {
                double weight = ChartStats.ReadModWeight(apoVmv);
                bool ok = Math.Abs(weight - 1352.5) < 0.01;
                if (!ok) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "STATS vmv weight={0:0.00} -> {1}", weight, ok ? "ok" : "FAIL"));
            }
            else
            {
                sb.AppendLine("STATS vmv weight skipped (no APO/FINALE.vmv)");
            }

            string syntheticVmv = Path.Combine(ArtifactDir, "stats_synthetic.vmv");
            File.WriteAllText(syntheticVmv,
                "[mods]\nlist=\"" + new string('x', 300000) + "\"\nweight=\"459.00\"\ntotal=\"471\"\n");
            double late = ChartStats.ReadModWeight(syntheticVmv);
            bool lateOk = Math.Abs(late - 459.0) < 0.01;
            if (!lateOk) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "STATS vmv weight after oversized row={0:0.00} -> {1}", late, lateOk ? "ok" : "FAIL"));

            // ---- streaming parity on a generated chart (120k rows, no trailing newline)
            var generated = new StringBuilder();
            generated.Append("0.00,3,0,b:150|t:0.00|v:undefined|s:undefined\n");
            for (int i = 0; i < 120000; i++)
            {
                double ms = 500.0 + i * 7.5;
                switch (i % 9)
                {
                    case 0:
                        generated.Append(ms.ToString("0.00", CultureInfo.InvariantCulture) + ",1,"
                                         + (i % 3) + "\n");
                        break;
                    case 1:
                        generated.Append(ms.ToString("0.00", CultureInfo.InvariantCulture) + ",2,"
                                         + (i % 4) + ","
                                         + (ms + 600).ToString("0.00", CultureInfo.InvariantCulture) + "\n");
                        break;
                    case 2:
                        generated.Append(ms.ToString("0.00", CultureInfo.InvariantCulture) + ",6,0\n");
                        break;
                    default:
                        generated.Append(ms.ToString("0.00", CultureInfo.InvariantCulture) + ",0,"
                                         + (i % 4) + "\n");
                        break;
                }
            }
            string generatedText = generated.ToString();
            string generatedPath = Path.Combine(ArtifactDir, "stats_generated.vsc");
            File.WriteAllText(generatedPath, generatedText, new UTF8Encoding(false));
            var streaming = ChartStats.FromFile(generatedPath, 240.0, 459.0, 300.0, "generated");
            var inMemory = ChartStats.FromText(generatedText, 240.0, 459.0, 300.0, "generated");
            bool parity = streaming.NoteCount == inMemory.NoteCount
                          && streaming.NormalNotes == inMemory.NormalNotes
                          && streaming.HoldPieces == inMemory.HoldPieces
                          && streaming.Bumpers == inMemory.Bumpers
                          && streaming.MultiNotes == inMemory.MultiNotes
                          && Math.Abs(streaming.PeakDensity - inMemory.PeakDensity) < 1e-9
                          && Math.Abs(streaming.AverageDensity - inMemory.AverageDensity) < 1e-9
                          && Math.Abs(streaming.Values.Chip - inMemory.Values.Chip) < 1e-9
                          && Math.Abs(streaming.Values.Gimmick - inMemory.Values.Gimmick) < 1e-9;
            if (!parity) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "STATS streaming parity notes={0}/{1} chip={2:0.00}/{3:0.00} gimmick={4:0.00} -> {5}",
                streaming.NoteCount, inMemory.NoteCount, streaming.Values.Chip, inMemory.Values.Chip,
                streaming.Values.Gimmick, parity ? "ok" : "FAIL"));

            // ---- a 140 MB-shaped hazard: one gigantic row must not be materialised
            string hugePath = Path.Combine(ArtifactDir, "stats_huge_row.vsc");
            using (var writer = new StreamWriter(hugePath, false, new UTF8Encoding(false)))
            {
                writer.Write(0.00.ToString("0.00", CultureInfo.InvariantCulture) + ",3,0,b:150\n");
                for (int i = 0; i < 6; i++)
                    writer.Write(new string('a', 1000000));
                writer.Write("\n1000.00,0,0\n");
            }
            var huge = ChartStats.FromFile(hugePath, 10.0, 0.0, 240.0, "huge");
            bool hugeOk = huge.NoteCount == 1;
            if (!hugeOk) fail++;
            sb.AppendLine("STATS 6 MB single row notes=" + huge.NoteCount + " -> "
                          + (hugeOk ? "ok" : "FAIL"));

            // ---- library: the panel's note count must equal the playable note count
            var songs = ChartLibrary.Scan(ChartLibrary.DefaultRoot);
            int compared = 0, mismatched = 0;
            foreach (var song in songs)
            {
                foreach (string diff in song.Difficulties)
                {
                    string path = ChartLibrary.DifficultyPath(song, diff);
                    if (!File.Exists(path)) continue;
                    VscChart chart;
                    try
                    {
                        chart = VscParser.ParseFile(path);
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    var session = new Play.PlaySession { Autoplay = true };
                    session.Build(chart, ChartStats.InitialBpm(song.BpmDisplay));

                    double audio = Audio.OggDuration.ReadSeconds(song.AudioPath);
                    string directory = Path.GetDirectoryName(path) ?? string.Empty;
                    var query = new ChartStatsQuery(path, Path.Combine(directory, diff + ".vmv"),
                        song.AudioPath, Path.GetFileName(song.FolderRel),
                        ChartStats.InitialBpm(song.BpmDisplay));
                    var stats = ChartStatsService.Compute(query);

                    compared++;
                    if (stats.NoteCount != session.NoteCount)
                    {
                        mismatched++;
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "STATS MISMATCH {0}/{1}: panel {2} session {3} (audio {4:0.00}s)",
                            song.FolderRel, diff, stats.NoteCount, session.NoteCount, audio));
                    }
                }
            }
            if (mismatched > 0) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "STATS library note-count parity compared={0} mismatched={1} -> {2}",
                compared, mismatched, mismatched == 0 ? "ok" : "FAIL"));

            // ---- golden values from the reference implementation (stats_proto.py)
            string apoFinale = Path.Combine(ChartLibrary.DefaultRoot, "APO", "FINALE.vsc");
            if (File.Exists(apoFinale))
            {
                double audio = Audio.OggDuration.ReadSeconds(
                    Path.Combine(ChartLibrary.DefaultRoot, "APO", "music.ogg"));
                var golden = ChartStats.FromFile(apoFinale, audio, ChartStats.ReadModWeight(apoVmv),
                    ChartStats.InitialBpm("204"), "APO");
                double[] expected = { 69, 75, 45, 75, 266, 258 };
                bool goldenOk = true;
                for (int i = 0; i < ChartStatValues.Count; i++)
                {
                    if (Math.Abs(Math.Round(golden.Values[i]) - expected[i]) > 0.5) goldenOk = false;
                }
                if (!goldenOk) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "STATS golden APO/FINALE audio={0:0.00}s chip={1:0.00} tech={2:0.00} stream={3:0.00} "
                    + "chord={4:0.00} burst={5:0.00} gimmick={6:0.00} -> {7}",
                    audio, golden.Values.Chip, golden.Values.Tech, golden.Values.Stream,
                    golden.Values.Chord, golden.Values.Burst, golden.Values.Gimmick,
                    goldenOk ? "ok" : "FAIL"));
            }
            else
            {
                sb.AppendLine("STATS golden skipped (no APO/FINALE.vsc)");
            }

            // ---- the game's own cache: checksum, hit, and stale fallback
            string probeChart = Path.Combine(ChartLibrary.DefaultRoot, "volcanic_svc", "Encore.vsc");
            string probeVsm = Path.Combine(ChartLibrary.DefaultRoot, "volcanic_svc", "Encore.vsm");
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string probeCache = Path.Combine(localAppData, "VIVIDSTASIS", "Custom Songs", "volcanic_svc",
                "ENCORE.stats_custom");
            if (File.Exists(probeChart) && File.Exists(probeCache))
            {
                string checksum = ChartStats.EngineChecksum(probeChart, probeVsm);
                string stored = null;
                foreach (string line in File.ReadAllLines(probeCache))
                {
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("checksum=", StringComparison.Ordinal))
                        stored = trimmed.Substring("checksum=".Length).Trim('"');
                }
                bool checksumOk = checksum != null && string.Equals(checksum, stored, StringComparison.OrdinalIgnoreCase);
                if (!checksumOk) fail++;
                sb.AppendLine("STATS engine checksum -> " + (checksumOk ? "ok" : "FAIL"));

                double probeAudio = Audio.OggDuration.ReadSeconds(
                    Path.Combine(ChartLibrary.DefaultRoot, "volcanic_svc", "music.ogg"));
                string probeVmv = Path.Combine(localAppData, "VIVIDSTASIS", "Custom Songs", "volcanic_svc",
                    "ENCORE.vmv");
                if (!File.Exists(probeVmv))
                    probeVmv = Path.Combine(ChartLibrary.DefaultRoot, "volcanic_svc", "ENCORE.vmv");
                double probeWeight = ChartStats.ReadModWeight(probeVmv);
                var query = new ChartStatsQuery(probeChart, probeVmv,
                    Path.Combine(ChartLibrary.DefaultRoot, "volcanic_svc", "music.ogg"),
                    "volcanic_svc", ChartStats.InitialBpm("191"), probeCache, probeVsm);
                var engineStats = ChartStatsService.Compute(query);
                bool engineOk = engineStats.FromEngineCache
                                && Math.Abs(Math.Round(engineStats.Values.Tech) - 309) < 0.5
                                && Math.Abs(Math.Round(engineStats.Values.Stream) - 305) < 0.5
                                && Math.Abs(Math.Round(engineStats.Values.Chip) - 286) < 0.5
                                && Math.Abs(Math.Round(engineStats.Values.Chord) - 322) < 0.5
                                && Math.Abs(Math.Round(engineStats.Values.Burst) - 842) < 0.5
                                && Math.Abs(Math.Round(engineStats.Values.Gimmick) - 100) < 0.5;
                if (!engineOk) fail++;
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "STATS engine cache tech={0:0.00} stream={1:0.00} chip={2:0.00} chord={3:0.00} "
                    + "burst={4:0.00} gimmick={5:0.00} cached={6} -> {7}",
                    engineStats.Values.Tech, engineStats.Values.Stream, engineStats.Values.Chip,
                    engineStats.Values.Chord, engineStats.Values.Burst, engineStats.Values.Gimmick,
                    engineStats.FromEngineCache, engineOk ? "ok" : "FAIL"));

                // a stale cache (checksum of different files) must fall back to the scan
                string stalePath = Path.Combine(ArtifactDir, "stats_stale.stats_custom");
                File.WriteAllText(stalePath, File.ReadAllText(probeCache).Replace(
                    "checksum=\"", "checksum=\"0"));
                var stale = ChartStats.TryReadEngineCounters(stalePath, probeChart, probeVsm,
                    probeAudio, probeWeight, "volcanic_svc");
                bool staleOk = stale == null;
                if (!staleOk) fail++;
                sb.AppendLine("STATS engine cache stale -> " + (staleOk ? "ok" : "FAIL"));
                try
                {
                    File.Delete(stalePath);
                }
                catch (IOException)
                {
                }
            }
            else
            {
                sb.AppendLine("STATS engine cache skipped (no volcanic_svc chart/cache)");
            }

            // ---- layout constants must stay inside the detail panel and clear of the play button
            bool layout = View.ChartStatsPanel.Left >= 990f
                          && View.ChartStatsPanel.Left + View.ChartStatsPanel.Width <= 1350f
                          && View.ChartStatsPanel.DividerY > 678f
                          && View.ChartStatsPanel.RowTop + 6 * View.ChartStatsPanel.RowPitch <= 950f
                          && View.ChartStatsPanel.ValueX + View.ChartStatsPanel.ValueWidth <= 1350f;
            if (!layout) fail++;
            sb.AppendLine("STATS panel layout -> " + (layout ? "ok" : "FAIL"));

            try
            {
                File.Delete(hugePath);
                File.Delete(generatedPath);
                File.Delete(scannerPath);
                File.Delete(syntheticVmv);
            }
            catch (IOException)
            {
            }

            sb.AppendLine("chart stats checks failed=" + fail);
        }

        static string ArtifactDir => Path.Combine(Directory.GetCurrentDirectory(), "TestArtifacts");

        /// <summary>
        /// op_gimmick_offset: the third offset only moves the .vsm timeline, so effects can be pushed
        /// without moving notes or judgement. Covers the settings plumbing, the clock math and the
        /// split inside NoteMotion (mods at gimmick time, scroll phase at visual time).
        /// </summary>
        static void CheckGimmickOffset(StringBuilder sb)
        {
            int fail = 0;

            var settings = new App.AppSettings();
            bool defaults = Math.Abs(settings.GimmickOffsetMs) < 1e-9;
            settings.GimmickOffsetMs = 500;
            settings.Clamp();
            defaults &= Math.Abs(settings.GimmickOffsetMs - 300) < 1e-9;
            settings.GimmickOffsetMs = -500;
            settings.Clamp();
            defaults &= Math.Abs(settings.GimmickOffsetMs + 300) < 1e-9;
            var clone = new App.AppSettings { GimmickOffsetMs = 42 }.Clone();
            defaults &= Math.Abs(clone.GimmickOffsetMs - 42) < 1e-9;
            if (!defaults) fail++;
            sb.AppendLine("GIMMICKOFFSET settings default/clamp/clone -> " + (defaults ? "ok" : "FAIL"));

            var save = new App.SaveData();
            save.ReadSettings(new App.AppSettings { GimmickOffsetMs = -17 });
            var restored = new App.AppSettings();
            save.WriteSettings(restored);
            bool persisted = Math.Abs(restored.GimmickOffsetMs + 17) < 1e-6;
            if (!persisted) fail++;
            sb.AppendLine("GIMMICKOFFSET save round-trip -> " + (persisted ? "ok" : "FAIL"));

            var clock = new FakeClock();
            string root = Path.Combine(Path.GetTempPath(), "IcOffsetTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var app = new App.AppController(root, clock);
            app.TimingOffsetMs = 10;
            app.VisualOffsetMs = 20;
            app.GimmickOffsetMs = 30;
            clock.NowMs = 1000;
            bool clockMath = Math.Abs(app.VisualTimeMs - 970) < 1e-6
                             && Math.Abs(app.GimmickTimeMs - 940) < 1e-6;
            app.GimmickOffsetMs = 0;
            clockMath &= Math.Abs(app.GimmickTimeMs - app.VisualTimeMs) < 1e-9;
            if (!clockMath) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "GIMMICKOFFSET clock visual={0:0} gimmick={1:0} -> {2}",
                app.VisualTimeMs, app.GimmickTimeMs, clockMath ? "ok" : "FAIL"));

            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var vsm = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,4,linear,0,20,yoffset,-1\n",
                chart, 120);
            var plain = Play.NoteMotionSampler.Sample(vsm, 1000, 1);
            var shifted = Play.NoteMotionSampler.Sample(vsm, 1000, 1, null, null, 1250);
            bool split = Math.Abs(plain.YOffset - 10.0) < 1e-6
                         && Math.Abs(shifted.YOffset - 12.5) < 1e-6
                         && Math.Abs(plain.ScrollTimeMs - 1000.0) < 1e-9
                         && Math.Abs(shifted.ScrollTimeMs - 1000.0) < 1e-9;
            if (!split) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "GIMMICKOFFSET note-motion mods plain={0:0.0} shifted={1:0.0} scroll={2:0}/{3:0} -> {4}",
                plain.YOffset, shifted.YOffset, plain.ScrollTimeMs, shifted.ScrollTimeMs,
                split ? "ok" : "FAIL"));

            sb.AppendLine("gimmick offset checks failed=" + fail);
        }

        static void CheckSongPackage(StringBuilder sb)
        {
            int failed = 0;
            string scratch = Path.Combine(Path.GetTempPath(), "IcSongPackage_" + Guid.NewGuid().ToString("N"));
            string charts = Path.Combine(scratch, "Charts");
            Directory.CreateDirectory(charts);

            void Check(string label, bool ok)
            {
                if (!ok) failed++;
                sb.AppendLine("SONGPACKAGE " + label + " -> " + (ok ? "ok" : "FAIL"));
            }

            string Zip(string filename, params (string path, string contents)[] entries)
            {
                string path = Path.Combine(scratch, filename);
                using var archive = new ZipArchive(File.Create(path), ZipArchiveMode.Create);
                foreach (var entry in entries)
                {
                    using var writer = new StreamWriter(archive.CreateEntry(entry.path).Open());
                    writer.Write(entry.contents);
                }
                return path;
            }

            bool Rejected(string path)
            {
                try { SongPackage.Import(path, charts); }
                catch (InvalidDataException) { return true; }
                return false;
            }

            try
            {
                const string chart = "0,3,120\n";
                string single = Zip("Single.vsp", ("Opening.vsc", chart), ("Finale.icc", chart),
                    ("music.ogg", ""), ("preview.ogg", ""), ("jacket.png", ""), ("global.vsm", ""),
                    ("info.json", "{\"name\":\"Song package fixture\"}"), ("Opening.vsp", "image declaration"),
                    ("cmpf/Opening/example.txt", "script"));
                Directory.CreateDirectory(Path.Combine(charts, "Single"));
                File.WriteAllText(Path.Combine(charts, "Single", "Opening.icc"), chart);
                var imported = SongPackage.Import(single, charts);
                var song = ChartLibrary.Scan(charts).Single(s => s.FolderRel == imported.Folder);
                string difficulty = ChartLibrary.DifficultyPath(song, "Opening");
                string folder = Path.Combine(charts, imported.Folder);
                Check("root vsp, existing folder, metadata and assets", imported.Songs == 1 &&
                    imported.Folder == "Single (2)" && song.Title == "Song package fixture" &&
                    song.Difficulties.Count == 2 && Path.GetFileName(song.AudioPath) == "music.ogg" &&
                    Path.GetFileName(song.PreviewPath) == "preview.ogg" && File.Exists(song.JacketPath) &&
                    File.ReadAllText(Path.Combine(folder, "Opening.vsp")) == "image declaration" &&
                    File.ReadAllText(Path.Combine(folder, "cmpf", "Opening", "example.txt")) == "script");
                bool sharedVsm = Path.GetFileName(ChartLibrary.FindGimmickPath(difficulty)) == "global.vsm";
                File.WriteAllText(Path.ChangeExtension(difficulty, ".vsm"), "");
                Check("difficulty VSM and shared VSM fallback", sharedVsm &&
                    Path.GetFileName(ChartLibrary.FindGimmickPath(difficulty)) == "Opening.vsm");

                File.WriteAllText(difficulty, "local edit");
                var repeated = SongPackage.Import(single, charts);
                Check("reimport keeps the local edit", repeated.Songs == 0 && repeated.Folder == imported.Folder &&
                    File.ReadAllText(difficulty) == "local edit");

                var wrapped = SongPackage.Import(Zip("Wrapped.zip", ("export/song/Opening.vsc", chart),
                    ("export/song/info.json", "{\"name\":\"Wrapped fixture\"}")), charts);
                var multi = SongPackage.Import(Zip("Collection.zip", ("set1/wrapper/Example/Opening.vsc", chart),
                    ("set2/Example/Opening.vsc", chart), ("set2/Example/opening.icc", chart)), charts);
                var songs = ChartLibrary.Scan(charts);
                var grouped = songs.Where(s => s.FolderRel.StartsWith(multi.Folder + "/", StringComparison.Ordinal)).ToArray();
                Check("wrapper and deeply nested collection", wrapped.Songs == 1 &&
                    songs.Any(s => s.FolderRel == wrapped.Folder && s.Title == "Wrapped fixture") &&
                    multi.Songs == 2 && grouped.Length == 2 && grouped.Any(s =>
                        s.Difficulties.Count == 1 && Path.GetExtension(s.ChartPathOf("Opening")) == ".icc"));

                const string manifest = "{\"name\":\"Declared collection\",\"color1\":255,\"color2\":16711680}";
                var declared = SongPackage.Import(Zip("Declared.zip", ("Wrapper/songpack_info.json", manifest),
                    ("Wrapper/Sub/Opening.vsc", chart)), charts);
                string manifestPath = Path.Combine(charts, declared.Folder, SongPackInfo.FileName);
                var declaredSong = ChartLibrary.Scan(charts).Single(s => s.FolderRel == declared.Folder + "/Sub");
                Check("keep a declared pack with one song", File.ReadAllText(manifestPath) == manifest &&
                    declaredSong.Pack?.Name == "Declared collection");

                string previous = Zip("Previous.zip", ("songpack_info.json", manifest),
                    ("Song A/Opening.vsc", chart), ("Song B/Opening.vsc", chart));
                var first = SongPackage.Import(previous, charts);
                string previousFolder = Path.Combine(charts, first.Folder);
                string previousChart = Path.Combine(previousFolder, "Song A", "Opening.vsc");
                File.Delete(Path.Combine(previousFolder, SongPackInfo.FileName));
                File.WriteAllText(previousChart, "previous edit");
                var repaired = SongPackage.Import(previous, charts);
                Check("restore older imported pack metadata without touching tracks", repaired.Songs == 0 &&
                    repaired.PackMetadataAdded && repaired.Folder == first.Folder &&
                    File.ReadAllText(previousChart) == "previous edit" &&
                    ChartLibrary.Scan(charts).Count(s => s.Pack?.Id == first.Folder) == 2);

#if UNITY_EDITOR_WIN
                string legacy = Zip("Legacy.zip", ("songpack_info.json", manifest), ("LEGACY/Opening.vsc", chart));
                byte[] zipBytes = File.ReadAllBytes(legacy);
                byte[] placeholder = Encoding.ASCII.GetBytes("LEGACY/");
                // Replace the ASCII name in both ZIP headers with the same-length GBK name 元谋人.
                byte[] legacyName = { 0xd4, 0xaa, 0xc4, 0xb1, 0xc8, 0xcb };
                for (int i = 0; i <= zipBytes.Length - placeholder.Length; i++)
                    if (zipBytes.AsSpan(i, placeholder.Length).SequenceEqual(placeholder))
                        Array.Copy(legacyName, 0, zipBytes, i, legacyName.Length);
                File.WriteAllBytes(legacy, zipBytes);
                var legacyImport = SongPackage.Import(legacy, charts);
                Check("legacy GBK directory name", File.Exists(Path.Combine(charts,
                    legacyImport.Folder, "元谋人", "Opening.vsc")));
#endif

                int directoryCount = Directory.GetDirectories(charts).Length;
                string rawVsp = Path.Combine(scratch, "Images.vsp");
                File.WriteAllText(rawVsp, "image declaration");
                Check("reject traversal, sidecar, and project-only archives", Rejected(Zip("Invalid.zip",
                    ("Opening.vsc", chart), ("../../escape.txt", "outside"))) && Rejected(rawVsp) &&
                    Rejected(Zip("Project.zip", ("vs-chart.json", "{}"))) &&
                    !File.Exists(Path.Combine(scratch, "escape.txt")) &&
                    Directory.GetDirectories(charts).Length == directoryCount &&
                    Directory.GetDirectories(scratch, "Charts.import-*").Length == 0);
            }
            finally { Directory.Delete(scratch, true); }
            sb.AppendLine("song package checks failed=" + failed);
        }

        static void CheckSongPackCategories(StringBuilder sb)
        {
            int failed = 0;
            string scratch = Path.Combine(Path.GetTempPath(), "IcSongPackInfo_" + Guid.NewGuid().ToString("N"));
            string primary = Path.Combine(scratch, "Charts"), secondary = Path.Combine(scratch, "Steam");
            const string manifest = "{\"name\":\"Shared \\\"Pack\\\"\",\"description\":\"\\u66f2\\u5305\"," +
                "\"color1\":16771253,\"color2\":11787741,\"songs\":[9000]}";

            void Put(string root, string relative, string contents)
            {
                string path = Path.Combine(root, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, contents);
            }

            void Check(string label, bool ok)
            {
                if (!ok) failed++;
                sb.AppendLine("SONGPACKINFO " + label + " -> " + (ok ? "ok" : "FAIL"));
            }

            try
            {
                Put(primary, "Bread/songpack_info.json", manifest);
                Put(primary, "Bread/Alpha/Opening.vsc", "");
                Put(secondary, "Bread/songpack_info.json", "{\"name\":\"Lower priority\"}");
                Put(secondary, "Bread/Alpha/Opening.icc", "");
                Put(secondary, "Bread/Beta/Finale.vsc", "");
                Put(secondary, "Other/songpack_info.json", manifest);
                Put(secondary, "Other/Gamma/Opening.vsc", "");
                Put(secondary, "Broken/songpack_info.json", "invalid JSON");
                Put(secondary, "Broken/Delta/Opening.vsc", "");
                Put(secondary, "Solo/Opening.vsc", "");
                Put(secondary, "Empty/songpack_info.json", "{\"name\":\"Empty pack\"}");
                var songs = ChartLibrary.Scan(new[] { primary, secondary });
                var query = new SongQuery { PackId = "bread" };
                var bread = query.Apply(songs);
                var alpha = bread.FirstOrDefault(s => s.FolderRel == "Bread/Alpha");
                Check("folder membership and metadata across roots", bread.Count == 2 &&
                    bread.All(s => s.Pack == alpha?.Pack) && alpha?.Pack?.Name == "Shared \"Pack\"" &&
                    alpha.Pack.Description == "曲包" && alpha.Pack.Color1 == 16771253 &&
                    alpha.Pack.Color2 == 11787741 && Path.GetExtension(alpha.ChartPathOf("Opening")) == ".icc");

                var categories = SongQuery.CollectPacks(songs);
                Check("same names stay separate and empty folders do not add categories", categories.Count == 2 &&
                    categories[0].Id == "Bread" && categories[1].Id == "Other");
                query.Search = "beta";
                query.Difficulty = "finale";
                Check("pack combines with text and difficulty filters", query.Apply(songs).Count == 1);
                query.Search = query.Difficulty = string.Empty;
                query.PackId = string.Empty;
                Check("unpacked charts include loose songs and invalid manifests", query.Apply(songs).Count == 2);
                query.PackId = null;
                Check("all songs includes packed and unpacked charts", query.Apply(songs).Count == 5);
            }
            finally { Directory.Delete(scratch, true); }
            sb.AppendLine("song pack category checks failed=" + failed);
        }

        /// <summary>
        /// Item 8: song-select preview resolution. The reference chain is
        /// <c>info.json:preview_id -&gt; preview.ogg -&gt; audio_id</c> (and <c>audio_id</c> itself is
        /// <c>info.json:audio_id -&gt; music.ogg -&gt; first ogg</c>), see
        /// <c>gml_GlobalScript_load_custom_song_info.gml</c>. Only file names matter here, so the
        /// fixtures are empty files.
        /// </summary>
        static void CheckSongPreview(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcPreviewTest_" + Guid.NewGuid().ToString("N"));
            string songsRoot = Path.Combine(root, "Custom Songs");
            try
            {
                MakePreviewSongFixture(songsRoot, "Alpha", "{\"name\":\"Alpha\"}", "ENCORE.vsc",
                    "preview.ogg", "music.ogg");
                MakePreviewSongFixture(songsRoot, "Bravo", "{\"name\":\"Bravo\"}", "ENCORE.vsc",
                    "music.ogg");
                MakePreviewSongFixture(songsRoot, "Charlie",
                    "{\"name\":\"Charlie\",\"audio_id\":\"music2.ogg\",\"preview_id\":\"preview2.ogg\"}",
                    "ENCORE.vsc", "music.ogg", "music2.ogg", "preview.ogg", "preview2.ogg");
                MakePreviewSongFixture(songsRoot, "Delta",
                    "{\"name\":\"Delta\",\"preview_id\":\"missing.ogg\"}", "ENCORE.vsc",
                    "preview.ogg", "music.ogg");
                MakePreviewSongFixture(songsRoot, "Echo", "{\"name\":\"Echo\"}", "ENCORE.vsc",
                    "other.ogg");
                MakePreviewSongFixture(songsRoot, "Foxtrot", "{\"name\":\"Foxtrot\"}", "ENCORE.vsc");

                var songs = ChartLibrary.Scan(songsRoot);
                SongEntry Find(string folder) => songs.FirstOrDefault(s => s.FolderRel == folder);

                bool dedicated = Name(Find("Alpha")?.PreviewPath) == "preview.ogg";
                bool fallbackMusic = Name(Find("Bravo")?.PreviewPath) == "music.ogg";
                bool declaredBoth = Name(Find("Charlie")?.PreviewPath) == "preview2.ogg"
                                    && string.Equals(Find("Charlie")?.Audio, "music2.ogg",
                                        StringComparison.OrdinalIgnoreCase);
                bool missingDeclared = Name(Find("Delta")?.PreviewPath) == "preview.ogg";
                bool firstOgg = Name(Find("Echo")?.PreviewPath) == "other.ogg";
                bool none = Find("Foxtrot") != null && Find("Foxtrot").PreviewPath == null;
                if (!dedicated) fail++;
                if (!fallbackMusic) fail++;
                if (!declaredBoth) fail++;
                if (!missingDeclared) fail++;
                if (!firstOgg) fail++;
                if (!none) fail++;
                sb.AppendLine(string.Format(
                    "PREVIEW resolve dedicated={0} fallback={1} declared={2} stale={3} first={4} none={5} -> {6}",
                    dedicated, fallbackMusic, declaredBoth, missingDeclared, firstOgg, none,
                    fail == 0 ? "ok" : "FAIL"));

                // nested packs ("Pack/Song") must join through the same helper the game uses
                string nestedDir = Path.Combine(songsRoot, "Pack", "Song");
                Directory.CreateDirectory(nestedDir);
                File.WriteAllText(Path.Combine(nestedDir, "preview.ogg"), string.Empty);
                string joined = PreviewTrack.PathFor(songsRoot, "Pack/Song", "preview.ogg");
                bool nestedJoin = string.Equals(joined, Path.Combine(nestedDir, "preview.ogg"),
                    StringComparison.OrdinalIgnoreCase);
                bool musicDefault = string.Equals(PreviewTrack.PathFor(songsRoot, "Bravo", null),
                    Path.Combine(songsRoot, "Bravo", "music.ogg"), StringComparison.OrdinalIgnoreCase);
                bool dedicatedFlag = PreviewTrack.IsDedicatedPreview(joined)
                                     && !PreviewTrack.IsDedicatedPreview(
                                         Path.Combine(songsRoot, "Bravo", "music.ogg"));
                if (!nestedJoin) fail++;
                if (!musicDefault) fail++;
                if (!dedicatedFlag) fail++;
                sb.AppendLine(string.Format(
                    "PREVIEW paths nested={0} musicDefault={1} dedicatedFlag={2} -> {3}",
                    nestedJoin, musicDefault, dedicatedFlag, fail == 0 ? "ok" : "FAIL"));

                // the real library: every preview path must exist on disk, and daikirai is the one
                // song whose info.json renames both files (music2.ogg / preview2.ogg)
                var library = ChartLibrary.Scan(ChartLibrary.DefaultRoot);
                int withPreview = 0, missing = 0;
                foreach (var song in library)
                {
                    if (song.PreviewPath == null) continue;
                    withPreview++;
                    if (!File.Exists(song.PreviewPath)) missing++;
                }
                var daikirai = library.FirstOrDefault(s => s.FolderRel.EndsWith("daikirai",
                    StringComparison.OrdinalIgnoreCase));
                bool renamed = daikirai != null && Name(daikirai.PreviewPath) == "preview2.ogg"
                               && string.Equals(daikirai.Audio, "music2.ogg",
                                   StringComparison.OrdinalIgnoreCase);
                if (missing > 0) fail++;
                if (!renamed) fail++;
                sb.AppendLine(string.Format(
                    "PREVIEW library songs={0} withPreview={1} missing={2} daikirai={3} -> {4}",
                    library.Count, withPreview, missing, renamed, fail == 0 ? "ok" : "FAIL"));
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (Exception) { /* temp cleanup only */ }
            }

            sb.AppendLine("song preview checks failed=" + fail);
        }

        /// <summary>
        /// Two song roots merged into one library, and the .icc/.vsc arbitration that goes with it:
        /// .icc wins inside a folder and across roots, .vsc still works alone, and an earlier root
        /// wins when both sides use the same extension.
        /// </summary>
        static void CheckChartSources(StringBuilder sb)
        {
            int fail = 0;
            string root = Path.Combine(Path.GetTempPath(), "IcSourcesTest_" + Guid.NewGuid().ToString("N"));
            string local = Path.Combine(root, "Charts");
            string steam = Path.Combine(root, "Custom Songs");
            try
            {
                // Alpha lives in both roots: the local copy only has ENCORE.icc, Steam has the rest
                MakePreviewSongFixture(local, "Alpha", null, "ENCORE.icc");
                File.WriteAllText(Path.Combine(local, "Alpha", "ENCORE.icc"), "LOCAL-ICC\n", Encoding.UTF8);
                MakePreviewSongFixture(steam, "Alpha",
                    "{\"name\":\"Alpha Steam\",\"bpm_display\":\"180\"}",
                    "ENCORE.vsc", "FINALE.vsc", "music.ogg", "jacket.png");
                File.WriteAllText(Path.Combine(steam, "Alpha", "ENCORE.vsc"), "STEAM-VSC\n", Encoding.UTF8);

                // Bravo: both extensions in one folder -> .icc wins
                MakePreviewSongFixture(steam, "Bravo", "{\"name\":\"Bravo\"}",
                    "ENCORE.vsc", "ENCORE.icc", "music.ogg");

                // Charlie: legacy only
                MakePreviewSongFixture(steam, "Charlie", "{\"name\":\"Charlie\"}", "FINALE.vsc");

                // Delta: nested pack, Steam only
                MakePreviewSongFixture(steam, "Pack/Delta", "{\"name\":\"Delta\"}", "SHATTER.vsc");

                // Echo: local only
                MakePreviewSongFixture(local, "Echo", "{\"name\":\"Echo\"}", "ENCORE.icc");

                // Foxtrot: same extension in both roots -> earlier root (local) wins
                MakePreviewSongFixture(local, "Foxtrot", "{\"name\":\"Foxtrot\"}", "ENCORE.icc");
                File.WriteAllText(Path.Combine(local, "Foxtrot", "ENCORE.icc"), "LOCAL-WINS\n", Encoding.UTF8);
                MakePreviewSongFixture(steam, "Foxtrot", "{\"name\":\"Foxtrot / Steam\"}", "ENCORE.icc");
                File.WriteAllText(Path.Combine(steam, "Foxtrot", "ENCORE.icc"), "STEAM-LOSES\n", Encoding.UTF8);

                var merged = ChartLibrary.Scan(new[] { local, steam });
                SongEntry Find(string folder) => merged.FirstOrDefault(s => s.FolderRel == folder);

                SongEntry alpha = Find("Alpha");
                bool oneEntry = merged.Count(s => s.FolderRel == "Alpha") == 1;
                bool union = alpha != null && alpha.Difficulties.Count == 2
                             && alpha.Difficulties.Contains("ENCORE") && alpha.Difficulties.Contains("FINALE");
                bool iccAcrossRoots = alpha != null && Ext(alpha.ChartPathOf("ENCORE")) == ".icc"
                                      && File.ReadAllText(alpha.ChartPathOf("ENCORE")).StartsWith("LOCAL-ICC");
                bool vscKept = alpha != null && Ext(alpha.ChartPathOf("FINALE")) == ".vsc";
                bool metadata = alpha != null && alpha.Title == "Alpha Steam" && alpha.BpmDisplay == "180";
                bool audioFromLater = alpha != null && Ext(alpha.AudioPath) == ".ogg" && File.Exists(alpha.AudioPath);
                bool twoFolders = alpha != null && alpha.Folders.Count == 2;
                bool jacketMerged = alpha != null && Ext(alpha.JacketPath) == ".png";
                if (!oneEntry) fail++;
                if (!union) fail++;
                if (!iccAcrossRoots) fail++;
                if (!vscKept) fail++;
                if (!metadata) fail++;
                if (!audioFromLater) fail++;
                if (!twoFolders) fail++;
                if (!jacketMerged) fail++;
                sb.AppendLine(string.Format(
                    "SOURCES merge one={0} union={1} icc={2} vsc={3} meta={4} audio={5} folders={6} jacket={7} -> {8}",
                    oneEntry, union, iccAcrossRoots, vscKept, metadata, audioFromLater, twoFolders,
                    jacketMerged, fail == 0 ? "ok" : "FAIL"));

                SongEntry bravo = Find("Bravo");
                bool iccWinsInside = bravo != null && Ext(bravo.ChartPathOf("ENCORE")) == ".icc"
                                     && bravo.Difficulties.Count == 1;
                SongEntry charlie = Find("Charlie");
                bool legacyWorks = charlie != null && Ext(charlie.ChartPathOf("FINALE")) == ".vsc"
                                   && charlie.Difficulties.Count == 1;
                SongEntry delta = Find("Pack/Delta");
                bool nested = delta != null && delta.Difficulties.Count == 1;
                SongEntry echo = Find("Echo");
                bool localOnly = echo != null && Ext(echo.ChartPathOf("ENCORE")) == ".icc";
                SongEntry foxtrot = Find("Foxtrot");
                bool earlierRootWins = foxtrot != null
                                       && File.ReadAllText(foxtrot.ChartPathOf("ENCORE")).StartsWith("LOCAL-WINS")
                                       && foxtrot.Folders.Count == 2;
                if (!iccWinsInside) fail++;
                if (!legacyWorks) fail++;
                if (!nested) fail++;
                if (!localOnly) fail++;
                if (!earlierRootWins) fail++;
                sb.AppendLine(string.Format(
                    "SOURCES icc-in-folder={0} legacy={1} nested={2} local={3} rootOrder={4} -> {5}",
                    iccWinsInside, legacyWorks, nested, localOnly, earlierRootWins,
                    fail == 0 ? "ok" : "FAIL"));

                bool sorted = true;
                for (int i = 1; i < merged.Count; i++)
                    if (string.Compare(merged[i - 1].FolderRel, merged[i].FolderRel,
                            StringComparison.OrdinalIgnoreCase) > 0) sorted = false;
                bool singleRoot = ChartLibrary.Scan(steam).Count == 5;
                bool extensions = ChartLibrary.IsChartFile("a.icc") && ChartLibrary.IsChartFile("a.VSC")
                                  && !ChartLibrary.IsChartFile("a.vsm")
                                  && ChartLibrary.IsChartFile(ChartLibrary.DifficultyPath(echo, "ENCORE"));
                if (!sorted) fail++;
                if (!singleRoot) fail++;
                if (!extensions) fail++;
                sb.AppendLine(string.Format(
                    "SOURCES sorted={0} singleRoot={1} extensions={2} count={3} -> {4}",
                    sorted, singleRoot, extensions, merged.Count, fail == 0 ? "ok" : "FAIL"));

                var app = new App.AppController(new[] { local, steam });
                bool mergedApp = app.Songs.Count == merged.Count
                                 && app.ChartRoots.Count == 2
                                 && string.Equals(app.ChartsRoot, local, StringComparison.OrdinalIgnoreCase);
                bool remerged = app.ReloadLibrary(new[] { steam }) && app.ChartRoots.Count == 1
                                && string.Equals(app.ChartsRoot, steam, StringComparison.OrdinalIgnoreCase)
                                && app.Songs.Count == 5;
                if (!mergedApp) fail++;
                if (!remerged) fail++;
                sb.AppendLine(string.Format(
                    "SOURCES controller merged={0} reload={1} songs={2} roots={3} -> {4}",
                    mergedApp, remerged, app.Songs.Count, app.ChartRoots.Count, fail == 0 ? "ok" : "FAIL"));
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (Exception) { /* temp cleanup only */ }
            }

            sb.AppendLine("chart source checks failed=" + fail);
        }

        static string Ext(string path)
        {
            return string.IsNullOrEmpty(path) ? string.Empty : Path.GetExtension(path).ToLowerInvariant();
        }

        static string Name(string path)
        {
            return string.IsNullOrEmpty(path) ? string.Empty : Path.GetFileName(path);
        }

        static void MakePreviewSongFixture(string songsRoot, string folder, string infoJson,
            params string[] files)
        {
            string dir = Path.Combine(songsRoot, folder);
            Directory.CreateDirectory(dir);
            if (!string.IsNullOrEmpty(infoJson))
                File.WriteAllText(Path.Combine(dir, "info.json"), infoJson, new UTF8Encoding(false));
            foreach (string file in files)
            {
                string path = Path.Combine(dir, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? dir);
                File.WriteAllText(path, string.Empty);
            }
        }

        public static void RunVelocityChecks()
        {
            foreach (double offset in new[] { -19.0, 0.0, 19.0 })
            foreach (double velocity in new[] { -10.0, 0, .5, 1, 2, 10, 100 })
            {
                var motion = Play.NoteMotionSampler.Legacy(1000-offset,9,0,0,3,0);
                motion.Velocity = velocity;
                double d = offset - motion.CalibrationLeadMs(0,offset);
                double expected = 144 - offset*.1*motion.ScrollSpeed*Math.Clamp(velocity,-1.0,1.0);
                if (Math.Abs(motion.Y(d,0)-expected)>1e-6 ||
                    Math.Abs(motion.YWide(d,0,0,3)-expected)>1e-6 || motion.Y(0,0)!=144)
                    throw new InvalidOperationException("velocity calibration "+velocity);
                motion.FreezeTimeMs=123;
                if (motion.CalibrationLeadMs(0,offset)!=0) throw new InvalidOperationException("freeze");
            }
            RunJudgementChecks();
            Debug.Log("Velocity calibration and judgement checks passed");
        }

        public static void RunJudgementChecks()
        {
            RunCalibrationChecks();
            var settings = new App.AppSettings { JudgementStyle = 2, TextJudgements = true };
            var save = new App.SaveData();
            save.ReadSettings(settings.Clone());
            var restored = new App.AppSettings();
            save.WriteSettings(restored);
            if (restored.JudgementStyle != 2 || !restored.TextJudgements)
                throw new InvalidOperationException("Judgement options failed to round-trip");
            var session = new Play.PlaySession();
            session.Lanes[0].Add(new Play.LaneNote { Ms = 100, Kind = Play.NoteKind.Chip });
            var keys = new[] { true, false, false, false };
            session.Update(55, keys, keys);
            if (session.JudgementsThisUpdate.Count != 1 || !session.JudgementsThisUpdate[0].TimedPress ||
                session.LastUpdateMs - session.JudgementsThisUpdate[0].NoteMs != -45)
                throw new InvalidOperationException("Manual chip timing");
            var feedback = new Play.JudgementFeedback();
            var hit = new Play.JudgedHit(Play.Judge.Crit, 0, Play.HitKind.Chip, 1, true, true, true, 100, timedPress: true);
            feedback.Record(hit, 100, -35, 35);
            feedback.Record(hit, 200, 70, 35);
            feedback.Record(new Play.JudgedHit(Play.Judge.Miss, 1, Play.HitKind.HoldTail, 0, false, false, false, 300),
                300, 0, 35);
            if (feedback.ComboAt != 200 || feedback.Marks.Count != 2 ||
                feedback.Marks[0].Offset != -7 || feedback.Marks[1].Offset != 14 ||
                Play.JudgementFeedback.Pop(250) != 1.00390625f ||
                Play.JudgementFeedback.LegacyY(250) != 24.09375f ||
                Play.JudgementFeedback.ComboOffset(500) != .09375f ||
                Play.JudgementFeedback.TextAlpha(2000) != 1 || Play.JudgementFeedback.TextAlpha(2167) != 0 ||
                Math.Abs(Play.JudgementFeedback.MarkAlpha(1000) - 1f / 3) > .0001)
                throw new InvalidOperationException("Judgement animation or timing marks");
            feedback.Advance(1300);
            if (feedback.Marks.Count != 1) throw new InvalidOperationException("Graph expiry");
            feedback.Advance(0);
            if (feedback.Marks.Count != 0) throw new InvalidOperationException("Graph rewind");
            Debug.Log("Judgement feedback checks passed");
        }

        /// <summary>
        /// Item 9: the timing calibration maths, ported from <c>obj_timing_calibration</c>:
        /// 0.5 s beats, five per loop, the fourth beat is the target, only its ±500 ms window counts,
        /// the last eight samples are averaged and floored, and both phases write their own offset.
        /// </summary>
        public static void RunCalibrationChecks()
        {
            var report = new StringBuilder();
            CheckSettingsLayout(report);
            CheckCalibration(report);
            string results = report.ToString();
            Debug.Log(results);
            if (!results.Contains("settings layout checks failed=0") ||
                !results.Contains("timing calibration checks failed=0"))
                throw new InvalidOperationException(results);
        }

        static void CheckCalibration(StringBuilder sb)
        {
            int fail = 0;
            var session = new Play.CalibrationSession();
            bool constants = Math.Abs(Play.CalibrationSession.BeatMs - 500.0) < 1e-9
                             && Play.CalibrationSession.BeatsPerLoop == 5
                             && Play.CalibrationSession.TargetBeat == 3
                             && Play.CalibrationSession.MaxSamples == 8;

            session.Begin(Play.CalibrationSession.Phase.Timing, 0.0);
            var buffer = new List<double>();
            session.PullTicks(0.0, 120.0, buffer);
            bool firstTick = buffer.Count == 1 && Math.Abs(buffer[0]) < 1e-9;
            bool spacing = session.PullTicks(390,120,buffer)==1 && buffer[0]==500 &&
                session.PullTicks(890,120,buffer)==1 && buffer[0]==1000 &&
                session.PullTicks(1390,120,buffer)==1 && session.IsTargetClick(buffer[0]) &&
                session.PullTicks(1890,120,buffer)==0 && session.PullTicks(2000,120,buffer)==0 &&
                session.PullTicks(2390,120,buffer)==1 && buffer[0]==2500 && !session.IsTargetClick(buffer[0]);
            session.Begin(Play.CalibrationSession.Phase.Timing,350.2);
            bool lead = session.LitDots(200)==0 && session.PullTicks(240,120,buffer)==1;
            var sounds = new List<double>(buffer);
            for (double now=257; now<5100; now+=17)
            {
                session.PullTicks(now,120,buffer);
                sounds.AddRange(buffer);
            }
            bool rhythm = sounds.Count==8 && sounds.Count(session.IsTargetClick)==2 &&
                Math.Abs(sounds[4]-sounds[3]-1000)<.001;
            bool stall = session.PullTicks(10750,120,buffer)==1 && Math.Abs(buffer[0]-10850.2)<.001;
            session.SetOffsets(26,-12);
            session.Confirm(12000);
            bool silent = session.PullTicks(12000,3000,buffer)==0 && session.Confirm(13000) &&
                session.TimingOffsetMs==26 && session.VisualOffsetMs==-12;
            if (!lead || !rhythm || !stall || !silent) fail++;
            sb.AppendLine($"CALIBRATION lead={lead} rhythm={rhythm} stall={stall} silent={silent}");
            session.Begin(Play.CalibrationSession.Phase.Timing, 0.0);
            if (!constants) fail++;
            if (!firstTick) fail++;
            if (!spacing) fail++;

            // press window: -500..+500 around the fourth beat
            bool early = session.Press(1490.0) && Math.Abs(session.LastDiffMs + 10.0) < 1e-9;
            bool late = session.Press(1510.0) && Math.Abs(session.LastDiffMs - 10.0) < 1e-9;
            bool tooEarly = !session.Press(1000.0);
            bool tooLate = !session.Press(2100.0);
            bool offWindow = session.SampleCount == 2;
            if (!early) fail++;
            if (!late) fail++;
            if (!tooEarly) fail++;
            if (!tooLate) fail++;
            if (!offWindow) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "CALIBRATION window early={0:0} late={1:0} earlyRejected={2} lateRejected={3} samples={4} -> {5}",
                -10.0, 10.0, tooEarly, tooLate, session.SampleCount, fail == 0 ? "ok" : "FAIL"));

            // last eight samples win (+3..+10 -> mean 6.5), and the average is floored like floor(timingOffset)
            session.Begin(Play.CalibrationSession.Phase.Timing, 0.0);
            for (int i = 1; i <= 10; i++)
                session.Press(1500.0 + i);   // +1 .. +10 ms, the first two are dropped
            bool rolling = session.SampleCount == 8
                           && Math.Abs(session.RawAverageMs - 6.5) < 1e-9;
            bool floored = !session.Confirm(3000.0)
                           && Math.Abs(session.TimingOffsetMs - 6.0) < 1e-9
                           && session.Current == Play.CalibrationSession.Phase.Visual
                           && session.SampleCount == 0;
            if (!rolling) fail++;
            if (!floored) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "CALIBRATION average samples={0} mean={1:0.0} timing={2:0} phase={3} -> {4}",
                session.SampleCount, 6.5, session.TimingOffsetMs, session.Current,
                rolling && floored ? "ok" : "FAIL"));

            // floor() keeps the original's truncation for negative means too
            session.Begin(Play.CalibrationSession.Phase.Timing, 0.0);
            session.Press(1490.5);
            session.Press(1490.5);
            bool negativeFloor = !session.Confirm(3000.0)
                                 && Math.Abs(session.TimingOffsetMs + 10.0) < 1e-9; // floor(-9.5)
            if (!negativeFloor) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "CALIBRATION negative floor(-9.5)={0:0} -> {1}",
                session.TimingOffsetMs, negativeFloor ? "ok" : "FAIL"));

            // visual phase: same maths, silent, then finishes
            session.Begin(Play.CalibrationSession.Phase.Visual, 0.0);
            session.Press(1480.0);
            session.Press(1480.0);
            bool finished = session.Confirm(1700.0)
                            && Math.Abs(session.VisualOffsetMs + 20.0) < 1e-9
                            && session.Current == Play.CalibrationSession.Phase.Done;
            bool noTicksAfterDone = session.PullTicks(9999.0, 120.0, buffer) == 0;
            if (!finished) fail++;
            if (!noTicksAfterDone) fail++;

            // Clearing a measurement must preserve the last confirmed value.
            session.Begin(Play.CalibrationSession.Phase.Timing, 0.0);
            session.Press(1490.0);
            double previous = session.TimingOffsetMs;
            session.Reset();
            bool reset = session.SampleCount == 0 && session.TimingOffsetMs == previous;
            if (!reset) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "CALIBRATION visual finished={0} visual={1:0} reset={2} -> {3}",
                finished, session.VisualOffsetMs, reset, finished && reset ? "ok" : "FAIL"));

            // the pip / sweep readouts the view draws
            session.Begin(Play.CalibrationSession.Phase.Visual, 0.0);
            bool pips = session.LitDots(100.0) == 1
                        && session.LitDots(1100.0) == 3
                        && session.LitDots(1500.0) == 4
                        && session.LitDots(2000.0) == 0
                        && session.LitDots(2600.0) == 1;
            bool sweep = Math.Abs(session.SweepFraction(750.0) - 0.5) < 1e-9
                         && Math.Abs(session.SweepFraction(1500.0) - 1.0) < 1e-9
                         && Math.Abs(session.SweepFraction(0.0)) < 1e-9
                         && Math.Abs(session.SweepFraction(2400.0)) < 1e-9;
            bool target = Math.Abs(session.TargetTime(1400.0) - 1500.0) < 1e-9
                          && Math.Abs(session.TargetTime(2600.0) - 4000.0) < 1e-9;
            if (!pips) fail++;
            if (!sweep) fail++;
            if (!target) fail++;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "CALIBRATION view pips={0} sweep={1} target={2} -> {3}",
                pips, sweep, target, pips && sweep && target ? "ok" : "FAIL"));

            sb.AppendLine("timing calibration checks failed=" + fail);
        }

        /// <summary>
        /// fieldrot (IC extension): clockwise degrees that rotate the whole note layer around the
        /// judgement line midpoint. Rendering-only, so the assertions cover the sampled value, the
        /// pivot maths and the sprite-angle sign (judgement itself never sees the value).
        /// </summary>
        static void CheckFieldRotation(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });

            var none = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,0,linear,_,1,notealp,-1\n", chart, 120);
            var hold = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,0,linear,_,90,fieldrot,-1\n", chart, 120);
            var tween = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,4,linear,0,180,fieldrot,-1\n", chart, 120);

            double defaultValue = Play.NoteMotionSampler.Sample(none, 1000, 1).FieldRotation;
            double heldValue = Play.NoteMotionSampler.Sample(hold, 1000, 1).FieldRotation;
            double tweenStart = Play.NoteMotionSampler.Sample(tween, 1000, 1, null, null, 0).FieldRotation;
            double tweenMid = Play.NoteMotionSampler.Sample(tween, 1000, 1).FieldRotation;
            double tweenEnd = Play.NoteMotionSampler.Sample(tween, 1000, 1, null, null, 2000).FieldRotation;
            // the mod time (gimmick clock) drives it, not the scroll time
            bool sampled = Math.Abs(defaultValue) < 1e-9
                           && Math.Abs(heldValue - 90.0) < 1e-9
                           && Math.Abs(tweenStart) < 1e-6
                           && Math.Abs(tweenEnd - 180.0) < 1e-6
                           && tweenMid > 1.0 && tweenMid < 179.0;
            if (!sampled) fail++;

            Play.NoteFieldRotation.Rotate(101.0, 36.0, 100.0, 36.0, 0.0, out double x0, out double y0);
            Play.NoteFieldRotation.Rotate(101.0, 36.0, 100.0, 36.0, 90.0, out double x90, out double y90);
            Play.NoteFieldRotation.Rotate(101.0, 36.0, 100.0, 36.0, 180.0, out double x180, out double y180);
            Play.NoteFieldRotation.Rotate(101.0, 36.0, 100.0, 36.0, -90.0, out double xNeg, out double yNeg);
            Play.NoteFieldRotation.Rotate(100.0, 36.0, 100.0, 36.0, 137.0, out double xPivot, out double yPivot);
            Play.NoteFieldRotation.Rotate(101.0, 36.0, 100.0, 36.0, double.NaN, out double xNaN, out double yNaN);
            bool clockwise = Math.Abs(x0 - 101.0) < 1e-9 && Math.Abs(y0 - 36.0) < 1e-9
                             && Math.Abs(x90 - 100.0) < 1e-9 && Math.Abs(y90 - 35.0) < 1e-9
                             && Math.Abs(x180 - 99.0) < 1e-9 && Math.Abs(y180 - 36.0) < 1e-9
                             && Math.Abs(xNeg - 100.0) < 1e-9 && Math.Abs(yNeg - 37.0) < 1e-9
                             && Math.Abs(xPivot - 100.0) < 1e-9 && Math.Abs(yPivot - 36.0) < 1e-9
                             && Math.Abs(xNaN - 101.0) < 1e-9 && Math.Abs(yNaN - 36.0) < 1e-9;
            if (!clockwise) fail++;

            bool spriteAngle = Math.Abs(Play.NoteFieldRotation.SpriteAngle(90.0) + 90f) < 1e-6
                               && Math.Abs(Play.NoteFieldRotation.SpriteAngle(-45.0) - 45f) < 1e-6
                               && Math.Abs(Play.NoteFieldRotation.SpriteAngle(double.NaN)) < 1e-9;
            bool pivot = Math.Abs(Play.NoteFieldRotation.DefaultPivotX - 160.5) < 1e-9
                         && Math.Abs(Play.NoteFieldRotation.PivotYOf(144.0) - 36.0) < 1e-9;
            if (!spriteAngle) fail++;
            if (!pivot) fail++;

            // fieldrotgroupN / fieldrotindN are additive on top of the base track
            var groupChart = VscParser.Parse("timinggroup(id=2){\n  0,0,0\n}\n");
            var layered = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,10,10,fieldrot,-1\n"
                + "0,0,linear,5,5,fieldrotgroup2,-1\n"
                + "0,0,linear,90,90,fieldrotind3,-1\n", groupChart, 120, 1);
            var layeredSnap = new Play.NoteMotionSnapshot();
            Play.NoteMotionSampler.SampleInto(layeredSnap, layered, 0, 1, null, groupChart);
            bool composed = Math.Abs(layeredSnap.FieldRotationFor(0, 0) - 10.0) < 1e-9
                            && Math.Abs(layeredSnap.FieldRotationFor(3, 0) - 100.0) < 1e-9
                            && Math.Abs(layeredSnap.FieldRotationFor(0, 2) - 15.0) < 1e-9
                            && Math.Abs(layeredSnap.FieldRotationFor(3, 2) - 105.0) < 1e-9
                            && Math.Abs(layeredSnap.FieldRotationFor(9, 2) - 15.0) < 1e-9;
            bool groupMissingWarn = VsmTimeline.Parse(
                    "0,0,linear,0,0,fieldrotgroup9,-1\n", groupChart, 120, 1)
                .Warnings.Exists(w => w.Contains("missing timinggroup 9"));
            // lane x group ("fieldrotind3group2") is intentionally unsupported and must warn
            bool laneGroupWarn = VsmTimeline.Parse(
                    "0,0,linear,0,0,fieldrotind3group2,-1\n", groupChart, 120, 1)
                .Warnings.Exists(w => w.Contains("not a group-scoped mod"));
            bool indDefault = Math.Abs(Play.NoteMotionSampler.Sample(hold, 0, 1).FieldRotationFor(4, 0) - 90.0) < 1e-9;
            if (!composed) fail++;
            if (!groupMissingWarn) fail++;
            if (!laneGroupWarn) fail++;
            if (!indDefault) fail++;

            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "FIELDROT sample default={0:0.#} hold={1:0.#} tween={2:0.0}/{3:0.0}/{4:0.0} -> {5}",
                defaultValue, heldValue, tweenStart, tweenMid, tweenEnd, sampled ? "ok" : "FAIL"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "FIELDROT pivot cw90=({0:0},{1:0}) cw180=({2:0},{3:0}) ccw=({4:0},{5:0}) anchor={6} sprite={7} -> {8}",
                x90, y90, x180, y180, xNeg, yNeg, pivot, spriteAngle,
                clockwise && spriteAngle && pivot ? "ok" : "FAIL"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "FIELDROT layers base+group={0:0} base+lane={1:0} all={2:0} warn(missing)={3} warn(lane*group)={4} -> {5}",
                layeredSnap.FieldRotationFor(0, 2), layeredSnap.FieldRotationFor(3, 0),
                layeredSnap.FieldRotationFor(3, 2), groupMissingWarn, laneGroupWarn,
                composed && groupMissingWarn && laneGroupWarn && indDefault ? "ok" : "FAIL"));
            sb.AppendLine("field rotation checks failed=" + fail);
        }

        /// <summary>
        /// The shared note anchor: every hit effect resolves its position through
        /// <see cref="Play.NoteFieldGeometry"/>, which must agree with the note drawer's formula
        /// (lane base + X offset, mirrored Y, fieldrot) and carry the judged note's timinggroup.
        /// </summary>
        static void CheckNoteAnchor(StringBuilder sb)
        {
            int fail = 0;
            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });

            var plain = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,0,linear,_,1,notealp,-1\n", chart, 120);
            var plainSnap = Play.NoteMotionSampler.Sample(plain, 0, 1);
            Play.NoteFieldGeometry.TryScreen(plainSnap, 2, 0, 0, out double px, out double py,
                out float deg0);
            double expectedX = Play.NoteFieldLayout.BaseLaneX(2) + plainSnap.X(0, 2, 0);
            double expectedY = 180.0 - (Play.NoteFieldLayout.NoteAlignmentOffset
                + plainSnap.Y(0, 2, 0));
            bool parity = Math.Abs(px - expectedX) < 1e-9
                          && Math.Abs(py - expectedY) < 1e-9
                          && Math.Abs(deg0) < 1e-9;
            if (!parity) fail++;

            // 90 deg clockwise about the judge line midpoint: (126, y0) -> (160.5 + (y0 - 36), 70.5)
            var rot = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,0,linear,_,90,fieldrot,-1\n", chart, 120);
            var rotSnap = Play.NoteMotionSampler.Sample(rot, 0, 1);
            double y0 = 180.0 - (Play.NoteFieldLayout.NoteAlignmentOffset + rotSnap.Y(0, 0, 0));
            Play.NoteFieldGeometry.TryScreen(rotSnap, 0, 0, 0, out double rx, out double ry,
                out float rotDeg);
            bool direction = Math.Abs(rx - (160.5 + (y0 - 36.0))) < 1e-6
                             && Math.Abs(ry - 70.5) < 1e-6
                             && Math.Abs(rotDeg - 90.0) < 1e-6;
            if (!direction) fail++;

            // hit effects: y is the note's zero-error position (distance = 0), so yoffset still
            // moves the effect with the note while early/late presses cannot drag it vertically
            var shifted = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,40,yoffset,-1\n"
                + "0,0,linear,_,30,xoffset,-1\n", chart, 120);
            var shiftedSnap = Play.NoteMotionSampler.Sample(shifted, 1000, 1);
            double lineY = 180.0 - shiftedSnap.JudgementLineY;
            double idealY = 180.0 - shiftedSnap.Y(0.0, 1, 0);
            Play.NoteFieldGeometry.TryJudgeAnchor(shiftedSnap, 1, 0, -150.0,
                out double earlyX, out double earlyY, out _);
            Play.NoteFieldGeometry.TryJudgeAnchor(shiftedSnap, 1, 0, 0.0,
                out double centerX, out double centerY, out _);
            Play.NoteFieldGeometry.TryJudgeAnchor(shiftedSnap, 1, 0, 120.0,
                out double lateX, out double lateY, out _);
            bool onLine = Math.Abs(earlyY - idealY) < 1e-9
                          && Math.Abs(centerY - idealY) < 1e-9
                          && Math.Abs(lateY - idealY) < 1e-9
                          && Math.Abs(idealY - lineY) > 1.0;   // yoffset=40 really moves it
            bool stableX = Math.Abs(earlyX - centerX) < 1e-9
                           && Math.Abs(centerX - lateX) < 1e-9
                           && Math.Abs(centerX - (Play.NoteFieldLayout.BaseLaneX(1) + 30.0)) < 1e-9;
            if (!onLine) fail++;
            if (!stableX) fail++;

            // group + lane offsets reach the anchor: xoffsetgroupN shifts x, fieldrotindN adds angle
            var groupChart = VscParser.Parse("timinggroup(id=2){\n  0,0,0\n}\n");
            var layered = VsmTimeline.Parse(
                "!obj:obj_custom_gimmick\n"
                + "0,0,linear,_,40,xoffset,-1\n"
                + "0,0,linear,_,25,xoffsetgroup2,-1\n"
                + "0,0,linear,_,10,fieldrot,-1\n"
                + "0,0,linear,_,15,fieldrotind1,-1\n"
                + "0,0,linear,_,20,fieldrotgroup2,-1\n", groupChart, 120, 1);
            var layeredSnap = new Play.NoteMotionSnapshot();
            Play.NoteMotionSampler.SampleInto(layeredSnap, layered, 0, 1, null, groupChart);
            Play.NoteFieldGeometry.TryScreen(layeredSnap, 1, 0, 0, out double laneX, out _, out float laneDeg);
            Play.NoteFieldGeometry.TryScreen(layeredSnap, 1, 2, 0, out double groupX, out _, out float groupDeg);
            // rotation moves both anchors, so compare the unrotated X offsets and the angles themselves
            bool composed = Math.Abs(layeredSnap.X(0, 1, 2) - layeredSnap.X(0, 1, 0) - 25.0) < 1e-6
                            && Math.Abs(laneDeg - 25.0) < 1e-6
                            && Math.Abs(groupDeg - 45.0) < 1e-6;
            if (!composed) fail++;

            // JudgedHit carries the timinggroup so effects can resolve the right offsets
            var session = new Play.PlaySession { Autoplay = true };
            session.Build(groupChart, 240);
            int seenGroup = -1;
            for (double t = 0; t <= 2000; t += 1.0)
            {
                session.Update(t, new bool[4], new bool[4]);
                foreach (var hit in session.JudgementsThisUpdate) seenGroup = hit.GroupId;
            }
            bool groupCarried = seenGroup == 2;
            if (!groupCarried) fail++;

            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "NOTEANCHOR parity x={0:0.##} y={1:0.##} deg={2:0} -> {3}", px, py, deg0,
                parity ? "ok" : "FAIL"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "NOTEANCHOR rotate cw90=({0:0.##},{1:0.##}) deg={2:0} -> {3}", rx, ry, rotDeg,
                direction ? "ok" : "FAIL"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "NOTEANCHOR judge y(line)={0:0.##} y(ideal)={1:0.##} early={2:0.##} center={3:0.##} late={4:0.##} x={5:0.##}/{6:0.##}/{7:0.##} -> {8}",
                lineY, idealY, earlyY, centerY, lateY, earlyX, centerX, lateX,
                onLine && stableX ? "ok" : "FAIL"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "NOTEANCHOR layers laneX={0:0} groupX={1:0} laneDeg={2:0} groupDeg={3:0} judgedGroup={4} -> {5}",
                laneX, groupX, laneDeg, groupDeg, seenGroup,
                composed && groupCarried ? "ok" : "FAIL"));
            sb.AppendLine("note anchor checks failed=" + fail);
        }

        /// <summary>
        /// set_resolution (CSGMK): render-resolution multiplier on top of the 1280x720 surface.
        /// 1 is the default so charts without the track keep today's look; the gmk value is rounded
        /// and clamped to 1..8 like the reference's <c>obj_resolution_handler.scale_res</c>.
        /// </summary>
        static void CheckSetResolution(StringBuilder sb)
        {
            int fail = 0;
            bool defaults = Play.GimmickResolution.DefaultScale == 1
                            && Play.GimmickResolution.MinScale == 1
                            && Play.GimmickResolution.MaxScale == 8
                            && Play.ModDefaults.TryGet("set_resolution", out double stored)
                            && Math.Abs(stored - 1.0) < 1e-9;
            if (!defaults) fail++;

            bool normalizes = Play.GimmickResolution.Normalize(1) == 1
                              && Play.GimmickResolution.Normalize(2) == 2
                              && Play.GimmickResolution.Normalize(8) == 8
                              && Play.GimmickResolution.Normalize(0) == 1
                              && Play.GimmickResolution.Normalize(9) == 8
                              && Play.GimmickResolution.Normalize(2.6) == 3
                              && Play.GimmickResolution.Normalize(double.NaN) == 1;
            if (!normalizes) fail++;

            var chart = new VscChart();
            chart.Events.Add(new VscEvent { Ms = 0, Type = 3, Bpm = 120 });
            var plain = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,0,linear,_,1,notealp,-1\n", chart, 120);
            var raised = VsmTimeline.Parse("!obj:obj_custom_gimmick\n0,0,linear,_,3,set_resolution,-1\n", chart, 120);
            double plainValue = Play.ModRead.At(null, plain, "set_resolution", 0, Play.GimmickResolution.DefaultScale);
            double raisedValue = Play.ModRead.At(null, raised, "set_resolution", 0, Play.GimmickResolution.DefaultScale);
            bool sampled = Math.Abs(plainValue - 1.0) < 1e-9
                           && Play.GimmickResolution.Normalize(raisedValue) == 3;
            if (!sampled) fail++;

            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "SETRES default={0:0} track={1:0}->x{2} other={3:0}->x{4} -> {5}",
                Play.GimmickResolution.DefaultScale, raisedValue,
                Play.GimmickResolution.Normalize(raisedValue), plainValue,
                Play.GimmickResolution.Normalize(plainValue),
                defaults && normalizes && sampled ? "ok" : "FAIL"));
            sb.AppendLine("set resolution checks failed=" + fail);
        }

        struct Expect
        {
            public int Events;
            public int NoteCount;
        }

        static Dictionary<string, Expect> LoadOracle()
        {
            var map = new Dictionary<string, Expect>();
            string path = "Assets/StreamingAssets/oracle.tsv";
            if (!File.Exists(path)) return map;
            foreach (string line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
                string[] p = line.Split('\t');
                if (p.Length < 4) continue;
                map[p[0] + "/" + p[1]] = new Expect
                {
                    Events = int.Parse(p[2], CultureInfo.InvariantCulture),
                    NoteCount = int.Parse(p[3], CultureInfo.InvariantCulture),
                };
            }
            return map;
        }

        static double ParseBpm(string s)
        {
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return v;
            return 120;
        }
    }
}
