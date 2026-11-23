using System.Collections;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5 A9 (ArtBible/Ch5_A9_Plan.md P0): in the generated <c>Sandbox_Boullee_02</c> the connected, passable membranes
    /// show the room on the other side (PartnerDoor <see cref="MembraneThroughView"/> + <see cref="BoulleeThroughViewRig"/>),
    /// each in its own room's grade; the offline red door and the unconnected one show none; a capture of the dome hall
    /// during the closing moment records the end state; and crossing from the night hall into the sunlit shadow hall,
    /// the hall's mirror sun is on from the first frame after the swap.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class BoulleeThroughViewPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Boullee_02";

        static MembraneThroughView View => Object.FindAnyObjectByType<MembraneThroughView>();
        static BoulleeThroughViewRig Rig => Object.FindAnyObjectByType<BoulleeThroughViewRig>();
        static RoomShell RoomOf(string id)
        {
            foreach (RoomShell r in Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
                if (r.RoomId == id) return r;
            return null;
        }

        public override void Setup()
        {
            base.Setup();
            BoulleeDomeReveal.ForceReplay = false;
            BoulleeDomeReveal.TimeScaleForTests = 1f;
        }

        IEnumerator WaitIdle(float timeout = 3f)
        {
            yield return WaitSeconds(0.3f);
            yield return WaitUntil(() => !View.Capturing, timeout);
        }

        [UnityTest]
        public IEnumerator ConnectedDoors_ShowThePartnerRoom_InItsOwnGrade()
        {
            yield return LoadAndSettle();
            MembraneThroughView view = View;
            BoulleeThroughViewRig rig = Rig;
            Assert.IsNotNull(view, "the Boullée style installs the through-view");
            Assert.IsNotNull(rig, "and its rig");
            Assert.AreEqual(MembraneThroughView.CaptureMode.PartnerDoor, view.Mode);

            // stand in the hall: its films and the neighbours' (anteroom, shadow hall) are wanted
            Motor.Teleport(new Vector3(0f, 0f, 6f), Quaternion.identity);
            yield return WaitIdle();
            foreach (string s in new[] { "Socket_H_01", "Socket_H_02", "Socket_A_01", "Socket_B_01" })
                Assert.IsTrue(view.HasViewFor(s), $"{s} shows its partner room");
            Assert.IsFalse(view.HasViewFor("Socket_A_02"), "the offline red door shows no room");
            Assert.IsFalse(view.HasViewFor("Socket_A_03"), "the unconnected door shows no room");

            Vector4 b = rig.GradeOf(RoomOf("Room_B")), h = rig.GradeOf(RoomOf("Room_H"));
            Assert.AreEqual(-0.35f, b.x, 1e-4f, "shadow hall: dusk grade");
            Assert.AreEqual(1f, b.y, 1e-4f);
            Assert.AreEqual(0.9f, h.x, 1e-4f, "night hall grade");
            Assert.AreEqual(0.86f, h.y, 1e-4f, "night grade saturation");
            Assert.AreEqual(0.9f, rig.EyeGrade.x, 0.05f, "the camera in the hall has the hall's grade");

            Renderer film = RoomOf("Room_H").transform.Find("Geometry/Membrane_Socket_H_02").GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            film.GetPropertyBlock(block);
            Assert.AreEqual(b, block.GetVector("_ViewGrade"), "H_02's film shows the shadow hall in its own grade");
            Bounds box = rig.BoxOf(RoomOf("Room_H"));
            Assert.Greater(box.max.y, 30f, "the dome hall's box is its art (the dome), not the 4 m gameplay box");
        }

        [UnityTest]
        public IEnumerator HallCapture_DuringTheClosing_RecordsTheEndState()
        {
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            RoomShell hall = RoomOf("Room_H");
            Motor.Teleport(new Vector3(0.5f, 0f, 3.5f), Quaternion.Euler(0f, 180f, 0f));
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State);
            yield return WaitSeconds(1.5f);
            Assert.IsFalse(reveal.RingsAtRest, "the dome is closing");

            int hallCaptures = 0, atRest = 0;
            void OnCapture(RoomShell room, Vector3 _)
            {
                if (room != hall) return;
                hallCaptures++;
                if (reveal.RingsAtRest && Shader.GetGlobalFloat("_BoulleeStarClock") >= BoulleeDomeTimeline.FinalStarClock) atRest++;
            }
            MembraneThroughView.CaptureStarting += OnCapture;
            try
            {
                View.MarkRoomStale(hall);
                yield return WaitIdle();
            }
            finally { MembraneThroughView.CaptureStarting -= OnCapture; }
            Assert.Greater(hallCaptures, 0, "the films that show the hall were re-captured");
            Assert.AreEqual(hallCaptures, atRest, "every capture of the hall saw the end state (closed, every star)");
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State);
            Assert.IsFalse(reveal.RingsAtRest, "the running pose is back after the capture");
        }

        [UnityTest]
        public IEnumerator CrossingIntoTheShadowHall_TheSunIsOn_FromTheFirstFrame()
        {
            yield return LoadAndSettle();
            BoulleeMirrorLight mirror = Object.FindAnyObjectByType<BoulleeMirrorLight>();
            Assert.IsNotNull(mirror);
            Motor.Teleport(new Vector3(2.6f, 0f, 8.5f), Quaternion.identity);
            yield return WaitIdle();
            Assert.IsFalse(mirror.Active, "night hall: the mirror sun is off");
            Vector3 door = new Vector3(2.6f, 1f, 13f);
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            int start = Traversal.SeamlessPassCount;
            float end = RobotTime + 6f;
            while (Traversal.SeamlessPassCount == start && RobotTime < end)
            {
                FaceToward(door);
                yield return null;
            }
            Assert.AreEqual(start + 1, Traversal.SeamlessPassCount, "a seamless crossing H_02 -> B_01");
            yield return null;   // the light rigs evaluate in LateUpdate of the crossing frame
            bool onAtOnce = mirror.Active;
            Release(m_Keyboard.wKey);
            Assert.IsTrue(onAtOnce, "the shadow hall's sun is on in the frame after the swap (camera in the doorway)");
        }
    }
}
