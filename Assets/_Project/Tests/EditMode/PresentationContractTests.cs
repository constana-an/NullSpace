using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// The scene generator's two layers (VerticalSlice_v0.2_Plan §3.2): the look of a room comes from an
    /// <see cref="IRoomPartRenderer"/> and must never change collision, sockets or the names gameplay looks up.
    /// </summary>
    public class PresentationContractTests
    {
        const string PrototypeJson = LevelSceneGenerator.LevelsFolder + "/Prototype_01.json";

        readonly List<GameObject> m_Created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in m_Created) Object.DestroyImmediate(go);
            m_Created.Clear();
        }

        static IEnumerable<RoomLayout> PrototypeRooms() => LevelLayout.FromJson(File.ReadAllText(PrototypeJson)).rooms;

        GameObject Build(RoomLayout room, IRoomPartRenderer renderer)
        {
            GameObject go = GreyboxRoomBuilder.BuildWith(room, renderer, null, GreyboxRoomSolver.DefaultBandEyeHeight,
                new[] { "Socket_A_01", "Socket_B_01" });
            m_Created.Add(go);
            return go;
        }

        static string[] CollisionAndSockets(GameObject room) =>
            room.GetComponentsInChildren<Collider>(true)
                .Select(c => $"{c.name} {c.bounds.center} {c.bounds.size} {c.gameObject.activeSelf} {c.GetType().Name}")
                .Concat(room.transform.Find(GreyboxRoomBuilder.DoorSocketsName).Cast<Transform>()
                    .Select(s => $"{s.name} {s.position} {s.rotation.eulerAngles}"))
                .OrderBy(s => s, StringComparer.Ordinal).ToArray();

        [Test]
        public void ADifferentLook_LeavesCollisionAndSocketsUnchanged()
        {
            foreach (RoomLayout room in PrototypeRooms())
            {
                string[] greybox = CollisionAndSockets(Build(room, new GreyboxPartRenderer(default)));
                string[] other = CollisionAndSockets(Build(room, new BareQuadRenderer()));
                CollectionAssert.AreEqual(greybox, other, room.roomId);
            }
        }

        [Test]
        public void EveryPart_KeepsTheNameGameplayLooksUp()
        {
            foreach (RoomLayout room in PrototypeRooms())
            {
                GameObject go = Build(room, new BareQuadRenderer());
                Transform geometry = go.transform.Find(GreyboxRoomBuilder.GeometryName);
                foreach (BoxSpec box in GreyboxRoomSolver.SolveBoxes(room, GreyboxRoomSolver.DefaultBandEyeHeight))
                {
                    Transform part = geometry.Find(box.Name)
                                     ?? geometry.Find($"{GreyboxRoomBuilder.SafetyBandName}/{box.Name}");
                    Assert.IsNotNull(part, $"{room.roomId}: part '{box.Name}' missing");
                    Assert.IsNotNull(part.GetComponent<Renderer>(), $"{room.roomId}: part '{box.Name}' has no renderer");
                }
            }
        }

        [Test]
        public void ARendererThatAddsACollider_IsRejected()
        {
            RoomLayout room = PrototypeRooms().First();
            var ex = Assert.Throws<InvalidOperationException>(() => Build(room, new ColliderAddingRenderer()));
            StringAssert.Contains("must not touch collision", ex.Message);
            // The half-built room was never returned: find it to clean up.
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.parent == null && t.name == room.roomId) m_Created.Add(t.gameObject);
        }

        /// <summary>A stand-in for a future look: one quad per part, no scaling, no materials.</summary>
        sealed class BareQuadRenderer : IRoomPartRenderer
        {
            public GameObject RenderPart(BoxSpec box, Transform parent, bool openMembrane)
            {
                var go = new GameObject(box.Name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = box.Center;
                go.AddComponent<MeshRenderer>();
                return go;
            }
        }

        sealed class ColliderAddingRenderer : IRoomPartRenderer
        {
            public GameObject RenderPart(BoxSpec box, Transform parent, bool openMembrane)
            {
                var go = new GameObject(box.Name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshRenderer>();
                go.AddComponent<BoxCollider>();
                return go;
            }
        }
    }
}
