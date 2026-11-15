using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch4 S5 (Big-level systems §3.2 / §5.2) on <c>Sandbox_Zones_01</c>: scanner location line, zone banner, light
    /// progress per zone and the progress lamp, the floor-plan page (Tab: list → plan → closed) and its text mirror,
    /// visited rooms through a checkpoint, both languages.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class WayfindingPlayTests : LevelRobotFixture
    {
        protected override string SceneName => ZoneRobot.Level;

        static readonly Vector3 HubFeet = new Vector3(0f, 0f, -3f);
        static readonly Vector3 EntryFeet = new Vector3(18f, 0f, 0f);
        static readonly Vector3 GateFeet = new Vector3(-8.5f, 0f, 14f);
        static readonly Vector3 BeamFeet = new Vector3(16.5f, 0f, -11.5f);

        ZoneRobot m_Robot;

        static ZoneProgress Progress => Object.FindAnyObjectByType<ZoneProgress>();
        static ProgressLamp Lamp => Object.FindAnyObjectByType<ProgressLamp>();
        static CheckpointDirector Checkpoints => Object.FindAnyObjectByType<CheckpointDirector>();
        static string Zone(string id) => UiText.Get("zone.sandbox." + id.ToLowerInvariant());
        static string Location(string zone, string room) => UiText.Get("scanner.location", zone, room);
        static string FirstLine(string text) => text.Split('\n')[0];

        public override void TearDown()
        {
            if (m_Robot != null) Object.Destroy(m_Robot.gameObject);
            UiText.Language = UiLanguage.English;
            base.TearDown();
        }

        static IEnumerator TeleportTo(Vector3 feet)
        {
            Motor.Teleport(feet, Quaternion.identity);
            yield return WaitSeconds(0.3f);
        }

        IEnumerator OpenListPage()
        {
            if (!Scanner.Open) yield return Tap(m_Keyboard.tabKey);
            Assert.IsTrue(Scanner.Open);
            Assert.AreEqual(ScannerPage.List, Scanner.Page);
            yield return WaitSeconds(0.25f);
        }

        [UnityTest]
        public IEnumerator LocationLine_AndZoneBanner_FollowThePlayer_OncePerZoneEntry()
        {
            yield return LoadAndSettle();
            Assert.IsTrue(Scanner.Zoned);
            Assert.AreEqual(0, Hud.ZoneBannerCount, "no banner for the starting zone");
            Assert.AreEqual("", Hud.ZoneBannerText);
            yield return OpenListPage();
            Assert.AreEqual(Location(Zone("Z1"), UiText.Get("room.sandbox.hub")), FirstLine(Scanner.Text));
            Assert.AreEqual("Hub · Main Hall", Location(Zone("Z1"), UiText.Get("room.sandbox.hub")), "English copy");

            yield return TeleportTo(EntryFeet);
            Assert.AreEqual(1, Hud.ZoneBannerCount);
            Assert.AreEqual(Zone("Z3"), Hud.ZoneBannerText);
            Assert.AreEqual("East Wing", Hud.ZoneBannerText);
            Assert.Less(Hud.ZoneBannerOpacity, 1f, "fading in");
            Assert.AreEqual(Location(Zone("Z3"), "E3"), FirstLine(Scanner.Text), "unnamed room: its short id");

            // Another room of the same zone: the location line follows, no new banner.
            yield return TeleportTo(BeamFeet);
            Assert.AreEqual(Location(Zone("Z3"), UiText.Get("room.sandbox.beam")), FirstLine(Scanner.Text));
            Assert.AreEqual(1, Hud.ZoneBannerCount);
            yield return WaitSeconds(2f);
            Assert.AreEqual("", Hud.ZoneBannerText, "gone after 2 s");
            Assert.AreEqual(0f, Hud.ZoneBannerOpacity);

            // Reduced motion: no fade, just on.
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return TeleportTo(GateFeet);
            Assert.AreEqual(2, Hud.ZoneBannerCount);
            Assert.AreEqual(Zone("Z2"), Hud.ZoneBannerText);
            Assert.AreEqual(1f, Hud.ZoneBannerOpacity);
            Assert.AreEqual(Location(Zone("Z2"), "GATE"), FirstLine(Scanner.Text));

            // Chinese: banner and location line retranslate at once.
            UiText.Language = UiLanguage.Chinese;
            yield return WaitSeconds(0.25f);
            Assert.AreEqual("北翼", Hud.ZoneBannerText);
            Assert.AreEqual("北翼 · GATE", FirstLine(Scanner.Text));
            yield return TeleportTo(HubFeet);
            Assert.AreEqual(3, Hud.ZoneBannerCount);
            Assert.AreEqual("大厅", Hud.ZoneBannerText);
            Assert.AreEqual("大厅 · 门厅", FirstLine(Scanner.Text));
            Assert.LessOrEqual(Scanner.RowCount, ScannerView.MaxRows);
        }

        [UnityTest]
        [AllowStuck("the box parks under the sun-room skylight, which switches the goal door off")]
        public IEnumerator ZoneProgress_FollowsTheBeams_TheLampFollows_AndAZoneResetBringsItBack()
        {
            yield return LoadAndSettle();
            ZoneProgress progress = Progress;
            ProgressLamp lamp = Lamp;
            Assert.IsNotNull(progress, "zoned level has ZoneProgress");
            Assert.IsNotNull(lamp, "Sandbox_Zones_01 has a progress lamp");
            Assert.IsTrue(progress.HasBeams);
            CollectionAssert.AreEqual(new[] { "Z2", "Z3" }, progress.ReachedZones(), "Sky_Cube (Z2) and Sky_Beam (Z3)");
            Assert.AreEqual("Z1:off Z2:on Z3:on", lamp.StateText);
            Assert.IsNull(lamp.GetComponentInChildren<Collider>(), "presentation only");
            Assert.AreEqual(3, lamp.Count);
            yield return OpenListPage();
            string both = Zone("Z2") + UiText.Get("scanner.separator") + Zone("Z3");
            StringAssert.Contains(UiText.Get("scanner.sun", both), Scanner.Text);
            Assert.AreEqual("Sunlight: reaches North Wing, East Wing", UiText.Get("scanner.sun", both));

            int raised = 0;
            progress.Changed += () => raised++;

            // A box under Sky_Beam stops the light on the box, still in the sun room: Z3 stays reached.
            MovableBody box = MovableBody.All.Single(b => b.Id == "Box_Annex");
            RoomShell beamRoom = Graph.Rooms.Single(r => r.RoomId == "Room_BEAM");
            box.PlaceSaved(new Vector3(19f, 0.5f, -9f), Quaternion.identity, beamRoom);
            yield return WaitSeconds(0.5f);
            Assert.IsFalse(Object.FindObjectsByType<NullSpace.Puzzles.LightSensor>(FindObjectsSortMode.None).Single().IsActive, "the box shades the sensor");
            Assert.IsTrue(progress.LightReached("Z3"), "the light still ends in a Z3 room");
            Assert.AreEqual(0, raised, "nothing changed at zone level");

            // Turning the cube X+ puts its skylight on a wall: no light enters Z2 any more.
            yield return TeleportTo(ZoneRobot.CubeCenterFeet);
            var go = new GameObject("ZoneRobot");
            m_Robot = go.AddComponent<ZoneRobot>();
            yield return WaitUntil(() => m_Robot.Ready, 3f);
            yield return m_Robot.Turn(RotationAxis.X, +1);
            Assert.IsFalse(m_Robot.Failed, m_Robot.FailReason);
            yield return WaitUntil(() => !progress.LightReached("Z2"), 2f);
            Assert.IsFalse(progress.LightReached("Z2"), "cube skylight turned away from the sun");
            Assert.AreEqual(1, raised);
            Assert.AreEqual("Z1:off Z2:off Z3:on", lamp.StateText);
            yield return WaitSeconds(0.25f);
            StringAssert.Contains(UiText.Get("scanner.sun", Zone("Z3")), Scanner.Text);

            yield return m_Robot.Turn(RotationAxis.X, -1);
            Assert.IsFalse(m_Robot.Failed, m_Robot.FailReason);
            yield return WaitUntil(() => progress.LightReached("Z2"), 2f);
            Assert.IsTrue(progress.LightReached("Z2"), "turned back");
            Assert.AreEqual(2, raised);
            Assert.AreEqual("Z1:off Z2:on Z3:on", lamp.StateText);

            // Away again, then reset Z2 from inside the cube: the cube's pose comes back and so does the light.
            yield return m_Robot.Turn(RotationAxis.X, +1);
            yield return WaitUntil(() => !progress.LightReached("Z2"), 2f);
            Assert.IsFalse(progress.LightReached("Z2"));
            Assert.AreEqual(3, raised);
            m_Robot.Released = true;
            yield return WaitUntil(() => m_Robot.Passed.HasValue, 2f);
            Object.Destroy(m_Robot.gameObject);
            m_Robot = null;
            Assert.AreEqual("Z2", Checkpoints.CurrentZone);
            string resetZone = null;
            Puzzle.ZoneReset += z => resetZone = z;
            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => resetZone != null && !Puzzle.ResetPending, 3f);
            Assert.AreEqual("Z2", resetZone);
            yield return WaitUntil(() => progress.LightReached("Z2"), 2f);
            Assert.IsTrue(progress.LightReached("Z2"), "zone reset restored the cube");
            Assert.AreEqual("Z1:off Z2:on Z3:on", lamp.StateText);
            Assert.AreEqual(4, raised);
        }

        [UnityTest]
        public IEnumerator FloorPlan_TogglesWithTab_ShowsOnlyKnownRooms_HighlightsTheCurrentRoom_AndLinks()
        {
            yield return LoadAndSettle();
            var go = new GameObject("ZoneRobot");
            m_Robot = go.AddComponent<ZoneRobot>();
            yield return WaitUntil(() => m_Robot.Ready, 3f);
            yield return m_Robot.CrossAndStop("Socket_Hub_z3", "Room_E3");
            Assert.IsFalse(m_Robot.Failed, m_Robot.FailReason);
            yield return m_Robot.Go(new Vector3(18f, 0f, -2f));
            yield return m_Robot.CrossInto("Socket_Entry_lab", "Room_BEAM");
            Assert.IsFalse(m_Robot.Failed, m_Robot.FailReason);
            m_Robot.Released = true;
            yield return WaitUntil(() => m_Robot.Passed.HasValue, 2f);
            Object.Destroy(m_Robot.gameObject);
            m_Robot = null;
            Motor.GetComponent<NullSpace.Player.PlayerInputController>().enabled = true;
            yield return null;
            Assert.AreEqual("Room_BEAM", RoomName);

            yield return OpenListPage();
            StringAssert.Contains(UiText.Get("scanner.mapHintList", Motor.GetComponent<NullSpace.Player.PlayerInputController>().BindingLabel("Scan")), Scanner.Text);
            Assert.AreEqual("", Scanner.MapText);
            yield return Tap(m_Keyboard.tabKey);
            Assert.AreEqual(ScannerPage.Map, Scanner.Page);
            Assert.IsTrue(Scanner.ShowingMap);
            yield return WaitSeconds(0.25f);

            RoomVisitLog visits = Object.FindAnyObjectByType<RoomVisitLog>();
            CollectionAssert.AreEquivalent(new[] { "Room_HUB", "Room_E3", "Room_BEAM" }, visits.Visited);
            string map = Scanner.MapText;
            string[] lines = map.Split('\n');
            Assert.AreEqual("storey 2/2 y=0.0", lines[0], map);
            StringAssert.Contains("room HUB zone=Z1\n", map + "\n");
            StringAssert.Contains("room E3 zone=Z3\n", map + "\n");
            StringAssert.Contains("room BEAM zone=Z3 current\n", map + "\n");
            Assert.AreEqual(1, lines.Count(l => l.EndsWith(" current")), "one highlighted room");
            // Every other room is drawn exactly when one of its doors is discovered (never just because it exists).
            foreach (RoomShell room in Graph.Rooms.Where(r => r.RoomId != "Room_PIT"))
            {
                bool known = visits.IsVisited(room.RoomId) || G.Sockets.Any(s => s.RoomId == room.RoomId && s.IsDiscovered);
                string label = LevelNames.ShortRoomId(room.RoomId);
                Assert.AreEqual(known, lines.Any(l => l.StartsWith($"room {label} ")), $"{label} drawn = {known}\n{map}");
            }
            Assert.IsFalse(map.Contains("room PIT"), "the pit is another storey and unseen");
            Assert.IsFalse(map.Contains("room ANNEX"), "never seen");
            string beamIn = RoomGraphManager.ShortName("Socket_Beam_in"), entryLab = RoomGraphManager.ShortName("Socket_Entry_lab");
            StringAssert.Contains($"link {beamIn} -> {entryLab}", map, "the door we came through, to a drawn room");
            string beamX = RoomGraphManager.ShortName("Socket_Beam_x");
            Assert.IsTrue(lines.Any(l => l.StartsWith($"link {beamX} -> ")), "the linked east door is drawn too");
            Assert.AreEqual(2, lines.Count(l => l.StartsWith("link ")), "only the current room's linked doors");
            Assert.IsNotNull(Scanner.Plan);
            Assert.AreEqual(1, Scanner.Plan.Storey);

            // Storey down (the pit's storey: nothing known there), then back up with the D-pad.
            Scanner.OnCycle(-1);
            yield return WaitSeconds(0.25f);
            Assert.AreEqual("storey 1/2 y=-4.0", Scanner.MapText);
            var pad = InputSystem.AddDevice<Gamepad>();
            Press(pad.dpad.right);
            yield return null;
            Release(pad.dpad.right);
            yield return WaitSeconds(0.25f);
            StringAssert.StartsWith("storey 2/2", Scanner.MapText, "RotateCycle (D-pad right) = one storey up");

            // Header rows in both languages.
            StringAssert.Contains(UiText.Get("scanner.map.storey", 2, 2), Scanner.Text);
            UiText.Language = UiLanguage.Chinese;
            yield return WaitSeconds(0.25f);
            StringAssert.Contains("平面图 · 第 2 层 / 共 2 层", Scanner.Text);
            StringAssert.StartsWith("东翼 · 日光室", Scanner.Text);
            UiText.Language = UiLanguage.English;

            // Third Tab closes the scanner (and the plan).
            yield return Tap(m_Keyboard.tabKey);
            Assert.IsFalse(Scanner.Open);
            Assert.AreEqual(ScannerPage.List, Scanner.Page);
            yield return null;
            Assert.IsFalse(Scanner.ShowingMap);
            Assert.AreEqual("", Scanner.MapText);
        }

        [UnityTest]
        public IEnumerator VisitedRooms_AreSavedWithTheCheckpoint_AndRestoredOnLoad()
        {
            yield return LoadAndSettle();
            var go = new GameObject("ZoneRobot");
            m_Robot = go.AddComponent<ZoneRobot>();
            yield return WaitUntil(() => m_Robot.Ready, 3f);
            yield return m_Robot.CrossAndStop("Socket_Hub_z3", "Room_E3");
            int saves = Checkpoints.SaveCount;
            yield return m_Robot.Go(EntryFeet);
            Assert.IsFalse(m_Robot.Failed, m_Robot.FailReason);
            yield return WaitUntil(() => Checkpoints.SaveCount > saves, 2f);
            Assert.AreEqual("cp_z3", Checkpoints.LastCheckpoint);
            CollectionAssert.AreEqual(new[] { "Room_E3", "Room_HUB" }, Checkpoints.LastSaved.visited);
            CollectionAssert.AreEqual(new[] { "Room_E3", "Room_HUB" }, WorldSnapshot.FromJson(Checkpoints.LastSaved.ToJson()).visited);
            m_Robot.Released = true;
            yield return WaitUntil(() => m_Robot.Passed.HasValue, 2f);
            Object.Destroy(m_Robot.gameObject);
            m_Robot = null;

            yield return LoadAndSettle();
            Assert.AreEqual("cp_z3", Checkpoints.LoadedCheckpoint);
            RoomVisitLog visits = Object.FindAnyObjectByType<RoomVisitLog>();
            Assert.IsTrue(visits.IsVisited("Room_HUB"), "restored from the checkpoint (the player now stands in E3)");
            Assert.IsTrue(visits.IsVisited("Room_E3"));

            // Restart level forgets them (like discovery).
            Puzzle.RequestRestart();
            yield return WaitUntil(() => !Puzzle.ResetPending && RoomName == "Room_HUB", 3f);
            yield return WaitSeconds(0.3f);
            CollectionAssert.AreEquivalent(new[] { "Room_HUB" }, visits.Visited);
        }
    }
}
