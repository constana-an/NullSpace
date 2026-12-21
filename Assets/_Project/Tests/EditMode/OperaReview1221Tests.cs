using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch7 playtest review of 2026-12-21, checked in the generated opera scene.</summary>
    public class OperaReview1221Tests
    {
        static Transform Room(string roomId)
        {
            const string path = LevelSceneGenerator.ScenesFolder + "/Level_C7_Opera.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RoomShell>(true))
                .Single(r => r.name == roomId).transform;
        }

        /// <summary>Item 7: the chandelier's call in the stalls stands on the floor (it floated 8 cm up, a bare rod).</summary>
        [Test]
        public void StallsCall_StandsOnTheFloor()
        {
            Transform stalls = Room("Room_STALLS");
            Transform call = stalls.Find("ChandelierGallery/StallsCall");
            Assert.IsNotNull(call);
            float floor = stalls.position.y;
            float low = call.GetComponentsInChildren<MeshRenderer>(true).Min(r => r.bounds.min.y);
            Assert.That(low - floor, Is.InRange(.0005f, .01f), "on the carpet, not in it and not above it");
            Assert.AreEqual(1, call.GetComponentsInChildren<Collider>(true).Length, "only the call's own box");
        }
    }
}
