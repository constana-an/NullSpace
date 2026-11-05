using System.Collections;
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
                case PrototypeAutoplay.PrototypeLevelId: return go.AddComponent<PrototypeAutoplay>();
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
}
