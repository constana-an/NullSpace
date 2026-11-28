using System.Collections;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 §3.7 two-faced door on <c>Sandbox_SnowInn_TwoFace_01</c>: Room_Y (exterior yard, spawn on the front side,
    /// +Z) with standing door TF_Y_1 (front Socket_Y_01 Fixed ↔ Socket_K_01, back Socket_Y_02 red, starts sealed),
    /// Room_K (x = 30) and Room_G (x = −30, EXIT; Socket_G_01 red, discovered). Box-side behaviour is W3b.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxSnowInnTwoFacePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_SnowInn_TwoFace_01";

        const string Front = "Socket_Y_01", Back = "Socket_Y_02";
        static readonly Vector3 FrontSpot = new Vector3(0f, 0f, 2.5f), BackSpot = new Vector3(0f, 0f, -2.5f);

        static StandingDoor Door => GameObject.Find("Room_Y/InteractionPoints/StandingDoor_TF_Y_1").GetComponent<StandingDoor>();

        /// <summary>Walks round the door's east post from the front side to the back side (or the reverse).</summary>
        IEnumerator AroundEast(bool toBack)
        {
            float z = toBack ? 2f : -2f;
            yield return WalkTo(new Vector3(2.4f, 0f, z), 0.3f);
            yield return WalkTo(new Vector3(2.4f, 0f, -z), 0.3f);
            yield return WalkTo(toBack ? BackSpot : FrontSpot, 0.3f);
        }

        IEnumerator LinkBackToG()
        {
            ConnectResult r = Graph.TryConnect(Back, "Socket_G_01");
            Assert.IsTrue(r.Succeeded, $"Y_02 -> G_01 ({r.Rejection})");
            yield return null;
        }

        [UnityTest]
        public IEnumerator FrontLeadsToK_BackLeadsToG_AndArrivalsComeOutOnTheirOwnSide()
        {
            yield return LoadAndSettle();
            StandingDoor door = Door;
            Assert.AreEqual(StandingDoorFace.Front, door.PlayerSide);
            Assert.IsTrue(Graph.IsMembraneSolid(Back), "back face starts sealed");
            Assert.IsFalse(door.FarColliderBlocks, "sealed back film does not block a player on the open front side");

            // Front -> K, although the back face behind it is solid.
            int n = Traversal.TraversalCount;
            yield return WalkThrough(new Vector3(0f, 0f, -3f), n + 1);
            Assert.AreEqual("Room_K", RoomName);

            // K -> out of the front face, on the front side, facing away from the door.
            yield return WalkThrough(new Vector3(30f, 0f, -6f), n + 2);
            Assert.AreEqual("Room_Y", RoomName);
            Assert.Greater(Motor.FeetPosition.z, 0.3f, "came out on the front side");
            Assert.Greater(Motor.transform.forward.z, 0.5f, "walking away from the door (+Z)");
            Assert.AreEqual(StandingDoorFace.Front, door.PlayerSide);

            // Back -> G once linked, and G -> out of the back face on the back side.
            yield return AroundEast(toBack: true);
            Assert.AreEqual(StandingDoorFace.Back, door.PlayerSide);
            yield return LinkBackToG();
            yield return WalkThrough(new Vector3(0f, 0f, 3f), n + 3);
            Assert.AreEqual("Room_G", RoomName, "back face leads to G");
            yield return WalkThrough(new Vector3(-32f, 0f, -5f), n + 4);
            Assert.AreEqual("Room_Y", RoomName);
            Assert.Less(Motor.FeetPosition.z, -0.3f, "came out on the back side");
            Assert.Less(Motor.transform.forward.z, -0.5f, "walking away from the door (−Z)");
            Assert.AreEqual(StandingDoorFace.Back, door.PlayerSide);
        }

        [UnityTest]
        public IEnumerator SolidNearFace_Blocks_BothSides()
        {
            yield return LoadAndSettle();
            // Back side, back face sealed: blocked.
            yield return AroundEast(toBack: true);
            yield return PushAgainst(new Vector3(0f, 0f, 3f), 1.5f, jump: false);
            Assert.Less(Motor.FeetPosition.z, -0.3f, "stopped by the sealed back film");
            Assert.AreEqual(StandingDoorFace.Back, Door.PlayerSide);

            // Front side, front face offline (unpowered = solid film): blocked too.
            yield return AroundEast(toBack: false);
            Assert.IsTrue(G.SetPowered(Front, false));
            Graph.RefreshMembranes();
            Assert.IsTrue(Graph.IsMembraneSolid(Front));
            yield return PushAgainst(new Vector3(0f, 0f, -3f), 1.5f, jump: false);
            Assert.Greater(Motor.FeetPosition.z, 0.3f, "stopped by the offline front film");
            Assert.AreEqual("Room_Y", RoomName);
        }

        [UnityTest]
        public IEnumerator WalkingRoundTheDoorTenTimes_NeverTraverses()
        {
            yield return LoadAndSettle();
            yield return LinkBackToG(); // both faces open: any crossing through the opening would traverse
            int n = Traversal.TraversalCount, flips = 0;
            StandingDoor door = Door;
            StandingDoorFace last = door.PlayerSide;
            Vector3[] corners =
            {
                new Vector3(2.3f, 0f, 2.3f), new Vector3(2.3f, 0f, -2.3f), new Vector3(-2.3f, 0f, -2.3f), new Vector3(-2.3f, 0f, 2.3f),
            };
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + 120f;
            for (int lap = 0; lap < 10 && RobotTime < end; lap++)
                foreach (Vector3 corner in corners)
                    while (RobotTime < end && Vector3.ProjectOnPlane(corner - Motor.FeetPosition, Vector3.up).magnitude > 0.5f)
                    {
                        FaceToward(corner);
                        yield return null;
                        if (door.PlayerSide != last) { flips++; last = door.PlayerSide; }
                    }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(n, Traversal.TraversalCount, "no traversal walking round the door");
            Assert.AreEqual("Room_Y", RoomName);
            Assert.AreEqual(20, flips, "side changes twice per lap");
        }

        [UnityTest]
        public IEnumerator Relinked_WhileStandingInThePanel_IsPushedBackToItsOwnSide()
        {
            yield return LoadAndSettle();
            yield return AroundEast(toBack: true);
            yield return LinkBackToG();
            // Centre 8 cm behind the plane on the back side, the body reaching through the open back face.
            float half = Motor.Tuning.height * 0.5f;
            Motor.Place(new Vector3(0f, half, -0.08f), Quaternion.LookRotation(Vector3.forward), Vector3.zero);
            yield return null;
            yield return null;
            Assert.AreEqual(StandingDoorFace.Back, Door.PlayerSide, "the side does not change in the panel");
            int n = Traversal.TraversalCount;
            // G_01 -> G_02 replaces G_01's link: Y_02 goes solid around the player.
            Assert.IsTrue(G.Discover("Socket_G_02") || G.Socket("Socket_G_02").IsDiscovered);
            ConnectResult r = Graph.TryConnect("Socket_G_01", "Socket_G_02");
            Assert.IsTrue(r.Succeeded, r.Rejection.ToString());
            Assert.IsTrue(Graph.IsMembraneSolid(Back));
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(n, Traversal.TraversalCount);
            Assert.AreEqual(StandingDoorFace.Back, Door.PlayerSide);
            Assert.Less(Motor.FeetPosition.z, -0.3f, "pushed out of the film to the back side");
        }

        [UnityTest]
        public IEnumerator Aim_TakesOnlyTheFaceLookingAtTheEye_AndFacesCannotLinkEachOther()
        {
            yield return LoadAndSettle();
            // Front side, crosshair on the opening: only the (Fixed) front face is under it, never the red back face.
            yield return AimAt(Graph.FrameOf(Front).Center);
            Assert.AreEqual(Front, SocketAim.FindAimed(Camera.GetComponent<UnityEngine.Camera>(), Graph.PlayerRoom, null, 20f));
            yield return Tap(m_Keyboard.cKey);
            Assert.AreNotEqual(Back, Connect.AimedSocket, "the back face is not offered from the front side");
            yield return Tap(m_Keyboard.cKey);
            Camera.SetPitch(0f);

            yield return AroundEast(toBack: true);
            yield return AimAt(Graph.FrameOf(Back).Center);
            Assert.AreEqual(Back, SocketAim.FindAimed(Camera.GetComponent<UnityEngine.Camera>(), Graph.PlayerRoom, null, 20f));
            Assert.AreEqual(ConnectRejection.SameStandingDoor, G.CheckConnect(Back, Front));
            Camera.SetPitch(0f);
            yield return ConnectByInput(Back, "Socket_G_01");
        }

        [UnityTest]
        public IEnumerator Scanner_ListsBothFaces()
        {
            yield return LoadAndSettle();
            yield return Tap(m_Keyboard.tabKey);
            yield return null;
            StringAssert.Contains(RoomGraphManager.ShortName(Front), Scanner.Text);
            StringAssert.Contains(RoomGraphManager.ShortName(Back), Scanner.Text);
            Assert.AreEqual("Y-1", RoomGraphManager.ShortName(Front));
            Assert.AreEqual("Y-2", RoomGraphManager.ShortName(Back));
            yield return Tap(m_Keyboard.tabKey);
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(SandboxSnowInnTwoFaceAutoplay.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 90f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
