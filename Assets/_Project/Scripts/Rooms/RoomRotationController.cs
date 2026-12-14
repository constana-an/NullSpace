using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    public enum RotateMode
    {
        Idle,
        /// <summary>Showing ±90° previews; movement frozen, looking allowed.</summary>
        Preview,
        /// <summary>The shell is turning; the player is in Stasis.</summary>
        Rotating
    }

    /// <summary>
    /// The player's ROTATE verb, scheme B (GDD v1.1 §1.5): Idle → Preview → Rotating → Idle.
    ///
    ///  - Entering preview requires the player to be inside a rotatable room, out of doorways and inside the safety
    ///    band, with at least one direction whose target pose is clear. Otherwise the band flashes Signal Red and
    ///    <see cref="Rejected"/> tells the HUD why.
    ///  - Confirm runs a <see cref="RoomRotationTransaction"/>; the player is in Stasis while the shell turns about the
    ///    cell centre, and the player's world pose never changes. The animation follows
    ///    <see cref="ComfortSettings.Rotation"/>: smooth 1.2 s, fast 0.6 s, or reduced motion (fade, cut, fade).
    ///  - If this component is disabled mid-turn, the transaction rolls back to the exact original pose.
    ///  - SYS-12: a movable box the shell's fixtures would land in rejects that direction
    ///    (<see cref="RotationRejection.ObjectBlocked"/>; <see cref="LastBlocker"/> flashes red). Boxes in the room are
    ///    held in phase stasis by the transaction itself while the shell turns, and released on commit or rollback.
    ///
    /// Input arrives from PlayerInputController; this class never reads devices.
    /// </summary>
    [DefaultExecutionOrder(-50)] // after input (−100), before the motor (0): stasis changes apply this frame
    public class RoomRotationController : MonoBehaviour
    {
        const float BandFlashHz = 6f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] PlayerMotor player;
        [SerializeField] RoomRotationPreview preview;
        [SerializeField] RoomRotationAudio rotationAudio;
        [Tooltip("GDD v1.1 §1.5 default.")]
        [SerializeField, Min(0.1f)] float smoothDuration = 1.2f;
        [SerializeField, Min(0.1f)] float fastDuration = 0.6f;
        [Tooltip("Reduced motion: fade out, cut, fade in — each this long.")]
        [SerializeField, Min(0.05f)] float fadeDuration = 0.25f;
        [SerializeField, Min(0.1f)] float bandFlashDuration = 0.9f;

        public PlayerMotor Player { get => player; set => player = value; }
        public RoomRotationPreview Preview { get => preview; set => preview = value; }
        public RoomRotationAudio RotationAudio { get => rotationAudio; set => rotationAudio = value; }

        public RotateMode Mode { get; private set; }
        /// <summary>Room being previewed or rotated.</summary>
        public RoomShell Room { get; private set; }
        /// <summary>Selected direction, +1 or −1.</summary>
        public int Direction { get; private set; } = 1;
        public RotationAxis SelectedAxis { get; private set; }
        public RotationRejection LastRejection { get; private set; }
        /// <summary>SYS-12: the passenger (movable box) behind the last <see cref="RotationRejection.ObjectBlocked"/>, else null.</summary>
        public IRotationPassenger LastBlocker { get; private set; }
        /// <summary>0 = clear, 1 = black (reduced-motion cut). The HUD draws it.</summary>
        public float FadeAlpha { get; private set; }
        /// <summary>Comfort mode of the running (or last) rotation.</summary>
        public RotationComfort ActiveComfort { get; private set; }
        public int CompletedRotations { get; private set; }

        public event Action<RotateMode> ModeChanged;
        public event Action<RotationRejection> Rejected;
        public event Action<RoomShell> RotationCompleted;
        public event Action<RotationAxis> AxisChanged;

        readonly List<RoomShell> m_Rooms = new List<RoomShell>();
        readonly RotationOccupant[] m_Occupants = new RotationOccupant[1];
        RoomRotationTransaction m_Transaction;
        bool m_AllowPlus, m_AllowMinus;
        RotationRejection m_RejectPlus, m_RejectMinus;
        IRotationPassenger m_BlockerPlus, m_BlockerMinus;
        float m_Elapsed;
        bool m_CutDone;

        RoomShell m_FlashRoom;
        Renderer[] m_FlashRenderers;
        float m_FlashUntil;
        MaterialPropertyBlock m_FlashBlock;

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            m_Rooms.AddRange(FindObjectsByType<RoomShell>(FindObjectsSortMode.None));
            if (preview != null) preview.Prewarm(m_Rooms); // Issues #23: line pool built at load, not on the first Q
        }

        void OnDisable()
        {
            if (m_Transaction != null && m_Transaction.IsOpen) m_Transaction.Rollback();
            m_Transaction = null;
            if (player != null) player.ExitStasis();
            if (preview != null) preview.Hide();
            if (rotationAudio != null) rotationAudio.Stop();
            FadeAlpha = 0f;
            StopFlash();
            if (Mode != RotateMode.Idle) SetMode(RotateMode.Idle);
        }

        /// <summary>The current player as a rotation occupant.</summary>
        public RotationOccupant PlayerOccupant()
        {
            PlayerTuning tuning = player.Tuning;
            // Ch6 §2.5: sliding on ice is refused (PlayerSliding), checked on Q as well as on confirm.
            return new RotationOccupant(player.transform.position, player.Up, tuning.height, tuning.radius, tuning.eyeHeight,
                player.OnIce ? player.HorizontalSpeed : 0f);
        }

        /// <summary>Rotatable room the player is in, or null.</summary>
        public RoomShell FindPlayerRoom()
        {
            Vector3 center = player.transform.position;
            foreach (RoomShell room in m_Rooms)
                if (room != null && room.IsRotatable && room.Contains(center)) return room;
            return null;
        }

        /// <summary>Q: Idle → Preview, Preview → Idle.</summary>
        public void ToggleMode()
        {
            if (Mode == RotateMode.Idle) TryEnterPreview();
            else if (Mode == RotateMode.Preview) Cancel();
        }

        public bool TryEnterPreview()
        {
            if (Mode != RotateMode.Idle || player == null) return false;
            RoomShell room = FindPlayerRoom();
            if (room == null)
            {
                Reject(RotationRejection.NotRotatable, null, null);
                return false;
            }

            SelectedAxis = room.Axes[0];
            CheckDirections(room);
            if (!m_AllowPlus && !m_AllowMinus)
            {
                Reject(m_RejectPlus, room, m_BlockerPlus);
                return false;
            }

            Room = room;
            Direction = m_AllowPlus ? 1 : -1;
            LastRejection = RotationRejection.None;
            LastBlocker = null;
            StopFlash();
            AxisChanged?.Invoke(SelectedAxis);
            SetMode(RotateMode.Preview);
            RefreshPreview();
            return true;
        }

        void CheckDirections(RoomShell room)
        {
            m_Occupants[0] = PlayerOccupant();
            m_RejectPlus = RoomRotationTransaction.Check(room, SelectedAxis, +1, m_Occupants, out m_BlockerPlus);
            m_RejectMinus = RoomRotationTransaction.Check(room, SelectedAxis, -1, m_Occupants, out m_BlockerMinus);
            m_AllowPlus = m_RejectPlus == RotationRejection.None;
            m_AllowMinus = m_RejectMinus == RotationRejection.None;
        }

        /// <summary>V / D-pad down in preview. Axes are fixed in the world, regardless of the shell's pose.</summary>
        public void CycleAxis()
        {
            if (Mode != RotateMode.Preview || Room.Axes.Count < 2) return;
            SelectedAxis = SelectedAxis == Room.Axes[0] ? Room.Axes[1] : Room.Axes[0];
            CheckDirections(Room);
            if (Direction > 0 ? !m_AllowPlus && m_AllowMinus : !m_AllowMinus && m_AllowPlus)
                Direction = -Direction;
            LastRejection = RotationRejection.None;
            LastBlocker = null;
            StopFlash();
            AxisChanged?.Invoke(SelectedAxis);
            RefreshPreview();
            if (!m_AllowPlus && !m_AllowMinus) Reject(m_RejectPlus, Room, m_BlockerPlus);
        }

        /// <summary>Scroll / A·D: switch to the other direction if its target pose is clear.</summary>
        public void CycleDirection()
        {
            if (Mode != RotateMode.Preview) return;
            int other = -Direction;
            if (other > 0 ? !m_AllowPlus : !m_AllowMinus)
            {
                // The reason found when the preview opened: the player's pose (§1.5.3) or a box (SYS-12).
                RotationRejection reason = other > 0 ? m_RejectPlus : m_RejectMinus;
                if (reason == RotationRejection.None) reason = RotationRejection.TargetPoseBlocked;
                Reject(reason, Room, other > 0 ? m_BlockerPlus : m_BlockerMinus);
                return;
            }
            Direction = other;
            RefreshPreview();
        }

        public void SelectDirection(int direction)
        {
            if (Mode == RotateMode.Preview && Math.Sign(direction) != Direction) CycleDirection();
        }

        /// <summary>R / left click in preview: validate again and start the turn.</summary>
        public bool Confirm()
        {
            if (Mode != RotateMode.Preview) return false;
            m_Occupants[0] = PlayerOccupant();
            var transaction = RoomRotationTransaction.Begin(Room, SelectedAxis, Direction, m_Occupants);
            if (transaction.State != RotationTransactionState.Validated)
            {
                Reject(transaction.Rejection, Room, transaction.BlockingPassenger);
                return false;
            }

            // The transaction already put this room's passengers (boxes) in phase stasis (SYS-12).
            m_Transaction = transaction;
            preview.Hide();
            player.EnterStasis();
            ActiveComfort = ComfortSettings.Rotation;
            m_Elapsed = 0f;
            m_CutDone = false;
            // Reduced motion plays just the lock clunk, at the cut.
            if (rotationAudio != null && ActiveComfort != RotationComfort.ReducedMotion)
                rotationAudio.Play(CurrentDuration());
            SetMode(RotateMode.Rotating);
            return true;
        }

        /// <summary>Esc / right click / Q in preview. A turn in progress cannot be cancelled.</summary>
        public void Cancel()
        {
            if (Mode != RotateMode.Preview) return;
            preview.Hide();
            Room = null;
            SetMode(RotateMode.Idle);
        }

        /// <summary>Preview and confirm in one call (tests, scripted sequences).</summary>
        public bool RotateNow(int direction)
        {
            if (!TryEnterPreview()) return false;
            SelectDirection(direction);
            if (Direction != Math.Sign(direction))
            {
                Cancel();
                return false;
            }
            return Confirm();
        }

        void Update()
        {
            UpdateFlash();
            if (Mode != RotateMode.Rotating || m_Transaction == null) return;
            m_Elapsed += Time.deltaTime;

            if (ActiveComfort == RotationComfort.ReducedMotion)
            {
                if (!m_CutDone)
                {
                    FadeAlpha = Mathf.Clamp01(m_Elapsed / fadeDuration);
                    if (m_Elapsed >= fadeDuration)
                    {
                        m_CutDone = true;
                        CommitTurn();
                        if (rotationAudio != null) rotationAudio.Play(0f);
                    }
                }
                else
                {
                    FadeAlpha = 1f - Mathf.Clamp01((m_Elapsed - fadeDuration) / fadeDuration);
                    if (m_Elapsed >= 2f * fadeDuration) Finish();
                }
                return;
            }

            float duration = CurrentDuration();
            m_Transaction.SetProgress(RoomRotationMath.EaseInOut(m_Elapsed / duration));
            if (m_Elapsed >= duration)
            {
                CommitTurn();
                Finish();
            }
        }

        float CurrentDuration() => ActiveComfort == RotationComfort.Fast ? fastDuration : smoothDuration;

        /// <summary>Snap to the exact pose and hand the player back to gravity (§1.5 "结束").</summary>
        void CommitTurn()
        {
            try
            {
                m_Transaction.Commit();
                CompletedRotations++;
            }
            catch (Exception e)
            {
                // Commit already restored the original pose; just make sure the player is released.
                Debug.LogException(e);
            }
            player.ExitStasis();
        }

        void Finish()
        {
            RoomShell room = m_Transaction.Room;
            bool committed = m_Transaction.State == RotationTransactionState.Committed;
            m_Transaction = null;
            FadeAlpha = 0f;
            Room = null;
            SetMode(RotateMode.Idle);
            if (committed) RotationCompleted?.Invoke(room);
        }

        void RefreshPreview()
        {
            if (preview != null)
            {
                preview.SetAxes(Room.Axes, SelectedAxis);
                preview.Show(Room, Direction, m_AllowPlus, m_AllowMinus, PlayerOccupant(), player.transform.forward);
            }
        }

        void SetMode(RotateMode mode)
        {
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        void Reject(RotationRejection rejection, RoomShell room, IRotationPassenger blocker)
        {
            LastRejection = rejection;
            LastBlocker = rejection == RotationRejection.ObjectBlocked ? blocker : null;
            if (room != null) StartFlash(room);
            if (LastBlocker != null && !(LastBlocker is UnityEngine.Object o && o == null))
            {
                try
                {
                    LastBlocker.ShowRotationBlocked();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
            Rejected?.Invoke(rejection);
        }

        // §1.5 rejection feedback: the safety band paint flashes Signal Red.
        void StartFlash(RoomShell room)
        {
            StopFlash();
            Transform band = room.transform.Find($"{GreyboxRoomBuilder.GeometryName}/{GreyboxRoomBuilder.SafetyBandName}");
            if (band == null) return;
            m_FlashRoom = room;
            m_FlashRenderers = band.GetComponentsInChildren<Renderer>();
            m_FlashUntil = Time.time + bandFlashDuration;
            m_FlashBlock ??= new MaterialPropertyBlock();
        }

        void UpdateFlash()
        {
            if (m_FlashRenderers == null) return;
            if (Time.time >= m_FlashUntil || m_FlashRoom == null)
            {
                StopFlash();
                return;
            }
            bool on = Mathf.Repeat((m_FlashUntil - Time.time) * BandFlashHz, 1f) > 0.35f;
            m_FlashBlock.Clear();
            if (on) m_FlashBlock.SetColor(BaseColorId, NullSpacePalette.SignalRed);
            foreach (Renderer r in m_FlashRenderers)
                if (r != null) r.SetPropertyBlock(on ? m_FlashBlock : null);
        }

        void StopFlash()
        {
            if (m_FlashRenderers != null)
                foreach (Renderer r in m_FlashRenderers)
                    if (r != null) r.SetPropertyBlock(null);
            m_FlashRenderers = null;
            m_FlashRoom = null;
        }

        /// <summary>Is the band currently flashing (for tests)?</summary>
        public bool IsBandFlashing => m_FlashRenderers != null;
    }
}
