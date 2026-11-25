using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 reflection probes (A10, ArtBible/Ch5_A10_Plan.md P0.1). The project's quality levels have real-time
    /// reflection probes off, so the Boullée room probes and the mirror's own probe (generated as Realtime / OnAwake since
    /// A4 / A7) never rendered: every polished stone and the mirror sampled the sky cube (the "blue plastic disc"). The
    /// probes are generated as Custom probes and this component fills them itself: one probe per frame, rendered from the
    /// probe's position with the <see cref="BoulleeThroughViewRig"/> capture setup (the night rig and the mirror sun
    /// evaluated for that room, the dome in its closed end state), into a mip-mapped HDR cube that becomes the probe's
    /// custom texture. The probe's own room is re-captured when a mirror in it turns (the reflected sun moves).
    /// A mirror probe hides the mirror while it renders (it sits at the mirror's centre).
    /// Presentation only: no collider, nothing gameplay reads.
    /// </summary>
    [DefaultExecutionOrder(160)]
    public sealed class BoulleeProbeCapture : MonoBehaviour
    {
        public const string ObjectName = "BoulleeProbeCapture";

        [SerializeField] BoulleeThroughViewRig rig;
        [SerializeField] ReflectionProbe[] probes = new ReflectionProbe[0];
        [SerializeField] Transform[] hideWhileCapturing = new Transform[0];   // per probe, may be null
        [SerializeField] MirrorController[] mirrors = new MirrorController[0];

        readonly Queue<int> m_Pending = new Queue<int>();
        RenderTexture[] m_Cubes;
        float[] m_MirrorYaws; // committed yaw: a turn re-captures once it lands (not every frame of a held crank)
        Camera m_Camera;
        int m_Delay = 2;

        /// <summary>Number of probe renders so far (tests).</summary>
        public int CaptureCount { get; private set; }
        public bool Pending => m_Pending.Count > 0 || m_Delay > 0;
        public IReadOnlyList<ReflectionProbe> Probes => probes;

        // A15.2: the player camera's renderer (no SSAO); -1 = the pipeline default
        [SerializeField] int rendererIndex = -1;

        public int RendererIndex { get => rendererIndex; set => rendererIndex = value; }

        public void Configure(BoulleeThroughViewRig throughRig, ReflectionProbe[] probeList, Transform[] hide, MirrorController[] mirrorList)
        {
            rig = throughRig;
            probes = probeList;
            hideWhileCapturing = hide;
            mirrors = mirrorList;
        }

        void Start()
        {
            m_Cubes = new RenderTexture[probes.Length];
            m_MirrorYaws = new float[mirrors.Length];
            for (int i = 0; i < mirrors.Length; i++) m_MirrorYaws[i] = mirrors[i] != null ? mirrors[i].CommittedYaw : float.NaN;
            for (int i = 0; i < probes.Length; i++) m_Pending.Enqueue(i);
        }

        /// <summary>Re-capture every probe of a room (its light changed).</summary>
        public void MarkRoom(RoomShell room)
        {
            for (int i = 0; i < probes.Length; i++)
                if (probes[i] != null && probes[i].GetComponentInParent<RoomShell>() == room && !m_Pending.Contains(i))
                    m_Pending.Enqueue(i);
        }

        void LateUpdate()
        {
            for (int i = 0; i < mirrors.Length; i++)
            {
                if (mirrors[i] == null || mirrors[i].CommittedYaw == m_MirrorYaws[i]) continue;
                m_MirrorYaws[i] = mirrors[i].CommittedYaw;
                MarkRoom(mirrors[i].GetComponentInParent<RoomShell>());
            }
            // the first frames: the light rigs and the volume stack settle
            if (m_Delay > 0) { m_Delay--; return; }
            if (m_Pending.Count == 0) return;
            Capture(m_Pending.Dequeue());
        }

        void Capture(int i)
        {
            ReflectionProbe probe = probes[i];
            if (probe == null) return;
            if (m_Cubes[i] == null)
            {
                int size = Mathf.Max(32, probe.resolution);
                m_Cubes[i] = new RenderTexture(size, size, 16, RenderTextureFormat.ARGBHalf)
                {
                    dimension = TextureDimension.Cube,
                    useMipMap = true,
                    autoGenerateMips = true,
                    name = $"{probe.name}_Cube",
                };
                m_Cubes[i].Create();
            }
            if (m_Camera == null)
            {
                var go = new GameObject("BoulleeProbeCamera") { hideFlags = HideFlags.HideAndDontSave };
                m_Camera = go.AddComponent<Camera>();
                m_Camera.enabled = false;
                m_Camera.nearClipPlane = 0.05f;
                m_Camera.farClipPlane = 500f;
                m_Camera.allowHDR = true;
                m_Camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                if (rendererIndex >= 0) m_Camera.GetUniversalAdditionalCameraData().SetRenderer(rendererIndex);
            }
            Camera main = Camera.main;
            if (main != null)
            {
                m_Camera.cullingMask = main.cullingMask;
                m_Camera.backgroundColor = main.backgroundColor;
                m_Camera.clearFlags = main.clearFlags == CameraClearFlags.SolidColor ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
            }
            Vector3 position = probe.transform.position;
            m_Camera.transform.position = position;
            RoomShell room = probe.GetComponentInParent<RoomShell>();

            var hidden = new List<Renderer>();
            Transform hide = i < hideWhileCapturing.Length ? hideWhileCapturing[i] : null;
            if (hide != null)
                foreach (Renderer r in hide.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hidden.Add(r); }
            if (rig != null) rig.BeginCapture(room, position);
            try { m_Camera.RenderToCubemap(m_Cubes[i], 63); }
            finally
            {
                if (rig != null) rig.EndCapture(room);
                foreach (Renderer r in hidden) r.enabled = true;
            }
            probe.customBakedTexture = m_Cubes[i];
            CaptureCount++;
        }

        void OnDestroy()
        {
            if (m_Cubes != null)
                foreach (RenderTexture rt in m_Cubes)
                    if (rt != null) { rt.Release(); Destroy(rt); }
            if (m_Camera != null) Destroy(m_Camera.gameObject);
        }
    }
}
