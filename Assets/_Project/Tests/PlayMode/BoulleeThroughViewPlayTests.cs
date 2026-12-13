using System.Collections;
using NullSpace.Puzzles;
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
            // the neighbours' films are captured one job at a time (A10: the probes render in the first frames too)
            string[] wanted = { "Socket_H_01", "Socket_H_02", "Socket_A_01", "Socket_B_01" };
            yield return WaitUntil(() => System.Array.TrueForAll(wanted, view.HasViewFor), 6f);
            foreach (string s in wanted)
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
            AssertBloom("night hall");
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
            yield return WaitSeconds(0.3f);
            AssertBloom("shadow hall");
        }

        // A11: the room volumes set a per-room bloom threshold (P3.8); they must keep the level's bloom on (a VolumeProfile
        // component added with every parameter overridden had turned it off: intensity 0 in every room)
        static void AssertBloom(string where)
        {
            Assert.AreEqual(0.35f, Rig.EyeBloom, 0.01f, $"{where}: the level's bloom");
        }

        // A10 (Ch5_A10_Plan P0.1): real-time probes are off in the quality settings; the chapter's probes are Custom probes
        // filled by BoulleeProbeCapture, and a mirror turn re-captures its hall's probes (the reflected sun moved)
        [UnityTest]
        public IEnumerator ReflectionProbes_AreFilled_AndAMirrorTurnRecapturesItsHall()
        {
            yield return LoadAndSettle();
            var capture = Object.FindAnyObjectByType<BoulleeProbeCapture>();
            Assert.IsNotNull(capture, "the Boullée style installs the probe capture");
            yield return WaitUntil(() => !capture.Pending, 3f);
            Assert.Greater(capture.Probes.Count, 0);
            foreach (ReflectionProbe p in capture.Probes)
            {
                Assert.AreEqual(UnityEngine.Rendering.ReflectionProbeMode.Custom, p.mode, p.name);
                Assert.IsNotNull(p.customBakedTexture, $"{p.name} was rendered");
            }
            int before = capture.CaptureCount;
            MirrorController mirror = Object.FindAnyObjectByType<MirrorController>();
            mirror.SetYawImmediate(mirror.CommittedYaw < 0f ? mirror.YawMax : mirror.YawMin); // continuous mirror (merge with main)
            yield return WaitUntil(() => capture.CaptureCount > before && !capture.Pending, 3f);
            Assert.AreEqual(before + 2, capture.CaptureCount, "the shadow hall's two probes (room + mirror), nothing else");

            // the reflected beam is the Boullée beam, told the mirror's light direction (its volume carries the pier's shadow)
            Renderer beam = mirror.transform.Find($"Mirror_{mirror.Id}_ReflectedShaft").GetComponent<Renderer>();
            Assert.AreEqual("NullSpace/SHD_Boullee_Beam", beam.sharedMaterial.shader.name);
            Assert.AreEqual(1f, beam.sharedMaterial.GetVector("_CasterMin0").w, "the pier's box");
            yield return null;
            var block = new MaterialPropertyBlock();
            beam.GetPropertyBlock(block);
            Assert.Less(Vector3.Distance(mirror.CurrentLight, block.GetVector("_BeamDir")), 1e-3f);
        }

        // A11 (Ch5_A11_Plan P1.4): the mirror face is a planar reflection, rendered only while the face can be seen
        [UnityTest]
        public IEnumerator MirrorFace_PlanarReflection_RendersOnlyWhenSeen()
        {
            yield return LoadAndSettle();
            var reflection = Object.FindAnyObjectByType<BoulleeMirrorReflection>();
            Assert.IsNotNull(reflection, "the Boullée style gives the mirror face a planar reflection");
            Assert.IsNull(reflection.Face.GetComponent<Collider>(), "presentation only");
            // in the night hall, far from the mirror: nothing rendered
            Motor.Teleport(new Vector3(0f, 0f, 6f), Quaternion.identity);
            yield return WaitSeconds(0.3f);
            int idle = reflection.RenderCount;
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(idle, reflection.RenderCount, "not rendered when the face is out of reach / view");
            // on the mirror's platform in the shadow hall (the A10 "mirror_sky" view), the crosshair on the face
            Motor.Teleport(new Vector3(-39.5f, 8f, -47f), Quaternion.identity);
            yield return WaitSeconds(0.3f);
            yield return AimAt(reflection.PlanePoint);
            yield return WaitSeconds(0.3f);
            Assert.Greater(reflection.RenderCount, idle, "rendered while the face is in view");
            var block = new MaterialPropertyBlock();
            reflection.Face.GetPropertyBlock(block);
            Assert.AreEqual(1f, block.GetFloat("_MirrorReflOn"));

            // RoomVisibility hides renderers without disabling them. The plane is still in the frustum.
            int visible = reflection.RenderCount;
            reflection.Face.forceRenderingOff = true;
            try
            {
                yield return WaitSeconds(0.2f);
                Assert.AreEqual(visible, reflection.RenderCount);
                reflection.Face.GetPropertyBlock(block);
                Assert.AreEqual(0f, block.GetFloat("_MirrorReflOn"));
            }
            finally { reflection.Face.forceRenderingOff = false; }
            yield return WaitSeconds(0.2f);
            Assert.Greater(reflection.RenderCount, visible);
        }
    }
}
