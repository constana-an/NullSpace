using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch4 §4: the room visibility solver is conservative (never hides a room a sight line can reach).</summary>
    public class RoomVisibilitySolverTests
    {
        const string ScalePath = "Assets/_Project/Data/Levels/Sandbox_Scale_01.json";

        static RoomLayout Box(string id, float x, float z = 0f, float size = 6f, float height = 3f) => new RoomLayout
        {
            roomId = id, position = new Vector3(x, 0f, z), size = new Vector3(size, height, size), ceiling = true,
        };

        static WindowLayout Window(string wall) =>
            new WindowLayout { wall = wall, offset = 0f, elevation = 1f, width = 2f, height = 1.2f };

        static DoorLayout Door(string id, string wall, string kind, string type = "Standard") =>
            new DoorLayout { socketId = id, wall = wall, kind = kind, type = type };

        static LevelLayout Level(params RoomLayout[] rooms)
        {
            var level = new LevelLayout { levelId = "VisTest" };
            level.rooms.AddRange(rooms);
            return level;
        }

        static List<string> SetOf(LevelLayout level, string room) => RoomVisibilitySolver.Solve(level)[room];

        [Test]
        public void LaterAct_FixedDoorKeepsNewDestinationAndItsWindow()
        {
            var a = Box("A", 0f);
            var b = Box("B", 10f);
            var c = Box("C", 20f);
            a.doors.Add(Door("entry", "North", "Fixed"));
            b.doors.Add(Door("exit", "North", "Fixed"));
            b.windows.Add(Window("East"));
            var level = Level(a, b, c);
            level.acts.Add(new ActLayout { id = "later", connections = { new ConnectionLayout { a = "entry", b = "exit" } } });
            CollectionAssert.AreEquivalent(new[] { "A" }, SetOf(level, "A"), "ordinary act links rely on film capture");
            level.cues.Add(new CueLayout { code = "curtain" });
            var sets = RoomVisibilitySolver.Solve(level);
            CollectionAssert.AreEquivalent(new[] { "A", "B", "C" }, sets["A"]);
            CollectionAssert.Contains(sets["B"], "A");
            level.acts.Clear();
            level.cues.Add(new CueLayout { effects = { new CueEffectLayout { connect = { "entry", "exit" } } } });
            CollectionAssert.AreEquivalent(sets["A"], SetOf(level, "A"), "cue desk link");
        }

        // ------------------------------------------------------------ hand-checked layouts

        [Test]
        public void Window_SeesTheNextRoom_NotTheRoomBehindIt_AndBlindRoomsSeeNothing()
        {
            RoomLayout a = Box("A", 0f), b = Box("B", 10f), c = Box("C", 20f), d = Box("D", -12f);
            a.windows.Add(Window("East"));
            LevelLayout level = Level(a, b, c, d);
            CollectionAssert.AreEquivalent(new[] { "A", "B" }, SetOf(level, "A"));
            CollectionAssert.AreEquivalent(new[] { "B" }, SetOf(level, "B"), "no opening, no door: only itself");
            CollectionAssert.AreEquivalent(new[] { "D" }, SetOf(level, "D"));
        }

        [Test]
        public void Window_ThroughARoomWithWindowsOnBothSides_SeesTheRoomBeyond()
        {
            RoomLayout a = Box("A", 0f), b = Box("B", 10f), c = Box("C", 20f);
            a.windows.Add(Window("East"));
            b.windows.Add(Window("West"));
            b.windows.Add(Window("East"));
            CollectionAssert.AreEquivalent(new[] { "A", "B", "C" }, SetOf(Level(a, b, c), "A"));
        }

        [Test]
        public void RotatableRoom_ApertureCountsOnEveryFaceItsAxisCanTurnItTo()
        {
            // axis Z turns the ceiling skylight to the East, Floor and West faces: A's window → cube → C is open
            RoomLayout a = Box("A", 0f), cube = Box("Cube", 10f, 0f, 6f, 6f), c = Box("C", 20f), above = Box("Up", 10f);
            above.position = new Vector3(10f, 8f, 0f);
            cube.rotation = new RotationLayout { allowedAxes = { "Z" } };
            cube.apertures.Add(new ApertureLayout { id = "Cube_ap", wall = "Ceiling", size = 1.2f });
            a.windows.Add(Window("East"));
            LevelLayout level = Level(a, cube, c, above);
            List<string> fromA = SetOf(level, "A");
            CollectionAssert.Contains(fromA, "Cube");
            CollectionAssert.Contains(fromA, "C", "through the skylight turned west and (another pose) east");
            List<string> fromCube = SetOf(level, "Cube");
            CollectionAssert.IsSubsetOf(new[] { "A", "C", "Up" }, fromCube, "the skylight can face A, C and the room above");
            Assert.AreEqual(4, RoomVisibilitySolver.ReachableRotations(cube).Count);

            // axis X only turns it to North / Floor / South: never towards A or C
            cube.rotation = new RotationLayout { allowedAxes = { "X" } };
            fromA = SetOf(level, "A");
            CollectionAssert.DoesNotContain(fromA, "C");
            CollectionAssert.DoesNotContain(SetOf(level, "Cube"), "C");
            CollectionAssert.Contains(SetOf(level, "Cube"), "Up");

            cube.rotation = new RotationLayout { allowedAxes = { "X", "Y" } };
            Assert.AreEqual(24, RoomVisibilitySolver.ReachableRotations(cube).Count);
            CollectionAssert.Contains(SetOf(level, "A"), "C", "two axes reach every pose");
        }

        [Test]
        public void RotatableRoom_WithoutApertures_IsSolid()
        {
            RoomLayout a = Box("A", 0f), cube = Box("Cube", 10f, 0f, 6f, 6f), c = Box("C", 20f);
            cube.rotation = new RotationLayout { allowedAxes = { "X" } };
            a.windows.Add(Window("East"));
            List<string> fromA = SetOf(Level(a, cube, c), "A");
            CollectionAssert.Contains(fromA, "Cube");
            CollectionAssert.DoesNotContain(fromA, "C", "only doors (membranes): the cube blocks the view");
        }

        [Test]
        public void RedDoor_EveryRedDoorOfTheSameTypeAndZone_IsAPotentialPartner()
        {
            RoomLayout p = Box("P", 0f), q = Box("Q", 30f), s = Box("S", 60f), other = Box("T", 90f), far = Box("Z", 120f);
            p.doors.Add(Door("Socket_P_01", "North", DoorKinds.Reconfigurable));
            q.doors.Add(Door("Socket_Q_01", "North", DoorKinds.Reconfigurable));
            s.doors.Add(Door("Socket_S_01", "North", DoorKinds.Reconfigurable));
            other.doors.Add(Door("Socket_T_01", "North", DoorKinds.Reconfigurable, "Narrow"));
            far.doors.Add(Door("Socket_Z_01", "North", DoorKinds.Reconfigurable));
            LevelLayout level = Level(p, q, s, other, far);
            level.connections.Add(new ConnectionLayout { a = "Socket_P_01", b = "Socket_Q_01" });
            level.zones.Add(new ZoneLayout { id = "Z1", rooms = { "P", "Q", "S", "T" } });
            level.zones.Add(new ZoneLayout { id = "Z2", rooms = { "Z" } });

            List<string> fromP = SetOf(level, "P");
            CollectionAssert.Contains(fromP, "Q", "authored connection");
            CollectionAssert.Contains(fromP, "S", "P could be reconnected to S");
            CollectionAssert.DoesNotContain(fromP, "T", "a red door of another type can never connect");
            CollectionAssert.DoesNotContain(fromP, "Z", "a red door of another zone can never connect");
            CollectionAssert.Contains(SetOf(level, "S"), "Q", "symmetric: S could be linked to Q too");
        }

        [Test]
        public void ConnectedDoor_FarRoomAndWhatItSeesThroughItsWindows_AreRendered()
        {
            RoomLayout a = Box("A", 0f), b = Box("B", 30f), c = Box("C", 40f), d = Box("D", 70f);
            a.doors.Add(Door("Socket_A_01", "North", DoorKinds.Fixed));
            b.doors.Add(Door("Socket_B_01", "North", DoorKinds.Fixed));
            b.windows.Add(Window("East"));
            LevelLayout level = Level(a, b, c, d);
            level.connections.Add(new ConnectionLayout { a = "Socket_A_01", b = "Socket_B_01" });
            CollectionAssert.AreEquivalent(new[] { "A", "B", "C" }, SetOf(level, "A"));
        }

        [Test]
        public void CutPair_IsARealOpening_SightContinuesThroughTheFarRoomsWindow()
        {
            // A and B touch; the cut panels face each other; B has a window on its far side towards C.
            RoomLayout a = Box("A", 0f), b = Box("B", 6.5f), c = Box("C", 16f), d = Box("D", -10f);
            a.doors.Add(Door("Socket_A_C", "East", DoorKinds.Cut));
            b.doors.Add(Door("Socket_B_C", "West", DoorKinds.Cut));
            b.windows.Add(Window("East"));
            LevelLayout level = Level(a, b, c, d);
            level.cuts.Add(new ConnectionLayout { a = "Socket_A_C", b = "Socket_B_C" });

            List<RoomVisibilitySolver.Room> model = RoomVisibilitySolver.BuildModel(level);
            HashSet<string> geometric = RoomVisibilitySolver.GeometricVisible(model)["A"];
            CollectionAssert.Contains(geometric, "B");
            CollectionAssert.Contains(geometric, "C", "through the cut opening and B's window, without any door link");
            CollectionAssert.DoesNotContain(SetOf(level, "A"), "D");
        }

        [Test]
        public void OpenTopRoom_SeesTheRoomAboveItsWalls()
        {
            RoomLayout yard = Box("Yard", 0f), tower = Box("Tower", 0f, 10f, 6f, 3f);
            yard.ceiling = false;
            tower.position = new Vector3(0f, 6f, 10f);
            CollectionAssert.Contains(SetOf(Level(yard, tower), "Yard"), "Tower");
        }

        // ------------------------------------------------------------ properties

        [Test]
        public void EveryRoom_IsInItsOwnSet_AllLevels()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                if (level.rooms.Count > 12 && level.levelId != "Sandbox_Scale_01") continue; // keep the run short
                SortedDictionary<string, List<string>> sets = RoomVisibilitySolver.Solve(level);
                Assert.AreEqual(level.rooms.Count, sets.Count, level.levelId);
                foreach (var pair in sets) CollectionAssert.Contains(pair.Value, pair.Key, $"{level.levelId}/{pair.Key}");
            }
        }

        [Test]
        public void RuntimeRelation_NeverHidesThePlayersRooms()
        {
            var sets = new Dictionary<string, HashSet<string>>
            {
                ["A"] = new HashSet<string> { "A", "B" },
                ["B"] = new HashSet<string> { "C" }, // a broken table that forgot B itself
            };
            string[] all = { "A", "B", "C", "D" };
            CollectionAssert.AreEquivalent(new[] { "A", "B" }, RoomVisibility.VisibleFor(sets, all, true, "A", "A"));
            CollectionAssert.AreEquivalent(new[] { "B", "C" }, RoomVisibility.VisibleFor(sets, all, true, "B", null));
            CollectionAssert.AreEquivalent(new[] { "A", "B", "C" }, RoomVisibility.VisibleFor(sets, all, true, "A", "B"),
                "body and camera in different rooms (doorway): union");
            CollectionAssert.AreEquivalent(all, RoomVisibility.VisibleFor(sets, all, true, null, null), "no room known: all");
            CollectionAssert.AreEquivalent(all, RoomVisibility.VisibleFor(sets, all, false, "A", "A"), "disabled: all");
            CollectionAssert.AreEquivalent(all, RoomVisibility.VisibleFor(sets, all, true, "D", "D"), "unknown room: all");
        }

        [Test]
        public void ScaleSandbox_RandomRays_NeverReachARoomOutsideTheSet()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(ScalePath));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            SortedDictionary<string, List<string>> sets = RoomVisibilitySolver.Solve(level);
            long solveMs = watch.ElapsedMilliseconds;
            float mean = (float)sets.Values.Sum(s => s.Count) / sets.Count;
            Debug.Log($"[RoomVisibility] Sandbox_Scale_01: {sets.Count} rooms, mean set {mean:0.0}, solve {solveMs} ms");
            foreach (var pair in sets) Debug.Log($"[RoomVisibility] {pair.Key} ({pair.Value.Count}): {string.Join(" ", pair.Value)}");
            Assert.Less(mean, sets.Count * 0.75f, "the table should hide something in a 60-room building");
            AssertRandomRaysCovered(level, sets, 100000, 1);
        }

        [Test]
        public void SyntheticLayouts_RandomRays_NeverReachARoomOutsideTheSet()
        {
            // a dense random block of rooms with windows, cut pairs and rotatable cubes
            for (int seed = 1; seed <= 4; seed++)
            {
                var rng = new System.Random(seed);
                var level = new LevelLayout { levelId = $"Random_{seed}" };
                string[] walls = { "North", "South", "East", "West" };
                for (int gx = 0; gx < 4; gx++)
                    for (int gz = 0; gz < 4; gz++)
                        for (int gy = 0; gy < 2; gy++)
                        {
                            if (rng.NextDouble() < 0.2) continue;
                            RoomLayout room = Box($"R{gx}{gy}{gz}", gx * 9f + (float)rng.NextDouble(), gz * 9f, 6f, 6f);
                            room.position += new Vector3(0f, gy * 8f, 0f);
                            if (rng.NextDouble() < 0.15)
                            {
                                room.rotation = new RotationLayout { allowedAxes = { "Y" } };
                                if (rng.NextDouble() < 0.5)
                                    room.apertures.Add(new ApertureLayout { id = room.roomId + "_ap", wall = "East", elevation = 3f, size = 1.2f });
                            }
                            else
                            {
                                foreach (string wall in walls)
                                    if (rng.NextDouble() < 0.4)
                                        room.windows.Add(new WindowLayout
                                        {
                                            wall = wall, offset = (float)(rng.NextDouble() * 2 - 1), elevation = 1f,
                                            width = 1f + (float)rng.NextDouble() * 2f, height = 1.5f,
                                        });
                                if (rng.NextDouble() < 0.2) room.ceiling = false;
                                if (rng.NextDouble() < 0.3)
                                    room.apertures.Add(new ApertureLayout { id = room.roomId + "_ap", wall = "Ceiling", size = 1.2f });
                            }
                            level.rooms.Add(room);
                        }
                SortedDictionary<string, List<string>> sets = RoomVisibilitySolver.Solve(level);
                AssertRandomRaysCovered(level, sets, 25000, seed);
            }
        }

        static void AssertRandomRaysCovered(LevelLayout level, SortedDictionary<string, List<string>> sets, int rays, int seed)
        {
            List<RoomVisibilitySolver.Room> model = RoomVisibilitySolver.BuildModel(level);
            var setOf = sets.ToDictionary(p => p.Key, p => new HashSet<string>(p.Value));
            var rng = new System.Random(seed * 7919);
            var hits = new HashSet<string>();
            var misses = new List<string>();
            for (int i = 0; i < rays && misses.Count < 10; i++)
            {
                RoomLayout layout = level.rooms[rng.Next(level.rooms.Count)];
                RoomVisibilitySolver.Room start = model.First(r => r.Id == layout.roomId);
                Vector3 half = layout.size * 0.5f - Vector3.one * 0.05f;
                Vector3 eye = layout.CellCenter + new Vector3(
                    half.x * (float)(rng.NextDouble() * 2 - 1),
                    half.y * (float)(rng.NextDouble() * 2 - 1),
                    half.z * (float)(rng.NextDouble() * 2 - 1));
                Vector3 dir = new Vector3((float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 2 - 1),
                    (float)(rng.NextDouble() * 2 - 1));
                if (dir.sqrMagnitude < 1e-4f) continue;
                hits.Clear();
                RoomVisibilitySolver.TraceRay(model, start, eye, dir, hits);
                foreach (string hit in hits)
                    if (!setOf[layout.roomId].Contains(hit))
                        misses.Add($"{level.levelId}: ray from {layout.roomId} eye {eye} dir {dir.normalized} reaches {hit}");
            }
            Assert.IsEmpty(misses, string.Join("\n", misses));
        }
    }
}
