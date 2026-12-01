using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5_Night_Amendment P1 pure logic: the light / no-light rule (cross-checked against check_ch5.light_at), the
    /// time switch, time-gated presence, night stars (edge rule), latches, per-room scale in sun occlusion and the
    /// night part of <see cref="WorldSnapshot"/>.
    /// </summary>
    public class Ch5NightLogicTests
    {
        // ---------------------------------------------------------------- light

        [Test]
        public void DayLight_IsBitIdenticalToStepLight()
        {
            var sun = new Vector3(-0.05f, -1f, 0.18f);
            foreach (float tilt in new[] { 5f, 25.67f, 40f, 60f })
                for (float yaw = -180f; yaw <= 180f; yaw += 7.25f)
                {
                    Assert.IsTrue(ShadowBridgeMath.TryLight(sun, tilt, yaw, false, out Vector3 light));
                    Vector3 step = ShadowBridgeMath.StepLight(sun, tilt, yaw);
                    Assert.IsTrue(light.x.Equals(step.x) && light.y.Equals(step.y) && light.z.Equals(step.z), $"{tilt} {yaw}");
                }
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            MirrorLayout mirror = level.mirrors[0];
            foreach (float yaw in mirror.YawSamples())
            {
                Assert.IsTrue(level.TryLightAt(mirror, yaw, TimeOfDay.Day, out Vector3 light));
                Assert.IsTrue(light.Equals(level.LightAt(mirror, yaw)));
            }
        }

        /// <summary>Expected values from <c>check_ch5.light_at(level, {'tilt': t}, yaw, time)</c> with sun (−0.05, −1, 0.18) and the Q6 moon.</summary>
        [TestCase(25.67f, -37.5f, -0.347996f, -0.747052f, 0.566403f)]
        [TestCase(25.67f, 180f, -0.04915f, -0.475908f, -0.878121f)]
        [TestCase(10f, 160f, 0.187295f, -0.861096f, -0.472689f)]
        public void DayLight_MatchesPython(float tilt, float yaw, float x, float y, float z)
        {
            Assert.IsTrue(ShadowBridgeMath.TryLight(new Vector3(-0.05f, -1f, 0.18f), tilt, yaw, false, out Vector3 light));
            AssertClose(new Vector3(x, y, z), light);
        }

        [TestCase(5f, -160f, -0.879571f, -0.29886f, -0.370187f)]
        [TestCase(5f, -180f, -0.456959f, -0.263437f, -0.849582f)]
        [TestCase(5f, -130f, -0.751855f, -0.373284f, 0.543482f)]
        [TestCase(5f, 200f, -0.879571f, -0.29886f, -0.370187f)]
        public void NightLight_MatchesPython(float tilt, float yaw, float x, float y, float z)
        {
            Assert.IsTrue(ShadowBridgeMath.TryLight(Ch5NightTestLevels.Moon, tilt, yaw, true, out Vector3 light));
            AssertClose(new Vector3(x, y, z), light);
        }

        /// <summary>check_ch5.light_at returns None: the moon hits the mirror's back, or the reflection is flat / rising.</summary>
        [TestCase(5f, -100f, Description = "back: dot(moon, n) = 0.276")]
        [TestCase(5f, -60f, Description = "back: dot(moon, n) = 0.753")]
        [TestCase(25.67f, 0f, Description = "back")]
        [TestCase(15f, -180f, Description = "flat: L.y = 0.043")]
        [TestCase(15f, -140f, Description = "flat: L.y = -0.196 > -0.2")]
        [TestCase(40f, 150f, Description = "flat")]
        public void NightLight_NoLight(float tilt, float yaw)
        {
            Assert.IsFalse(ShadowBridgeMath.TryLight(Ch5NightTestLevels.Moon, tilt, yaw, true, out Vector3 light));
            Assert.AreEqual(Vector3.zero, light);
        }

        [Test]
        public void NightLight_LevelUsesTheMoon()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            var mirror = new MirrorLayout { tilt = 5f };
            Assert.IsTrue(level.TryLightAt(mirror, -160f, TimeOfDay.Night, out Vector3 light));
            AssertClose(new Vector3(-0.879571f, -0.29886f, -0.370187f), light);
            Assert.IsFalse(level.TryLightAt(mirror, -100f, TimeOfDay.Night, out _));
            Assert.AreEqual(-0.2f, ShadowBridgeMath.NoLightY);
        }

        static void AssertClose(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 2e-5f, $"x of {actual}");
            Assert.AreEqual(expected.y, actual.y, 2e-5f, $"y of {actual}");
            Assert.AreEqual(expected.z, actual.z, 2e-5f, $"z of {actual}");
        }

        // ---------------------------------------------------------------- time

        [Test]
        public void LevelTime_StartsDay_RaisesOnlyOnChange()
        {
            var time = new LevelTime();
            var events = new List<TimeOfDay>();
            time.Changed += events.Add;
            Assert.AreEqual(TimeOfDay.Day, time.Current);
            Assert.IsFalse(time.Set(TimeOfDay.Day));
            Assert.IsTrue(time.Set(TimeOfDay.Night));
            Assert.IsTrue(time.IsNight);
            Assert.IsFalse(time.Set(TimeOfDay.Night));
            Assert.IsTrue(time.ResetToDay());
            Assert.IsFalse(time.ResetToDay());
            CollectionAssert.AreEqual(new[] { TimeOfDay.Night, TimeOfDay.Day }, events);
        }

        [Test]
        public void TimeAfterArrival_OnlyTheSwitchRoomChangesIt()
        {
            var ts = new TimeSwitchLayout { roomId = "Room_H1", nightDoors = { "Socket_H1_D" } };
            Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(TimeOfDay.Day, "Room_H1", "Socket_H1_D", ts));
            Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(TimeOfDay.Night, "Room_H1", "Socket_H1_D", ts));
            Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(TimeOfDay.Night, "Room_H1", "Socket_H1_S", ts));
            Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(TimeOfDay.Day, "Room_H1", "Socket_H1_S", ts));
            Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(TimeOfDay.Night, "Room_D1", "Socket_D1_A", ts), "other rooms keep the time");
            Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(TimeOfDay.Day, "Room_D1", "Socket_H1_D", ts));
            Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(TimeOfDay.Night, "Room_H1", "Socket_H1_S", null), "no switch: unchanged");
            Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(TimeOfDay.Day, "Room_H1", "Socket_H1_D", new TimeSwitchLayout()));
        }

        /// <summary>c5-p0 P0-1 (user 2026-11-30): keep doors leave the time as it is; the chapter 5 level gets W / E from
        /// Resources/TimeSwitchKeepDoors.json without its JSON writing them.</summary>
        [Test]
        public void TimeAfterArrival_KeepDoors_LeaveTheTime_Ch5GetsWestAndEast()
        {
            var ts = new TimeSwitchLayout { roomId = "Room_H1", nightDoors = { "Socket_H1_D" }, keepDoors = { "Socket_H1_W", "Socket_H1_E" } };
            foreach (TimeOfDay now in new[] { TimeOfDay.Day, TimeOfDay.Night })
            {
                Assert.AreEqual(now, LevelTime.TimeAfterArrival(now, "Room_H1", "Socket_H1_W", ts));
                Assert.AreEqual(now, LevelTime.TimeAfterArrival(now, "Room_H1", "Socket_H1_E", ts));
                Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(now, "Room_H1", "Socket_H1_S", ts));
                Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(now, "Room_H1", "Socket_H1_N", ts));
                Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(now, "Room_H1", "Socket_H1_D", ts));
            }

            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Data/Levels/Level_C5_Monument.json");
            Assert.IsNotNull(asset);
            StringAssert.DoesNotContain("keepDoors", asset.text, "the rule stays out of the level JSON (compiled rooms)");
            LevelLayout level = LevelLayout.FromJson(asset.text);
            CollectionAssert.AreEquivalent(new[] { "Socket_H1_W", "Socket_H1_E" }, level.timeSwitch.keepDoors);
            Assert.IsTrue(level.timeSwitch.IsKeepDoor("Socket_H1_W"));
            Assert.IsFalse(level.timeSwitch.IsKeepDoor("Socket_H1_S"));
        }

        [Test]
        public void TimeAfterArrival_RuleC_NightDoorWaitsForEveryRequiredLatch()
        {
            var ts = new TimeSwitchLayout { roomId = "Room_H1", nightDoors = { "Socket_H1_D" }, requires = new TimeSwitchRequiresLayout() };
            ts.requires.latched.AddRange(new[] { "Sensor_W4", "Plate_E5", "D3_Sensor" });
            var latch = new PowerLatch(new[] { "Sensor_W4", "Plate_E5", "D3_Sensor" });
            TimeOfDay Arrive(TimeOfDay now, string socket) =>
                LevelTime.TimeAfterArrival(now, "Room_H1", socket, ts, latch.IsLatched);

            Assert.AreEqual(TimeOfDay.Day, Arrive(TimeOfDay.Day, "Socket_H1_D"), "0 of 3 latched: day");
            Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(TimeOfDay.Day, "Room_H1", "Socket_H1_D", ts), "no latch state = none latched");
            latch.Observe("Sensor_W4", true);
            latch.Observe("D3_Sensor", true);
            Assert.AreEqual(TimeOfDay.Day, Arrive(TimeOfDay.Day, "Socket_H1_D"), "2 of 3 latched: day");
            Assert.AreEqual(TimeOfDay.Day, Arrive(TimeOfDay.Night, "Socket_H1_D"), "2 of 3: the night door gives day even from night");
            latch.Observe("Plate_E5", true);
            Assert.AreEqual(TimeOfDay.Night, Arrive(TimeOfDay.Day, "Socket_H1_D"), "3 of 3 latched: night");
            Assert.AreEqual(TimeOfDay.Day, Arrive(TimeOfDay.Night, "Socket_H1_S"), "a day door is day whatever is latched");
            Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(TimeOfDay.Night, "Room_D1", "Socket_D1_A", ts, latch.IsLatched), "other rooms keep the time");
            latch.Clear();
            Assert.AreEqual(TimeOfDay.Day, Arrive(TimeOfDay.Day, "Socket_H1_D"), "a full restart clears the latches: day again");
        }

        [Test]
        public void TimeAfterArrival_WithoutRequires_IgnoresLatches()
        {
            var ts = new TimeSwitchLayout { roomId = "Room_H1", nightDoors = { "Socket_H1_D" } };
            Assert.IsTrue(ts.NightAllowed(null));
            Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(TimeOfDay.Day, "Room_H1", "Socket_H1_D", ts, _ => false));
            Assert.AreEqual(TimeOfDay.Night, LevelTime.TimeAfterArrival(TimeOfDay.Day, "Room_H1", "Socket_H1_D", ts, null));
        }

        [Test]
        public void LevelTime_TextRoundTrip()
        {
            Assert.IsTrue(LevelTime.TryParse(null, out TimeOfDay t) && t == TimeOfDay.Day);
            Assert.IsTrue(LevelTime.TryParse("", out t) && t == TimeOfDay.Day);
            Assert.IsTrue(LevelTime.TryParse(LevelTime.ToText(TimeOfDay.Night), out t) && t == TimeOfDay.Night);
            Assert.IsTrue(LevelTime.TryParse("night", out t) && t == TimeOfDay.Night);
            Assert.IsFalse(LevelTime.TryParse("Dusk", out _));
        }

        [Test]
        public void Presence_FiguresAndSurfaces()
        {
            Assert.IsTrue(NightRules.FigurePresent(null, TimeOfDay.Day));
            Assert.IsTrue(NightRules.FigurePresent("day", TimeOfDay.Night));
            Assert.IsFalse(NightRules.FigurePresent("night", TimeOfDay.Day));
            Assert.IsTrue(NightRules.FigurePresent("Night", TimeOfDay.Night));
            foreach (TimeOfDay time in new[] { TimeOfDay.Day, TimeOfDay.Night })
                Assert.IsTrue(NightRules.SurfacePresent(null, time) && NightRules.SurfacePresent("both", time));
            Assert.IsTrue(NightRules.SurfacePresent("day", TimeOfDay.Day));
            Assert.IsFalse(NightRules.SurfacePresent("day", TimeOfDay.Night));
            Assert.IsFalse(NightRules.SurfacePresent("night", TimeOfDay.Day));
            Assert.IsTrue(NightRules.SurfacePresent("night", TimeOfDay.Night));
        }

        // ---------------------------------------------------------------- night stars

        [Test]
        public void TriggerBox_IsGoalStyleWithFeetPoint()
        {
            var box = new RoomBoxLayout { roomId = "R", center = new Vector3(1f, 2f, -3f), size = new Vector3(2f, 3f, 4f) };
            Assert.IsTrue(NightStarRules.TriggerContains(box, new Vector3(1f, 2f, -3f)), "bottom centre");
            Assert.IsTrue(NightStarRules.TriggerContains(box, new Vector3(2f, 5f, -1f)), "top corner");
            Assert.IsTrue(NightStarRules.TriggerContains(box, new Vector3(1f, 1.96f, -3f)), "within the 5 cm bottom tolerance");
            Assert.IsFalse(NightStarRules.TriggerContains(box, new Vector3(1f, 1.9f, -3f)));
            Assert.IsFalse(NightStarRules.TriggerContains(box, new Vector3(1f, 5.01f, -3f)));
            Assert.IsFalse(NightStarRules.TriggerContains(box, new Vector3(2.01f, 2f, -3f)));
            Assert.IsFalse(NightStarRules.TriggerContains(box, new Vector3(1f, 2f, -5.01f)));

            var star = new NightStarLayout { id = "S", trigger = box };
            Vector3 feet = new Vector3(1f, 2f, -3f);
            Assert.IsTrue(NightStarRules.TriggerLights(star, TimeOfDay.Night, false, "R", feet));
            Assert.IsFalse(NightStarRules.TriggerLights(star, TimeOfDay.Day, false, "R", feet), "only at night");
            Assert.IsFalse(NightStarRules.TriggerLights(star, TimeOfDay.Night, true, "R", feet), "already lit");
            Assert.IsFalse(NightStarRules.TriggerLights(star, TimeOfDay.Night, false, "Q", feet), "other room");
        }

        [Test]
        public void SensorStar_OnlyThePlayersNightEdgeCounts()
        {
            const TimeOfDay D = TimeOfDay.Day, N = TimeOfDay.Night;
            // when lit: dark -> lit by a player action at night
            Assert.IsTrue(NightStarRules.SensorEdgeLights(false, true, true, true, N, N));
            Assert.IsFalse(NightStarRules.SensorEdgeLights(true, true, true, true, N, N), "already lit: no edge");
            Assert.IsFalse(NightStarRules.SensorEdgeLights(true, false, true, true, N, N));
            Assert.IsFalse(NightStarRules.SensorEdgeLights(false, true, true, false, N, N), "not a player action (load, respawn, zone reset)");
            Assert.IsFalse(NightStarRules.SensorEdgeLights(false, true, true, true, D, N), "the time switch itself");
            Assert.IsFalse(NightStarRules.SensorEdgeLights(false, true, true, true, D, D), "by day");
            // when dark: lit -> dark
            Assert.IsTrue(NightStarRules.SensorEdgeLights(true, false, false, true, N, N));
            Assert.IsFalse(NightStarRules.SensorEdgeLights(false, false, false, true, N, N), "already dark at nightfall gives nothing");
            Assert.IsFalse(NightStarRules.SensorEdgeLights(true, false, false, true, N, D));
        }

        [Test]
        public void SensorStarsLit_SkipsLitStarsAndTriggers()
        {
            var stars = new List<NightStarLayout>
            {
                new NightStarLayout { id = "Star_E", sensor = "Sensor_E", when = "dark" },
                new NightStarLayout { id = "Star_W", sensor = "Sensor_W", when = "lit" },
                new NightStarLayout { id = "Star_D", sensor = "Sensor_D", when = "lit" },
                new NightStarLayout { id = "Star_T", trigger = new RoomBoxLayout { roomId = "R", size = Vector3.one } }
            };
            var before = new Dictionary<string, bool> { ["Sensor_E"] = true, ["Sensor_W"] = false, ["Sensor_D"] = false };
            var after = new Dictionary<string, bool> { ["Sensor_E"] = false, ["Sensor_W"] = true, ["Sensor_D"] = true };
            var lit = new NightStarSet();
            lit.Light("Star_D");
            List<string> result = NightStarRules.SensorStarsLit(stars, lit, id => before[id], id => after[id], true,
                TimeOfDay.Night, TimeOfDay.Night);
            CollectionAssert.AreEqual(new[] { "Star_E", "Star_W" }, result);
            Assert.IsEmpty(NightStarRules.SensorStarsLit(stars, lit, id => before[id], id => after[id], true, TimeOfDay.Day, TimeOfDay.Night),
                "nightfall: E was lit and W dark by day; the switch itself lights nothing");
        }

        [Test]
        public void NightStarSet_LatchesUntilClear()
        {
            var set = new NightStarSet();
            Assert.IsTrue(set.Light("B"));
            Assert.IsFalse(set.Light("B"));
            Assert.IsTrue(set.Light("A"));
            CollectionAssert.AreEqual(new[] { "A", "B" }, set.Sorted());
            Assert.IsTrue(set.ContainsAll(new[] { "A" }));
            Assert.IsFalse(set.ContainsAll(new[] { "A", "C" }));
            set.Restore(new[] { "C" });
            CollectionAssert.AreEqual(new[] { "C" }, set.Sorted());
            set.Clear();
            Assert.AreEqual(0, set.Count);
        }

        // ---------------------------------------------------------------- latch

        sealed class FakeSource : IPowerSource
        {
            bool m_Active;
            public string Id { get; set; } = "Sensor_W4";
            public IReadOnlyList<string> Powers { get; } = new[] { "Socket_X" };
            public bool IsActive => m_Active;
            public event Action<IPowerSource, bool> ActiveChanged;

            public void Set(bool active)
            {
                if (m_Active == active) return;
                m_Active = active;
                ActiveChanged?.Invoke(this, active);
            }
        }

        [Test]
        public void PowerLatch_StaysPoweredUntilClear()
        {
            var latch = new PowerLatch(new[] { "Sensor_W4" });
            Assert.IsFalse(latch.Output("Sensor_W4", false));
            Assert.IsFalse(latch.Observe("Sensor_W4", false));
            Assert.IsTrue(latch.Observe("Sensor_W4", true));
            Assert.IsFalse(latch.Observe("Sensor_W4", true), "latched once");
            Assert.IsTrue(latch.Output("Sensor_W4", false));
            Assert.IsFalse(latch.Observe("Plate_X", true), "not latchable");
            Assert.IsFalse(latch.Output("Plate_X", false));
            latch.Restore(new[] { "Plate_X", "Sensor_W4" });
            CollectionAssert.AreEqual(new[] { "Sensor_W4" }, latch.Sorted());
            latch.Clear();
            Assert.IsFalse(latch.Output("Sensor_W4", false));
        }

        [Test]
        public void LatchingPowerSource_WrapsWithoutChangingTheInner()
        {
            var inner = new FakeSource();
            var latch = new PowerLatch(new[] { inner.Id });
            var source = new LatchingPowerSource(inner, latch);
            var events = new List<bool>();
            source.ActiveChanged += (_, on) => events.Add(on);
            Assert.AreEqual(inner.Id, source.Id);
            Assert.AreSame(inner.Powers, source.Powers);
            Assert.IsFalse(source.IsActive);
            inner.Set(true);
            Assert.IsTrue(source.IsActive);
            inner.Set(false);
            Assert.IsTrue(source.IsActive, "latched");
            Assert.IsFalse(inner.IsActive, "the inner source reports its own state");
            latch.Clear();
            source.Refresh();
            Assert.IsFalse(source.IsActive);
            CollectionAssert.AreEqual(new[] { true, false }, events);

            var plain = new LatchingPowerSource(new FakeSource { Id = "Plate_P" }, latch);
            ((FakeSource)plain.Inner).Set(true);
            Assert.IsTrue(plain.IsActive);
            ((FakeSource)plain.Inner).Set(false);
            Assert.IsFalse(plain.IsActive, "not latchable: passes through");
            source.Dispose();
            plain.Dispose();
        }

        // ---------------------------------------------------------------- occlusion with scaled rooms

        static RoomLayout Box(string id, Vector3 position, Vector3 size) =>
            new RoomLayout { roomId = id, position = position, size = size, ceiling = true };

        /// <summary>
        /// U at the origin with a ceiling skylight; O (8×4×8) at (0, 10, 6): at ×1 the vertical line from the skylight
        /// passes 1.75 m beside it, at ×2 (about its floor centre) O spans z −2.5..14.5 and blocks.
        /// </summary>
        [Test]
        public void Occlusion_ScaledRoom_UsesItsCurrentFactor()
        {
            RoomLayout u = Box("Room_U", Vector3.zero, new Vector3(8f, 4f, 8f));
            u.apertures.Add(new ApertureLayout { id = "Sky_U", wall = "Ceiling", size = 1.2f, occlusion = true });
            RoomLayout o = Box("Room_O", new Vector3(0f, 10f, 6f), new Vector3(8f, 4f, 8f));
            var level = new LevelLayout { levelId = "Test_Scale", rooms = new List<RoomLayout> { u, o } };
            SunOcclusion model = SunOcclusion.FromLayout(level);
            Assert.AreEqual(o.position, model.Rooms[1].Position);
            Vector3 origin = GreyboxRoomSolver.ApertureCenter(u, u.apertures[0]) + u.position;
            Matrix4x4 ToLocal(string id) => Matrix4x4.TRS(level.Room(id).position, Quaternion.identity, Vector3.one).inverse;
            SunOpeningState Closed(string _) => SunOpeningState.Closed;
            var factors = new Dictionary<string, float> { ["Room_U"] = 1f, ["Room_O"] = 1f };

            Assert.IsFalse(model.IsOccluded("Room_U", origin, Vector3.down, ToLocal, id => factors[id], Closed, out _), "x1 beside it");
            Assert.IsFalse(model.IsOccluded("Room_U", origin, Vector3.down, ToLocal, Closed, out _), "old overload agrees");
            Assert.IsFalse(model.IsOccluded("Room_U", origin, Vector3.down, ToLocal, null, Closed, out _), "null factors = old overload");
            factors["Room_O"] = 2f;
            Assert.IsTrue(model.IsOccluded("Room_U", origin, Vector3.down, ToLocal, id => factors[id], Closed, out string blocker), "x2 above it");
            Assert.AreEqual("Room_O", blocker);
            factors["Room_O"] = 0.5f;
            Assert.IsFalse(model.IsOccluded("Room_U", origin, Vector3.down, ToLocal, id => factors[id], Closed, out _), "x1/2 further away");
        }

        [Test]
        public void Occlusion_FactorOne_IsTheUnscaledQuery()
        {
            // A slanted light and a stacked room: both overloads give the same answer on a sweep of directions.
            RoomLayout u = Box("Room_U", Vector3.zero, new Vector3(8f, 4f, 8f));
            u.apertures.Add(new ApertureLayout { id = "Sky_U", wall = "Ceiling", size = 1.2f });
            RoomLayout o = Box("Room_O", new Vector3(3f, 4.5f, 2f), new Vector3(8f, 4f, 8f));
            o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", offset = -2f, offsetZ = -1f, size = 2f });
            var level = new LevelLayout { levelId = "Test_Same", rooms = new List<RoomLayout> { u, o } };
            SunOcclusion model = SunOcclusion.FromLayout(level);
            Vector3 origin = GreyboxRoomSolver.ApertureCenter(u, u.apertures[0]);
            Matrix4x4 ToLocal(string id) => Matrix4x4.TRS(level.Room(id).position, Quaternion.identity, Vector3.one).inverse;
            int blocked = 0;
            for (float x = -0.6f; x <= 0.6f; x += 0.1f)
                for (float z = -0.6f; z <= 0.6f; z += 0.1f)
                {
                    var light = new Vector3(x, -1f, z);
                    bool a = model.IsOccluded("Room_U", origin, light, ToLocal, _ => SunOpeningState.Closed, out _);
                    bool b = model.IsOccluded("Room_U", origin, light, ToLocal, _ => 1f, _ => SunOpeningState.Closed, out _);
                    Assert.AreEqual(a, b, $"{light}");
                    if (a) blocked++;
                }
            Assert.That(blocked, Is.GreaterThan(0));
        }

        [Test]
        public void ApertureTestsOcclusion_LevelFlagOrOwnFlag()
        {
            var level = new LevelLayout { levelId = "L", rooms = new List<RoomLayout>() };
            var own = new ApertureLayout { id = "A", occlusion = true };
            var other = new ApertureLayout { id = "B" };
            Assert.IsTrue(level.ApertureTestsOcclusion(own));
            Assert.IsFalse(level.ApertureTestsOcclusion(other));
            level.sun.occlusion = true;
            Assert.IsTrue(level.ApertureTestsOcclusion(other));
        }

        // ---------------------------------------------------------------- snapshot

        [Test]
        public void Snapshot_NightState_RoundTrips()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            var snapshot = new WorldSnapshot { levelId = "Ch5_N" };
            snapshot.RecordNight(TimeOfDay.Night, new[] { "Star_T", "Star_S" }, new[] { "Sensor_H" });
            WorldSnapshot loaded = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(TimeOfDay.Night, loaded.Time);
            CollectionAssert.AreEqual(new[] { "Star_S", "Star_T" }, loaded.nightStars);
            CollectionAssert.AreEqual(new[] { "Sensor_H" }, loaded.latched);
            Assert.DoesNotThrow(() => loaded.ValidateMechanics(level));
            Assert.AreEqual(snapshot.StateText(), loaded.StateText());
            StringAssert.Contains("time night", loaded.StateText());
            StringAssert.Contains("star Star_S", loaded.StateText());
            StringAssert.Contains("latched Sensor_H", loaded.StateText());

            snapshot.RecordNight(TimeOfDay.Day, null, null);
            loaded = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(TimeOfDay.Day, loaded.Time);
            Assert.AreEqual("", loaded.StateText(), "a day snapshot without stars reads as before");
        }

        [Test]
        public void Snapshot_OldFile_LoadsAsDayWithNothingLit()
        {
            WorldSnapshot loaded = WorldSnapshot.FromJson("{\"version\":3,\"levelId\":\"Ch5_N\"}");
            Assert.AreEqual(TimeOfDay.Day, loaded.Time);
            Assert.IsEmpty(loaded.nightStars);
            Assert.IsEmpty(loaded.latched);
            Assert.DoesNotThrow(() => loaded.ValidateMechanics(LevelLayout.FromJson(Ch5NightTestLevels.Night)));
            WorldSnapshot v1 = WorldSnapshot.FromJson("{\"version\":1,\"levelId\":\"Ch5_T\"}");
            Assert.AreEqual(TimeOfDay.Day, v1.Time);
            Assert.DoesNotThrow(() => v1.ValidateMechanics(LevelLayout.FromJson(Ch5TestLevels.Base)));
        }

        [Test]
        public void Snapshot_NightState_IsValidatedAgainstTheLevel()
        {
            LevelLayout night = LevelLayout.FromJson(Ch5NightTestLevels.Night), day = LevelLayout.FromJson(Ch5TestLevels.Base);
            WorldSnapshot Make(Action<WorldSnapshot> change)
            {
                var s = new WorldSnapshot { levelId = "Ch5_N" };
                change(s);
                return WorldSnapshot.FromJson(s.ToJson());
            }
            void Rejects(WorldSnapshot s, LevelLayout level, string message) =>
                StringAssert.Contains(message, Assert.Throws<FormatException>(() => s.ValidateMechanics(level)).Message);

            Rejects(Make(s => s.time = "Dusk"), night, "World snapshot has unknown time 'Dusk' (Day | Night).");
            Rejects(Make(s => s.RecordNight(TimeOfDay.Night, null, null)), day, "World snapshot is at night, but the level has no sun.night.");
            Rejects(Make(s => s.RecordNight(TimeOfDay.Night, new[] { "Star_X" }, null)), night, "World snapshot names unknown night star 'Star_X'.");
            Rejects(Make(s => s.RecordNight(TimeOfDay.Night, new[] { "Star_T", "Star_T" }, null)), night, "World snapshot lists night star 'Star_T' twice.");
            Rejects(Make(s => s.RecordNight(TimeOfDay.Night, null, new[] { "Sensor_X" })), night, "World snapshot latches 'Sensor_X', which is not a latch power source.");
        }

        /// <summary>§10 rule C: a night save of a gated level must latch every timeSwitch.requires source (rule C review §4.2).</summary>
        [Test]
        public void Snapshot_NightWithoutTheRequiredLatches_IsRejected()
        {
            string json = Ch5NightTestLevels.Night.Replace(@"""nightDoors"": [""H_1""] }",
                @"""nightDoors"": [""H_1""], ""requires"": { ""latched"": [""Sensor_H""] } }");
            LevelLayout gated = LevelLayout.FromJson(json);
            WorldSnapshot Make(TimeOfDay time, string[] latched)
            {
                var s = new WorldSnapshot { levelId = "Ch5_N" };
                s.RecordNight(time, null, latched);
                return WorldSnapshot.FromJson(s.ToJson());
            }
            StringAssert.Contains("World snapshot is at night, but timeSwitch requires 'Sensor_H', which it does not latch.",
                Assert.Throws<FormatException>(() => Make(TimeOfDay.Night, null).ValidateMechanics(gated)).Message);
            Assert.DoesNotThrow(() => Make(TimeOfDay.Night, new[] { "Sensor_H" }).ValidateMechanics(gated), "all required latched");
            Assert.DoesNotThrow(() => Make(TimeOfDay.Day, null).ValidateMechanics(gated), "a day save needs no latch");
            Assert.DoesNotThrow(() => Make(TimeOfDay.Night, null).ValidateMechanics(LevelLayout.FromJson(Ch5NightTestLevels.Night)),
                "an ungated level: night without latches");
        }

        [Test]
        public void Snapshot_ZoneText_FiltersStarsAndLatchesByZone()
        {
            LevelLayout level = Ch5NightTestLevels.Unvalidated();
            level.connections.Clear();
            level.zones.Add(new ZoneLayout
            {
                id = "ZS", rooms = { "Room_S" },
                checkpoints = { new CheckpointLayout { id = "cp_s", roomId = "Room_S", size = new Vector3(2f, 2f, 2f) } }
            });
            level.zones.Add(new ZoneLayout
            {
                id = "ZH", rooms = { "Room_H" },
                checkpoints = { new CheckpointLayout { id = "cp_h", roomId = "Room_H", center = new Vector3(0f, 0f, -6f), size = new Vector3(2f, 2f, 2f), spawn = new Vector3(0f, 0f, -6f) } }
            });
            level.nightStars.RemoveAt(1);
            level.nightStars[0].zone = "ZH";
            level.Validate();
            var snapshot = new WorldSnapshot { levelId = "Ch5_N" };
            snapshot.RecordNight(TimeOfDay.Night, new[] { "Star_T" }, new[] { "Sensor_H" });
            snapshot.Bind(level);
            Assert.AreEqual("latched Sensor_H\nstar Star_T", snapshot.StateText("ZH"));
            Assert.AreEqual("", snapshot.StateText("ZS"));
            Assert.AreEqual("latched Sensor_H\nstar Star_T\ntime night", snapshot.StateText());
        }
    }
}
