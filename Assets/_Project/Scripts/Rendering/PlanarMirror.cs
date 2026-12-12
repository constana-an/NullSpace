using System.Diagnostics;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Rendering
{
    /// <summary>
    /// A planar mirror (chapter 4's T5 washroom). Each frame the mirror can be seen, a hidden camera renders the scene
    /// from the eye reflected in the mirror plane into a half-resolution texture, which the pane's SHD_School_Mirror
    /// samples at its own screen position. The reflection camera is a proper camera (forward and up reflected, so its
    /// right axis is the reflection's left): no inverted culling is needed and the shader flips x back. An oblique near
    /// plane on the mirror plane cuts away everything behind the wall. Not rendered when the viewer is behind the pane,
    /// farther than <see cref="MaxDistance"/>, the pane is outside the view frustum, or room culling has hidden it.
    /// Presentation only: no collider, no gameplay state.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)] // after the player camera and the view motion have moved this frame
    public class PlanarMirror : MonoBehaviour
    {
        public const float MaxDistance = 12f;
        const float ClipOffset = 0.02f;
        static readonly int ReflectionTexId = Shader.PropertyToID("_ReflectionTex");
        static readonly int ReflectionOnId = Shader.PropertyToID("_ReflectionOn");

        [SerializeField] Renderer pane;
        /// <summary>Mirror normal in this transform's space (points into the room).</summary>
        [SerializeField] Vector3 localNormal = Vector3.forward;
        /// <summary>A point on the mirror plane in this transform's space.</summary>
        [SerializeField] Vector3 localPoint;
        [SerializeField, Range(0.25f, 1f)] float resolutionScale = 0.5f;
        [SerializeField] bool hdr;

        Camera m_Reflection;
        RenderTexture m_Texture;
        MaterialPropertyBlock m_Block;
        bool m_HasReflection;
        Camera m_Viewer;
        readonly Plane[] m_Frustum = new Plane[6];
        readonly Stopwatch m_Watch = new Stopwatch();

        public Renderer Pane => pane;
        /// <summary>Texture size relative to the viewer (0.25-1). Chapter 6's water lowers it while the surface is broken.</summary>
        public float ResolutionScale { get => resolutionScale; set => resolutionScale = Mathf.Clamp(value, 0.25f, 1f); }
        /// <summary>Half-float target, so lamps keep their HDR value in the reflection (chapter 6 water / ice). Default off.</summary>
        public bool Hdr { get => hdr; set => hdr = value; }
        /// <summary>Optional height limit for soft reflections. Zero keeps the authored resolution.</summary>
        public int MaxTextureHeight { get; set; }

        /// <summary>Set by a puzzle while its reflected image must remain readable at the authored density.</summary>
        public bool PreserveClarity { get; set; }

        // Keep authored sizes for editor captures and diagnostics. Only the live reflection target scales.
        public Vector2Int TextureSize(int width, int height) => TextureSize(width, height, DisplaySettings.DetailMode.Default);

        public Vector2Int TextureSize(int width, int height, DisplaySettings.DetailMode detail)
        {
            float scale = resolutionScale;
            if (!PreserveClarity && detail == DisplaySettings.DetailMode.High)
                scale = Mathf.Min(1f, scale * 1.25f);
            float cap = MaxTextureHeight;
            if (!PreserveClarity && detail == DisplaySettings.DetailMode.Performance)
            {
                scale = Mathf.Max(.25f, scale * .75f);
                cap *= .75f; // the wet street also saves pixels when its height limit is binding
            }
            if (cap > 0 && height * scale > cap)
                scale = cap / height;
            return new Vector2Int(Mathf.Max(16, Mathf.RoundToInt(width * scale)),
                Mathf.Max(16, Mathf.RoundToInt(height * scale)));
        }

        /// <summary>Optional extra condition (chapter 6 ice: only within a few metres); null = always.</summary>
        public System.Func<Camera, bool> Gate { get; set; }
        /// <summary>Build arg <c>-noplanarmirror</c>: no planar reflection renders anywhere (frame-time A/B in one build).</summary>
        public static readonly bool CommandLineOff = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noplanarmirror") >= 0;
        /// <summary>Frames this component rendered a reflection (tests, frame-time notes).</summary>
        public int RenderCount { get; private set; }
        /// <summary>CPU time of the last reflection render call (submission, not GPU time), ms.</summary>
        public double LastRenderMs { get; private set; }
        public RenderTexture Texture => m_Texture;

        public Vector3 PlanePoint => transform.TransformPoint(localPoint);
        public Vector3 PlaneNormal => transform.TransformDirection(localNormal).normalized;

        public void Configure(Renderer mirrorPane, Vector3 normal, Vector3 point)
        {
            if (pane != mirrorPane) ClearReflection();
            pane = mirrorPane;
            localNormal = normal;
            localPoint = point;
        }

        void LateUpdate()
        {
            if (m_Viewer == null || !m_Viewer.isActiveAndEnabled)
            {
                var player = FindAnyObjectByType<PlayerCamera>();
                m_Viewer = player != null ? player.GetComponent<Camera>() : null;
            }
            if (m_Viewer == null || !ShouldRender(m_Viewer))
            {
                // The old texture is in the previous viewer's screen coordinates.
                // Even if the pane stays visible (range limit or gate), never sample it.
                ClearReflection();
                return;
            }
            Vector2Int size = TextureSize(m_Viewer.pixelWidth, m_Viewer.pixelHeight, DisplaySettings.Detail);
            RenderFor(m_Viewer, size.x, size.y);
        }

        /// <summary>Whether <paramref name="viewer"/> can see the pane this frame.</summary>
        public bool ShouldRender(Camera viewer)
        {
            if (viewer == null || pane == null || !pane.enabled || pane.forceRenderingOff || !pane.gameObject.activeInHierarchy) return false;
            if (CommandLineOff || (Gate != null && !Gate(viewer))) return false;
            Vector3 eye = viewer.transform.position;
            float side = Vector3.Dot(eye - PlanePoint, PlaneNormal);
            if (side <= 0.01f) return false;
            if (pane.bounds.SqrDistance(eye) > MaxDistance * MaxDistance) return false;
            GeometryUtility.CalculateFrustumPlanes(viewer, m_Frustum);
            return GeometryUtility.TestPlanesAABB(m_Frustum, pane.bounds);
        }

        /// <summary>Renders the reflection as seen by <paramref name="viewer"/> into a width × height texture and binds it
        /// to the pane. Also used by edit-mode captures (with the capture camera's pose and aspect).</summary>
        public void RenderFor(Camera viewer, int width, int height)
        {
            if (pane == null) return;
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
            m_Reflection.targetTexture = m_Texture;
            m_Reflection.transform.SetPositionAndRotation(reflectedEye, Quaternion.LookRotation(forward, up));
            m_Reflection.ResetProjectionMatrix();
            // The target may be rounded (e.g. one-third resolution). Project to
            // the eye aspect, since the shaders sample with the eye's screen UV.
            m_Reflection.aspect = viewer.aspect;
            m_Reflection.fieldOfView = viewer.fieldOfView;
            Matrix4x4 view = m_Reflection.worldToCameraMatrix;
            Vector3 cp = view.MultiplyPoint(p + n * ClipOffset);
            Vector3 cn = view.MultiplyVector(n).normalized;
            m_Reflection.projectionMatrix = m_Reflection.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));

            m_Watch.Restart();
            m_Reflection.Render();
            LastRenderMs = m_Watch.Elapsed.TotalMilliseconds;
            RenderCount++;

            m_Block ??= new MaterialPropertyBlock();
            pane.GetPropertyBlock(m_Block);
            m_Block.SetTexture(ReflectionTexId, m_Texture);
            float weight = 1f;
            if (Application.isPlaying && viewer == m_Viewer && !PreserveClarity)
            {
                float distance = Mathf.Sqrt(pane.bounds.SqrDistance(eye));
                weight = Mathf.SmoothStep(0f, 1f, (MaxDistance - distance) / 2f);
            }
            m_Block.SetFloat(ReflectionOnId, weight);
            m_HasReflection = true;
            pane.SetPropertyBlock(m_Block);
        }

        void EnsureCamera()
        {
            if (m_Reflection != null) return;
            var go = new GameObject("PlanarMirrorCamera") { hideFlags = HideFlags.HideAndDontSave };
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
            RenderTextureFormat format = Hdr ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            if (m_Texture != null && m_Texture.width == width && m_Texture.height == height && m_Texture.format == format && m_Texture.IsCreated()) return;
            ReleaseTexture();
            m_Texture = new RenderTexture(width, height, 24, format)
            {
                name = "PlanarMirror", antiAliasing = 1, hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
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

        void OnDisable() => ClearReflection();

        void ClearReflection()
        {
            if (!m_HasReflection) return;
            m_HasReflection = false;
            if (pane != null && m_Block != null)
            {
                pane.GetPropertyBlock(m_Block);
                m_Block.SetFloat(ReflectionOnId, 0f);
                pane.SetPropertyBlock(m_Block);
            }
        }

        void OnDestroy()
        {
            ReleaseTexture();
            if (m_Reflection != null) DestroyImmediate(m_Reflection.gameObject);
        }
    }
}
