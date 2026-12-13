using System;
using System.Collections;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>
    /// Runtime owner of the level's <see cref="RoomGraph"/> (GDD 7.4 RoomGraphManager). Builds the graph from the same
    /// level JSON the scene was generated from, maps sockets to their shells, keeps each socket's membrane in step with
    /// the graph (connected = open Peach film, sealed = solid grey), and discovers the sockets of the room the player
    /// stands in (B2/B5). All connection changes go through <see cref="TryConnect"/>; UI never edits the graph.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class RoomGraphManager : MonoBehaviour
    {
        [Serializable]
        struct ScenePlatform
        {
            public string roomId;
            public PlatformLayout platform;
        }

        [SerializeField] TextAsset levelJson;
        [SerializeField] List<ScenePlatform> scenePlatforms = new List<ScenePlatform>();

        // Review scenery may add machinery to the same base level used by an existing practice save.
        public void AddScenePlatform(string roomId, PlatformLayout platform) =>
            scenePlatforms.Add(new ScenePlatform { roomId = roomId, platform = platform });
        [SerializeField] Material membraneSealed;
        [SerializeField] Material membraneOpen;
        [SerializeField] Material membraneOffline;
        [SerializeField] Material membraneRecursive;
        [SerializeField] PlayerMotor player;
        [SerializeField] DoorTraversalController traversal;

        public TextAsset LevelJson { get => levelJson; set => levelJson = value; }
        /// <summary>The validated layout parsed from <see cref="LevelJson"/> in Awake (null before).</summary>
        public LevelLayout Layout { get; private set; }
        public Material MembraneSealed { get => membraneSealed; set => membraneSealed = value; }
        public Material MembraneOpen { get => membraneOpen; set => membraneOpen = value; }
        /// <summary>SYS-14: dark Navy film of a connected but unpowered socket.</summary>
        public Material MembraneOffline { get => membraneOffline; set => membraneOffline = value; }
        public PlayerMotor Player { get => player; set => player = value; }
        /// <summary>SYS-22: SHD_RecursiveShaft film for both ends of a self-loop link (falls back to the open film).</summary>
        public Material MembraneRecursive { get => membraneRecursive; set => membraneRecursive = value; }
        /// <summary>SYS-23: re-armed on connect. Found in the scene when not assigned.</summary>
        public DoorTraversalController Traversal { get => traversal; set => traversal = value; }

        public RoomGraph Graph { get; private set; }
        static Dictionary<string, string> s_DisplayNames = new Dictionary<string, string>();
        /// <summary>Ch2 §1: the level's <c>objectTraversal</c> flag (false = membranes always solid to boxes, SYS-15).</summary>
        public bool ObjectTraversalEnabled { get; private set; }
        /// <summary>Room the player is standing in (null between rooms).</summary>
        public RoomShell PlayerRoom { get; private set; }

        /// <summary>Raised after every successful connect.</summary>
        public event Action<ConnectResult> Connected;

        // ---- Ch6 P2 §7.8 discovery sources ----
        readonly Dictionary<string, DiscoverySource> m_DiscoverySource = new Dictionary<string, DiscoverySource>(StringComparer.Ordinal);

        /// <summary>Ch6 P2 §7.8: a socket was discovered through <see cref="DiscoverFrom"/> (any source but Visit).</summary>
        public event Action<string, DiscoverySource> DiscoveredFrom;

        /// <summary>
        /// Ch6 P2 §7.8: <see cref="RoomGraph.Discover"/> that also records how (scanner note, log
        /// <c>[Playtest] discover level= socket= source=</c> for sources other than Visit). Same return value.
        /// </summary>
        public bool DiscoverFrom(string socketId, DiscoverySource source)
        {
            if (Graph == null || !Graph.Discover(socketId)) return false;
            m_DiscoverySource[socketId] = source;
            if (source != DiscoverySource.Visit)
            {
                Debug.Log($"[Playtest] discover level={Layout?.levelId} socket={socketId} source={source.ToString().ToLowerInvariant()}");
                DiscoveredFrom?.Invoke(socketId, source);
            }
            return true;
        }

        /// <summary>How the socket was discovered (Visit when it was not recorded); null while it is not discovered.</summary>
        public DiscoverySource? SourceOf(string socketId)
        {
            DoorSocketInfo info = Graph?.Socket(socketId);
            if (info == null || !info.IsDiscovered) return null;
            return m_DiscoverySource.TryGetValue(socketId, out DiscoverySource source) ? source : DiscoverySource.Visit;
        }

        class SocketView
        {
            public RoomShell Room;
            public Renderer Membrane;
            public GameObject MembraneCollider;
            public Renderer[] Frame;
            public Renderer[] FoldPanel, FoldFrame, FoldParts, CutPanel, CutEdge;
            public GameObject CutCollider;
            /// <summary>Impossible spaces #11 (<see cref="DoorLayout.cutCover"/>): the cover board's collider and
            /// renderer transform (with its start pose), or null.</summary>
            public GameObject CoverCollider;
            public Transform Cover;
            public Vector3 CoverPosition;
            public Quaternion CoverRotation;
            public bool HeldClosed;
            public bool ForcedSolid;
            /// <summary>Ch6 P2 §9.4: a floor hatch under water (see <see cref="SetSubmerged"/>).</summary>
            public bool Submerged;
            /// <summary>SYS-22: the recursive film was applied (re-checked every frame for self-loop links).</summary>
            public bool Recursive;
        }

        public const float CutAnimationSeconds = 0.6f;
        public ICutAnimator Animator { get; set; }
        readonly Dictionary<Renderer, Material[]> m_CutMaterials = new Dictionary<Renderer, Material[]>();
        readonly List<Material> m_CutFades = new List<Material>();

        sealed class FadeCutAnimator : ICutAnimator
        {
            readonly RoomGraphManager m_Owner;
            public FadeCutAnimator(RoomGraphManager owner) => m_Owner = owner;
            public void Play(string socketId, float seconds)
            {
                if (seconds > 0f) m_Owner.m_FadeRoutines[socketId] = m_Owner.StartCoroutine(m_Owner.FadeCut(socketId, seconds));
            }
        }

        readonly Dictionary<string, SocketView> m_Sockets = new Dictionary<string, SocketView>();
        // Ch4 zone reset stops only the cut animations of the sockets it restores.
        readonly Dictionary<string, Coroutine> m_CutRoutines = new Dictionary<string, Coroutine>();
        readonly Dictionary<string, Coroutine> m_FadeRoutines = new Dictionary<string, Coroutine>();
        readonly Dictionary<string, string> m_RoomZone = new Dictionary<string, string>();
        readonly Dictionary<Collider, string> m_MembraneColliders = new Dictionary<Collider, string>();
        bool m_HasCuts;
        readonly List<RoomShell> m_Rooms = new List<RoomShell>();
        readonly List<IPowerSource> m_PowerSources = new List<IPowerSource>();
        readonly HashSet<string> m_Touched = new HashSet<string>();
        readonly List<PowerIndicator> m_Indicators = new List<PowerIndicator>();

        /// <summary>
        /// Ch5 night §4.4: the latch of the level's <c>latch: true</c> sources (null when it has none). Sources it latches
        /// are wrapped in <see cref="LatchingPowerSource"/>; the inner plate / sensor still reports its own state.
        /// </summary>
        public PowerLatch Latch { get; private set; }

        /// <summary>Ch5 night §1.4 full restart: every latch released; power recomputed from the sources' own state.</summary>
        public void ClearLatches() => RestoreLatches(null);

        /// <summary>Snapshot load: exactly these sources latched (then power recomputed). No-op without latch sources.</summary>
        public void RestoreLatches(IEnumerable<string> latched)
        {
            if (Latch == null) return;
            Latch.Restore(latched);
            foreach (IPowerSource source in m_PowerSources)
                if (source is LatchingPowerSource l) l.Refresh();
            RecomputePowered();
        }

        /// <summary>S10B SYS-35: every power lamp and sign in the scene, kept in step with the graph's power state.</summary>
        public IReadOnlyList<PowerIndicator> PowerIndicators => m_Indicators;

        /// <summary>First source controlling a socket (an active one first), or null. Legacy plate labels omit Plate_;
        /// sensor ids stay intact.</summary>
        public string PoweredBy(string socketId)
        {
            IReadOnlyList<string> all = PowerSources(socketId);
            return all.Count > 0 ? all[0] : null;
        }

        /// <summary>Every source controlling a socket (any one powers it), active ones first, in scene order otherwise.
        /// Playtest 2026-12-07: 403's door is powered by 401's plate or 404's; naming only the first sent players to 404.
        /// Empty when the act pins the socket.</summary>
        public IReadOnlyList<string> PowerSources(string socketId)
        {
            var active = new List<string>();
            var idle = new List<string>();
            if (socketId == null || m_PowerOverride.ContainsKey(socketId)) return active; // Ch6 phase 2: pinned by the act
            foreach (IPowerSource source in m_PowerSources)
                foreach (string target in source.Powers)
                    if (target == socketId)
                    {
                        string label = (source is LatchingPowerSource l ? l.Inner : source) is PressurePlate && source.Id != null
                            && source.Id.StartsWith("Plate_", StringComparison.Ordinal) ? source.Id.Substring("Plate_".Length) : source.Id;
                        List<string> into = source.IsActive ? active : idle;
                        if (!active.Contains(label) && !idle.Contains(label)) into.Add(label);
                        break;
                    }
            active.AddRange(idle);
            return active;
        }

        void Awake()
        {
            string json = levelJson.text;
            var prepared = scenePlatforms.Count == 0 ? SnowInnGraphHandoff.Take(json) : null;
            LevelLayout layout = prepared?.Layout ?? LevelLayout.FromJson(json);
            if (scenePlatforms.Count > 0)
            {
                foreach (var entry in scenePlatforms)
                    layout.Room(entry.roomId).platforms.Add(entry.platform);
                layout.Validate();
            }
            Layout = layout;
            Graph = prepared?.Graph ?? RoomGraph.FromLayout(layout);
            s_DisplayNames = prepared?.Names ?? DoorLabels.DisplayNames(layout);
            m_HasCuts = layout.cuts.Count > 0;
            ObjectTraversalEnabled = layout.objectTraversal;
            if (layout.HasZones)
                foreach (RoomLayout room in layout.rooms) m_RoomZone[room.roomId] = layout.ZoneOf(room.roomId);
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();

            m_Rooms.AddRange(FindObjectsByType<RoomShell>(FindObjectsSortMode.None));
            // Materialize each Unity object name once per room. Door matching
            // still follows the authored child order and includes inactive parts.
            var doorParts = new List<(Transform child, string name)>();
            foreach (RoomShell room in m_Rooms)
            {
                room.GraphOwner = this;
                if (room.Doors.Count == 0) continue;
                Transform geometry = room.transform.Find(GreyboxRoomBuilder.GeometryName);
                Transform collision = room.transform.Find(GreyboxRoomBuilder.CollisionName);
                doorParts.Clear();
                foreach (Transform child in geometry)
                {
                    string part = child.name;
                    if (part.StartsWith("DoorFrame_", StringComparison.Ordinal)
                        || part.StartsWith("Cut", StringComparison.Ordinal)
                        || part.StartsWith("Fold", StringComparison.Ordinal))
                        doorParts.Add((child, part));
                }
                foreach (DoorOpening door in room.Doors)
                {
                    string membraneName = GreyboxRoomBuilder.MembranePrefix + door.socketId;
                    var frames = new List<Renderer>();
                    var panels = new List<Renderer>();
                    var foldFrames = new List<Renderer>();
                    var cutPanels = new List<Renderer>();
                    var cutEdges = new List<Renderer>();
                    string cutPanel = "CutPanel_" + door.socketId, cutPrefix = cutPanel + "_";
                    string cutEdge = "CutEdge_" + door.socketId + "_", frame = "DoorFrame_" + door.socketId + "_";
                    string foldPanel = "FoldPanel_" + door.socketId, foldPrefix = foldPanel + "_";
                    string foldFrame = "FoldFrame_" + door.socketId, foldFramePrefix = foldFrame + "_";
                    foreach (var (child, part) in doorParts)
                    {
                        if (part == cutPanel || part.StartsWith(cutPrefix, StringComparison.Ordinal))
                            cutPanels.AddRange(child.GetComponentsInChildren<Renderer>(true));
                        if (part.StartsWith(cutEdge, StringComparison.Ordinal))
                            cutEdges.AddRange(child.GetComponentsInChildren<Renderer>(true));
                        if (part.StartsWith(frame, StringComparison.Ordinal)) frames.Add(child.GetComponent<Renderer>());
                        if (part == foldPanel || part.StartsWith(foldPrefix, StringComparison.Ordinal))
                            panels.Add(child.GetComponent<Renderer>());
                        if (part == foldFrame || part.StartsWith(foldFramePrefix, StringComparison.Ordinal))
                            foldFrames.Add(child.GetComponent<Renderer>());
                    }
                    Transform membraneCollider = collision.Find(membraneName);
                    m_Sockets[door.socketId] = new SocketView
                    {
                        Room = room,
                        Membrane = geometry.Find(membraneName)?.GetComponent<Renderer>(),
                        MembraneCollider = membraneCollider?.gameObject,
                        Frame = frames.ToArray(),
                        FoldPanel = panels.ToArray(),
                        FoldFrame = foldFrames.ToArray(),
                        CutPanel = cutPanels.ToArray(),
                        CutEdge = cutEdges.ToArray(),
                        CutCollider = collision.Find(cutPanel)?.gameObject,
                        CoverCollider = collision.Find(GreyboxRoomSolver.CutCoverName(door.socketId))?.gameObject,
                        Cover = geometry.Find(GreyboxRoomSolver.CutCoverName(door.socketId)),
                    };
                    SocketView added = m_Sockets[door.socketId];
                    if (added.Cover != null)
                    {
                        added.CoverPosition = added.Cover.localPosition;
                        added.CoverRotation = added.Cover.localRotation;
                    }
                    if (membraneCollider != null && membraneCollider.TryGetComponent(out Collider c))
                        m_MembraneColliders[c] = door.socketId;
                }
            }
            if (Animator == null) Animator = new FadeCutAnimator(this);
            foreach (string id in Graph.ConcealableSockets) // Ch5 §2.3: concealed doorways read as wall
                if (m_Sockets.TryGetValue(id, out SocketView concealedView)) ApplyConcealed(id, concealedView);
            RefreshMembranes();
            RestoreCutPanels();

            // Keep the existing plate order; sensors join the same per-socket OR.
            m_PowerSources.AddRange(FindObjectsByType<PressurePlate>(FindObjectsSortMode.None));
            m_PowerSources.AddRange(FindObjectsByType<LightSensor>(FindObjectsSortMode.None));
            m_PowerSources.AddRange(FindObjectsByType<ItemSlot>(FindObjectsSortMode.None)); // Ch7 carry §2.6: an occupied slot
            // Ch5 night §4.4: latch sources power for good once active (only levels with latch: true sources).
            List<string> latchIds = layout.LatchSourceIds();
            if (latchIds.Count > 0)
            {
                Latch = new PowerLatch(latchIds);
                for (int i = 0; i < m_PowerSources.Count; i++)
                    if (Latch.IsLatchable(m_PowerSources[i].Id))
                        m_PowerSources[i] = new LatchingPowerSource(m_PowerSources[i], Latch);
            }
            foreach (IPowerSource source in m_PowerSources)
                source.ActiveChanged += OnPowerSourceChanged;
            Graph.PoweredChanged += OnPoweredChanged;
            Graph.ConcealedChanged += OnConcealedChanged; // Ch5 §2.3
            Graph.SizeLocksChanged += OnSizeLocksChanged; // Ch5 §1.1.5
            foreach (RoomShell room in m_Rooms)
                if (room != null && room.IsScalable)
                {
                    room.ScaleChanged += OnShellScaleChanged;
                    room.ScalingChanged += OnShellScaling;
                }
            Graph.FoldsChanged += OnFoldsChanged;
            Graph.CutsChanged += OnCutsChanged;
            m_Indicators.AddRange(FindObjectsByType<PowerIndicator>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            RecomputePowered();
            RefreshIndicators();
        }

        void OnDestroy()
        {
            s_DisplayNames.Clear();
            foreach (RoomShell room in m_Rooms)
                if (room != null && room.GraphOwner == this) room.GraphOwner = null;
            RestoreCutMaterials();
            foreach (IPowerSource source in m_PowerSources)
            {
                if (!(source is UnityEngine.Object obj) || obj != null) source.ActiveChanged -= OnPowerSourceChanged;
                if (source is LatchingPowerSource latching) latching.Dispose();
            }
            if (Graph != null)
            {
                Graph.PoweredChanged -= OnPoweredChanged;
                Graph.ConcealedChanged -= OnConcealedChanged;
                Graph.SizeLocksChanged -= OnSizeLocksChanged;
                Graph.FoldsChanged -= OnFoldsChanged;
                Graph.CutsChanged -= OnCutsChanged;
            }
        }

        void OnCutsChanged(string a, string b)
        {
            foreach (string id in new[] { a, b })
            {
                if (!m_Sockets.TryGetValue(id, out SocketView view)) continue;
                if (view.CutCollider != null)
                {
                    view.CutCollider.GetComponent<Collider>().enabled = false;
                    view.CutCollider.SetActive(false);
                }
                if (view.CoverCollider != null) view.CoverCollider.SetActive(false);
                m_CutRoutines[id] = StartCoroutine(AnimateCut(id, view));
            }
            Physics.SyncTransforms();
        }

        IEnumerator AnimateCut(string id, SocketView view)
        {
            float seconds = ComfortSettings.Rotation == RotationComfort.ReducedMotion ? 0f : CutAnimationSeconds;
            Animator?.Play(id, seconds);
            if (view.Cover != null && seconds > 0f) StartCoroutine(KnockDownCover(id, view, seconds));
            if (seconds > 0f) yield return new WaitForSeconds(seconds);
            foreach (Renderer r in view.CutPanel) if (r != null) r.enabled = false;
            foreach (Renderer r in view.CutEdge) if (r != null) r.enabled = true;
        }

        IEnumerator FadeCut(string id, float seconds)
        {
            var fades = new List<(Material material, string property, Color color)>();
            var copies = new Dictionary<Material, Material>();
            foreach (Renderer renderer in m_Sockets[id].CutPanel)
            {
                if (renderer == null) continue;
                Material[] originals = renderer.sharedMaterials;
                m_CutMaterials[renderer] = originals;
                var materials = new Material[originals.Length];
                for (int i = 0; i < originals.Length; i++)
                {
                    Material original = originals[i];
                    if (original == null) continue;
                    if (copies.TryGetValue(original, out Material copy)) { materials[i] = copy; continue; }
                    var mat = materials[i] = new Material(original);
                    copies.Add(original, mat);
                    m_CutFades.Add(mat);
                    // URP Lit/Unlit defaults; unknown paper shaders may simply ignore these properties.
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    string property = mat.HasProperty("_BaseColor") ? "_BaseColor" : mat.HasProperty("_Color") ? "_Color" : null;
                    if (property != null) fades.Add((mat, property, mat.GetColor(property)));
                }
                renderer.sharedMaterials = materials;
            }
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                float alpha = 1f - elapsed / seconds;
                foreach (var fade in fades)
                {
                    Color color = fade.color;
                    color.a *= alpha;
                    fade.material.SetColor(fade.property, color);
                }
                yield return null;
                elapsed += Time.deltaTime;
            }
        }

        /// <summary>The cut on the far side knocks this side's cover board over into the room (it also fades with the
        /// panel). Visual only: its collider is already off.</summary>
        IEnumerator KnockDownCover(string socketId, SocketView view, float seconds)
        {
            Transform cover = view.Cover;
            Vector3 inward = -view.Room.transform.InverseTransformDirection(view.Room.GetDoorFrame(socketId).Normal);
            // Hinge on the board's bottom edge (greybox: a unit cube scaled to the board, so localScale.y is its height).
            Vector3 hinge = view.CoverPosition - Vector3.up * (cover.localScale.y * 0.5f);
            Vector3 axis = Vector3.Cross(Vector3.up, inward);
            float elapsed = 0f;
            while (elapsed < seconds && cover != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                Quaternion tip = Quaternion.AngleAxis(80f * t * t, axis);
                cover.localRotation = tip * view.CoverRotation;
                cover.localPosition = hinge + tip * (view.CoverPosition - hinge);
                yield return null;
            }
        }

        void RestoreCutMaterials()
        {
            foreach (var pair in m_CutMaterials) if (pair.Key != null) pair.Key.sharedMaterials = pair.Value;
            m_CutMaterials.Clear();
            foreach (Material mat in m_CutFades) if (mat != null) Destroy(mat);
            m_CutFades.Clear();
        }

        void RestoreCutPanels(ICollection<string> only = null)
        {
            foreach (var pair in m_Sockets)
            {
                if (only != null && !only.Contains(pair.Key)) continue;
                bool cut = Graph.IsCut(pair.Key);
                SocketView view = pair.Value;
                if (view.CutCollider != null)
                {
                    view.CutCollider.GetComponent<Collider>().enabled = !cut;
                    view.CutCollider.SetActive(!cut);
                }
                if (view.CoverCollider != null) view.CoverCollider.SetActive(!cut);
                if (view.Cover != null)
                {
                    view.Cover.localPosition = view.CoverPosition;
                    view.Cover.localRotation = view.CoverRotation;
                }
                foreach (Renderer r in view.CutPanel) if (r != null) r.enabled = !cut;
                foreach (Renderer r in view.CutEdge) if (r != null) r.enabled = cut;
            }
            Physics.SyncTransforms();
        }

        void OnPowerSourceChanged(IPowerSource source, bool active) => RecomputePowered();

        void OnFoldsChanged(FoldResult result)
        {
            m_Touched.Clear();
            m_Touched.Add(result.Added.SourceSocketId);
            m_Touched.Add(result.Added.TargetSocketId);
            foreach (DoorConnection edge in result.Unfolded)
            {
                m_Touched.Add(edge.SourceSocketId);
                m_Touched.Add(edge.TargetSocketId);
            }
            foreach (string id in m_Touched)
                if (m_Sockets.TryGetValue(id, out SocketView view)) view.ForcedSolid = false;
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (traversal != null) traversal.Rearm(m_Touched);
            RefreshMembranes(); // old doors close synchronously, before the next motor step
        }

        public Renderer[] FoldRenderers(string socketId)
        {
            if (socketId == null || !m_Sockets.TryGetValue(socketId, out SocketView view)) return Array.Empty<Renderer>();
            // Stable for the lifetime of a socket view. Selection can poll this every frame.
            if (view.FoldParts == null)
            {
                view.FoldParts = new Renderer[view.FoldPanel.Length + view.FoldFrame.Length];
                view.FoldPanel.CopyTo(view.FoldParts, 0);
                view.FoldFrame.CopyTo(view.FoldParts, view.FoldPanel.Length);
            }
            return view.FoldParts;
        }

        public void SetHeldClosed(string socketId, bool held)
        {
            if (socketId == null || !m_Sockets.TryGetValue(socketId, out SocketView view) || view.HeldClosed == held) return;
            view.HeldClosed = held;
            RefreshMembranes();
        }

        public bool IsHeldClosed(string socketId) => socketId != null
            && m_Sockets.TryGetValue(socketId, out SocketView view) && view.HeldClosed;

        /// <summary>The graph is committed before FOLD's animation ends; neither body class may traverse a held end.</summary>
        public bool IsTraversable(string socketId) => Graph.IsTraversable(socketId) && !IsHeldClosed(socketId)
            && !IsHeldClosed(Graph.PartnerOf(socketId)) && !IsSubmerged(socketId) && !IsSubmerged(Graph.PartnerOf(socketId));

        /// <summary>
        /// Ch6 P2 §9.4: a floor hatch under water (<c>WaterSystem</c> owns the flag; graph restores leave it alone). Neither
        /// end of its connection can be passed, by anyone: both films are solid, with the look of an unpowered door.
        /// Connecting, discovery and light are not affected. No level without pools ever sets it.
        /// </summary>
        public void SetSubmerged(string socketId, bool submerged)
        {
            if (socketId == null || !m_Sockets.TryGetValue(socketId, out SocketView view) || view.Submerged == submerged) return;
            view.Submerged = submerged;
            RefreshMembranes();
        }

        public bool IsSubmerged(string socketId) => socketId != null
            && m_Sockets.TryGetValue(socketId, out SocketView view) && view.Submerged;

        /// <summary>
        /// Ch5 §2.3: a concealed socket was revealed (or concealed again by a restore / a timed figure): swap the wall
        /// infill for the frame, membrane and nameplate (or back) and re-apply the membrane of both ends.
        /// </summary>
        void OnConcealedChanged(string socketId, bool concealed)
        {
            if (!m_Sockets.TryGetValue(socketId, out SocketView view)) return;
            ApplyConcealed(socketId, view);
            ApplyMembrane(socketId, view);
            string partner = Graph.PartnerOf(socketId);
            if (partner != null && m_Sockets.TryGetValue(partner, out SocketView partnerView)) ApplyMembrane(partner, partnerView);
            Physics.SyncTransforms();
        }

        // ---------------------------------------------------------------- Ch5 §1.1.5 size locks

        /// <summary>A shell's level changed (commit, Reset, Undo, checkpoint): the graph's size locks follow it.</summary>
        void OnShellScaleChanged(RoomShell room)
        {
            if (Graph != null && Graph.IsScalable(room.RoomId)) Graph.SetRoomScale(room.RoomId, room.CurrentScale);
        }

        /// <summary>§1.1.5: while a room's scale animates, every connection of it is closed.</summary>
        void OnShellScaling(RoomShell room, bool scaling)
        {
            if (Graph != null && Graph.IsScalable(room.RoomId)) Graph.SetScaling(room.RoomId, scaling);
        }

        /// <summary>Re-applies the films of a scalable room's sockets and of their partners (size lock opened or closed).</summary>
        void OnSizeLocksChanged(string roomId)
        {
            foreach (var pair in m_Sockets)
            {
                if (pair.Value.Room == null || pair.Value.Room.RoomId != roomId) continue;
                ApplyMembrane(pair.Key, pair.Value);
                string partner = Graph.PartnerOf(pair.Key);
                if (partner != null && m_Sockets.TryGetValue(partner, out SocketView partnerView)) ApplyMembrane(partner, partnerView);
            }
            Physics.SyncTransforms();
            SizeLocksRefreshed?.Invoke(roomId);
        }

        /// <summary>Ch5: the films of a scalable room were re-applied after its size locks changed (room id).</summary>
        public event Action<string> SizeLocksRefreshed;

        void ApplyConcealed(string socketId, SocketView view)
        {
            if (view.Room == null) return;
            Transform root = view.Room.transform;
            view.Room.TryGetDoor(socketId, out DoorOpening door);
            GreyboxRoomBuilder.ApplyConcealedLook(root.Find(GreyboxRoomBuilder.GeometryName), root.Find(GreyboxRoomBuilder.CollisionName),
                door.socket, socketId, Graph.IsConcealed(socketId));
        }

        void OnPoweredChanged(string socketId, bool powered)
        {
            if (m_Sockets.TryGetValue(socketId, out SocketView view))
                ApplyMembrane(socketId, view);
            // Traversability needs both ends powered, so the partner's membrane changes too (SYS-35: a plate in one
            // room powering a socket elsewhere opens the door you actually walk through on this side).
            string partner = Graph.PartnerOf(socketId);
            if (partner != null && m_Sockets.TryGetValue(partner, out SocketView partnerView))
                ApplyMembrane(partner, partnerView);
            foreach (PowerIndicator indicator in m_Indicators)
                if (indicator != null && indicator.SocketId == socketId) indicator.SetLit(powered);
        }

        /// <summary>S10B SYS-35: every indicator shows <see cref="RoomGraph.IsPowered"/> of its socket.</summary>
        public void RefreshIndicators()
        {
            foreach (PowerIndicator indicator in m_Indicators)
                if (indicator != null) indicator.SetLit(Graph.IsPowered(indicator.SocketId));
        }

        /// <summary>Refresh source-controlled sockets, including after a snapshot restores power without a source edge.</summary>
        public void RecomputePowered()
        {
            foreach (DoorSocketInfo info in Graph.Sockets)
            {
                // Ch6 phase 2 §1.1: an act pins this door's power; no source controls it in that act.
                if (m_PowerOverride.TryGetValue(info.SocketId, out bool pinned)) { Graph.SetPowered(info.SocketId, pinned); continue; }
                bool controlled = false, powered = false;
                foreach (IPowerSource source in m_PowerSources)
                {
                    foreach (string target in source.Powers)
                    {
                        if (target != info.SocketId) continue;
                        controlled = true;
                        powered |= source.IsActive;
                    }
                }
                // Sockets no source controls keep the JSON-authored power value.
                if (controlled) Graph.SetPowered(info.SocketId, powered);
            }
        }

        void Update()
        {
            if (player == null) return;
            PlayerRoom = FindRoomContaining(player.transform.position, m_HasCuts ? 0.6f : 0f);
            if (PlayerRoom != null) Graph.DiscoverRoom(PlayerRoom.RoomId);
            RefreshRecursive();
        }

        /// <summary>
        /// SYS-22: a self-loop's frames are world poses (they change with ROTATE), so its look is re-checked each frame;
        /// only the few sockets whose partner is in the same room cost anything.
        /// </summary>
        void RefreshRecursive()
        {
            foreach (var pair in m_Sockets)
            {
                SocketView view = pair.Value;
                if (!view.Recursive)
                {
                    string partner = Graph.PartnerOf(pair.Key);
                    if (partner == null || RoomOf(partner) != view.Room) continue;
                }
                if (IsRecursiveMembrane(pair.Key) != view.Recursive) ApplyMembrane(pair.Key, view);
            }
        }

        public RoomShell FindRoomContaining(Vector3 point, float margin = 0f)
        {
            foreach (RoomShell room in m_Rooms)
                if (room != null && room.Contains(point)) return room;
            RoomShell nearest = null;
            float best = float.PositiveInfinity;
            foreach (RoomShell room in m_Rooms)
            {
                if (room == null || !room.Contains(point, margin)) continue;
                Vector3 local = room.InteriorOffset(point);
                Vector3 delta = Vector3.Max(Vector3.zero, new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z)) - room.Size * 0.5f);
                float distance = delta.sqrMagnitude;
                if (distance < best || (distance == best && nearest != null
                    && string.CompareOrdinal(room.RoomId, nearest.RoomId) < 0))
                { nearest = room; best = distance; }
            }
            return nearest;
        }

        public IReadOnlyList<RoomShell> Rooms => m_Rooms;

        public RoomShell RoomOf(string socketId) => m_Sockets.TryGetValue(socketId, out SocketView v) ? v.Room : null;

        public DoorFrame FrameOf(string socketId) => RoomOf(socketId).GetDoorFrame(socketId);

        public Renderer[] FrameRenderers(string socketId) =>
            m_Sockets.TryGetValue(socketId, out SocketView v) ? v.Frame : Array.Empty<Renderer>();

        /// <summary>
        /// Validate-then-apply connect (replace semantics) and update the membranes in the same frame. SYS-23: every
        /// socket the change touched (the new pair, both ends of each removed link, the newly sealed) is re-armed and
        /// loses its forced-solid state, so standing on the floor hatch you just came out of and relinking it opens
        /// it under your feet. No grounded check: CONNECT works in mid-air.
        /// </summary>
        public ConnectResult TryConnect(string sourceId, string targetId)
        {
            ConnectResult result = Graph.Connect(sourceId, targetId);
            if (!result.Succeeded) return result;

            m_Touched.Clear();
            m_Touched.Add(result.Added.SourceSocketId);
            m_Touched.Add(result.Added.TargetSocketId);
            foreach (DoorConnection removed in result.Removed)
            {
                m_Touched.Add(removed.SourceSocketId);
                m_Touched.Add(removed.TargetSocketId);
            }
            foreach (string id in result.NewlySealed) m_Touched.Add(id);
            foreach (string id in m_Touched)
                if (id != null && m_Sockets.TryGetValue(id, out SocketView view)) view.ForcedSolid = false;
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (traversal != null) traversal.Rearm(m_Touched);

            RefreshMembranes();
            Connected?.Invoke(result);
            return result;
        }

        /// <summary>
        /// Ch7 stage machinery §2: the prompt book links two Stage doors (<paramref name="b"/> null = cut
        /// <paramref name="a"/>'s link). Same re-arm and same-frame membrane update as <see cref="TryConnect"/>; does not
        /// raise <see cref="Connected"/> (that is CONNECT's: HUD toast, chime, playtest line).
        /// </summary>
        public bool SetStageLink(string a, string b)
        {
            string oldA = Graph.PartnerOf(a), oldB = b != null ? Graph.PartnerOf(b) : null;
            if (!Graph.SetStageLink(a, b)) return false;
            m_Touched.Clear();
            foreach (string id in new[] { a, b, oldA, oldB }) if (id != null) m_Touched.Add(id);
            foreach (string id in m_Touched)
                if (m_Sockets.TryGetValue(id, out SocketView view)) view.ForcedSolid = false;
            if (traversal == null) traversal = FindAnyObjectByType<DoorTraversalController>();
            if (traversal != null) traversal.Rearm(m_Touched);
            RefreshMembranes();
            return true;
        }

        /// <summary>
        /// SYS-21 condition: <paramref name="sourceId"/> and <paramref name="targetId"/> are in the same room, their
        /// world up vectors agree (dot &gt; 0.99) and the rigid map is gravity-compatible — a traversal between them is
        /// applied seamlessly. Pure pose test (does not look at the graph).
        /// </summary>
        public bool IsSeamlessLink(string sourceId, string targetId)
        {
            if (sourceId == null || targetId == null || sourceId == targetId) return false;
            RoomShell room = RoomOf(sourceId);
            if (room == null || room != RoomOf(targetId)) return false;
            DoorFrame a = room.GetDoorFrame(sourceId), b = room.GetDoorFrame(targetId);
            return Vector3.Dot(a.Up, b.Up) > DoorTraversalSolver.CompatibleDot && DoorTraversalSolver.IsCompatible(a, b);
        }

        /// <summary>
        /// SYS-22: <paramref name="socketId"/> is a passable end of a self-loop link (<see cref="IsSeamlessLink"/>), so its
        /// membrane shows the endless shaft (<see cref="MembraneRecursive"/>) instead of the flat open film.
        /// </summary>
        public bool IsRecursiveMembrane(string socketId)
        {
            if (!m_Sockets.ContainsKey(socketId) || Graph.IsSealed(socketId) || !IsTraversable(socketId)) return false;
            return IsSeamlessLink(socketId, Graph.PartnerOf(socketId));
        }

        /// <summary>
        /// Keeps a connected socket's membrane solid regardless of the graph: a floor hatch the player just came out of
        /// is ground until it re-arms (§2.3).
        /// </summary>
        public void SetForcedSolid(string socketId, bool solid)
        {
            if (!m_Sockets.TryGetValue(socketId, out SocketView view) || view.ForcedSolid == solid) return;
            view.ForcedSolid = solid;
            ApplyMembrane(socketId, view);
        }

        /// <summary>
        /// Reset Puzzle: connections and discovery back to <paramref name="snapshot"/>; forced-solid hatches released.
        /// </summary>
        public void RestoreSnapshot(RoomGraph.Snapshot snapshot)
        {
            StopAllCoroutines();
            m_CutRoutines.Clear();
            m_FadeRoutines.Clear();
            RestoreCutMaterials();
            Graph.Restore(snapshot);
            RestoreCutPanels();
            foreach (SocketView view in m_Sockets.Values)
            {
                view.ForcedSolid = false;
                view.HeldClosed = false;
            }
            RefreshMembranes();
            RefreshIndicators();
            PlayerRoom = player != null ? FindRoomContaining(player.transform.position) : null;
        }

        readonly Dictionary<string, bool> m_PowerOverride = new Dictionary<string, bool>(StringComparer.Ordinal);
        readonly Dictionary<string, bool> m_AuthoredEnabled = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Ch6 phase 2 §1.1: the power an act pins on <paramref name="socketId"/>, or null (sources decide).</summary>
        public bool? PinnedPower(string socketId) =>
            socketId != null && m_PowerOverride.TryGetValue(socketId, out bool on) ? on : (bool?)null;

        /// <summary>
        /// Ch6 phase 2 §1.3.1 step 2: the doors of act <paramref name="act"/> (null = the level itself): every door's
        /// enabled flag = the act's override or the JSON value; power pins = the act's; connections = the act's table
        /// (<paramref name="links"/>); discovery kept except the act's <c>discovered: false</c>; concealment = the level
        /// start's except the act's <c>revealed</c> (Ch7 §5). Power recomputed,
        /// membranes and indicators refreshed. <paramref name="levelStart"/> is the level-start snapshot (power, concealment).
        /// </summary>
        public void ApplyActDoors(ActLayout act, IEnumerable<ConnectionLayout> links, RoomGraph.Snapshot levelStart)
        {
            if (m_AuthoredEnabled.Count == 0)
                foreach (DoorSocketInfo info in Graph.Sockets) m_AuthoredEnabled[info.SocketId] = info.IsEnabled;
            m_PowerOverride.Clear();
            var undiscover = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, bool> concealed = null;
            foreach (DoorSocketInfo info in Graph.Sockets)
            {
                ActSocketLayout over = act?.Socket(info.SocketId);
                bool authored = !m_AuthoredEnabled.TryGetValue(info.SocketId, out bool e) || e;
                Graph.SetEnabled(info.SocketId, over?.enabled ?? authored);
                if (over?.powered != null) m_PowerOverride[info.SocketId] = over.powered.Value;
                if (over?.discovered == false) undiscover.Add(info.SocketId);
                if (over?.revealed != null) // Ch7 stage machinery §5
                    (concealed ??= new Dictionary<string, bool>(StringComparer.Ordinal))[info.SocketId] = !over.revealed.Value;
            }
            var pairs = new List<(string, string)>();
            foreach (ConnectionLayout c in links ?? Array.Empty<ConnectionLayout>()) pairs.Add((c.a, c.b));
            RestoreSnapshot(Graph.ActStartSnapshot(levelStart, pairs, undiscover, concealed));
            RecomputePowered();
            RefreshMembranes();
            RefreshIndicators();
        }

        /// <summary>Ch4: the zone of <paramref name="roomId"/>; null when the level has no zones.</summary>
        public string ZoneOfRoom(string roomId) =>
            roomId != null && m_RoomZone.TryGetValue(roomId, out string zone) ? zone : null;

        /// <summary>Ch4: the zone of <paramref name="socketId"/> (<see cref="RoomGraph.ZoneOf"/>); null without zones.</summary>
        public string ZoneOf(string socketId) => Graph?.ZoneOf(socketId);

        /// <summary>
        /// Ch4 §2 zone reset: <see cref="RoomGraph.ResetSockets"/> plus the scene side for those sockets only (cut
        /// panels and their running cut animations, forced-solid / held-closed films), like <see cref="RestoreSnapshot"/>
        /// does for the whole level. Discovery and every other socket are left alone. Cut animations played by a custom
        /// <see cref="Animator"/> are not stopped (as with <see cref="RestoreSnapshot"/>).
        /// </summary>
        public void ResetSockets(IEnumerable<string> socketIds, RoomGraph.Snapshot initial)
        {
            if (socketIds == null) throw new ArgumentNullException(nameof(socketIds));
            var set = new HashSet<string>();
            foreach (string id in socketIds)
                if (id != null) set.Add(id);
            foreach (string id in new List<string>(set))
            {
                string cutPartner = Graph.CutPartnerOf(id);
                if (cutPartner != null) set.Add(cutPartner);
            }
            foreach (string id in set)
            {
                if (m_CutRoutines.TryGetValue(id, out Coroutine routine) && routine != null) StopCoroutine(routine);
                if (m_FadeRoutines.TryGetValue(id, out Coroutine fade) && fade != null) StopCoroutine(fade);
                m_CutRoutines.Remove(id);
                m_FadeRoutines.Remove(id);
                if (!m_Sockets.TryGetValue(id, out SocketView view)) continue;
                foreach (Renderer renderer in view.CutPanel)
                {
                    if (renderer == null || !m_CutMaterials.TryGetValue(renderer, out Material[] originals)) continue;
                    foreach (Material copy in renderer.sharedMaterials)
                        if (copy != null && m_CutFades.Remove(copy)) Destroy(copy);
                    renderer.sharedMaterials = originals;
                    m_CutMaterials.Remove(renderer);
                }
            }
            Graph.ResetSockets(set, initial);
            RestoreCutPanels(set);
            foreach (string id in set)
                if (m_Sockets.TryGetValue(id, out SocketView view))
                {
                    view.ForcedSolid = false;
                    view.HeldClosed = false;
                }
            RefreshMembranes();
            RefreshIndicators();
            PlayerRoom = player != null ? FindRoomContaining(player.transform.position) : null;
        }

        /// <summary>Ch2: the socket whose membrane <paramref name="collider"/> is, or null (objects ignore the membranes of
        /// doors that are open for them).</summary>
        public string MembraneSocketOf(Collider collider) =>
            collider != null && m_MembraneColliders.TryGetValue(collider, out string id) ? id : null;

        /// <summary>Ch2 §3: the player-side pass rule at <paramref name="socketId"/> (both ends; None when sealed).</summary>
        public PassBlock PlayerPassBlock(string socketId) => Graph.PassBlockAt(socketId, BodyClass.Player, 0f);

        public bool IsMembraneSolid(string socketId) =>
            m_Sockets.TryGetValue(socketId, out SocketView v) && v.MembraneCollider != null && v.MembraneCollider.activeSelf;

        public void RefreshMembranes()
        {
            foreach (var pair in m_Sockets) ApplyMembrane(pair.Key, pair.Value);
            Physics.SyncTransforms();
        }

        void ApplyMembrane(string socketId, SocketView view)
        {
            // SYS-14/15: passable only when connected and both ends powered. A connected but unpowered socket stays a
            // solid dark film; force-solid (the floor hatch you just climbed out of) keeps the open look, just solid.
            bool sealedPanel = Graph.IsSealed(socketId) || IsHeldClosed(socketId);
            bool traversable = !sealedPanel && IsTraversable(socketId);
            // Ch2 §3: an ObjectOnly end makes the film solid to the player (objects ignore it, see ObjectTraversal).
            bool open = traversable && !view.ForcedSolid && PlayerPassBlock(socketId) == PassBlock.None;
            view.Recursive = traversable && IsRecursiveMembrane(socketId);
            Material material = sealedPanel ? membraneSealed
                : view.Recursive && membraneRecursive != null ? membraneRecursive
                : traversable ? membraneOpen
                : membraneOffline != null ? membraneOffline : membraneSealed;
            if (view.Membrane != null)
            {
                view.Membrane.sharedMaterial = material;
                if (Graph.Socket(socketId).Kind == SocketKind.Fold) view.Membrane.enabled = !sealedPanel;
            }
            foreach (Renderer r in view.FoldPanel) if (r != null) r.enabled = sealedPanel;
            foreach (Renderer r in view.FoldFrame) if (r != null) r.enabled = !sealedPanel;
            if (view.MembraneCollider != null) view.MembraneCollider.SetActive(!open);
        }

        /// <summary>The loaded level's spoiler-free name; unknown ids retain the legacy prefix-only fallback.</summary>
        public static string ShortName(string socketId) =>
            socketId != null && s_DisplayNames.TryGetValue(socketId, out string name) ? name
            : socketId != null && socketId.StartsWith("Socket_") ? socketId.Substring("Socket_".Length) : socketId;
    }
}
