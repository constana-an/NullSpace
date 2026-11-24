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

        [SerializeField] Renderer face;
        /// <summary>Face normal in the face renderer's space (points out of the mirror).</summary>
        [SerializeField] Vector3 localNormal = Vector3.forward;
        /// <summary>The face's centre in the face renderer's space.</summary>
        [SerializeField] Vector3 localPoint;
        [SerializeField] float faceRadius = 1f;
        [SerializeField, Range(0.25f, 1f)] float resolutionScale = 0.5f;

        Camera m_Reflection;
        RenderTexture m_Texture;
        MaterialPropertyBlock m_Block;
        Camera m_Viewer;
        readonly Plane[] m_Frustum = new Plane[6];
        readonly Stopwatch m_Watch = new Stopwatch();

        public Renderer Face => face;
        /// <summary>Frames a reflection was rendered (tests, frame-time notes).</summary>
        public int RenderCount { get; private set; }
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
            RenderFor(m_Viewer, Mathf.Max(16, Mathf.RoundToInt(m_Viewer.pixelWidth * resolutionScale)),
                Mathf.Max(16, Mathf.RoundToInt(m_Viewer.pixelHeight * resolutionScale)));
        }

        /// <summary>Whether <paramref name="viewer"/> can see the face this frame.</summary>
        public bool ShouldRender(Camera viewer)
        {
            if (face == null || !face.enabled || !face.gameObject.activeInHierarchy) return false;
            Vector3 eye = viewer.transform.position;
            if (Vector3.Dot(eye - PlanePoint, PlaneNormal) <= 0.01f) return false;
            if ((eye - PlanePoint).sqrMagnitude > MaxDistance * MaxDistance) return false;
            GeometryUtility.CalculateFrustumPlanes(viewer, m_Frustum);
            return GeometryUtility.TestPlanesAABB(m_Frustum, new Bounds(PlanePoint, Vector3.one * (2f * faceRadius)));
        }

        /// <summary>Renders the reflection seen by <paramref name="viewer"/> and binds it to the face (also used by
        /// edit-mode captures).</summary>
        public void RenderFor(Camera viewer, int width, int height)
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
            m_Reflection.aspect = (float)width / height;
            m_Reflection.fieldOfView = viewer.fieldOfView;
            Matrix4x4 view = m_Reflection.worldToCameraMatrix;
            Vector3 cp = view.MultiplyPoint(p + n * ClipOffset);
            Vector3 cn = view.MultiplyVector(n).normalized;
            m_Reflection.projectionMatrix = m_Reflection.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));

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
            if (face == null) return;
            m_Block ??= new MaterialPropertyBlock();
            face.GetPropertyBlock(m_Block);
            if (on && m_Texture != null) m_Block.SetTexture(TexId, m_Texture);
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
        }

        void EnsureTexture(int width, int height)
        {
            if (m_Texture != null && m_Texture.width == width && m_Texture.height == height) return;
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
