using System.Collections;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 4 (School_v1) through-view films (2026-11-18): open films use chapter 1's SHD_MembraneView in the
    /// warm-white film colour, captured by a PartnerDoor <see cref="MembraneThroughView"/>; with room culling, a capture
    /// shows the captured room's visible set for that render only (<see cref="RoomVisibility.ShowForCapture"/>), so a
    /// film one door away never shows a culled, empty room. Spawn in 501, open onto corridor G5 through an open cut.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC4SchoolThroughViewPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C4_School";

        [UnityTest]
        public IEnumerator OpenFilm_ShowsPartnerRoom_AndCaptureLiftsCullingOnlyForTheRender()
        {
            yield return LoadAndSettle();
            var view = Object.FindAnyObjectByType<MembraneThroughView>();
            Assert.IsNotNull(view, "School_v1 has a through-view");
            Assert.AreEqual(MembraneThroughView.CaptureMode.PartnerDoor, view.Mode);
            Assert.AreEqual(-1, view.RendererIndex, "the player camera's (default) renderer");
            yield return WaitSeconds(0.6f);
            Assert.AreEqual("Room_501", RoomName);
            // 501 opens onto corridor G5 through an open cut (a real hole, no film): G5's films are seen directly and
            // must show their partner rooms already (stair landing Q5, one door further on)
            Assert.IsTrue(view.HasViewFor("Socket_G5_w"), "G5_w (seen through the open cut) shows Q5");
            Material film = Graph.MembraneOpen;
            Assert.AreEqual("NullSpace/SHD_MembraneView", film.shader.name);
            Assert.AreEqual(0f, film.GetFloat("_EdgeMode"), "glow edge");

            var visibility = Object.FindAnyObjectByType<RoomVisibility>();
            Assert.IsNotNull(visibility, "the school culls rooms");
            Assert.IsFalse(visibility.VisibleIds.Contains("Room_101"), "the ground floor is culled from the top floor");
            RoomShell room = Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).First(r => r.RoomId == "Room_101");
            Renderer[] parts = room.GetComponentsInChildren<Renderer>(true).Where(r => r.forceRenderingOff).ToArray();
            Assert.IsNotEmpty(parts, "culled room has hidden renderers");
            Assert.IsTrue(visibility.ShowForCapture("Room_101"));
            int shown = parts.Count(r => !r.forceRenderingOff);
            Assert.Greater(shown, parts.Length / 2, "the culled room is shown for the capture");
            visibility.EndCapture();
            Assert.IsTrue(parts.All(r => r.forceRenderingOff), "hidden again after it");
        }
    }
}
