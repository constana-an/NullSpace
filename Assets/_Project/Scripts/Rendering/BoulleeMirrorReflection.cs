using System.Diagnostics;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 mirror face: a planar reflection (A11, ArtBible/Ch5_A11_Plan.md P1.4). The A10 probe gave the face the
    /// hall as a box-projected 256 px cube, a soft blur in which the skylight's frame never read. Each frame the face can
    /// be seen, a hidden camera renders the hall from the eye mirrored in the face's plane into a half-resolution HDR
    /// texture (as chapter 4's <see cref="PlanarMirror"/>, which stays as it is: LDR, 12 m); SHD_Boullee_Prop samples it on
    /// the mirror-face vertices (mode 6) at their own screen position, per renderer (<c>_MirrorReflOn</c>,
    /// <c>_MirrorReflTex</c>). The face turns with the mirror's yaw head: its plane is kept in the renderer's space.
    /// Not rendered when the eye is behind the face, farther than <see cref="MaxDistance"/>, or the face is outside the
    /// view. Presentation only: no collider, nothing gameplay reads.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)] // after the player camera, the view motion and BoulleeMirrorArt's yaw head
    public sealed class BoulleeMirrorReflection : MonoBehaviour
    {
        public const float MaxDistance = 40f;
        const float ClipOffset = 0.01f;
        static readonly int TexId = Shader.PropertyToID("_MirrorReflTex");
        static readonly int OnId = Shader.PropertyToID("_MirrorReflOn");
        static readonly int RectId = Shader.PropertyToID("_MirrorReflRect");
        /// <summary>A15: texture sizes are rounded up to this many pixels (fewer re-allocations as the face moves).</summary>
        const int SizeStep = 64;

        [SerializeField] Renderer face;
        /// <summary>Face normal in the face renderer's space (points out of the mirror).</summary>
        [SerializeField] Vector3 localNormal = Vector3.forward;
        /// <summary>The face's centre in the face renderer's space.</summary>
        [SerializeField] Vector3 localPoint;
        [SerializeField] float faceRadius = 1f;
        [SerializeField, Range(0.25f, 1f)] float resolutionScale = 0.5f;
        // A15.2: the player camera's renderer (the hall's renderer has no SSAO and so no depth-normals prepass); -1 =
        // the pipeline default
        [SerializeField] int rendererIndex = -1;

        public int RendererIndex { get => rendererIndex; set => rendererIndex = value; }

        Camera m_Reflection;
        RenderTexture m_Texture;
        Vector4 m_Rect = new Vector4(0f, 0f, 1f, 1f);
        MaterialPropertyBlock m_Block;
        Camera m_Viewer;
        readonly Plane[] m_Frustum = new Plane[6];
        readonly Stopwatch m_Watch = new Stopwatch();

        public Renderer Face => face;
        /// <summary>Frames a reflection was rendered (tests, frame-time notes).</summary>
        public int RenderCount { get; private set; }
        public int ReuseCount { get; private set; }
        internal static bool? TourAdaptive;
        Matrix4x4 m_Eye, m_Lens, m_FacePose;
        Vector2Int m_Pixels;
        double m_RefreshAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTour() => TourAdaptive = null;

        // Only the reflection texture is reused. The primary view, beam and interaction
        // continue at full rate. Even with a fixed eye the room may be animating.
        bool CanReuse(Camera viewer)
        {
            if (!(TourAdaptive ?? Core.GameSettings.AdaptiveReflections))
            {
                m_RefreshAt = 0;
                return false;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            var pixels = new Vector2Int(viewer.pixelWidth, viewer.pixelHeight);
            if (now < m_RefreshAt && m_Texture != null && m_Texture.IsCreated() && pixels == m_Pixels
                && viewer.worldToCameraMatrix.Equals(m_Eye) && viewer.projectionMatrix.Equals(m_Lens)
                && face.localToWorldMatrix.Equals(m_FacePose)) return true;

            m_Eye = viewer.worldToCameraMatrix;
            m_Lens = viewer.projectionMatrix;
            m_FacePose = face.localToWorldMatrix;
            m_Pixels = pixels;
            m_RefreshAt = now + 1.0 / 30.0 - 0.001;
            return false;
        }
        /// <summary>CPU time of the last reflection render call (submission), ms.</summary>
        public double LastRenderMs { get; private set; }

        public Vector3 PlanePoint => face.transform.TransformPoint(localPoint);
        public Vector3 PlaneNormal => face.transform.TransformDirection(localNormal).normalized;

        public void Configure(Renderer faceRenderer, Vector3 normal, Vector3 point, float radius)
        {
            face = faceRenderer;
            localNormal = normal;
            localPoint = point;
            faceRadius = radius;
        }

        void LateUpdate()
        {
            if (m_Viewer == null || !m_Viewer.isActiveAndEnabled)
            {
                var player = FindAnyObjectByType<PlayerCamera>();
                m_Viewer = player != null ? player.GetComponent<Camera>() : Camera.main;
            }
            if (m_Viewer == null || !ShouldRender(m_Viewer)) { SetOn(false); return; }
            // A15 (Ch5_A15_Plan, frame time at native resolution): the reflection was rendered over the whole screen at
            // half resolution while the face covers a small part of it; now only over the face's screen rectangle, at
            // the same texel density (same look, a fraction of the pixels)
            if (CanReuse(m_Viewer))
            {
                ReuseCount++;
                return;
            }
            Rect r = FaceRect(m_Viewer);
            RenderFor(m_Viewer, Mathf.Max(16, Mathf.RoundToInt(m_Viewer.pixelWidth * resolutionScale * r.width)),
                Mathf.Max(16, Mathf.RoundToInt(m_Viewer.pixelHeight * resolutionScale * r.height)), r);
        }

        /// <summary>A15: the face's rectangle in the viewer's viewport (0..1), padded; the whole screen if the face
        /// reaches behind the eye.</summary>
        public Rect FaceRect(Camera viewer)
        {
            Vector3 n = PlaneNormal, p = PlanePoint;
            Vector3 a = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(n, a);
            float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
            for (int i = 0; i < 16; i++)
            {
                float t = i * Mathf.PI / 8f;
                Vector3 w = p + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * (faceRadius * 1.08f);
                Vector3 v = viewer.WorldToViewportPoint(w);
                if (v.z <= viewer.nearClipPlane) return new Rect(0f, 0f, 1f, 1f);
                x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y);
            }
            const float pad = 0.01f;
            x0 = Mathf.Clamp01(x0 - pad); y0 = Mathf.Clamp01(y0 - pad); x1 = Mathf.Clamp01(x1 + pad); y1 = Mathf.Clamp01(y1 + pad);
            if (x1 - x0 < 0.01f || y1 - y0 < 0.01f) return new Rect(0f, 0f, 1f, 1f);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>Whether <paramref name="viewer"/> can see the face this frame.</summary>
        public bool ShouldRender(Camera viewer)
        {
            if (face == null || !face.enabled || face.forceRenderingOff || !face.gameObject.activeInHierarchy) return false;
            Vector3 eye = viewer.transform.position;
            if (Vector3.Dot(eye - PlanePoint, PlaneNormal) <= 0.01f) return false;
            if ((eye - PlanePoint).sqrMagnitude > MaxDistance * MaxDistance) return false;
            GeometryUtility.CalculateFrustumPlanes(viewer, m_Frustum);
            return GeometryUtility.TestPlanesAABB(m_Frustum, new Bounds(PlanePoint, Vector3.one * (2f * faceRadius)));
        }

        /// <summary>Renders the reflection seen by <paramref name="viewer"/> and binds it to the face (also used by
        /// edit-mode captures).</summary>
        public void RenderFor(Camera viewer, int width, int height) => RenderFor(viewer, width, height, new Rect(0f, 0f, 1f, 1f));

        /// <summary>A15: renders only <paramref name="viewport"/> (the viewer's viewport, 0..1) of the reflection into a
        /// <paramref name="width"/> x <paramref name="height"/> texture.</summary>
        public void RenderFor(Camera viewer, int width, int height, Rect viewport)
        {
            if (face == null) return;
            EnsureCamera();
            EnsureTexture(width, height);

            Vector3 n = PlaneNormal, p = PlanePoint;
            Transform v = viewer.transform;
            Vector3 eye = v.position;
            Vector3 reflectedEye = eye - 2f * Vector3.Dot(eye - p, n) * n;
            Vector3 forward = Vector3.Reflect(v.forward, n), up = Vector3.Reflect(v.up, n);

            m_Reflection.CopyFrom(viewer);
            m_Reflection.tag = "Untagged";
            m_Reflection.enabled = false;
            m_Reflection.allowHDR = true;
            m_Reflection.targetTexture = m_Texture;
            m_Reflection.transform.SetPositionAndRotation(reflectedEye, Quaternion.LookRotation(forward, up));
            m_Reflection.ResetProjectionMatrix();
            m_Reflection.aspect = viewer.aspect;
            m_Reflection.fieldOfView = viewer.fieldOfView;
            Matrix4x4 view = m_Reflection.worldToCameraMatrix;
            Vector3 cp = view.MultiplyPoint(p + n * ClipOffset);
            Vector3 cn = view.MultiplyVector(n).normalized;
            Matrix4x4 oblique = m_Reflection.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            // the reflection image is the viewer's screen flipped left to right: the face's rectangle there
            float rx0 = 1f - viewport.xMax, rx1 = 1f - viewport.xMin, ry0 = viewport.yMin, ry1 = viewport.yMax;
            float hx = rx1 - rx0, hy = ry1 - ry0, cx = rx0 + rx1 - 1f, cy = ry0 + ry1 - 1f;
            Matrix4x4 crop = Matrix4x4.identity;
            crop.m00 = 1f / hx; crop.m03 = -cx / hx;
            crop.m11 = 1f / hy; crop.m13 = -cy / hy;
            m_Reflection.projectionMatrix = crop * oblique;
            m_Rect = new Vector4(rx0, ry0, 1f / hx, 1f / hy);

            // the face itself is cut by the oblique plane; hide it anyway (its frame is in front of the plane)
            bool was = face.enabled;
            face.enabled = false;
            m_Watch.Restart();
            try { m_Reflection.Render(); }
            finally { face.enabled = was; }
            LastRenderMs = m_Watch.Elapsed.TotalMilliseconds;
            RenderCount++;
            SetOn(true);
        }

        void SetOn(bool on)
        {
            if (!on) m_RefreshAt = 0;
            if (face == null) return;
            m_Block ??= new MaterialPropertyBlock();
            face.GetPropertyBlock(m_Block);
            if (on && m_Texture != null) { m_Block.SetTexture(TexId, m_Texture); m_Block.SetVector(RectId, m_Rect); }
            m_Block.SetFloat(OnId, on ? 1f : 0f);
            face.SetPropertyBlock(m_Block);
        }

        void EnsureCamera()
        {
            if (m_Reflection != null) return;
            var go = new GameObject("BoulleeMirrorCamera") { hideFlags = HideFlags.HideAndDontSave };
            m_Reflection = go.AddComponent<Camera>();
            m_Reflection.enabled = false;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorTexture = false;
            data.requiresDepthTexture = false;
            data.renderShadows = true;
            if (rendererIndex >= 0) data.SetRenderer(rendererIndex);
        }

        void EnsureTexture(int width, int height)
        {
            width = Mathf.CeilToInt(width / (float)SizeStep) * SizeStep;
            height = Mathf.CeilToInt(height / (float)SizeStep) * SizeStep;
            // the image fills whatever texture it gets: keep the current one while it is not smaller, nor more than
            // 1.5x larger, than needed (no re-allocation every few steps the player takes)
            if (m_Texture != null && m_Texture.width >= width && m_Texture.height >= height
                && m_Texture.width <= width * 3 / 2 + SizeStep && m_Texture.height <= height * 3 / 2 + SizeStep) return;
            ReleaseTexture();
            m_Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf)
            {
                // A11: 4x MSAA: at half resolution the skylight's frame was a staircase on the face
                name = "BoulleeMirror", antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave,
            };
            m_Texture.Create();
        }

        void ReleaseTexture()
        {
            if (m_Texture == null) return;
            if (m_Reflection != null) m_Reflection.targetTexture = null;
            m_Texture.Release();
            DestroyImmediate(m_Texture);
            m_Texture = null;
        }

        void OnDisable() => SetOn(false);

        void OnDestroy()
        {
            ReleaseTexture();
            if (m_Reflection != null) DestroyImmediate(m_Reflection.gameObject);
        }
    }
}
