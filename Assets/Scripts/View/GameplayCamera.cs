using UnityEngine;

namespace InfinityCreating.View
{
    // One active camera per frame. Keep the original render queue (including interleaved VSP
    // sprites) and project the flat layers 1:1 at z=0. Only Stage receives the view transform.
    public sealed class GameplayCamera
    {
        readonly Camera flat;
        Camera perspective;
        public Transform Stage { get; }
        readonly Vector3[] corners = new Vector3[8];
        readonly Plane[] planes = new Plane[6];

        public GameplayCamera(Camera original, Transform parent)
        {
            flat = original;
            Stage = new GameObject("GameplayWorld").transform;
            Stage.SetParent(parent, false);
        }

        public Camera Apply(in Play.CameraGimmick s)
        {
            if (!s.Active)
            {
                if (perspective != null && perspective.enabled)
                {
                    perspective.targetTexture = null;
                    perspective.enabled = false;
                    flat.enabled = true;
                    Stage.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    Stage.localScale = Vector3.one;
                }
                return flat;
            }

            if (perspective == null)
            {
                perspective = new GameObject("Gameplay Perspective").AddComponent<Camera>();
                perspective.CopyFrom(flat);
                perspective.orthographic = false;
                perspective.nearClipPlane = 0.1f;
                perspective.farClipPlane = 16384;
            }
            flat.targetTexture = null;
            flat.enabled = false;
            perspective.enabled = true;
            perspective.fieldOfView = (float)s.Fov;
            perspective.transform.position = new Vector3(160, 90, -(float)s.Distance);

            var pivot = new Vector3((float)s.PivotX, (float)s.PivotY, (float)s.PivotZ);
            var offset = new Vector3((float)s.X, -(float)s.Y, (float)s.Z);
            var rotation = Quaternion.Euler((float)s.RotX, -(float)s.RotY, -(float)s.RotZ);
            Stage.localScale = Vector3.one * (float)s.Zoom;
            Stage.SetLocalPositionAndRotation(pivot + offset - rotation * (pivot * (float)s.Zoom), rotation);
            return perspective;
        }

        // Clip the twelve frustum edges against the note plane in field coordinates.
        // A radius about the fieldrot pivot remains conservative for every lane rotation.
        public float PrepareCulling(float pivotY)
        {
            GeometryUtility.CalculateFrustumPlanes(perspective, planes);
            var inverse = Stage.worldToLocalMatrix;
            for (int i = 0; i < 8; i++)
            {
                float z = i < 4 ? perspective.nearClipPlane : perspective.farClipPlane;
                var point = perspective.ViewportToWorldPoint(new Vector3(i & 1, (i >> 1) & 1, z));
                corners[i] = inverse.MultiplyPoint3x4(point);
            }
            var pivot = new Vector2((float)Play.NoteFieldRotation.DefaultPivotX, pivotY);
            float radius = 0;
            for (int i = 0; i < 8; i++)
            for (int bit = 1; bit <= 4; bit *= 2)
            {
                if ((i & bit) != 0) continue;
                Vector3 a = corners[i], b = corners[i | bit];
                // Include the tiny stable sorting offsets of overlapping sprites.
                if (a.z > 0.02f && b.z > 0.02f || a.z < -0.02f && b.z < -0.02f) continue;
                if (Mathf.Abs(a.z - b.z) < 0.00001f)
                {
                    radius = Mathf.Max(radius, Vector2.Distance(a, pivot));
                    radius = Mathf.Max(radius, Vector2.Distance(b, pivot));
                    continue;
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    float t = (a.z + side * 0.02f) / (a.z - b.z);
                    radius = Mathf.Max(radius, Vector2.Distance(Vector3.Lerp(a, b, t), pivot));
                }
            }
            return radius + Mathf.Abs(pivotY - 90) + 16;
        }

        public bool Visible(float x, float y, float radius)
        {
            Vector3 center = Stage.TransformPoint(x, y, 0);
            float extent = (radius + 0.02f) * Stage.localScale.x;
            foreach (var plane in planes)
                if (plane.GetDistanceToPoint(center) < -extent) return false;
            return true;
        }

        public void Dispose()
        {
            if (perspective == null) return;
            if (flat != null) flat.enabled = true;
            Object.Destroy(perspective.gameObject);
        }
    }
}
