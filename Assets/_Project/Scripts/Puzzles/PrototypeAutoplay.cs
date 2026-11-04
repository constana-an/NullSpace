using System;
using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Build verification for Prototype_01 (GDD 9.5): <c>-autoplay</c> on the command line plays the main solution
    /// (v1.1 §4.7) in the running player — look at C_01 through the window, A → B, CONNECT B_02 → C_01, ROTATE +90°,
    /// B → C, EXIT pad — then "play again" (Reset Puzzle) and checks the start state is back. Every step and the verdict
    /// go to Player.log; the app quits with exit code 0 (pass) or 1 (fail).
    ///
    /// It steers the same components a player does (motor move intent, camera look, the CONNECT / ROTATE controllers),
    /// with device input switched off. Not a cheat: nothing is teleported or edited behind the systems' backs.
    /// </summary>
    public class PrototypeAutoplay : MonoBehaviour
    {
        public const string Argument = "-autoplay";
        public const string LevelId = "Prototype_01";
        const float TurnSpeed = 360f;

        /// <summary>Set when the run finishes: true = every step passed.</summary>
        public bool? Passed { get; private set; }
        public string FailReason { get; private set; }
        /// <summary>Quit the application when done (builds); tests leave it off.</summary>
        public bool QuitWhenDone { get; set; }

        PlayerMotor m_Motor;
        PlayerCamera m_Camera;
        RoomGraphManager m_Graph;
        ConnectController m_Connect;
        RoomRotationController m_Rotation;
        DoorTraversalController m_Traversal;
        PuzzleDirector m_Puzzle;
        float m_Started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), Argument) < 0) return;
            SceneManager.sceneLoaded += OnSceneLoaded;
            if (SceneManager.GetActiveScene().name == LevelId) Attach();
            else if (string.IsNullOrEmpty(LevelCommandLine.Find(Environment.GetCommandLineArgs())))
                SceneManager.LoadScene(LevelId);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == LevelId && FindAnyObjectByType<PrototypeAutoplay>() == null) Attach();
        }

        static void Attach()
        {
            Debug.Log("[Autoplay] Starting Prototype_01 main-solution run");
            new GameObject("Autoplay").AddComponent<PrototypeAutoplay>().QuitWhenDone = true;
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
            var input = m_Motor.GetComponent<PlayerInputController>();
            if (input != null) input.enabled = false; // the autoplay is the only source of intent
            m_Started = Time.time;
            yield return Run();
            m_Motor.MoveInput = Vector2.zero;
            if (input != null && QuitWhenDone) input.enabled = true;
            if (Passed == true) Debug.Log($"[Autoplay] PASS in {Time.time - m_Started:F1}s");
            else Debug.LogError($"[Autoplay] FAIL: {FailReason}");
            if (QuitWhenDone)
            {
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit(Passed == true ? 0 : 1);
            }
        }

        IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. A: walk to the window and look at C_01");
            yield return WalkTo(new Vector3(1.8f, 0f, -0.8f), 0.3f, 6f);
            yield return Aim(m_Graph.FrameOf("Socket_C_01").Center);
            yield return Until(() => m_Graph.Graph.Socket("Socket_C_01").IsDiscovered, 3f);
            if (!Check(m_Graph.Graph.Socket("Socket_C_01").IsDiscovered, "C_01 discovered through the window")) yield break;

            Step("2. A -> B through A_01");
            yield return WalkThrough(new Vector3(0f, 0f, 8f), 1, 10f);
            if (!Check(m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.RoomId == "Room_B", "arrived in Room_B")) yield break;

            Step("3. B: CONNECT B_02 -> C_01");
            yield return WalkTo(new Vector3(0f, 0f, 20.5f), 0.3f, 8f);
            yield return Aim(m_Graph.FrameOf("Socket_B_02").Center);
            if (!Check(m_Connect.Enter(), "entered CONNECT")) yield break;
            yield return null;
            if (!Check(m_Connect.AimedSocket == "Socket_B_02", $"aiming at B_02 (got {m_Connect.AimedSocket})")) yield break;
            m_Connect.Confirm();
            if (!Check(m_Connect.SelectTarget("Socket_C_01"), "C_01 offered as a target")) yield break;
            m_Connect.Confirm();
            if (!Check(m_Graph.Graph.PartnerOf("Socket_B_02") == "Socket_C_01", "B_02 linked to C_01")) yield break;

            Step("4. B: ROTATE +90 (ceiling rolls north)");
            m_Camera.SetPitch(0f);
            if (!Check(m_Rotation.RotateNow(+1), $"rotation accepted ({m_Rotation.LastRejection})")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            yield return Wait(0.3f);
            if (!Check(m_Graph.FrameOf("Socket_B_02").Class == DoorClass.LowWall, "B_02 now at the foot of the north wall")) yield break;

            Step("5. B -> C through B_02");
            yield return WalkThrough(new Vector3(0f, 0f, 26f), 2, 10f);
            if (!Check(m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.RoomId == "Room_C", "arrived in Room_C")) yield break;

            Step("6. C: walk onto the EXIT pad");
            GoalZone goal = m_Puzzle.Goals.Count > 0 ? m_Puzzle.Goals[0] : null;
            if (!Check(goal != null, "level has a goal")) yield break;
            yield return WalkTo(goal.transform.position, 0.3f, 8f, () => m_Puzzle.State != PuzzleState.Playing);
            yield return Until(() => m_Puzzle.IsComplete, 4f);
            if (!Check(m_Puzzle.IsComplete, "PROTOTYPE COMPLETE")) yield break;
            Debug.Log($"[Autoplay] Completed in {m_Puzzle.CompletionSeconds:F1}s, rotations={m_Puzzle.Rotations}, links={m_Puzzle.Connects}");

            Step("7. Play again (Reset Puzzle)");
            yield return Wait(1f);
            m_Puzzle.RequestReset();
            yield return Until(() => m_Puzzle.State == PuzzleState.Playing, 3f);
            RoomShell b = m_Graph.RoomOf("Socket_B_02");
            bool resetOk = m_Puzzle.State == PuzzleState.Playing && b.QuarterTurns == 0
                           && m_Graph.Graph.IsSealed("Socket_B_02") && m_Graph.Graph.PartnerOf("Socket_A_01") == "Socket_B_01"
                           && m_Graph.PlayerRoom != null && m_Graph.PlayerRoom.RoomId == "Room_A";
            if (!Check(resetOk, "start state restored (B at 0, B_02 sealed, A_01-B_01, player in A)")) yield break;
            Passed = true;
        }

        void Step(string text) => Debug.Log($"[Autoplay] {text}  (t={Time.time - m_Started:F1}s)");

        bool Check(bool condition, string what)
        {
            if (condition)
            {
                Debug.Log($"[Autoplay]    ok: {what}");
                return true;
            }
            FailReason = what;
            Passed = false;
            return false;
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        static IEnumerator Until(Func<bool> condition, float timeout)
        {
            float end = Time.time + timeout;
            while (!condition() && Time.time < end) yield return null;
        }

        /// <summary>Turns toward the point and walks there (feet within <paramref name="tolerance"/>, horizontally).</summary>
        IEnumerator WalkTo(Vector3 target, float tolerance, float timeout, Func<bool> stop = null)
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
        IEnumerator WalkThrough(Vector3 target, int count, float timeout)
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
        float TurnToward(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-6f) return 0f;
            float angle = Vector3.SignedAngle(m_Motor.transform.forward, direction, m_Motor.Up);
            float step = Mathf.Clamp(angle, -TurnSpeed * Time.deltaTime, TurnSpeed * Time.deltaTime);
            m_Camera.AddLookDegrees(new Vector2(step, 0f));
            return angle - step;
        }

        /// <summary>Turns body and pitch so the crosshair sits on <paramref name="point"/>.</summary>
        IEnumerator Aim(Vector3 point)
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
            m_Camera.SetPitch(-elevation);
            yield return null;
        }
    }
}
