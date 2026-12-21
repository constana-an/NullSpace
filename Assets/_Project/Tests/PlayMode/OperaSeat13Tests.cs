using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Side quest N3 (<c>C7_SideQuests_Plan</c>): ticket 13 in seat 13's clip sits the player down, the house goes dark,
    /// and the view comes up on the real stage; moving leaves; whatever ends play gives camera and input back.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class OperaSeat13Tests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C7_Opera";
        const string Ticket = "Ticket_13", Clip = "Seat13_Clip", Tray = "Tray_13", Egg = "c7.side.seat13";
        static CarrySystem Carry => CarrySystem.Find();
        static CueSystem Desk => CueSystem.Find();
        static AudienceSeat Seat => Object.FindAnyObjectByType<AudienceSeat>();
        static Transform Eye => Camera.ViewCamera.transform;
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();

        RotationComfort m_Comfort;
        [SetUp] public void RememberComfort() => m_Comfort = ComfortSettings.Rotation;
        [TearDown] public void RestoreComfort() => ComfortSettings.Rotation = m_Comfort;

        static void Put(string item, string slot)
        {
            Assert.IsTrue(Carry.Take(item), "take " + item);
            Assert.IsTrue(Carry.Place(slot), "place in " + slot);
        }

        IEnumerator Settled(string act) => WaitUntil(() => ActDirector.Active.CurrentId == act
            && Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 12f);

        IEnumerator Act(string id)
        {
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == id);
            Assert.IsTrue(Puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return Settled(id);
            Assert.AreEqual(id, acts.CurrentId);
        }

        /// <summary>In the aisle beside seat 13, ticket in hand, then set in the clip with the interact key.</summary>
        IEnumerator SitDown()
        {
            Motor.Teleport(new Vector3(-.2f, .03f, 27.6f), Quaternion.identity);
            yield return WaitSeconds(.3f);
            Assert.IsTrue(Carry.Take(Ticket));
            yield return AimAt(Carry.SlotView(Clip).transform.position + Vector3.up * .1f);
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(Ticket, Carry.ItemIn(Clip));
        }

        IEnumerator StageView()
        {
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.Stage && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual(AudienceSeat.View.Stage, Seat.Phase);
            Assert.Less(Vector3.Distance(Eye.position, Seat.StageEye.position), .01f);
            Assert.Less(Quaternion.Angle(Eye.rotation, Seat.StageEye.rotation), .1f);
        }

        void CheckGivenBack(string after)
        {
            Assert.AreEqual(AudienceSeat.View.None, Seat.Phase, after);
            Assert.IsFalse(Input.IsHeld, after);
            Assert.Less(Vector3.Distance(Eye.position, Motor.FeetPosition + Motor.Up * 1.65f), .25f, "eye back on the body: " + after);
        }

        IEnumerator CheckWalks(string after)
        {
            Vector3 from = Motor.FeetPosition;
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(.5f);
            Release(m_Keyboard.wKey);
            Assert.Greater(Vector3.Distance(from, Motor.FeetPosition), .4f, "walks: " + after);
        }

        bool OnScreen(Vector3 point)
        {
            Vector3 v = Camera.ViewCamera.WorldToViewportPoint(point);
            return v.z > 0f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
        }

        [UnityTest]
        public IEnumerator Ticket_SitsDown_ShowsTheStage_MoveLeaves_AndTheSeatCanBeTakenAgain()
        {
            yield return LoadAndSettle();
            yield return Act("act2");
            Assert.IsFalse(Seat.CanInteract, "no ticket, no seat");
            yield return SitDown();
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.House, 3f);
            Assert.Less(Vector3.Distance(Eye.position, Seat.SeatEye.position), .01f, "in the seat first");
            Assert.IsTrue(GameProgress.Current.HasEgg(Egg));
            yield return StageView();
            Assert.AreEqual("Room_STALLS", RoomName, "the body never left the stalls");
            var cull = Object.FindAnyObjectByType<RoomVisibility>();
            CollectionAssert.Contains(cull.VisibleIds, "Room_STAGE");
            Assert.IsTrue(OnScreen(Graph.FrameOf("Socket_STAGE_Paint").Center), "the painted door's place");

            // what they left on the stage is what they see: the moon flats are up now, down after the cue
            Transform moon = PlatformSystem.Find().Platform("Fly_MoonR").transform;
            float up = moon.position.y;
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.None, 3f);
            Release(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.FadeAlpha <= 0f, 2f);
            CheckGivenBack("moved");
            yield return CheckWalks("moved");

            Put("Gel_Moon", "GelPort_13");
            FollowSpot.All.Single(s => s.Id == "Spot_13").SetAim(3);
            yield return WaitUntil(() => G.IsPowered("Socket_STAGE_Paint"), 5f);
            Put("Page_Moon", "CueSlot_1");
            Put("Page_Door", "CueSlot_2");
            Assert.AreEqual(CueGoRejection.None, Desk.Go("Go_Desk"));
            yield return WaitUntil(() => !Desk.Busy, 12f);

            // again, from the seat itself: the ticket stays in the clip
            Motor.Teleport(new Vector3(-.2f, .03f, 27.9f), Quaternion.identity);
            yield return WaitSeconds(.3f);
            yield return AimAt(new Vector3(-1.4f, .45f, 28f));
            Assert.AreSame(Seat, Motor.GetComponent<InteractionController>().CurrentTarget);
            yield return Tap(m_Keyboard.eKey);
            yield return StageView();
            Assert.Less(moon.position.y, up - 3f, "the moon flat came down between the two looks");
            Assert.IsTrue(OnScreen(moon.position));
            // the body is in the stalls, yet the painted door shows where it leads
            Assert.AreEqual("Socket_FOY_Main", G.PartnerOf("Socket_STAGE_Paint"));
            var film = GameObject.Find("Membrane_Socket_STAGE_Paint").GetComponent<MeshRenderer>();
            var look = new MaterialPropertyBlock();
            film.GetPropertyBlock(look);
            Assert.AreEqual(1f, look.GetFloat("_HasView"));
            yield return Tap(m_Keyboard.spaceKey);
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.None, 2f);
            Assert.IsNull(Object.FindAnyObjectByType<MembraneThroughView>().ViewRoom);
        }

        [UnityTest]
        public IEnumerator Pause_Undo_Reset_AndAnActStart_GiveTheViewBack()
        {
            yield return LoadAndSettle();
            yield return Act("act2");
            yield return SitDown();
            yield return StageView();
            GamePause.Pause();
            yield return null;
            yield return null;
            Assert.Less(Vector3.Distance(Eye.position, Seat.StageEye.position), .01f, "paused in the seat");
            GamePause.Resume();
            yield return null;
            Assert.AreEqual(AudienceSeat.View.Stage, Seat.Phase);

            Puzzle.RequestUndo();
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.None, 3f);
            yield return Settled("act2");
            yield return WaitSeconds(.3f);
            CheckGivenBack("undo");

            if (Carry.Holding) Assert.IsTrue(Carry.Place(Tray));
            yield return SitDown();
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.ToSeat && Vector3.Distance(Eye.position, Motor.FeetPosition + Vector3.up * 1.65f) > .3f, 2f);
            Puzzle.RequestReset();
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.None, 3f);
            yield return Settled("act2");
            yield return WaitSeconds(.3f);
            CheckGivenBack("reset half way to the seat");
            yield return CheckWalks("reset");

            yield return SitDown();
            yield return StageView();
            yield return Act("finale");
            yield return WaitSeconds(.3f);
            CheckGivenBack("act start");
            Assert.AreEqual(Ticket, Carry.ItemIn(Clip), "the ticket stays in the clip");
            Assert.IsTrue(Seat.CanInteract, "and the seat can be taken in the finale");
            yield return CheckWalks("act start");
        }

        [UnityTest]
        public IEnumerator ActStart_LaysAHeldTicketInTheTray_WithoutSitting_AndALoadIsFree()
        {
            yield return LoadAndSettle();
            yield return Act("act2");
            Assert.IsTrue(Carry.Take(Ticket));
            yield return Act("finale");
            yield return WaitSeconds(.5f);
            Assert.AreEqual(Ticket, Carry.ItemIn(Tray), "not back in the cloakroom");
            Assert.AreEqual(AudienceSeat.View.None, Seat.Phase);
            Assert.IsFalse(GameProgress.Current.HasEgg(Egg), "the tray is not the seat");
            yield return SitDown();
            yield return StageView();
            LevelFlow.LoadMainMenu();
            yield return null;
            GameProgress.Reload();
            Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>().ChooseContinue();
            yield return WaitUntil(() => ActiveScene == SceneName && ActDirector.Active?.CurrentId == "finale", 8f);
            yield return WaitSeconds(1f);
            CheckGivenBack("continue from the menu");
            yield return CheckWalks("continue");
        }

        /// <summary>
        /// Playtest review 2026-12-21: the look at the stage is taken from the seat itself (seated eye, the rows ahead and
        /// the proscenium in frame, never inside a wall or a chair); after the dark the proscenium shows the stage and a
        /// house curtain goes up; leaving puts the stalls back as they were. Set C7SEAT13_OUT for the frames.
        /// </summary>
        [UnityTest]
        public IEnumerator StageView_IsFromTheSeat_ThroughTheProscenium_AndTheCurtainGoesUp()
        {
            yield return LoadAndSettle();
            yield return Act("act2");
            AudienceSeatView view = Seat.StageView;
            Assert.IsNotNull(view, "the seat's stage view");
            Assert.IsFalse(view.Showing);
            Assert.IsFalse(view.Portal.enabled, "the opening is the stalls' own until someone sits");
            Assert.IsFalse(view.Curtain.gameObject.activeInHierarchy, "no house curtain on the stage in play");
            Assert.IsEmpty(view.Curtain.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(view.Portal.GetComponentsInChildren<Collider>(true));
            string shots = System.Environment.GetEnvironmentVariable("C7SEAT13_OUT");
            yield return SitDown();
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.House, 3f);
            if (!string.IsNullOrEmpty(shots)) Shot(shots, "1_house");
            yield return StageView();
            var stalls = Graph.FindRoomContaining(Eye.position, 0f);
            Assert.AreEqual("Room_STALLS", stalls != null ? stalls.RoomId : null, "the look is from the seat");
            Assert.Less(Vector3.Distance(Eye.position, Seat.SeatEye.position), .01f, "one eye for the house and the stage");
            Assert.Less(Eye.position.y - Motor.FeetPosition.y, 1.4f, "seated, not standing");
            Assert.IsFalse(Physics.CheckSphere(Eye.position, .12f, ~0, QueryTriggerInteraction.Ignore), "not inside a wall or a chair");
            Assert.IsTrue(view.Showing);
            Assert.IsTrue(view.Portal.enabled);
            Assert.IsTrue(OnScreen(view.Portal.bounds.center), "the proscenium in frame");
            Assert.IsTrue(view.Curtain.gameObject.activeInHierarchy);
            Assert.Less(view.Rise, .2f, "the curtain is down when the picture comes up");
            Assert.AreEqual("Room_STAGE", Object.FindAnyObjectByType<RoomVisibility>().ViewRoom);
            yield return null;
            if (!string.IsNullOrEmpty(shots)) Shot(shots, "2_curtain_down");
            Assert.IsTrue(view.StageCamera != null && view.StageCamera.enabled && view.StageCamera.targetTexture != null);
            yield return WaitUntil(() => view.Rise > .45f, AudienceSeat.CurtainWait + AudienceSeat.CurtainSeconds);
            if (!string.IsNullOrEmpty(shots)) Shot(shots, "3_curtain_half");
            yield return WaitUntil(() => view.Rise >= 1f, AudienceSeat.CurtainSeconds + 1f);
            yield return WaitSeconds(.3f);
            if (!string.IsNullOrEmpty(shots)) Shot(shots, "4_stage");
            Assert.IsTrue(OnScreen(Graph.FrameOf("Socket_STAGE_Paint").Center), "the painted door's place");

            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.None, 3f);
            Release(m_Keyboard.wKey);
            yield return WaitUntil(() => Puzzle.FadeAlpha <= 0f, 2f);
            CheckGivenBack("moved");
            Assert.IsFalse(view.Showing);
            Assert.IsFalse(view.Portal.enabled);
            Assert.IsFalse(view.Curtain.gameObject.activeInHierarchy);
            Assert.IsNull(Object.FindAnyObjectByType<RoomVisibility>().ViewRoom);
        }

        static void Shot(string dir, string name)
        {
            System.IO.Directory.CreateDirectory(dir);
            UnityEngine.Camera cam = Camera.ViewCamera;
            const int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR);
            RenderTexture old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            var srgb = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, srgb);
            RenderTexture.active = srgb;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(88));
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            srgb.Release();
            Object.Destroy(srgb);
        }

        [UnityTest]
        public IEnumerator ReducedMotion_GoesStraightThroughTheDark_AndLeavingWorksAtOnce()
        {
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            yield return LoadAndSettle();
            yield return Act("act2");
            yield return SitDown();
            for (float t = 0f; t < 2f && Seat.Phase != AudienceSeat.View.Stage; t += Time.deltaTime)
            {
                Assert.AreNotEqual(AudienceSeat.View.ToSeat, Seat.Phase);
                Assert.AreNotEqual(AudienceSeat.View.House, Seat.Phase);
                Assert.Less(Vector3.Distance(Eye.position, Motor.FeetPosition + Vector3.up * 1.65f), .3f, "no camera travel before the dark");
                yield return null;
            }
            yield return StageView();
            Assert.IsTrue(Seat.StageView.Showing);
            Assert.AreEqual(1f, Seat.StageView.Rise, "reduced motion: the curtain is already up");
            yield return Tap(m_Keyboard.eKey);
            yield return WaitUntil(() => Seat.Phase == AudienceSeat.View.None, 2f);
            yield return WaitUntil(() => Puzzle.FadeAlpha <= 0f, 2f);
            CheckGivenBack("interact");
            Assert.IsFalse(Seat.StageView.Showing);
            Assert.AreEqual(Ticket, Carry.ItemIn(Clip), "the same press does not take the ticket");
        }
    }
}
