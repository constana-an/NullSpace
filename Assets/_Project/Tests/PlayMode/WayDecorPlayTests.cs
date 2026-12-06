using System;
using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Polish 2026-11-19: level 04's way lights follow the exit door's power and turn with the shell; chapter 2 F1's
    /// drop slot shows one picture board instead of its separate labels. Presentation only (no colliders).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class WayDecorPlayTests
    {
        string m_Progress;

        [SetUp]
        public void SetUp()
        {
            m_Progress = Path.Combine(Path.GetTempPath(), $"nullspace-waydecor-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Progress;
            GameProgress.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(m_Progress)) File.Delete(m_Progress);
            GameProgress.FilePathOverride = null;
            GameProgress.Reload();
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        static T Named<T>(string name) where T : Component =>
            Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.name == name);

        [UnityTest]
        public IEnumerator Level04_ExitSpillBrightensWhenThePlatePowersTheDoor_AndTurnsWithTheShell()
        {
            yield return SceneManager.LoadSceneAsync("Level_04_Gravity", LoadSceneMode.Single);
            yield return Wait(0.5f);
            DoorLightSpill exit = Named<DoorLightSpill>(DoorLightSpill.Prefix + "Socket_R_02");
            Assert.IsNotNull(exit, "warm spill at the exit door");
            Assert.AreEqual(exit.ClosedIntensity, exit.Spill.intensity, 0.01f, "the exit is unpowered at the start: dim");
            Assert.IsNull(exit.GetComponentInChildren<Collider>());
            Assert.IsNotNull(Named<Light>("WayShaft_" + "Room_X"), "sun shaft in the exit room");
            Assert.IsNotNull(Named<MeshRenderer>("WayShade_Room_E"), "louvred canopy shades the entrance room");
            Assert.IsNull(Named<DoorLightSpill>(DoorLightSpill.Prefix + "Socket_R_01"), "the way back gets no light");
            Assert.IsNull(Named<MeshRenderer>("WayLattice_" + "Room_X").GetComponentInChildren<Collider>(), "lattice is decor");

            // §4.8: box where the tray lands, then +90°: the tray closes over it, the plate powers R_02.
            RoomShell r = Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).First(s => s.RoomId == "Room_R");
            MovableBody box = Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None).First(b => b.Id == "Box_01");
            box.PlaceSaved(new Vector3(1.5f, 0.5f, 12f), box.transform.rotation, null);
            yield return Wait(0.5f);
            Vector3 before = exit.transform.forward;
            var tx = RoomRotationTransaction.Begin(r, r.Axis, 1);
            Assert.AreEqual(RotationTransactionState.Validated, tx.State, tx.Rejection.ToString());
            tx.Commit();
            yield return Wait(0.3f + DoorLightSpill.FadeSeconds + 0.2f);
            RoomGraphManager graph = Object.FindAnyObjectByType<RoomGraphManager>();
            Assert.IsTrue(graph.IsTraversable("Socket_R_02"), "the plate powers the exit");
            Assert.AreEqual(exit.OpenIntensity, exit.Spill.intensity, 0.01f, "powered exit: full spill");
            Assert.Greater(Vector3.Angle(before, exit.transform.forward), 80f, "the spill turns with the shell");
        }

        [UnityTest, Exhaustive] // F1 left the chapter table in the ch1 + ch2 merge (2026-12-02)
        public IEnumerator C2F1_DropSlotShowsOnePictureBoard_InPlaceOfItsLabels()
        {
            // Out of the table the level falls back to Greybox (its Art_v2 came from ch2's chapter style), so the
            // Art_v2 picture board is not built. Kept until the user decides whether the test (and the
            // DoorDiagrams.json entry) go or move to the merged drop-slot level.
            if (!LevelSequence.Contains("Level_C2_F1_Tipping"))
                Assert.Ignore("Level_C2_F1_Tipping is not in Chapters.json (Greybox): no Art_v2 picture board");
            yield return SceneManager.LoadSceneAsync("Level_C2_F1_Tipping", LoadSceneMode.Single);
            yield return Wait(0.3f);
            MeshRenderer board = Named<MeshRenderer>("Sign_Diagram_" + "Socket_A_box");
            Assert.IsNotNull(board, "picture board beside the drop slot");
            Assert.IsTrue(board.gameObject.activeInHierarchy);
            Assert.IsNull(board.GetComponentInChildren<Collider>(), "decor only");
            foreach (string text in new[] { "[BOX] -> PLATE", "P / [BOX] / PLATE" })
            {
                // ArtLevelStyle.SignObjectName (editor-only) rule: spaces and slashes become underscores.
                Transform sign = Named<Transform>("Sign_" + text.Replace(' ', '_').Replace('/', '_'));
                Assert.IsTrue(sign == null || !sign.gameObject.activeInHierarchy, $"'{text}' is replaced by the board");
            }
            Transform socket = Named<Transform>("Socket_A_box");
            Transform gate = socket.Find(GreyboxRoomBuilder.GateSignName);
            Assert.IsTrue(gate == null || !gate.gameObject.activeInHierarchy, "BOX ONLY is on the board");
            // On the room side of the north wall, left of the door for someone facing it.
            Vector3 local = socket.InverseTransformPoint(board.bounds.center);
            Assert.Less(local.x, -1.2f);
            Assert.Less(local.z, 0f);
        }
    }
}
