using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// Draws Custom Gimmicks .vsp images as independent sprites. This is intentionally not a
    /// RenderTexture/proxy layer: each image owns a reusable SpriteRenderer and only reads the
    /// immutable ImageMotionSnapshot supplied by the game shell.
    /// </summary>
    public sealed class GimmickImageView
    {
        readonly Transform root;
        readonly SkinProvider skin;
        readonly Dictionary<VspImage, Entry> entries = new Dictionary<VspImage, Entry>();
        readonly List<UnityEngine.Object> ownedObjects = new List<UnityEngine.Object>();
        ImageMotionSnapshot[] motionBuffer = Array.Empty<ImageMotionSnapshot>();
        int motionCount;
        internal int CanvasCount => motionCount;
        internal ImageMotionSnapshot CanvasImage(int i) => motionBuffer[i];
        internal Sprite CanvasSprite(int i)
        {
            var s=motionBuffer[i];
            if (!entries.TryGetValue(s.Image,out var entry) || entry.Frames.Length==0) return null;
            return entry.Frames[Mathf.Clamp(s.FrameIndex,0,entry.Frames.Length-1)];
        }
        bool visible = true;
        bool backgroundOnly;
        Material shearMaterial;
        MaterialPropertyBlock shearBlock;
        bool shearShaderMissing;

        const string ShearShaderName = "InfinityCreating/VspSprite";
        static readonly int ShearMatrixId = Shader.PropertyToID("_ShearM");

        sealed class Entry
        {
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public Material Material;
        }

        public GimmickImageView(Transform parent, SkinProvider skinProvider)
        {
            var go = new GameObject("GimmickImages");
            go.transform.SetParent(parent, false);
            if (parent != null) go.layer = parent.gameObject.layer;
            root = go.transform;
            skin = skinProvider;
        }

        public int ImageCount => entries.Count;

        public void SetCatalog(VspCatalog catalog)
        {
            Clear();
            skin?.ClearChartImageCache();
            if (catalog == null) return;
            EnsureMotionBuffer(catalog.Images.Count);
            EnsureShearMaterial();

            foreach (var image in catalog.Images)
            {
                Texture2D texture = skin != null ? skin.ChartImage(image.AssetPath) : null;
                if (texture == null)
                {
                    Debug.LogWarning("[Infinity/Creating] VSP image unavailable at render time: "
                        + image.AssetPath);
                    continue;
                }
                if (texture.width % image.Frames != 0)
                {
                    Debug.LogWarning("[Infinity/Creating] VSP strip no longer divides by frames: "
                        + image.AssetPath);
                    continue;
                }

                var frames = new Sprite[image.Frames];
                int frameWidth = texture.width / image.Frames;
                for (int frame = 0; frame < image.Frames; frame++)
                {
                    var sprite = Sprite.Create(texture,
                        new Rect(frame * frameWidth, 0, frameWidth, texture.height),
                        new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
                    sprite.name = image.Id + "_" + frame;
                    frames[frame] = sprite;
                    ownedObjects.Add(sprite);
                }

                var go = new GameObject("vsp_" + image.Id);
                go.transform.SetParent(root, false);
                go.layer = root.gameObject.layer;
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sortingOrder = RenderPriority.ClampVsp(image.LayerPriority);
                renderer.enabled = false;

                // A per-image material keeps _MainTex bound to this strip, so the shear shader does
                // not depend on sprite-side texture binding.
                Material material = null;
                if (shearMaterial != null)
                {
                    material = new Material(shearMaterial) { name = "VspSprite_" + image.Id };
                    material.mainTexture = texture;
                    renderer.sharedMaterial = material;
                    ownedObjects.Add(material);
                }

                entries.Add(image, new Entry
                {
                    Renderer = renderer,
                    Frames = frames,
                    Material = material,
                });
                ownedObjects.Add(go);
            }
            SetVisible(visible);
        }

        /// <summary>Gameplay path: samples into a per-chart snapshot pool with no frame allocations.</summary>
        public void Render(VsmTimeline timeline, VspCatalog catalog,
            NoteMotionSnapshot noteMotion, double visualTimeMs,
            Play.ModValueStore store = null)
        {
            motionCount = ImageMotionSampler.SampleInto(
                timeline, catalog, noteMotion, visualTimeMs, motionBuffer, store);
            ClearRenderers();
            if (!visible) return;
            for (int i = 0; i < motionCount; i++)
                RenderSnapshot(motionBuffer[i], i);
        }

        public void Render(IReadOnlyList<ImageMotionSnapshot> snapshots)
        {
            ClearRenderers();
            if (!visible || snapshots == null) return;

            for (int i = 0; i < snapshots.Count; i++)
                RenderSnapshot(snapshots[i], i);
        }

        void RenderSnapshot(ImageMotionSnapshot image, int order)
        {
            if (image == null ||
                !entries.TryGetValue(image.Image, out var entry) ||
                entry.Renderer == null || entry.Frames == null || entry.Frames.Length == 0)
                return;
            if (backgroundOnly && entry.Renderer.sortingOrder >= RenderPriority.Track)
                return;

            float alpha = Mathf.Clamp01((float)image.Alpha);
            if (alpha <= 0f) return;
            int frame = Mathf.Clamp(image.FrameIndex, 0, entry.Frames.Length - 1);
            var transform = entry.Renderer.transform;
            entry.Renderer.sprite = entry.Frames[frame];
            entry.Renderer.color = new Color(image.Red / 255f, image.Green / 255f,
                image.Blue / 255f, alpha);
            transform.localPosition = new Vector3(
                (float)image.X,
                (float)(180.0 - image.Y),
                -order * 0.0001f);

            if (entry.Material != null)
            {
                // Scale, shear and rotation all live in the shader matrix, which is the only way
                // to reproduce imgskewx_/imgskewy_ (a Unity TRS transform cannot express shear).
                transform.localRotation = Quaternion.identity;
                transform.localScale = Vector3.one;
                shearBlock ??= new MaterialPropertyBlock();
                shearBlock.Clear();
                shearBlock.SetVector(ShearMatrixId, ShearMatrix(image));
                entry.Renderer.SetPropertyBlock(shearBlock);
            }
            else
            {
                transform.localRotation = Quaternion.Euler(0f, 0f, (float)-image.Rotation);
                transform.localScale = new Vector3(
                    (float)(image.Width / Math.Max(1.0, image.FramePixelWidth)),
                    (float)(image.Height / Math.Max(1.0, image.FramePixelHeight)),
                    1f);
            }
            entry.Renderer.enabled = true;
        }

        /// <summary>
        /// Reproduces the world matrix from o_csm_sprite_drawer_Draw_0.gml:
        ///   x' = fsx*(cos - skewy*sin)*u + fsy*(skewx*cos - sin)*v
        ///   y' = fsx*(sin + skewy*cos)*u + fsy*(skewx*sin + cos)*v
        /// which is scale, then shear, then rotation. The GameMaker result is Y-down, so the row
        /// signs are flipped back into Unity's Y-up space; with zero skew this is rotation by
        /// -Rotation, matching the plain transform path.
        /// </summary>
        internal static Vector4 ShearMatrix(ImageMotionSnapshot image)
        {
            double scaleX = image.Width / Math.Max(1.0, image.FramePixelWidth);
            double scaleY = image.Height / Math.Max(1.0, image.FramePixelHeight);
            double radians = image.Rotation * Math.PI / 180.0;
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            double skewX = image.SkewX;
            double skewY = image.SkewY;
            return new Vector4(
                (float)(scaleX * (cos - skewY * sin)),
                (float)(-scaleY * (skewX * cos - sin)),
                (float)(-scaleX * (sin + skewY * cos)),
                (float)(scaleY * (skewX * sin + cos)));
        }

        void EnsureShearMaterial()
        {
            if (shearMaterial != null || shearShaderMissing) return;
            var shader = Shader.Find(ShearShaderName);
            if (shader == null)
            {
                shearShaderMissing = true;
                Debug.LogWarning("[Infinity/Creating] shader " + ShearShaderName
                    + " missing; imgskewx_/imgskewy_ fall back to a plain transform");
                return;
            }
            shearMaterial = new Material(shader) { name = "VspSprite" };
        }

        void ClearRenderers()
        {
            foreach (var entry in entries.Values)
                if (entry.Renderer != null) entry.Renderer.enabled = false;
        }

        void EnsureMotionBuffer(int required)
        {
            if (motionBuffer.Length < required)
                Array.Resize(ref motionBuffer, required);
            for (int i = 0; i < required; i++)
                motionBuffer[i] ??= new ImageMotionSnapshot();
        }

        public void SetVisible(bool value)
        {
            visible = value;
            if (root != null && root.gameObject.activeSelf != value)
                root.gameObject.SetActive(value);
            if (!value)
            {
                foreach (var entry in entries.Values)
                    if (entry.Renderer != null) entry.Renderer.enabled = false;
            }
        }

        /// <summary>
        /// Filters the background-only camera pass. Images at or above the track priority are
        /// gameplay content and must come from the proxy capture instead.
        /// </summary>
        public void SetBackgroundOnly(bool value)
        {
            backgroundOnly = value;
            if (!value) return;
            foreach (var entry in entries.Values)
                if (entry.Renderer != null &&
                    entry.Renderer.sortingOrder >= RenderPriority.Track)
                    entry.Renderer.enabled = false;
        }

        public void Clear()
        {
            motionCount = 0;
            entries.Clear();
            for (int i = 0; i < ownedObjects.Count; i++)
            {
                var obj = ownedObjects[i];
                if (obj == null) continue;
                if (obj is GameObject gameObject) gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
                else UnityEngine.Object.DestroyImmediate(obj);
            }
            ownedObjects.Clear();
        }

    }
}
