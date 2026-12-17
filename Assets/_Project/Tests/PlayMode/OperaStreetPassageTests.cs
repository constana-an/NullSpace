using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Puzzles;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class OperaStreetPassageTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C7_Opera";
        const string Paint = "Socket_STAGE_Paint", Street = "Socket_STREET_S", Foyer = "Socket_FOY_Main";
        static CarrySystem Carry => CarrySystem.Find();
        static CueSystem Desk => CueSystem.Find();

        static void Put(string item, string slot)
        {
            Assert.IsTrue(Carry.Take(item), "take " + item);
            Assert.IsTrue(Carry.Place(slot), "place in " + slot);
        }

        IEnumerator Go()
        {
            Assert.AreEqual(CueGoRejection.None, Desk.Go("Go_Desk"));
            yield return WaitUntil(() => !Desk.Busy, 12f);
            Assert.IsFalse(Desk.Busy);
            Assert.AreEqual(SceneName, ActiveScene, "GO must leave the player at the desk");
        }

        IEnumerator Approach(string socket)
        {
            var frame = Graph.FrameOf(socket);
            var sill = frame.Center + Vector3.Project(frame.FloorPoint - frame.Center, Vector3.up);
            var approach = sill - frame.Normal * 1.4f + Vector3.up * 0.02f;
            Motor.Teleport(approach, Quaternion.LookRotation(frame.Normal));
            Camera.SetPitch(0);
            yield return WaitSeconds(0.4f);
        }

        void CheckPaintedDoor(OperaDoorLight cue, bool street)
        {
            var geometry = cue.transform.Find("Geometry");
            var film = geometry.Find("Membrane_" + Paint).GetComponent<MeshRenderer>();
            var sheet = geometry.Find("DoorFrame_" + Paint + "_Oak saddle").GetComponent<MeshRenderer>();
            var frame = Graph.FrameOf(Paint);
            Assert.IsTrue(sheet.enabled);
            Assert.IsNull(sheet.GetComponent<Collider>());
            Assert.Greater(sheet.bounds.max.z, frame.Center.z + frame.Thickness * .5f - .01f,
                "the saddle must reach the folded film");
            Assert.Less(Mathf.Abs(sheet.bounds.max.y - frame.FloorPoint.y), .03f);
            var state = new MaterialPropertyBlock();
            film.GetPropertyBlock(state);
            Assert.AreEqual(1f, state.GetFloat("_HasView"));
            Assert.AreEqual(street ? 1f : 0f, state.GetFloat("_StreetLanding"));
            Assert.IsTrue(film.sharedMaterial.IsKeywordEnabled("_OPERA_STREET"));
            foreach (var face in new[] { "Base", "Left", "Right", "Paving", "Sky" })
            {
                var view = film.sharedMaterial.GetTexture("_Street" + face + "Map");
                Assert.IsNotNull(view, face);
                Assert.AreEqual(view.width * 9, view.height * 16, "preserve the plate's projection");
            }
        }

        [UnityTest]
        [Exhaustive] // 29 s (2026-12-09)
        public IEnumerator FoyerFirst_ThenWalkIntoSanctuary()
        {
            yield return LoadAndSettle();
            var cueLight = Object.FindAnyObjectByType<OperaDoorLight>();
            Assert.IsNotNull(cueLight);
            var spill = cueLight.transform.Find("Light at 113").GetComponent<MeshRenderer>();
            var dust = cueLight.transform.Find("Dust in the rake").GetComponent<MeshRenderer>();
            Assert.IsFalse(spill.enabled);
            Assert.IsFalse(dust.enabled);
            var streetSound = Graph.transform.Find("Street cart").GetComponent<AudioSource>();
            Assert.IsNotNull(streetSound.clip);
            var acts = ActDirector.Active;
            var puzzle = Puzzle;
            int interval = acts.Layout.acts.FindIndex(a => a.id == "intermission");
            Assert.IsTrue(puzzle.RequestActSwitch(interval, acts.Layout.acts[interval].startVia));
            yield return WaitUntil(() => acts.CurrentId == "intermission" && puzzle.State == PuzzleState.Playing, 12f);
            Put("Page_Street","Clip_Street");
            Put("Page_Door","Clip_Door");
            Assert.IsTrue(G.IsTraversable("Socket_WL_W"));
            yield return Approach("Socket_FS_N");
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => acts.CurrentId == "act2", 10f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual("act2", acts.CurrentId);
            yield return WaitUntil(() => puzzle.State == PuzzleState.Playing && puzzle.FadeAlpha <= 0f, 10f);
            Assert.IsFalse(G.IsTraversable(Paint));
            Put("Gel_Moon","GelPort_13");
            FollowSpot.All.Single(s => s.Id == "Spot_13").SetAim(3);
            yield return WaitUntil(() => G.IsPowered(Paint), 5f);
            Assert.IsTrue(G.IsPowered(Paint), "moon-blue spot lights the actual moon sensor");
            Put("Page_Moon","CueSlot_1");
            Put("Page_Door","CueSlot_2");
            yield return Go();
            Assert.AreEqual(Foyer,G.PartnerOf(Paint));
            Assert.IsTrue(Graph.IsTraversable(Paint), "the foyer passage is open");
            yield return Approach(Paint);
            Assert.AreEqual(OperaDoorLight.Landing.Foyer, cueLight.Destination);
            CheckPaintedDoor(cueLight, false);
            Assert.IsTrue(spill.enabled);
            Assert.IsFalse(streetSound.isPlaying, "the foyer cannot sound like the night street");
            Assert.AreEqual(0f,streetSound.volume);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => acts.CurrentId == "finale", 10f);
            Release(m_Keyboard.wKey);
            Assert.AreEqual("finale", acts.CurrentId, "crossing the painted door starts the finale in the foyer");
            yield return WaitUntil(() => puzzle.State == PuzzleState.Playing && puzzle.FadeAlpha <= 0f, 10f);
            Assert.AreEqual("Room_FOYER",RoomName);
            Assert.IsFalse(GameProgress.Current.IsChapterCompleted("ch7"));
            LevelFlow.LoadMainMenu();
            yield return null;
            GameProgress.Reload();
            Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>().ChooseContinue();
            yield return WaitUntil(() => ActiveScene == SceneName && ActDirector.Active?.CurrentId == "finale", 8f);
            yield return WaitSeconds(.8f);
            Assert.AreEqual("finale",ActDirector.Active.CurrentId);
            streetSound = Graph.transform.Find("Street cart").GetComponent<AudioSource>();
            Assert.AreEqual("Room_FOYER",RoomName);
            Assert.AreEqual("Page_Moon",Carry.ItemIn("CueSlot_1"));
            Assert.AreEqual("Page_Door",Carry.ItemIn("CueSlot_2"));
            Assert.AreEqual(Foyer,G.PartnerOf(Paint));
            cueLight = Object.FindAnyObjectByType<OperaDoorLight>();
            Assert.AreEqual(OperaDoorLight.Landing.Foyer, cueLight.Destination, "resume with the warm threshold");
            var front = Graph.FrameOf(Foyer);
            yield return WalkThrough(front.Center + front.Normal * 2f, Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_STAGE", RoomName);
            // Walk around the lowered curtain, then through the work door to the prompt desk.
            yield return WalkTo(new Vector3(7, 0.85f, 53.5f));
            var work = Graph.FrameOf("Socket_STAGE_E");
            yield return WalkTo(work.Center - work.Normal * 1.5f);
            yield return WalkThrough(work.Center + work.Normal * 2f, Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_WINGR", RoomName);
            Put("Page_Door","Clip_Door");
            Put("Page_Street","CueSlot_2");
            yield return Go();
            Assert.IsFalse(G.IsTraversable(Paint), "no curtain, no street");
            Put("Gel_Amber","GelPort_Wing");
            FollowSpot.All.Single(s => s.Id == "Spot_Wing").SetAim(1);
            Assert.AreEqual(OperaDoorLight.Landing.Closed,cueLight.Destination,"a connected but blocked street must stay dark");
            var cover = PlatformSystem.Find().Platform("WinchCover");
            yield return WaitUntil(() => cover.Motion.Target == 1 && !cover.IsMoving, 6f);
            Assert.AreEqual(1, cover.Motion.Target, "the amber beam releases the winch cover");
            Put("Page_Curtain","CueSlot_3");
            Put("Page_Moon","Clip_Moon");
            yield return Go();
            Assert.IsFalse(G.IsTraversable(Paint), "no moon, no street");
            Put("Page_Moon","CueSlot_1");
            var lever = Object.FindAnyObjectByType<CueGo>();
            yield return WalkTo(new Vector3(14.3f, 0.85f, 46.75f));
            yield return AimAt(lever.transform.position + Vector3.up * 0.8f);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.AreSame(lever, interaction.CurrentTarget, "the GO lever is reachable from the work door");
            yield return Tap(m_Keyboard.eKey);
            yield return WaitUntil(() => !Desk.Busy, 12f);
            Assert.AreEqual(SceneName, ActiveScene);
            Assert.AreEqual(Street, G.PartnerOf(Paint));
            Assert.IsTrue(G.IsTraversable(Paint));
            var wing = Graph.FrameOf("Socket_WR_W");
            yield return WalkThrough(wing.Center + wing.Normal * 2f, Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_STAGE", RoomName);
            yield return WalkTo(new Vector3(0, 0.85f, 51.0f), 0.2f);
            var door = Graph.FrameOf(Paint);
            yield return WalkTo(door.Center - door.Normal * 1.4f, 0.12f);
            FaceToward(door.Center);
            Assert.AreEqual(SceneName,ActiveScene, "approaching the sill is still inside the opera");
            Assert.IsTrue(streetSound.isPlaying && streetSound.volume > 0f,"street audible on the stage side");
            Assert.AreEqual(OperaDoorLight.Landing.Street,cueLight.Destination);
            CheckPaintedDoor(cueLight, true);

            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 6f);
            yield return WaitSeconds(.85f);
            Assert.AreNotEqual(OperaDoorLight.Landing.Street, cueLight.Destination);
            Assert.IsFalse(streetSound.isPlaying, "reset silences the street");
            Assert.IsTrue(Puzzle.CanUndo);
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 6f);
            yield return WaitSeconds(.85f);
            Assert.AreEqual(OperaDoorLight.Landing.Street, cueLight.Destination, "undo returns the cold light");
            Assert.IsTrue(Graph.IsTraversable(Paint));
            Assert.IsTrue(streetSound.isPlaying && streetSound.volume > 0f, "undo returns the cart");
            Camera.SetPitch(12);
            Press(m_Keyboard.wKey);
            // The crossing is a short fade straight into the street, not the chapter outro's overview of the opera's
            // greybox shell (c7 playtest 2026-12-10): the camera never leaves the eye and the black lasts < 1 s.
            var opera = Puzzle;
            var eye = Camera.ViewCamera.transform;
            float eyeHeight = eye.position.y - Motor.FeetPosition.y, maxRise = 0f, completingAt = -1f, handoff = -1f;
            bool overview = false;
            float until = RobotTime + 12f;
            while (ActiveScene != "Level_ParadoxSanctuary" && RobotTime < until)
            {
                if (opera != null && eye != null)
                {
                    overview |= opera.Outro != null && opera.Outro.IsPlaying;
                    maxRise = Mathf.Max(maxRise, eye.position.y - Motor.FeetPosition.y - eyeHeight);
                    if (completingAt < 0f && opera.State == PuzzleState.Completing) completingAt = RobotTime;
                    if (opera.SceneHandoff) handoff = 1f;
                }
                yield return null;
            }
            Release(m_Keyboard.wKey);
            Assert.AreEqual("Level_ParadoxSanctuary", ActiveScene);
            Assert.IsFalse(overview, "no chapter-outro overview on the way into the street");
            Assert.Greater(handoff, 0f, "the street goal is a scene handoff");
            Assert.Less(maxRise, 0.3f, "the camera stays at the eye through the crossing");
            Assert.Greater(completingAt, 0f);
            Assert.Less(RobotTime - completingAt, 3f, "a short fade, not the 4.5 s outro");
            yield return WaitSeconds(0.8f);
            Assert.IsFalse(LevelFlow.PendingFadeIn);
            Assert.IsNotNull(OperaSanctuaryProgress.Load(), "the painted door saves the street entrance");
            Assert.IsTrue(GameProgress.Current.IsCompleted(OperaSanctuaryProgress.Opera));
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch7"));
            Assert.IsFalse(GameProgress.Current.IsChapterCompleted("chSanctuary"));
            Assert.IsFalse(GameProgress.Current.IsLevelUnlocked(C8Trial.LevelId));
            var soundOrigin = Object.FindAnyObjectByType<ParadoxStreetArrival>().transform;
            Assert.AreSame(streetSound, soundOrigin.Find("Street cart").GetComponent<AudioSource>(),
                "keep the same passing cart through scene activation");
            Assert.IsTrue(streetSound.isPlaying);
            Assert.IsTrue(soundOrigin.Find("Cistern inlet").GetComponent<AudioSource>().isPlaying);
            Assert.IsNull(ActDirector.Active);
            Assert.IsFalse(Object.FindAnyObjectByType<ParadoxWalkTest>().enabled);
            Assert.That(Camera.Pitch,Is.EqualTo(12f).Within(.2f),"no pitch snap at the street cut");
            var arrival = Motor.FeetPosition;
            Assert.Less(Vector2.Distance(new Vector2(3.3f,30.33f), new Vector2(arrival.x,arrival.z)), 1f);
            Assert.Less(Motor.transform.forward.z, -0.9f, "looking toward the watercourt");
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Release(m_Keyboard.wKey);
            Assert.Less(Motor.FeetPosition.z, arrival.z-0.45f, "control returns after the crossing");
            Motor.GetComponent<PlayerRespawn>().Respawn();
            Assert.Less(Vector3.Distance(arrival, Motor.FeetPosition), 0.7f);

            // P28: the narrow view past the actual fabric is not an open walkable doorway.
            var drawCurtain = Object.FindAnyObjectByType<ParadoxStreetArrival>();
            var stageReturn = GameObject.Find("Opera | stage return").transform;
            var leafL = stageReturn.Find("House left");
            var leafR = stageReturn.Find("House right");
            var barrier = stageReturn.GetComponents<BoxCollider>().Single(box => box.size.x > 3);
            Assert.That(barrier.size, Is.EqualTo(new Vector3(3.4f, 2.8f, .23f)));
            Assert.That(barrier.center, Is.EqualTo(new Vector3(0, 1.4f, -.42f)));
            Assert.IsTrue(barrier.enabled);
            Assert.IsFalse(drawCurtain.CurtainOpen);
            Assert.That(leafR.localPosition.x - leafL.localPosition.x, Is.EqualTo(.128f).Within(.002f),
                "both pieces of actual cloth frame the same narrow sightline as 113");
            Assert.IsNull(leafR.GetComponent<Collider>());
            Assert.IsNull(leafL.GetComponent<Collider>());
            yield return Tap(m_Keyboard.eKey);
            yield return WaitUntil(() => drawCurtain.CurtainOpen, 3f);
            Assert.IsFalse(barrier.enabled);
            Assert.That(leafR.localPosition.x, Is.EqualTo(1.5992f).Within(.002f));
            Assert.That(leafL.localPosition.x, Is.EqualTo(-1.5992f).Within(.002f));
            Assert.That(Mathf.Abs(leafR.localScale.x), Is.EqualTo(.24f).Within(.002f));
            Assert.That(Mathf.Abs(leafL.localScale.x), Is.EqualTo(.24f).Within(.002f));
            Vector3 beforeStep = Motor.FeetPosition;
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(.9f);
            Release(m_Keyboard.wKey);
            Assert.Less(Motor.FeetPosition.z, beforeStep.z - 1.45f, "the same sill opens onto the street");
        }
    }
}
