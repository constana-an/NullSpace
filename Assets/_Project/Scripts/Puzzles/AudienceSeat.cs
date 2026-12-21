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
    /// to the seat's eye (seated height, the rows ahead and the proscenium in frame), the house goes dark, and when it
    /// comes up the proscenium shows the real stage from that same seat (<see cref="AudienceSeatView"/>), behind a house
    /// curtain that goes up: whatever the prompt book, the flies and the follow spots hold right now. The stalls have no
    /// opening onto the stage (the pit and three walls lie between), hence the dark at the cut (playtest review
    /// 2026-12-21: before, the picture after the dark was taken standing on the stage's edge).
    ///
    ///  - Only the view camera moves, after <see cref="PlayerViewMotion"/> and before room culling, which follows the
    ///    camera's room. The body stays where it stands; no puzzle state is written.
    ///  - Input is held (<see cref="PlayerInputController.Hold"/>): pause, Undo and Reset still work. A fresh move input
    ///    (or jump / interact) leaves through a short dark.
    ///  - Anything that takes the play state away (Reset, Undo, an act start, completion, this object going away) gives
    ///    the camera and the input back at once.
    ///  - Reduced motion: no camera travel, one short dark straight to the stage view, the curtain already up.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class AudienceSeat : MonoBehaviour, IInteractable
    {
        public enum View { None, ToSeat, House, GoingDark, Stage, Leaving }

        public const float TravelSeconds = 1.3f, HouseSeconds = 1.1f, DarkSeconds = 0.45f, RiseSeconds = 0.9f, LeaveSeconds = 0.22f;
        /// <summary>After the picture is up: a beat on the closed curtain, then its travel into the flies.</summary>
        public const float CurtainWait = 0.5f, CurtainSeconds = 2.6f;
        /// <summary>The seated look's vertical field of view: the stage reads at 12 m, the rows ahead stay in the frame.
        /// <see cref="PlayerCamera"/> sets the player's own again every frame once the view is given back.</summary>
        public const float SeatFieldOfView = 50f;
        const string HoldReason = "audience_seat";
        const float MoveOn = 0.5f, MoveOff = 0.2f;

        /// <summary>A short HUD line (a UiText key).</summary>
        public static event Action<string> Notice;

        [SerializeField] string slotId, itemId;
        [SerializeField] Transform seatEye, stageEye;
        [SerializeField] AudienceSeatView stageView;
        [SerializeField] string stageRoom;

        PlayerInputController m_Input;
        RoomVisibility m_Cull;
        float m_StageTime, m_HomeFov;
        Camera m_View;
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
        public AudienceSeatView StageView => stageView;

        /// <summary>Called by the level generator (edit mode).</summary>
        public void Configure(string slot, string item, Transform seat, Transform stage, AudienceSeatView view, string viewRoom)
        {
            slotId = slot;
            itemId = item;
            seatEye = seat;
            stageEye = stage;
            stageView = view;
            stageRoom = viewRoom;
        }

        void Start()
        {
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Input = FindAnyObjectByType<PlayerInputController>(FindObjectsInactive.Include);
            if (m_Input != null) m_Motor = m_Input.GetComponent<PlayerMotor>();
            m_Films = FindAnyObjectByType<MembraneThroughView>();
            m_Cull = FindAnyObjectByType<RoomVisibility>();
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
            m_View = eye.ViewCamera;
            m_HomeFov = m_View.fieldOfView;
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
            if (m_Films != null) m_Films.ViewRoom = StageRoom; // the stage's doors need their views
            bool reduced = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
            m_Puzzle.FadeThrough(reduced ? LeaveSeconds : DarkSeconds, reduced ? LeaveSeconds : RiseSeconds);
        }

        RoomShell StageRoom
        {
            get
            {
                if (!string.IsNullOrEmpty(stageRoom))
                    foreach (RoomShell shell in FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
                        if (shell.RoomId == stageRoom) return shell;
                return stageEye.GetComponentInParent<RoomShell>();
            }
        }

        /// <summary>In the black: the stage comes up through the proscenium, the curtain down (up at once with reduced motion).</summary>
        void CutToStage()
        {
            m_StageTime = 0f;
            RoomShell stage = StageRoom;
            if (m_Cull != null && stage != null) m_Cull.ViewRoom = stage.RoomId;
            if (stageView == null || m_Camera == null) return;
            stageView.Show(m_Camera.GetComponent<Camera>());
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion) stageView.SetRise(1f);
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
            if (m_View != null) m_View.fieldOfView = m_HomeFov;
            if (m_Films != null) m_Films.ViewRoom = null;
            if (m_Cull != null) m_Cull.ViewRoom = null;
            if (stageView != null) stageView.Hide();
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
                    CutToStage();
                    Notice?.Invoke("c7.seat.leave");
                    break;
                case View.Stage:
                    m_StageTime += Time.deltaTime;
                    if (stageView != null && ComfortSettings.Rotation != RotationComfort.ReducedMotion)
                        stageView.SetRise((m_StageTime - CurtainWait) / CurtainSeconds);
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
            if (m_AtStage)
            {
                m_Camera.SetPositionAndRotation(stageEye.position, stageEye.rotation);
                if (m_View != null) m_View.fieldOfView = SeatFieldOfView;
            }
            else
            {
                bool still = ComfortSettings.Rotation == RotationComfort.ReducedMotion;
                float t = still ? 0f : Mathf.Clamp01(m_Time / TravelSeconds);
                float e = t * t * t * (t * (t * 6f - 15f) + 10f);
                m_Camera.SetPositionAndRotation(Vector3.Lerp(m_FromPosition, seatEye.position, e),
                    Quaternion.Slerp(m_FromRotation, seatEye.rotation, e));
                if (m_View != null) m_View.fieldOfView = Mathf.Lerp(m_HomeFov, SeatFieldOfView, e);
            }
        }
    }
}
