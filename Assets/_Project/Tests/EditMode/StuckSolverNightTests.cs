using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class StuckSolverNightTests
    {
        static readonly Rect Interior = new Rect(-7f, -2f, 14f, 4f);
        static readonly Vector3 NearBank = new Vector3(-6f, 1f, 0f);
        static readonly Vector3 FarDoor = new Vector3(6f, 1f, 0f);

        static LevelLayout ShadowRoom(string time, bool lightIsSolid = false)
        {
            var layout = new LevelLayout
            {
                sun = new SunLayout
                {
                    direction = Vector3.down,
                    night = new NightSunLayout { direction = new Vector3(-0.8f, -0.6f, 0f) }
                }
            };
            layout.rooms.Add(new RoomLayout
            {
                roomId = "Hall", size = new Vector3(14f, 12f, 4f),
                fixtures =
                {
                    new FixtureLayout { type = FixtureLayout.BlockType, center = new Vector3(-6f, 0.5f, 0f), size = new Vector3(2f, 1f, 4f) },
                    new FixtureLayout { type = FixtureLayout.BlockType, center = new Vector3(6f, 0.5f, 0f), size = new Vector3(2f, 1f, 4f) }
                }
            });
            layout.mirrors.Add(new MirrorLayout
            {
                id = "Mirror", roomId = "Hall", tilt = 0f, initialYaw = 90f, yawRange = { 89.5f, 90f }
            });
            layout.shadowSurfaces.Add(new ShadowSurfaceLayout
            {
                id = "Surface", roomId = "Hall", y = 1f, time = time,
                area = new AreaLayout { xMin = -7f, xMax = 7f, zMin = -1f, zMax = 1f },
                rule = lightIsSolid ? ShadowSurfaceLayout.LightRule : ShadowSurfaceLayout.ShadowRule
            });
            layout.casters.Add(new CasterLayout
            {
                id = "Caster", roomId = "Hall",
                center = new Vector3(lightIsSolid ? 0f : -5f, 5.5f, 0f),
                size = lightIsSolid ? new Vector3(14f, 9f, 4f) : new Vector3(1f, 9f, 2f)
            });
            return layout;
        }

        [TestCase(NightRules.DaySurface)]
        [TestCase(NightRules.NightSurface)]
        [TestCase(NightRules.BothSurface)]
        public void MoonlightConnectsBanksForEverySurfaceTime(string time)
        {
            LevelLayout layout = ShadowRoom(time);
            var surfaces = new[] { new ShadowSurfaceModel(layout, layout.shadowSurfaces[0]) };
            Assert.AreEqual(false, new ShadowStuckMap(Interior, surfaces).Departable(FarDoor, NearBank, null));
            Assert.AreEqual(true, new ShadowStuckMap(Interior, surfaces, layout).Departable(FarDoor, NearBank, null));

            // Reverse which light supplies the crossing. The day-only bridge must still count.
            layout.sun.direction = layout.sun.night.direction;
            layout.sun.night.direction = new Vector3(0.8f, -0.6f, 0f);
            Assert.AreEqual(true, new ShadowStuckMap(Interior, surfaces, layout).Departable(FarDoor, NearBank, null));
        }

        [TestCase(0.8f, -0.6f)] // The moon hits the back of the mirror.
        [TestCase(-1f, -0.1f)] // The reflection is too flat.
        public void NoMoonlightAddsNoFloorEvenForLightRule(float x, float y)
        {
            LevelLayout layout = ShadowRoom(NightRules.NightSurface, lightIsSolid: true);
            layout.sun.night.direction = new Vector3(x, y, 0f).normalized;
            MirrorLayout mirror = layout.mirrors[0];
            Assert.IsFalse(layout.TryLightAt(mirror, mirror.YawMax, TimeOfDay.Night, out _));
            var map = new ShadowStuckMap(Interior, new[] { new ShadowSurfaceModel(layout, layout.shadowSurfaces[0]) }, layout);
            Assert.AreEqual(false, map.Departable(FarDoor, NearBank, null));
        }

        static StuckWorld HallAndGoal(bool departable = true)
        {
            var world = new StuckWorld { HasNight = true, PlayerRoom = "Hall", GoalRoom = "Goal" };
            world.AddRoom("Hall");
            world.AddRoom("Goal");
            world.AddSocket("HallExit", "Hall", departable: departable);
            world.AddSocket("GoalEntry", "Goal");
            world.Link("HallExit", "GoalEntry");
            return world;
        }

        [Test]
        public void NightFigureBridgeFlagMakesEveryDoorDepartable()
        {
            StuckWorld world = HallAndGoal(departable: false);
            Assert.IsTrue(StuckSolver.Evaluate(world).Stuck);
            world.Rooms["Hall"].HasFigureBridge = true;
            Assert.IsFalse(StuckSolver.Evaluate(world).Stuck);
        }

        [Test]
        public void AssumedLatchPowersDoorFromAnUnreachablePlate()
        {
            StuckWorld world = HallAndGoal();
            world.AddRoom("PlateRoom");
            StuckSocket door = world.Sockets["HallExit"];
            door.Powered = false;
            door.PowerControlled = true;
            var plate = new StuckPowerSource { IsPlate = true, RoomId = "PlateRoom", Powers = new[] { door.Id } };
            world.PowerSources.Add(plate);
            Assert.IsTrue(StuckSolver.Evaluate(world).Stuck);
            plate.AssumeLatched = true;
            Assert.IsFalse(StuckSolver.Evaluate(world).Stuck);
        }

        [Test]
        public void TimeSwitchDayDoorUsesOrdinaryReachability()
        {
            var timeSwitch = new TimeSwitchLayout { roomId = "Hall", nightDoors = { "HallTomb" } };
            StuckWorld world = HallAndGoal();
            world.PlayerRoom = timeSwitch.roomId;
            world.GoalRoom = "DaySide";
            world.AddRoom("DaySide");
            StuckSocket dayDoor = world.AddSocket("HallSouth", "Hall");
            world.AddSocket("DaySideNorth", "DaySide");
            world.Link(dayDoor.Id, "DaySideNorth");

            Assert.AreEqual(TimeOfDay.Day, LevelTime.TimeAfterArrival(TimeOfDay.Night, "Hall", dayDoor.Id, timeSwitch));
            StuckVerdict verdict = StuckSolver.Evaluate(world);
            Assert.IsFalse(verdict.Stuck, verdict.Reason);
            CollectionAssert.Contains(verdict.Reachable, "DaySide");

            dayDoor.Departable = false;
            Assert.IsTrue(StuckSolver.Evaluate(world).Stuck);
        }

        [Test]
        public void SensorMayBeLitByTheOtherTimeOfDay()
        {
            StuckWorld world = HallAndGoal();
            world.AddRoom("SensorRoom");
            StuckSocket door = world.Sockets["HallExit"];
            door.Powered = false;
            door.PowerControlled = true;
            world.PowerSources.Add(new StuckPowerSource { RoomId = "SensorRoom", Powers = new[] { door.Id } });
            Assert.IsFalse(StuckSolver.Evaluate(world).Stuck);
            world.HasNight = false;
            Assert.IsTrue(StuckSolver.Evaluate(world).Stuck);
        }

        [Test]
        public void ReachableNightGoalPreventsStuckVerdict()
        {
            StuckWorld world = HallAndGoal();
            world.AddRoom("DayGoal");
            world.NightGoalRoom = world.GoalRoom;
            world.GoalRoom = "DayGoal";
            Assert.IsFalse(StuckSolver.Evaluate(world).Stuck);
            world.NightGoalRoom = null;
            Assert.IsTrue(StuckSolver.Evaluate(world).Stuck);
        }
    }
}
