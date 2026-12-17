using System;
using InfinityCreating.View;
using UnityEngine;

namespace InfinityCreating
{
    public sealed partial class Game
    {
        GameObject previewStage;
        GameplayCamera previewCamera;
        PlayfieldView previewField;
        GimmickImageView previewImages;
        VspCatalog previewCatalog;
        VscChart previewChart;
        VsmTimeline previewTimeline;
        readonly Play.NoteMotionSnapshot previewMotion = new Play.NoteMotionSnapshot();
        string previewSource;
        double previewMs = double.NaN;

        bool previewTrapezoid, previewSkinChange, previewDistortEnabled, previewJacketGlow;
        double previewStart;
        BackgroundJacketCatalog previewJackets;
        BackgroundParticleView previewParticles;
        readonly ParticleGlowView previewGlow = new ParticleGlowView();
        readonly DistortedBackgroundView previewDistortion = new DistortedBackgroundView();
        readonly BackgroundZoomView previewZoom = new BackgroundZoomView();

        // Keep one lazy set of renderer pools across F2/F4 toggles, separate from gameplay.
        GameObject previewDecor;
        HudSpriteView previewHud;
        TextLayer previewText;
        GimmickCheckerLayer previewChecker;
        GimmickSlashLayer previewSlash;
        GimmickSideThingLayer previewSide;
        GimmickDfLayer previewDf;
        GimmickStarLayer previewStar;
        GimmickFireworkLayer previewFirework;
        GimmickPlauditeBurstLayer previewBurst;
        readonly System.Collections.Generic.List<Renderer> previewRenderers = new();

        void InitPreviewDecor()
        {
            previewDecor = new GameObject("GMK Preview Effects");
            previewDecor.SetActive(false);
            var parent = previewDecor.transform;
            parent.SetParent(transform, false);
            previewHud = new HudSpriteView(parent, skin, ContentRoot);
            previewText = new TextLayer(parent, ContentRoot);
            previewChecker = new GimmickCheckerLayer(parent, skin);
            previewSlash = new GimmickSlashLayer(parent);
            previewSide = new GimmickSideThingLayer(parent, skin);
            previewDf = new GimmickDfLayer(parent, skin);
            previewStar = new GimmickStarLayer(parent, skin);
            previewFirework = new GimmickFireworkLayer(parent, skin);
            previewParticles = new BackgroundParticleView(parent, skin, dustFrames);
            previewBurst = new GimmickPlauditeBurstLayer(parent, skin);
            previewChecker.SetVisible(true);
            previewSlash.SetVisible(true);
            previewSide.SetVisible(true);
            previewDf.SetVisible(true);
            previewStar.SetVisible(true);
            previewFirework.SetVisible(true);
            previewBurst.SetVisible(true);
        }

        void RenderPreviewDecor(double ms)
        {
            previewParticles.SetDensity(settings.BackgroundParticleDensity);
            previewParticles.Render(ms, previewStart);
            previewChecker.Render(previewTimeline, ms);
            previewSlash.Render(previewTimeline, ms);
            previewSide.Render(previewTimeline, ms);
            previewDf.Render(previewTimeline, ms);
            previewStar.Render(previewTimeline, ms);
            previewFirework.Render(previewTimeline, ms);
            previewBurst.RenderPreview(previewTimeline, ms);
        }

        Play.EditorAutoplay previewRun;
        readonly Play.NoteMotionSnapshot previewHitMotion = new Play.NoteMotionSnapshot();
        readonly double[] previewRelease = new double[4];
        Transform previewHits;
        HitParticles previewSparks;
        HitBoxLayer previewBoxes;
        PressIndicatorLayer previewBeams;
        HudState previewScore;

        void RenderPreviewHits(double ms, bool rebuild)
        {
            double from = previewMs;
            if (rebuild || !double.IsFinite(from) || ms < from || ms - from >= 500)
            {
                from = ms - 500;
                previewSparks.Clear();
                previewBoxes.Clear();
                previewBeams.Clear(from);
                Array.Fill(previewRelease, double.NegativeInfinity);
            }
            int last = previewRun.At(ms);
            double sampledAt = double.NaN;
            for (int i = previewRun.At(from) + 1; i <= last; i++)
            {
                var frame = previewRun[i];
                var hit = frame.Hit;
                double t = frame.Ms;
                if (sampledAt != t)
                {
                    Play.NoteMotionSampler.SampleInto(previewHitMotion, previewTimeline, t,
                        settings.NoteSpeed, null, previewChart);
                    sampledAt = t;
                }
                EmitFieldHit(previewField, previewHitMotion, hit, t);
                if (hit.Lane >= 0 && hit.Lane < 4 && hit.Kind != Play.HitKind.HoldTick)
                {
                    int lane = hit.Lane;
                    if (previewRelease[lane] <= t)
                        previewBeams.SetPressed(lane, false, previewRelease[lane]);
                    previewBeams.SetPressed(lane, true, t);
                    previewRelease[lane] = t + 80;
                }
                if (hit.Judge == Play.Judge.Miss || Play.ModRead.At(null, previewTimeline, "hide_combo", t, 0) != 0)
                    continue;
                string raw = HudView.ComboDisplayText(settings.ComboDisplay, hit.ComboAfter,
                    frame.Score, frame.GameScore, frame.MinusScore, frame.Accuracy, frame.XAccuracy);
                float width = HudView.ComboDustOffsetForText(raw);
                if (width > 0) previewSparks.EmitComboDust(width, t, screenFixed: true);
            }
            for (int lane = 0; lane < 4; lane++)
                if (previewRelease[lane] <= ms) previewBeams.SetPressed(lane, false, previewRelease[lane]);
            previewBeams.BackgroundAlpha = (float)previewMotion.BackgroundAlpha;
            previewBeams.Opacity = settings.LaneBeamOpacity / 100f;
            previewBeams.Render(ms);
            previewBoxes.Update(ms);
            previewSparks.Update(ms);
        }

        // Map the same fixed HUD and combo dust used by gameplay into the editor rectangle.
        void DrawPreviewScore(Rect area)
        {
            var matrix = GUI.matrix;
            var color = GUI.color;
            try
            {
                float scale = area.height / Screen.height;
                GUI.matrix = matrix * Matrix4x4.TRS(
                    new Vector3(area.center.x - Screen.width * scale / 2, area.y, 0),
                    Quaternion.identity, new Vector3(scale, scale, 1));
                if (previewHud.HasArt) hud.DrawFixed(previewScore);
                else hud.Draw(previewScore);
                previewSparks.DrawFixedComboDust();
            }
            finally { GUI.matrix = matrix; GUI.color = color; }
        }

        readonly Play.JudgementFeedback previewFeedback = new Play.JudgementFeedback();

        void RenderPreviewHud(double ms)
        {
            previewText.SetVisible(true);
            previewText.Render(previewTimeline, ms);
            previewHud.SetVisible(true);
            var song = chartEditor.Song;
            int index = previewRun.At(ms);
            var frame = previewRun[index];
            int judge = index == 0 ? -1 : (int)frame.Hit.Judge;
            // Rebuild only the visible history so reverse scrubbing cannot leave future hits.
            previewFeedback.Clear();
            int first = previewRun.At(ms - Play.JudgementFeedback.LifetimeMs) + 1;
            for (int i = first; i <= index; i++)
            {
                var sample = previewRun[i];
                previewFeedback.Record(sample.Hit, sample.Ms, 0, Play.Windows.W0);
            }
            previewScore = new HudState
            {
                Title = song.Title, Artist = song.Artist, Folder = song.FolderRel,
                Difficulty = chartEditor.Difficulty,
                DifficultyBadge = SongEntry.BadgeOf(chartEditor.Difficulty),
                DifficultyNumberFrame = NumberFrameOf(song, chartEditor.Difficulty),
                NowMs = ms, DurationMs = chartEditor.AudioLength,
                NoteSpeed = (int)settings.NoteSpeed, EscapeKey = "Space",
                UiAlpha = (float)Math.Clamp(Play.ModRead.At(null, previewTimeline, "uialpha", ms, 1), 0, 1),
                ChromeAlpha = 1, ComboAlpha = 1, Autoplay = true,
                HideCombo = Play.ModRead.At(null, previewTimeline, "hide_combo", ms, 0) != 0,
                JudgementStyle = (Play.JudgementStyle)settings.JudgementStyle,
                TextJudgements = settings.TextJudgements,
                Feedback = previewFeedback,
                ComboDisplay = settings.ComboDisplay, Combo = frame.Combo, MaxCombo = frame.MaxCombo,
                Score = frame.Score, GameScore = frame.GameScore, MinusScore = frame.MinusScore,
                Accuracy = frame.Accuracy, XAccuracy = frame.XAccuracy, PacePercent = frame.PacePercent,
                NoteCount = previewRun.NoteCount, Acrit = frame.Acrit, Crit = frame.Crit,
                Great = frame.Great, Good = frame.Good, Miss = frame.Miss,
                FcAcIndicator = settings.FcAcIndicator, JudgementCounter = settings.JudgementCounter,
                Pacemaker = settings.Pacemaker, Judge = judge, JudgeAgeMs = ms - frame.Ms,
                JudgeTexture = judge < 0 ? null : JudgementArt(judge)
            };
            previewHud.Render(previewScore);
        }

        void RenderPreviewBackground(Camera output, ProxyCompositeView composite, double ms)
        {
            // Only ambient dust goes into the blur pass. Keep the source layer intact.
            previewDecor.GetComponentsInChildren(false, previewRenderers);
            foreach (var r in previewRenderers)
                if (r.gameObject.layer != ParticleGlowView.SourceLayer && r.gameObject.layer != previewStage.layer)
                    r.gameObject.layer = previewStage.layer;
            var root = previewDecor.transform;
            previewGlow.Render(output, root, previewTimeline, ms,
                composite.PostProcessEnabled && settings.BackgroundParticleDensity > 0);
            previewDistortion.Render(output, root, skin, previewParticles, previewTimeline, ms,
                composite.PostProcessEnabled && previewDistortEnabled, previewJacketGlow);
            previewZoom.Render(output, root, composite.PostProcessEnabled ? composite.PostProcess.ZoomIntensity : 0f);
        }

        void CapturePreview(Camera output, RenderTexture target)
        {
            output.targetTexture = target;
            try { output.Render(); }
            finally { output.targetTexture = null; }
        }

        void InitGimmickPreview()
        {
            if (previewDecor == null) InitPreviewDecor();
            chartEditor.PreviewComposite = new ProxyCompositeView(skin)
            {
                PostProcessEnabled = proxyComposite.PostProcessEnabled,
                TrapezoidEnabled = proxyComposite.TrapezoidEnabled
            };
            chartEditor.PreviewComposite.SetResolutionScale(1);
            const int layer = 30;
            previewStage = new GameObject("GMK Preview") { layer = layer };
            previewStage.SetActive(false);
            previewDecor.layer = layer;
            previewStage.transform.SetParent(previewDecor.transform, false);
            var flat = new GameObject("Preview Camera").AddComponent<Camera>();
            flat.transform.SetParent(previewStage.transform, false);
            flat.cullingMask = (1 << layer) | (1 << ParticleGlowView.SourceLayer);
            flat.orthographic = true;
            flat.orthographicSize = 90;
            flat.clearFlags = CameraClearFlags.SolidColor;
            flat.backgroundColor = Color.black;
            flat.transform.position = new Vector3(160, 90, -10);
            flat.aspect = 16f / 9;
            previewCamera = new GameplayCamera(flat, previewStage.transform);
            previewCamera.Stage.gameObject.layer = layer;
            if (previewHits == null)
            {
                previewHits = new GameObject("GMK Preview Hits").transform;
                previewSparks = new HitParticles(previewHits, sparkFrames, dustFrames);
                previewBoxes = new HitBoxLayer(previewHits);
                previewBeams = new PressIndicatorLayer(previewHits, skin);
            }
            previewHits.SetParent(previewCamera.Stage, false);
            previewField = new PlayfieldView { HitFx = previewSparks, HitBoxes = previewBoxes };
            chartEditor.PreviewOverlay = DrawPreviewScore;
            previewField.Init(previewCamera.Stage, skin);
            previewImages = new GimmickImageView(previewStage.transform, skin);
            chartEditor.PreviewTexture = new RenderTexture(768, 432, 24) { name = "GMK Preview" };
        }

        void TickGimmickPreview()
        {
            if (app.State != App.AppState.ChartEditor || !chartEditor.ShowPreview)
            {
                if (previewStage != null) DisposeGimmickPreview();
                return;
            }

            var doc = chartEditor.Document;
            string source = chartEditor.LiveSource();
            double ms = chartEditor.Cursor;
            bool rebuild = previewChart != doc.Chart || !ReferenceEquals(source, previewSource);
            var previous = chartEditor.PreviewComposite;
            if (!rebuild && ms == previewMs &&
                (previous.Active ? previous.CaptureTexture : chartEditor.PreviewTexture).IsCreated()) return;
            try
            {
                if (previewStage == null) InitGimmickPreview();
                if (previewChart != doc.Chart)
                {
                    var session = new Play.PlaySession();
                    session.Build(doc.Chart, doc.InitialBpm);
                    previewField.SetPreviewChart(session);
                    previewRun = new Play.EditorAutoplay(doc.Chart, doc.InitialBpm);
                    previewCatalog = VspCatalog.LoadForChart(doc.Path);
                    previewImages.SetCatalog(previewCatalog);
                    previewText.SetCatalog(TextCatalog.Load(doc.Path, chartEditor.Difficulty));
                    previewJackets = BackgroundJacketCatalog.Load(chartEditor.Song, chartEditor.Difficulty);
                    previewStart = App.AppController.ChartPreroll(doc.Chart, out _);
                    bool Flag(string key, bool fallback = false) =>
                        App.AppController.ReadGimmickFlag(doc.Path, chartEditor.Difficulty, key, fallback);
                    previewDistortEnabled = Flag("ENABLE_DISTORT_BG", true);
                    previewJacketGlow = Flag("JACKET_GLOW");
                    previewSkinChange = Flag("ENABLE_SKIN_CHANGE");
                    previewTrapezoid = Flag("NEW_PRTRX_CALCULATION");
                    previewChart = doc.Chart;
                }
                if (rebuild)
                {
                    previewTimeline = chartEditor.LiveTimeline(source);
                    previewParticles.ConfigureJacket(previewJackets, previewTimeline, previewStart);
                    previewBurst.SetChart(previewTimeline);
                    previewBurst.ConfigureJacket(previewJackets, previewTimeline);
                    previewStar.SetChart(previewTimeline);
                    previewStar.ConfigureJacket(previewJackets, previewTimeline);
                    previewSource = source;
                }

                previewDecor.SetActive(true);
                previewStage.SetActive(true);
                var state = Play.CameraGimmick.Sample(previewTimeline, null, ms);
                var output = previewCamera.Apply(state);
                var composite = chartEditor.PreviewComposite;
                bool custom = string.Equals(previewTimeline.ObjectName, "obj_custom_gimmick", StringComparison.OrdinalIgnoreCase);
                bool active = composite.BeginFrame(previewTimeline, ms, custom, true, previewTrapezoid);
                Play.NoteMotionSampler.SampleInto(previewMotion, previewTimeline, ms, settings.NoteSpeed, null, doc.Chart);
                RenderPreviewDecor(ms);
                RenderPreviewHits(ms, rebuild);
                RenderPreviewHud(ms);
                previewField.CameraView = state.Active ? previewCamera : null;
                previewField.NoteSpeed = settings.NoteSpeed;
                previewField.SetSkinFrame(previewTimeline, ms, previewSkinChange);
                previewField.Render(ms, previewMotion);
                previewField.EndFrame();
                previewImages.Render(previewTimeline, previewCatalog, previewMotion, ms);
                RenderPreviewBackground(output, composite, ms);
                if (active && !composite.Composition.BlackBackground)
                {
                    previewHits.gameObject.SetActive(false);
                    previewField.SetVisible(false);
                    previewHud.SetVisible(false);
                    previewText.SetVisible(false);
                    previewChecker.SetBackgroundOnly(true);
                    previewStar.SetBackgroundOnly(true);
                    previewImages.SetBackgroundOnly(true);
                    try { CapturePreview(output, composite.BackgroundTexture); }
                    finally
                    {
                        previewImages.SetBackgroundOnly(false);
                        previewChecker.SetBackgroundOnly(false);
                        previewStar.SetBackgroundOnly(false);
                        previewHits.gameObject.SetActive(true);
                        previewField.SetVisible(true);
                        RenderPreviewHud(ms);
                        previewImages.Render(previewTimeline, previewCatalog, previewMotion, ms);
                    }
                }
                CapturePreview(output, active ? composite.CaptureTexture : chartEditor.PreviewTexture);
                chartEditor.InvertPreview = Play.ModRead.At(null, previewTimeline,
                    VsmTimeline.ScreenInvertMod, ms, 0) == 1 ? DrawScreenInvert : null;
                chartEditor.PreviewStatus = (state.Active ? "透视" : "正交") +
                    $"   ·   VSM 警告 {previewTimeline.Warnings.Count}";
                previewMs = ms;
            }
            catch (Exception error)
            {
                chartEditor.StopPreview();
                chartEditor.Report("预览已暂停：" + error.Message);
                Debug.LogException(error);
            }
            finally
            {
                // The perspective camera lives outside Stage. Disable it before the main pass.
                previewCamera?.Apply(default);
                previewStage?.SetActive(false);
                previewDecor?.SetActive(false);
            }
        }

        void DisposeGimmickPreview()
        {
            chartEditor.PreviewComposite?.Dispose();
            chartEditor.PreviewComposite = null;
            previewText?.SetCatalog(null);
            previewRenderers.Clear();
            if (previewHits != null) previewHits.SetParent(previewDecor.transform, false);
            previewRun = null;
            chartEditor.PreviewOverlay = null;
            previewCamera?.Dispose();
            previewField?.DisposeSkins();
            previewImages?.Clear();
            if (previewStage != null) Destroy(previewStage);
            if (chartEditor.PreviewTexture != null)
            {
                chartEditor.PreviewTexture.Release();
                Destroy(chartEditor.PreviewTexture);
            }
            chartEditor.PreviewTexture = null;
            chartEditor.InvertPreview = null;
            previewCamera = null;
            previewField = null;
            previewImages = null;
            previewStage = null;
            previewParticles?.Clear();
            previewParticles?.ConfigureJacket(null, null, 0);
            previewBurst?.SetChart(null);
            previewBurst?.ConfigureJacket(null, null);
            previewStar?.SetChart(null);
            previewStar?.ConfigureJacket(null, null);
            previewJackets = null;
            previewCatalog = null;
            previewChart = null;
            previewTimeline = null;
            previewSource = null;
            previewMs = double.NaN;
        }
    }
}
