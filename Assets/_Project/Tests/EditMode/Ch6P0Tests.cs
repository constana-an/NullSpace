using System;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch6_Mechanics_Contract §5 P0: the chapter 6 data skeleton (fields, defaults, unknown-key reporting), the ice-floor
    /// geometry shared by W2 / W2p (<see cref="IceRect"/>, <see cref="IceSurfaces"/>) and the v4 world snapshot slot.
    /// Mirrors Tools/LevelSolver/tests/test_ch6_check.py.
    /// </summary>
    public class Ch6P0Tests
    {
        const string Base = @"{
  ""levelId"": ""Ch6_T"",
  ""playerSpawn"": { ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 } },
  ""meltSeconds"": 2.0,
  ""slideSpeed"": 3.5,
  ""rooms"": [
    { ""roomId"": ""Room_P"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 },
      ""doors"": [ { ""socketId"": ""P_1"", ""wall"": ""North"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true } ],
      ""iceFloors"": [ { ""id"": ""IceF_P_1"", ""face"": ""Floor"", ""center"": { ""x"": 0, ""y"": 0, ""z"": -1.5 }, ""size"": { ""x"": 4, ""y"": 0, ""z"": 1.2 } } ] },
    { ""roomId"": ""Room_R"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 20 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 },
      ""doors"": [ { ""socketId"": ""R_1"", ""wall"": ""South"", ""offset"": 0, ""kind"": ""Reconfigurable"" },
                 { ""socketId"": ""R_2"", ""wall"": ""Floor"", ""offset"": 0, ""offsetZ"": 0, ""up"": ""North"" } ],
      ""ice"": [ { ""id"": ""Ice_R_1"", ""seal"": ""R_2"", ""meltFrom"": [""R_1""] },
               { ""id"": ""Ice_R_2"", ""center"": { ""x"": 2.0, ""y"": 0, ""z"": 2.0 }, ""size"": { ""x"": 1.2, ""y"": 0.6, ""z"": 1.2 }, ""meltFrom"": [""R_1""] } ],
      ""standingDoors"": [ { ""id"": ""TF_R_1"", ""center"": { ""x"": -1.3, ""y"": 0, ""z"": 0 }, ""facing"": ""East"",
                           ""front"": { ""socketId"": ""R_3"", ""kind"": ""Fixed"" },
                           ""back"": { ""socketId"": ""R_4"", ""kind"": ""Reconfigurable"", ""type"": ""Standard"" } } ] }
  ]
}";

        static RoomLayout Room(LevelLayout level, string id) => level.rooms.Find(r => r.roomId == id);

        static void AssertRejected(string find, string replace, params string[] parts)
        {
            Assert.That(Base.Contains(find), "test edit must apply: " + find);
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(Base.Replace(find, replace)));
            foreach (string part in parts) StringAssert.Contains(part, e.Message);
        }

        // ---------------------------------------------------------------- data

        [Test]
        public void BaseLevel_ParsesEveryCh6Field()
        {
            LevelLayout level = LevelLayout.FromJson(Base);
            Assert.IsTrue(level.HasCh6Data);
            Assert.AreEqual(2f, level.meltSeconds);
            Assert.AreEqual(3.5f, level.slideSpeed);
            RoomLayout p = Room(level, "Room_P"), r = Room(level, "Room_R");
            Assert.IsTrue(p.doors[0].steam);
            Assert.IsFalse(r.doors[0].steam);
            Assert.AreEqual(1, p.iceFloors.Count);
            Assert.AreEqual(WallSide.Floor, p.iceFloors[0].FaceSide);
            Assert.AreEqual(2, r.ice.Count);
            Assert.IsTrue(r.ice[0].IsSeal);
            Assert.AreEqual("R_2", r.ice[0].seal);
            CollectionAssert.AreEqual(new[] { "R_1" }, r.ice[0].meltFrom);
            Assert.IsFalse(r.ice[1].IsSeal);
            Assert.AreEqual(new Vector3(1.2f, 0.6f, 1.2f), r.ice[1].size);
            StandingDoorLayout door = r.standingDoors[0];
            Assert.AreEqual("East", door.facing);
            Assert.AreEqual("R_3", door.front.socketId);
            Assert.AreEqual(DoorKinds.Fixed, door.front.kind);
            Assert.AreEqual(DoorKinds.Reconfigurable, door.back.kind);
            Assert.IsTrue(door.back.enabled, "face defaults like DoorLayout");
            Assert.IsTrue(door.back.powered);
        }

        [Test]
        public void LevelWithoutCh6Data_KeepsTheDefaults()
        {
            // W1: ice needs a steam door, so the no-steam variant drops the ice array too (it is cleared below anyway).
            int iceStart = Base.IndexOf(@"""ice"": [", StringComparison.Ordinal);
            int iceEnd = Base.IndexOf(@"""standingDoors""", StringComparison.Ordinal);
            Assert.That(iceStart > 0 && iceEnd > iceStart, "test edit must apply: ice array");
            string noIce = Base.Remove(iceStart, iceEnd - iceStart);
            LevelLayout level = LevelLayout.FromJson(noIce
                .Replace(@", ""steam"": true", "")
                .Replace(@"""meltSeconds"": 2.0,", "").Replace(@"""slideSpeed"": 3.5,", ""));
            foreach (RoomLayout room in level.rooms)
            {
                room.ice.Clear();
                room.iceFloors.Clear();
                room.standingDoors.Clear();
            }
            Assert.IsFalse(level.HasCh6Data);
            Assert.AreEqual(LevelLayout.DefaultMeltSeconds, level.meltSeconds);
            Assert.AreEqual(LevelLayout.DefaultSlideSpeed, level.slideSpeed);
        }

        [Test]
        public void SteamAlone_CountsAsCh6Data()
        {
            LevelLayout level = LevelLayout.FromJson(Base);
            foreach (RoomLayout room in level.rooms)
            {
                room.ice.Clear();
                room.iceFloors.Clear();
                room.standingDoors.Clear();
            }
            Assert.IsTrue(level.HasCh6Data);
            Room(level, "Room_P").doors[0].steam = false;
            Assert.IsFalse(level.HasCh6Data);
        }

        [Test]
        public void EveryExistingLevel_ParsesWithoutCh6Data()
        {
            string[] paths = Directory.GetFiles("Assets/_Project/Data/Levels", "*.json");
            Assert.IsNotEmpty(paths);
            foreach (string path in paths)
            {
                string name = Path.GetFileName(path);
                if (name.StartsWith("Sandbox_SnowInn_", StringComparison.Ordinal)
                    || name.StartsWith("Sandbox_Platform_", StringComparison.Ordinal)
                    || name.StartsWith("Level_C6_", StringComparison.Ordinal)
                    || name.StartsWith("Sandbox_Opera_", StringComparison.Ordinal)
                    || name.StartsWith("Level_C7_", StringComparison.Ordinal)) continue; // ch6 sandboxes and levels; ch7 (fly bars, locker door)
                if (name == "Sandbox_Impossible_01.json" || name == "Sandbox_Impossible_05.json" || name == "Sandbox_Impossible_06.json"
                    || name == "Level_C1M_02_ShedHall.json" || name == "Level_C1M_07_WayBack.json"
                    || name == "Level_C1M_09_Penrose.json" || name == "Level_06_Outside.json")
                    continue; // standing doors: #1 shed, #5 partition gates, #18 pillar + yard gate (Impossible_Spaces_v0.1 §3, §7.2, §9.2), 06 roof yard (Ch1_Wing_Impossible_Beats_v0.1 §3)
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                Assert.IsFalse(level.HasCh6Data, path);
                Assert.AreEqual(LevelLayout.DefaultMeltSeconds, level.meltSeconds, path);
                Assert.AreEqual(LevelLayout.DefaultSlideSpeed, level.slideSpeed, path);
            }
        }

        [Test]
        public void IceFloor_UnknownFace_NamesTheIceFloor()
        {
            var floor = new IceFloorLayout { id = "IceF_X", face = "Up" };
            var e = Assert.Throws<FormatException>(() => _ = floor.FaceSide);
            StringAssert.Contains("IceF_X", e.Message);
            Assert.AreEqual(WallSide.Floor, new IceFloorLayout { face = "" }.FaceSide, "empty = Floor");
        }

        // ---------------------------------------------------------------- unknown / duplicate keys (LevelJsonKeys)

        [Test]
        public void UnknownIceKey_NamesLevelRoomAndIce() =>
            AssertRejected(@"""seal"": ""R_2""", @"""seal"": ""R_2"", ""melt"": 1",
                "Level 'Ch6_T': room 'Room_R' ice 'Ice_R_1' has unknown key 'melt'");

        [Test]
        public void DuplicateIceFloorKey_IsRejected() =>
            AssertRejected(@"""face"": ""Floor""", @"""face"": ""Floor"", ""face"": ""Floor""",
                "Level 'Ch6_T': room 'Room_P' ice floor 'IceF_P_1' has duplicate key 'face'");

        [Test]
        public void UnknownVectorKey_IsRejected() =>
            AssertRejected(@"""x"": 2.0, ""y"": 0, ""z"": 2.0", @"""x"": 2.0, ""y"": 0, ""w"": 2.0",
                "ice 'Ice_R_2' 'center' has unknown key 'w'");

        [Test]
        public void UnknownStandingDoorFaceKey_IsRejected() =>
            AssertRejected(@"""socketId"": ""R_3"", ""kind"": ""Fixed""", @"""socketId"": ""R_3"", ""kind"": ""Fixed"", ""wall"": ""North""",
                "Level 'Ch6_T': room 'Room_R' standing door 'TF_R_1' front has unknown key 'wall'");

        [Test]
        public void UnknownStandingDoorKey_IsRejected() =>
            AssertRejected(@"""facing"": ""East""", @"""facing"": ""East"", ""offset"": 0",
                "standing door 'TF_R_1' has unknown key 'offset'");

        [Test]
        public void UnnamedItem_IsNumbered() =>
            AssertRejected(@"""id"": ""IceF_P_1"", ", @"""bad"": 1, ", "ice floor '#0' has unknown key 'bad'");

        // ---------------------------------------------------------------- IceRect geometry

        static readonly IceRect Floor4x2 = new IceRect(new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector2(2f, 1f));

        [Test]
        public void IceRect_ContainsPointsOnThePatch()
        {
            Assert.IsTrue(Floor4x2.Contains(Vector3.zero, Vector3.up));
            Assert.IsTrue(Floor4x2.Contains(new Vector3(2f, 0f, 1f), Vector3.up), "edges count");
            Assert.IsTrue(Floor4x2.Contains(new Vector3(1f, 0.05f, 0f), Vector3.up), "within the plane tolerance");
            Assert.IsFalse(Floor4x2.Contains(new Vector3(2.01f, 0f, 0f), Vector3.up), "past the x edge");
            Assert.IsFalse(Floor4x2.Contains(new Vector3(0f, 0f, 1.01f), Vector3.up), "past the z edge");
            Assert.IsFalse(Floor4x2.Contains(new Vector3(0f, 0.2f, 0f), Vector3.up), "too far above the plane");
            Assert.IsFalse(Floor4x2.Contains(Vector3.zero, Vector3.right), "a floor is not ground for a sideways up");
            Assert.IsFalse(Floor4x2.Contains(Vector3.zero, Vector3.down), "nor upside down");
        }

        [Test]
        public void IceRect_FootprintNeedsPositiveOverlapAndARestingBottom()
        {
            Vector3 half = Vector3.one * 0.5f;
            Assert.IsTrue(Floor4x2.Overlaps(new Vector3(0f, 0.5f, 0f), half, Quaternion.identity, Vector3.up));
            Assert.IsTrue(Floor4x2.Overlaps(new Vector3(2.4f, 0.51f, 0f), half, Quaternion.identity, Vector3.up), "0.1 m of the box on ice");
            Assert.IsFalse(Floor4x2.Overlaps(new Vector3(2.5f, 0.5f, 0f), half, Quaternion.identity, Vector3.up), "touching the edge only");
            Assert.IsFalse(Floor4x2.Overlaps(new Vector3(3f, 0.5f, 0f), half, Quaternion.identity, Vector3.up), "off the ice");
            Assert.IsFalse(Floor4x2.Overlaps(new Vector3(0f, 1f, 0f), half, Quaternion.identity, Vector3.up), "airborne");
            Assert.IsFalse(Floor4x2.Overlaps(new Vector3(0f, 0.5f, 0f), half, Quaternion.identity, Vector3.right), "wrong up");
            // A 2 × 1 × 1 box turned 90° about Y reaches 1 m along x: at x = 2.9 it still overlaps by 0.1 m.
            var longBox = new Vector3(0.5f, 0.5f, 1f);
            Assert.IsTrue(Floor4x2.Overlaps(new Vector3(2.9f, 0.5f, 0f), longBox, Quaternion.Euler(0f, 90f, 0f), Vector3.up));
            Assert.IsFalse(Floor4x2.Overlaps(new Vector3(2.9f, 0.5f, 0f), longBox, Quaternion.identity, Vector3.up));
        }

        [Test]
        public void IceRect_LocalFor_SnapsToTheFaceAndFacesIntoTheRoom()
        {
            var room = new RoomLayout { roomId = "Room_Q", size = new Vector3(8f, 8f, 8f) };
            IceRect floor = IceRect.LocalFor(room, new IceFloorLayout { id = "F", face = "Floor", center = new Vector3(1f, 3f, -2f), size = new Vector3(4f, 9f, 2f) });
            AssertVector(new Vector3(1f, 0f, -2f), floor.Center, "floor: y snapped to the floor top");
            AssertVector(Vector3.up, floor.Normal, "floor normal");
            AssertHalf(new Vector2(2f, 1f), floor.HalfSize, "floor");

            IceRect ceiling = IceRect.LocalFor(room, new IceFloorLayout { id = "C", face = "Ceiling", center = new Vector3(0f, 0f, 1f), size = new Vector3(4f, 0f, 2f) });
            AssertVector(new Vector3(0f, 8f, 1f), ceiling.Center, "ceiling: inner surface");
            AssertVector(Vector3.down, ceiling.Normal, "ceiling normal");
            AssertHalf(new Vector2(2f, 1f), ceiling.HalfSize, "ceiling");

            IceRect north = IceRect.LocalFor(room, new IceFloorLayout { id = "N", face = "North", center = new Vector3(1f, 2f, 0f), size = new Vector3(4f, 2f, 0f) });
            AssertVector(new Vector3(1f, 2f, 4f), north.Center, "north wall: inner surface");
            AssertVector(Vector3.back, north.Normal, "north wall normal");
            AssertHalf(new Vector2(2f, 1f), north.HalfSize, "north: 4 m along x, 2 m up the wall");
            Assert.IsTrue(north.Contains(new Vector3(2.9f, 2.9f, 4f), Vector3.back));
            Assert.IsFalse(north.Contains(new Vector3(1f, 3.1f, 4f), Vector3.back), "past the top edge (y 1..3)");
        }

        static void AssertHalf(Vector2 expected, Vector2 actual, string what) =>
            Assert.Less(Vector2.Distance(expected, actual), 1e-4f, $"{what}: expected {expected}, got {actual}");

        static void AssertVector(Vector3 expected, Vector3 actual, string what) =>
            Assert.Less(Vector3.Distance(expected, actual), 1e-4f, $"{what}: expected {expected}, got {actual}");

        // ---------------------------------------------------------------- IceSurface / IceSurfaces (follow the shell)

        [Test]
        public void IceSurfaces_FollowTheShellPose()
        {
            var shell = new GameObject("Shell_Test");
            IceSurface surface = null;
            try
            {
                var go = new GameObject(IceSurface.ObjectPrefix + "T");
                go.transform.SetParent(shell.transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, 2f);
                surface = go.AddComponent<IceSurface>();
                surface.Configure("T", new Vector2(4f, 2f));
                IceSurfaces.Register(surface); // edit mode: OnEnable does not run for runtime components
                Assert.IsTrue(IceSurfaces.IsIceAt(new Vector3(1f, 0f, 2.5f), Vector3.up));
                Assert.IsFalse(IceSurfaces.IsIceAt(new Vector3(1f, 0f, 0f), Vector3.up), "outside the rectangle");
                Assert.IsTrue(IceSurfaces.FootprintOnIce(new Vector3(0f, 0.5f, 2f), Vector3.one * 0.5f, Quaternion.identity, Vector3.up));

                // ROTATE: +90° about +X (ceiling rolls north) takes the floor patch onto the north wall's plane.
                shell.transform.rotation = Quaternion.AngleAxis(90f, Vector3.right);
                Vector3 moved = shell.transform.TransformPoint(new Vector3(1f, 0f, 2.5f));
                Assert.IsFalse(IceSurfaces.IsIceAt(moved, Vector3.up), "a wall now: not ground for up = +Y");
                Assert.IsTrue(IceSurfaces.IsIceAt(moved, shell.transform.up), "ground for a body whose up is the patch normal");
                Assert.IsTrue(IceSurfaces.FootprintOnIce(shell.transform.TransformPoint(new Vector3(0f, 0.5f, 2f)),
                    Vector3.one * 0.5f, shell.transform.rotation, shell.transform.up));

                IceSurfaces.Unregister(surface);
                Assert.IsFalse(IceSurfaces.IsIceAt(moved, shell.transform.up), "unregistered");
            }
            finally
            {
                IceSurfaces.Unregister(surface);
                UnityEngine.Object.DestroyImmediate(shell);
            }
        }

        [Test]
        public void IceSurfaces_EmptyRegistry_IsNeverIce()
        {
            Assert.IsEmpty(IceSurfaces.All);
            Assert.IsFalse(IceSurfaces.IsIceAt(Vector3.zero, Vector3.up));
            Assert.IsFalse(IceSurfaces.FootprintOnIce(Vector3.up * 0.5f, Vector3.one * 0.5f, Quaternion.identity, Vector3.up));
        }

        // ---------------------------------------------------------------- generator: ice floors are visual only

        [Test]
        public void Generator_IceFloors_AreRenderersWithoutColliders_OnTheShell()
        {
            LevelLayout level = LevelLayout.FromJson(Base);
            RoomLayout room = Room(level, "Room_P");
            GameObject go = GreyboxRoomBuilder.BuildWith(room, new GreyboxPartRenderer(default), null,
                GreyboxRoomSolver.DefaultBandEyeHeight, new string[0]);
            try
            {
                int colliders = go.GetComponentsInChildren<Collider>(true).Length;
                LevelGameplayBuilder.BuildIceFloors(room, go.transform);
                Assert.AreEqual(colliders, go.GetComponentsInChildren<Collider>(true).Length, "presentation contract: no colliders added");

                Transform visual = go.transform.Find(GreyboxRoomBuilder.GeometryName + "/" + IceSurface.RendererPrefix + "IceF_P_1");
                Assert.IsNotNull(visual, "Geometry/IceFloor_<id>");
                Assert.IsNotNull(visual.GetComponent<Renderer>());
                Assert.Greater(visual.localPosition.y, 0f, "proud of the floor");
                Assert.Less(visual.localPosition.y, 0.01f);

                Transform point = go.transform.Find(GreyboxRoomBuilder.InteractionPointsName + "/" + IceSurface.ObjectPrefix + "IceF_P_1");
                Assert.IsNotNull(point, "InteractionPoints/IceSurface_<id>");
                var surface = point.GetComponent<IceSurface>();
                Assert.AreEqual("IceF_P_1", surface.Id);
                Assert.Less(Vector2.Distance(new Vector2(4f, 1.2f), surface.Size), 1e-4f, "size");
                IceRect rect = surface.WorldRect;
                Assert.IsTrue(rect.Contains(go.transform.TransformPoint(new Vector3(1.9f, 0f, -1.5f)), Vector3.up));
                Assert.IsFalse(rect.Contains(go.transform.TransformPoint(new Vector3(0f, 0f, 0f)), Vector3.up));
                Assert.IsFalse(go.GetComponentsInChildren<IceSurface>(true).Any(s => s.GetComponent<Renderer>() != null),
                    "the registry object is separate from the renderer");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ---------------------------------------------------------------- P0 slots: world snapshot v4, slide velocity

        [Test]
        public void WorldSnapshot_Version3_LoadsWithNothingMelted()
        {
            WorldSnapshot v3 = WorldSnapshot.FromJson("{\"version\":3,\"levelId\":\"Ch6_T\"}");
            Assert.AreEqual(4, v3.version, "upgraded in memory");
            CollectionAssert.IsEmpty(v3.melted);
            WorldSnapshot v4 = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Ch6_T\",\"melted\":[\"Ice_R_1\"]}");
            CollectionAssert.AreEqual(new[] { "Ice_R_1" }, v4.melted);
            StringAssert.Contains("\"melted\":[\"Ice_R_1\"]", v4.ToJson().Replace(" ", "").Replace("\n", ""));
        }

        [Test]
        public void MovableBody_SlideVelocity_IsZeroAndSurvivesSnapshots()
        {
            var go = new GameObject("Box_Test", typeof(BoxCollider), typeof(Rigidbody));
            try
            {
                var body = go.AddComponent<MovableBody>();
                Assert.AreEqual(Vector3.zero, body.SlideVelocity);
                MovableBody.Snapshot snapshot = body.TakeSnapshot();
                body.RestoreSnapshot(snapshot);
                Assert.AreEqual(Vector3.zero, body.SlideVelocity);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void RotationRejection_HasTheCh6Values()
        {
            Assert.IsTrue(Enum.IsDefined(typeof(RotationRejection), nameof(RotationRejection.BodySliding)));
            Assert.IsTrue(Enum.IsDefined(typeof(RotationRejection), nameof(RotationRejection.PlayerSliding)));
        }
    }
}
