using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Legacy-proxy compositor. The gameplay camera renders into a 1280x720 texture, then this
    /// view restores the fixed margins and draws each cropped proxy into a final 1280x720 surface.
    /// Custom Gimmicks' main shader runs on that final surface before the HUD is drawn.
    /// </summary>
    public sealed class ProxyCompositeView : IGimmickLayer
    {
        public const int CaptureWidth = 1280;
        public const int CaptureHeight = 720;
        public const int CompositionWidth = CaptureWidth;
        public const int CompositionHeight = CaptureHeight;

        /// <summary>
        /// <c>set_resolution</c> multiplier (Custom Gimmicks): 1 = the 1280×720 base, 2 = 1440p, …,
        /// clamped by <see cref="Play.GimmickResolution"/>. Charts that never write the track keep
        /// exactly today's surfaces.
        /// </summary>
        public int ResolutionScale { get; private set; } = Play.GimmickResolution.DefaultScale;

        // ICE previews already have a 16:9 target. Keep proxy masks at native resolution.
        int previewWidth;
        public void SetPreviewWidth(int width)
        {
            if (previewWidth == width) return;
            Dispose();
            previewWidth = width;
        }

        int CaptureWidthPx => previewWidth > 0 ? previewWidth : CaptureWidth * ResolutionScale;
        int CaptureHeightPx => previewWidth > 0 ? previewWidth * 9 / 16 : CaptureHeight * ResolutionScale;
        int CompositionWidthPx => CaptureWidthPx;
        int CompositionHeightPx => CaptureHeightPx;

        /// <summary>
        /// Applies a new multiplier. The size-dependent surfaces are released and rebuilt lazily on
        /// the next frame, so this must be called outside Begin/EndFrame (Game does it in Update).
        /// </summary>
        public void SetResolutionScale(int scale)
        {
            scale = Mathf.Clamp(scale, Play.GimmickResolution.MinScale, Play.GimmickResolution.MaxScale);
            if (scale == ResolutionScale) return;
            Dispose();
            ResolutionScale = scale;
        }
        const float CenterX = 160f;
        const float CenterY = 82f;
        const int FeedbackSamples = 12;
        const double FeedbackTickMs = 1000.0 / 60.0;

        RenderTexture capture;
        RenderTexture backgroundCapture;
        RenderTexture composition;
        RenderTexture postProcessed;
        RenderTexture filmCapture;
        RenderTexture filmBackground;
        RenderTexture underwaterCapture;
        RenderTexture underwaterBackground;
        RenderTexture chromaCapture;
        RenderTexture chromaBackground;
        readonly RenderTexture[,] roomFilterSurfaces = new RenderTexture[4, 3];
        RenderTexture roomBackgroundSource;
        RenderTexture compositionSource;
        RenderTexture glowSource;
        RenderTexture glowComposition;
        readonly RenderTexture[] glowPasses = new RenderTexture[GimmickGlow.PassCount];
        readonly GimmickProxySnapshot[][] feedbackBuffers =
            new GimmickProxySnapshot[FeedbackSamples][];
        Material maskMaterial;
        Material postProcessMaterial;
        Material crtMaterial;
        RenderTexture crtOutput;
        bool pixelized;
        public bool CrtEnabled { get; private set; }
        Vector4 crtOptics, crtSignal;
        Material glowMaterial;
        Material filmMaterial;
        Material underwaterMaterial;
        Material chromaMaterial;
        Material roomFilterMaterial;
        SkinProvider filmSkin;
        readonly SkinProvider skin;
        bool maskShaderMissing;
        bool postProcessShaderMissing;
        bool glowShaderMissing;
        VsmTimeline activeTimeline;
        bool activeCustom;
        bool activeNewTrapezoidCalculation;
        double activeTimeMs;
        float activeBeat;
        float glowIntensity;
        float lastGlowIntensity;
        double lastGlowUpdateMs = double.NegativeInfinity;
        RenderTexture lastGlowSource;
        GimmickProxySnapshot[] proxyBuffer = Array.Empty<GimmickProxySnapshot>();
        int proxyCount;
        ProxyPostProcessSettings postProcess = ProxyPostProcessSettings.Identity;

        public ProxyCompositeView(SkinProvider skinProvider = null)
        {
            skin = skinProvider;
        }

        public bool Active { get; private set; }
        public int Count => proxyCount;
        public RenderTexture CaptureTexture => capture;
        public RenderTexture BackgroundTexture => backgroundCapture;
        public RenderTexture CompositionTexture => composition;
        public ProxyCompositionState Composition { get; private set; } = ProxyCompositionState.Identity;
        public ProxyPostProcessSettings PostProcess => postProcess;
        public float GlowIntensity => glowIntensity;

        public bool FullSurfaceOnly { get; private set; }
        public bool PostProcessEnabled { get; set; } = true;
        public bool TrapezoidEnabled { get; set; } = true;

        /// <summary>
        /// Values written outside the .vsm timeline (custom mpf scripts). Set once by the game
        /// shell; null means the post-process chain reads the timeline directly, exactly as
        /// before the store existed.
        /// </summary>
        public Play.ModValueStore Mods { get; set; }

        public GimmickCrop Crop(int index)
            => index >= 0 && index < proxyCount
                ? proxyBuffer[index].Crop
                : GimmickCrop.LaneStrip(0);

        public GimmickTransform Transform(int index)
            => index >= 0 && index < proxyCount
                ? proxyBuffer[index].Transform
                : GimmickTransform.Identity;

        /// <summary>GML's local translate/skew/rotate/scale stack in GUI top-down coordinates.</summary>
        public static Matrix4x4 ComposeAffineMatrix(in GimmickTransform transform)
        {
            var translation = Matrix4x4.Translate(new Vector3(
                CenterX + transform.OffsetX, CenterY + transform.OffsetY, 0f));
            var skew = Matrix4x4.identity;
            skew.m01 = -transform.SkewX;
            skew.m10 = -transform.SkewY;
            var rotation = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f,
                transform.RotationDeg));
            var trapezoid = transform.TrapezoidUsesAngles
                ? ComposeAngleTrapezoidMatrix(transform.TrapezoidX, transform.TrapezoidY,
                    transform.TrapezoidDistance)
                : ComposeTrapezoidMatrix(transform.TrapezoidX, transform.TrapezoidY);
            var scaleMatrix = Matrix4x4.Scale(new Vector3(
                transform.ScaleX, transform.ScaleY, 1f));
            var origin = Matrix4x4.Translate(new Vector3(-47f, -82f, 0f));
            return translation * skew * trapezoid * rotation * scaleMatrix * origin;
        }

        /// <summary>
        /// GameMaker's MatrixTrapezoidal puts trX/trY in the bottom row. This is deliberately a
        /// perspective matrix: x' = x / (1+x*trX+y*trY), not an affine skew approximation.
        /// </summary>
        public static Matrix4x4 ComposeTrapezoidMatrix(float trapezoidX, float trapezoidY)
        {
            var matrix = Matrix4x4.identity;
            matrix.m30 = trapezoidX;
            matrix.m31 = trapezoidY;
            return matrix;
        }

        public static Matrix4x4 ComposeAngleTrapezoidMatrix(float angleX, float angleY, float distance)
        {
            if (!float.IsFinite(angleX) || !float.IsFinite(angleY) || !float.IsFinite(distance))
                return Matrix4x4.identity;
            double x = angleX * (Math.PI / 180.0);
            double y = angleY * (Math.PI / 180.0);
            // MatrixTrapezoidalNew keeps cosine compression even at zero distance.
            double inverse = distance != 0f ? 1.0 / distance : 0.0;
            var matrix = Matrix4x4.identity;
            matrix.m00 = (float)Math.Cos(y);
            matrix.m11 = (float)Math.Cos(x);
            matrix.m30 = (float)(Math.Sin(y) * inverse);
            matrix.m31 = (float)(Math.Sin(x) * inverse);
            return matrix;
        }

        public bool BeginFrame(VsmTimeline timeline, double timeMs, bool custom,
            bool captureAllowed, bool newTrapezoidCalculation = false,
            bool pixelizedCustomShader = false, bool nonBaseFx = true)
        {
            previewResult = null;
            postProcess = timeline != null
                ? ProxyPostProcessSettings.Sample(timeline, timeMs, Mods)
                : ProxyPostProcessSettings.Identity;
            glowIntensity = GimmickGlow.SampleIntensity(timeline, timeMs, Mods);
            bool customFx = PostProcessEnabled && captureAllowed && timeline != null &&
                postProcess.Kind == ProxyPostProcessKind.CustomMain;
            pixelized = customFx && pixelizedCustomShader;
            float Fx(string key)
            {
                ModDefaults.TryGet(key, out double fallback);
                return (float)ModRead.At(Mods, timeline, key, timeMs, fallback);
            }
            CrtEnabled = customFx && nonBaseFx && Fx("fx_crt") >= 1f;
            if (CrtEnabled)
            {
                crtOptics = new Vector4(Fx("fx_crt_tube"), Fx("fx_crt_scanline"),
                    Fx("fx_crt_chromatic"), Fx("fx_crt_dirt"));
                crtSignal = new Vector4(Fx("fx_crt_noise"), Fx("fx_crt_distortion"),
                    Fx("fx_crt_bleeding"), Fx("fx_crt_sharpness"));
            }
            bool hasGlow = GimmickGlow.IsVisible(glowIntensity);
            bool hasProxies = timeline != null && timeline.HasProxyEvents;
            FullSurfaceOnly = PostProcessEnabled && !hasProxies
                && (pixelized || CrtEnabled || hasGlow || postProcess.HasVisibleEffect);
            Active = captureAllowed && timeline != null && (hasProxies || FullSurfaceOnly);
            if (!Active)
            {
                proxyCount = 0;
                Composition = ProxyCompositionState.Identity;
                postProcess = ProxyPostProcessSettings.Identity;
                glowIntensity = 0f;
                FullSurfaceOnly = false;
                return false;
            }
            Composition = hasProxies
                ? ProxyCompositionState.Sample(timeline, timeMs, timeline.ObjectName, Mods)
                : ProxyCompositionState.Identity;
            activeTimeline = timeline;
            activeCustom = custom;
            activeNewTrapezoidCalculation = newTrapezoidCalculation;
            activeTimeMs = timeMs;
            activeBeat = (float)timeline.BeatAtTime(timeMs);
            EnsureCaptureTexture();
            if (!Composition.BlackBackground) EnsureBackgroundTexture();
            EnsureCompositionTexture();
            if (hasProxies)
            {
                EnsureMaskMaterial();
                EnsureProxyBuffer(timeline.ProxyCount);
                proxyCount = GimmickProxySampler.SampleInto(
                    timeline, timeMs, custom, proxyBuffer, activeNewTrapezoidCalculation, Mods);
            }
            else
            {
                proxyCount = 0;
            }
            return true;
        }

        RenderTexture previewResult;
        internal Func<int,bool> CanvasHidden;
        internal void InvalidateCanvas() => previewResult=null;

        public void Draw()
        {
            if (!Active || capture == null || composition == null
                || Event.current.type != EventType.Repaint) return;
            float scale = Mathf.Min(Screen.width / 320f, Screen.height / 180f);
            var destination = new Rect(
                (Screen.width - 320f * scale) * 0.5f,
                (Screen.height - 180f * scale) * 0.5f,
                320f * scale,
                180f * scale);

            GUI.DrawTexture(destination, Compose(), ScaleMode.StretchToFill, false);
        }

        public void DrawPreview(Rect destination)
        {
            // IMGUI may repaint many times while the editor cursor is paused.
            if (previewResult == null || !previewResult.IsCreated())
            {
                var matrix = GUI.matrix;
                var color = GUI.color;
                var target = RenderTexture.active;
                try { previewResult = Compose(); }
                finally
                {
                    Graphics.SetRenderTarget(target);
                    GUI.matrix = matrix;
                    GUI.color = color;
                }
            }
            GUI.DrawTexture(destination, previewResult, ScaleMode.StretchToFill, false);
        }

        RenderTexture Compose()
        {
            Color previousColor = GUI.color;
            try
            {
                compositionSource = capture;
                roomBackgroundSource = backgroundCapture;
                // The v1.15 custom compositor moves the complete global FX stack above proxies.
                if (postProcess.Kind != ProxyPostProcessKind.CustomMain) ApplyRoomStack();
                // The editor camera clears to opaque black. A plain full-screen copy is redundant.
                if (previewWidth > 0 && FullSurfaceOnly && compositionSource == capture)
                    return DrawFinalComposition(capture);
                Graphics.SetRenderTarget(composition);
                GL.Clear(true, true,
                    Composition.BlackBackground ? Color.black : new Color(0f, 0f, 0f, 0f));
                GUI.matrix = Matrix4x4.identity;
                DrawComposition();
            }
            finally
            {
                GUI.matrix = Matrix4x4.identity;
                GUI.color = previousColor;
                // The camera still targets the gameplay capture while OnGUI runs. The final
                // composition must explicitly return to the backbuffer or subsequent HUD drawing
                // is captured and recursively post-processed on the following frame.
                Graphics.SetRenderTarget(null);
            }
            return DrawFinalComposition(composition);
        }

        void ApplyRoomStack()
        {
            // FX_contrast is the base room layer at -1400, before the added filters.
            if (PostProcessEnabled && postProcess.ContrastMix != 0f) ApplyRoomFilter(0);
            // FX_underwater depth=-1400 precedes FX_film (-1600), then edge and twirl.
            if (PostProcessEnabled && postProcess.UnderwaterEnabled)
            {
                compositionSource = DrawUnderwater(compositionSource, ref underwaterCapture);
                if (roomBackgroundSource != null && !Composition.BlackBackground)
                    roomBackgroundSource = DrawUnderwater(roomBackgroundSource, ref underwaterBackground);
            }
            // FX_chroma (-1500) filters underwater's output before film (-1600).
            if (PostProcessEnabled && postProcess.ChromaEnabled)
            {
                compositionSource = DrawChroma(compositionSource, ref chromaCapture);
                if (roomBackgroundSource != null && !Composition.BlackBackground)
                    roomBackgroundSource = DrawChroma(roomBackgroundSource, ref chromaBackground);
            }
            if (PostProcessEnabled && postProcess.FilmEnabled)
            {
                compositionSource = DrawFilm(compositionSource, ref filmCapture);
                if (roomBackgroundSource != null && !Composition.BlackBackground)
                    roomBackgroundSource = DrawFilm(roomBackgroundSource, ref filmBackground);
            }
            if (PostProcessEnabled)
            {
                if (postProcess.EdgeEnabled) ApplyRoomFilter(1);       // FX_edge: -2000
                if (postProcess.TwirlAngle != 0f) ApplyRoomFilter(3);  // FX_twirl: -2200
            }
        }

        void ApplyRoomFilter(int pass)
        {
            if (roomFilterMaterial == null)
            {
                var shader = Shader.Find("InfinityCreating/RoomFilters");
                if (shader == null || !shader.isSupported) return;
                roomFilterMaterial = new Material(shader);
            }
            roomFilterMaterial.SetFloat("_ContrastMix", postProcess.ContrastMix);
            roomFilterMaterial.SetFloat("_Levels", postProcess.PosterizeLevels);
            roomFilterMaterial.SetFloat("_TwirlAngle", postProcess.TwirlAngle);
            compositionSource = DrawRoomFilter(compositionSource, pass, 0);
            if (roomBackgroundSource != null && !Composition.BlackBackground)
                roomBackgroundSource = DrawRoomFilter(roomBackgroundSource, pass, 1);
        }

        RenderTexture DrawRoomFilter(RenderTexture source, int pass, int channel)
        {
            var target = roomFilterSurfaces[pass, channel];
            if (target == null)
            {
                target = new RenderTexture(source.descriptor)
                {
                    name = "RoomFilterSurface",
                    filterMode = source.filterMode,
                    wrapMode = TextureWrapMode.Clamp,
                };
                target.Create();
                roomFilterSurfaces[pass, channel] = target;
            }
            Graphics.Blit(source, target, roomFilterMaterial, pass);
            return target;
        }

        void DrawComposition()
        {
            float scale = CompositionHeightPx / 180f;
            float originX = 0f;

            if (FullSurfaceOnly)
            {
                DrawRegion(0f, 0f, 320f, 180f, Color.white, scale, originX);
            }
            else if (Composition.BlackBackground)
            {
                // Original mode: black cut-out with only the fixed margins restored.
                var restoreTint = new Color(1f, 1f, 1f, Composition.RestoreAlpha);
                DrawRegion(0f, 0f, 81f, 180f, restoreTint, scale, originX);
                DrawRegion(239f, 0f, 81f, 180f, restoreTint, scale, originX);
                DrawRegion(81f, 165f, 158f, 15f, restoreTint, scale, originX);
            }
            else
            {
                // Opt-in extension (gimmick mod proxyblackbg=0): use a background-only camera
                // pass, not the full gameplay capture, so original notes/tracks/HUD do not ghost.
                DrawRegion(0f, 0f, 320f, 180f, Color.white, scale, originX, null,
                    roomBackgroundSource ?? compositionSource);
            }

            float footerMask = Composition.FooterMaskAlpha;
            if (footerMask > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, footerMask);
                GUI.DrawTexture(new Rect(originX, 165f * scale, 320f * scale, 15f * scale),
                    Texture2D.whiteTexture);
            }

            DrawHomFeedback(scale, originX);

            // Current proxies are drawn after their history. Without any "prz" depth this is the
            // original rule (highest index first, proxy 0 last and on top); with depth, slices are
            // drawn far to near so a nearer slice covers a farther one.
            DrawProxySet(proxyBuffer, proxyCount, scale, originX, activeBeat, default, 1f);
            GUI.color = Color.white;
            GUI.matrix = Matrix4x4.identity;
        }

        float[] depthScratch = new float[64];
        int[] orderScratch = new int[64];

        /// <summary>
        /// Draws one proxy list in depth order. Coplanar lists keep the reference order exactly, so
        /// charts without <c>prz</c> are byte-identical to the pre-extension build.
        /// </summary>
        void DrawProxySet(GimmickProxySnapshot[] set, int count, float scale, float originX,
            float waveBeat, Matrix4x4 outerMatrix, float alphaScale)
        {
            if (set == null || count <= 0) return;
            if (depthScratch.Length < count)
            {
                depthScratch = new float[count];
                orderScratch = new int[count];
            }
            for (int i = 0; i < count; i++)
                depthScratch[i] = set[i] != null ? set[i].Transform.Depth : 0f;

            if (!Play.ProxyStage.AnyDepth(depthScratch, count))
            {
                for (int i = count - 1; i >= 0; i--)
                    DrawOne(set[i], scale, originX, waveBeat, outerMatrix, alphaScale);
                return;
            }

            var order = Play.ProxyStage.DepthOrder(depthScratch, count);
            for (int i = 0; i < order.Length; i++)
                DrawOne(set[order[i]], scale, originX, waveBeat, outerMatrix, alphaScale);
        }

        void DrawOne(GimmickProxySnapshot proxy, float scale, float originX, float waveBeat,
            Matrix4x4 outerMatrix, float alphaScale)
        {
            if (proxy == null || !proxy.Renderable || proxy.Transform.Alpha <= 0f || CanvasHidden?.Invoke(proxy.Index)==true) return;
            DrawProxy(proxy, scale, originX, waveBeat, outerMatrix, alphaScale);
        }

        RenderTexture ApplyGlowAndPosterize(RenderTexture finalTexture)
        {
            if (PostProcessEnabled && GimmickGlow.IsVisible(glowIntensity))
            {
                RenderTexture glow = DrawGlow(finalTexture);
                if (glow != null) finalTexture = glow;
            }
            // FX_posterize runs after the glow so the colour bands are not washed out by the
            // halo (the glow covered the posterized image when it ran first).
            if (PostProcessEnabled && postProcess.PosterizeEnabled)
                finalTexture = ApplyFinalPosterize(finalTexture);
            return finalTexture;
        }

        RenderTexture DrawFinalComposition(RenderTexture input)
        {
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;
            RenderTexture finalTexture = input;
            bool custom = postProcess.Kind == ProxyPostProcessKind.CustomMain;
            if (custom)
            {
                compositionSource = input;
                roomBackgroundSource = null;
                ApplyRoomStack();
                finalTexture = ApplyGlowAndPosterize(compositionSource);
            }
            if (pixelized || (PostProcessEnabled && postProcess.HasMainEffect))
            {
                EnsurePostProcessMaterial();
                EnsurePostProcessedTexture();
                if (postProcessMaterial != null)
                {
                    ConfigurePostProcessMaterial();
                    Graphics.Blit(finalTexture, postProcessed, postProcessMaterial);
                    finalTexture = postProcessed;
                }
            }
            if (CrtEnabled) finalTexture = DrawCrt(finalTexture);
            if (!custom) finalTexture = ApplyGlowAndPosterize(finalTexture);
              Graphics.SetRenderTarget(null);
              return finalTexture;
        }

          /// <summary>
          /// Final-stage FX_posterize pass (after the glow). Uses the room filter material's
          /// posterize variant; the scratch slot is channel 2 of <see cref="roomFilterSurfaces"/>.
          /// </summary>
          RenderTexture ApplyFinalPosterize(RenderTexture source)
          {
              if (roomFilterMaterial == null)
              {
                  var shader = Shader.Find("InfinityCreating/RoomFilters");
                  if (shader == null || !shader.isSupported) return source;
                  roomFilterMaterial = new Material(shader);
              }
              roomFilterMaterial.SetFloat("_ContrastMix", postProcess.ContrastMix);
              roomFilterMaterial.SetFloat("_Levels", postProcess.PosterizeLevels);
              roomFilterMaterial.SetFloat("_TwirlAngle", postProcess.TwirlAngle);
              return DrawRoomFilter(source, 2, 2);
          }

          RenderTexture DrawUnderwater(RenderTexture source, ref RenderTexture target)
        {
            if (underwaterMaterial == null)
            {
                var shader = Shader.Find("InfinityCreating/FxUnderwater");
                if (shader == null || !shader.isSupported) return source;
                underwaterMaterial = new Material(shader) { name = "Underwater" };
            }
            if (target == null)
            {
                target = new RenderTexture(source.descriptor)
                {
                    name = "UnderwaterSurface",
                    filterMode = source.filterMode,
                    wrapMode = TextureWrapMode.Clamp,
                };
                target.Create();
            }
            filmSkin ??= skin ?? new SkinProvider(SkinProvider.Mode.Auto,
                System.IO.Path.Combine(Application.dataPath, "..", "Content"));
            underwaterMaterial.SetTexture("_DistortTexture", filmSkin.UnderwaterNoise());
            underwaterMaterial.SetFloat("_UnderwaterTime", postProcess.Time);
            underwaterMaterial.SetFloat("_UnderwaterAmount", postProcess.UnderwaterAmount);
            Graphics.Blit(source, target, underwaterMaterial);
            return target;
        }

        RenderTexture DrawChroma(RenderTexture source, ref RenderTexture target)
        {
            if (chromaMaterial == null)
            {
                var shader = Shader.Find("InfinityCreating/FxChromaDistort");
                if (shader == null || !shader.isSupported) return source;
                chromaMaterial = new Material(shader) { name = "ChromaDistort" };
            }
            if (target == null)
            {
                target = new RenderTexture(source.descriptor)
                {
                    name = "ChromaDistortSurface",
                    filterMode = source.filterMode,
                    wrapMode = TextureWrapMode.Clamp,
                };
                target.Create();
            }
            filmSkin ??= skin ?? new SkinProvider(SkinProvider.Mode.Auto,
                System.IO.Path.Combine(Application.dataPath, "..", "Content"));
            chromaMaterial.SetTexture("_DistortTexture", filmSkin.UnderwaterNoise());
            chromaMaterial.SetFloat("_ChromaTime", postProcess.Time);
            chromaMaterial.SetFloat("_ChromaAmount", postProcess.ChromaAmount);
            Graphics.Blit(source, target, chromaMaterial);
            return target;
        }

        RenderTexture DrawFilm(RenderTexture source, ref RenderTexture target)
        {
            if (filmMaterial == null)
            {
                var shader = Shader.Find("InfinityCreating/FxFilm");
                if (shader == null || !shader.isSupported) return source;
                filmMaterial = new Material(shader) { name = "OldFilm" };
            }
            if (target == null)
            {
                target = new RenderTexture(source.descriptor)
                {
                    name = "OldFilmSurface",
                    filterMode = source.filterMode,
                    wrapMode = TextureWrapMode.Clamp,
                };
                target.Create();
            }
            filmSkin ??= skin ?? new SkinProvider(SkinProvider.Mode.Auto);
            filmMaterial.SetTexture("_FilmNoise", filmSkin.FilmNoise());
            filmMaterial.SetFloat("_FilmTime", postProcess.Time);
            Graphics.Blit(source, target, filmMaterial);
            return target;
        }

        RenderTexture DrawGlow(RenderTexture source)
        {
            if (!GimmickGlow.ShouldUpdate(lastGlowUpdateMs, activeTimeMs,
                    lastGlowIntensity, glowIntensity)
                && glowComposition != null && lastGlowSource == source)
                return glowComposition;

            EnsureGlowMaterial();
            if (glowMaterial == null) return null;
            EnsureGlowSourceTexture();
            EnsureGlowCompositionTexture();

            Graphics.Blit(source, glowSource);
            RenderTexture current = glowSource;
            for (int pass = 0; pass < GimmickGlow.PassCount; pass++)
            {
                RenderTexture target = EnsureGlowTexture(pass);
                glowMaterial.SetFloat("_GlowRadius", GimmickGlow.Radius(pass));
                glowMaterial.SetFloat("_GlowGamma", 0f);
                Graphics.Blit(current, target, glowMaterial, 0);
                current = target;
            }

            glowMaterial.SetTexture("_MainTex", source);
            for (int pass = 0; pass < glowPasses.Length; pass++)
                glowMaterial.SetTexture("_Glow" + (pass + 1), glowPasses[pass]);
            glowMaterial.SetFloat("_GlowIntensity", Mathf.Clamp01(glowIntensity));
            glowMaterial.SetFloat("_GlowExponent", GimmickGlow.CompositeExponent);
            glowMaterial.SetFloat("_GlowGain", GimmickGlow.CompositeGain);
            glowMaterial.SetFloat("_GlowThreshold", GimmickGlow.CompositeThreshold);
            glowMaterial.SetFloat("_GlowStrength", GimmickGlow.CompositeStrength);
            glowMaterial.SetFloat("_GlowIntensityExponent",
                GimmickGlow.IntensityExponent);
            for (int pass = 0; pass < glowPasses.Length; pass++)
                glowMaterial.SetFloat("_GlowWeight" + (pass + 1),
                    GimmickGlow.PassWeight(pass));
            Graphics.Blit(source, glowComposition, glowMaterial, 1);
            lastGlowUpdateMs = activeTimeMs;
            lastGlowIntensity = glowIntensity;
            lastGlowSource = source;
            return glowComposition;
        }

        void DrawHomFeedback(float scale, float originX)
        {
            if (Composition.FeedbackAlpha <= 0.0001f)
                return;

            // Oldest history first. The current proxies are drawn afterwards, with proxy 0 last.
            for (int sample = FeedbackSamples - 1; sample >= 0; sample--)
            {
                double sampleTime = activeTimeMs - sample * FeedbackTickMs;
                float homAtSample = (float)Play.ModRead.At(Mods, activeTimeline, "hom", sampleTime, 0.0);
                if (homAtSample <= 0.0001f) break;

                GimmickProxySnapshot[] snapshot = proxyBuffer;
                int snapshotCount = proxyCount;
                if (sample > 0)
                {
                    snapshot = feedbackBuffers[sample];
                    EnsureProxyBuffer(ref snapshot, proxyCount);
                    feedbackBuffers[sample] = snapshot;
                    snapshotCount = GimmickProxySampler.SampleInto(
                        activeTimeline, sampleTime, activeCustom, snapshot, activeNewTrapezoidCalculation, Mods);
                }
                float angle = ProxyCompositionState.FeedbackAngleAt(
                    activeTimeline, activeTimeMs, sample);
                var center = Matrix4x4.Translate(new Vector3(CenterX, 90f, 0f));
                var rotation = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, angle));
                var feedbackScale = Matrix4x4.Scale(new Vector3(
                    ProxyCompositionState.FeedbackScaleAt(sample),
                    ProxyCompositionState.FeedbackScaleAt(sample), 1f));
                var uncenter = Matrix4x4.Translate(new Vector3(-CenterX, -90f, 0f));
                var feedbackMatrix = center * rotation * feedbackScale * uncenter;
                float alpha = Composition.FeedbackAlpha
                    * (float)Math.Pow(Composition.Hom, sample + 1);
                DrawProxySet(snapshot, snapshotCount, scale, originX,
                    (float)activeTimeline.BeatAtTime(sampleTime), feedbackMatrix, alpha);
            }
        }

        void DrawProxy(GimmickProxySnapshot proxy, float scale, float originX, float waveBeat,
            Matrix4x4 outerMatrix = default, float alphaScale = 1f)
        {
            var crop = proxy.Crop;
            var transform = proxy.Transform;
            if (!TrapezoidEnabled)
            {
                transform.TrapezoidX = 0f;
                transform.TrapezoidY = 0f;
            }
            if (crop.AbsWidth <= 0.0001f || crop.Height <= 0.0001f) return;

            float baseLeft = 113f - transform.WaveAmpX;
            float destinationLeft = crop.DestinationLeft(baseLeft);
            Matrix4x4 baseMatrix = outerMatrix == default ? Matrix4x4.identity : outerMatrix;
            var uv = new Rect(crop.SourceLeft / 320f, 1f - crop.Bottom / 180f,
                crop.AbsWidth / 320f, crop.Height / 180f);
            var tint = new Color(1f, 1f, 1f,
                Mathf.Clamp01(transform.Alpha * alphaScale));

            if (Mathf.Abs(transform.TrapezoidX) > 0.000001f
                || Mathf.Abs(transform.TrapezoidY) > 0.000001f)
            {
                DrawProjectedProxy(proxy, transform, scale, originX, waveBeat,
                    baseMatrix, destinationLeft, uv, tint);
                return;
            }

            var screen = Matrix4x4.Translate(new Vector3(originX, 0f, 0f))
                * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Matrix4x4 stage = DepthMatrix(transform.Depth);
            var oldMatrix = GUI.matrix;
            GUI.matrix = screen * baseMatrix * stage * ComposeAffineMatrix(transform);
            DrawLogicalRegion(destinationLeft, crop.Top, crop.AbsWidth, crop.Height,
                tint, uv, transform, proxy.Mask, waveBeat);
            GUI.matrix = oldMatrix;
        }

        /// <summary>
        /// IC extension: the composite-plane projection for one slice. Depth 0 is exactly identity,
        /// so coplanar charts keep their previous matrices bit for bit.
        /// </summary>
        internal static Matrix4x4 DepthMatrix(float depth)
        {
            if (depth == 0f) return Matrix4x4.identity;
            float factor = (float)Play.ProxyStage.DepthScale(depth);
            var center = new Vector3((float)Play.ProxyStage.CenterX,
                (float)Play.ProxyStage.CenterY, 0f);
            return Matrix4x4.Translate(center)
                * Matrix4x4.Scale(new Vector3(factor, factor, 1f))
                * Matrix4x4.Translate(-center);
        }

        void DrawProjectedProxy(GimmickProxySnapshot proxy, in GimmickTransform transform,
            float scale, float originX, float waveBeat, in Matrix4x4 outerMatrix,
            float destinationLeft, Rect sourceUv, Color tint)
        {
            if (maskMaterial == null) return;
            var drawRect = new Rect(destinationLeft, proxy.Crop.Top,
                proxy.Crop.AbsWidth, proxy.Crop.Height);
            Matrix4x4 stage = DepthMatrix(transform.Depth);
            var localToScreen = Matrix4x4.Translate(new Vector3(originX, 0f, 0f))
                * outerMatrix * stage * ComposeAffineMatrix(transform);
            Rect? horizonBounds = null;
            if (transform.TrapezoidUsesAngles)
            {
                float centerW = localToScreen.m30 * drawRect.center.x
                    + localToScreen.m31 * drawRect.center.y + localToScreen.m33;
                float radiusW = (Mathf.Abs(localToScreen.m30) * drawRect.width
                    + Mathf.Abs(localToScreen.m31) * drawRect.height) * 0.5f;
                if (centerW + radiusW <= 0f) return;
                // Near the projection plane, corner coordinates cannot bound the visible quad.
                if (centerW - radiusW <= 0.000001f)
                    horizonBounds = new Rect(0f, 0f, 320f, 180f);
            }
            var projection = GimmickProjection.Build(localToScreen, drawRect, horizonBounds);
            if (!projection.Valid) return;

            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            ConfigureSliceMaterial(tint, transform, proxy.Mask, waveBeat);
            maskMaterial.SetFloat("_Projective", transform.TrapezoidUsesAngles ? 2f : 1f);
            maskMaterial.SetVector("_SourceRect", new Vector4(
                sourceUv.x, sourceUv.y, sourceUv.width, sourceUv.height));
            maskMaterial.SetVector("_ScreenBounds", new Vector4(
                projection.Bounds.x, projection.Bounds.y,
                projection.Bounds.width, projection.Bounds.height));
            maskMaterial.SetVector("_InverseRow0", projection.InverseRow0);
            maskMaterial.SetVector("_InverseRow1", projection.InverseRow1);
            maskMaterial.SetVector("_InverseRow2", projection.InverseRow2);
            Graphics.DrawTexture(projection.Bounds, compositionSource,
                new Rect(0f, 0f, 1f, 1f), 0, 0, 0, 0, Color.white, maskMaterial);
            GUI.matrix = oldMatrix;
        }

        void DrawRegion(float x, float y, float width, float height, Color tint,
            float scale, float originX, Rect? uv = null, RenderTexture source = null)
        {
            GUI.color = tint;
            var dest = new Rect(originX + x * scale, y * scale, width * scale, height * scale);
            Rect texCoords = uv ?? new Rect(x / 320f, 1f - (y + height) / 180f,
                width / 320f, height / 180f);
            GUI.DrawTextureWithTexCoords(dest, source ?? compositionSource, texCoords, true);
        }

        void DrawLogicalRegion(float x, float y, float width, float height, Color tint,
            Rect uv, in GimmickTransform transform, in GimmickMask mask, float waveBeat)
        {
            GUI.color = tint;
            var destination = new Rect(x, y, width, height);
            if (maskMaterial == null)
            {
                GUI.DrawTextureWithTexCoords(destination, compositionSource, uv, true);
                return;
            }

            ConfigureSliceMaterial(tint, transform, mask, waveBeat);
            maskMaterial.SetFloat("_Projective", 0f);
            Graphics.DrawTexture(destination, compositionSource, uv, 0, 0, 0, 0, Color.white, maskMaterial);
        }

        void ConfigureSliceMaterial(Color tint, in GimmickTransform transform,
            in GimmickMask mask, float waveBeat)
        {
            maskMaterial.SetFloat("_ClipLeft", mask.Left);
            maskMaterial.SetFloat("_ClipRight", mask.Right);
            maskMaterial.SetFloat("_ClipTop", mask.Top);
            maskMaterial.SetFloat("_ClipBottom", mask.Bottom);
            maskMaterial.SetFloat("_FeatherLeft", mask.FeatherLeft);
            maskMaterial.SetFloat("_FeatherRight", mask.FeatherRight);
            maskMaterial.SetFloat("_FeatherTop", mask.FeatherTop);
            maskMaterial.SetFloat("_FeatherBottom", mask.FeatherBottom);
            maskMaterial.SetFloat("_WaveTime", waveBeat);
            maskMaterial.SetVector("_WaveSpeed",
                new Vector2(transform.WaveSpeedX, transform.WaveSpeedY));
            maskMaterial.SetVector("_WavePeriod",
                new Vector2(transform.WavePeriodX, transform.WavePeriodY));
            maskMaterial.SetVector("_WaveAmp",
                new Vector2(transform.WaveAmpX, transform.WaveAmpY));
            maskMaterial.SetVector("_Texel", new Vector2(1f / 320f, 1f / 180f));
            maskMaterial.SetColor("_Color", tint);
        }

        void EnsureCaptureTexture()
        {
            if (capture != null) return;
            capture = new RenderTexture(CaptureWidthPx, CaptureHeightPx, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "LegacyProxyCapture",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            capture.Create();
        }

        void EnsureCompositionTexture()
        {
            if (composition != null) return;
            composition = new RenderTexture(CompositionWidthPx, CompositionHeightPx, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "LegacyProxyComposition",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            composition.Create();
        }

        void EnsureBackgroundTexture()
        {
            if (backgroundCapture != null) return;
            backgroundCapture = new RenderTexture(CaptureWidthPx, CaptureHeightPx, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "LegacyProxyBackground",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            backgroundCapture.Create();
        }

        static void ReleaseTarget(ref RenderTexture target)
        {
            if (target == null) return;
            target.Release();
            UnityEngine.Object.Destroy(target);
            target = null;
        }

        RenderTexture DrawCrt(RenderTexture input)
        {
            if (crtMaterial == null)
            {
                var shader = Shader.Find("Hidden/InfinityCreating/Crt");
                if (shader == null || !shader.isSupported) return input;
                crtMaterial = new Material(shader);
            }
            float scale = previewWidth > 0 ? Mathf.Max(1f, previewWidth / 320f)
                : Mathf.Max(1f, Mathf.Min(Screen.width / 320f, Screen.height / 180f));
            int w = Mathf.FloorToInt(320 * scale), h = Mathf.FloorToInt(180 * scale);
            if (crtOutput == null || crtOutput.width != w || crtOutput.height != h)
            {
                ReleaseTarget(ref crtOutput);
                crtOutput = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    { name = "CRT", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            crtMaterial.SetVector("_Optics", crtOptics);
            crtMaterial.SetVector("_Signal", crtSignal);
            crtMaterial.SetFloat("_Frame", (float)Math.Floor(activeTimeMs * .06));
            var signal = RenderTexture.GetTemporary(crtOutput.descriptor);
            try
            {
                signal.filterMode = FilterMode.Bilinear;
                signal.wrapMode = TextureWrapMode.Clamp;
                Graphics.Blit(input, signal, crtMaterial, 0);
                Graphics.Blit(signal, crtOutput, crtMaterial, 1);
            }
            finally { RenderTexture.ReleaseTemporary(signal); }
            return crtOutput;
        }

        void EnsurePostProcessedTexture()
        {
            int width = pixelized ? 320 : CompositionWidthPx;
            int height = pixelized ? 180 : CompositionHeightPx;
            if (postProcessed != null && postProcessed.width == width && postProcessed.height == height) return;
            ReleaseTarget(ref postProcessed);
            postProcessed = new RenderTexture(width, height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "LegacyProxyPostProcessed",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            postProcessed.Create();
        }

        void EnsureMaskMaterial()
        {
            if (maskMaterial != null || maskShaderMissing) return;
            var shader = Shader.Find("InfinityCreating/ProxyMask");
            if (shader == null)
            {
                maskShaderMissing = true;
                Debug.LogWarning("[Infinity/Creating] proxy mask shader missing; drawing proxy without mask");
                return;
            }
            maskMaterial = new Material(shader) { name = "ProxyMask" };
        }

        void EnsurePostProcessMaterial()
        {
            if (postProcessMaterial != null || postProcessShaderMissing) return;
            var shader = Shader.Find("InfinityCreating/ProxyPostProcess");
            if (shader == null || !shader.isSupported)
            {
                postProcessShaderMissing = true;
                Debug.LogWarning("[Infinity/Creating] Custom Gimmicks post-process shader missing "
                    + "or unsupported (found=" + (shader != null) + ", name="
                    + (shader != null ? shader.name : "null") + "); "
                    + "drawing the final composition without post-processing");
                return;
            }
            postProcessMaterial = new Material(shader) { name = "ProxyPostProcess" };
            Debug.Log($"[Infinity/Creating] proxy post shader={shader.name} supported={shader.isSupported}");
        }

        void EnsureGlowMaterial()
        {
            if (glowMaterial != null || glowShaderMissing) return;
            var shader = Shader.Find("InfinityCreating/FxGlow");
            if (shader == null || !shader.isSupported)
            {
                glowShaderMissing = true;
                Debug.LogWarning("[Infinity/Creating] fx_glow shader missing or unsupported "
                    + "(found=" + (shader != null) + ", name="
                    + (shader != null ? shader.name : "null") + "); skipping glow");
                return;
            }
            glowMaterial = new Material(shader) { name = "FxGlow" };
            Debug.Log($"[Infinity/Creating] fx_glow shader={shader.name} "
                + $"supported={shader.isSupported}");
        }

        RenderTexture EnsureGlowTexture(int index)
        {
            if (glowPasses[index] != null) return glowPasses[index];
            glowPasses[index] = CreateGlowTexture("LegacyFxGlow" + (index + 1));
            return glowPasses[index];
        }

        void EnsureGlowSourceTexture()
        {
            if (glowSource != null) return;
            glowSource = CreateGlowTexture("LegacyFxGlowSource");
        }

        void EnsureGlowCompositionTexture()
        {
            if (glowComposition != null) return;
            glowComposition = CreateCompositionTexture("LegacyFxGlowComposition");
        }

        static RenderTexture CreateGlowTexture(string name)
        {
            var texture = new RenderTexture(GimmickGlow.SurfaceWidth,
                GimmickGlow.SurfaceHeight, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            texture.Create();
            return texture;
        }

        RenderTexture CreateCompositionTexture(string name)
        {
            var texture = new RenderTexture(CompositionWidthPx, CompositionHeightPx, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            texture.Create();
            return texture;
        }

        void ConfigurePostProcessMaterial()
        {
            if (skin != null && postProcess.UsesNoise)
                postProcessMaterial.SetTexture("_NoiseTex", skin.ProxyPostProcessNoise());
            postProcessMaterial.SetFloat("_RamMode",
                postProcess.Kind == ProxyPostProcessKind.RamMain ? 1f : 0f);
            postProcessMaterial.SetFloat("_ShaderTime", postProcess.Time);
            postProcessMaterial.SetFloat("_Gray", postProcess.Gray);
            postProcessMaterial.SetFloat("_Barrel", postProcess.Barrel);
            postProcessMaterial.SetFloat("_HorizontalDistortion",
                postProcess.HorizontalDistortion);
            postProcessMaterial.SetFloat("_VerticalDistortion", postProcess.VerticalDistortion);
            postProcessMaterial.SetFloat("_FishEye", postProcess.FishEye);
            postProcessMaterial.SetFloat("_Vignette", postProcess.Vignette);
            postProcessMaterial.SetFloat("_Bloom", postProcess.Bloom);
            postProcessMaterial.SetFloat("_AberrationX", postProcess.AberrationX);
            postProcessMaterial.SetFloat("_AberrationY", postProcess.AberrationY);
            postProcessMaterial.SetFloat("_BarrelAberrationX",
                postProcess.BarrelAberrationX);
            postProcessMaterial.SetFloat("_BarrelAberrationY",
                postProcess.BarrelAberrationY);
            postProcessMaterial.SetFloat("_Glitch", postProcess.Glitch);
            postProcessMaterial.SetFloat("_GlitchOffset", postProcess.GlitchOffset);
            postProcessMaterial.SetFloat("_NoiseDisplacement",
                postProcess.NoiseDisplacement);
            postProcessMaterial.SetFloat("_ColoriseEnabled",
                postProcess.ColoriseEnabled ? 1f : 0f);
            postProcessMaterial.SetFloat("_ColoriseIntensity",
                postProcess.ColoriseIntensity);
            postProcessMaterial.SetColor("_ColoriseTint",
                postProcess.ColoriseTint);
            postProcessMaterial.SetFloat("_HueEnabled",
                postProcess.HueEnabled ? 1f : 0f);
            postProcessMaterial.SetFloat("_HueShift",
                postProcess.HueShift);
            postProcessMaterial.SetFloat("_HueSaturation",
                postProcess.HueSaturation);
            postProcessMaterial.SetFloat("_RedEnabled",
                postProcess.RedEnabled ? 1f : 0f);
            postProcessMaterial.SetFloat("_RedIntensity", postProcess.RedIntensity);
            postProcessMaterial.SetColor("_RedTint", postProcess.RedTint);
            postProcessMaterial.SetFloat("_FxInv", postProcess.Invert);
            postProcessMaterial.SetVector("_Move", postProcess.Move);
            postProcessMaterial.SetVector("_Sin", postProcess.Sin);
            postProcessMaterial.SetVector("_Cos", postProcess.Cos);
            postProcessMaterial.SetVector("_Tan", postProcess.Tan);
            postProcessMaterial.SetVector("_Twist1", postProcess.Twist[0]);
            postProcessMaterial.SetVector("_Twist2", postProcess.Twist[1]);
            postProcessMaterial.SetVector("_Twist3", postProcess.Twist[2]);
            postProcessMaterial.SetVector("_Twist4", postProcess.Twist[3]);
        }

        public void Clear()
        {
            Active = false;
            Composition = ProxyCompositionState.Identity;
            postProcess = ProxyPostProcessSettings.Identity;
            glowIntensity = 0f;
            lastGlowUpdateMs = double.NegativeInfinity;
            lastGlowIntensity = 0f;
            lastGlowSource = null;
            FullSurfaceOnly = false;
            activeTimeline = null;
            activeTimeMs = 0;
            activeBeat = 0f;
            proxyCount = 0;
        }

        void EnsureProxyBuffer(int required)
            => EnsureProxyBuffer(ref proxyBuffer, required);

        static void EnsureProxyBuffer(ref GimmickProxySnapshot[] buffer, int required)
        {
            buffer ??= Array.Empty<GimmickProxySnapshot>();
            if (buffer.Length < required)
                Array.Resize(ref buffer, required);
            for (int i = 0; i < required; i++)
                buffer[i] ??= new GimmickProxySnapshot();
        }

        public void Dispose()
        {
            ReleaseTarget(ref crtOutput);
            if (crtMaterial != null) UnityEngine.Object.Destroy(crtMaterial);
            crtMaterial = null;
            foreach (var surface in roomFilterSurfaces)
            {
                if (surface == null) continue;
                surface.Release();
                UnityEngine.Object.Destroy(surface);
            }
            Array.Clear(roomFilterSurfaces, 0, roomFilterSurfaces.Length);
            if (roomFilterMaterial != null) UnityEngine.Object.Destroy(roomFilterMaterial);
            roomFilterMaterial = null;
            if (chromaCapture != null)
            {
                chromaCapture.Release();
                UnityEngine.Object.Destroy(chromaCapture);
                chromaCapture = null;
            }
            if (chromaBackground != null)
            {
                chromaBackground.Release();
                UnityEngine.Object.Destroy(chromaBackground);
                chromaBackground = null;
            }
            if (chromaMaterial != null)
            {
                UnityEngine.Object.Destroy(chromaMaterial);
                chromaMaterial = null;
            }
            if (underwaterCapture != null)
            {
                underwaterCapture.Release();
                UnityEngine.Object.Destroy(underwaterCapture);
                underwaterCapture = null;
            }
            if (underwaterBackground != null)
            {
                underwaterBackground.Release();
                UnityEngine.Object.Destroy(underwaterBackground);
                underwaterBackground = null;
            }
            if (underwaterMaterial != null)
            {
                UnityEngine.Object.Destroy(underwaterMaterial);
                underwaterMaterial = null;
            }
            roomBackgroundSource = null;
            if (filmCapture != null)
            {
                filmCapture.Release();
                UnityEngine.Object.Destroy(filmCapture);
                filmCapture = null;
            }
            if (filmBackground != null)
            {
                filmBackground.Release();
                UnityEngine.Object.Destroy(filmBackground);
                filmBackground = null;
            }
            if (filmMaterial != null)
            {
                UnityEngine.Object.Destroy(filmMaterial);
                filmMaterial = null;
            }
            compositionSource = null;
            Clear();
            if (capture != null)
            {
                capture.Release();
                UnityEngine.Object.Destroy(capture);
                capture = null;
            }
            if (composition != null)
            {
                composition.Release();
                UnityEngine.Object.Destroy(composition);
                composition = null;
            }
            if (backgroundCapture != null)
            {
                backgroundCapture.Release();
                UnityEngine.Object.Destroy(backgroundCapture);
                backgroundCapture = null;
            }
            if (postProcessed != null)
            {
                postProcessed.Release();
                UnityEngine.Object.Destroy(postProcessed);
                postProcessed = null;
            }
            for (int i = 0; i < glowPasses.Length; i++)
            {
                if (glowPasses[i] == null) continue;
                glowPasses[i].Release();
                UnityEngine.Object.Destroy(glowPasses[i]);
                glowPasses[i] = null;
            }
            if (glowComposition != null)
            {
                glowComposition.Release();
                UnityEngine.Object.Destroy(glowComposition);
                glowComposition = null;
            }
            if (glowSource != null)
            {
                glowSource.Release();
                UnityEngine.Object.Destroy(glowSource);
                glowSource = null;
            }
            if (maskMaterial != null)
            {
                UnityEngine.Object.Destroy(maskMaterial);
                maskMaterial = null;
            }
            if (postProcessMaterial != null)
            {
                UnityEngine.Object.Destroy(postProcessMaterial);
                postProcessMaterial = null;
            }
            if (glowMaterial != null)
            {
                UnityEngine.Object.Destroy(glowMaterial);
                glowMaterial = null;
            }
        }
    }
}
