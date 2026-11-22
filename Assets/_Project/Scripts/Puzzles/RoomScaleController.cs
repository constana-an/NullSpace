using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    public enum RoomScaleMode
    {
        Idle,
        /// <summary>Showing the target size; movement frozen, looking allowed; A/D or the wheel choose the level.</summary>
        Preview,
        /// <summary>The room is changing size; the player and its boxes are in stasis.</summary>
        Scaling
    }

    /// <summary>
    /// The player's SCALE verb (Ch5 §1.1 / §1.3 / §5): Idle → Preview → Scaling → Idle, the same shape as ROTATE.
    ///
    ///  - Entering preview requires a scalable room around the player with at least one other level whose target is
    ///    clear (<see cref="RoomScaleTransaction.Check"/>); otherwise <see cref="Rejected"/> tells the HUD why and the
    ///    blocking box flashes.
    ///  - Cycle (A/D, wheel, D-pad) moves to the next / previous level; a blocked one is refused with its reason.
    ///  - Confirm runs a <see cref="RoomScaleTransaction"/>: smooth 1.0 s / fast 0.5 s (geometric factor + smoothstep)
    ///    or reduced motion (fade, cut, fade) following <see cref="ComfortSettings.Rotation"/> (§1.1.8).
    ///  - Disabled mid-change: the transaction rolls back to the exact start state.
    ///
    /// Input arrives from <see cref="PlayerInputController"/>; this class never reads devices.
    /// </summary>
    [DefaultExecutionOrder(-50)] // after input (−100), before the motor (0): stasis changes apply this frame
    public class RoomScaleController : MonoBehaviour
    {
        public const string ObjectName = "RoomScale";

        [SerializeField] PlayerMotor player;
        [SerializeField] RoomScalePreview preview;
        [SerializeField] RoomScaleAudio scaleAudio;
        [SerializeField, Min(0.1f)] float smoothDuration = 1.0f;
        [SerializeField, Min(0.1f)] float fastDuration = 0.5f;
        [Tooltip("Reduced motion: fade out, cut, fade in — each this long.")]
        [SerializeField, Min(0.05f)] float fadeDuration = 0.25f;

        public PlayerMotor Player { get => player; set => player = value; }
        public RoomScalePreview Preview { get => preview; set => preview = value; }
        public RoomScaleAudio ScaleAudio { get => scaleAudio; set => scaleAudio = value; }
        public float SmoothDuration => smoothDuration;
        public float FastDuration => fastDuration;
        public float FadeDuration => fadeDuration;

        public RoomScaleMode Mode { get; private set; }
        /// <summary>Room being previewed or scaled.</summary>
        public RoomShell Room { get; private set; }
        /// <summary>Selected target level (preview) or the level being scaled to.</summary>
        public ScaleLevel Target { get; private set; }
        public ScaleRejection LastRejection { get; private set; }
        /// <summary>The box behind the last box rejection, else null.</summary>
        public IScalePassenger LastBlocker { get; private set; }
        /// <summary>The room of the last rejection (the player's scalable room, if any).</summary>
        public RoomShell LastRejectedRoom { get; private set; }
        /// <summary>0 = clear, 1 = black (reduced-motion cut). The HUD draws it.</summary>
        public float FadeAlpha { get; private set; }
        public RotationComfort ActiveComfort { get; private set; }
        public int CompletedScales { get; private set; }
        /// <summary>The running (or last) transaction.</summary>
        public RoomScaleTransaction Transaction => m_Transaction;

        public event Action<RoomScaleMode> ModeChanged;
        public event Action<ScaleRejection> Rejected;
        /// <summary>A scale committed: room, from, to.</summary>
        public event Action<RoomShell, ScaleLevel, ScaleLevel> ScaleCompleted;

        readonly List<RoomShell> m_Rooms = new List<RoomShell>();
        readonly List<ScaleLevel> m_Options = new List<ScaleLevel>();
        readonly Dictionary<ScaleLevel, ScaleRejection> m_Checks = new Dictionary<ScaleLevel, ScaleRejection>();
        readonly Dictionary<ScaleLevel, IScalePassenger> m_Blockers = new Dictionary<ScaleLevel, IScalePassenger>();
        RoomScaleTransaction m_Transaction;
        float m_Elapsed;
        bool m_CutDone;

        /// <summary>Levels the preview offers (the room's levels except its current one), smallest first.</summary>
        public IReadOnlyList<ScaleLevel> Options => m_Options;

        /// <summary>Does the open preview allow <paramref name="level"/>? (None = yes.)</summary>
        public ScaleRejection CheckOf(ScaleLevel level) =>
            m_Checks.TryGetValue(level, out ScaleRejection r) ? r : ScaleRejection.LevelNotAllowed;

        public static RoomScaleController Find() => FindAnyObjectByType<RoomScaleController>();

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerMotor>();
            m_Rooms.AddRange(FindObjectsByType<RoomShell>(FindObjectsSortMode.None));
        }

        void OnDisable()
        {
            if (m_Transaction != null && m_Transaction.IsOpen) m_Transaction.Rollback();
            m_Transaction = null;
            if (preview != null) preview.Hide();
            if (scaleAudio != null) scaleAudio.Stop();
            FadeAlpha = 0f;
            Room = null;
            if (Mode != RoomScaleMode.Idle) SetMode(RoomScaleMode.Idle);
        }

        /// <summary>The scalable room around the player (capsule centre), or null.</summary>
        public RoomShell FindPlayerRoom()
        {
            if (player == null) return null;
            Vector3 center = player.transform.position;
            foreach (RoomShell room in m_Rooms)
                if (room != null && room.IsScalable && room.Contains(center)) return room;
            return null;
        }

        /// <summary>X: Idle → Preview, Preview → Idle.</summary>
        public void ToggleMode()
        {
            if (Mode == RoomScaleMode.Idle) TryEnterPreview();
            else if (Mode == RoomScaleMode.Preview) Cancel();
        }

        public bool TryEnterPreview()
        {
            if (Mode != RoomScaleMode.Idle || player == null) return false;
            RoomShell room = FindPlayerRoom();
            if (room == null)
            {
                Reject(ScaleRejection.NotInRoom, null, null);
                return false;
            }
            CheckLevels(room);
            ScaleLevel? first = null;
            // Default: the next smaller level if it is clear, else the next larger one (§5: then A/D choose).
            for (int i = m_Options.Count - 1; i >= 0; i--)
                if (m_Options[i] < room.CurrentScale && m_Checks[m_Options[i]] == ScaleRejection.None) { first = m_Options[i]; break; }
            if (first == null)
                foreach (ScaleLevel level in m_Options)
                    if (m_Checks[level] == ScaleRejection.None) { first = level; break; }
            if (first == null)
            {
                ScaleLevel worst = m_Options.Count > 0 ? m_Options[0] : room.CurrentScale;
                for (int i = m_Options.Count - 1; i >= 0; i--)
                    if (m_Options[i] < room.CurrentScale) { worst = m_Options[i]; break; }
                Reject(m_Options.Count > 0 ? m_Checks[worst] : ScaleRejection.LevelNotAllowed, room,
                    m_Blockers.TryGetValue(worst, out IScalePassenger b) ? b : null);
                return false;
            }

            Room = room;
            Target = first.Value;
            LastRejection = ScaleRejection.None;
            LastBlocker = null;
            SetMode(RoomScaleMode.Preview);
            RefreshPreview();
            return true;
        }

        void CheckLevels(RoomShell room)
        {
            m_Options.Clear();
            m_Checks.Clear();
            m_Blockers.Clear();
            foreach (ScaleLevel level in room.ScaleLevels)
            {
                if (level == room.CurrentScale) continue;
                m_Options.Add(level);
                m_Checks[level] = RoomScaleTransaction.Check(room, level, player, out IScalePassenger blocker);
                m_Blockers[level] = blocker;
            }
        }

        /// <summary>A/D, wheel, D-pad: +1 = next larger level, −1 = next smaller (wrapping). A blocked level is refused.</summary>
        public void Cycle(int step)
        {
            if (Mode != RoomScaleMode.Preview || m_Options.Count < 2 || step == 0) return;
            int index = m_Options.IndexOf(Target);
            int next = ((index + Math.Sign(step)) % m_Options.Count + m_Options.Count) % m_Options.Count;
            ScaleLevel level = m_Options[next];
            if (m_Checks[level] != ScaleRejection.None)
            {
                Reject(m_Checks[level], Room, m_Blockers[level]);
                return;
            }
            Target = level;
            LastRejection = ScaleRejection.None;
            RefreshPreview();
        }

        /// <summary>Selects <paramref name="level"/> in the open preview if it is offered and clear (tests, scripts).</summary>
        public bool SelectLevel(ScaleLevel level)
        {
            if (Mode != RoomScaleMode.Preview || !m_Options.Contains(level)) return false;
            if (m_Checks[level] != ScaleRejection.None)
            {
                Reject(m_Checks[level], Room, m_Blockers[level]);
                return false;
            }
            Target = level;
            RefreshPreview();
            return true;
        }

        /// <summary>R / left click in preview: validate again and start the change.</summary>
        public bool Confirm()
        {
            if (Mode != RoomScaleMode.Preview) return false;
            var transaction = RoomScaleTransaction.Begin(Room, Target, player);
            if (transaction.State != ScaleTransactionState.Validated)
            {
                Reject(transaction.Rejection, Room, transaction.BlockingPassenger);
                return false;
            }
            m_Transaction = transaction;
            if (preview != null) preview.Hide();
            ActiveComfort = ComfortSettings.Rotation;
            m_Elapsed = 0f;
            m_CutDone = false;
            if (scaleAudio != null && ActiveComfort != RotationComfort.ReducedMotion)
                scaleAudio.Play(CurrentDuration(), transaction.Ratio > 1f);
            SetMode(RoomScaleMode.Scaling);
            return true;
        }

        /// <summary>Esc / right click / X in preview. A change in progress cannot be cancelled.</summary>
        public void Cancel()
        {
            if (Mode != RoomScaleMode.Preview) return;
            if (preview != null) preview.Hide();
            Room = null;
            SetMode(RoomScaleMode.Idle);
        }

        /// <summary>Preview, select and confirm in one call (tests, scripted sequences).</summary>
        public bool ScaleNow(ScaleLevel level)
        {
            if (!TryEnterPreview()) return false;
            if (Target != level && !SelectLevel(level))
            {
                Cancel();
                return false;
            }
            return Confirm();
        }

        void Update()
        {
            if (Mode != RoomScaleMode.Scaling || m_Transaction == null) return;
            m_Elapsed += Time.deltaTime;

            if (ActiveComfort == RotationComfort.ReducedMotion)
            {
                if (!m_CutDone)
                {
                    FadeAlpha = Mathf.Clamp01(m_Elapsed / fadeDuration);
                    if (m_Elapsed >= fadeDuration)
                    {
                        m_CutDone = true;
                        CommitChange();
                        if (scaleAudio != null) scaleAudio.Play(0f, m_Transaction.Ratio > 1f);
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
            float t = m_Elapsed / duration;
            m_Transaction.SetProgress(RoomScaleMath.Ease(t));
            if (scaleAudio != null) scaleAudio.SetProgress(Mathf.Clamp01(t));
            if (m_Elapsed >= duration)
            {
                CommitChange();
                Finish();
            }
        }

        float CurrentDuration() => ActiveComfort == RotationComfort.Fast ? fastDuration : smoothDuration;

        void CommitChange()
        {
            try
            {
                m_Transaction.Commit();
                CompletedScales++;
            }
            catch (Exception e)
            {
                Debug.LogException(e); // Commit restored the start state and released the bodies
            }
        }

        void Finish()
        {
            RoomShell room = m_Transaction.Room;
            ScaleLevel from = m_Transaction.From, to = m_Transaction.To;
            bool committed = m_Transaction.State == ScaleTransactionState.Committed;
            FadeAlpha = 0f;
            Room = null;
            SetMode(RoomScaleMode.Idle);
            if (committed) ScaleCompleted?.Invoke(room, from, to);
        }

        void RefreshPreview()
        {
            if (preview != null && Room != null) preview.Show(Room, Target, m_Options, m_Checks);
        }

        void SetMode(RoomScaleMode mode)
        {
            Mode = mode;
            ModeChanged?.Invoke(mode);
        }

        void Reject(ScaleRejection rejection, RoomShell room, IScalePassenger blocker)
        {
            LastRejection = rejection;
            LastRejectedRoom = room ?? FindPlayerRoom();
            LastBlocker = blocker;
            if (blocker != null && !(blocker is UnityEngine.Object o && o == null))
            {
                try { blocker.ShowScaleBlocked(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            Rejected?.Invoke(rejection);
        }

        /// <summary>The level as the HUD writes it (×0.5 / ×1 / ×2).</summary>
        public static string LevelLabel(ScaleLevel level) =>
            level == ScaleLevel.Half ? "×0.5" : level == ScaleLevel.Double ? "×2" : "×1";
    }
}
