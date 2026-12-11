using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// 「雪宿」 expert review v2 (Documentation/Testing/Playtest_Ch6_ExpertReview_v2.md) regressions on
    /// <c>Level_C6_SnowInn</c>: the store's red door seen through the two windows from anywhere near the anteroom's
    /// entrance (§2-2), the third act's "water into the pool whose inlet is open" line (§2-3), and the exit hint shown on
    /// the gallery in front of the exit and taken down by the next act (§2-7).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC6SnowInnReviewV2PlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        static RoomShell Room(string id) => Graph.Rooms.Single(r => r.RoomId == id);

        IEnumerator IntoAct(int act, string via)
        {
            Assert.IsTrue(Puzzle.RequestActSwitch(act, via), $"switch to act {act}");
            yield return WaitUntil(() => Puzzle.ActSwitchCount == 1 && Puzzle.State == PuzzleState.Playing
                                         && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual(1, Puzzle.ActSwitchCount);
        }

        /// <summary>Teleports between far rooms would read as "walked off the exterior" (ExteriorBounds respawns).</summary>
        static void NoExteriorNet()
        {
            foreach (ExteriorBounds b in Object.FindObjectsByType<ExteriorBounds>(FindObjectsSortMode.None)) b.enabled = false;
        }

        /// <summary>
        /// Review v2 §2-2: from every standing spot within 1 m of the anteroom's entrance (STOREF_03, sampled on two rings),
        /// some ordinary view (within 45° of north, pitch −10°…+15°) puts the store's red door under the crosshair through
        /// both windows; then from the entrance itself the real gaze discovers it within 1 s.
        /// </summary>
        [UnityTest]
        public IEnumerator SteamStore_RedDoor_SeenThroughBothWindows_FromAroundTheEntrance()
        {
            yield return LoadAndSettle();
            yield return IntoAct(2, "Socket_BATH_01");
            const string door = "Socket_STORE_01";
            Assert.IsFalse(G.Socket(door).IsDiscovered, "not discovered at the start of the act");
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            Assert.IsNotNull(gaze);
            RoomShell fore = Room("Room_STOREF");
            Vector3 entrance = new Vector3(0f, 0f, -2f); // 1 m inside STOREF_03 (south wall at z = -3)
            var missed = new System.Collections.Generic.List<string>();
            int spots = 0;
            gaze.enabled = false;   // sampling only: the live gaze would discover the door half-way and hide it from the rest
            foreach (float r in new[] { 0f, 0.5f, 1f })
                for (int k = 0; k < (r == 0f ? 1 : 8); k++)
                {
                    float a = k * Mathf.PI / 4f;
                    Vector3 local = entrance + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (local.z < -2.6f) continue; // the wall (and the door's own reveal)
                    spots++;
                    Motor.Teleport(fore.transform.TransformPoint(local), Quaternion.identity);
                    yield return WaitSeconds(0.1f);
                    Assert.AreEqual("Room_STOREF", RoomName);
                    Vector3 eye = Camera.transform.position;
                    bool seen = false;
                    for (float yaw = -45f; yaw <= 45f && !seen; yaw += 1.5f)
                        for (float pitch = -10f; pitch <= 15f && !seen; pitch += 1.5f)
                        {
                            Vector3 dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                            seen = gaze.FindGazedSocket(eye, dir) == door;
                        }
                    if (!seen) missed.Add($"({local.x:F2}, {local.z:F2})");
                }
            gaze.enabled = true;
            Assert.IsFalse(G.Socket(door).IsDiscovered, "sampling discovers nothing");
            Assert.Greater(spots, 10);
            Assert.IsEmpty(missed, "spots near the entrance that cannot see " + door + ": " + string.Join(" ", missed));

            Motor.Teleport(fore.transform.TransformPoint(entrance), Quaternion.identity);
            yield return WaitSeconds(0.1f);
            yield return AimAt(Graph.FrameOf(door).Center);
            yield return WaitUntil(() => G.Socket(door).IsDiscovered, 1f);
            Assert.IsTrue(G.Socket(door).IsDiscovered, "discovered within 1 s from the entrance");
        }

        /// <summary>
        /// Review v2 §2-3 (D1): at dawn, turning the valve with the inlet still open fills the pool that never calms and
        /// sinks the float: the HUD says why and what to do. Turning it back, or the right order (inlet closed first),
        /// says nothing.
        /// </summary>
        [UnityTest]
        public IEnumerator Dawn_ValveWithTheInletOpen_SaysWhy()
        {
            yield return LoadAndSettle();
            yield return IntoAct(2, "Socket_BATH_01");
            WaterSystem water = WaterSystem.Find();
            Assert.IsTrue(water.Rules.IsOpen("Inlet_A"), "dawn starts with the inlet open");
            Assert.AreEqual("Pool_B", water.Rules.FullPool("Valve_POND"));
            // decision 2026-12-11: the brass plate on the stop lever glows with the line, until the inlet is closed
            InletPlaqueGlow glow = Object.FindObjectsByType<InletPlaqueGlow>(FindObjectsSortMode.None)
                .SingleOrDefault(g => g.InletId == "Inlet_A");
            Assert.IsNotNull(glow, "Inlet_A's valve plate has its glow");
            Renderer halo = glow.transform.Find("Glow").GetComponent<Renderer>();
            Assert.IsFalse(glow.Glowing, "dark before the hint");
            Assert.IsFalse(halo.enabled, "halo hidden before the hint");

            Assert.IsTrue(water.Turn("Valve_POND"));
            yield return WaitUntil(() => !water.Rules.IsMoving("Valve_POND"), 8f);
            yield return null;
            Assert.AreEqual("Pool_A", water.Rules.FullPool("Valve_POND"));
            Assert.AreEqual(1, water.FedPoolHintCount, "water into the fed pool: one line");
            Assert.AreEqual(UiText.Get(WaterSystem.FedPoolHintKey), Hud.ToastText);
            Assert.IsTrue(glow.Glowing, "the plate lights with the line");
            Assert.Greater(glow.Level, 0f);
            Assert.IsTrue(halo.enabled, "halo shown");
            Assert.IsTrue(glow.transform.Find("GlowLight").GetComponent<Light>().enabled, "plate light on");

            Assert.IsTrue(water.Turn("Valve_POND"));
            yield return WaitUntil(() => !water.Rules.IsMoving("Valve_POND"), 8f);
            Assert.AreEqual(1, water.FedPoolHintCount, "back into B: nothing to say");
            yield return WaitSeconds(InletPlaqueGlow.PulseSeconds + 0.2f); // past the pulse: the gentle glow
            Assert.IsTrue(glow.Glowing, "still glowing while the inlet is open");
            Assert.That(glow.Level, Is.InRange(0.3f, 0.55f), "gentle glow after the pulse");
            Assert.IsTrue(water.Toggle("Inlet_A"));
            Assert.IsFalse(water.Rules.IsOpen("Inlet_A"));
            yield return null;
            yield return null;
            Assert.IsFalse(glow.Glowing, "closing the inlet puts the plate out");
            Assert.IsFalse(halo.enabled, "halo hidden again");
            Assert.IsTrue(water.Turn("Valve_POND"));
            yield return WaitUntil(() => !water.Rules.IsMoving("Valve_POND"), 8f);
            Assert.AreEqual(1, water.FedPoolHintCount, "inlet closed first (the solution): nothing to say");
            Assert.IsFalse(glow.Glowing, "and the plate stays dark");
        }

        /// <summary>
        /// Review v2 §2-7: with the dusk side quest discovered and not finished, the exit hint waits for the gallery in
        /// front of POND_UP (not the raised float below it, 3 m from the door), and the night act takes it down.
        /// </summary>
        [UnityTest]
        public IEnumerator ExitHint_Dusk_OnTheGallery_NotTheFloat_ClearedByTheNextAct()
        {
            yield return LoadAndSettle();
            NoExteriorNet();
            ActDirector acts = ActDirector.Active;
            Assert.AreEqual("dusk", acts.CurrentId);
            Motor.Teleport(Room("Room_SIDE").transform.position, Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_SIDE", 2f);
            yield return WaitSeconds(0.3f); // the visit discovers the A1S side quest
            Assert.IsTrue(SideQuestDirector.Active.HasUnfinishedDiscovered("dusk"), "A1S discovered");

            foreach (PressurePlate p in Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None))
                if (p.Id == "Plate_LANE") p.GhostPressed = true; // the lane plate powers the act's exit
            WaterSystem water = WaterSystem.Find();
            Assert.IsTrue(water.Turn("Valve_POND"), "dusk: water into B lifts the float");
            yield return WaitUntil(() => !water.Rules.IsMoving("Valve_POND"), 8f);
            yield return WaitSeconds(2.5f); // the float rides up (0.25 m/s)
            Assert.AreEqual(0, water.FedPoolHintCount, "B has no inlet");
            Assert.IsTrue(Graph.IsTraversable("Socket_POND_UP"), "the exit is open");

            RoomShell pond = Room("Room_POND");
            Motor.Teleport(pond.transform.TransformPoint(new Vector3(5f, 1.72f, 4.1f)), Quaternion.identity); // float, north edge
            yield return WaitUntil(() => RoomName == "Room_POND", 2f);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0, acts.ExitHintCount, "on the float, under the gallery: not yet");

            Motor.Teleport(pond.transform.TransformPoint(new Vector3(5.5f, 2.52f, 5.6f)), Quaternion.identity); // gallery
            yield return WaitUntil(() => acts.ExitHintCount > 0, 2f);
            Assert.AreEqual(1, acts.ExitHintCount, "on the gallery in front of the exit");
            Assert.AreEqual(UiText.Get("hud.side.unfinished"), Hud.ToastText);

            Assert.IsTrue(Puzzle.RequestActSwitch(1, "Socket_UP_01"));
            yield return WaitUntil(() => Puzzle.ActSwitchCount == 1 && Puzzle.State == PuzzleState.Playing
                                         && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual("night", acts.CurrentId);
            Assert.AreNotEqual(UiText.Get("hud.side.unfinished"), Hud.ToastText, "the night does not keep the dusk's hint");
        }

        /// <summary>
        /// Review v2 §2-4 / §2-11: the courtyards' stone lanterns are dark at dusk and burn at night (a warm light in each
        /// fire box of COURT and YARD); the night's COURT snow around a lantern is lit by it.
        /// </summary>
        [UnityTest]
        public IEnumerator Night_TheCourtyardLanternsBurn()
        {
            SnowInnActLook look = SnowInnActLook.Active;
            Assert.IsNotNull(look, "the act look runs in the level");
            Assert.GreaterOrEqual(look.LanternCount, 4, "COURT N / NE / SE and YARD SE at least");
            Assert.Less(look.LanternIntensity, 0.01f, "dark at dusk");
            yield return IntoAct(1, "Socket_UP_01");
            yield return WaitUntil(() => !look.Transitioning, 6f);
            Assert.AreEqual(SnowInnActLook.LanternNight, look.LanternIntensity, 0.01f, "full at night");
            // the lights are DontSave (not written into a captured scene), which FindObjectsByType skips
            Light[] lit = Resources.FindObjectsOfTypeAll<Light>()
                .Where(l => l.name == "SnowInnNightLantern" && l.gameObject.scene.isLoaded && l.enabled && l.intensity > 1f).ToArray();
            Transform court = Room("Room_COURT").transform;
            Assert.GreaterOrEqual(lit.Count(l => Vector3.Distance(l.transform.position, court.position) < 15f), 3, "COURT's three lanterns");
        }
    }
}
