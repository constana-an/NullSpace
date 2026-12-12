using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Level 03 THE CONNECTION (Levels_v0.2 §3). H 8×4×8 at the origin (spawn (0,0,−1.5), red H_01 north z = 4.125,
    /// windows east / west); L 6×4×6 at (8,0,0) (L_01 east x = 11.125, windows west + north); D 6×4×6 at (−8,0,0)
    /// (D_01 west x = −11.125, window east); X 8×4×8 at (8,0,12) (X_01 north z = 16.125, window south).
    /// Everything starts sealed; abilities: scan + connect.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Level03PlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_03_Connection";
        static readonly Vector3 SpawnFeet = new Vector3(0f, 0f, -1.5f);
        static readonly string[] Sockets = { "Socket_H_01", "Socket_L_01", "Socket_D_01", "Socket_X_01" };

        static void AssertStartState()
        {
            foreach (string s in Sockets)
            {
                Assert.IsTrue(G.IsSealed(s), $"{s} sealed");
                Assert.IsTrue(Graph.IsMembraneSolid(s), $"{s} solid");
            }
            Assert.IsTrue(G.Socket("Socket_H_01").IsDiscovered, "H_01 known (own room)");
            Assert.IsFalse(G.Socket("Socket_L_01").IsDiscovered, "discovery reset");
            Assert.IsFalse(G.Socket("Socket_D_01").IsDiscovered);
            Assert.IsFalse(G.Socket("Socket_X_01").IsDiscovered);
            Assert.AreEqual("Room_H", RoomName);
            AssertAtSpawn(SpawnFeet, Vector3.forward);
        }

        /// <summary>§3.5 step 1: L_01 and D_01 through two panes each, from the middle of H.</summary>
        [UnityTest]
        public IEnumerator NoTarget_ExplainsExitThenSpotThroughGlassAndRetry()
        {
            yield return LoadAndSettle();
            yield return WalkTo(new Vector3(0f, 0f, 1.6f));
            yield return AimAt(Graph.FrameOf("Socket_H_01").Center);
            yield return Tap(m_Keyboard.cKey);
            yield return Tap(m_Keyboard.rKey);
            yield return WaitSeconds(.15f);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            StringAssert.Contains("EXIT SELECTION", Hud.ToastText);
            StringAssert.Contains("WINDOW", Hud.ToastText);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            yield return WalkTo(new Vector3(1f, 0f, 0f));
            yield return Discover("Socket_L_01");
            yield return WalkTo(new Vector3(0f, 0f, 1.6f));
            yield return AimAt(Graph.FrameOf("Socket_H_01").Center);
            yield return Tap(m_Keyboard.cKey);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(ConnectMode.SelectTarget, Connect.Mode);
            Assert.AreEqual("Socket_L_01", Connect.Target);
        }

        IEnumerator DiscoverSideDoors()
        {
            yield return WalkTo(new Vector3(1.5f, 0f, 0f));
            yield return Discover("Socket_L_01");
            yield return Discover("Socket_D_01");
        }

        IEnumerator HToL()
        {
            yield return WalkTo(new Vector3(0f, 0f, 2f));
            yield return ConnectByInput("Socket_H_01", "Socket_L_01");
            yield return WalkThrough(new Vector3(0f, 0f, 6f), Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_L", RoomName);
        }

        [UnityTest]
        public IEnumerator MainSolution_ByInput_LinkToLookout_SpotExit_Relink_ToExit_ThenAdvanceToLevel04()
        {
            yield return LoadAndSettle();
            AssertStartState();
            yield return AssertLocked(m_Keyboard.qKey, PlayerVerb.Rotate);
            StringAssert.DoesNotContain("CONNECT", Hud.TutorialText);

            yield return DiscoverSideDoors();
            yield return WaitSeconds(0.1f);
            StringAssert.Contains("CONNECT", Hud.TutorialText, "§3.5 step 2: connect hint once a red door is seen");
            Assert.IsFalse(G.Socket("Socket_X_01").IsDiscovered, "the exit door is not visible from H");

            // Error route "link straight to the exit": X_01 is not offered — only discovered red doors are.
            yield return WalkTo(new Vector3(0f, 0f, 2f));
            yield return AimAt(Graph.FrameOf("Socket_H_01").Center);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual("", Hud.TutorialText, "connect hint gone once used");
            yield return Tap(m_Keyboard.rKey);
            CollectionAssert.AreEqual(new[] { "Socket_D_01", "Socket_L_01" }, Connect.Targets.ToArray());
            for (int i = 0; i < Connect.Targets.Count && Connect.Target != "Socket_L_01"; i++) yield return Tap(m_Keyboard.dKey);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual("Socket_L_01", G.PartnerOf("Socket_H_01"));
            StringAssert.Contains("connect level=Level_03_Connection source=H_01 target=L_01 result=ok", Log.LastLine);
            Assert.IsFalse(Graph.IsMembraneSolid("Socket_H_01"), "H_01 open");
            Camera.SetPitch(0f);

            // Step 3: through, out of L_01 facing west toward H's window.
            yield return WalkThrough(new Vector3(0f, 0f, 6f), 1);
            Assert.AreEqual("Room_L", RoomName);
            Assert.Greater(Vector3.Dot(Motor.transform.forward, Vector3.left), 0.95f, "facing west");

            // Step 4: X_01 through L's north window and X's south window.
            yield return WalkTo(new Vector3(8f, 0f, 1.5f));
            yield return Discover("Socket_X_01");

            // Step 5: relink from the room we are in. Replacement: H_01 is sealed now.
            yield return ConnectByInput("Socket_L_01", "Socket_X_01");
            Assert.IsTrue(G.IsSealed("Socket_H_01"), "replace, not swap");
            StringAssert.Contains("sealed=H_01", Log.LastLine);
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.3f);
            StringAssert.Contains("L-1   RED", Scanner.Text);
            StringAssert.Contains("-> X-1", Scanner.Text);
            StringAssert.Contains("H-1   RED", Scanner.Text);
            StringAssert.Contains("SEALED", Scanner.Text);
            yield return Tap(m_Keyboard.tabKey);

            // Step 6 (and error route "connections swap"): L_01 now leads to X, not back to H.
            yield return WalkThrough(new Vector3(13f, 0f, 0f), 2);
            Assert.AreEqual("Room_X", RoomName);

            // Completing 03 unlocks 04 and the level flow opens it.
            yield return WalkOntoGoal();
            Assert.AreEqual(2, Puzzle.Connects);
            yield return ExpectAdvanceTo("Level_04_Gravity");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted("Level_03_Connection"));
            Assert.IsTrue(GameProgress.Current.IsUnlocked("Level_04_Gravity"));
            Assert.AreEqual("Level_04_Gravity", GameProgress.Current.CurrentLevel);
        }

        [UnityTest]
        public IEnumerator Alternative_BackToH_RelinkH01ToX01_ThroughToExit_ThenReset()
        {
            yield return LoadAndSettle();
            yield return DiscoverSideDoors();
            yield return HToL();
            yield return WalkTo(new Vector3(8f, 0f, 1.5f));
            yield return Discover("Socket_X_01");

            // Back to H through L_01 (still linked to H_01), relink H_01 → X_01 there.
            yield return WalkThrough(new Vector3(13f, 0f, 0f), 2);
            Assert.AreEqual("Room_H", RoomName);
            yield return WalkTo(new Vector3(0f, 0f, 1.5f));
            yield return ConnectByInput("Socket_H_01", "Socket_X_01");
            Assert.IsTrue(G.IsSealed("Socket_L_01"), "L_01 sealed by the replacement");
            yield return WalkThrough(new Vector3(0f, 0f, 6f), 3);
            Assert.AreEqual("Room_X", RoomName, "reached the exit room the other way");

            yield return ResetByKey();
            AssertStartState();
        }

        [UnityTest]
        public IEnumerator Trap_LinkToStorageFirst_RelinkFromD_ContinueThroughL_ThenReset()
        {
            yield return LoadAndSettle();
            yield return DiscoverSideDoors();
            yield return WalkTo(new Vector3(0f, 0f, 2f));
            yield return ConnectByInput("Socket_H_01", "Socket_D_01");
            yield return WalkThrough(new Vector3(0f, 0f, 6f), 1);
            Assert.AreEqual("Room_D", RoomName, "dead end: the storage room");
            Assert.Greater(Vector3.Dot(Motor.transform.forward, Vector3.right), 0.95f, "out of D_01 facing east");

            // Recovery: relink from the room you are in (H_01 gets sealed, which does not matter).
            yield return WalkTo(new Vector3(-8f, 0f, 0f));
            yield return ConnectByInput("Socket_D_01", "Socket_L_01");
            Assert.IsTrue(G.IsSealed("Socket_H_01"));
            yield return WalkThrough(new Vector3(-13f, 0f, 0f), 2);
            Assert.AreEqual("Room_L", RoomName, "back on the main route");
            yield return WalkTo(new Vector3(8f, 0f, 1.5f));
            yield return Discover("Socket_X_01");

            yield return ResetByKey();
            AssertStartState();
        }

        /// <summary>Playtest 2026-12-07: outside CONNECT, H's own red door under the crosshair glows; a red door of
        /// another room seen through H's window (L_01) cannot be picked from here, and after a short look the HUD says so
        /// once (not again within ThroughGlassRepeat).</summary>
        [UnityTest]
        public IEnumerator IdleCrosshair_OwnRedDoorGlows_RedDoorBehindGlassSaysSo()
        {
            yield return LoadAndSettle();
            var connect = Object.FindAnyObjectByType<ConnectController>();
            var hud = Object.FindAnyObjectByType<HUDController>();
            int told = 0;
            string toldId = null;
            connect.ThroughGlassAimed += id => { told++; toldId = id; };

            yield return WalkTo(new Vector3(1.5f, 0f, 0f));
            yield return AimAt(Graph.FrameOf("Socket_H_01").Center);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Socket_H_01", connect.IdleHintSocket, "H's own red door glows");
            Assert.IsNull(connect.ThroughGlassSocket);

            yield return AimAt(Graph.FrameOf("Socket_L_01").Center);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual("Socket_L_01", connect.ThroughGlassSocket, "L_01 is in sight through the window");
            Assert.IsNull(connect.IdleHintSocket, "not this room's door");
            Assert.AreEqual(0, told, "not before the dwell");
            yield return WaitSeconds(ConnectController.ThroughGlassDwell + 0.3f);
            Assert.AreEqual(1, told);
            Assert.AreEqual("Socket_L_01", toldId);
            Assert.AreEqual(UiText.Get("toast.throughGlass", RoomGraphManager.ShortName("Socket_L_01")), hud.ToastText);
            yield return WaitSeconds(1f);
            Assert.AreEqual(1, told, "once per look");
        }

        /// <summary>
        /// §3.3 sightline constraint: from anywhere in H (standing or at the top of a jump) no ray reaches X_01's
        /// opening through glass; L_01 and D_01 can be discovered. Uses the same test the gaze discovery runs, then a
        /// real dwell in the most promising spot.
        /// </summary>
        [UnityTest]
        public IEnumerator Sightline_X01_NeverVisibleFromH_L01AndD01Are()
        {
            yield return LoadAndSettle();
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            Assert.AreEqual("Room_H", RoomName);
            DoorFrame x01 = Graph.FrameOf("Socket_X_01");
            int rays = 0;
            foreach (float eyeY in new[] { 1.65f, 2.75f })
                for (float x = -3.6f; x <= 3.61f; x += 0.4f)
                    for (float z = -3.6f; z <= 3.61f; z += 0.4f)
                    {
                        var eye = new Vector3(x, eyeY, z);
                        for (int i = -1; i <= 1; i++)
                            for (int j = -1; j <= 1; j++)
                            {
                                Vector3 p = x01.Center + x01.Right * (i * x01.Width * 0.45f) + x01.Up * (j * x01.Height * 0.45f);
                                rays++;
                                Assert.AreNotEqual("Socket_X_01", gaze.FindGazedSocket(eye, (p - eye).normalized),
                                    $"X_01 must not be visible from H (eye {eye} -> {p})");
                            }
                    }
            Assert.Greater(rays, 6000);

            var centre = new Vector3(1.5f, 1.65f, 0f);
            Assert.AreEqual("Socket_L_01", gaze.FindGazedSocket(centre, (Graph.FrameOf("Socket_L_01").Center - centre).normalized));
            Assert.AreEqual("Socket_D_01", gaze.FindGazedSocket(centre, (Graph.FrameOf("Socket_D_01").Center - centre).normalized));

            // And a real look from H's east window toward X_01 for a full second: nothing.
            yield return WalkTo(new Vector3(3.3f, 0f, 1.2f));
            yield return AimAt(x01.Center);
            yield return WaitSeconds(1f);
            Assert.IsFalse(G.Socket("Socket_X_01").IsDiscovered);
            yield return DiscoverSideDoors();
        }
    }
}
