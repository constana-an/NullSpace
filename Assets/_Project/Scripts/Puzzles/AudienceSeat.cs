using System;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 side quest N3 (C7_SideQuests_Plan): seat 13 in the stalls. Ticket 13 set in the seat's clip by the player's own
    /// hand sits them down; while the ticket is there the seat can be taken again (this object's collider). The view eases
    /// to the seat and rests on the closed house curtain, the house goes dark, and the picture comes up from the
    /// audience's side of the real stage: whatever the prompt book, the flies and the follow spots hold right now.
    /// The stalls have no opening onto the stage (the pit lies between), hence the dark instead of a straight look.
    ///
    ///  - Only the view camera moves, after <see cref="PlayerViewMotion"/> and before room culling, which follows the
    ///    camera's room. The body stays where it stands; no puzzle state is written.
    ///  - Input is held (<see cref="PlayerInputController.Hold"/>): pause, Undo and Reset still work. A fresh move input
    ///    (or jump / interact) leaves through a short dark.
    ///  - Anything that takes the play state away (Reset, Undo, an act start, completion, this object going away) gives
    ///    the camera and the input back at once.
    ///  - Reduced motion: no camera travel, one short dark straight to the stage view.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class AudienceSeat : MonoBehaviour, IInteractable
    {
        public enum View { None, ToSeat, House, GoingDark, Stage, Leaving }

        public const float TravelSeconds = 1.3f, HouseSeconds = 1.1f, DarkSeconds = 0.45f, RiseSeconds = 0.9f, LeaveSeconds = 0.22f;
        const string HoldReason = "audience_seat";
        const float MoveOn = 0.5f, MoveOff = 0.2f;

        /// <summary>A short HUD line (a UiText key).</summary>
        public static event Action<string> Notice;

        [SerializeField] string slotId, itemId;
        [SerializeField] Transform seatEye, stageEye;

        PlayerInputController m_Input;
        PlayerMotor m_Motor;
        PuzzleDirector m_Puzzle;
        MembraneThroughView m_Films;
        Transform m_Camera;
        Vector3 m_FromPosition, m_HomePosition;
        Quaternion m_FromRotation, m_HomeRotation;
        float m_Time;
        int m_SatFrame;
        bool m_HadTicket, m_MoveReleased, m_AtStage;

        public View Phase { get; private set; }
        public Transform SeatEye => seatEye;
        public Transform StageEye => stageEye;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string slot, string item, Transform seat, Transform stage)
        {
            slotId = slot;
            itemId = item;
            seatEye = seat;
            stageEye = stage;
        }

        void Start()
        {
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Input = FindAnyObjectByType<PlayerInputController>(FindObjectsInactive.Include);
            if (m_Input != null) m_Motor = m_Input.GetComponent<PlayerMotor>();
            m_Films = FindAnyObjectByType<MembraneThroughView>();
        }

        bool Playing => m_Puzzle != null && m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending
                        && m_Motor != null && !m_Motor.InStasis;

        bool HasTicket
        {
            get
            {
                CarrySystem carry = CarrySystem.Find();
                return carry != null && carry.ItemIn(slotId) == itemId;
            }
        }

        public string Verb => UiText.Get("verb.sit");
        public bool CanInteract => Phase == View.None && Playing && HasTicket && !CarrySystem.Find().Holding;
        public void Interact()
        {
            if (CanInteract) Sit();
        }

        void Sit()
        {
            PlayerCamera eye = m_Motor.GetComponentInChildren<PlayerCamera>();
            if (eye == null || eye.ViewCamera == null) return;
            m_Camera = eye.ViewCamera.transform;
            m_HomePosition = m_Camera.localPosition;
            m_HomeRotation = m_Camera.localRotation;
            m_FromPosition = m_Camera.position;
            m_FromRotation = m_Camera.rotation;
            m_Motor.ClearInput();
            m_Input.Hold(HoldReason);
            m_MoveReleased = false;
            m_AtStage = false;
            m_Time = 0f;
            m_SatFrame = Time.frameCount;
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion) GoDark();
            else Phase = View.ToSeat;
            Debug.Log($"[Playtest] audience_seat sit act={ActDirector.CurrentActId}");
        }

        void GoDark()
        {
            Phase = View.GoingDark;
            if (m_Films != null) m_Films.ViewRoom = stageEye.GetComponentInParent<RoomShell>(); // the stage's doors need their views
            bool reduced = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            m_Puzzle.FadeThrough(reduced ? LeaveSeconds : DarkSeconds, reduced ? LeaveSeconds : RiseSeconds);
        }

        void Leave()
        {
            Phase = View.Leaving;
            m_Puzzle.FadeThrough(LeaveSeconds, LeaveSeconds);
        }

        /// <summary>Camera and input back to the player, now.</summary>
        void Release()
        {
            if (Phase == View.None) return;
            Phase = View.None;
            if (m_Camera != null) m_Camera.SetLocalPositionAndRotation(m_HomePosition, m_HomeRotation);
            if (m_Films != null) m_Films.ViewRoom = null;
            if (m_Input != null) m_Input.Release(HoldReason);
            Debug.Log("[Playtest] audience_seat leave");
        }

        void OnDisable() => Release();

        void LateUpdate()
        {
            if (!Playing)
            {
                Release();
                m_HadTicket = false; // an act start, Undo or Reset may lay the ticket in the clip: nobody sat down
                return;
            }
            if (Phase == View.None)
            {
                CarrySystem carry = CarrySystem.Find();
                bool placed = m_HadTicket && HasTicket;
                m_HadTicket = carry != null && carry.Held == itemId;
                if (placed) Sit();
                if (Phase == View.None) return;
            }
            else if (!GamePause.IsPaused) Advance();
            if (Phase != View.None) Drive();
        }

        void Advance()
        {
            if (m_SatFrame == Time.frameCount) return; // the press that sat down is not the press that leaves
            m_Time += Time.deltaTime;
            bool move = m_Input.RawMove.magnitude > MoveOn;
            if (m_Input.RawMove.magnitude < MoveOff) m_MoveReleased = true; // the keys held while sitting down do not count
            bool leave = (move && m_MoveReleased) || m_Input.CinematicSkipPressed;
            switch (Phase)
            {
                case View.ToSeat:
                case View.House:
                    if (leave) { Leave(); break; }
                    if (Phase == View.ToSeat && m_Time >= TravelSeconds) Phase = View.House;
                    if (m_Time >= TravelSeconds + HouseSeconds) GoDark();
                    break;
                case View.GoingDark:
                    if (m_Puzzle.FadingOut) break;
                    m_AtStage = true; // black: the cut
                    Phase = View.Stage;
                    Notice?.Invoke("c7.seat.leave");
                    break;
                case View.Stage:
                    if (leave && !m_Puzzle.FadingOut) Leave();
                    break;
                case View.Leaving:
                    if (!m_Puzzle.FadingOut) Release();
                    break;
            }
        }

        void Drive()
        {
            if (m_Camera == null) return;
            if (m_AtStage) m_Camera.SetPositionAndRotation(stageEye.position, stageEye.rotation);
            else
            {
                bool still = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
                float t = still ? 0f : Mathf.Clamp01(m_Time / TravelSeconds);
                float e = t * t * t * (t * (t * 6f - 15f) + 10f);
                m_Camera.SetPositionAndRotation(Vector3.Lerp(m_FromPosition, seatEye.position, e),
                    Quaternion.Slerp(m_FromRotation, seatEye.rotation, e));
            }
        }
    }
}
