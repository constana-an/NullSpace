using System.Collections;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8 snow sandbox main solution (<c>-level Sandbox_SnowInn_Snow_01 -autoplay</c>, Development builds): walk
    /// west into the eave room E (its floor-hatch snow collector E_01 is discovered), back into A, stand on the lift,
    /// CONNECT the red ceiling hatch A_01 to E_01: snow falls into the bucket, at the mark it sinks and the rope lifts the
    /// platform (with the player) to the 1.6 m ledge, then walk onto the EXIT.
    /// </summary>
    public class SandboxSnowInnSnowAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_Snow_01";
        public const string Bucket = "Bucket_A_1", Lift = "Plat_A_1", Hatch = "Socket_A_01", Eave = "Socket_E_01", Decoy = "Socket_D_01";
        public override string LevelId => Id;

        /// <summary>World points (A at the origin, E at (−16, 0, 0), D at (16, 0, −3)).</summary>
        public static readonly Vector3 WestDoorInside = new Vector3(-3.6f, 0f, 0f),
            InEave = new Vector3(-17f, 0f, 1.5f),
            EastDoorInside = new Vector3(3.6f, 0f, -3f),
            InStore = new Vector3(17f, 0f, -3f),
            OnLift = new Vector3(-2.2f, 0f, 2.6f),
            BesideLift = new Vector3(-4.4f, 0f, 1.2f),
            Lever = new Vector3(-4.4f, 2.9f, 2.75f),
            OnLedge = new Vector3(-2.5f, 1.6f, 5f);

        protected override IEnumerator Run()
        {
            SnowSystem snow = SnowSystem.Find();
            if (!Check(snow != null, "level has the Snow system")) yield break;
            MovingPlatform lift = snow.PlatformOf(Bucket);
            if (!Check(lift != null && snow.Fill(Bucket) == 0f, "empty bucket, lift present")) yield break;

            Step("1. West into the eave room: E_01 is discovered");
            yield return WalkTo(WestDoorInside, 0.3f, 12f);
            yield return WalkThrough(new Vector3(-17f, 0f, 0f), m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_E"), $"in Room_E ({PlayerRoomId})")) yield break;
            yield return Until(() => m_Graph.Graph.Socket(Eave).IsDiscovered, 2f);
            if (!Check(m_Graph.Graph.Socket(Eave).IsDiscovered, "E_01 discovered")) yield break;

            Step("2. Back into A and onto the lift");
            yield return WalkTo(new Vector3(-14.2f, 0f, 0f), 0.3f, 8f);
            yield return WalkThrough(new Vector3(-2f, 0f, 0f), m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_A"), $"in Room_A ({PlayerRoomId})")) yield break;
            yield return WalkTo(OnLift, 0.25f, 10f);
            if (!Check(ReferenceEquals(m_Motor.GroundSurface, lift), $"on the lift (feet {m_Motor.FeetPosition})")) yield break;

            Step("3. CONNECT the ceiling hatch A_01 to the eave E_01: snow falls into the bucket");
            yield return ConnectFromAim(Hatch, Eave);
            if (Passed == false) yield break;
            yield return Until(() => snow.FallingExits.Count > 0, 1f);
            if (!Check(snow.Rules.IsFed(Bucket), "snow falls into the bucket")) yield break;
            float fill = snow.LayoutOf(Bucket).fillSeconds;
            yield return Until(() => snow.IsFull(Bucket), fill + 1.5f);
            if (!Check(snow.IsFull(Bucket), $"bucket at the mark (fill {snow.Fill(Bucket):F2})")) yield break;

            Step("4. The bucket sinks, the rope lifts the platform to the ledge");
            yield return Until(() => lift.IsMoving, 1f);
            yield return Until(() => !lift.IsMoving, 5f);
            if (!Check(lift.Motion.StopIndex == 1 && m_Motor.FeetPosition.y > 1.55f,
                    $"riding at the top (stop {lift.Motion.StopIndex}, feet {m_Motor.FeetPosition})")) yield break;

            Step("5. North onto the ledge: EXIT");
            yield return WalkTo(OnLedge, 0.3f, 8f);
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }
    }
}
