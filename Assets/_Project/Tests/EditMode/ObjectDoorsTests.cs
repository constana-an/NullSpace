using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class ObjectDoorsTests
    {
        const string Levels = "Assets/_Project/Data/Levels/";
        const string Sandbox = "Sandbox_ObjectDoors_01";
        const float Epsilon = 1e-5f;
        static LevelLayout Load(string id) => LevelLayout.FromJson(File.ReadAllText(Levels + id + ".json"));
        static DoorSocketInfo Socket(DoorPasses passes, float limit = 0f) =>
            new DoorSocketInfo("door", "room", false, "", true, true, passes: passes, maxObjectSize: limit);

        static IEnumerable<TestCaseData> PassCases()
        {
            // -1 represents a missing end. Its rule and size limit must both be ignored.
            for (int a = -1; a < 3; a++)
            for (int b = -1; b < 3; b++)
            foreach (BodyClass body in new[] { BodyClass.Player, BodyClass.Object })
            foreach (float limitA in new[] { 0f, 0.5f, 1f })
            foreach (float limitB in new[] { 0f, 0.5f, 1f })
            foreach (float size in new[] { 0.5f - 0.0002f, 0.5f - 0.0001f, 0.5f,
                         0.5f + 0.0001f, 0.5f + 0.0002f, 1f, 2.2f })
                yield return new TestCaseData(a, b, body, limitA, limitB, size);
        }

        [TestCaseSource(nameof(PassCases))]
        public void PassRules_TwoEnds_TypeBeforeSize_AndNullIsUnrestricted(
            int a, int b, BodyClass body, float limitA, float limitB, float size)
        {
            DoorSocketInfo left = a < 0 ? null : Socket((DoorPasses)a, limitA);
            DoorSocketInfo right = b < 0 ? null : Socket((DoorPasses)b, limitB);
            bool TypeAllows(int rule) => rule < 0 || rule == (int)DoorPasses.Both
                || rule == (int)(body == BodyClass.Player ? DoorPasses.PlayerOnly : DoorPasses.ObjectOnly);
            float[] limits = new[] { a < 0 ? 0f : limitA, b < 0 ? 0f : limitB }.Where(x => x > 0f).ToArray();
            float limit = limits.Length == 0 ? 0f : limits.Min();
            PassBlock expected = !TypeAllows(a) || !TypeAllows(b) ? PassBlock.TypeBlocked
                : body == BodyClass.Object && limit > 0f && size > limit + 0.0001f ? PassBlock.TooLarge : PassBlock.None;
            Assert.AreEqual(0.0001f, PassRules.SizeTolerance);
            Assert.AreEqual(limit, PassRules.Limit(left, right));
            Assert.AreEqual(expected, PassRules.Why(left, right, body, size));
            Assert.AreEqual(expected == PassBlock.None, PassRules.CanPass(left, right, body, size));
        }

        [TestCase("PlayerOnly", 0f, false)]
        [TestCase("ObjectOnly", 0f, false)]
        [TestCase("Both", 0.5f, false)]
        [TestCase("Unknown", 0f, true)]
        [TestCase("Both", -0.01f, true)]
        [TestCase("Both", 2.2001f, true)]
        public void InvalidDoorRule_ThrowsFormatException(string passes, float limit, bool enabled)
        {
            LevelLayout level = Load(Sandbox);
            // Remove the sandbox's other special rules so the mutated door is the sole possible failure.
            foreach (DoorLayout door in level.rooms.SelectMany(r => r.doors))
            { door.passes = "Both"; door.maxObjectSize = 0f; }
            level.objectTraversal = enabled;
            DoorLayout changed = level.rooms[0].doors[0];
            changed.passes = passes;
            changed.maxObjectSize = limit;
            FormatException error = Assert.Throws<FormatException>(() => LevelLayout.FromJson(JsonUtility.ToJson(level)));
            StringAssert.Contains(changed.socketId, error.Message);
            StringAssert.Contains(!enabled ? "objectTraversal" : passes == "Unknown" ? "passes" : "maxObjectSize", error.Message);
        }

        [TestCase(0f)]
        [TestCase(2.2f)]
        public void ObjectSizeLimit_ValidEndpointsLoad(float limit)
        {
            LevelLayout level = Load(Sandbox);
            level.rooms[0].doors[0].maxObjectSize = limit;
            Assert.DoesNotThrow(() => LevelLayout.FromJson(JsonUtility.ToJson(level)));
        }

        [Test]
        public void OmittedObjectTraversal_AlsoRejectsSpecialDoorRules()
        {
            const string json = "{\"levelId\":\"test\",\"rooms\":[{\"roomId\":\"room\",\"size\":{\"x\":8,\"y\":4,\"z\":8},"
                + "\"doors\":[{\"socketId\":\"gate\",\"wall\":\"North\",\"passes\":\"PlayerOnly\"}]}]}";
            StringAssert.Contains("objectTraversal", Assert.Throws<FormatException>(() => LevelLayout.FromJson(json)).Message);
        }

        [TestCase("Level_01_Entry")]
        [TestCase("Level_02_Rotation")]
        [TestCase("Level_03_Connection")]
        [TestCase("Level_04_Gravity")]
        [TestCase("Level_05_Recursion")]
        // Level_06_Outside left this list 2026-12-02: the merged chapter's finale sends a box through a door (Level06DataTests)
        [TestCase("Prototype_01")]
        public void LegacyLevel_LoadedManagerKeepsTraversalDisabled(string id)
        {
            LevelLayout level = Load(id);
            Assert.IsFalse(level.objectTraversal);
            foreach (DoorLayout door in level.rooms.SelectMany(r => r.doors))
            {
                Assert.AreEqual(DoorPasses.Both, door.PassRule, door.socketId);
                Assert.AreEqual(0f, door.maxObjectSize, door.socketId);
            }
            // RoomGraphManager.Awake builds exactly this (Graph = FromLayout, ObjectTraversalEnabled = layout.objectTraversal);
            // Awake cannot run in an edit-mode scene (Unity asserts on SendMessage), so test the same inputs directly.
            RoomGraph graph = RoomGraph.FromLayout(level);
            Assert.AreEqual(level.rooms.Count, graph.Rooms.Count, "JSON actually initialised the graph");
            Assert.IsFalse(level.objectTraversal);
            Assert.IsTrue(graph.Sockets.All(s => s.Passes == DoorPasses.Both && s.MaxObjectSize == 0f));
        }

        [Test]
        public void ObjectOnlySpawnExit_WarnsOnlyWhenNoPlayerExitExists()
        {
            LevelLayout level = Load(Sandbox);
            RoomLayout spawn = level.rooms.Single(r => r.roomId == "Room_A");
            Assert.IsNull(level.ObjectOnlySpawnExitWarning());
            spawn.doors = new List<DoorLayout> { spawn.doors.Single(d => d.socketId == "Socket_A_03") };
            StringAssert.Contains("Room_A", level.ObjectOnlySpawnExitWarning());
            spawn.doors.Add(new DoorLayout { socketId = "playerExit", passes = "PlayerOnly" });
            Assert.IsNull(level.ObjectOnlySpawnExitWarning());
        }

        static DoorFrame Frame(Vector3 center, Vector3 normal, Vector3 up) =>
            new DoorFrame(center, Quaternion.LookRotation(normal, up), 2.2f, 2.2f, 0.25f, Vector3.down, Vector3.zero);

        [Test]
        public void TraversalConstants_MatchFrozenContract()
        {
            Assert.AreEqual(0.5f, ObjectTraversal.RearmMargin);
            Assert.AreEqual(1f, ObjectTraversal.RetryInterval);
            Assert.AreEqual(0.05f, ObjectTraversal.ExitBoxShrink);
        }

        [TestCase("wall-wall")]
        [TestCase("wall-floor")]
        [TestCase("floor-wall")]
        [TestCase("wall-ceiling")]
        [TestCase("self-loop")]
        public void ExitPosition_WholeBoxFitsInsideTargetExitBox(string route)
        {
            DoorFrame source = Frame(new Vector3(0f, 1.1f, 4f), route == "floor-wall" ? Vector3.down : Vector3.forward,
                route == "floor-wall" ? Vector3.forward : Vector3.up);
            Vector3 normal = route == "wall-floor" ? Vector3.down : route == "wall-ceiling" ? Vector3.up : Vector3.back;
            DoorFrame target = Frame(new Vector3(10f, 2f, 20f), normal,
                Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up);
            if (route == "self-loop") target = Frame(new Vector3(0f, 1.1f, -4f), Vector3.back, Vector3.up);
            foreach (float size in new[] { 0.5f, 1f })
            foreach (Vector3 local in new[] { Vector3.zero, new Vector3(4f, -4f, 0.1f), new Vector3(-4f, 4f, 5f) })
            {
                Vector3 center = source.Center + source.Rotation * local;
                Vector3 exit = ObjectTraversal.ExitPosition(source, target, center, size);
                Vector3 delta = exit - target.InnerCenter;
                float depth = Vector3.Dot(delta, -target.Normal);
                Assert.GreaterOrEqual(depth, size * 0.5f + 0.01f - Epsilon);
                Assert.LessOrEqual(depth + size * 0.5f, 1f + 0.01f + Epsilon);
                Assert.LessOrEqual(Mathf.Abs(Vector3.Dot(delta, target.Right)), 1.1f - size * 0.5f + Epsilon);
                Assert.LessOrEqual(Mathf.Abs(Vector3.Dot(delta, target.Up)), 1.1f - size * 0.5f + Epsilon);
                Assert.IsTrue(ObjectTraversal.Fits(target, exit, size));
                Vector3 mapped = DoorTraversalSolver.RigidPoint(source, target, center) - target.InnerCenter;
                Assert.AreEqual(Mathf.Clamp(Vector3.Dot(mapped, target.Right), -1.1f + size / 2f, 1.1f - size / 2f),
                    Vector3.Dot(delta, target.Right), Epsilon, "mapping preserves lateral coordinate until clamped");
            }
        }

        [TestCase(0.5f)]
        [TestCase(1f)]
        public void Fits_RequiresEntireCubeInsideBothOpeningAxes(float size)
        {
            foreach (Vector3 normal in new[] { Vector3.forward, Vector3.down, Vector3.up })
            {
                DoorFrame frame = Frame(new Vector3(3f, 4f, 5f), normal,
                    normal.y == 0f ? Vector3.up : Vector3.forward);
                float edge = 1.1f - size / 2f;
                foreach (float sign in new[] { -1f, 1f })
                foreach (Vector3 axis in new[] { frame.Right, frame.Up })
                {
                    Assert.IsTrue(ObjectTraversal.Fits(frame, frame.Center + axis * edge * sign, size));
                    Assert.IsFalse(ObjectTraversal.Fits(frame, frame.Center + axis * (edge + 0.002f) * sign, size));
                }
            }
        }

        [Serializable] class CopyEntry { public string key; public string en; public string zh; }
        [Serializable] class CopyTable { public List<CopyEntry> entries; }

        [Test]
        public void ScannerLabels_AndBilingualKeysAreComplete()
        {
            UiLanguage saved = UiText.Language;
            try
            {
                UiText.Language = UiLanguage.English;
                Assert.IsNull(ScannerView.PassLabel(null));
                Assert.IsNull(ScannerView.PassLabel(Socket(DoorPasses.Both)));
                Assert.AreEqual("BOX ONLY", ScannerView.PassLabel(Socket(DoorPasses.ObjectOnly)));
                Assert.AreEqual("PLAYER ONLY", ScannerView.PassLabel(Socket(DoorPasses.PlayerOnly)));
                Assert.AreEqual("MAX 0.5 m", ScannerView.PassLabel(Socket(DoorPasses.Both, 0.5f)));
                Assert.AreEqual("BOX ONLY  MAX 0.5 m", ScannerView.PassLabel(Socket(DoorPasses.ObjectOnly, 0.5f)));
                CopyTable table = JsonUtility.FromJson<CopyTable>(File.ReadAllText("Assets/_Project/Resources/UiStrings.json"));
                foreach (string key in new[] { "scanner.boxOnly", "scanner.playerOnly", "scanner.maxSize", "toast.boxOnly" })
                {
                    CopyEntry entry = table.entries.Single(e => e.key == key);
                    Assert.IsNotEmpty(entry.en, key);
                    Assert.IsNotEmpty(entry.zh, key); // inspect JSON: UiText.Get would hide missing zh with its fallback
                    Assert.IsTrue(UiText.Has(key));
                    foreach (UiLanguage language in new[] { UiLanguage.English, UiLanguage.Chinese })
                        Assert.DoesNotThrow(() => UiText.Get(language, key, key == "toast.boxOnly" ? (object)"A_03" : 0.5f));
                }
                UiText.Language = UiLanguage.Chinese;
                Assert.AreEqual(UiText.Get("scanner.boxOnly"), ScannerView.PassLabel(Socket(DoorPasses.ObjectOnly)));
                Assert.AreEqual(UiText.Get("scanner.playerOnly"), ScannerView.PassLabel(Socket(DoorPasses.PlayerOnly)));
                Assert.AreEqual(UiText.Get("scanner.maxSize", 0.5f), ScannerView.PassLabel(Socket(DoorPasses.Both, 0.5f)));
            }
            finally { UiText.Language = saved; }
        }

        [Test]
        public void Sandbox_GateSignsExistOnlyForNonDefaultDoors()
        {
            LevelLayout level = Load(Sandbox);
            Assert.IsTrue(level.objectTraversal);
            var expected = new Dictionary<string, string>
            {
                ["Socket_A_02"] = "MAX 0.5 m", ["Socket_A_03"] = "BOX ONLY", ["Socket_B_02"] = "PLAYER ONLY"
            };
            CollectionAssert.AreEquivalent(expected.Keys, level.rooms.SelectMany(r => r.doors)
                .Where(d => d.PassRule != DoorPasses.Both || d.maxObjectSize != 0f).Select(d => d.socketId));
            RoomGraph graph = RoomGraph.FromLayout(level);
            Assert.AreEqual(PassBlock.TooLarge, graph.PassBlockAt("Socket_A_02", BodyClass.Object, 1f));
            Assert.AreEqual(PassBlock.TypeBlocked, graph.PassBlockAt("Socket_D_01", BodyClass.Player, 0f), "target end restricts reverse travel");
            Assert.AreEqual(PassBlock.TypeBlocked, graph.PassBlockAt("Socket_E_01", BodyClass.Object, 0.5f));
            foreach (RoomLayout room in level.rooms)
            {
                GameObject root = GreyboxRoomBuilder.Build(room, default);
                try
                {
                    foreach (DoorLayout door in room.doors)
                    {
                        expected.TryGetValue(door.socketId, out string text);
                        Assert.AreEqual(text, GreyboxRoomBuilder.GateSignText(door));
                        Transform sign = root.transform.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{door.socketId}/{GreyboxRoomBuilder.GateSignName}");
                        Assert.AreEqual(text != null, sign != null, door.socketId);
                        if (sign == null) continue;
                        Assert.AreEqual(text, sign.GetComponent<TextMesh>().text);
                        Assert.IsEmpty(sign.GetComponentsInChildren<Collider>());
                    }
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        // Door funnel (playtest 2026-12-07, ch5 E4 ×½): a 0.6 m box at a 1.1 m door has 0.25 m a side.
        [Test]
        public void Funnel_SteersOnlyANearOffLineBoxAtATightDoor()
        {
            const float W = 1.1f, S = 0.6f, Step = 0.04f;
            // 0.1 m onto the post, 0.5 m short of the plane, pushed straight: steered towards the centre, softly.
            float shift = ObjectTraversal.FunnelShift(0.35f, -0.5f, 1f, W, S, Step);
            Assert.That(shift, Is.EqualTo(-ObjectTraversal.FunnelRate * Step).Within(Epsilon));
            Assert.That(ObjectTraversal.FunnelShift(-0.35f, -0.5f, 1f, W, S, Step), Is.EqualTo(-shift).Within(Epsilon));
            // Last bit: stops once it clears the post by FunnelClear (never past the centre line).
            Assert.That(ObjectTraversal.FunnelShift(0.21f, -0.5f, 1f, W, S, 1f), Is.EqualTo(-0.01f).Within(Epsilon));
            Assert.That(ObjectTraversal.FunnelShift(0.2f, -0.5f, 1f, W, S, Step), Is.EqualTo(0f));
            Assert.That(ObjectTraversal.FunnelShift(0f, -0.5f, 1f, W, S, Step), Is.EqualTo(0f));
            // Plainly off line, too far back, already through, pushed at an angle: untouched.
            Assert.That(ObjectTraversal.FunnelShift(0.6f, -0.5f, 1f, W, S, Step), Is.EqualTo(0f));
            Assert.That(ObjectTraversal.FunnelShift(0.35f, -1.5f, 1f, W, S, Step), Is.EqualTo(0f));
            Assert.That(ObjectTraversal.FunnelShift(0.35f, 0.1f, 1f, W, S, Step), Is.EqualTo(0f));
            Assert.That(ObjectTraversal.FunnelShift(0.35f, -0.5f, 0.7f, W, S, Step), Is.EqualTo(0f));
            // Ordinary doors (2.2 m, 0.8 m box: 0.7 m a side) and doors the box cannot fit: never steered.
            Assert.That(ObjectTraversal.FunnelShift(0.8f, -0.5f, 1f, 2.2f, 0.8f, Step), Is.EqualTo(0f));
            Assert.That(ObjectTraversal.FunnelShift(0.1f, -0.5f, 1f, 0.5f, S, Step), Is.EqualTo(0f));
        }
    }
}
