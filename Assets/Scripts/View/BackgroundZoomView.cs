using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed class BackgroundZoomView
    {
        const int ZoomPriority = -300;
        const int ZoomPass = 4;
        readonly string filterShader;
        readonly string surfaceName;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Renderer> hidden = new List<Renderer>();
        RenderTexture source;
        RenderTexture filtered;
        SpriteRenderer overlay;
        Material blurMaterial;
        Material overlayMaterial;

        public BackgroundZoomView(string filterShader = "InfinityCreating/RoomFilters",
            string surfaceName = "Zoom Background")
        {
            this.filterShader = filterShader;
            this.surfaceName = surfaceName;
        }

        public void Render(Camera camera, Transform gameplayRoot, float intensity)
        {
            Hide();
            if (intensity == 0f) return;
            var material = Prepare(gameplayRoot);
            if (material == null) return;
            material.SetFloat("_ZoomIntensity", intensity);
            Capture(camera, gameplayRoot, ZoomPriority, ZoomPass, camera.backgroundColor);
        }

        internal Material Prepare(Transform gameplayRoot)
            => overlay != null || Initialize(gameplayRoot) ? blurMaterial : null;

        internal void Capture(Camera camera, Transform gameplayRoot, int priority, int pass, Color clear)
        {
            Hide();
            // The filter consumes the background up to its own depth.
            gameplayRoot.GetComponentsInChildren(false, renderers);
            foreach (var renderer in renderers)
            {
                if (!renderer.enabled || renderer.forceRenderingOff || renderer.sortingOrder < priority)
                    continue;
                hidden.Add(renderer);
                renderer.forceRenderingOff = true;
            }

            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            Color previousClear = camera.backgroundColor;
            try
            {
                camera.targetTexture = source;
                camera.backgroundColor = clear;
                camera.Render();
                Graphics.Blit(source, filtered, blurMaterial, pass);
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.backgroundColor = previousClear;
                RenderTexture.active = previousActive;
                foreach (var renderer in hidden) renderer.forceRenderingOff = false;
                hidden.Clear();
                renderers.Clear();
            }
            overlay.sortingOrder = priority;
            overlay.enabled = true;
        }

        public void Hide()
        {
            if (overlay != null) overlay.enabled = false;
        }

        bool Initialize(Transform gameplayRoot)
        {
            var filters = Shader.Find(filterShader);
            var surface = Shader.Find("InfinityCreating/BackgroundSurface");
            if (filters == null || surface == null || !filters.isSupported || !surface.isSupported)
                return false;
            blurMaterial = new Material(filters);
            overlayMaterial = new Material(surface);
            source = CreateSurface(surfaceName + " Source");
            filtered = CreateSurface(surfaceName + " Filtered");
            overlayMaterial.SetTexture("_Surface", filtered);

            overlay = new GameObject(surfaceName).AddComponent<SpriteRenderer>();
            overlay.transform.SetParent(gameplayRoot, true);
            overlay.gameObject.layer = gameplayRoot.gameObject.layer;
            overlay.transform.position = new Vector3(160f, 90f, 0f);
            var white = Texture2D.whiteTexture;
            overlay.sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            overlay.sharedMaterial = overlayMaterial;
            overlay.sortingOrder = ZoomPriority;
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
            if (overlay != null)
            {
                Object.Destroy(overlay.sprite);
                Object.Destroy(overlay.gameObject);
            }
            Object.Destroy(blurMaterial);
            Object.Destroy(overlayMaterial);
            if (source != null) source.Release();
            if (filtered != null) filtered.Release();
            Object.Destroy(source);
            Object.Destroy(filtered);
        }
    }
}
