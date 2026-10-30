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
        bool visible = true;

        sealed class Entry
        {
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
        }

        public GimmickImageView(Transform parent, SkinProvider skinProvider)
        {
            var go = new GameObject("GimmickImages");
            go.transform.SetParent(parent, false);
            root = go.transform;
            skin = skinProvider;
        }

        public int ImageCount => entries.Count;

        public void SetCatalog(VspCatalog catalog)
        {
            Clear();
            skin?.ClearChartImageCache();
            if (catalog == null) return;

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
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sortingOrder = ClampSortingOrder(image.LayerPriority);
                renderer.enabled = false;
                entries.Add(image, new Entry { Renderer = renderer, Frames = frames });
                ownedObjects.Add(go);
            }
            SetVisible(visible);
        }

        public void Render(IReadOnlyList<ImageMotionSnapshot> snapshots)
        {
            foreach (var entry in entries.Values)
                if (entry.Renderer != null) entry.Renderer.enabled = false;
            if (!visible || snapshots == null) return;

            for (int i = 0; i < snapshots.Count; i++)
            {
                var image = snapshots[i];
                if (!entries.TryGetValue(image.Image, out var entry) ||
                    entry.Renderer == null || entry.Frames == null || entry.Frames.Length == 0)
                    continue;

                float alpha = Mathf.Clamp01((float)image.Alpha);
                if (alpha <= 0f) continue;
                int frame = Mathf.Clamp(image.FrameIndex, 0, entry.Frames.Length - 1);
                var transform = entry.Renderer.transform;
                entry.Renderer.sprite = entry.Frames[frame];
                entry.Renderer.color = new Color(image.Red / 255f, image.Green / 255f,
                    image.Blue / 255f, alpha);
                transform.localPosition = new Vector3(
                    (float)image.X,
                    (float)(180.0 - image.Y),
                    -i * 0.0001f);
                transform.localRotation = Quaternion.Euler(0f, 0f, (float)-image.Rotation);
                transform.localScale = new Vector3(
                    (float)(image.Width / Math.Max(1.0, image.FramePixelWidth)),
                    (float)(image.Height / Math.Max(1.0, image.FramePixelHeight)),
                    1f);
                entry.Renderer.enabled = true;
            }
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

        public void Clear()
        {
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

        static int ClampSortingOrder(double priority)
        {
            if (priority <= short.MinValue) return short.MinValue;
            if (priority >= short.MaxValue) return short.MaxValue;
            return (int)Math.Round(priority, MidpointRounding.AwayFromZero);
        }
    }
}
