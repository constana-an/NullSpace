using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 side quest N3, presentation only (playtest review 2026-12-21): seat 13's look at the stage stays in the seat.
    /// The stalls and the stage are where they stand in the world (the pit and three walls between them), so a second
    /// camera with the main camera's pose and projection, its near plane bent onto <see cref="clip"/> (just inside the
    /// stage's south wall), renders the stage; <see cref="portal"/>, a surface in the stalls' proscenium opening behind
    /// the swags and the front rows, shows that picture pixel for pixel (SHD_SeatPortal). Below the stage's edge the
    /// second camera sees nothing: the dark of the orchestra pit.
    ///
    /// A house curtain (<see cref="curtain"/>, render only, in the stage just behind the clip plane, so it is only ever
    /// seen through the portal) starts down and goes up into the flies above the valance (<see cref="Rise"/>). A front-of-
    /// house light (<see cref="frontLight"/>) is on while the view is. Nothing here has a collider or touches play state;
    /// <see cref="AudienceSeat"/> switches it on at the cut and off when the view ends.
    /// </summary>
    [DefaultExecutionOrder(910)] // after AudienceSeat placed the view camera
    public sealed class AudienceSeatView : MonoBehaviour
    {
        /// <summary>How far the curtain travels up (m, its own parent's up).</summary>
        public const float CurtainTravel = 6.4f;

        [SerializeField] Renderer portal;
        [SerializeField] Transform clip, curtain;
        [SerializeField] Light frontLight;

        Camera m_Main, m_Camera;
        RenderTexture m_Texture;
        MaterialPropertyBlock m_Block;
        Vector3 m_CurtainHome;
        bool m_HomeKnown;

        public bool Showing { get; private set; }
        /// <summary>0 = curtain down, 1 = gone into the flies.</summary>
        public float Rise { get; private set; }
        public Renderer Portal => portal;
        public Transform Curtain => curtain;
        public Camera StageCamera => m_Camera;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(Renderer portalSurface, Transform clipPlane, Transform houseCurtain, Light front)
        {
            portal = portalSurface;
            clip = clipPlane;
            curtain = houseCurtain;
            frontLight = front;
        }

        void Awake() => Hide();

        void Remember()
        {
            if (m_HomeKnown || curtain == null) return;
            m_CurtainHome = curtain.localPosition;
            m_HomeKnown = true;
        }

        /// <summary>Starts the view on <paramref name="main"/>: portal on, curtain down.</summary>
        public void Show(Camera main)
        {
            m_Main = main;
            Remember();
            Showing = true;
            if (portal != null) portal.enabled = true;
            if (curtain != null) curtain.gameObject.SetActive(true);
            if (frontLight != null) frontLight.enabled = true;
            SetRise(0f);
        }

        public void SetRise(float t)
        {
            Rise = Mathf.Clamp01(t);
            if (curtain == null) return;
            Remember();
            float e = Rise * Rise * (3f - 2f * Rise);
            curtain.localPosition = m_CurtainHome + Vector3.up * (CurtainTravel * e);
        }

        public void Hide()
        {
            Showing = false;
            if (portal != null) portal.enabled = false;
            if (curtain != null) curtain.gameObject.SetActive(false);
            if (frontLight != null) frontLight.enabled = false;
            if (m_Camera != null) m_Camera.enabled = false;
        }

        void OnDisable() => Hide();

        void OnDestroy()
        {
            if (m_Texture != null) { m_Texture.Release(); Destroy(m_Texture); }
            if (m_Camera != null) Destroy(m_Camera.gameObject);
        }

        void LateUpdate()
        {
            if (!Showing)
            {
                // room culling gives back the lights it switched off; this one is only ever on with the view
                if (frontLight != null && frontLight.enabled) frontLight.enabled = false;
                return;
            }
            if (m_Main == null || portal == null || clip == null) return;
            Ensure();
            Transform eye = m_Main.transform;
            m_Camera.transform.SetPositionAndRotation(eye.position, eye.rotation);
            m_Camera.fieldOfView = m_Main.fieldOfView;
            m_Camera.nearClipPlane = m_Main.nearClipPlane;
            m_Camera.farClipPlane = m_Main.farClipPlane;
            m_Camera.aspect = m_Main.aspect;
            m_Camera.ResetProjectionMatrix();
            // near plane onto the clip plane: everything on the audience's side of it (walls, pit) is cut away
            Matrix4x4 view = m_Camera.worldToCameraMatrix;
            Vector3 point = view.MultiplyPoint(clip.position), normal = view.MultiplyVector(clip.forward).normalized;
            m_Camera.projectionMatrix = m_Camera.CalculateObliqueMatrix(
                new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
            m_Camera.enabled = true;
        }

        void Ensure()
        {
            int w = Mathf.Max(16, m_Main.pixelWidth), h = Mathf.Max(16, m_Main.pixelHeight);
            if (m_Camera == null)
            {
                var go = new GameObject("Seat13StageCamera") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                m_Camera = go.AddComponent<Camera>();
                m_Camera.enabled = false;
                m_Camera.depth = m_Main.depth - 1f;
                m_Camera.clearFlags = CameraClearFlags.SolidColor;
                m_Camera.backgroundColor = Color.black; // the pit below the stage's edge
                m_Camera.cullingMask = m_Main.cullingMask;
                m_Camera.allowHDR = true;
                m_Camera.allowMSAA = false;
                UniversalAdditionalCameraData data = m_Camera.GetUniversalAdditionalCameraData();
                var through = FindAnyObjectByType<MembraneThroughView>();
                if (through != null && through.RendererIndex >= 0) data.SetRenderer(through.RendererIndex);
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
            }
            if (m_Texture == null || m_Texture.width != w || m_Texture.height != h)
            {
                if (m_Texture != null) { m_Camera.targetTexture = null; m_Texture.Release(); Destroy(m_Texture); }
                m_Texture = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "Seat13Stage" };
                m_Texture.Create();
                m_Camera.targetTexture = m_Texture;
                m_Block ??= new MaterialPropertyBlock();
                portal.GetPropertyBlock(m_Block);
                m_Block.SetTexture("_MainTex", m_Texture);
                portal.SetPropertyBlock(m_Block);
            }
        }
    }
}
