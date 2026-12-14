using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Playtests;
using NullSpace.Puzzles;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public sealed class C8P5PlayTests : LevelRobotFixture
    {
        protected override string SceneName => C8Trial.LevelId;
        static C8Courtyard Yard => Object.FindAnyObjectByType<C8Courtyard>();
        static MainMenuView Main => Object.FindAnyObjectByType<MainMenuView>();

        static void Submit(Button button)
        {
            Assert.IsNotNull(button);
            Assert.AreEqual(DisplayStyle.Flex,button.resolvedStyle.display);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        static IEnumerator Settle(string scene)
        {
            yield return WaitUntil(()=>ActiveScene==scene,12);
            Assert.AreEqual(scene,ActiveScene);
            yield return GameClock.WaitUnscaled(.35f);
        }

        static IEnumerator SaveExit()
        {
            GamePause.Pause();
            yield return GameClock.WaitUnscaled(.2f);
            Submit(Yard.hud.rootVisualElement.Q<Button>("SaveExit"));
            yield return Settle(LevelSequence.MainMenuScene);
        }

        static void CheckSolid(C8Window w, Piece piece)
        {
            Assert.AreEqual(piece,w.Current);
            Assert.IsTrue(w.Active.activeInHierarchy);
            Assert.IsTrue(w.Active.GetComponentsInChildren<Renderer>().All(r=>r.enabled && r.sharedMaterial));
            Assert.IsNotEmpty(w.Active.GetComponentsInChildren<BoxCollider>());
            Assert.IsFalse(w.Of(piece).preview.activeSelf);
        }

        [UnityTest]
        public IEnumerator GreyboxCheckpointRestoresFiveBorrowedPiecesAtLakeBank()
        {
            // Captured after E in an isolated run of the pre-art campaign on 00bf6ff4.
            const string snapshot = @"{""levelId"":""Level_C8_BorrowedScenery"",""layoutHash"":""C8.1-d0b6f509c9b8edf03524faeb318772c1"",""state"":{""layout"":""C8.1-d0b6f509c9b8edf03524faeb318772c1"",""run"":""399a97f13eba4e45ae3400df5a97b43d"",""zone"":6,""a"":2,""lastA"":2,""b"":1,""lastB"":1,""c"":4,""lastC"":4,""d"":5,""lastD"":5,""e"":2,""lastE"":2,""f"":0,""lastF"":0,""g"":0,""lastG"":0,""h"":0,""lastH"":0,""open"":false,""aligned"":false,""english"":false,""reached"":false},""previousCompletions"":0,""moves"":5,""seconds"":57.71700668334961}";
            GameProgress.Current.MarkCompleted(OperaSanctuaryProgress.Street,30,1);
            GameProgress.Current.MarkChapterCompleted(Chapters.Of(OperaSanctuaryProgress.Street).Id);
            GameProgress.Current.MarkReached(SceneName);
            Assert.IsTrue(CheckpointStore.Save(snapshot));
            Assert.IsTrue(LevelFlow.EnterGarden());
            yield return null;
            yield return Settle(SceneName);
            Assert.AreEqual(C8Trial.Zone.LakeBank,Yard.trial.SafeZone);
            CheckSolid(Yard.window,Piece.Bridge);
            CheckSolid(Yard.secondWindow,Piece.Stairs);
            CheckSolid(Yard.tunnel,Piece.Passage);
            CheckSolid(Yard.leaf,Piece.Leaf);
            CheckSolid(Yard.crossing,Piece.Bridge);
            var restored=Yard.crossing.Active.transform.Find("Bay joinery");
            Assert.IsTrue(restored.gameObject.activeInHierarchy);
            Assert.IsTrue(Yard.crossing.TryCommit(Piece.None));
            Assert.IsFalse(restored.gameObject.activeInHierarchy);
            Assert.IsTrue(Yard.crossing.TryCommit(Piece.Bridge));
            CheckSolid(Yard.crossing,Piece.Bridge);
            Assert.IsTrue(restored.gameObject.activeInHierarchy);
            Assert.IsFalse(Yard.Reached);
        }

        [UnityTest]
        public IEnumerator TowerWindowRendersOnlyOnTheVisibleSideAndResumesOnReturn()
        {
            yield return LoadAndSettle();
            var view=Yard.GetComponentInChildren<C8GardenView>();
            Assert.IsFalse(view.entrance.enabled);
            // First reach the study checkpoint. Jumping straight from the
            // entrance to the summit exceeds the normal respawn distance.
            Motor.Teleport(new Vector3(28.4f,8.02f,19.55f),Quaternion.identity);
            yield return WaitSeconds(.35f);
            var h=Yard.model;
            h.axis.Interact();
            h.Cycle(1);
            h.Confirm();
            Assert.IsTrue(h.axis.Aligned);
            Assert.IsTrue(h.TryCommit(Piece.Garden));
            var pane=view.screen.bounds.center;
            Camera.SetPitch(0);
            Motor.Teleport(new Vector3(23.4f,8.02f,60),Quaternion.identity);
            FaceToward(pane);
            yield return null;
            yield return null;
            Assert.Greater(Motor.FeetPosition.z,59);
            Assert.IsFalse(view.entrance.enabled,"Opaque back");
            Motor.Teleport(new Vector3(23.4f,8.02f,65),Quaternion.identity);
            FaceToward(pane);
            yield return null;
            yield return null;
            Assert.IsTrue(view.entrance.enabled);
            Assert.Greater(Motor.FeetPosition.z,64);
            var texture=view.entrance.targetTexture;
            Assert.IsNotNull(texture);
            Assert.AreSame(texture,view.screen.sharedMaterial.mainTexture);
            FaceToward(new Vector3(23.4f,8,71));
            yield return null;
            yield return null;
            Assert.IsFalse(view.entrance.enabled,"Facing the pagoda");
            FaceToward(pane);
            yield return null;
            yield return null;
            Assert.IsTrue(view.entrance.enabled);
            Assert.AreSame(texture,view.entrance.targetTexture);
        }

        [UnityTest]
        public IEnumerator CampaignMeshesFollowWindowTransactionsAndKeepTheGap()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            Assert.AreEqual(8,yard.GetComponentsInChildren<C8Window>(true).Length);
            Assert.AreEqual(39.2f,yard.tower.bounds.min.z-yard.study.bounds.max.z,.001f);
            Assert.IsNull(Object.FindAnyObjectByType<GardenM1>());
            var outside=yard.transform.Find("Outer scenery");
            Assert.IsNotNull(outside);
            Assert.IsEmpty(outside.GetComponentsInChildren<Collider>(true));
            Assert.IsEmpty(outside.GetComponentsInChildren<Camera>(true));
            foreach (var r in outside.GetComponentsInChildren<MeshRenderer>(true))
                Assert.AreEqual(1,r.gameObject.layer,"Scenery in a framing camera: "+r.name);
            var patches=outside.GetComponentsInChildren<MeshRenderer>()
                .Where(r=>r.sharedMaterial.name=="Cliff" && r.name!="Horizon").ToArray();
            Assert.IsNotEmpty(patches);
            foreach (var patch in patches)
                Assert.Less(patch.bounds.size.x,60f,patch.name);
            var sea=outside.Find("Sea of clouds").GetComponent<MeshRenderer>();
            Assert.AreEqual("CloudBank",sea.sharedMaterial.name);
            foreach (string name in new[]{"Rain court tracery","Night hall and quay","Reeds"})
                Assert.IsNotNull(outside.Find(name).GetComponent<MeshRenderer>(),name);
            Assert.AreEqual(5,outside.GetComponentsInChildren<MeshRenderer>()
                .Count(r=>r.name.StartsWith("Gallery fretwork ")));
            var falls=outside.Find("Twin cascades").GetComponent<MeshRenderer>();
            Assert.AreEqual("Cascade",falls.sharedMaterial.name);
            Assert.Greater(falls.bounds.max.y,8,"The source must clear the gallery");
            Assert.Less(falls.bounds.min.y,-1.05f,"The falls must reach the ravine pool");
            var panels=outside.Find("East abutment/Stone and bronze panels").GetComponent<MeshRenderer>();
            Assert.GreaterOrEqual(panels.bounds.min.x,91.8f,"Carving protrudes into island path");
            var clouds=sea.bounds;
            Assert.Less(clouds.min.z,yard.study.bounds.min.z);
            Assert.Greater(clouds.max.z,yard.tower.bounds.max.z);
            Assert.Less(clouds.max.y,yard.study.bounds.min.y);
            var meshes=yard.GetComponentsInChildren<MeshRenderer>(true);
            foreach (string name in new[]{"Water","Pool"})
                Assert.IsTrue(meshes.Any(r=>r.name==name && r.sharedMaterial.name=="Shallows"),name);
            Assert.IsTrue(meshes.Any(r=>r.name=="Wind on the lake" && r.sharedMaterial.name=="Ripples"));
            foreach (var root in new[]{yard.model.crops[1].source, yard.model.crops[1].solid, yard.model.crops[2].solid})
            {
                var pond=root.transform.Find("Geometry/Garden pond");
                Assert.IsNotNull(pond);
                Assert.IsEmpty(pond.GetComponentsInChildren<Collider>(true));
                Assert.Less(pond.GetComponent<MeshRenderer>().bounds.max.y,root.transform.position.y);
            }
            Assert.AreEqual("LandscapeScreen",meshes.Single(r=>r.name=="StairStop").sharedMaterial.name);
            Assert.AreEqual(2,meshes.Count(r=>r.name=="NightSky" && r.sharedMaterial.name=="Twilight"));
            var bays=meshes.Where(r=>r.name=="Lantern bays").OrderBy(r=>r.bounds.center.y).ToArray();
            Assert.AreEqual(2,bays.Length);
            Assert.AreEqual(6.7f,bays[0].bounds.center.y+bays[1].bounds.center.y,.01f);
            Assert.IsTrue(bays.All(r=>r.gameObject.layer==1 && !r.GetComponent<Collider>()));
            var inset=meshes.Single(r=>r.name=="ArchBacking").bounds;
            Assert.Less(inset.max.y,3.35f,"Reflected arch breaks the lake surface");
            Assert.LessOrEqual(inset.extents.z,1.36f);
            Assert.AreEqual(1,meshes.Count(r=>r.name=="SM_C8_M3_B03_Fretwork_wall"));
            Assert.IsTrue(meshes.Any(r=>r.name.StartsWith("SM_C8_Bamboo_paint")));
            Assert.IsFalse(yard.GetComponentsInChildren<Collider>(true).Any(c=>
                c.name.StartsWith("I02 apron ") && c.name!="I02 apron 3"));
            foreach (var r in meshes)
            {
                Assert.IsTrue(r.sharedMaterial && r.sharedMaterial.shader,r.name);
                Assert.IsTrue(r.GetComponent<MeshFilter>().sharedMesh,r.name);
                Assert.IsFalse(r.lightmapIndex>=0 && r.lightmapIndex<65534,r.name);
            }
            foreach (var w in yard.GetComponentsInChildren<C8Window>(true))
            foreach (var o in w.HasOptions?w.crops:new[]{w.stairs,w.bridge})
            {
                Assert.IsEmpty(o.preview.GetComponentsInChildren<Collider>(true));
                Assert.IsTrue(o.preview.GetComponentsInChildren<Renderer>(true)
                    .All(r=>r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off));
                Assert.IsNotEmpty(o.solid.GetComponentsInChildren<Renderer>(true));
            }
            Mesh sample=null;
            foreach (var w in new[]{yard.window,yard.secondWindow,yard.crossing})
            {
                var option=w.bridge;
                var bay=option.solid.transform.Find("Bay joinery");
                Assert.IsNotNull(bay,w.Id);
                Assert.AreEqual("BridgeBay",bay.GetComponent<MeshRenderer>().sharedMaterial.name);
                Assert.IsEmpty(bay.GetComponentsInChildren<Collider>(true));
                Assert.IsNull(option.source.transform.Find("Bay joinery"));
                Assert.IsNull(option.preview.transform.Find("Bay joinery"));
                var mesh=bay.GetComponent<MeshFilter>().sharedMesh;
                if (sample) Assert.AreSame(sample,mesh);
                sample=mesh;
                Assert.AreEqual(new Vector3(6.5f,0,0),bay.localPosition);
                Assert.AreEqual(2,option.solid.GetComponentsInChildren<MeshRenderer>(true).Count(r=>r.name=="Notch"));
            }
            // Nothing above the paving may narrow the original two-metre passage.
            Assert.IsFalse(sample.vertices.Any(v=>v.y>.001f && v.y<2.1f && Mathf.Abs(v.z)<1f));
            Assert.IsTrue(sample.vertices.Any(v=>Mathf.Abs(v.x)<1f && Mathf.Abs(v.z)<.7f && Mathf.Abs(v.y)<.0001f));
            var a=yard.window;
            Assert.IsTrue(a.TryCommit(Piece.Bridge));
            CheckSolid(a,Piece.Bridge);
            Assert.IsTrue(a.Active.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name.StartsWith("SM_C8_Roof")));
            a.Interact();
            Assert.IsTrue(a.stairs.preview.activeInHierarchy);
            Assert.IsTrue(a.Active.GetComponentsInChildren<Renderer>().All(r=>!r.enabled));
            a.Cancel();
            CheckSolid(a,Piece.Bridge);
            Motor.Teleport(new Vector3(4,.02f,0),Quaternion.identity);
            yield return WaitSeconds(.35f);
            Assert.IsTrue(Motor.GroundCollider.transform.IsChildOf(a.Active.transform));
            Assert.IsFalse(a.TryCommit(Piece.Stairs));
            Assert.IsFalse(a.TryCommit(Piece.None));
            CheckSolid(a,Piece.Bridge);
            Motor.Teleport(new Vector3(6.5f,.02f,0),Quaternion.identity);
            yield return WaitSeconds(.35f);
            Assert.IsTrue(Motor.GroundCollider.transform.IsChildOf(a.Active.transform));
            Assert.IsFalse(a.TryCommit(Piece.Stairs));
            Assert.IsFalse(a.TryCommit(Piece.None));
            CheckSolid(a,Piece.Bridge);
            Motor.Teleport(new Vector3(-4,.02f,0),Quaternion.identity);
            yield return WaitSeconds(.35f);
            Assert.IsTrue(a.TryCommit(Piece.Stairs));
            CheckSolid(a,Piece.Stairs);
            Assert.IsFalse(a.bridge.solid.activeInHierarchy);
            Assert.IsTrue(a.TryCommit(Piece.None));
            Assert.IsFalse(a.stairs.solid.activeInHierarchy);
            Assert.IsTrue(a.bridge.source.activeInHierarchy);
            Assert.IsTrue(a.TryCommit(Piece.Bridge));
            CheckSolid(a,Piece.Bridge);
        }

        [UnityTest]
        public IEnumerator StreetOffersGardenOnlyAfterBellAndKeepsContinueUntilChosen()
        {
            var progress=GameProgress.Current;
            Assert.IsFalse(LevelFlow.EnterGarden());
            progress.MarkReached(OperaSanctuaryProgress.Opera);
            OperaSanctuaryProgress.Begin(35,4);
            LevelFlow.LoadLevel(OperaSanctuaryProgress.Street);
            yield return Settle(OperaSanctuaryProgress.Street);
            var arrival=Object.FindAnyObjectByType<ParadoxStreetArrival>();
            Assert.IsTrue(arrival.TryPullCurtain());
            yield return WaitUntil(()=>arrival.CurtainOpen,3);
            var button=Menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("summit-garden");
            Assert.AreEqual(DisplayStyle.None,button.resolvedStyle.display);
            Motor.Teleport(Object.FindAnyObjectByType<GoalZone>().transform.position+Vector3.up*.05f,Quaternion.identity);
            yield return WaitUntil(()=>arrival.ChoicesVisible,6);
            yield return null;
            Assert.IsTrue(arrival.ReachedSummit);
            Assert.AreEqual(OperaSanctuaryProgress.Street,LevelFlow.ContinueTarget);
            Assert.IsTrue(progress.IsLevelUnlocked(SceneName));
            Assert.IsNull(progress.Record(SceneName));
            Assert.IsTrue(OperaSanctuaryProgress.Load().Finished);
            Submit(button);
            yield return Settle(SceneName);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.AreEqual(SceneName,LevelFlow.ContinueTarget);
            Assert.IsNull(OperaSanctuaryProgress.Load());
            Assert.AreEqual(C8Trial.Zone.Outside,Yard.trial.SafeZone);
            Assert.IsTrue(Yard.window.TryCommit(Piece.Bridge));
            yield return null;
            Yard.window.Interact();
            Assert.IsTrue(Yard.window.Framing);
            yield return SaveExit();
            Assert.AreEqual(SceneName,Main.ContinueLevel);
            Main.ChooseContinue();
            yield return Settle(SceneName);
            CheckSolid(Yard.window,Piece.Bridge);
            Assert.IsFalse(Yard.window.Framing);
            Assert.IsFalse(Yard.Reached);
        }

        [UnityTest]
        public IEnumerator LegacyOperaSaveWinsOnceAcrossReloadAndLevelSelectReplays()
        {
            File.WriteAllText(GameProgress.FilePath,
                "{\"version\":1,\"currentLevel\":\"Level_C7_Opera\",\"gameCompleted\":true,"+
                "\"levels\":[{\"levelId\":\"Level_C7_Opera\",\"completed\":true,\"completions\":2}],"+
                "\"chaptersCompleted\":[\"ch1\",\"ch3\",\"ch4\",\"ch5\",\"ch6\",\"ch7\"]}");
            GameProgress.Reload();
            LevelFlow.LoadMainMenu();
            yield return Settle(LevelSequence.MainMenuScene);
            Assert.IsFalse(GameProgress.Current.GameCompleted);
            Assert.AreEqual(OperaSanctuaryProgress.Opera, Main.ContinueLevel);
            Assert.IsTrue(Main.ChooseChapter("ch8"));
            Assert.IsTrue(Main.IsUnlocked(SceneName));
            Assert.IsTrue(Main.ChooseLevel(SceneName));
            yield return Settle(SceneName);
            Motor.Teleport(new Vector3(28.4f,8.02f,19.55f), Quaternion.identity);
            yield return WaitSeconds(.35f);
            var h=Yard.model;
            Assert.IsTrue(h.axis.CanInteract);
            h.axis.Interact();
            h.Cycle(1);
            h.Confirm();
            Assert.IsTrue(h.axis.Aligned);
            Assert.IsTrue(h.TryCommit(Piece.Garden));
            yield return null;
            Assert.IsFalse(GameProgress.Current.IsCompleted(SceneName));
            string beforeWin=File.ReadAllText(GameProgress.FilePath);
            Motor.Teleport(new Vector3(23.4f,8.02f,64),Quaternion.identity);
            yield return WaitSeconds(.6f);
            Assert.IsTrue(Yard.Reached);
            Assert.IsTrue(GameProgress.Current.GameCompleted);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            Assert.AreEqual(2,GameProgress.Current.Record(SceneName).bestMoves);
            yield return SaveExit();
            // Simulate process loss between the two atomic file writes.
            File.WriteAllText(GameProgress.FilePath,beforeWin);
            GameProgress.Reload();
            LevelFlow.Continue();
            yield return Settle(SceneName);
            Assert.AreEqual(C8Trial.Zone.Tower,Yard.trial.SafeZone);
            Assert.IsTrue(Yard.model.axis.Aligned);
            CheckSolid(Yard.model,Piece.Garden);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            yield return SaveExit();
            Main.ChooseContinue();
            yield return Settle(SceneName);
            Assert.IsTrue(Yard.Reached);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            yield return SaveExit();
            Assert.IsTrue(Main.ChooseLevel(SceneName));
            yield return Settle(SceneName);
            Assert.AreEqual(C8Trial.Zone.Outside,Yard.trial.SafeZone);
            Assert.IsFalse(Yard.Reached);
            Assert.AreEqual(Piece.None,Yard.model.Current);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            Assert.AreEqual(2,GameProgress.Current.Record(OperaSanctuaryProgress.Opera).completions);
        }

        [UnityTest]
        public IEnumerator DirectScenePreviewNeverConsumesTheOperaCheckpoint()
        {
            GameProgress.Current.MarkReached(OperaSanctuaryProgress.Opera);
            OperaSanctuaryProgress.Begin(12,3);
            var saved=File.ReadAllText(CheckpointStore.FilePath);
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return WaitSeconds(.3f);
            Assert.IsTrue(Yard.window.TryCommit(Piece.Bridge));
            yield return null;
            Assert.AreEqual(saved,File.ReadAllText(CheckpointStore.FilePath));
            Assert.AreEqual(OperaSanctuaryProgress.Street,LevelFlow.ContinueTarget);
            Assert.IsNull(GameProgress.Current.Record(SceneName));
        }
    }
}
