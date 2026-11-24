using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3 scene object (<c>ShadowBridge</c>, generated only in levels with mirrors / shadow surfaces / pits): binds
    /// the generated <see cref="ShadowSurface"/>s, <see cref="MirrorController"/>s, <see cref="MirrorCrank"/>s and
    /// <see cref="PitZone"/>s to the level JSON at Awake, and is the one place Reset, Undo, zone reset, checkpoints and
    /// the stuck hint talk to: mirror yaws out (<see cref="CaptureYaws"/>) and in (<see cref="ApplyYaws"/>).
    ///
    /// Decoration only (§3.3: correctness never reads a shadow map): with exactly one mirror, the scene's directional light
    /// follows that mirror's light and dims during a turn, and the shells of shadow-surface rooms stop casting shadows
    /// (a lid over the hall would otherwise darken everything), so the real shadows of casters on the banks continue the
    /// surface's mask.
    /// </summary>
    [DefaultExecutionOrder(-40)] // before PuzzleDirector / StuckDetector Start, after RoomGraphManager Awake
    public class MirrorSystem : MonoBehaviour
    {
        public const string ObjectName = "ShadowBridge";

        [SerializeField] TextAsset levelJson;
        [SerializeField] PlayerMotor player;

        /// <summary>The system of the loaded level (null in levels without mirrors).</summary>
        public static MirrorSystem Active { get; private set; }

        public LevelLayout Layout { get; private set; }
        public IReadOnlyList<MirrorController> Mirrors => m_Mirrors;
        public IReadOnlyList<ShadowSurface> Surfaces => m_Surfaces;
        public IReadOnlyList<PitZone> Pits => m_Pits;
        public bool IsTurning => m_Mirrors.Exists(m => m != null && m.IsTurning);
        public bool IsPreviewing => m_Mirrors.Exists(m => m != null && m.IsPreviewing);
        /// <summary>A crank of a continuous mirror is held.</summary>
        public bool IsCranking => m_Mirrors.Exists(m => m != null && m.IsCranking);
        public int FallCount { get { int n = 0; foreach (PitZone p in m_Pits) if (p != null) n += p.FallCount; return n; } }

        /// <summary>A turn is about to apply (Undo captures the old state).</summary>
        public event Action<MirrorController> TurnCommitting;
        public event Action<MirrorController> TurnCommitted;
        public event Action<MirrorController, string> TurnRefused;
        public event Action<MirrorController> CrankGrabbed;
        public event Action<MirrorController> CrankReleased;

        readonly List<MirrorController> m_Mirrors = new List<MirrorController>();
        readonly List<ShadowSurface> m_Surfaces = new List<ShadowSurface>();
        readonly List<PitZone> m_Pits = new List<PitZone>();
        Light m_Sun;
        float m_SunIntensity = 1f;

        public void Configure(TextAsset json, PlayerMotor motor)
        {
            levelJson = json;
            player = motor;
        }

        public static MirrorSystem Find() => Active != null ? Active : FindAnyObjectByType<MirrorSystem>();

        void OnEnable() => Active = this;

        void OnDisable()
        {
            if (Active == this) Active = null;
        }

        void Awake()
        {
            Active = this;
            if (levelJson == null) { enabled = false; return; }
            Layout = LevelLayout.FromJson(levelJson.text);
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            RoomGraphManager graph = FindAnyObjectByType<RoomGraphManager>();

            m_Surfaces.AddRange(FindObjectsByType<ShadowSurface>(FindObjectsSortMode.None));
            m_Surfaces.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (ShadowSurface s in m_Surfaces) s.Bind(Layout, graph);

            var cranks = new List<MirrorCrank>(FindObjectsByType<MirrorCrank>(FindObjectsSortMode.None));
            m_Mirrors.AddRange(FindObjectsByType<MirrorController>(FindObjectsSortMode.None));
            m_Mirrors.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (MirrorController mirror in m_Mirrors)
            {
                MirrorLayout layout = Layout.mirrors.Find(m => m.id == mirror.Id)
                                      ?? throw new FormatException($"Level '{Layout.levelId}': no mirror '{mirror.Id}'.");
                mirror.Bind(Layout, layout, m_Surfaces.FindAll(s => s.Model.MirrorId == mirror.Id),
                    cranks.FindAll(c => c.Mirror == mirror), player);
                mirror.TurnCommitting += m => TurnCommitting?.Invoke(m);
                mirror.TurnCommitted += OnCommitted;
                mirror.TurnRefused += (m, at) => TurnRefused?.Invoke(m, at);
                mirror.CrankGrabbed += m => CrankGrabbed?.Invoke(m);
                mirror.CrankReleased += m => CrankReleased?.Invoke(m);
            }

            m_Pits.AddRange(FindObjectsByType<PitZone>(FindObjectsSortMode.None));
            foreach (PitZone pit in m_Pits)
                pit.Bind(m_Surfaces.FindAll(s => s.Model.PitId == pit.Id), player, Layout.levelId);

            // Continuous-mirror amendment §2: the crank's placeholder sound (runtime only; scenes stay as generated).
            if (m_Mirrors.Exists(m => m.IsContinuous))
            {
                CrankAudio = gameObject.GetComponent<MirrorCrankAudio>();
                if (CrankAudio == null) CrankAudio = gameObject.AddComponent<MirrorCrankAudio>();
                CrankAudio.Bind(this);
            }
        }

        /// <summary>The crank sound (levels with a continuous mirror only).</summary>
        public MirrorCrankAudio CrankAudio { get; private set; }

        void Start()
        {
            if (m_Mirrors.Count != 1) return;
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) { m_Sun = light; break; }
            if (m_Sun != null) m_SunIntensity = m_Sun.intensity;
            var rooms = new HashSet<string>();
            foreach (ShadowSurface s in m_Surfaces) rooms.Add(s.Model.RoomId);
            foreach (RoomShell shell in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
            {
                if (!rooms.Contains(shell.RoomId)) continue;
                Transform geometry = shell.transform.Find(GreyboxRoomBuilder.GeometryName);
                if (geometry == null) continue;
                foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            UpdateSun();
        }

        void Update() => UpdateSun();

        void UpdateSun()
        {
            if (m_Sun == null || m_Mirrors.Count != 1) return;
            MirrorController mirror = m_Mirrors[0];
            m_Sun.transform.rotation = Quaternion.LookRotation(mirror.CurrentLight, Vector3.up);
            m_Sun.intensity = m_SunIntensity * mirror.LightFactor;
        }

        void OnCommitted(MirrorController mirror) => TurnCommitted?.Invoke(mirror);

        public MirrorController Mirror(string id) => m_Mirrors.Find(m => m != null && m.Id == id);
        public ShadowSurface Surface(string id) => m_Surfaces.Find(s => s != null && s.Id == id);

        /// <summary>
        /// Every mirror's committed yaw, by id (Undo restore points, checkpoints): the yaw the floors are at, so a held
        /// crank records where it was grabbed. Stepped mirrors give their step's yaw.
        /// </summary>
        public Dictionary<string, float> CaptureYaws()
        {
            var yaws = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (MirrorController m in m_Mirrors) if (m != null) yaws[m.Id] = m.CommittedYaw;
            return yaws;
        }

        /// <summary>
        /// Puts each mirror at its yaw in <paramref name="yaws"/> (stepped mirrors: the nearest step); a mirror not
        /// listed goes to its initial yaw. <paramref name="onlyRoom"/> limits it to some rooms (zone reset). Lets go of
        /// held cranks and cancels turns / previews; no refusal check.
        /// </summary>
        public void ApplyYaws(IReadOnlyDictionary<string, float> yaws, Func<string, bool> onlyRoom = null)
        {
            foreach (MirrorController m in m_Mirrors)
            {
                if (m == null || (onlyRoom != null && !onlyRoom(m.RoomId))) continue;
                float yaw = yaws != null && yaws.TryGetValue(m.Id, out float y) ? y : m.InitialYaw;
                m.SetYawImmediate(yaw);
            }
            Physics.SyncTransforms();
        }

        /// <summary>Stepped mirrors only (transitional): every mirror's step, by id.</summary>
        public Dictionary<string, int> CaptureSteps()
        {
            var steps = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (MirrorController m in m_Mirrors) if (m != null) steps[m.Id] = m.Step;
            return steps;
        }

        /// <summary>
        /// Puts each mirror at its step in <paramref name="steps"/>; a mirror not listed goes to its initial step.
        /// With <paramref name="onlyRoom"/> only mirrors whose room passes are touched (zone reset). Cancels turns and
        /// previews; no refusal check.
        /// </summary>
        public void ApplySteps(IReadOnlyDictionary<string, int> steps, Func<string, bool> onlyRoom = null)
        {
            foreach (MirrorController m in m_Mirrors)
            {
                if (m == null || (onlyRoom != null && !onlyRoom(m.RoomId))) continue;
                if (m.IsContinuous) { m.SetYawImmediate(m.InitialYaw); continue; }
                int step = steps != null && steps.TryGetValue(m.Id, out int s) ? s : m.InitialStep;
                m.SetStepImmediate(step);
            }
            Physics.SyncTransforms();
        }

        /// <summary>Reset Puzzle: every mirror back to its initial step.</summary>
        public void ResetAll() => ApplyYaws(null);

        /// <summary>Cancels a running turn / preview without changing steps (a Reset is about to restore them).</summary>
        public void CancelTurns()
        {
            foreach (MirrorController m in m_Mirrors)
            {
                if (m == null) continue;
                if (m.IsCranking) m.SetYawImmediate(m.CommittedYaw);
                else if (!m.IsContinuous && (m.IsTurning || m.IsPreviewing)) m.SetStepImmediate(m.Step);
            }
        }

        /// <summary>§5 MirrorSpotted: a crank of any mirror is in view (range, cone, not hidden by anything solid).</summary>
        public bool AnyCrankInView(Camera camera, float range, float angle)
        {
            if (camera == null) return false;
            Vector3 eye = camera.transform.position, forward = camera.transform.forward;
            foreach (MirrorController mirror in m_Mirrors)
                foreach (MirrorCrank crank in mirror.Cranks)
                {
                    if (crank == null) continue;
                    Vector3 to = crank.transform.position - eye;
                    float distance = to.magnitude;
                    if (distance > range || distance < 1e-3f || Vector3.Angle(forward, to) > angle) continue;
                    if (Physics.Raycast(eye, to / distance, out RaycastHit hit, distance + 0.5f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponentInParent<MirrorCrank>() != crank
                        && hit.collider.GetComponentInParent<PlayerMotor>() == null) continue;
                    return true;
                }
            return false;
        }
    }
}
