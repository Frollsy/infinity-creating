using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>Blurs the ambient particle layer before the playfield is drawn.</summary>
    public sealed class ParticleGlowView
    {
        /// <summary>Values written outside the .vsm timeline (custom mpf scripts).</summary>
        public Play.ModValueStore Mods { get; set; }
        public const int SourceLayer = 29;
        static readonly float[] Radii = { 3.031433f, -9.189587f, 27.857618f, -84.44851f, 256f };

        readonly RenderTexture[] passes = new RenderTexture[Radii.Length];
        Camera captureCamera;
        RenderTexture source;
        SpriteRenderer overlay;
        Material blur;
        Material composite;

        public void Render(Camera gameplayCamera, Transform gameplayRoot, VsmTimeline timeline,
            double timeMs, bool enabled)
        {
            float intensity = (float)Play.ModRead.At(Mods, timeline, "fx_particleglow", timeMs, 0.5);
            if (!enabled || !float.IsFinite(intensity) || intensity <= 0f)
            {
                Hide();
                return;
            }
            if (overlay == null && !Initialize(gameplayRoot)) return;

            captureCamera.CopyFrom(gameplayCamera);
            captureCamera.enabled = false;
            captureCamera.transform.SetPositionAndRotation(
                gameplayCamera.transform.position, gameplayCamera.transform.rotation);
            captureCamera.targetTexture = source;
            captureCamera.rect = new Rect(0f, 0f, 1f, 1f);
            captureCamera.aspect = 320f / 180f;
            captureCamera.cullingMask = 1 << SourceLayer;
            captureCamera.clearFlags = CameraClearFlags.SolidColor;
            captureCamera.backgroundColor = Color.clear;
            captureCamera.Render();

            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture input = source;
                for (int index = 0; index < passes.Length; index++)
                {
                    blur.SetFloat("_GlowRadius", Radii[index]);
                    Graphics.Blit(input, passes[index], blur, 0);
                    input = passes[index];
                }
            }
            finally { RenderTexture.active = previous; }
            composite.SetFloat("_ParticleGlow", Mathf.Clamp01(intensity));
            overlay.enabled = true;
        }

        public void Hide()
        {
            if (overlay != null) overlay.enabled = false;
        }

        bool Initialize(Transform gameplayRoot)
        {
            var blurShader = Shader.Find("InfinityCreating/FxGlow");
            var compositeShader = Shader.Find("InfinityCreating/ParticleGlowComposite");
            if (blurShader == null || compositeShader == null
                || !blurShader.isSupported || !compositeShader.isSupported) return false;

            blur = new Material(blurShader);
            blur.SetFloat("_GlowGamma", 0f);
            composite = new Material(compositeShader);
            captureCamera = new GameObject("Particle Glow Capture").AddComponent<Camera>();
            captureCamera.enabled = false;
            source = CreateSurface("ParticleGlowSource");
            for (int index = 0; index < passes.Length; index++)
            {
                passes[index] = CreateSurface("ParticleGlow" + (index + 1));
                composite.SetTexture("_Glow" + (index + 1), passes[index]);
            }

            overlay = new GameObject("Particle Glow").AddComponent<SpriteRenderer>();
            overlay.transform.SetParent(gameplayRoot, true);
            overlay.gameObject.layer = gameplayRoot.gameObject.layer;
            var white = Texture2D.whiteTexture;
            overlay.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            overlay.sharedMaterial = composite;
            overlay.sortingOrder = RenderPriority.GlowFront;
            overlay.transform.position = new Vector3(160f, 90f, 0f);
            overlay.transform.localScale = new Vector3(320f / white.width, 180f / white.height, 1f);
            overlay.enabled = false;
            return true;
        }

        static RenderTexture CreateSurface(string name)
        {
            var texture = new RenderTexture(320, 180, 0, RenderTextureFormat.ARGB32)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.Create();
            return texture;
        }

        public void Dispose()
        {
            if (captureCamera != null) Object.Destroy(captureCamera.gameObject);
            if (overlay != null)
            {
                Object.Destroy(overlay.sprite);
                Object.Destroy(overlay.gameObject);
            }
            if (blur != null) Object.Destroy(blur);
            if (composite != null) Object.Destroy(composite);
            if (source != null) source.Release();
            Object.Destroy(source);
            foreach (var pass in passes)
            {
                if (pass == null) continue;
                pass.Release();
                Object.Destroy(pass);
            }
        }
    }
}
