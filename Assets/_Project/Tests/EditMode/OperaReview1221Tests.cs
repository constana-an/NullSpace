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

        /// <summary>Re-review: the cloakroom's counter curtain hangs high (hem about 2.4 m), clear of the compartments' row
        /// as seen from the entrance (it came down to 1.35 m and hid the row's west half).</summary>
        [Test]
        public void CloakCurtain_HangsAboveTheCompartments()
        {
            Transform cloak = Room("Room_CLOAK");
            var curtain = cloak.Find("Geometry/OperaShell/Cloak counter curtain")?.GetComponent<MeshRenderer>();
            Assert.IsNotNull(curtain);
            float hem = curtain.bounds.min.y - cloak.position.y;
            Assert.Greater(hem, 2.25f, "hem above the compartments (top of the row about 2.2 m)");
            Assert.Less(curtain.bounds.max.y - cloak.position.y, 3.6f, "still under the ceiling");
        }

        /// <summary>Re-review: the lockers' compiled walnut is satin, not mirror-polished, so the room light leaves no
        /// bright patch above locker 07 (seen from the entrance once the counter curtain went up).</summary>
        [Test]
        public void CloakLockerWalnut_LeavesNoHighlightPatch()
        {
            var shell = Room("Room_CLOAK").Find("Geometry/OperaShell/Shell").GetComponent<MeshRenderer>();
            Material walnut = shell.sharedMaterials.First(m => m != null && m.name.Contains("BoxInteriorWalnut"));
            Assert.LessOrEqual(walnut.GetFloat("_Smoothness"), .55f);
        }

        /// <summary>Item 5: on the main line's way the post's and the tray's 13 is a small cut brass plate, not a sign.</summary>
        [TestCase("N3 Seat13_Post")]
        [TestCase("N3 Tray13_Stand")]
        public void Thirteen_IsADarkBrassFigure_ReadableFromTheAisle(string rig)
        {
            Transform t = Room("Room_STALLS").Find(rig + "/Number");
            Assert.IsNotNull(t);
            var text = t.GetComponent<TextMesh>();
            Assert.AreEqual("13", text.text);
            float line = text.GetComponent<MeshRenderer>().bounds.size.y;
            Assert.Less(line, .13f, "not the old big sign");
            Assert.Greater(line, .085f, "big enough to read from the aisle 3-4 m off (figures 6-8 cm)");
            Assert.Less(text.color.grayscale, .25f, "dark, cut into the brass");
            StringAssert.Contains("Serif", text.font.name);
        }
    }
}
