using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Final art of the box-13 side quests: it replaces the greybox look of three fixtures and leaves their
    /// collision alone (2026-12-20: the opera's furniture pass had wrapped the new meshes in extra boxes).</summary>
    public class OperaSide13ArtTests
    {
        [TestCase("Room_STALLS", "Seat13_Post", "SeatPost")]
        [TestCase("Room_STALLS", "Tray13_Stand", "TicketStand")]
        [TestCase("Room_LOGE13", "Case13_", "BoxCase")]
        public void Art_CoversItsFixture_AndAddsNoCollision(string roomId, string fixture, string piece)
        {
            const string path = LevelSceneGenerator.ScenesFolder + "/Level_C7_Opera.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Transform room = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RoomShell>(true))
                    .Single(r => r.name == roomId).transform;
                var grey = room.Find(GreyboxRoomBuilder.GeometryName).GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.name.StartsWith("Fixture_" + fixture)).ToArray();
                Assert.IsNotEmpty(grey, "greybox fixture");
                Assert.IsFalse(grey.Any(r => r.enabled), "its greybox look is off");
                Transform collision = room.Find(GreyboxRoomBuilder.CollisionName);
                foreach (var g in grey)
                    Assert.IsTrue(collision.Find(g.name).GetComponent<BoxCollider>().enabled, g.name + " still collides");

                var art = room.GetComponentsInChildren<MeshFilter>(true)
                    .Single(f => f.sharedMesh != null && f.sharedMesh.name == OperaBackstage.Side13Mesh + piece);
                Bounds shown = art.GetComponent<MeshRenderer>().bounds, solid = grey[0].bounds;
                foreach (var g in grey) solid.Encapsulate(g.bounds);
                Assert.Less(Vector3.Distance(shown.center, solid.center), .12f, $"{shown} on {solid}");
                Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true), "render only");

                solid.Expand(.1f);
                Transform props = collision.Find(OperaPropCollision.GroupName);
                var extra = props == null ? new string[0] : props.GetComponentsInChildren<BoxCollider>(true)
                    .Where(c => solid.Contains(c.bounds.center)).Select(c => $"{c.name} {c.bounds}").ToArray();
                Assert.IsEmpty(extra, "collision grown around the art: " + string.Join("; ", extra));
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        /// <summary>The cloakroom's blank compartment is the north row's last cell (user 2026-12-20 "挪进去"): beside 12 at
        /// the row's pitch, its door is the row's door without a number, the row's dividers on both sides, no taller or
        /// further out than its neighbour, nothing left of it on the west wall, and its plates are the lockers' walnut.</summary>
        [Test]
        public void CloakCompartment_IsTheRowsLastCell()
        {
            const string path = LevelSceneGenerator.ScenesFolder + "/Level_C7_Opera.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Transform room = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RoomShell>(true))
                    .Single(r => r.name == "Room_CLOAK").transform;
                Transform geometry = room.Find(GreyboxRoomBuilder.GeometryName);
                Transform points = room.Find(GreyboxRoomBuilder.InteractionPointsName);
                Vector3 Slot(string id) => points.Find("ItemSlot_" + id).localPosition;
                Vector3 h12 = Slot("Locker_12"), h13 = Slot("Locker_13"), h11 = Slot("Locker_11");
                float cell = h12.x - h11.x;
                Assert.AreEqual(h12.y, h13.y, .001f, "holder 13 on the row's ledge");
                Assert.AreEqual(h12.z, h13.z, .001f, "holder 13 in the row's line");
                Assert.AreEqual(h12.x + cell, h13.x, .001f, "13 is the cell after 12");

                var names = geometry.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToList();
                names.AddRange(room.GetComponentsInChildren<Transform>(true).Select(t => t.name));
                Assert.IsFalse(names.Any(n => n == C7GreyboxDressing.CompartmentPrefix + "Number_13"), "no number on 13");
                Assert.IsFalse(names.Any(n => n == C7GreyboxDressing.CompartmentPrefix + "Door_13"), "13 has its own (moving) door");
                Assert.IsTrue(names.Any(n => n == C7GreyboxDressing.CompartmentPrefix + "Number_12"), "12 keeps its number");
                Assert.IsFalse(names.Any(n => n == "N1 divider"), "the row's own dividers, no extra ones");
                foreach (float x in new[] { h13.x - cell * .5f, h13.x + cell * .5f })
                    Assert.IsTrue(names.Any(n => n == $"{C7GreyboxDressing.CompartmentPrefix}Divider_{x:0.00}"), $"divider at {x:0.00}");
                Renderer Leaf(string id) => room.GetComponentsInChildren<NullSpace.Puzzles.MovingPlatform>(true).Single(m => m.Id == id)
                    .transform.Find($"{OperaBackstage.LockerDoorPrefix}{id.Substring(6, 2)}/Leaf").GetComponent<Renderer>();
                Assert.IsTrue(Leaf("Locker13_Door").enabled, "13's door shows, riding on its platform");
                Assert.AreEqual(Leaf("Locker07_Door").sharedMaterial, Leaf("Locker13_Door").sharedMaterial, "the row's door look");

                Transform shell = geometry.Find($"{OperaLevelStyle.ShellName}/Shell");
                Assert.IsNotNull(shell, "compiled shell");
                Vector3[] v = shell.GetComponent<MeshFilter>().sharedMesh.vertices
                    .Select(p => room.InverseTransformPoint(shell.TransformPoint(p))).ToArray();
                (float top, float front) Column(float x)
                {
                    var c = v.Where(p => Mathf.Abs(p.x - x) < cell * .55f && p.z > h13.z && p.y > 1.0f && p.y < 2.6f).ToArray();
                    return (c.Max(p => p.y), c.Min(p => p.z));
                }
                var (top12, front12) = Column(h12.x);
                var (top13, front13) = Column(h13.x);
                Assert.LessOrEqual(top13, top12 + .005f, $"13's top {top13:0.000} m, 12's {top12:0.000} m");
                Assert.GreaterOrEqual(front13, front12 - .005f, $"13 stands out to {front13:0.000} m, 12 to {front12:0.000} m");
                Assert.IsFalse(v.Any(p => p.x > -2.35f && p.x < -1.7f && p.z > .4f && p.z < 1.3f && p.y > 1.0f && p.y < 2.3f),
                    "nothing left of the old wall case on the west wall");

                Material plate(string id) => points.Find($"ItemSlot_{id}/ItemSlot_{id}_Base").GetComponent<MeshRenderer>().sharedMaterial;
                Material lockers = shell.GetComponent<MeshRenderer>().sharedMaterials
                    .Single(m => m.name.Contains(OperaBackstage.LockerPlateMaterial));
                foreach (string id in new[] { "Locker_12", "Locker_13", "Locker07_Niche", "Locker13_Niche" })
                    Assert.AreEqual(lockers.GetTexture("_BaseMap"), plate(id).GetTexture("_BaseMap"), id + "'s plate is the lockers' walnut");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        /// <summary>Review 2026-12-21: the row's doors were flat pale panels with blue sans numbers. Each is a walnut door
        /// with a raised frame and a brass plate carrying its number in serif figures; 13's the same without the plate.
        /// The moving doors' parts ride on their platforms; the greybox panels are off.</summary>
        [Test]
        public void CloakDoors_AreWalnutWithBrassNumberPlates()
        {
            const string path = LevelSceneGenerator.ScenesFolder + "/Level_C7_Opera.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Transform room = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RoomShell>(true))
                    .Single(r => r.name == "Room_CLOAK").transform;
                var doors = room.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(OperaBackstage.LockerDoorPrefix)).ToArray();
                Assert.AreEqual(13, doors.Length, "one door per compartment");
                Material wood = doors[0].Find("Leaf").GetComponent<Renderer>().sharedMaterial;
                foreach (Transform door in doors)
                {
                    string code = door.name.Substring(OperaBackstage.LockerDoorPrefix.Length);
                    Assert.AreEqual(wood, door.Find("Leaf").GetComponent<Renderer>().sharedMaterial, code + ": the row's walnut");
                    Assert.AreEqual(2, door.Cast<Transform>().Count(t => t.name == "Stile"), code + ": framed");
                    Transform plate = door.Find(OperaBackstage.LockerPlatePrefix + code);
                    TextMesh number = door.GetComponentInChildren<TextMesh>(true);
                    if (code == "13")
                    {
                        Assert.IsNull(plate, "13: no plate");
                        Assert.IsNull(number, "13: no number");
                        continue;
                    }
                    Assert.IsNotNull(plate, code + ": brass plate");
                    StringAssert.Contains("Brass", plate.GetComponent<Renderer>().sharedMaterial.name);
                    Assert.AreEqual(code, number.text);
                    StringAssert.Contains("Serif", number.font.name, code + ": serif figures");
                    Assert.Less(number.transform.localPosition.z, plate.localPosition.z - plate.localScale.z * .5f, code + ": on the plate's face");
                }
                foreach (string id in new[] { "Locker07_Door", "Locker13_Door" })
                {
                    var leaf = room.GetComponentsInChildren<NullSpace.Puzzles.MovingPlatform>(true).Single(m => m.Id == id);
                    Assert.IsTrue(leaf.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), id + " keeps its collider");
                    Assert.IsTrue(leaf.transform.Find(OperaBackstage.LockerDoorPrefix + id.Substring(6, 2)) != null, id + ": the door rides on it");
                }
                var greyDoors = room.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.name.StartsWith(C7GreyboxDressing.CompartmentPrefix + "Door_") && r.enabled).Select(r => r.name).ToArray();
                Assert.IsEmpty(greyDoors, "greybox panels off");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
