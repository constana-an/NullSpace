using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Final art of the box-13 side quests: it replaces the greybox look of four fixtures and leaves their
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
    }
}
