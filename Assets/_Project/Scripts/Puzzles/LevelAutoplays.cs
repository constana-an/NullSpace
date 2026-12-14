using System.Collections;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Which robot run plays which level.</summary>
    public static class LevelAutoplays
    {
        /// <summary>Adds the run for <paramref name="levelId"/> to a new GameObject in the active scene; null if none.</summary>
        public static AutoplayRunner Create(string levelId)
        {
            var go = new GameObject("Autoplay");
            switch (levelId)
            {
                case Level01Autoplay.Id: return go.AddComponent<Level01Autoplay>();
                case Level02Autoplay.Id: return go.AddComponent<Level02Autoplay>();
                case Level03Autoplay.Id: return go.AddComponent<Level03Autoplay>();
                case Level04Autoplay.Id: return go.AddComponent<Level04Autoplay>();
                case Level05Autoplay.Id: return go.AddComponent<Level05Autoplay>();
                case Level06Autoplay.Id: return go.AddComponent<Level06Autoplay>();
                case PrototypeAutoplay.PrototypeLevelId: return go.AddComponent<PrototypeAutoplay>();
                case SandboxObjectDoorsAutoplay.Id: return go.AddComponent<SandboxObjectDoorsAutoplay>();
                case SandboxSnowInnMeltAutoplay.Id: return go.AddComponent<SandboxSnowInnMeltAutoplay>();
                case SandboxSnowInnIceAutoplay.Id: return go.AddComponent<SandboxSnowInnIceAutoplay>();
                case SandboxSnowInnTwoFaceAutoplay.Id: return go.AddComponent<SandboxSnowInnTwoFaceAutoplay>();
                case SandboxSnowInnFootprintsAutoplay.Id: return go.AddComponent<SandboxSnowInnFootprintsAutoplay>();
                case SandboxPlatformAutoplay.Id: return go.AddComponent<SandboxPlatformAutoplay>();
                case SandboxSnowInnSnowAutoplay.Id: return go.AddComponent<SandboxSnowInnSnowAutoplay>();
                case SandboxSnowInnWaterAutoplay.Id: return go.AddComponent<SandboxSnowInnWaterAutoplay>();
                case SandboxSnowInnShojiAutoplay.Id: return go.AddComponent<SandboxSnowInnShojiAutoplay>();
                case SandboxSnowInnActsAutoplay.Id: return go.AddComponent<SandboxSnowInnActsAutoplay>();
                case SandboxOperaCarryAutoplay.Id: return go.AddComponent<SandboxOperaCarryAutoplay>();
                case SandboxOperaSliceAutoplay.Id: return go.AddComponent<SandboxOperaSliceAutoplay>();
                case Core.OperaSanctuaryProgress.Street:
                    var sanctuary = go.AddComponent<LevelC7OperaAutoplay>();
                    sanctuary.SanctuaryOnly = true;
                    return sanctuary;
                case LevelC7OperaAutoplay.Id: return go.AddComponent<LevelC7OperaAutoplay>();
                case LevelC1B1Autoplay.Id: return go.AddComponent<LevelC1B1Autoplay>();
                case LevelC1B2Autoplay.Id: return go.AddComponent<LevelC1B2Autoplay>();
                case LevelC1M05Autoplay.Id: return go.AddComponent<LevelC1M05Autoplay>();
                case LevelC1MA2Autoplay.Id: return go.AddComponent<LevelC1MA2Autoplay>();
                case LevelC1MB1Autoplay.Id: return go.AddComponent<LevelC1MB1Autoplay>();
                case LevelC1MC1Autoplay.Id: return go.AddComponent<LevelC1MC1Autoplay>();
                case LevelC1M02Autoplay.Id: return go.AddComponent<LevelC1M02Autoplay>();
                case LevelC1M07Autoplay.Id: return go.AddComponent<LevelC1M07Autoplay>();
                case LevelC1M09Autoplay.Id: return go.AddComponent<LevelC1M09Autoplay>();
                case LevelC1MC2Autoplay.Id: return go.AddComponent<LevelC1MC2Autoplay>();
                case LevelC3T1Autoplay.Id: return go.AddComponent<LevelC3T1Autoplay>();
                case LevelC3T2Autoplay.Id: return go.AddComponent<LevelC3T2Autoplay>();
                case LevelC3T3Autoplay.Id: return go.AddComponent<LevelC3T3Autoplay>();
                case LevelC3A1Autoplay.Id: return go.AddComponent<LevelC3A1Autoplay>();
                case LevelC3A2Autoplay.Id: return go.AddComponent<LevelC3A2Autoplay>();
                case LevelC3B1Autoplay.Id: return go.AddComponent<LevelC3B1Autoplay>();
                case LevelC3B2Autoplay.Id: return go.AddComponent<LevelC3B2Autoplay>();
                case LevelC3C1Autoplay.Id: return go.AddComponent<LevelC3C1Autoplay>();
                case LevelC3C2Autoplay.Id: return go.AddComponent<LevelC3C2Autoplay>();
                case LevelC3F1Autoplay.Id: return go.AddComponent<LevelC3F1Autoplay>();
                case LevelC3F2Autoplay.Id: return go.AddComponent<LevelC3F2Autoplay>();
                case LevelC3F3Autoplay.Id: return go.AddComponent<LevelC3F3Autoplay>();
                case LevelC4SchoolAutoplay.Id: return go.AddComponent<LevelC4SchoolAutoplay>();
                case LevelC5MonumentAutoplay.Id:
                    return AutoplaySession.NightLine ? go.AddComponent<LevelC5NightAutoplay>() : go.AddComponent<LevelC5MonumentAutoplay>();
                case LevelC6SnowInnAutoplay.Id: return go.AddComponent<LevelC6SnowInnAutoplay>();
                case LevelC2T1Autoplay.Id: return go.AddComponent<LevelC2T1Autoplay>();
                case LevelC2T2Autoplay.Id: return go.AddComponent<LevelC2T2Autoplay>();
                case LevelC2T3Autoplay.Id: return go.AddComponent<LevelC2T3Autoplay>();
                case LevelC2A1Autoplay.Id: return go.AddComponent<LevelC2A1Autoplay>();
                case LevelC2A2Autoplay.Id: return go.AddComponent<LevelC2A2Autoplay>();
                case LevelC2B1Autoplay.Id: return go.AddComponent<LevelC2B1Autoplay>();
                case LevelC2B2Autoplay.Id: return go.AddComponent<LevelC2B2Autoplay>();
                case LevelC2C1Autoplay.Id: return go.AddComponent<LevelC2C1Autoplay>();
                case LevelC2C2Autoplay.Id: return go.AddComponent<LevelC2C2Autoplay>();
                case LevelC2F1Autoplay.Id: return go.AddComponent<LevelC2F1Autoplay>();
                case LevelC2F2Autoplay.Id: return go.AddComponent<LevelC2F2Autoplay>();
            }
            Object.Destroy(go);
            return null;
        }
    }

    /// <summary>
    /// Levels_v0.2 §1.5: spot B_01 through the glass from the spawn, walk north through A_01, come out of B_01 next to
    /// the start, walk to the EXIT pad. World: A 4×4×20 at x = −2.5, B at x = +2.5; doors at z = ±10.125.
    /// </summary>
    public class Level01Autoplay : AutoplayRunner
    {
        public const string Id = "Level_01_Entry";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. Spawn: look south-east through the glass at B_01");
            yield return Discover("Socket_B_01");
            if (!Check(m_Graph.Graph.Socket("Socket_B_01").IsDiscovered, "B_01 discovered through two panes")) yield break;

            Step("2. A -> B through A_01");
            yield return WalkThrough(new Vector3(-2.5f, 0f, 12f), 1, 12f);
            if (!Check(InRoom("Room_B"), $"arrived in Room_B (in {PlayerRoomId})")) yield break;
            if (!Check(m_Traversal.LastResult.Compatible, "upright wall to upright wall: compatible")) yield break;
            if (!Check(Vector3.Dot(m_Motor.transform.forward, Vector3.forward) > 0.9f, "facing north in B")) yield break;

            if (AutoplaySession.OpeningTour)
            {
                yield return WalkTo(new Vector3(2.5f, 0f, -6f), .3f, 6f);
                yield return Aim(new Vector3(-2.5f, 1.75f, -8f));
                yield return Wait(1.35f);
                m_Camera.SetPitch(0f);
            }
            Step("3. B: walk to the EXIT pad");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }

    /// <summary>
    /// Levels_v0.2 §2.6: A → R, stand on the axis band, ROTATE +90° (ceiling rolls north) so R_02 is at the foot of
    /// the north wall, walk through into X, EXIT pad. R 8 m cube at z = 16 (pivot (0,4,16)), X at (14,0,16).
    /// </summary>
    public class Level02Autoplay : AutoplayRunner
    {
        public const string Id = "Level_02_Rotation";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. A -> R through A_01");
            yield return WalkThrough(new Vector3(0f, 0f, 13f), 1, 12f);
            if (!Check(InRoom("Room_R"), $"arrived in Room_R (in {PlayerRoomId})")) yield break;

            Step("2. R: onto the band, ROTATE +90");
            yield return WalkTo(new Vector3(0f, 0f, 16f), 0.3f, 8f);
            if (AutoplaySession.OpeningTour)
            {
                yield return Aim(m_Graph.FrameOf("Socket_R_02").Center);
                yield return Wait(1.25f);
                yield return Aim(new Vector3(0f, 2.4f, 20f));
                yield return Wait(.5f);
            }
            yield return Rotate(+1);
            if (Passed == false) yield break;
            if (!Check(m_Graph.FrameOf("Socket_R_02").Class == DoorClass.LowWall, "R_02 at the foot of the north wall")) yield break;

            Step("3. R -> X through R_02");
            yield return WalkThrough(new Vector3(0f, 0f, 22f), 2, 12f);
            if (!Check(InRoom("Room_X"), $"arrived in Room_X (in {PlayerRoomId})")) yield break;

            Step("4. X: walk to the EXIT pad");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }

    /// <summary>
    /// Levels_v0.2 §3.5: from H spot L_01 (and D_01) through two panes, CONNECT H_01 → L_01, go through to L, spot X_01
    /// through L's north window, CONNECT L_01 → X_01 (replace: H_01 is sealed), go through to X, EXIT pad.
    /// H 8×4×8 at the origin, L 6×4×6 at (8,0,0), D at (−8,0,0), X 8×4×8 at (8,0,12).
    /// </summary>
    public class Level03Autoplay : AutoplayRunner
    {
        public const string Id = "Level_03_Connection";
        public override string LevelId => Id;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            Step("1. H: look through the side windows at L_01 and D_01");
            if (!Check(!m_Graph.Graph.Socket("Socket_X_01").IsDiscovered, "X_01 unknown at the start")) yield break;
            yield return WalkTo(new Vector3(1.5f, 0f, 0f), 0.3f, 6f);
            yield return Discover("Socket_L_01");
            if (AutoplaySession.OpeningTour) yield return Wait(1f);
            if (!Check(m_Graph.Graph.Socket("Socket_L_01").IsDiscovered, "L_01 discovered")) yield break;
            yield return Discover("Socket_D_01");
            if (!Check(m_Graph.Graph.Socket("Socket_D_01").IsDiscovered, "D_01 discovered")) yield break;
            if (!Check(!m_Graph.Graph.Socket("Socket_X_01").IsDiscovered, "X_01 still unknown from H")) yield break;

            Step("2. H: CONNECT H_01 -> L_01");
            yield return WalkTo(new Vector3(0f, 0f, 2f), 0.3f, 6f);
            yield return ConnectFromAim("Socket_H_01", "Socket_L_01");
            if (Passed == false) yield break;

            Step("3. H -> L through H_01");
            yield return WalkThrough(new Vector3(0f, 0f, 6f), 1, 12f);
            if (!Check(InRoom("Room_L"), $"arrived in Room_L (in {PlayerRoomId})")) yield break;
            if (!Check(Vector3.Dot(m_Motor.transform.forward, Vector3.left) > 0.9f, "came out of L_01 facing west, toward H")) yield break;

            Step("4. L: look through the north window at X_01");
            yield return WalkTo(new Vector3(8f, 0f, 1.5f), 0.3f, 6f);
            yield return Discover("Socket_X_01");
            if (!Check(m_Graph.Graph.Socket("Socket_X_01").IsDiscovered, "X_01 discovered from L")) yield break;

            Step("5. L: CONNECT L_01 -> X_01 (replaces L_01 <-> H_01)");
            yield return ConnectFromAim("Socket_L_01", "Socket_X_01");
            if (Passed == false) yield break;
            if (!Check(m_Graph.Graph.IsSealed("Socket_H_01"), "H_01 sealed by the replacement")) yield break;

            Step("6. L -> X through L_01");
            yield return WalkThrough(new Vector3(13f, 0f, 0f), 2, 12f);
            if (!Check(InRoom("Room_X"), $"arrived in Room_X (in {PlayerRoomId})")) yield break;

            Step("7. X: walk to the EXIT pad");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }

    /// <summary>
    /// Levels_v0.2 §4.8 main solution, the −90° route: E → R, ROTATE −90° (the shell sweeps past the box, which holds
    /// its world pose), push the box south to world z = 12 then east to x = 1.5 (room-local (1.5, −2)), ROTATE +90°
    /// back to 0°, ROTATE +90° again so the tray drops onto the box and Plate_R_01 powers R_02, walk north through
    /// R_02 into X, EXIT pad. R is the 8 m cube at z = 14 (pivot (0,4,14)); world = room-local + (0,0,14). The box
    /// only ever slides along world ±X / ±Z, so every walk and push target below is a world coordinate.
    /// </summary>
    public class Level04Autoplay : AutoplayRunner
    {
        public const string Id = "Level_04_Gravity";
        public override string LevelId => Id;

        static readonly Vector3 TrayTarget = new Vector3(1.5f, 0.5f, 12f);

        MovableBody m_Box;
        RoomShell m_RoomR;
        PressurePlate m_Plate;

        protected override IEnumerator Run()
        {
            yield return Wait(0.5f);
            m_Box = GameObject.Find("Objects/Box_01")?.GetComponent<MovableBody>();
            m_RoomR = m_Graph.RoomOf("Socket_R_02");
            m_Plate = m_RoomR.transform.Find("InteractionPoints/Plate_R_01")?.GetComponent<PressurePlate>();
            if (!Check(m_Box != null && m_Plate != null, "level has Box_01 and Plate_R_01")) yield break;
            if (!Check(!m_Graph.Graph.IsPowered("Socket_R_02"), "R_02 starts offline")) yield break;

            Step("1. E -> R through E_01");
            yield return WalkThrough(new Vector3(0f, 0f, 12f), 1, 12f);
            if (!Check(InRoom("Room_R"), $"arrived in Room_R (in {PlayerRoomId})")) yield break;
            yield return WalkTo(new Vector3(0f, 0f, 12f), 0.1f, 8f);

            Step("2. R: ROTATE -90 (S face down; the box stays in the world)");
            Vector3 boxPose = m_Box.transform.position;
            yield return Rotate(-1);
            if (Passed == false) yield break;
            if (!Check(m_RoomR.QuarterTurns == 3, "R at the -90 pose")) yield break;
            if (!Check(Vector3.Distance(boxPose, m_Box.transform.position) < 0.02f,
                    "box held its world pose while the shell swept past")) yield break;

            Step("3. R: push the box south to world z = 12 (room-local z = -2)");
            yield return WalkTo(new Vector3(-1.5f, 0f, 12f), 0.08f, 8f);
            yield return WalkTo(new Vector3(-1.5f, 0f, 16.95f), 0.08f, 8f);
            yield return WalkTo(new Vector3(-2.5f, 0f, 16.95f), 0.08f, 8f);
            yield return PushBox(Vector3.back, new Vector3(-2.5f, 0.5f, 12f));
            if (Passed == false) yield break;

            Step("4. R: push the box east to world x = 1.5 (room-local (1.5, -2))");
            yield return WalkTo(new Vector3(-3.45f, 0f, 12.95f), 0.08f, 8f);
            yield return WalkTo(new Vector3(-3.45f, 0f, m_Box.transform.position.z), 0.08f, 8f);
            yield return PushBox(Vector3.right, TrayTarget);
            if (Passed == false) yield break;
            yield return WalkTo(new Vector3(-1.5f, 0f, 12f), 0.1f, 8f);

            Step("5. R: ROTATE +90 back to 0 (ridge returns to the floor, clear of the box)");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            if (!Check(m_RoomR.QuarterTurns == 0, "R back at the 0 pose")) yield break;
            if (!Check(!m_Graph.Graph.IsPowered("Socket_R_02"), "R_02 still offline")) yield break;

            Step("6. R: ROTATE +90; the tray drops onto the box and powers R_02");
            yield return Rotate(+1);
            if (Passed == false) yield break;
            yield return Until(() => m_Box.IsGrounded && m_Plate.IsPressed, 3f);
            if (!Check(m_Plate.IsPressed, "plate pressed under the boxed tray")) yield break;
            if (!Check(m_Graph.Graph.IsPowered("Socket_R_02") && m_Graph.Graph.IsTraversable("Socket_R_02"),
                    "R_02 powered and traversable")) yield break;
            if (!Check(Vector3.Distance(new Vector3(TrayTarget.x, m_Box.transform.position.y, TrayTarget.z),
                    m_Box.transform.position) < 0.15f, "box settled at the tray target")) yield break;

            Step("7. R -> X through R_02");
            yield return WalkTo(new Vector3(0f, 0f, 15f), 0.15f, 8f);
            yield return WalkThrough(new Vector3(0f, 0f, 20f), 2, 12f);
            if (!Check(InRoom("Room_X"), $"arrived in Room_X (in {PlayerRoomId})")) yield break;

            Step("8. X: walk to the EXIT pad");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        /// <summary>
        /// Faces <paramref name="axis"/> and walks into the box until the box's projection on that axis reaches
        /// <paramref name="target"/>. The motor's push hook (SYS-11) does the sliding, exactly as for a player.
        /// The tray encloses any box centre within ±0.3 m of its target, so the assertions stay well inside that.
        /// </summary>
        IEnumerator PushBox(Vector3 axis, Vector3 target)
        {
            float end = Time.time + 10f;
            while (Vector3.Dot(target - m_Box.transform.position, axis) > 0.09f && Time.time < end)
            {
                if (!m_Box.IsGrounded)
                {
                    Fail("box lost grounding while pushing");
                    yield break;
                }
                float angle = TurnToward(axis);
                m_Motor.MoveInput = Mathf.Abs(angle) < 30f ? Vector2.up : Vector2.zero;
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.Velocity.magnitude < 0.05f, 1f);
            yield return Wait(0.3f);
            float along = Vector3.Dot(target - m_Box.transform.position, axis);
            Vector3 lateral = Vector3.ProjectOnPlane(m_Box.transform.position - target, axis);
            if (!Check(Mathf.Abs(along) < 0.2f,
                    $"box reached {target} along the push axis (box at {m_Box.transform.position})")) yield break;
            Check(lateral.magnitude < 0.15f, $"push stayed near a single room axis (lateral {lateral.magnitude:F3} m)");
        }
    }
}
