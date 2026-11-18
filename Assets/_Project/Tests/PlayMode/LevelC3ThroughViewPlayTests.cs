using System.Collections;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 3 (Comic_v2) through-view films (2026-11-18): open films use chapter 1's SHD_MembraneView with the comic
    /// rim band, captured by a PartnerDoor <see cref="MembraneThroughView"/> with the comic renderer, and the seamless
    /// crossing still works. Level_C3_F1_SunTumbler: spawn in H, H_01 (north) ↔ IA_01.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3ThroughViewPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C3_F1_SunTumbler";

        [UnityTest]
        public IEnumerator OpenFilm_ShowsPartnerRoom_AndCrossingIsSeamless()
        {
            yield return LoadAndSettle();
            var view = Object.FindAnyObjectByType<MembraneThroughView>();
            Assert.IsNotNull(view, "Comic_v2 levels have a through-view");
            Assert.AreEqual(MembraneThroughView.CaptureMode.PartnerDoor, view.Mode);
            Assert.GreaterOrEqual(view.RendererIndex, 0, "captures with the comic renderer (ink lines)");
            Assert.IsEmpty(view.GetComponentsInChildren<Collider>(true), "presentation only");
            yield return WaitSeconds(0.6f); // leaves swing open (0.4 s), cubes captured
            Assert.IsTrue(view.HasViewFor("Socket_H_01"), "H_01 shows IA");
            Material film = Graph.MembraneOpen;
            Assert.AreEqual("NullSpace/SHD_MembraneView", film.shader.name);
            Assert.AreEqual(1f, film.GetFloat("_EdgeMode"), "comic rim band edge");

            DoorFrame f = Graph.FrameOf("Socket_H_01");
            Vector3 n = Vector3.ProjectOnPlane(f.Normal, Vector3.up).normalized;
            Motor.Teleport(f.LowestPoint - n * 1.6f, Quaternion.LookRotation(n, Vector3.up));
            yield return WaitSeconds(0.3f);
            Press(m_Keyboard.wKey);
            float end = RobotTime + 4f;
            try
            {
                while (Traversal.TraversalCount == 0 && RobotTime < end) yield return null;
            }
            finally { Release(m_Keyboard.wKey); }
            Assert.AreEqual(1, Traversal.TraversalCount);
            Assert.IsTrue(Traversal.LastTraversalSeamless, "gravity-compatible crossing is seamless");
            yield return WaitSeconds(0.6f);
            Assert.AreEqual("Room_IA", RoomName);
            Assert.IsTrue(view.HasViewFor("Socket_IA_01"), "looking back, IA_01 shows H");
        }
    }
}
