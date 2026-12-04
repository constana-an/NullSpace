using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NullSpace.Player;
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
    /// Room_K (x = 30) and Room_G (x = −30, EXIT; Socket_G_01 red, discovered). The box side (W3b) uses boxes and ice made by the tests.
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

        static Renderer Film(string socket) =>
            GameObject.Find("Room_Y/Geometry/Membrane_" + socket).GetComponent<Renderer>();

        /// <summary>
        /// Issue #63: the through-view cube of a face is captured on the door plane; the other face's film (folded to
        /// its outer face 0.1 m in front of that camera, shown or hidden per player camera side) must not be in it, or
        /// the way back through the partner shows the other face's destination (K-1 showed G with the back linked to G,
        /// G-1 showed K). Every capture on the door's plane, for either face, with the player on either side, renders
        /// neither film of the door.
        /// </summary>
        [UnityTest]
        public IEnumerator ThroughView_CaptureAtAFace_RendersNeitherFilmOfThatDoor([Values(false, true)] bool viaBack)
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(Object.FindAnyObjectByType<NullSpace.Rendering.MembraneThroughView>(), "through-view rig");
            Renderer front = Film(Front), back = Film(Back);
            StandingDoorPlane plane = Door.Plane;
            var seen = new HashSet<string>();
            var leaks = new List<string>();
            void OnCapture(RoomShell room, Vector3 pos)
            {
                if (room == null || room.RoomId != "Room_Y" || Mathf.Abs(plane.SignedDistance(pos)) > 0.01f) return;
                seen.Add(pos.ToString("F2"));
                if (front.enabled) leaks.Add($"front film rendered by the capture at {pos:F2}");
                if (back.enabled) leaks.Add($"back film rendered by the capture at {pos:F2}");
            }
            NullSpace.Rendering.MembraneThroughView.CaptureStarting += OnCapture;
            try
            {
                int n = Traversal.TraversalCount;
                if (viaBack) yield return AroundEast(toBack: true);
                // Linking the back face changes its film: the yard's cubes (K-1's view of Y-1) are re-captured.
                yield return LinkBackToG();
                yield return WaitSeconds(0.6f);
                // Into K (through the front) / G (through the back), then onto the far face's side of the door plane
                // (K / G lie across it, z = 0): the player camera shows that face's film, the case the user saw.
                yield return WalkThrough(new Vector3(0f, 0f, viaBack ? 3f : -3f), n + 1);
                Assert.AreEqual(viaBack ? "Room_G" : "Room_K", RoomName);
                yield return WalkTo(new Vector3(viaBack ? -32f : 30f, 0f, viaBack ? 0.9f : -0.6f), 0.3f);
                yield return WaitSeconds(1f);
            }
            finally { NullSpace.Rendering.MembraneThroughView.CaptureStarting -= OnCapture; }
            Assert.Greater(seen.Count, 0, "a cube was captured on the door plane");
            Assert.IsEmpty(leaks, string.Join("\n", leaks));
            Assert.IsTrue(front.enabled || back.enabled, "the films are back after the capture");
        }

        // ---- W3b: boxes ----

        readonly List<GameObject> m_Made = new List<GameObject>();

        public override void TearDown()
        {
            foreach (GameObject go in m_Made) if (go != null) Object.DestroyImmediate(go);
            m_Made.Clear();
            base.TearDown();
        }

        /// <summary>The sandbox has no boxes: switch object traversal on and make one (1 m, at rest on the yard floor).</summary>
        MovableBody MakeBox(Vector3 floor, string name = "Box_Test")
        {
            typeof(RoomGraphManager).GetProperty(nameof(RoomGraphManager.ObjectTraversalEnabled)).SetValue(Graph, true);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = floor + Vector3.up * 0.51f;
            go.AddComponent<Rigidbody>().isKinematic = true;
            var box = go.AddComponent<MovableBody>();
            box.Configure(name, 1f, Graph);
            m_Made.Add(go);
            Physics.SyncTransforms();
            return box;
        }

        void MakeIce(Vector3 center, Vector2 size)
        {
            var go = new GameObject("IceSurface_Test");
            go.transform.position = center;
            go.AddComponent<IceSurface>().Configure("Test", size);
            m_Made.Add(go);
        }

        /// <summary>Pushes every frame (no player behind the box) until <paramref name="done"/> or the time is up.</summary>
        static IEnumerator ScriptedPush(MovableBody box, Vector3 dir, System.Func<bool> done, float seconds)
        {
            float end = RobotTime + seconds;
            while (!done() && RobotTime < end)
            {
                box.TryPush(dir, Time.deltaTime);
                yield return null;
            }
        }

        static float Z(MovableBody box) => box.transform.position.z;

        /// <summary>The player stands clear of the door's line, on the side given.</summary>
        static void ParkPlayer(bool front) =>
            Motor.Teleport(new Vector3(4f, 0f, front ? 4f : -4f), Quaternion.LookRotation(Vector3.left));

        [UnityTest]
        public IEnumerator Box_GoesThroughEachFace_FarFaceClosed([Values(false, true)] bool back, [Values(false, true)] bool slide)
        {
            yield return LoadAndSettle();
            float s = back ? -1f : 1f;
            Vector3 dir = new Vector3(0f, 0f, -s);
            if (back)
            {
                yield return LinkBackToG();
                Assert.IsTrue(G.SetPowered(Front, false)); // the far (front) face is solid
                Graph.RefreshMembranes();
            }
            Assert.IsTrue(Graph.IsMembraneSolid(back ? Front : Back), "the far face is solid");
            MovableBody box = MakeBox(new Vector3(0f, 0f, s * 2.5f));
            if (slide)
            {
                MakeIce(new Vector3(0f, 0f, s * 1f), new Vector2(1.6f, 2f)); // |z| 0 … 2
                ParkPlayer(front: back); // on the other side: the player's collider rule is the opposite one
                yield return WaitSeconds(0.4f);
                yield return ScriptedPush(box, dir, () => box.IsSliding, 3f);
                Assert.IsTrue(box.IsSliding, $"slides at the door (at {box.transform.position})");
            }
            else
            {
                Motor.Teleport(new Vector3(0f, 0f, s * 4f), Quaternion.LookRotation(dir));
                yield return WaitSeconds(0.4f);
                Press(m_Keyboard.wKey);
            }
            string room = back ? "Room_G" : "Room_K";
            yield return WaitUntil(() => box.Room.RoomId == room, 6f);
            if (!slide) Release(m_Keyboard.wKey);
            Assert.AreEqual(room, box.Room.RoomId, $"through its own face (at {box.transform.position})");
            Assert.AreEqual(1, box.Traversal.TraversalCount);
            Assert.AreEqual(back ? Back : Front, box.Traversal.LastSource);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(room, box.Room.RoomId);
            Assert.IsFalse(box.IsSliding, "no ice on the far side");
        }

        /// <summary>The player is on the open front side, so StandingDoor switched the sealed back film's collider off.</summary>
        [UnityTest]
        public IEnumerator Box_AtASealedFace_IsHeld_EvenWhileThePlayersRuleOpensThatFilm([Values(false, true)] bool slide)
        {
            yield return LoadAndSettle();
            MovableBody box = MakeBox(new Vector3(0f, 0f, -2.5f));
            if (slide) MakeIce(new Vector3(0f, 0f, -1f), new Vector2(1.6f, 2f));
            ParkPlayer(front: true);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(StandingDoorFace.Front, Door.PlayerSide);
            Assert.IsFalse(Door.BackCollider.enabled, "precondition: the back film does not collide");
            if (slide)
            {
                yield return ScriptedPush(box, Vector3.forward, () => box.IsSliding, 3f);
                Assert.IsTrue(box.IsSliding);
                yield return WaitUntil(() => !box.IsSliding, 4f);
            }
            else yield return ScriptedPush(box, Vector3.forward, () => false, 3f);
            Assert.IsFalse(box.IsSliding);
            Assert.AreEqual(-0.53f, Z(box), 0.01f, "stopped at the back film");
            Assert.AreEqual(0, box.Traversal.TraversalCount);
            Assert.AreEqual("Room_Y", box.Room.RoomId);
            yield return ScriptedPush(box, Vector3.back, () => Z(box) < -1.5f, 3f);
            Assert.Less(Z(box), -1.5f, "free to move away again");
        }

        [UnityTest]
        public IEnumerator Box_BlockedExit_StaysOnItsSide_ThenGoesThrough_AndComesBackOnTheSameSide()
        {
            yield return LoadAndSettle();
            ParkPlayer(front: false);
            MovableBody blocker = MakeBox(new Vector3(30f, 0f, -2.4f), "Box_Blocker");
            MovableBody box = MakeBox(new Vector3(0f, 0f, 2f));
            yield return WaitSeconds(0.4f);
            // Connected but closed to this box while the exit is blocked; the open film has no collider at all.
            float min = float.PositiveInfinity;
            yield return ScriptedPush(box, Vector3.back, () => { min = Mathf.Min(min, Z(box)); return false; }, 4f);
            Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, box.Traversal.LastRejection);
            Assert.Greater(min, 0f, "never past the plane");
            Assert.Less(min, 0.2f, "reached the open doorway (the sealed back film does not stop it)");
            Assert.AreEqual(0, box.Traversal.TraversalCount);
            Assert.AreEqual(StandingDoorFace.Front, ObjectTraversal.SideOf(Door, box.transform.position));

            Object.Destroy(blocker.gameObject);
            yield return null;
            yield return ScriptedPush(box, Vector3.back, () => box.Room.RoomId == "Room_K", 4f);
            Assert.AreEqual("Room_K", box.Room.RoomId);

            // Away from K_01 (re-arms), then back out of the front face.
            yield return WaitSeconds(0.3f);
            yield return ScriptedPush(box, Vector3.forward, () => box.Traversal.IsArmed("Socket_K_01"), 4f);
            Assert.IsTrue(box.Traversal.IsArmed("Socket_K_01"));
            yield return ScriptedPush(box, Vector3.back, () => box.Room.RoomId == "Room_Y", 4f);
            Assert.AreEqual("Room_Y", box.Room.RoomId);
            Assert.AreEqual(StandingDoorFace.Front, ObjectTraversal.SideOf(Door, box.transform.position), "out of the front face");
            Assert.IsFalse(box.Traversal.IsArmed(Front), "disarmed until it leaves the doorway");
            yield return WaitSeconds(0.3f);
            yield return ScriptedPush(box, Vector3.back, () => false, 1.5f);
            Assert.AreEqual("Room_Y", box.Room.RoomId);
            Assert.AreEqual(0.53f, Z(box), 0.02f, "held in front of the disarmed face");
        }

        [UnityTest]
        public IEnumerator Box_Side_FollowsLoadUndoResetAndNudge_AndNothingLeaksThroughThePlane()
        {
            yield return LoadAndSettle();
            yield return LinkBackToG();
            ParkPlayer(front: true);
            MovableBody box = MakeBox(new Vector3(0f, 0f, -2f));
            yield return WaitSeconds(0.4f);
            RoomShell yard = Graph.RoomOf(Front);
            float y = box.transform.position.y;
            void Expect(StandingDoorFace side, string after)
            {
                Assert.AreEqual(side, ObjectTraversal.SideOf(Door, box.transform.position), after);
                Assert.AreEqual(side == StandingDoorFace.Front, ObjectTraversal.FacesBody(Front, box.transform.position), after);
                Assert.AreEqual(side == StandingDoorFace.Back, ObjectTraversal.FacesBody(Back, box.transform.position), after);
            }

            Expect(StandingDoorFace.Back, "start");
            MovableBody.Snapshot undo = box.TakeSnapshot();
            box.PlaceSaved(new Vector3(0f, y, 2f), Quaternion.identity, yard);
            Expect(StandingDoorFace.Front, "saved load");
            box.RestoreSnapshot(undo);
            Expect(StandingDoorFace.Back, "Undo");
            box.ApplyNudge(new Vector3(0f, y, 1.5f));
            Expect(StandingDoorFace.Front, "nudge");
            box.ResetToInitial();
            Expect(StandingDoorFace.Back, "Reset");

            // Loaded right in front of the open front face: crossings are not judged in that frame, so it must be held.
            box.PlaceSaved(new Vector3(0f, y, 0.02f), Quaternion.identity, yard);
            yield return WaitUntil(() => box.IsGrounded, 1f);
            Assert.AreEqual("Room_Y", box.Room.RoomId);
            MovableBody.Snapshot near = box.TakeSnapshot();
            box.RestoreSnapshot(near); // grounded, and no crossing is judged in this frame
            box.TryPush(Vector3.back, 0.1f);
            Assert.AreEqual("Room_Y", box.Room.RoomId);
            Assert.Greater(Z(box), 0f, "held on its side");
            yield return null;
            yield return ScriptedPush(box, Vector3.back, () => box.Room.RoomId != "Room_Y", 2f);
            Assert.AreEqual("Room_K", box.Room.RoomId, "then through its own face, not out of the back");

            // A nudge may not carry a box through the opening: a made-up exit on the front side pushing 1.5 m towards −Z.
            box.PlaceSaved(new Vector3(0f, y, 1f), Quaternion.identity, yard);
            yield return WaitSeconds(0.2f);
            var exit = new DoorFrame(new Vector3(0f, 1.1f, 2f), Quaternion.LookRotation(Vector3.forward), 2.2f, 2.2f, 0.2f,
                Vector3.down, Vector3.zero);
            var exitCenter = new Vector3(0f, 1.1f, 1.4f);
            Assert.IsFalse(box.TryPlanNudge(exit, exitCenter, new Vector3(1.1f, 1.1f, 1.2f), Quaternion.identity, out _),
                "1.5 m would come out behind the door");
            Assert.IsTrue(box.TryPlanNudge(exit, exitCenter, new Vector3(1.1f, 1.1f, 0.5f), Quaternion.identity, out Vector3 to));
            Assert.AreEqual(StandingDoorFace.Front, ObjectTraversal.SideOf(Door, to), "a short nudge stays on its side");

            // In line with the open door, the yard's own bounds are not relaxed.
            Vector3 clamped = box.Traversal.Clamp(yard, new Vector3(0f, y, -8.3f), new Vector3(0f, y, -7.4f), out _);
            Assert.AreEqual(-7.5f, clamped.z, 1e-3f, "room bound");
        }

        [UnityTest]
        public IEnumerator BoxSliding_CountsOnlyTheFaceOnItsSide()
        {
            yield return LoadAndSettle();
            yield return LinkBackToG();
            ParkPlayer(front: true);
            MakeIce(new Vector3(0f, 0f, 2f), new Vector2(1.6f, 3f));  // z 0.5 … 3.5
            MakeIce(new Vector3(0f, 0f, -2f), new Vector2(1.6f, 3f)); // z −3.5 … −0.5
            MovableBody box = MakeBox(new Vector3(0f, 0f, 4.3f));
            yield return WaitSeconds(0.4f);
            MethodInfo sliding = typeof(RoomRotationTransaction).GetMethod("IsBodySliding", BindingFlags.NonPublic | BindingFlags.Static);
            bool Towards(string socket) => (bool)sliding.Invoke(null, new object[] { Graph.RoomOf(socket) });

            yield return ScriptedPush(box, Vector3.back, () => box.IsSliding, 3f);
            Assert.IsTrue(box.IsSliding);
            Assert.IsTrue(Towards("Socket_K_01"), "front side, heading for the front face -> K");
            Assert.IsFalse(Towards("Socket_G_01"), "not G: that face is on the other side");

            box.PlaceSaved(new Vector3(0f, box.transform.position.y, -4.3f), Quaternion.identity, Graph.RoomOf(Front));
            yield return WaitSeconds(0.3f);
            yield return ScriptedPush(box, Vector3.forward, () => box.IsSliding, 3f);
            Assert.IsTrue(box.IsSliding);
            Assert.IsTrue(Towards("Socket_G_01"), "back side, heading for the back face -> G");
            Assert.IsFalse(Towards("Socket_K_01"));
        }

        /// <summary>
        /// A slide step that ends within HoldSide's 1 mm band short of the plane is a crossing: before the fix the hold
        /// shortened the step, the slide stopped, and the box sat in the doorway for good (chapter 6 robot, 2026-12-04).
        /// </summary>
        [UnityTest]
        public IEnumerator BoxSliding_StepEndingJustShortOfThePlane_StillGoesThrough()
        {
            yield return LoadAndSettle();
            ParkPlayer(front: false);
            MakeIce(new Vector3(0f, 0f, 2f), new Vector2(1.6f, 4f)); // z 0 … 4
            MovableBody box = MakeBox(new Vector3(0f, 0f, 3f));
            yield return WaitSeconds(0.4f);
            yield return ScriptedPush(box, Vector3.back, () => box.IsSliding, 3f);
            Assert.IsTrue(box.IsSliding);
            // One step of known length that ends 0.5 mm in front of the plane (front face open: Y_01 <-> K_01).
            const float dt = 0.01f;
            float step = box.SlideVelocity.magnitude * dt;
            box.transform.position = new Vector3(0f, box.transform.position.y, 0.0005f + step);
            Physics.SyncTransforms();
            box.Simulate(dt);
            yield return WaitUntil(() => box.Room.RoomId == "Room_K", 2f);
            Assert.AreEqual("Room_K", box.Room.RoomId, $"through the front face (at {box.transform.position})");
            Assert.AreEqual(1, box.Traversal.TraversalCount);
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
