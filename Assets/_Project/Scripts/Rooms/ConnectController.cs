using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum ConnectMode
    {
        Idle,
        /// <summary>GDD 7.10 ConnectSelectSource: aim the crosshair at a red door in this room.</summary>
        SelectSource,
        /// <summary>GDD 7.10 ConnectSelectTarget: pick a discovered red door from the scanner list.</summary>
        SelectTarget
    }

    /// <summary>
    /// The CONNECT verb (GDD 3.3, v1.1 B2): source = the Reconfigurable socket under the crosshair in the current room;
    /// target = one of the discovered Reconfigurable sockets. The change itself is validated and applied by
    /// <see cref="RoomGraphManager.TryConnect"/> (replace semantics); this class only selects, highlights and gives
    /// feedback. Input comes from PlayerInputController.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class ConnectController : MonoBehaviour
    {
        /// <summary>Covers the half wall between the interior and a door's trigger plane.</summary>
        const float EyeRoomMargin = 0.3f;
        const float FlashHz = 3f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] RoomGraphManager graph;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField] SpatialFeedbackAudio feedbackAudio;
        [SerializeField, Min(1f)] float aimRange = 20f;
        [SerializeField, Min(0.1f)] float flashDuration = 1f;

        // A multi-finish frame can opt in to tinting only its first material.
        [field: SerializeField] public Material FrameAccent { get; set; }

        public RoomGraphManager Graph { get => graph; set => graph = value; }
        public SpatialFeedbackAudio FeedbackAudio { get => feedbackAudio; set => feedbackAudio = value; }

        public ConnectMode Mode { get; private set; }
        /// <summary>Socket under the crosshair in the current room (any kind), or null.</summary>
        public string AimedSocket { get; private set; }
        public string Source { get; private set; }
        /// <summary>Candidate targets: discovered Reconfigurable sockets other than the source, sorted.</summary>
        public IReadOnlyList<string> Targets => m_Targets;
        public int TargetIndex { get; private set; }
        public string Target => m_Targets.Count > 0 ? m_Targets[TargetIndex] : null;
        public ConnectResult LastResult { get; private set; }
        /// <summary>Playtest 2026-12-07 ("I looked at the door and nothing happened; I thought I was missing something"):
        /// outside CONNECT, the operable red door of the current room under the crosshair, whose frame then glows softly;
        /// null otherwise (input blocked, CONNECT locked in this level, a fixed / disabled / concealed door).</summary>
        public string IdleHintSocket { get; private set; }
        /// <summary>Idle hint pulse (Hz) and how far the frame lifts from Signal Red towards Ivory (min, max).</summary>
        public const float IdleHintHz = 1.2f, IdleHintLiftMin = 0.25f, IdleHintLiftMax = 0.55f;
        /// <summary>Playtest 2026-12-07: outside CONNECT, another room's red door under the crosshair seen through glass
        /// (it cannot be picked from here), or null.</summary>
        public string ThroughGlassSocket { get; private set; }
        /// <summary>Raised once the crosshair has rested <see cref="ThroughGlassDwell"/> s on <see cref="ThroughGlassSocket"/>
        /// (at most every <see cref="ThroughGlassRepeat"/> s per door): the HUD says "behind glass".</summary>
        public event Action<string> ThroughGlassAimed;
        public const float ThroughGlassDwell = 0.6f, ThroughGlassRepeat = 30f;

        public event Action<ConnectMode> ModeChanged;
        /// <summary>The reason as a <see cref="UiText"/> key ("connect.reject.*"); subscribers resolve it in the
        /// current language so the HUD toast retranslates on a language switch.</summary>
        public event Action<string> Rejected;
        public event Action<ConnectResult> Connected;

        readonly List<string> m_Targets = new List<string>();
        readonly HashSet<Renderer> m_Lit = new HashSet<Renderer>();
        readonly HashSet<Renderer> m_WantLit = new HashSet<Renderer>();
        MaterialPropertyBlock m_Block;
        MaterialPropertyBlock m_HintBlock;
        readonly HashSet<Renderer> m_WantHint = new HashSet<Renderer>();
        PlayerInputController m_Input;
        LevelInfo m_Level;
        SocketGazeDiscovery m_Gaze;
        bool m_Searched;
        float m_GlassSince;
        readonly Dictionary<string, float> m_GlassToldAt = new Dictionary<string, float>();
        string m_FlashA, m_FlashB;
        float m_FlashUntil;

        void Start()
        {
            if (playerCamera == null) playerCamera = FindAnyObjectByType<PlayerCamera>();
            m_Block = new MaterialPropertyBlock();
            m_HintBlock = new MaterialPropertyBlock();
        }

        void OnDisable()
        {
            SetMode(ConnectMode.Idle);
            ClearHighlights();
        }

        public void Toggle()
        {
            if (Mode == ConnectMode.Idle) Enter();
            else Exit();
        }

        /// <summary>
        /// The room CONNECT works in: the room the body is in, or else the one the eye is in. Falling through a floor
        /// hatch puts the body centre under the floor for a few frames while the eye is still in the room (and a
        /// SYS-21 self-loop jump happens on the eye), so mid-fall CONNECT never loses its room. Never exits the mode:
        /// nothing in a traversal (seamless or not) changes the current step.
        /// </summary>
        public RoomShell CurrentRoom
        {
            get
            {
                if (graph.PlayerRoom != null || playerCamera == null) return graph.PlayerRoom;
                return graph.FindRoomContaining(playerCamera.transform.position, EyeRoomMargin);
            }
        }

        public bool Enter()
        {
            if (Mode != ConnectMode.Idle) return false;
            if (CurrentRoom == null)
            {
                Reject("connect.reject.notInRoom");
                return false;
            }
            Source = null;
            SetMode(ConnectMode.SelectSource);
            return true;
        }

        public void Exit()
        {
            Source = null;
            m_Targets.Clear();
            SetMode(ConnectMode.Idle);
        }

        /// <summary>Esc / right click: target → source → idle.</summary>
        public void Back()
        {
            if (Mode == ConnectMode.SelectTarget)
            {
                Source = null;
                m_Targets.Clear();
                SetMode(ConnectMode.SelectSource);
            }
            else Exit();
        }

        public void Cycle(int step)
        {
            if (Mode != ConnectMode.SelectTarget || m_Targets.Count == 0) return;
            TargetIndex = ((TargetIndex + Math.Sign(step)) % m_Targets.Count + m_Targets.Count) % m_Targets.Count;
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Select);
        }

        /// <summary>Selects <paramref name="socketId"/> as target if it is in the list (tests, scripted use).</summary>
        public bool SelectTarget(string socketId)
        {
            int index = m_Targets.IndexOf(socketId);
            if (index < 0) return false;
            TargetIndex = index;
            return true;
        }

        /// <summary>R / left click / E.</summary>
        public void Confirm()
        {
            if (Mode == ConnectMode.SelectSource) ConfirmSource();
            else if (Mode == ConnectMode.SelectTarget) ConfirmTarget();
        }

        void ConfirmSource()
        {
            if (AimedSocket == null)
            {
                Reject("connect.reject.aimDoor");
                return;
            }
            DoorSocketInfo info = graph.Graph.Socket(AimedSocket);
            // 2026-11-19 playtest (finale F3): CONNECT on a fold panel three times; it is paper, say which verb works
            if (info.Kind == SocketKind.Fold || info.Kind == SocketKind.Cut)
            {
                Reject(info.Kind == SocketKind.Fold ? FoldPanelKey : CutPanelKey);
                return;
            }
            if (info.Kind == SocketKind.Stage) // Ch7 stage machinery §2: the prompt book's door
            {
                Reject(RejectionKey(ConnectRejection.StageOnly));
                return;
            }
            if (!info.IsReconfigurable)
            {
                Reject(RejectionKey(ConnectRejection.NotReconfigurable));
                return;
            }
            if (!info.IsEnabled)
            {
                Reject(RejectionKey(ConnectRejection.Disabled));
                return;
            }

            m_Targets.Clear();
            // Ch4 §3.2: with zones only the source's own zone is listed (the graph would reject the others anyway).
            string zone = graph.Graph.HasZones ? graph.Graph.ZoneOf(AimedSocket) : null;
            foreach (DoorSocketInfo socket in graph.Graph.Sockets)
                if (socket.IsDiscovered && socket.IsReconfigurable && socket.SocketId != AimedSocket
                    && (zone == null || graph.Graph.ZoneOf(socket.SocketId) == zone))
                    m_Targets.Add(socket.SocketId);
            m_Targets.Sort(string.CompareOrdinal);
            if (m_Targets.Count == 0)
            {
                Reject("connect.reject.noTargets");
                return;
            }

            Source = AimedSocket;
            TargetIndex = Math.Max(0, m_Targets.FindIndex(t => graph.Graph.CheckConnect(Source, t) == ConnectRejection.None));
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Select);
            SetMode(ConnectMode.SelectTarget);
        }

        void ConfirmTarget()
        {
            ConnectResult result = graph.TryConnect(Source, Target);
            LastResult = result;
            if (!result.Succeeded)
            {
                Reject(RejectionKey(result.Rejection));
                return;
            }
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Connect);
            m_FlashA = result.Added.SourceSocketId;
            m_FlashB = result.Added.TargetSocketId;
            m_FlashUntil = Time.time + flashDuration;
            Exit();
            Connected?.Invoke(result);
        }

        void Update()
        {
            AimedSocket = Mode == ConnectMode.SelectSource ? FindAimedSocket() : null;
            bool idle = Mode == ConnectMode.Idle && IdleHintAllowed();
            string aimed = idle ? FindAimedSocket() : null;
            IdleHintSocket = IsOperableRed(aimed) ? aimed : null;
            UpdateThroughGlass(idle && aimed == null ? FindRedThroughGlass() : null);
            UpdateHighlights();
        }

        bool IdleHintAllowed()
        {
            if (graph == null || graph.Graph == null || playerCamera == null) return false;
            if (!m_Searched)
            {
                m_Searched = true;
                m_Input = FindAnyObjectByType<PlayerInputController>();
                m_Level = LevelInfo.Find();
                m_Gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            }
            // Only while the player walks freely (any pause, menu, transition or other mode sets a BlockReason).
            return m_Input != null && m_Input.isActiveAndEnabled && m_Input.BlockReason.Length == 0
                   && LevelInfo.IsAllowed(m_Level, PlayerVerb.Connect);
        }

        bool IsOperableRed(string id)
        {
            DoorSocketInfo info = id != null ? graph.Graph.Socket(id) : null;
            return info != null && info.IsReconfigurable && info.IsEnabled && !info.IsConcealed;
        }

        string FindRedThroughGlass()
        {
            if (m_Gaze == null) return null;
            string id = m_Gaze.FindSeenThroughGlass(playerCamera.transform.position, playerCamera.transform.forward);
            return IsOperableRed(id) ? id : null;
        }

        void UpdateThroughGlass(string id)
        {
            if (id != ThroughGlassSocket)
            {
                ThroughGlassSocket = id;
                m_GlassSince = Time.time;
                return;
            }
            if (id == null || Time.time - m_GlassSince < ThroughGlassDwell) return;
            if (m_GlassToldAt.TryGetValue(id, out float told) && Time.time - told < ThroughGlassRepeat) return;
            m_GlassToldAt[id] = Time.time;
            ThroughGlassAimed?.Invoke(id);
        }

        /// <summary>
        /// The current room's red doors that can be chosen as a source (reconfigurable and enabled), sorted. Playtest
        /// 2026-11-18: in chapter 4 most CONNECT rejections were "fixed door" on the open classroom door the crosshair
        /// happened to rest on, while the room's red door was a hatch overhead; the HUD lists these with where they are.
        /// </summary>
        public List<string> RedDoorsInRoom()
        {
            var list = new List<string>();
            RoomShell room = CurrentRoom;
            if (room == null || graph == null) return list;
            foreach (DoorOpening door in room.Doors)
            {
                DoorSocketInfo info = graph.Graph.Socket(door.socketId);
                if (info != null && info.IsReconfigurable && info.IsEnabled && !info.IsConcealed) list.Add(door.socketId);
            }
            list.Sort(string.CompareOrdinal);
            return list;
        }

        /// <summary>Where a door of the current room is: Floor / Ceiling hatch or Wall (live, so after ROTATE too).</summary>
        public DoorCategory PlaceOf(string socketId)
        {
            RoomShell room = graph != null ? graph.RoomOf(socketId) : null;
            return room != null ? room.GetDoorFrame(socketId).Category : DoorCategory.Wall;
        }

        /// <summary>The aimed door is a fixed (navy / wooden) one: the HUD says so before the player confirms.</summary>
        public bool AimedIsFixed => AimedSocket != null && graph != null && graph.Graph.Socket(AimedSocket) is DoorSocketInfo i
            && i.Kind == SocketKind.Fixed;

        /// <summary>The aimed opening's kind (fold / cut panels are not doors: the HUD names their own verb), or null.</summary>
        public SocketKind? AimedKind => AimedSocket != null && graph != null && graph.Graph.Socket(AimedSocket) is DoorSocketInfo i
            ? i.Kind : (SocketKind?)null;

        /// <summary>Rejection keys for CONNECT on a fold / cut panel (the HUD fills in the FOLD / Interact key).</summary>
        public const string FoldPanelKey = "connect.reject.foldPanel", CutPanelKey = "connect.reject.cutPanel";

        /// <summary>The nearest door of the current room whose opening (plus frame) is under the crosshair.</summary>
        public string FindAimedSocket()
        {
            if (playerCamera == null) return null;
            return SocketAim.FindAimed(playerCamera != null ? playerCamera.GetComponent<Camera>() : null,
                CurrentRoom, id => !graph.Graph.IsConcealed(id), aimRange); // Ch5 §2.3: concealed = wall
        }

        void SetFrameTint(Renderer frame, MaterialPropertyBlock block)
        {
            if (FrameAccent != null && frame.sharedMaterial == FrameAccent)
                frame.SetPropertyBlock(block, 0);
            else
                frame.SetPropertyBlock(block);
        }

        // The aimed / chosen doors' frames blink Signal Red ↔ Navy: no static palette colour stands out here (Ivory is the
        // walls, Peach the floor light, Navy alone means Fixed), motion does. Both ends blink after a link.
        void UpdateHighlights()
        {
            m_WantLit.Clear();
            bool flashing = Time.time < m_FlashUntil;
            bool blinkOn = Mathf.Repeat(Time.time * FlashHz, 1f) < 0.5f;
            if (flashing && blinkOn)
            {
                AddFrame(m_FlashA);
                AddFrame(m_FlashB);
            }
            if (blinkOn && Mode == ConnectMode.SelectSource && AimedKind == SocketKind.Reconfigurable) AddFrame(AimedSocket); // a fixed door is not a candidate
            if (blinkOn && Mode == ConnectMode.SelectTarget)
            {
                AddFrame(Source);
                AddFrame(Target);
            }

            m_WantHint.Clear();
            if (IdleHintSocket != null)
                foreach (Renderer r in graph.FrameRenderers(IdleHintSocket)) m_WantHint.Add(r);

            foreach (Renderer r in m_Lit)
                if (r != null && !m_WantLit.Contains(r) && !m_WantHint.Contains(r)) SetFrameTint(r, null);
            m_Block.SetColor(BaseColorId, NullSpacePalette.Navy);
            foreach (Renderer r in m_WantLit)
                if (r != null) SetFrameTint(r, m_Block);
            if (m_WantHint.Count > 0)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * IdleHintHz * 2f * Mathf.PI);
                m_HintBlock.SetColor(BaseColorId, Color.Lerp(NullSpacePalette.SignalRed, NullSpacePalette.Ivory,
                    Mathf.Lerp(IdleHintLiftMin, IdleHintLiftMax, wave)));
                foreach (Renderer r in m_WantHint)
                    if (r != null && !m_WantLit.Contains(r)) SetFrameTint(r, m_HintBlock);
            }
            m_Lit.Clear();
            m_Lit.UnionWith(m_WantLit);
            m_Lit.UnionWith(m_WantHint);
        }

        void AddFrame(string socketId)
        {
            if (socketId == null) return;
            foreach (Renderer r in graph.FrameRenderers(socketId)) m_WantLit.Add(r);
        }

        void ClearHighlights()
        {
            foreach (Renderer r in m_Lit)
                if (r != null) SetFrameTint(r, null);
            m_Lit.Clear();
        }

        void SetMode(ConnectMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        void Reject(string message)
        {
            if (feedbackAudio != null) feedbackAudio.Play(SpatialCue.Reject);
            Rejected?.Invoke(message);
        }

        /// <summary>The <see cref="UiText"/> key for a rejection (the event and the scanner resolve it themselves).</summary>
        public static string RejectionKey(ConnectRejection rejection)
        {
            switch (rejection)
            {
                case ConnectRejection.NotReconfigurable: return "connect.reject.notReconfigurable";
                case ConnectRejection.PartnerFixed: return "connect.reject.partnerFixed";
                case ConnectRejection.Disabled: return "connect.reject.disabled";
                case ConnectRejection.IncompatibleType: return "connect.reject.incompatibleType";
                case ConnectRejection.NotDiscovered: return "connect.reject.notDiscovered";
                case ConnectRejection.AlreadyConnected: return "connect.reject.alreadyConnected";
                case ConnectRejection.SameSocket: return "connect.reject.sameSocket";
                case ConnectRejection.OtherZone: return "connect.reject.otherZone";
                case ConnectRejection.SameStandingDoor: return "connect.reject.sameStandingDoor";
                case ConnectRejection.StageOnly: return "connect.reject.stageOnly";
                default: return "connect.reject.cannotLink";
            }
        }

        /// <summary>The rejection reason in the current language (scanner notes).</summary>
        public static string RejectionText(ConnectRejection rejection) => UiText.Get(RejectionKey(rejection));
    }
}
