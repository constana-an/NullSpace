using System.Collections;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Chapter-3 wing-B drivers. All verbs go through the player-facing controllers.</summary>
    public abstract class C3BAutoplay : AutoplayRunner
    {
        protected IEnumerator StandAt(Vector3 feet)
        {
            yield return WalkTo(feet, 0.1f, 10f);
            Check(Vector3.ProjectOnPlane(feet - m_Motor.FeetPosition, m_Motor.Up).magnitude < 0.2f,
                $"reached {feet} (at {m_Motor.FeetPosition})");
        }

        // Same 9 x 9 visible-patch search as C1BAutoplay; queries never mark discovery themselves.
        public static Vector3? GazePoint(RoomGraphManager graph, SocketGazeDiscovery gaze, Vector3 eye, string socket)
        {
            DoorFrame f = graph.FrameOf(socket);
            var visible = new bool[9, 9];
            var points = new Vector3[9, 9];
            for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
            {
                points[i, j] = f.Center + f.Right * ((i / 8f - 0.5f) * f.Width * 0.9f)
                    + f.Up * ((j / 8f - 0.5f) * f.Height * 0.9f);
                visible[i, j] = gaze.FindGazedSocket(eye, (points[i, j] - eye).normalized) == socket;
            }
            Vector3? best = null;
            int score = -1;
            for (int i = 0; i < 9; i++)
            for (int j = 0; j < 9; j++)
            {
                if (!visible[i, j]) continue;
                int neighbours = 0;
                for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(8, i + 1); a++)
                for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(8, j + 1); b++)
                    if (visible[a, b]) neighbours++;
                if (neighbours > score) { score = neighbours; best = points[i, j]; }
            }
            return best;
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            yield return StandAt(feet);
            if (Passed == false) yield break;
            yield return Wait(0.2f);
            var gaze = FindAnyObjectByType<SocketGazeDiscovery>();
            if (!Check(gaze != null, "level has gaze discovery")) yield break;
            for (int attempt = 0; attempt < 3 && !m_Graph.Graph.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = GazePoint(m_Graph, gaze, m_Camera.transform.position, socket);
                if (!Check(point.HasValue, $"{socket} has a real gaze line from {feet}")) yield break;
                yield return Aim(point.Value);
                yield return Until(() => m_Graph.Graph.Socket(socket).IsDiscovered, 1.5f);
            }
            m_Camera.SetPitch(0f);
            Check(m_Graph.Graph.Socket(socket).IsDiscovered, socket + " discovered by dwell through glass");
        }

        protected IEnumerator FoldFromAim(string source, string target)
        {
            var fold = FindAnyObjectByType<FoldController>();
            if (!Check(fold != null, "level has FOLD")) yield break;
            yield return Aim(m_Graph.FrameOf(source).Center);
            if (!Check(fold.Enter(), "entered FOLD")) yield break;
            if (!Check(fold.AimedPanel == source, $"aiming at {source} (got {fold.AimedPanel})")) yield break;
            fold.Confirm();
            if (!Check(fold.SelectTarget(target), target + " offered as a fold target")) yield break;
            fold.Confirm();
            if (!Check(fold.LastResult != null && fold.LastResult.Succeeded,
                    $"fold {source} -> {target} accepted ({fold.LastResult?.Rejection})")) yield break;
            yield return Until(() => fold.Mode == FoldMode.Idle, FoldController.FoldSeconds + 2f);
            m_Camera.SetPitch(0f);
            Check(fold.Mode == FoldMode.Idle && m_Graph.Graph.PartnerOf(source) == target
                && !m_Graph.IsHeldClosed(source) && !m_Graph.IsHeldClosed(target), "fold animation released both panels");
        }

        // Input is disabled by AutoplayRunner, so tick the same hold API PlayerInputController uses.
        protected IEnumerator CutFromAim(string socket)
        {
            var cut = m_Motor.GetComponent<CutInteraction>();
            if (!Check(cut != null, "player has CUT")) yield break;
            yield return Aim(m_Graph.FrameOf(socket).Center);
            float end = Time.time + CutInteraction.HoldSeconds + 2f;
            bool pressed = true;
            while (!m_Graph.Graph.IsCut(socket) && Time.time < end)
            {
                cut.RefreshAim(true);
                if (!Check(cut.AimedCut == socket, "crosshair remains on " + socket)) { cut.CancelHold(); yield break; }
                cut.Tick(pressed, true);
                pressed = false;
                yield return null;
            }
            cut.CancelHold();
            Check(m_Graph.Graph.IsCut(socket), socket + " cut after the full hold");
            yield return Wait(RoomGraphManager.CutAnimationSeconds);
        }

        protected IEnumerator RotateAbout(RotationAxis axis, int direction, Vector3 safeFeet)
        {
            yield return StandAt(safeFeet);
            if (Passed == false) yield break;
            m_Camera.SetPitch(0f);
            if (!Check(m_Rotation != null && m_Rotation.TryEnterPreview(),
                    $"rotation preview at {safeFeet} accepted ({m_Rotation?.LastRejection})")) yield break;
            if (m_Rotation.SelectedAxis != axis) m_Rotation.CycleAxis();
            if (!Check(m_Rotation.SelectedAxis == axis, "selected world axis " + axis)) yield break;
            m_Rotation.SelectDirection(direction);
            if (!Check(m_Rotation.Direction == direction, "selected rotation direction")) yield break;
            int before = m_Rotation.CompletedRotations;
            if (!Check(m_Rotation.Confirm(), "rotation confirmed")) yield break;
            yield return Until(() => m_Rotation.Mode == RotateMode.Idle, 5f);
            yield return Wait(0.3f);
            Check(m_Rotation.Mode == RotateMode.Idle && m_Rotation.CompletedRotations == before + 1,
                "rotation committed and returned control");
        }

        protected IEnumerator WaitForLight(string sensorId, string socket, bool lit)
        {
            LightSensor sensor = FindObjectsByType<LightSensor>(FindObjectsSortMode.None).SingleOrDefault(s => s.Id == sensorId);
            if (!Check(sensor != null, "level has " + sensorId)) yield break;
            yield return Wait(0.2f); // let FixedUpdate and the 0.1 s debounce settle even for an expected OFF state
            yield return Until(() => sensor.IsActive == lit && m_Graph.Graph.IsPowered(socket) == lit, 2f);
            Check(sensor.IsActive == lit && m_Graph.Graph.IsPowered(socket) == lit,
                $"{sensorId} lit={lit}, {socket} powered={lit}");
        }

        protected IEnumerator Cross(string socket, string room)
        {
            DoorFrame f = m_Graph.FrameOf(socket);
            if (!Check(f.Class == DoorClass.LowWall && m_Graph.IsTraversable(socket), socket + " is a departable low door")) yield break;
            yield return StandAt(f.Center - f.Normal * 1.3f);
            if (Passed == false) yield break;
            m_Camera.SetPitch(0f);
            int count = m_Traversal.TraversalCount + 1;
            yield return WalkThrough(f.Center + f.Normal * 2f, count, 10f);
            if (!Check(m_Traversal.TraversalCount == count && InRoom(room), $"{socket} arrived in {room} (in {PlayerRoomId})")) yield break;
            yield return Until(() => m_Motor.IsGrounded, 3f);
            Check(m_Motor.IsGrounded && m_Traversal.LastResult.Compatible, "compatible arrival landed without a stuck frame");
        }
    }

    /// <summary>Levels_C3_B_v0.2 §1.6: rotate the sunlight onto S_02, then CONNECT the beam into D.</summary>
    public class LevelC3B1Autoplay : C3BAutoplay
    {
        public const string Id = "Level_C3_B1_LightRoute";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. D: the connected exit starts unpowered; take the fixed tour into S");
            yield return WaitForLight("Sensor_D", "Socket_D_03", false);
            if (Passed == false) yield break;
            yield return Cross("Socket_D_01", "Room_S");
            if (Passed == false) yield break;

            Step("2. S: stand centrally and rotate X+ once");
            yield return RotateAbout(RotationAxis.X, 1, Vector3.zero);
            if (Passed == false) yield break;
            if (!Check(m_Graph.RoomOf("Socket_S_02").QuarterTurns == 1
                && m_Graph.FrameOf("Socket_S_02").Class == DoorClass.LowWall, "S_02 rotated onto the low north wall")) yield break;
            yield return WaitForLight("Sensor_D", "Socket_D_03", false);
            if (Passed == false) yield break;

            Step("3. S: CONNECT S_02 -> D_02; the same door carries light and the player");
            yield return ConnectFromAim("Socket_S_02", "Socket_D_02");
            if (Passed == false) yield break;
            yield return WaitForLight("Sensor_D", "Socket_D_03", true);
            if (Passed == false) yield break;
            yield return Cross("Socket_S_02", "Room_D");
            if (Passed == false) yield break;
            yield return WaitForLight("Sensor_D", "Socket_D_03", true);
            if (Passed == false) yield break;

            Step("4. D: take the powered fixed exit, then step onto EXIT");
            yield return Cross("Socket_D_03", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }

    /// <summary>Levels_C3_B_v0.2 §2.7: use the initial fold, leave a CONNECT return, then give the fold to light.</summary>
    public class LevelC3B2Autoplay : C3BAutoplay
    {
        public const string Id = "Level_C3_B2_ShadowPlay";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H: discover B_f1 through the east windows, preserving the initial fold to T");
            if (!Check(m_Graph.Graph.PartnerOf("Socket_H_f1") == "Socket_T_f1"
                && !m_Graph.Graph.Socket("Socket_T_01").IsDiscovered, "T's discovery bridge is intact")) yield break;
            yield return DiscoverFrom(new Vector3(-3.64f, 0f, -3.64f), "Socket_B_f1");
            if (Passed == false) yield break;
            yield return WaitForLight("Sensor_B", "Socket_T_02", false);
            if (Passed == false) yield break;
            yield return Cross("Socket_H_f1", "Room_T");
            if (Passed == false) yield break;

            Step("2. T: CONNECT T_01 -> H_01 and return to H");
            yield return StandAt(new Vector3(0f, 0f, -14f));
            if (Passed == false) yield break;
            yield return ConnectFromAim("Socket_T_01", "Socket_H_01");
            if (Passed == false) yield break;
            yield return Cross("Socket_T_01", "Room_H");
            if (Passed == false) yield break;

            Step("3. H: leave the arrival opening, FOLD H_f1 -> B_f1, wait for Sensor_B");
            yield return StandAt(Vector3.zero);
            if (Passed == false) yield break;
            yield return FoldFromAim("Socket_H_f1", "Socket_B_f1");
            if (Passed == false) yield break;
            yield return WaitForLight("Sensor_B", "Socket_T_02", true);
            if (Passed == false) yield break;

            Step("4. Use the saved CONNECT return to T, then its powered exit to X");
            yield return Cross("Socket_H_01", "Room_T");
            if (Passed == false) yield break;
            yield return Cross("Socket_T_02", "Room_X");
            if (Passed == false) yield break;
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }
}
