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
        const float AimMargin = 0.3f;
        /// <summary>Covers the half wall between the interior and a door's trigger plane.</summary>
        const float EyeRoomMargin = 0.3f;
        const float FlashHz = 3f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] RoomGraphManager graph;
        [SerializeField] PlayerCamera playerCamera;
        [SerializeField] SpatialFeedbackAudio feedbackAudio;
        [SerializeField, Min(1f)] float aimRange = 20f;
        [SerializeField, Min(0.1f)] float flashDuration = 1f;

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

        public event Action<ConnectMode> ModeChanged;
        /// <summary>The reason as a <see cref="UiText"/> key ("connect.reject.*"); subscribers resolve it in the
        /// current language so the HUD toast retranslates on a language switch.</summary>
        public event Action<string> Rejected;
        public event Action<ConnectResult> Connected;

        readonly List<string> m_Targets = new List<string>();
        readonly HashSet<Renderer> m_Lit = new HashSet<Renderer>();
        readonly HashSet<Renderer> m_WantLit = new HashSet<Renderer>();
        MaterialPropertyBlock m_Block;
        string m_FlashA, m_FlashB;
        float m_FlashUntil;

        void Start()
        {
            if (playerCamera == null) playerCamera = FindAnyObjectByType<PlayerCamera>();
            m_Block = new MaterialPropertyBlock();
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
            foreach (DoorSocketInfo socket in graph.Graph.Sockets)
                if (socket.IsDiscovered && socket.IsReconfigurable && socket.SocketId != AimedSocket)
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
            UpdateHighlights();
        }

        /// <summary>The nearest door of the current room whose opening (plus frame) is under the crosshair.</summary>
        public string FindAimedSocket()
        {
            if (playerCamera == null) return null;
            RoomShell room = CurrentRoom;
            if (room == null) return null;
            Vector3 origin = playerCamera.transform.position, dir = playerCamera.transform.forward;

            string best = null;
            float bestDistance = aimRange;
            foreach (DoorOpening door in room.Doors)
            {
                DoorFrame frame = room.GetDoorFrame(door.socketId);
                float denom = Vector3.Dot(dir, frame.Normal);
                if (Mathf.Abs(denom) < 1e-3f) continue;
                float t = Vector3.Dot(frame.Center - origin, frame.Normal) / denom;
                if (t <= 0f || t >= bestDistance) continue;
                Vector3 local = origin + dir * t - frame.Center;
                if (Mathf.Abs(Vector3.Dot(local, frame.Right)) > frame.Width * 0.5f + AimMargin
                    || Mathf.Abs(Vector3.Dot(local, frame.Up)) > frame.Height * 0.5f + AimMargin) continue;
                // Something in between (a fixture) hides the door. The door's own wall starts about half a wall early.
                if (Physics.Raycast(origin, dir, t - frame.Thickness - 0.05f, ~0, QueryTriggerInteraction.Ignore)) continue;
                best = door.socketId;
                bestDistance = t;
            }
            return best;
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
            if (blinkOn && Mode == ConnectMode.SelectSource) AddFrame(AimedSocket);
            if (blinkOn && Mode == ConnectMode.SelectTarget)
            {
                AddFrame(Source);
                AddFrame(Target);
            }

            foreach (Renderer r in m_Lit)
                if (r != null && !m_WantLit.Contains(r)) r.SetPropertyBlock(null);
            m_Block.SetColor(BaseColorId, NullSpacePalette.Navy);
            foreach (Renderer r in m_WantLit)
                if (r != null) r.SetPropertyBlock(m_Block);
            m_Lit.Clear();
            m_Lit.UnionWith(m_WantLit);
        }

        void AddFrame(string socketId)
        {
            if (socketId == null) return;
            foreach (Renderer r in graph.FrameRenderers(socketId)) m_WantLit.Add(r);
        }

        void ClearHighlights()
        {
            foreach (Renderer r in m_Lit)
                if (r != null) r.SetPropertyBlock(null);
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
                default: return "connect.reject.cannotLink";
            }
        }

        /// <summary>The rejection reason in the current language (scanner notes).</summary>
        public static string RejectionText(ConnectRejection rejection) => UiText.Get(RejectionKey(rejection));
    }
}
