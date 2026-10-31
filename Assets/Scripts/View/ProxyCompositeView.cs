using System;
using System.Collections.Generic;
using InfinityCreating.Play;
using UnityEngine;

namespace InfinityCreating.View
{
    /// <summary>
    /// First legacy-proxy compositor. The gameplay camera renders into a 1280x720 texture, then
    /// this view restores the fixed side margins and draws each cropped proxy from high index to
    /// low index. This milestone covers crop, translation, scale, rotation and alpha; shader wave,
    /// skew, projective transforms and full UI/particle capture remain follow-up work.
    /// </summary>
    public sealed class ProxyCompositeView : IGimmickLayer
    {
        const int CaptureWidth = 1280;
        const int CaptureHeight = 720;
        const float CenterX = 160f;
        const float CenterY = 82f;

        RenderTexture capture;
        IReadOnlyList<GimmickProxySnapshot> proxies = Array.Empty<GimmickProxySnapshot>();

        public bool Active { get; private set; }
        public int Count => proxies.Count;
        public RenderTexture CaptureTexture => capture;

        public GimmickCrop Crop(int index)
            => index >= 0 && index < proxies.Count ? proxies[index].Crop : GimmickCrop.LaneStrip(0);

        public GimmickTransform Transform(int index)
            => index >= 0 && index < proxies.Count
                ? proxies[index].Transform
                : GimmickTransform.Identity;

        public bool BeginFrame(VsmTimeline timeline, double timeMs, bool custom,
            bool captureAllowed)
        {
            Active = captureAllowed && timeline != null && timeline.HasProxyEvents;
            if (!Active)
            {
                proxies = Array.Empty<GimmickProxySnapshot>();
                return false;
            }
            EnsureCaptureTexture();
            proxies = GimmickProxySampler.Sample(timeline, timeMs, custom);
            return true;
        }

        public void Draw()
        {
            if (!Active || capture == null || Event.current.type != EventType.Repaint) return;

            float scale = Screen.height / 180f;
            float originX = (Screen.width - 320f * scale) * 0.5f;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture);

            // Base/Custom restore the side and footer regions before compositing transformed
            // copies of the center playfield.
            DrawRegion(0f, 0f, 81f, 180f, Color.white, scale, originX);
            DrawRegion(239f, 0f, 81f, 180f, Color.white, scale, originX);
            DrawRegion(81f, 165f, 158f, 15f, Color.white, scale, originX);

            for (int i = proxies.Count - 1; i >= 0; i--)
            {
                var proxy = proxies[i];
                if (proxy == null || !proxy.Renderable || proxy.Transform.Alpha <= 0f)
                    continue;
                DrawProxy(proxy, scale, originX);
            }
            GUI.color = Color.white;
            GUI.matrix = Matrix4x4.identity;
        }

        void DrawProxy(GimmickProxySnapshot proxy, float scale, float originX)
        {
            var crop = proxy.Crop;
            var transform = proxy.Transform;
            if (crop.Width <= 0.0001f || crop.Height <= 0.0001f) return;

            float baseLeft = 113f - transform.WaveAmpX;
            float destinationLeft = crop.Left - baseLeft;
            var screen = Matrix4x4.Translate(new Vector3(originX, 0f, 0f))
                * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var translation = Matrix4x4.Translate(new Vector3(
                CenterX + transform.OffsetX, CenterY + transform.OffsetY, 0f));
            var skew = Matrix4x4.identity;
            skew.m01 = -transform.SkewX;
            skew.m10 = -transform.SkewY;
            var rotation = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f,
                -transform.RotationDeg));
            var scaleMatrix = Matrix4x4.Scale(new Vector3(
                transform.ScaleX, transform.ScaleY, 1f));
            var origin = Matrix4x4.Translate(new Vector3(-47f, -82f, 0f));
            var oldMatrix = GUI.matrix;
            GUI.matrix = screen * translation * skew * rotation * scaleMatrix * origin;
            var uv = new Rect(crop.Left / 320f, 1f - crop.Bottom / 180f,
                crop.Width / 320f, crop.Height / 180f);
            DrawLogicalRegion(destinationLeft, crop.Top, crop.Width, crop.Height,
                new Color(1f, 1f, 1f, Mathf.Clamp01(transform.Alpha)),
                uv);
            GUI.matrix = oldMatrix;
        }

        void DrawRegion(float x, float y, float width, float height, Color tint,
            float scale, float originX, Rect? uv = null)
        {
            GUI.color = tint;
            var dest = new Rect(originX + x * scale, y * scale, width * scale, height * scale);
            Rect texCoords = uv ?? new Rect(x / 320f, 1f - (y + height) / 180f,
                width / 320f, height / 180f);
            GUI.DrawTextureWithTexCoords(dest, capture, texCoords, true);
        }

        void DrawLogicalRegion(float x, float y, float width, float height, Color tint,
            Rect uv)
        {
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(new Rect(x, y, width, height), capture, uv, true);
        }

        void EnsureCaptureTexture()
        {
            if (capture != null) return;
            capture = new RenderTexture(CaptureWidth, CaptureHeight, 0,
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

        public void Clear()
        {
            Active = false;
            proxies = Array.Empty<GimmickProxySnapshot>();
        }

        public void Dispose()
        {
            Clear();
            if (capture == null) return;
            capture.Release();
            UnityEngine.Object.Destroy(capture);
            capture = null;
        }
    }
}
