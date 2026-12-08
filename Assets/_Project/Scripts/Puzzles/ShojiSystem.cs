using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>Ch6 P2 §7.4.2 the shoji look (the art line replaces the greybox one through <see cref="ShojiSystem.Presenter"/>).</summary>
    public interface IShojiPresenter
    {
        /// <summary>A lantern was set on / taken off a stand listing this panel (also Reset, Undo, load).</summary>
        void SetLit(string shojiId, bool lit);
        /// <summary>The outlines changed (panel-local metres, see <see cref="ShojiOutline"/>); empty when dark.</summary>
        void SetOutlines(string shojiId, IReadOnlyList<ShojiOutline> outlines);
        /// <summary>A door outline on this panel was just looked at long enough: the door is discovered.</summary>
        void Discovered(string shojiId, string socketId);
    }

    /// <summary>Read-only counters every shoji presenter exposes (tests).</summary>
    public interface IShojiPresenterStats
    {
        /// <summary>Outline marks drawn on a panel now (0 when dark).</summary>
        int InkCount(string shojiId);
        int DiscoverFlashes { get; }
    }

    /// <summary>
    /// Ch6 P2 §7 warm-lit shoji (scene object <c>Shoji</c>, only in levels with lamps / lamp sockets / shoji). Owns
    /// every lantern's place (hand / stand / floor), carries the held lantern in front of the player's camera, decides
    /// the interaction target while it is held (<see cref="IInteractionOverride"/>: an empty stand, or the floor),
    /// lights the panels listed by occupied stands, projects door frames and boxes behind them every frame, and
    /// discovers a door whose outline stays under the crosshair (<see cref="DiscoverySource.Shoji"/>). While a lantern is
    /// held <see cref="MovableBody.PlayerPushBlocked"/> is set. Reset / zone reset / Undo / checkpoint go through
    /// <see cref="ResetAll"/>, <see cref="ResetZone"/>, <see cref="RestoreState"/>, <see cref="ApplySaved"/>.
    /// Log: <c>[Playtest] shoji level= …</c>.
    /// </summary>
    [DefaultExecutionOrder(60)] // after the input (-100: InteractUnclaimed), the motor (0) and boxes (10)
    public sealed class ShojiSystem : MonoBehaviour, IInteractionOverride
    {
        public const string ObjectName = "Shoji";
        /// <summary>Where the held lantern hangs, in the camera's frame (right, down, ahead) and its scale there.</summary>
        public static readonly Vector3 HeldOffset = new Vector3(0.3f, -0.4f, 0.65f);
        public const float HeldScale = 0.7f;
        /// <summary>Shoji gaze: reach of the ray and dwell (same dwell as the window gaze).</summary>
        public const float GazeRange = 12f, DwellSeconds = 0.3f;

        public RoomGraphManager Graph;
        /// <summary>Greybox materials (generated): lit paper, dark paper, outline ink.</summary>
        public Material PaperLit, PaperDark, Ink;

        /// <summary>A UiText key to show as a HUD toast (refused push, no room for the lantern).</summary>
        public static event Action<string> Notice;
        /// <summary>A door was discovered on a lit shoji (HUD: the usual "discovered" toast and hints).</summary>
        public static event Action<string> DoorSpotted;
        /// <summary>A lantern moved (picked up / put down / restored).</summary>
        public event Action<string> Changed;

        sealed class Lamp
        {
            public string Id;
            public LampLocation Initial, Current;
            public string HomeRoom;
            public ShojiLamp View;
            public Collider Collider;
            public Renderer[] Renderers;
        }

        sealed class Stand
        {
            public string Id, RoomId;
            public LampSocket View;
            public List<string> Panels;
        }

        sealed class Panel
        {
            public string Id, RoomId;
            public ShojiPanel View;
            public bool Lit;
            public List<ShojiOutline> Outlines = new List<ShojiOutline>();
        }

        readonly Dictionary<string, Lamp> m_Lamps = new Dictionary<string, Lamp>(StringComparer.Ordinal);
        readonly Dictionary<string, Stand> m_Stands = new Dictionary<string, Stand>(StringComparer.Ordinal);
        readonly Dictionary<string, Panel> m_Panels = new Dictionary<string, Panel>(StringComparer.Ordinal);
        readonly List<ShojiOutline> m_Scratch = new List<ShojiOutline>();
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        static readonly Collider[] s_Overlap = new Collider[16];

        PlayerMotor m_Player;
        PlayerCamera m_Camera;
        InteractionController m_Interaction;
        PlayerInputController m_Input;
        PuzzleDirector m_Puzzle;
        LevelLayout m_Layout;
        string m_LevelId;
        bool m_Ready, m_PushHintShown;
        string m_GazePanel, m_GazeSocket;
        float m_GazeTime;
        DropTarget m_Drop;
        static ShojiSystem s_Active;

        public IShojiPresenter Presenter { get; set; }

        public static ShojiSystem Find() => s_Active != null ? s_Active : FindAnyObjectByType<ShojiSystem>();

        /// <summary>The lantern in hand, or null.</summary>
        public string Carried { get { EnsureReady(); return m_Lamps.Values.FirstOrDefault(l => l.Current.Place == LampPlace.Hand)?.Id; } }
        public bool Carrying => Carried != null;
        public IEnumerable<string> LampIds { get { EnsureReady(); return m_Lamps.Keys; } }
        public IEnumerable<string> PanelIds { get { EnsureReady(); return m_Panels.Keys; } }
        public LampLocation Location(string lampId) { EnsureReady(); return m_Lamps.TryGetValue(lampId ?? "", out Lamp l) ? l.Current : default; }
        public bool IsLit(string shojiId) { EnsureReady(); return m_Panels.TryGetValue(shojiId ?? "", out Panel p) && p.Lit; }
        public IReadOnlyList<ShojiOutline> Outlines(string shojiId) { EnsureReady(); return m_Panels.TryGetValue(shojiId ?? "", out Panel p) ? p.Outlines : Array.Empty<ShojiOutline>(); }
        public ShojiPanel PanelView(string shojiId) { EnsureReady(); return m_Panels.TryGetValue(shojiId ?? "", out Panel p) ? p.View : null; }
        public Transform PanelTransform(string shojiId) => PanelView(shojiId)?.transform;
        public LampSocket SocketView(string socketId) { EnsureReady(); return m_Stands.TryGetValue(socketId ?? "", out Stand s) ? s.View : null; }
        public ShojiLamp LampView(string lampId) { EnsureReady(); return m_Lamps.TryGetValue(lampId ?? "", out Lamp l) ? l.View : null; }
        public string LampOn(string socketId) { EnsureReady(); return m_Lamps.Values.FirstOrDefault(l => l.Current.Place == LampPlace.Socket && l.Current.SocketId == socketId)?.Id; }
        /// <summary>The door outline currently under the crosshair (being dwelt on), or null.</summary>
        public string GazedSocket => m_GazeSocket;
        public int PickUps { get; private set; }
        public int PutDowns { get; private set; }
        public int ShojiDiscoveries { get; private set; }
        public int PushRefusals { get; private set; }
        public LampPlaceRejection LastRejection { get; private set; }

        void Awake() => s_Active = this;

        void OnDisable()
        {
            PlayerHands.Set(this, false);
            MovableBody.PlayerPushBlocked = !PlayerHands.Free;
            if (m_Interaction != null && ReferenceEquals(m_Interaction.Override, this)) m_Interaction.Override = null;
        }

        void OnEnable()
        {
            if (m_Ready) ApplyAll();
        }

        void OnDestroy()
        {
            MovableBody.PlayerPushRefused -= OnPushRefused;
            PlayerHands.Set(this, false);
            if (s_Active == this) s_Active = null;
        }

        void Start() => EnsureReady();

        void EnsureReady()
        {
            if (m_Ready) return;
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            if (Graph == null) return;
            LevelLayout layout = Graph.Layout ?? (Graph.LevelJson != null ? LevelLayout.FromJson(Graph.LevelJson.text) : null);
            if (layout == null) return;
            m_Ready = true;
            if (s_Active == null) s_Active = this;
            m_Layout = layout;
            m_LevelId = layout.levelId;
            m_Player = FindAnyObjectByType<PlayerMotor>();
            m_Camera = m_Player != null ? m_Player.GetComponentInChildren<PlayerCamera>() : null;
            m_Interaction = m_Player != null ? m_Player.GetComponent<InteractionController>() : null;
            m_Input = m_Player != null ? m_Player.GetComponent<PlayerInputController>() : null;
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Drop = new DropTarget(this);

            ShojiLamp[] lamps = FindObjectsByType<ShojiLamp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            LampSocket[] stands = FindObjectsByType<LampSocket>(FindObjectsSortMode.None);
            ShojiPanel[] panels = FindObjectsByType<ShojiPanel>(FindObjectsSortMode.None);
            foreach (RoomLayout room in layout.rooms)
            {
                foreach (ShojiLayout s in room.shoji ?? new List<ShojiLayout>())
                    m_Panels[s.id] = new Panel { Id = s.id, RoomId = room.roomId, View = panels.FirstOrDefault(p => p != null && p.Id == s.id) };
                foreach (LampSocketLayout s in room.lampSockets ?? new List<LampSocketLayout>())
                    m_Stands[s.id] = new Stand { Id = s.id, RoomId = room.roomId, Panels = new List<string>(s.shoji ?? new List<string>()),
                        View = stands.FirstOrDefault(v => v != null && v.Id == s.id) };
            }
            foreach (RoomLayout room in layout.rooms)
                foreach (LampLayout l in room.lamps ?? new List<LampLayout>())
                {
                    LampLocation initial = !string.IsNullOrEmpty(l.socket)
                        ? LampLocation.OnSocket(l.socket) : LampLocation.OnFloor(room.roomId, l.position, l.yaw);
                    ShojiLamp view = lamps.FirstOrDefault(v => v != null && v.Id == l.id);
                    var lamp = new Lamp
                    {
                        Id = l.id, Initial = initial, Current = initial,
                        HomeRoom = initial.Place == LampPlace.Socket ? layout.FindLampSocket(l.socket).room?.roomId : room.roomId,
                        View = view, Collider = view != null ? view.GetComponent<Collider>() : null,
                        Renderers = view != null ? view.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>(),
                    };
                    if (view == null) Debug.LogWarning($"[Shoji] lamp '{l.id}' not in the scene.");
                    m_Lamps[l.id] = lamp;
                }
            foreach (Panel p in m_Panels.Values) if (p.View == null) Debug.LogWarning($"[Shoji] shoji '{p.Id}' not in the scene.");
            foreach (Stand s in m_Stands.Values) if (s.View == null) Debug.LogWarning($"[Shoji] lamp socket '{s.Id}' not in the scene.");
            if (Presenter == null)
            {
                var presenter = GetComponent<GreyboxShojiPresenter>();
                if (presenter == null) presenter = gameObject.AddComponent<GreyboxShojiPresenter>();
                presenter.Init(this, PaperLit, PaperDark, Ink);
                Presenter = presenter;
            }
            MovableBody.PlayerPushRefused -= OnPushRefused;
            MovableBody.PlayerPushRefused += OnPushRefused;
            ApplyAll();
        }

        bool Paused => m_Puzzle != null && (m_Puzzle.State != PuzzleState.Playing || m_Puzzle.ResetPending);

        void Update()
        {
            if (!m_Ready) { EnsureReady(); if (!m_Ready) return; }
            // An unclaimed interact with a lantern in hand: the floor was not a place for it (say why).
            if (m_Input != null && m_Input.InteractUnclaimed && Carrying && !Paused)
            {
                m_Interaction.RefreshTarget();
                if (m_Interaction.CurrentTarget == null) RejectDrop();
            }
            UpdateOutlines();
            if (!Paused) UpdateGaze(); else ClearGaze();
        }

        // ---------------------------------------------------------------- pick up / put down

        public bool CanPickUp(string lampId)
        {
            EnsureReady();
            return !Paused && !Carrying && PlayerHands.FreeFor(this) // Ch7 carry: one thing in hand, lantern or item
                   && m_Lamps.TryGetValue(lampId ?? "", out Lamp l) && l.Current.Place != LampPlace.Hand && m_Player != null;
        }

        public bool CanSetOn(string socketId)
        {
            EnsureReady();
            return !Paused && Carrying && m_Stands.ContainsKey(socketId ?? "") && LampOn(socketId) == null;
        }

        public bool PickUp(string lampId)
        {
            if (!CanPickUp(lampId)) return false;
            Lamp lamp = m_Lamps[lampId];
            LampLocation from = lamp.Current;
            m_Puzzle?.PushRestorePoint("lamp");
            Move(lamp, LampLocation.Hand);
            PickUps++;
            m_PushHintShown = false;
            Log($"lamp={lampId} event=pickup from={from}");
            return true;
        }

        public bool SetOn(string socketId)
        {
            if (!CanSetOn(socketId)) return false;
            Lamp lamp = m_Lamps[Carried];
            m_Puzzle?.PushRestorePoint("lamp");
            Move(lamp, LampLocation.OnSocket(socketId));
            PutDowns++;
            Log($"lamp={lamp.Id} event=place to=socket:{socketId}");
            return true;
        }

        /// <summary>Puts the held lantern on the floor at <paramref name="place"/> (already checked by <see cref="EvaluateDrop"/>).</summary>
        bool PutDown(LampLocation place)
        {
            if (Paused || !Carrying) return false;
            Lamp lamp = m_Lamps[Carried];
            m_Puzzle?.PushRestorePoint("lamp");
            Move(lamp, place);
            PutDowns++;
            Log($"lamp={lamp.Id} event=place to={place}");
            return true;
        }

        /// <summary>Tests / autoplay: the floor drop the crosshair offers now (the same rule as the interact key).</summary>
        public bool TryPutDownHere()
        {
            if (!Carrying || m_Interaction == null) return false;
            m_Interaction.RefreshTarget();
            if (m_Interaction.CurrentTarget is DropTarget) { m_Interaction.TryInteract(); return true; }
            RejectDrop();
            return false;
        }

        void RejectDrop()
        {
            LampPlaceRejection why = ProbeDrop(out _);
            if (why == LampPlaceRejection.None) why = LampPlaceRejection.NoFloor;
            LastRejection = why;
            Log($"lamp={Carried} event=place_rejected reason={why}");
            Notice?.Invoke("toast.lampNoRoom");
        }

        LampPlaceRejection ProbeDrop(out LampLocation place)
        {
            place = default;
            if (m_Camera == null) return LampPlaceRejection.NoFloor;
            Transform eye = m_Camera.transform;
            float reach = m_Interaction != null && m_Interaction.Tuning != null ? m_Interaction.Tuning.interactDistance : 2.5f;
            int count = Physics.RaycastNonAlloc(eye.position, eye.forward, s_Hits, reach, ~0, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                if (s_Hits[i].collider.GetComponentInParent<PlayerMotor>() != null) continue;
                if (best < 0 || s_Hits[i].distance < s_Hits[best].distance) best = i;
            }
            return best < 0 ? LampPlaceRejection.NoFloor : EvaluateDrop(s_Hits[best], out place);
        }

        /// <summary>§7.1 floor rule for an aim hit: standable, not a box, the player's room, no rotation / scale, free volume.</summary>
        LampPlaceRejection EvaluateDrop(in RaycastHit hit, out LampLocation place)
        {
            place = default;
            Collider c = hit.collider;
            if (c == null || m_Player == null || Graph == null) return LampPlaceRejection.NoFloor;
            if (c.GetComponentInParent<MovableBody>() != null) return LampPlaceRejection.OnBox;
            if (PoolWater.Is(c)) return LampPlaceRejection.NoFloor; // Ch6 P2 §9.1: no lantern on water
            if (c.GetComponentInParent<ShojiLamp>() != null || c.GetComponentInParent<LampSocket>() != null) return LampPlaceRejection.Blocked;
            Vector3 up = m_Player.transform.up;
            if (!LampPlacementMath.IsStandable(hit.normal, up)) return LampPlaceRejection.NoFloor;
            Vector3 point = LampPlacementMath.DropPoint(m_Player.FeetPosition, up, m_Camera.transform.forward, hit.point, out bool pushed);
            if (pushed)
            {
                int n = Physics.RaycastNonAlloc(point + up * 0.6f, -up, s_Hits, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                float bestDistance = float.PositiveInfinity;
                RaycastHit floor = default;
                for (int i = 0; i < n; i++)
                {
                    if (s_Hits[i].collider.GetComponentInParent<PlayerMotor>() != null) continue;
                    if (s_Hits[i].distance < bestDistance) { bestDistance = s_Hits[i].distance; floor = s_Hits[i]; }
                }
                if (float.IsPositiveInfinity(bestDistance)) return LampPlaceRejection.NoFloor;
                if (floor.collider.GetComponentInParent<MovableBody>() != null) return LampPlaceRejection.OnBox;
                if (!LampPlacementMath.IsStandable(floor.normal, up)) return LampPlaceRejection.NoFloor;
                point = floor.point;
            }
            RoomShell room = Graph.FindRoomContaining(point + up * 0.1f);
            if (room == null || room != Graph.PlayerRoom) return LampPlaceRejection.OtherRoom;
            if (room.IsRotatable || room.IsScalable) return LampPlaceRejection.RotatableRoom;
            Vector3 roomUp = -room.CellGravity.normalized;
            if (!LampPlacementMath.IsStandable(roomUp, up)) return LampPlaceRejection.NoFloor;
            Vector3 flat = Vector3.ProjectOnPlane(m_Camera.transform.forward, roomUp);
            Quaternion rotation = Quaternion.LookRotation(flat.sqrMagnitude > 1e-6f ? flat : room.transform.forward, roomUp);
            Vector3 half = new Vector3(LevelLayout.LampSide * 0.5f, LevelLayout.LampHeight * 0.5f, LevelLayout.LampSide * 0.5f);
            Vector3 center = point + roomUp * (LevelLayout.LampHeight * 0.5f + 0.02f);
            int overlaps = Physics.OverlapBoxNonAlloc(center, half - new Vector3(0.005f, 0.01f, 0.005f), s_Overlap, rotation, ~0,
                QueryTriggerInteraction.Ignore);
            if (overlaps > 0) return LampPlaceRejection.Blocked; // walls, boxes, fixtures, other lanterns, the player's capsule
            Vector3 local = room.transform.InverseTransformPoint(point);
            Vector3 localForward = room.transform.InverseTransformDirection(flat);
            float yaw = Mathf.Atan2(localForward.x, localForward.z) * Mathf.Rad2Deg;
            place = LampLocation.OnFloor(room.RoomId, local, yaw);
            return LampPlaceRejection.None;
        }

        /// <summary>Interaction target while a lantern is held: an empty stand under the crosshair, or the floor drop.</summary>
        IInteractable IInteractionOverride.Resolve(IInteractable probed, bool hasHit, in RaycastHit hit)
        {
            if (!Carrying || Paused) return null;
            if (probed is LampSocket stand) return stand.CanInteract ? stand : null;
            if (!hasHit) return null;
            if (EvaluateDrop(hit, out LampLocation place) != LampPlaceRejection.None) return null;
            m_Drop.Place = place;
            return m_Drop;
        }

        sealed class DropTarget : IInteractable
        {
            readonly ShojiSystem m_System;
            public LampLocation Place;
            public DropTarget(ShojiSystem system) => m_System = system;
            public string Verb => UiText.Get("verb.lampPutDown");
            public bool CanInteract => m_System.Carrying;
            public void Interact() => m_System.PutDown(Place);
        }

        void OnPushRefused(MovableBody body)
        {
            if (!Carrying) return;
            PushRefusals++;
            if (m_PushHintShown) return;
            m_PushHintShown = true;
            Log($"lamp={Carried} event=push_refused box={body.Id}");
            Notice?.Invoke("toast.lampNoPush");
        }

        // ---------------------------------------------------------------- placing the objects

        void Move(Lamp lamp, LampLocation to)
        {
            lamp.Current = to;
            Place(lamp);
            ApplyHands();
            RefreshLit();
            Changed?.Invoke(lamp.Id);
        }

        void ApplyAll()
        {
            foreach (Lamp lamp in m_Lamps.Values) Place(lamp);
            ApplyHands();
            RefreshLit();
        }

        void ApplyHands()
        {
            bool carrying = Carrying;
            PlayerHands.Set(this, carrying);
            MovableBody.PlayerPushBlocked = !PlayerHands.Free; // a chapter 7 item in hand blocks pushing too
            if (m_Interaction != null)
            {
                if (carrying) m_Interaction.Override = this;
                else if (ReferenceEquals(m_Interaction.Override, this)) m_Interaction.Override = null;
            }
        }

        void Place(Lamp lamp)
        {
            if (lamp.View == null) return;
            Transform t = lamp.View.transform;
            bool held = lamp.Current.Place == LampPlace.Hand;
            switch (lamp.Current.Place)
            {
                case LampPlace.Hand:
                    Transform eye = m_Camera != null ? m_Camera.transform : null;
                    if (eye == null) break;
                    t.SetParent(eye, false);
                    t.localPosition = HeldOffset;
                    t.localRotation = Quaternion.identity;
                    t.localScale = Vector3.one * HeldScale;
                    break;
                case LampPlace.Socket:
                    LampSocket stand = m_Stands.TryGetValue(lamp.Current.SocketId ?? "", out Stand s) ? s.View : null;
                    if (stand == null) break;
                    t.SetParent(stand.Seat, false);
                    t.localPosition = Vector3.up * LampSocket.TopHeight;
                    t.localRotation = Quaternion.identity;
                    t.localScale = Vector3.one;
                    break;
                default:
                    RoomShell room = Graph.Rooms.FirstOrDefault(r => r != null && r.RoomId == lamp.Current.RoomId);
                    if (room == null) break;
                    Transform points = room.transform.Find(GreyboxRoomBuilder.InteractionPointsName);
                    t.SetParent(points != null ? points : room.transform, true);
                    t.position = room.transform.TransformPoint(lamp.Current.Position);
                    t.rotation = room.transform.rotation * Quaternion.Euler(0f, lamp.Current.Yaw, 0f);
                    t.localScale = Vector3.one;
                    break;
            }
            if (lamp.Collider != null) lamp.Collider.enabled = !held;
            foreach (Renderer r in lamp.Renderers)
                if (r != null) r.shadowCastingMode = held ? ShadowCastingMode.Off : ShadowCastingMode.On;
            Physics.SyncTransforms();
        }

        void RefreshLit()
        {
            var lit = new HashSet<string>(StringComparer.Ordinal);
            foreach (Lamp lamp in m_Lamps.Values)
                if (lamp.Current.Place == LampPlace.Socket && m_Stands.TryGetValue(lamp.Current.SocketId ?? "", out Stand s))
                    foreach (string p in s.Panels) lit.Add(p);
            foreach (Panel panel in m_Panels.Values)
            {
                bool now = lit.Contains(panel.Id);
                if (now == panel.Lit) continue;
                panel.Lit = now;
                Presenter?.SetLit(panel.Id, now);
                if (!now && panel.Outlines.Count > 0)
                {
                    panel.Outlines.Clear();
                    Presenter?.SetOutlines(panel.Id, panel.Outlines);
                }
                if (now) ComputeOutlines(panel, panel.Outlines);
                if (now) Presenter?.SetOutlines(panel.Id, panel.Outlines);
                Log($"shoji={panel.Id} event={(now ? "lit" : "dark")} outlines={panel.Outlines.Count}");
            }
        }

        // ---------------------------------------------------------------- outlines + gaze

        void UpdateOutlines()
        {
            foreach (Panel panel in m_Panels.Values)
            {
                if (!panel.Lit || panel.View == null) continue;
                m_Scratch.Clear();
                ComputeOutlines(panel, m_Scratch);
                if (ShojiOutlineMath.SameOutlines(m_Scratch, panel.Outlines)) continue;
                panel.Outlines.Clear();
                panel.Outlines.AddRange(m_Scratch);
                Presenter?.SetOutlines(panel.Id, panel.Outlines);
            }
        }

        /// <summary>§7.1: door openings of other rooms (not concealed) and boxes behind the paper, doors first, each by id.</summary>
        void ComputeOutlines(Panel panel, List<ShojiOutline> into)
        {
            into.Clear();
            if (panel.View == null || Graph == null) return;
            ShojiPanelFrame frame = panel.View.Frame;
            foreach (RoomShell room in Graph.Rooms.Where(r => r != null && r.RoomId != panel.RoomId).OrderBy(r => r.RoomId, StringComparer.Ordinal))
                foreach (DoorOpening door in room.Doors.OrderBy(d => d.socketId, StringComparer.Ordinal))
                {
                    if (Graph.Graph.IsConcealed(door.socketId)) continue;
                    DoorFrame f = room.GetDoorFrame(door.socketId);
                    Rect? rect = ShojiOutlineMath.Project(frame, ShojiOutlineMath.DoorCorners(f.Center, f.Right, f.Up, f.Width, f.Height), out float d);
                    if (rect.HasValue) into.Add(new ShojiOutline(ShojiOutlineKind.Door, door.socketId, rect.Value, d));
                }
            foreach (MovableBody box in MovableBody.All.Where(b => b != null && b.isActiveAndEnabled).OrderBy(b => b.Id, StringComparer.Ordinal))
            {
                Rect? rect = ShojiOutlineMath.Project(frame,
                    ShojiOutlineMath.BoxCorners(box.transform.position, box.transform.rotation, Vector3.one * box.Size), out float d);
                if (rect.HasValue) into.Add(new ShojiOutline(ShojiOutlineKind.Box, box.Id, rect.Value, d));
            }
        }

        void UpdateGaze()
        {
            string panelId = null, socket = null;
            if (m_Camera != null && Graph?.Graph != null)
            {
                Transform eye = m_Camera.transform;
                int count = Physics.RaycastNonAlloc(eye.position, eye.forward, s_Hits, GazeRange, ~0, QueryTriggerInteraction.Ignore);
                int best = -1;
                for (int i = 0; i < count; i++)
                {
                    if (s_Hits[i].collider.GetComponentInParent<PlayerMotor>() != null || PoolWater.Is(s_Hits[i].collider)) continue;
                    if (best < 0 || s_Hits[i].distance < s_Hits[best].distance) best = i;
                }
                ShojiPanel view = best >= 0 ? s_Hits[best].collider.GetComponent<ShojiPanel>() : null;
                if (view != null && m_Panels.TryGetValue(view.Id, out Panel panel) && panel.Lit)
                {
                    Vector3 d = s_Hits[best].point - view.transform.position;
                    var local = new Vector2(Vector3.Dot(d, view.transform.right), Vector3.Dot(d, view.transform.up));
                    socket = ShojiOutlineMath.FindDoorAt(panel.Outlines, local, id =>
                    {
                        DoorSocketInfo info = Graph.Graph.Socket(id);
                        return info != null && !info.IsDiscovered && !info.IsConcealed;
                    });
                    if (socket != null) panelId = panel.Id;
                }
            }
            if (socket != m_GazeSocket || panelId != m_GazePanel)
            {
                m_GazeSocket = socket;
                m_GazePanel = panelId;
                m_GazeTime = 0f;
            }
            if (m_GazeSocket == null) return;
            m_GazeTime += Time.deltaTime;
            if (m_GazeTime < DwellSeconds) return;
            string found = m_GazeSocket, on = m_GazePanel;
            ClearGaze();
            if (!Graph.DiscoverFrom(found, DiscoverySource.Shoji)) return;
            ShojiDiscoveries++;
            Log($"shoji={on} event=discover socket={found}");
            Presenter?.Discovered(on, found);
            DoorSpotted?.Invoke(found);
        }

        void ClearGaze()
        {
            m_GazeSocket = null;
            m_GazePanel = null;
            m_GazeTime = 0f;
        }

        // ---------------------------------------------------------------- reset / undo / checkpoints

        /// <summary>Reset Puzzle: every lantern back to its level-start place.</summary>
        public void ResetAll()
        {
            EnsureReady();
            foreach (Lamp lamp in m_Lamps.Values) lamp.Current = lamp.Initial;
            Restored();
        }

        /// <summary>Ch4 zone reset: the lanterns whose level-start room is in the zone go home, wherever they are now.</summary>
        public void ResetZone(Func<string, bool> roomInZone)
        {
            EnsureReady();
            foreach (Lamp lamp in m_Lamps.Values)
                if (roomInZone == null || roomInZone(lamp.HomeRoom)) lamp.Current = lamp.Initial;
            Restored();
        }

        public Dictionary<string, LampLocation> CaptureState()
        {
            EnsureReady();
            return m_Lamps.ToDictionary(p => p.Key, p => p.Value.Current, StringComparer.Ordinal);
        }

        /// <summary>Undo: the places of the restore point (a lantern missing from it, or null, goes to its level-start place).</summary>
        public void RestoreState(Dictionary<string, LampLocation> state)
        {
            EnsureReady();
            foreach (KeyValuePair<string, Lamp> pair in m_Lamps)
                pair.Value.Current = state != null && state.TryGetValue(pair.Key, out LampLocation at) ? at : pair.Value.Initial;
            Restored();
        }

        public List<WorldSnapshot.LampData> CaptureSaved()
        {
            EnsureReady();
            var list = new List<WorldSnapshot.LampData>();
            foreach (KeyValuePair<string, Lamp> pair in m_Lamps.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                LampLocation at = pair.Value.Current;
                list.Add(new WorldSnapshot.LampData
                {
                    id = pair.Key,
                    at = at.Place == LampPlace.Hand ? "hand" : at.Place == LampPlace.Socket ? "socket" : "floor",
                    socket = at.Place == LampPlace.Socket ? at.SocketId : "",
                    roomId = at.Place == LampPlace.Socket ? (m_Stands.TryGetValue(at.SocketId ?? "", out Stand s) ? s.RoomId : "")
                        : at.Place == LampPlace.Floor ? at.RoomId : "",
                    position = at.Place == LampPlace.Floor ? at.Position : Vector3.zero,
                    yaw = at.Place == LampPlace.Floor ? at.Yaw : 0f,
                });
            }
            return list;
        }

        /// <summary>Checkpoint load: exactly these places; a lantern not listed (older files) at its level-start place.</summary>
        public void ApplySaved(IEnumerable<WorldSnapshot.LampData> saved)
        {
            EnsureReady();
            var byId = new Dictionary<string, WorldSnapshot.LampData>(StringComparer.Ordinal);
            if (saved != null) foreach (WorldSnapshot.LampData d in saved) if (d?.id != null) byId[d.id] = d;
            foreach (KeyValuePair<string, Lamp> pair in m_Lamps)
            {
                if (!byId.TryGetValue(pair.Key, out WorldSnapshot.LampData d)) { pair.Value.Current = pair.Value.Initial; continue; }
                pair.Value.Current = d.at == "hand" ? LampLocation.Hand
                    : d.at == "socket" ? LampLocation.OnSocket(d.socket)
                    : d.at == "floor" ? LampLocation.OnFloor(d.roomId, d.position, d.yaw)
                    : pair.Value.Initial;
            }
            Restored();
        }

        void Restored()
        {
            // two lanterns in hand cannot happen through play; a hand-edited state keeps the first and sends the rest home
            bool hand = false;
            foreach (Lamp lamp in m_Lamps.Values.OrderBy(l => l.Id, StringComparer.Ordinal))
                if (lamp.Current.Place == LampPlace.Hand) { if (hand) lamp.Current = lamp.Initial; hand = true; }
            ClearGaze();
            m_PushHintShown = false;
            ApplyAll();
            foreach (Lamp lamp in m_Lamps.Values) Changed?.Invoke(lamp.Id);
        }

        void Log(string what) => Debug.Log($"{PlaytestLog.Prefix} shoji level={m_LevelId} {what}");
    }
}
