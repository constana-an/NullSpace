using System;
using System.Collections;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Base of the in-build "robot player" runs (GDD 9.5, <c>-autoplay</c>): finds the level's systems, switches device
    /// input off and runs <see cref="Run"/>, which steers the same components a player does (motor move intent, camera
    /// look, the CONNECT / ROTATE controllers). Nothing is teleported or edited behind the systems' backs.
    /// Every step and the verdict go to the log. <see cref="Finished"/> is raised the moment the verdict is known,
    /// because a level that completes moves on to the next scene (SYS-01) and destroys this object.
    /// </summary>
    public abstract class AutoplayRunner : MonoBehaviour
    {
        const float TurnSpeed = 360f;

        /// <summary>Set when the run finishes: true = every step passed.</summary>
        public bool? Passed { get; protected set; }
        public string FailReason { get; protected set; }
        /// <summary>Quit the application when done (single-level runs in a build); tests leave it off.</summary>
        public bool QuitWhenDone { get; set; }
        public abstract string LevelId { get; }
        /// <summary>Real-time guard of <see cref="AutoplaySession"/> for this run (big one-level chapters take longer).</summary>
        public virtual float TimeoutSeconds => 150f;
        /// <summary>
        /// Stuck-hint guard (2026-11-14): unless set, the run fails the moment <see cref="StuckDetector"/> reports the
        /// player trapped — a main solution must never look stuck. Fatal-route drivers set it.
        /// </summary>
        public bool AllowStuck { get; set; }
        public float RunSeconds => Time.time - m_Started;

        /// <summary>Raised once with the verdict (before a completed level unloads).</summary>
        public static event Action<AutoplayRunner> Finished;

        protected PlayerMotor m_Motor;
        protected PlayerCamera m_Camera;
        protected RoomGraphManager m_Graph;
        protected ConnectController m_Connect;
        protected RoomRotationController m_Rotation;
        protected DoorTraversalController m_Traversal;
        protected PuzzleDirector m_Puzzle;
        PlayerInputController m_Input;
        float m_Started;
        bool m_Reported;
        bool m_GuardingStuck;

        void OnStuck(StuckDetector detector)
        {
            if (AllowStuck || Passed.HasValue) return;
            Fail("stuck hint fired during the run: " + StuckDetector.LastEpisode);
        }

        IEnumerator Start()
        {
            yield return null; // let every Start run
            m_Motor = FindAnyObjectByType<PlayerMotor>();
            m_Camera = m_Motor.GetComponentInChildren<PlayerCamera>();
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Connect = FindAnyObjectByType<ConnectController>();
            m_Rotation = FindAnyObjectByType<RoomRotationController>();
            m_Traversal = FindAnyObjectByType<DoorTraversalController>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            m_Input = m_Motor.GetComponent<PlayerInputController>();
            if (m_Input != null) m_Input.enabled = false; // the autoplay is the only source of intent
            m_Started = Time.time;
            StuckDetector.StuckBegan += OnStuck;
            m_GuardingStuck = true;
            Debug.Log($"[Autoplay] Starting {LevelId} main-solution run");
            yield return Run();
            if (!Passed.HasValue) Fail("run ended without a verdict");
            Report();
            if (m_Motor != null) m_Motor.MoveInput = Vector2.zero;
            if (m_Input != null && QuitWhenDone) m_Input.enabled = true;
            if (QuitWhenDone)
            {
                yield return NullSpace.Core.GameClock.WaitUnscaled(1f);
                Application.Quit(Passed == true ? 0 : 1);
            }
        }

        protected abstract IEnumerator Run();

        /// <summary>Marks the run passed now (e.g. on reaching the goal, before the next level loads).</summary>
        protected void Pass()
        {
            if (Passed == false) { Report(); return; } // a guard (stuck hint) already failed the run
            Passed = true;
            Report();
        }

        protected void Fail(string reason)
        {
            FailReason = reason;
            Passed = false;
        }

        /// <summary>
        /// Ends the run silently: destroying this object afterwards (test TearDown, scene unload) logs no verdict.
        /// Issue #42: an unreleased test robot used to log "[Autoplay] FAIL … scene unloaded", which the test runner
        /// blamed on the next test. Tests check robot results themselves while the test runs.
        /// </summary>
        public void Abandon()
        {
            m_Reported = true;
            if (!Passed.HasValue) Passed = false;
        }

        void Report()
        {
            if (m_Reported || !Passed.HasValue) return;
            m_Reported = true;
            if (Passed == true) Debug.Log($"[Autoplay] PASS {LevelId} in {RunSeconds:F1}s");
            else Debug.LogError($"[Autoplay] FAIL {LevelId}: {FailReason}");
            Finished?.Invoke(this);
        }

        void OnDestroy()
        {
            if (m_GuardingStuck) StuckDetector.StuckBegan -= OnStuck;
            // Unloaded mid-run (e.g. the level moved on before the verdict): that is a failure, not silence.
            if (!Passed.HasValue)
            {
                Fail("scene unloaded before the run finished");
                Report();
            }
        }

        protected void Step(string text) => Debug.Log($"[Autoplay] {text}  (t={RunSeconds:F1}s)");

        protected bool Check(bool condition, string what)
        {
            if (condition)
            {
                Debug.Log($"[Autoplay]    ok: {what}");
                return true;
            }
            Fail(what);
            return false;
        }

        protected string PlayerRoomId => m_Graph.PlayerRoom != null ? m_Graph.PlayerRoom.RoomId : "(none)";

        protected bool InRoom(string roomId) => PlayerRoomId == roomId;

        protected static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        protected static IEnumerator Until(Func<bool> condition, float timeout)
        {
            float end = Time.time + timeout;
            while (!condition() && Time.time < end) yield return null;
        }

        /// <summary>Turns toward the point and walks there (feet within <paramref name="tolerance"/>, horizontally).</summary>
        protected IEnumerator WalkTo(Vector3 target, float tolerance, float timeout, Func<bool> stop = null)
        {
            float end = Time.time + timeout;
            while (Time.time < end && (stop == null || !stop()))
            {
                Vector3 to = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
                float distance = to.magnitude;
                if (distance < tolerance) break;
                float angle = TurnToward(to);
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? new Vector2(0f, Mathf.Clamp(distance / 0.8f, 0.25f, 1f)) : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.Velocity.magnitude < 0.05f, 1f);
        }

        /// <summary>Walks toward <paramref name="target"/> (beyond a door) until the traversal count reaches <paramref name="count"/>.</summary>
        protected IEnumerator WalkThrough(Vector3 target, int count, float timeout)
        {
            float end = Time.time + timeout;
            while (m_Traversal.TraversalCount < count && Time.time < end)
            {
                if (!m_Traversal.IsTransitioning)
                {
                    float angle = TurnToward(Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up));
                    m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                }
                yield return null;
            }
            // Out of the doorway, then stop.
            float settle = Time.time + 0.6f;
            m_Motor.MoveInput = Vector2.up;
            while (Time.time < settle) yield return null;
            m_Motor.MoveInput = Vector2.zero;
            yield return Wait(0.4f);
        }

        /// <summary>Yaws the body toward a horizontal direction at a mouse-like turn rate; returns the remaining angle.</summary>
        protected float TurnToward(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-6f) return 0f;
            float angle = Vector3.SignedAngle(m_Motor.transform.forward, direction, m_Motor.Up);
            float step = Mathf.Clamp(angle, -TurnSpeed * Time.deltaTime, TurnSpeed * Time.deltaTime);
            m_Camera.AddLookDegrees(new Vector2(step, 0f));
            return angle - step;
        }

        /// <summary>Turns body and pitch so the crosshair sits on <paramref name="point"/>.</summary>
        protected IEnumerator Aim(Vector3 point)
        {
            float end = Time.time + 2f;
            while (Time.time < end)
            {
                Vector3 to = point - m_Camera.transform.position;
                float angle = TurnToward(Vector3.ProjectOnPlane(to, m_Motor.Up));
                if (Mathf.Abs(angle) < 0.5f) break;
                yield return null;
            }
            Vector3 d = point - m_Camera.transform.position;
            float horizontal = Vector3.ProjectOnPlane(d, m_Motor.Up).magnitude;
            float elevation = Mathf.Atan2(Vector3.Dot(d, m_Motor.Up), horizontal) * Mathf.Rad2Deg;
            if (AutoplaySession.OpeningTour && Mathf.Abs(elevation + m_Camera.Pitch) > 10f)
            {
                float from = m_Camera.Pitch;
                for (float t = 0; t < 1f; t += Time.deltaTime / .6f)
                {
                    m_Camera.SetPitch(Mathf.SmoothStep(from, -elevation, t));
                    yield return null;
                }
            }
            m_Camera.SetPitch(-elevation);
            yield return null;
        }

        /// <summary>Looks at <paramref name="socketId"/> until gaze discovery marks it (through a window).</summary>
        protected IEnumerator Discover(string socketId)
        {
            yield return Aim(m_Graph.FrameOf(socketId).Center);
            yield return Until(() => m_Graph.Graph.Socket(socketId).IsDiscovered, 3f);
            m_Camera.SetPitch(0f);
        }

        /// <summary>CONNECT with the crosshair on <paramref name="source"/>, then <paramref name="target"/> from the list.</summary>
        protected IEnumerator ConnectFromAim(string source, string target)
        {
            yield return Aim(m_Graph.FrameOf(source).Center);
            if (!Check(m_Connect.Enter(), "entered CONNECT")) yield break;
            yield return null;
            if (AutoplaySession.OpeningTour) yield return Wait(.75f);
            if (!Check(m_Connect.AimedSocket == source, $"aiming at {source} (got {m_Connect.AimedSocket})")) yield break;
            m_Connect.Confirm();
            if (!Check(m_Connect.SelectTarget(target), $"{target} offered as a target")) yield break;
            if (AutoplaySession.OpeningTour) yield return Wait(1.1f);
            m_Connect.Confirm();
            Check(m_Graph.Graph.PartnerOf(source) == target, $"{source} linked to {target}");
            if (AutoplaySession.OpeningTour) yield return Wait(.85f);
            m_Camera.SetPitch(0f);
        }

        /// <summary>ROTATE in the given direction and wait for the turn to finish.</summary>
        protected IEnumerator Rotate(int direction)
        {
            m_Camera.SetPitch(0f);
            if (AutoplaySession.OpeningTour)
            {
                if (!Check(m_Rotation.TryEnterPreview(), "preview opened")) yield break;
                m_Rotation.SelectDirection(direction);
                yield return Wait(1.6f);
                if (!Check(m_Rotation.Direction == direction && m_Rotation.Confirm(), "preview confirmed")) yield break;
            }
            else if (!Check(m_Rotation.RotateNow(direction), $"rotation {(direction > 0 ? "+90" : "-90")} accepted ({m_Rotation.LastRejection})")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            yield return Wait(0.3f);
        }

        /// <summary>Walks onto the level's goal; passes once the PuzzleDirector registers completion.</summary>
        protected IEnumerator CompleteOnGoal()
        {
            GoalZone goal = m_Puzzle.Goals.Count > 0 ? m_Puzzle.Goals[0] : null;
            if (!Check(goal != null, "level has a goal")) yield break;
            yield return WalkTo(goal.transform.position, 0.3f, 10f, () => m_Puzzle.State != PuzzleState.Playing);
            yield return Until(() => m_Puzzle.State != PuzzleState.Playing, 3f);
            Check(m_Puzzle.State == PuzzleState.Completing || m_Puzzle.IsComplete, "goal reached: level complete");
        }
    }
}
