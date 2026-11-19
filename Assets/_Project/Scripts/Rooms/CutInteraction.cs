using System;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>Presentation hook; graph/collision commit and reset remain owned by RoomGraphManager.</summary>
    public interface ICutAnimator
    {
        void Play(string socketId, float seconds);
    }

    /// <summary>PlayerInputController ticks this before movement, using its existing Interact action.</summary>
    public class CutInteraction : MonoBehaviour
    {
        public const float HoldSeconds = 0.8f, MaxDistance = 3f;
        public RoomGraphManager Graph { get; set; }
        public SpatialFeedbackAudio FeedbackAudio { get; set; }
        public string AimedCut { get; private set; }
        public float HoldProgress { get; private set; }
        public bool IsHolding => m_HeldSocket != null;
        /// <summary>The panel being held (the comic sheet draws the progress on it), or null.</summary>
        public string HeldSocket => m_HeldSocket;
        public event Action<string, string> CutDone;

        Camera m_Camera;
        InteractionController m_Interaction;
        string m_HeldSocket;
        float m_Elapsed;

        void Awake()
        {
            m_Camera = GetComponentInChildren<Camera>();
            m_Interaction = GetComponent<InteractionController>();
        }

        void Start()
        {
            if (Graph == null) Graph = FindAnyObjectByType<RoomGraphManager>();
            if (FeedbackAudio == null) FeedbackAudio = FindAnyObjectByType<SpatialFeedbackAudio>();
        }

        public void RefreshAim(bool available)
        {
            AimedCut = null;
            if (!available || !isActiveAndEnabled || Graph == null || Graph.Graph == null || m_Camera == null) return;
            RoomShell room = Graph.FindRoomContaining(transform.position, 0.6f);
            AimedCut = SocketAim.FindAimed(m_Camera, room,
                id => Graph.Graph.Socket(id).Kind == SocketKind.Cut && !Graph.Graph.IsCut(id), MaxDistance);
            if (AimedCut == null || m_Interaction == null) return;
            // Probe now: a cached target from last Update is too late for the first frame of a press.
            m_Interaction.RefreshTarget();
            if (m_Interaction.CurrentTarget != null && SocketAim.Intersects(m_Camera.transform.position,
                    m_Camera.transform.forward, Graph.FrameOf(AimedCut), MaxDistance, out float distance)
                && m_Interaction.TargetDistance < distance) AimedCut = null;
        }

        public void Tick(bool pressed, bool held)
        {
            if (!held || AimedCut == null || (IsHolding && m_HeldSocket != AimedCut))
            {
                CancelHold();
                return;
            }
            if (!IsHolding)
            {
                if (!pressed) return; // a cancelled hold needs a new press
                m_HeldSocket = AimedCut;
                m_Elapsed = 0f;
            }
            m_Elapsed += Time.deltaTime;
            HoldProgress = Mathf.Clamp01(m_Elapsed / HoldSeconds);
            if (m_Elapsed < HoldSeconds) return;
            string a = m_HeldSocket, b = Graph.Graph.CutPartnerOf(a);
            CancelHold();
            if (Graph.Graph.Cut(a) != CutRejection.None) return;
            AimedCut = null;
            FeedbackAudio?.PlayCut();
            CutDone?.Invoke(a, b);
        }

        public void CancelHold()
        {
            m_HeldSocket = null;
            m_Elapsed = HoldProgress = 0f;
        }

        void OnDisable() { CancelHold(); AimedCut = null; }
    }
}
