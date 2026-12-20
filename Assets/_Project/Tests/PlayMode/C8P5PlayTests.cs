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
        public IEnumerator ValleySharesOneVolumeAndOverlooksKeepTheDeckClear()
        {
            yield return LoadAndSettle();
            var outer=Yard.transform.Find("Outer scenery");
            var sea=outer.Find("Sea of clouds").GetComponent<MeshRenderer>();
            var volume=sea.sharedMaterial.GetTexture("_Valley") as Texture3D;
            Assert.IsNotNull(volume);
            Assert.AreEqual(TextureWrapMode.Repeat,volume.wrapModeU);
            Assert.AreEqual(TextureWrapMode.Clamp,volume.wrapModeV);
            Assert.AreEqual(TextureWrapMode.Repeat,volume.wrapModeW);
            var meshes=outer.GetComponentsInChildren<MeshRenderer>(true);
            var rock=meshes.Where(r=>r.sharedMaterial.name=="Cliff").ToArray();
            Assert.IsNotEmpty(rock);
            foreach(var part in rock)
                Assert.AreSame(volume,part.sharedMaterial.GetTexture("_Valley"),part.name);
            Assert.IsTrue(meshes.Any(r=>r.name.StartsWith("Ridge grove ")));
            var overlooks=meshes.Where(r=>r.name.StartsWith("Overlook ")).ToArray();
            Assert.AreEqual(3,overlooks.Length);
            foreach(var part in overlooks)
            {
                Assert.IsNull(part.GetComponent<Collider>());
                var mesh=part.GetComponent<MeshFilter>().sharedMesh;
                var v=mesh.vertices;
                var faces=mesh.triangles;
                for(int k=0;k<faces.Length;k+=3)
                {
                    var box=new Bounds(part.transform.TransformPoint(v[faces[k]]),Vector3.zero);
                    box.Encapsulate(part.transform.TransformPoint(v[faces[k+1]]));
                    box.Encapsulate(part.transform.TransformPoint(v[faces[k+2]]));
                    if(box.min.y<10.1f && box.max.z>6.965f && box.min.z<9.035f)
                        Assert.Fail(part.name+" intrudes into the high walk at "+box.center);
                }
            }
        }


        [UnityTest]
        public IEnumerator CompletedGardenCheckpointRestoresTowerAndBorrowedGallery()
        {
            // P20b campaign save after the eleven-move walk.
            const string snapshot = @"{""levelId"":""Level_C8_BorrowedScenery"",""layoutHash"":""C8.1-d0b6f509c9b8edf03524faeb318772c1"",""state"":{""layout"":""C8.1-d0b6f509c9b8edf03524faeb318772c1"",""run"":""f6038dbfb953420a8d189fe2e58919d4"",""zone"":17,""a"":2,""lastA"":2,""b"":1,""lastB"":1,""c"":4,""lastC"":4,""d"":5,""lastD"":5,""e"":0,""lastE"":2,""f"":9,""lastF"":9,""g"":0,""lastG"":10,""h"":13,""lastH"":13,""open"":true,""aligned"":true,""english"":false,""reached"":true},""previousCompletions"":0,""moves"":11,""seconds"":222.8531036376953}";
            GameProgress.Current.MarkChapterCompleted(Chapters.Of(OperaSanctuaryProgress.Street).Id);
            GameProgress.Current.MarkReached(SceneName);
            Assert.IsTrue(CheckpointStore.Save(snapshot));
            Assert.IsTrue(LevelFlow.EnterGarden());
            yield return null;
            yield return Settle(SceneName);
            Assert.IsTrue(Yard.Reached);
            Assert.AreEqual(C8Trial.Zone.Tower,Yard.trial.SafeZone);
            CheckSolid(Yard.model,Piece.Garden);
            Assert.AreEqual(Piece.None,Yard.crossing.Current);
        }

        [UnityTest]
        public IEnumerator StudyDetailsPreserveTheModelAndTheViewThroughTheWindow()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var grid=RenderSettings.skybox.GetTexture("_GardenGrid");
            Assert.AreEqual(1,yard.GetComponent<C8ContactShade>().material.FindPass("Study air"));
            foreach(var name in new[]{"Painted handscroll","Study archivolt","Study silk panels","Lamp fittings","Rear lattice"})
            {
                var detail=yard.Find(name);
                Assert.IsNotNull(detail,name);
                Assert.AreEqual(1,detail.gameObject.layer,name);
                Assert.IsNull(detail.GetComponent<Collider>(),name);
                var r=detail.GetComponent<MeshRenderer>();
                Assert.AreSame(grid,r.sharedMaterial.GetTexture("_GardenGrid"),name);
                if(name=="Rear lattice")
                    Assert.Less(r.bounds.max.z,yard.Find("LookBack/RainCourt").position.z);
                if(name=="Painted handscroll")
                {
                    var brushwork=r.sharedMaterial.GetTexture("_Wash");
                    Assert.IsNotNull(brushwork);
                    Assert.Greater(brushwork.mipmapCount,1);
                    Assert.Less(r.bounds.max.z,20.79f,"Silk must not cover the miniature");
                }
                if(name=="Study archivolt")
                {
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                    var vertices=mesh.vertices;
                    var faces=mesh.triangles;
                    for(int j=0;j<faces.Length;j+=3)
                    {
                        var b=new Bounds(vertices[faces[j]],Vector3.zero);
                        b.Encapsulate(vertices[faces[j+1]]);
                        b.Encapsulate(vertices[faces[j+2]]);
                        if(b.min.x<.41f && b.max.x>-.41f && b.min.y<.51f && b.max.y> -1.47f)
                            Assert.Fail($"Window decoration enters the central crossing at {b.center}");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator ClosePlumsAndStudyFlagsStayOutsideFramingAndFooting()
        {
            yield return LoadAndSettle();
            var meshes=Yard.GetComponentsInChildren<MeshFilter>(true);
            var trees=meshes.Where(m=>m.name=="Plum branches and petals").ToArray();
            // 2 close plums + 8 bank cherries: since the 2026-12-18 playtest every blossom tree is the petal
            // build, none of the imported ball-canopy plums is left.
            Assert.AreEqual(10,trees.Length);
            Assert.IsFalse(meshes.Any(m=>m.name.Contains("_Plum_paint")),"imported ball-canopy plum still placed");
            var flags=meshes.Single(m=>m.name=="Flags H01 Study");
            foreach (var part in trees.Append(flags))
            {
                Assert.AreEqual(1,part.gameObject.layer);
                Assert.IsNull(part.GetComponent<Collider>());
                Assert.Greater(part.sharedMesh.vertexCount,0);
            }
            var floor=flags.GetComponent<MeshRenderer>();
            Assert.AreEqual(8f,floor.bounds.max.y,.001f);
            Assert.AreEqual(2f,floor.sharedMaterial.GetFloat("_Court"));
        }

        [UnityTest]
        public IEnumerator WindowPromptPutsTheVerbBeforeTheWindowName()
        {
            // "E D 取景" (key, window letter, verb) read as a typo in the 2026-12-18 playtest.
            yield return LoadAndSettle();
            var windows=Object.FindObjectsByType<C8Window>(FindObjectsSortMode.None);
            Assert.Greater(windows.Length,0);
            foreach (var w in windows)
            {
                StringAssert.StartsWith(UiText.Get("c8.frame"),w.Verb);
                StringAssert.EndsWith(UiText.Get("c8.window",w.Id),w.Verb);
            }
        }

        [UnityTest]
        public IEnumerator WalkBackToTheCourtyardWallThenBehindWindowA()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            yield return WalkTo(new(-14.4f,0,-.3f),.14f);
            Assert.Less(Motor.FeetPosition.x,-14);
            Assert.AreSame(yard.trial.outside,Motor.GroundCollider);
            yield return WalkTo(new(-14.3f,0,.72f),.15f);
            Assert.AreSame(yard.trial.outside,Motor.GroundCollider);
            yield return WalkTo(new(-9,0,0),.22f);
            yield return WalkTo(new(-4,0,0),.22f);
            yield return WalkTo(new(-3.2f,0,-2.25f),.18f);
            yield return WalkTo(new(-1,0,-2.25f),.18f);
            Assert.AreSame(yard.nearBank,Motor.GroundCollider);
            Assert.AreEqual(C8Trial.Zone.Near,yard.trial.SafeZone);
            Assert.Less(Motor.FeetPosition.z,-1.9f);
            Assert.Greater(Motor.FeetPosition.x,-1.5f);
            Assert.IsFalse(Physics.Raycast(new Vector3(-1.85f,1.6f,-2.7f),Vector3.back,1));
            Assert.IsTrue(Physics.Raycast(new Vector3(-1.85f,.82f,-2.7f),Vector3.back,out var hit,1));
            Assert.AreEqual("Rail",hit.collider.name);
            Assert.IsTrue(hit.collider.transform.parent.parent.Find("Geometry/Rail"));
            Assert.IsFalse(Physics.Raycast(new Vector3(6,1,-2.7f),Vector3.back,1));
            yield return WalkTo(new(-3.3f,0,-2.25f),.2f);
            yield return WalkTo(new(-3.3f,0,0),.2f);
            yield return WalkTo(new(-1.4f,0,0),.2f);
            Assert.IsTrue(yard.window.TryCommit(Piece.Bridge));
            yield return WalkTo(new(2,0,0),.2f);
            Assert.IsTrue(Motor.GroundCollider.transform.IsChildOf(yard.window.Active.transform));
            Assert.IsFalse(yard.window.TryCommit(Piece.None));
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
            Assert.IsTrue(view.entrance.enabled,"First view");
            Assert.Greater(Motor.FeetPosition.z,64);
            var texture=view.entrance.targetTexture;
            Assert.IsNotNull(texture);
            Assert.AreSame(texture,view.screen.sharedMaterial.mainTexture);
            yield return null;
            Assert.IsFalse(view.entrance.enabled,"Reuse the fixed entrance while the window stays visible");

            Assert.IsTrue(Yard.window.TryCommit(Piece.Bridge));
            yield return null;
            Assert.IsTrue(view.entrance.enabled,"Bridge changed while looking at the window");
            yield return null;
            Assert.IsFalse(view.entrance.enabled);
            Assert.IsTrue(Yard.window.TryCommit(Piece.None));
            yield return null;
            Assert.IsTrue(view.entrance.enabled,"Bridge returned");
            yield return null;
            Assert.IsFalse(view.entrance.enabled);

            texture.Release();
            yield return null;
            Assert.IsTrue(view.entrance.enabled,"Lost render texture");
            yield return null;
            Assert.IsFalse(view.entrance.enabled);
            FaceToward(new Vector3(23.4f,8,71));
            yield return null;
            Assert.IsFalse(view.entrance.enabled,"Facing the pagoda");
            FaceToward(pane);
            yield return null;
            Assert.IsTrue(view.entrance.enabled,"Second view");
            Assert.AreSame(texture,view.entrance.targetTexture);
            yield return null;
            Assert.IsFalse(view.entrance.enabled);
        }

        [UnityTest]
        public IEnumerator MorningLightFollowsThePlayerWithoutShadingReflectedRoofs()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var shade=yard.GetComponent<C8ContactShade>();
            Assert.IsNotNull(shade);
            Assert.AreSame(Yard.window.input.GetComponentInChildren<Camera>(),shade.viewer);
            Assert.AreEqual("NullSpace/C8/P5/ContactShade",shade.material.shader.name);
            var field=shade.material.GetTexture("_Bounce") as Texture3D;
            Assert.IsNotNull(field,"The campaign must serialize its baked light volume");
            Assert.AreEqual(TextureWrapMode.Clamp,field.wrapMode);
            var origin=shade.material.GetVector("_Origin");
            var inverse=shade.material.GetVector("_InvSize");
            foreach(var p in new[]{Yard.study.bounds.center,Yard.tower.bounds.center,Yard.window.transform.position})
            {
                var coord=Vector3.Scale(p-(Vector3)origin,(Vector3)inverse);
                for(int axis=0;axis<3;axis++) Assert.That(coord[axis],Is.InRange(.01f,.99f));
            }
            Assert.AreEqual("NullSpace/C8/P5/MorningSky",RenderSettings.skybox.shader.name);
            // Approved look (P8_Review §4): sky glow follows the sun, which sits low and warm; one global grade volume.
            Assert.AreEqual(1f,RenderSettings.skybox.GetFloat("_FollowSun"),"The sky's warm glow must sit under the sun");
            Assert.That(Vector3.Dot(RenderSettings.sun.transform.forward,Vector3.down),Is.InRange(.25f,.5f),"Low sun");
            var look=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t=>t.name=="C8 look volume").ToArray();
            Assert.AreEqual(1,look.Length);
            Assert.IsTrue(look[0].GetComponents<Component>().Any(c=>c.GetType().Name=="Volume"),"Grade volume component");
            Assert.AreEqual(FogMode.ExponentialSquared,RenderSettings.fogMode);
            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(LightType.Directional,RenderSettings.sun.type);
            Assert.AreNotEqual(LightShadows.None,RenderSettings.sun.shadows);

            var mirror=yard.Find("NightReflection");
            var meshes=yard.GetComponentsInChildren<MeshRenderer>(true);
            var roofs=meshes.Where(r=>r.name.EndsWith("_Roof_tile_0")).ToArray();
            Assert.IsTrue(roofs.Any(r=>r.transform.IsChildOf(mirror)));
            Assert.IsTrue(roofs.Any(r=>!r.transform.IsChildOf(mirror) &&
                r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.TwoSided));
            Assert.IsTrue(mirror.GetComponentsInChildren<MeshRenderer>(true)
                .All(r=>r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off));
            Assert.IsTrue(meshes.Any(r=>r.sharedMaterial.name=="GardenInk"));
            var sprays=meshes.Where(r=>r.sharedMaterial.shader.name=="NullSpace/C8/P5/PineSpray").ToArray();
            Assert.IsTrue(sprays.Any(r=>r.transform.IsChildOf(yard.Find("Outer scenery"))));
            var material=sprays.First().sharedMaterial;
            Assert.IsTrue(sprays.All(r=>r.sharedMaterial==material));
            Assert.Greater(material.mainTexture.mipmapCount,1);
            Assert.IsFalse(sprays.Any(r=>r.transform.IsChildOf(mirror)));
        }

        [UnityTest]
        public IEnumerator LakeWalkKeepsSixMirroredLanternsAndClearWalkingSurfaces()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var outside=yard.Find("Outer scenery");
            foreach(var name in new[]{"Lamp walk","Lake screens","Under the gallery","Landing stone"})
            {
                var t=outside.Find(name);
                Assert.IsNotNull(t,name);
                Assert.AreEqual(1,t.gameObject.layer,name);
                Assert.IsNull(t.GetComponent<Collider>(),name);
                Assert.AreEqual("LampCourt",t.GetComponent<MeshRenderer>().sharedMaterial.name);
                foreach(var v in t.GetComponent<MeshFilter>().sharedMesh.vertices)
                {
                    bool path=v.x>0 && v.x<3 && v.z>0 && v.z<8;
                    bool landing=v.x>0 && v.x<15 && v.z>=8 && v.z<14;
                    if((path || landing) && v.y>.045f && v.y<2)
                        Assert.Fail($"{name} intrudes on the walk at {v}");
                }
            }
            MeshRenderer[] Lamps(string path) => yard.Find(path).GetComponentsInChildren<MeshRenderer>(true)
                .Where(r=>r.name=="Bank lantern").OrderBy(r=>r.transform.position.z).ToArray();
            var lights=Lamps("NightGarden");
            var copies=Lamps("NightReflection");
            Assert.AreEqual(6,lights.Length);
            Assert.AreEqual(lights.Length,copies.Length);
            for(int i=0;i<lights.Length;i++)
            {
                var lamp=lights[i];
                var mirror=copies[i];
                var source=new Vector3(64.22f,4.64f,3.54f+1.29f*i);
                Assert.Less(Vector3.Distance(lamp.transform.position,source),.001f);
                source.y=6.7f-source.y;
                Assert.Less(Vector3.Distance(mirror.transform.position,source),.001f);
                Assert.AreSame(lamp.sharedMaterial,mirror.sharedMaterial);
                Assert.AreEqual("LampCourt",lamp.sharedMaterial.name);
                Assert.AreSame(lamp.GetComponent<MeshFilter>().sharedMesh,mirror.GetComponent<MeshFilter>().sharedMesh);
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off,mirror.shadowCastingMode);
            }
            foreach(var option in Yard.moon.crops)
                Assert.IsFalse(option.solid.GetComponentsInChildren<MeshRenderer>(true)
                    .Any(r=>r.sharedMaterial.name=="LampCourt"));
        }

        [UnityTest]
        public IEnumerator FixedCourtCapsFollowTheirBedsAndLeaveTheBridgeClear()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var outer=yard.Find("Outer scenery");
            var ramp=outer.Find("Ramp paving").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var sky=ramp.GetTexture("_SkyNoise");
            Assert.IsNotNull(sky);
            Assert.AreEqual(0,ramp.GetFloat("_Court"));
            foreach (var id in new[]{"Outside","Near","Paving","Bamboo","Cliff","Gate",
                                     "LakeBank","Island","Terrace","Upper"})
            {
                var cap=outer.Find("Flags "+id);
                Assert.IsNotNull(cap,id);
                var flags=cap.GetComponent<MeshRenderer>();
                var bed=yard.Find("Geometry/"+id).GetComponent<MeshRenderer>().bounds;
                Assert.AreEqual(1,cap.gameObject.layer);
                Assert.IsEmpty(cap.GetComponentsInChildren<Collider>(true),id);
                Assert.AreEqual(bed.max.y+.018f,flags.bounds.max.y,.001f,id);
                Assert.AreEqual(bed.min.x,flags.bounds.min.x,.005f,id);
                Assert.AreEqual(bed.max.x,flags.bounds.max.x,.005f,id);
                Assert.AreEqual(bed.min.z,flags.bounds.min.z,.005f,id);
                Assert.AreEqual(bed.max.z,flags.bounds.max.z,.005f,id);
                Assert.AreSame(sky,flags.sharedMaterial.GetTexture("_SkyNoise"));
                Assert.AreEqual(1,flags.sharedMaterial.GetFloat("_Court"));
            }
            Assert.AreEqual(-.012f,outer.Find("Flags Paving").position.y,.001f);
            Assert.AreEqual(0,outer.Find("Flags Near").position.y,.001f);
        }

        [UnityTest]
        public IEnumerator SpanBatchesStayWithTheirSourceAndShareTheWetStoneFinish()
        {
            yield return LoadAndSettle();
            foreach (var window in new[]{Yard.window,Yard.crossing})
            {
                var source=window.bridge.source.transform;
                var bars=source.Find("Geometry").GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r=>r.name=="Bar").ToArray();
                Assert.AreEqual(1,bars.Length,window.Id);
                Assert.Greater(bars[0].bounds.size.x,10,window.Id);
                Assert.IsNull(bars[0].GetComponent<Collider>());
                Assert.AreEqual(2,source.GetComponentsInChildren<MeshRenderer>(true)
                    .Count(r=>r.name=="Notch"),window.Id);
            }
            var yard=Yard.transform;
            var material=yard.Find("Outer scenery/Ramp paving").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Assert.IsTrue(material.GetTexture("_Polish"));
            foreach (var id in new[]{"PineHall","CloudLanding","StudyWalk","Outer scenery/Gallery paving 4"})
                Assert.IsTrue(yard.Find(id).GetComponentsInChildren<MeshRenderer>()
                    .Any(r=>r.sharedMaterial==material),id);
        }

        [UnityTest]
        public IEnumerator ReturnPassageKeepsFloorsAndMovingScreenSeparate()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            foreach (var path in new[]{"PineHall","StudyWalk","CloudLanding","Shortcut/SlidingLeaf"})
            {
                var group=yard.Find(path);
                Assert.IsNotNull(group,path);
                Assert.IsEmpty(group.GetComponentsInChildren<Collider>(true),path);
                var parts=group.GetComponentsInChildren<MeshRenderer>(true);
                Assert.IsNotEmpty(parts,path);
                Assert.IsTrue(parts.All(r=>r.gameObject.layer==1 && r.sharedMaterial),path);
            }
            Assert.AreSame(Yard.model.axis.shutter.transform,yard.Find("Shortcut/SlidingLeaf").parent);
            foreach (var name in new[]{"Hall","East","EastTurn","BackLane","Rear"})
            {
                Assert.IsNotNull(yard.Find("Collision/"+name).GetComponent<BoxCollider>(),name);
                Assert.IsNull(yard.Find("Geometry/"+name),name);
            }
            Assert.AreSame(Yard.model.axis.rear,yard.Find("Collision/Rear").GetComponent<BoxCollider>());
        }

        [UnityTest]
        public IEnumerator ShoreFinishesKeepApertureStairAndReturnTargetsClear()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var rim=yard.Find("Lattice_A/Slider/Octagonal slide");
            Assert.IsNotNull(rim);
            foreach(var v in rim.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                float radius=Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y));
                radius=Mathf.Max(radius,(Mathf.Abs(v.x)+Mathf.Abs(v.y))*.70710678f);
                Assert.GreaterOrEqual(radius,.8899f,"A aperture");
            }
            var outer=yard.Find("Outer scenery");
            // P8 §3: the bamboo court face is the Blender batch BambooWall. It stays drawn whether or not stair B
            // is borrowed and carries no collider. Its clearance of the stair is checked in the Editor
            // (EditMode C8BambooWallTests): the meshes are not readable at runtime.
            var wallBatch=yard.Find("BambooWall");
            Assert.IsNotNull(wallBatch,"BambooWall");
            var wallParts=wallBatch.GetComponentsInChildren<MeshRenderer>();
            Assert.Greater(wallParts.Length,3);
            Assert.IsEmpty(wallBatch.GetComponentsInChildren<Collider>(true));
            var b=Yard.secondWindow;
            var steps=b.stairs.solid.transform.Find("Borrowed stair ends");
            var detail=steps.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(detail,b.stairs.source.transform.Find(steps.name).GetComponent<MeshFilter>().sharedMesh);
            Assert.IsFalse(detail.vertices.Any(v=>v.y>3.41f && v.z>.481f),"Notched top step");
            Assert.IsFalse(b.stairs.preview.transform.Find(steps.name));
            Assert.IsNull(steps.GetComponent<Collider>());
            Assert.IsTrue(Yard.window.TryCommit(Piece.Bridge));
            Assert.IsTrue(b.TryCommit(Piece.Stairs));
            Assert.IsTrue(steps.gameObject.activeInHierarchy);
            Assert.IsTrue(b.TryCommit(Piece.None));
            Assert.IsFalse(steps.gameObject.activeInHierarchy);
            foreach(var part in wallParts) Assert.IsTrue(part.gameObject.activeInHierarchy && part.enabled,part.name);
            var frames=outer.GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="Return station jambs").ToArray();
            Assert.AreEqual(3,frames.Length);
            foreach(var frame in frames)
            {
                Assert.AreEqual(1,frame.gameObject.layer);
                Assert.IsNull(frame.GetComponent<Collider>());
                Assert.IsFalse(frame.sharedMesh.vertices.Any(v=>Mathf.Abs(v.x)<.54f && Mathf.Abs(v.y)<.65f));
            }
            var kerb=outer.Find("Incline kerbs").GetComponent<MeshFilter>();
            Assert.IsFalse(kerb.sharedMesh.vertices.Any(v=>Mathf.Abs(v.z-8)<.88f));
            Assert.IsNull(outer.Find("Study lights and sill").GetComponent<Collider>());
        }

        [UnityTest]
        public IEnumerator ReturnGalleryKeepsTheStationsAndRampClear()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var scenery=yard.Find("Outer scenery");
            var panels=yard.GetComponentsInChildren<C8ReturnPanel>();
            var backs=scenery.GetComponentsInChildren<MeshRenderer>()
                .Where(r=>r.name=="Terrace screens").ToArray();
            Assert.AreEqual(3,backs.Length);
            foreach (var station in new[]{"TerraceBridge","TerraceStair","GatePavilion"})
            {
                var panel=panels.Single(r=>r.Station==station);
                var collider=panel.GetComponent<BoxCollider>();
                var back=backs.Single(r=>Mathf.Abs(r.bounds.center.x-collider.bounds.center.x)<.01f);
                Assert.Greater(back.bounds.min.z,collider.bounds.min.z,station);
                Assert.IsTrue(collider.enabled,station);
                Assert.AreEqual(1,back.gameObject.layer,station);
            }
            var portal=scenery.Find("Gallery portal").GetComponent<MeshFilter>();
            foreach (var v in portal.sharedMesh.vertices)
                Assert.IsFalse(v.y<2 && Mathf.Abs(v.z)<1.14f,"Low gallery member at "+v);
            var incline=yard.GetComponentsInChildren<Transform>()
                .Single(t=>t.name=="Incline" && t.localPosition.x>100);
            var ramp=incline.Find("Collision/Ramp").GetComponent<BoxCollider>();
            var paving=scenery.Find("Ramp paving").GetComponentInChildren<MeshFilter>();
            float highest=float.NegativeInfinity;
            foreach (var v in paving.sharedMesh.vertices)
            {
                var local=ramp.transform.InverseTransformPoint(paving.transform.TransformPoint(v));
                highest=Mathf.Max(highest,local.y-ramp.center.y-ramp.size.y*.5f);
            }
            Assert.AreEqual(0,highest,.001f,"Paving must meet the original incline");
            Assert.AreEqual("NullSpace/C8/Return stone",paving.GetComponent<MeshRenderer>().sharedMaterial.shader.name);
        }

        [UnityTest]
        public IEnumerator GalleryFlagsFollowTheContinuousDeckAndKeepTheReturnClear()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var outer=yard.Find("Outer scenery");
            var support=outer.Find("Study foundation").GetComponent<MeshRenderer>();
            Assert.AreEqual(1,support.gameObject.layer);
            Assert.Less(support.bounds.min.y,-10);
            Assert.That(support.bounds.max.y,Is.InRange(7.63f,7.8f));
            var deck=Yard.trial.longWalk.bounds;
            var paving=outer.GetComponentsInChildren<MeshRenderer>()
                .Where(r=>r.transform.parent.name.StartsWith("Gallery paving "))
                .OrderBy(r=>r.bounds.min.x).ToArray();
            Assert.AreEqual(5,paving.Length);
            var bays=outer.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Gallery rafters")
                .OrderBy(f=>f.transform.position.x).ToArray();
            Assert.AreEqual(19,bays.Length);
            for(int i=0;i<bays.Length;i++)
            {
                Assert.AreSame(bays[0].sharedMesh,bays[i].sharedMesh);
                Assert.AreEqual(31.4f+3.6f*i,bays[i].transform.position.x,.001f);
                Assert.IsNull(bays[i].GetComponent<Collider>());
            }
            Assert.IsFalse(bays[0].sharedMesh.vertices.Any(v=>v.y<2.1f && Mathf.Abs(v.z)<1.035f));
            var coping=outer.Find("Mirror lake coping");
            Assert.IsNotNull(coping);
            Assert.IsNull(coping.GetComponent<Collider>());
            Assert.LessOrEqual(coping.GetComponent<MeshRenderer>().bounds.max.y,3.601f);
            var arch=outer.GetComponentsInChildren<MeshFilter>().Where(f=>f.name=="Gorge arch stones").ToArray();
            Assert.AreEqual(4,arch.Length);
            Assert.IsTrue(arch.All(a=>a.sharedMesh==arch[0].sharedMesh && !a.GetComponent<Collider>()));
            var turn=outer.Find("High gallery turning flags");
            Assert.IsNotNull(turn,"The replaced west courses need their own continuous finish");
            var turnStone=turn.GetComponent<MeshRenderer>();
            Assert.IsNotNull(turnStone);
            Assert.AreEqual(1,turn.gameObject.layer);
            Assert.IsEmpty(turn.GetComponentsInChildren<Collider>(true));
            Assert.AreEqual("NullSpace/C8/Return stone",turnStone.sharedMaterial.shader.name);
            Assert.AreEqual(1f,turnStone.sharedMaterial.GetFloat("_TurnDressing"));
            Bounds sill=turnStone.bounds;
            // The shallow stone nose wraps the real edge without adding a raised or solid curb.
            Assert.That(sill.min.x,Is.InRange(deck.min.x-.020f,deck.min.x));
            Assert.That(sill.min.z,Is.InRange(deck.min.z-.020f,deck.min.z));
            Assert.AreEqual(deck.max.z,sill.max.z,.006f);
            Assert.AreEqual(deck.max.y,sill.max.y,.001f);
            Assert.That(deck.max.y-sill.min.y,Is.InRange(.17f,.24f));
            Assert.AreEqual(deck.min.x+4.2f,sill.max.x,.007f);
            float edge=sill.max.x;
            foreach (var stone in paving)
            {
                Assert.AreEqual(edge,stone.bounds.min.x,.009f,"Gap between groups, including the dressed west turn");
                Assert.AreEqual(deck.max.y,stone.bounds.max.y,.001f);
                Assert.AreEqual(deck.min.z,stone.bounds.min.z,.005f);
                Assert.AreEqual(deck.max.z,stone.bounds.max.z,.005f);
                Assert.AreEqual("NullSpace/C8/Return stone",stone.sharedMaterial.shader.name);
                Assert.AreEqual(1,stone.gameObject.layer);
                edge=stone.bounds.max.x;
            }
            Assert.AreEqual(deck.max.x,edge,.005f);
            var posts=yard.Find("Geometry").GetComponentsInChildren<MeshRenderer>()
                .Where(r=>r.transform.parent.name.StartsWith("Gallery posts ")).ToArray();
            Assert.That(posts.Length,Is.InRange(5,10));
            foreach (var post in posts)
            {
                Assert.AreEqual(1,post.gameObject.layer);
                foreach (var v in post.GetComponent<MeshFilter>().sharedMesh.vertices)
                    Assert.Greater(Mathf.Abs(post.transform.TransformPoint(v).z-deck.center.z),1.09f);
            }
            Assert.AreEqual(40,yard.Find("Collision").Cast<Transform>().Count(t=>t.name=="Bay"));
            foreach (string bank in new[]{"scarp","crest"})
            {
                var beds=outer.GetComponentsInChildren<MeshRenderer>()
                    .Where(r=>r.name.StartsWith("South range "+bank)).OrderBy(r=>r.bounds.min.x).ToArray();
                Assert.Greater(beds.Length,1);
                foreach(var bed in beds)
                {
                    // P8 round 3: the southern range draws its layers with the far-range ink and mist.
                    Assert.AreEqual("FarRange",bed.sharedMaterial.name);
                    Assert.Greater(bed.bounds.size.z,20);
                    Assert.Less(bed.bounds.max.z,-20);
                    Assert.Less(bed.bounds.min.y,-10);
                }
            }

            // Test the real edge rather than assuming the render mesh cannot be a barrier.
            var feet=new Vector3(deck.min.x+2f,deck.max.y+.02f,deck.center.z);
            Motor.Teleport(feet,Quaternion.Euler(0,270,0));
            yield return WaitSeconds(.35f);
            Assert.AreSame(Yard.trial.longWalk,Motor.GroundCollider);
            FaceToward(new Vector3(deck.min.x-2f,deck.max.y,deck.center.z));
            Press(m_Keyboard.wKey);
            yield return WaitUntil(()=>Motor.FeetPosition.x<deck.min.x-.8f && !Motor.IsGrounded,2f);
            Release(m_Keyboard.wKey);
            Assert.Less(Motor.FeetPosition.x,deck.min.x-.8f,"The original west brink remains open");
            Assert.IsFalse(Motor.IsGrounded,"The cap does not create a foothold beyond the original deck");
        }

        [UnityTest]
        public IEnumerator BambooTerraceIsSolidBesideBsStairsAlongItsWalkAndAtTheQuaySlot()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            var terrace=yard.trial.platform.bounds;
            Assert.IsTrue(yard.window.TryCommit(Piece.Bridge));
            Assert.IsTrue(yard.secondWindow.TryCommit(Piece.Stairs));
            // Playtest 2026-12-19: climbing B's stairs about 25° off their line slid off the side, crossed the lower
            // court and walked in under the terrace slab, a room the art closes on every side.
            foreach (float yaw in new[]{-35f,-25f,25f,35f})
            {
                Motor.Teleport(new Vector3(14,.02f,0),Quaternion.Euler(0,90,0));
                yield return WaitSeconds(.35f);
                FaceToward(Motor.FeetPosition+Quaternion.Euler(0,yaw,0)*Vector3.right*20);
                Camera.SetPitch(0);
                Press(m_Keyboard.wKey);
                float end=RobotTime+4;
                while (RobotTime<end)
                {
                    var feet=Motor.FeetPosition;
                    if (feet.x>terrace.min.x && feet.y<terrace.min.y-.3f)
                    {
                        Release(m_Keyboard.wKey);
                        Assert.Fail($"yaw {yaw}: under the bamboo terrace at {feet}");
                    }
                    yield return null;
                }
                Release(m_Keyboard.wKey);
                yield return WaitSeconds(.2f);
            }
            // The walk drawn along the north court wall carries the player.
            var walk=new Vector3(24,3.46f,4.6f);
            Motor.Teleport(walk,Quaternion.identity);
            yield return WaitSeconds(.6f);
            Assert.IsTrue(Motor.IsGrounded,$"north walk at {Motor.FeetPosition}");
            Assert.Less(Mathf.Abs(Motor.FeetPosition.y-3.44f),.05f,$"north walk at {Motor.FeetPosition}");
            yield return WalkTo(new Vector3(24,3.6f,1),.3f);
            Assert.AreSame(yard.trial.platform,Motor.GroundCollider);
            // A drop into the slot between the terrace and the quay returns to the terrace.
            Motor.Teleport(new Vector3(terrace.max.x+.5f,terrace.max.y+.02f,0),Quaternion.Euler(0,90,0));
            yield return WaitUntil(()=>Motor.IsGrounded && Motor.FeetPosition.y>terrace.max.y-.1f &&
                                      Motor.FeetPosition.x<terrace.max.x,3);
            Assert.IsTrue(Motor.IsGrounded && Motor.FeetPosition.y>terrace.max.y-.1f && Motor.FeetPosition.x<terrace.max.x,
                $"slot returns to the terrace, at {Motor.FeetPosition}");
        }

        [UnityTest]
        public IEnumerator ScanAndHintLeadFromThePavilionLoanToTheLedgeReturn()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            var root=yard.hud.rootVisualElement;
            var locator=root.Q<Label>("C8Locator");
            var question=root.Q<Label>("C8Question");
            IEnumerator Ask(string key)
            {
                GamePause.Pause();
                yield return GameClock.WaitUnscaled(.1f);
                Submit(root.Q<Button>("Hint"));
                yield return null;
                Assert.AreEqual(UiText.Get(key),question.text,key);
                Submit(root.Q<Button>("Hint"));
                GamePause.Resume();
                yield return WaitSeconds(.1f);
            }
            IEnumerator Stand(Vector3 feet)
            {
                Motor.Teleport(feet,Quaternion.identity);
                yield return WaitSeconds(.4f);
                Assert.IsTrue(Motor.IsGrounded,$"standing at {Motor.FeetPosition}");
            }
            // Teach the return once (B) so only the ledge keeps its prompt line.
            Assert.IsTrue(yard.window.TryCommit(Piece.Bridge));
            Assert.IsTrue(yard.secondWindow.TryCommit(Piece.Stairs));
            Assert.IsTrue(yard.secondWindow.TryCommit(Piece.None));
            Assert.IsTrue(yard.trial.HasReturned);

            // Playtest 2026-12-19: Scan said "turn right" for a window over the shoulder.
            yield return Stand(new Vector3(17.5f,.02f,-1.5f));
            var b=yard.secondWindow.transform.position;
            FaceToward(2*Motor.FeetPosition-b);
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(.1f);
            Assert.AreEqual(DisplayStyle.Flex,locator.style.display.value);
            Assert.AreEqual(UiText.Get("c8.behind","B"),locator.text);
            yield return Tap(m_Keyboard.tabKey);

            // With the pavilion on loan, Scan and the pause hint lead to its return on the ledge, not to window G.
            // Hop along fixed ground: one long teleport counts as a fall and respawns.
            foreach (var feet in new[]{new Vector3(28.4f,8.02f,19.55f),new Vector3(64,8.02f,8),new Vector3(65,3.62f,0),
                         new Vector3(78,3.62f,0),new Vector3(86,3.62f,0),new Vector3(93,7.22f,0)})
                yield return Stand(feet);
            Assert.AreEqual(C8Trial.Zone.Terrace,yard.trial.SafeZone,Motor.GroundCollider.name+" "+Motor.FeetPosition);
            Assert.IsTrue(yard.pavilion.TryCommit(Piece.Pavilion));
            yield return Ask("c8.upperHint");
            var ledge=yard.GetComponentsInChildren<C8ReturnPanel>().Single(p=>p.Station==C8ReturnPanel.LedgeStation);
            FaceToward(ledge.transform.position);
            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(.1f);
            Assert.AreEqual(DisplayStyle.Flex,locator.style.display.value);
            Assert.AreEqual(UiText.Get("c8.ledgeAhead","G"),locator.text);
            yield return Tap(m_Keyboard.tabKey);

            // On the ledge the return says what stays, even after the return was taught.
            yield return Stand(new Vector3(104.6f,10.82f,-.6f));
            Assert.AreEqual(C8Trial.Zone.Upper,yard.trial.SafeZone);
            yield return AimAt(ledge.transform.position);
            yield return WaitSeconds(.1f);
            Assert.AreSame(ledge,PlayerInteractionTarget());
            var hint=root.Q<Label>("C8Hint");
            Assert.IsTrue(hint.visible,"ledge return prompt");
            StringAssert.Contains(UiText.Get("c8.ledgeStays"),hint.text);
            ledge.Interact();
            Assert.AreEqual(Piece.None,yard.pavilion.Current);
            yield return Ask("c8.walkHint");
        }

        static object PlayerInteractionTarget() =>
            Object.FindAnyObjectByType<NullSpace.Player.PlayerInputController>().Interaction.CurrentTarget;

        [UnityTest]
        public IEnumerator BlockedBorrowSaysWhichWayToStepClear()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            var b=yard.secondWindow;
            Assert.IsTrue(yard.window.TryCommit(Piece.Bridge));
            // Playtest 2026-12-19: "move out of the way" alone left players guessing. Standing on the foot of B's
            // stairs, 0.3 m inside their south edge, the shortest way clear is south: right when facing up the
            // flight, left when facing down it.
            foreach (var (yaw,away) in new[]{(90f,"c8.awayRight"),(270f,"c8.awayLeft")})
            {
                Motor.Teleport(new Vector3(15.4f,.02f,-.5f),Quaternion.Euler(0,yaw,0));
                yield return WaitSeconds(.35f);
                Assert.IsFalse(b.TryCommit(Piece.Stairs));
                Assert.AreEqual("c8.blocked",b.ErrorKey);
                Assert.AreEqual(away,b.ErrorAway,$"facing {yaw}");
                StringAssert.Contains(UiText.Get(away),b.ErrorText);
            }
        }

        [UnityTest]
        public IEnumerator CrosshairOpensOverAWindowInReachAfterThePromptIsTaught()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            var a=yard.window;
            Assert.IsTrue(a.TryCommit(Piece.Bridge));
            Assert.IsTrue(yard.trial.HasBorrowed);
            // Playtest 2026-12-19: with [E] taught away, players could not tell a window was in reach.
            Motor.Teleport(new Vector3(a.transform.position.x,.02f,a.transform.position.z+1.6f),Quaternion.Euler(0,180,0));
            yield return WaitSeconds(.35f);
            yield return AimAt(a.transform.position);
            yield return WaitSeconds(.1f);
            Assert.AreSame(a,PlayerInteractionTarget(),$"aiming at A from {Motor.FeetPosition}");
            Assert.IsFalse(yard.hud.rootVisualElement.Q<Label>("C8Hint").visible,"[E] stays taught away");
            Assert.IsTrue(yard.CrosshairReady,"crosshair marks the window in reach");
            Camera.SetPitch(0);
            FaceToward(Motor.FeetPosition+Vector3.forward*5);
            yield return WaitSeconds(.1f);
            Assert.IsFalse(yard.CrosshairReady,"plain crosshair when nothing usable is aimed at");
        }

        [UnityTest]
        public IEnumerator WalkBothSidesOfTheReturnRampAndBack()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var ramp=yard.GetComponentsInChildren<Transform>()
                .Single(t=>t.name=="Incline" && t.localPosition.x>100).Find("Collision/Ramp");
            // Approach the hall through fixed checkpoints. A single jump from
            // the rain court would exceed the player's normal respawn radius.
            foreach (var feet in new[]{new Vector3(28.4f,8.02f,19.55f),
                new Vector3(64,8.02f,8),new Vector3(109.3f,10.82f,0)})
            {
                Motor.Teleport(feet,Quaternion.identity);
                yield return WaitSeconds(.35f);
                Assert.Less(Vector3.Distance(feet,Motor.FeetPosition),.1f);
            }
            yield return WalkTo(new(111,10.8f,0),.1f);
            yield return WalkTo(new(111,10.8f,7.37f),.09f);
            yield return WalkTo(new(103,9.4f,7.37f),.09f);
            Assert.AreSame(ramp,Motor.GroundCollider.transform);
            yield return WalkTo(new(97,8,7.37f),.09f);
            Assert.AreSame(Yard.trial.longWalk,Motor.GroundCollider);
            yield return WalkTo(new(97,8,8.63f),.08f);
            yield return WalkTo(new(103,9.4f,8.63f),.09f);
            Assert.AreSame(ramp,Motor.GroundCollider.transform);
            yield return WalkTo(new(109,10.8f,8.63f),.12f);
            Assert.AreSame(yard.Find("Collision/EastTurn"),Motor.GroundCollider.transform);
        }

        [UnityTest]
        public IEnumerator GardenDetailFollowsCropsReflectionsAndTheFoldedPlan()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            Mesh Detail(GameObject root,string id)
            {
                var t=root.transform.Find(id);
                Assert.IsNotNull(t,root.name+"/"+id);
                Assert.IsNull(t.GetComponent<Collider>());
                Assert.AreEqual("GardenCraft",t.GetComponent<MeshRenderer>().sharedMaterial.name);
                return t.GetComponent<MeshFilter>().sharedMesh;
            }
            var c=yard.tunnel;
            var d=yard.leaf;
            var vault=Detail(c.Of(Piece.Passage).solid,"Moss vault");
            Assert.AreSame(vault,Detail(d.Of(Piece.Passage).solid,"Moss vault"));
            Assert.IsFalse(vault.vertices.Any(v=>v.y>.045f && v.y<2 && Mathf.Abs(v.z)<1.2f));
            var blade=Detail(d.Of(Piece.Leaf).solid,"Leaf venation");
            Assert.AreSame(blade,Detail(d.Of(Piece.Leaf).source,"Leaf venation"));
            Assert.AreEqual(16.5f,blade.bounds.size.x,.003f);
            var skin=blade.colors32;
            var points=blade.vertices.Where((_,i)=>skin[i].a==216).ToArray();
            Assert.AreEqual(4*32,points.Length);
            for(int slice=0;slice<32;slice++)
            {
                float w=.64f+1.22f*Mathf.Sin(slice*Mathf.PI/31);
                float edge=w-(slice is 11 or 12?.78f:0);
                for(int i=0;i<4;i++)
                {
                    var v=points[4*slice+i];
                    Assert.AreEqual((slice+i/2)*16.5f/32,v.x,.001f);
                    Assert.AreEqual(i%2==0?-w:edge,v.z,.001f);
                }
            }
            Assert.IsTrue(c.TryCommit(Piece.Passage));
            Assert.IsTrue(d.TryCommit(Piece.Leaf));
            CheckSolid(c,Piece.Passage);
            CheckSolid(d,Piece.Leaf);
            Assert.IsTrue(d.TryCommit(Piece.None));
            Assert.IsFalse(d.Of(Piece.Leaf).solid.activeSelf);
            Assert.IsTrue(c.TryCommit(Piece.None));

            var f=yard.moon;
            var step=Detail(f.Of(Piece.Night).solid,"Stair inlay");
            Assert.AreSame(step,Detail(f.Of(Piece.NightBack).solid,"Stair inlay"));
            var mirror=yard.transform.Find("NightReflection");
            var reflected=mirror.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r=>r.sharedMaterial.name=="GardenCraft").ToArray();
            Assert.IsNotEmpty(reflected);
            Assert.IsTrue(reflected.All(r=>r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off));
            Assert.IsTrue(reflected.Any(r=>r.GetComponent<MeshFilter>().sharedMesh==step));
            var landing=yard.transform.Find("NightGarden/Landing brackets").GetComponent<MeshFilter>();
            var image=mirror.Find("NightGarden(Clone)/Landing brackets").GetComponent<MeshFilter>();
            Assert.AreSame(landing.sharedMesh,image.sharedMesh);
            foreach(var v in landing.sharedMesh.vertices)
            {
                var p=landing.transform.TransformPoint(v);
                p.y=6.7f-p.y;
                Assert.Less(Vector3.Distance(p,image.transform.TransformPoint(v)),.001f);
            }
            Assert.IsEmpty(mirror.GetComponentsInChildren<Collider>(true));
            Assert.IsNotNull(f.ring.Find("Moon inlay"));
            foreach(var w in new[]{c,d,f,yard.pavilion,yard.model})
                foreach(var o in w.crops)
                    Assert.IsFalse(o.preview.GetComponentsInChildren<Renderer>(true)
                        .Any(r=>r.sharedMaterial.name=="GardenCraft"));

            var h=yard.model;
            var plan=Detail(h.Of(Piece.Garden).source,"Folded gallery");
            Assert.AreSame(plan,Detail(h.Of(Piece.Garden).solid,"Folded gallery"));
            Assert.AreSame(plan,Detail(h.Of(Piece.GardenSide).solid,"Folded gallery"));
            Assert.AreEqual(39.2f,plan.bounds.max.z,.002f);
            var crowns=yard.GetComponentsInChildren<MeshFilter>(true)
                .Where(m=>m.name=="H05 needle sprays").ToArray();
            Assert.AreEqual(4,crowns.Length,"Lake, model and two orientations");
            Assert.IsTrue(crowns.All(m=>m.sharedMesh==crowns[0].sharedMesh));
            foreach(var option in new[]{h.Of(Piece.Garden).source,h.Of(Piece.Garden).solid,h.Of(Piece.GardenSide).solid})
            {
                var pine=option.transform.Find("Study");
                Assert.IsNotNull(pine.Find("SM_C8_M5_H05_Pine_timber"));
                Assert.IsNotNull(pine.Find("SM_C8_M5_H05_Pine_stone"));
                Assert.IsNotNull(pine.Find("SM_C8_M5_H05_Pine_masonry"));
                Assert.AreEqual(1f,pine.Find("SM_C8_M5_H05_Pine_timber")
                    .GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Bark"));
                var roots=pine.Find("H05 root fan").GetComponent<MeshFilter>();
                var tree=option.transform.worldToLocalMatrix*roots.transform.localToWorldMatrix;
                Assert.IsTrue(roots.sharedMesh.vertices.All(v=>tree.MultiplyPoint3x4(v).x>.008f));
                var crown=pine.Find("H05 needle sprays").GetComponent<MeshFilter>();
                var local=option.transform.worldToLocalMatrix*crown.transform.localToWorldMatrix;
                float nearest=crown.sharedMesh.vertices.Min(v=>local.MultiplyPoint3x4(v).x);
                Assert.Greater(nearest,.008f,"Pine enters the 16 mm model walk");
                Assert.IsEmpty(pine.GetComponentsInChildren<Collider>(true));
            }

            // The water surface, stone rim and underside form the first connected
            // component. Every edge of this shell must have two incident faces.
            var pond=h.Of(Piece.Garden).solid.transform.Find("Geometry/Garden pond");
            var triangles=pond.GetComponent<MeshFilter>().sharedMesh.triangles;
            var connected=new System.Collections.Generic.HashSet<int>{triangles[0]};
            var edges=new System.Collections.Generic.Dictionary<(int,int),int>();
            for(int i=0;i<triangles.Length;i+=3)
            {
                if(!connected.Contains(triangles[i]) && !connected.Contains(triangles[i+1]) &&
                    !connected.Contains(triangles[i+2])) continue;
                for(int k=0;k<3;k++)
                {
                    int a=triangles[i+k],b=triangles[i+(k+1)%3];
                    connected.Add(a);
                    var key=a<b?(a,b):(b,a);
                    edges.TryGetValue(key,out int count);
                    edges[key]=count+1;
                }
            }
            Assert.IsTrue(edges.Values.All(count=>count==2),"Open or overlapping pond rim");
            var single=Detail(h.Of(Piece.Single).solid,"Single gallery");
            Assert.AreEqual(19.2f,single.bounds.max.z,.002f);
            Assert.IsTrue(h.TryCommit(Piece.Single));
            CheckSolid(h,Piece.Single);
            Assert.IsTrue(h.TryCommit(Piece.None));
            Assert.IsFalse(h.Of(Piece.Single).solid.activeSelf);
            Assert.IsFalse(h.Of(Piece.GardenSide).solid.activeSelf);
            Assert.IsFalse(h.Of(Piece.Garden).solid.activeSelf);
        }

        [UnityTest]
        public IEnumerator SummitColumnFeetBearOnCrossheadsIncludingTheFourReturns()
        {
            yield return LoadAndSettle();
            var h=Yard.model;
            void Check(Piece loan,string name,int expected)
            {
                var mesh=h.Of(loan).solid.transform.Find(name).GetComponent<MeshFilter>().sharedMesh;
                var v=mesh.vertices;
                var color=mesh.colors32;
                var indices=mesh.triangles;
                // Recover the actual slate footprints independently of the station list.
                var feet=new System.Collections.Generic.List<Bounds>();
                for(int i=0;i<v.Length;i++)
                {
                    if(Mathf.Abs(v[i].y+.017f)>.0001f || color[i].a!=170 || color[i].r!=76) continue;
                    int k=feet.FindIndex(b=>(b.center-v[i]).sqrMagnitude<.34f*.34f);
                    if(k<0) feet.Add(new Bounds(v[i],Vector3.zero));
                    else
                    {
                        var bounds=feet[k];
                        bounds.Encapsulate(v[i]);
                        feet[k]=bounds;
                    }
                }
                Assert.AreEqual(expected,feet.Count,name);
                var tops=new System.Collections.Generic.List<int>();
                for(int i=0;i<indices.Length;i+=3)
                {
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    if(color[a].a!=0 || v[a].y<-.0171f || v[a].y>0 ||
                        Mathf.Abs(v[b].y-v[a].y)>.0001f || Mathf.Abs(v[c].y-v[a].y)>.0001f) continue;
                    if(Vector3.Cross(v[b]-v[a],v[c]-v[a]).y>0) tops.Add(i);
                }
                bool Inside(Vector3 a,Vector3 b,Vector3 p)=>Vector3.Cross(b-a,p-a).y>=-.000001f;
                foreach(var foot in feet)
                foreach(float x in new[]{-.085f,0,.085f})
                foreach(float z in new[]{-.085f,0,.085f})
                {
                    var p=foot.center+new Vector3(x,0,z);
                    Assert.IsTrue(tops.Any(i=>
                    {
                        var a=v[indices[i]];
                        var b=v[indices[i+1]];
                        var c=v[indices[i+2]];
                        return Inside(a,b,p) && Inside(b,c,p) && Inside(c,a,p);
                    }),$"{name} has no timber beneath the column at {p:F3}");
                }
            }
            Check(Piece.Garden,"Folded gallery",42);
            Check(Piece.Single,"Single gallery",12);
        }


        [UnityTest]
        public IEnumerator FoldedGalleryKeepsTheWalkClearAndThePondAtBothScales()
        {
            yield return LoadAndSettle();
            var h=Yard.model;
            var front=h.Of(Piece.Garden);
            var side=h.Of(Piece.GardenSide);
            var plan=front.solid.transform.Find("Folded gallery").GetComponent<MeshFilter>().sharedMesh;
            bool InWalk(Vector3 v) =>
                (Mathf.Abs(v.x)<.799f && (v.z<10.8f || v.z>28.4f)) ||
                (Mathf.Abs(v.x-6)<.799f && v.z>9.2f && v.z<30) ||
                (v.x>-.799f && v.x<6.799f && (Mathf.Abs(v.z-10)<.799f || Mathf.Abs(v.z-29.2f)<.799f));
            var points=plan.vertices;
            Assert.IsFalse(points.Any(v=>v.y>.035f && v.y<2.01f && InWalk(v)),
                "A foot or brace intrudes into the 1.6 m walk");
            var colors=plan.colors32;
            var top=points.Where((v,i)=>colors[i].a==194 && Mathf.Abs(v.y-.008f)<.001f).ToArray();
            foreach(float x in new[]{0f,6f})
            foreach(float z in new[]{10f,29.2f})
                Assert.IsTrue(top.Any(p=>Mathf.Abs(p.x-x)<.46f && Mathf.Abs(p.z-z)<.46f),
                    $"Missing corner stone at {x}, {z}");

            // Both roof plans keep metric distances to the two ends of
            // each copper plate, independent of the length of the gallery.
            void CheckCopper(Mesh roof)
            {
                var uv=new System.Collections.Generic.List<Vector4>();
                roof.GetUVs(0,uv);
                var finish=roof.colors32;
                var trim=uv.Where((p,i)=>finish[i].a==101).ToArray();
                Assert.IsNotEmpty(trim);
                Assert.IsTrue(trim.All(p=>Mathf.Abs(p.y)<.064f && p.z>=-.001f && p.w>=-.001f
                    && p.z+p.w>.5f && p.z+p.w<3.5f),"Uncut or invalid copper strip");
                Assert.IsTrue(trim.Any(p=>p.z<.001f) && trim.Any(p=>p.w<.001f),"Missing end seams");
            }
            CheckCopper(plan);
            CheckCopper(h.Of(Piece.Single).solid.transform.Find("Single gallery").GetComponent<MeshFilter>().sharedMesh);

            var original=new System.Collections.Generic.List<Vector4>();
            foreach(var root in new[]{front.source,side.solid,front.solid})
            {
                var pond=root.transform.Find("Geometry/Garden pond");
                Assert.IsNull(pond.GetComponent<Collider>());
                var mesh=pond.GetComponent<MeshFilter>().sharedMesh;
                var uv=new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0,uv);
                Assert.AreEqual(mesh.vertexCount,uv.Count);
                if(original.Count==0) original=uv;
                else CollectionAssert.AreEqual(original,uv);
            }
            Assert.IsTrue(original.Any(p=>p.y==-2 && p.x<.05f),"Water at the stone foot");
            Assert.IsTrue(original.Any(p=>p.y==-2 && p.x>.8f),"Deep water");
            Assert.IsTrue(original.Any(p=>p.z==-6 && p.w<0),"Submerged rebate");
            Assert.IsTrue(original.Any(p=>p.z==-6 && p.w>.15f),"Dry coping");
            Assert.IsTrue(original.Any(p=>p.z< -8 && p.w>.8f),"Cupped leaf");
        }


        [UnityTest]
        public IEnumerator BorrowedBridgeHasFiveFinishedBaysAndOneOpenSide()
        {
            yield return LoadAndSettle();
            var yard=Yard;
            foreach(var window in new[]{yard.window,yard.secondWindow,yard.crossing})
            {
                var geometry=window.bridge.solid.transform.Find("Geometry");
                foreach(string old in new[]{"Deck","Far deck","Post","Bar","Rail"})
                    Assert.IsNull(geometry.Find(old),window.Id+" duplicate "+old);
                var marks=geometry.Cast<Transform>().Where(t=>t.name=="Notch")
                    .Select(t=>t.localPosition).OrderBy(v=>v.x).ToArray();
                CollectionAssert.AreEqual(new[]{new Vector3(2.75f,1,1.15f),new Vector3(5.25f,1,1.15f)},marks);
            }

            var joinery=yard.window.bridge.solid.transform.Find("Bay joinery");
            var mesh=joinery.GetComponent<MeshFilter>().sharedMesh;
            var vertices=mesh.vertices;
            var finish=mesh.colors32;
            Assert.AreEqual(-6.5f,mesh.bounds.min.x,.001f);
            Assert.AreEqual(6.5f,mesh.bounds.max.x,.001f);
            for(int bay=0;bay<5;bay++)
            {
                float x=2.5f*(bay-2);
                var span=Enumerable.Range(0,vertices.Length)
                    .Where(k=>Mathf.Abs(vertices[k].x-x)<1.10f).ToArray();
                Assert.IsTrue(span.Any(k=>finish[k].a==255 && Mathf.Abs(vertices[k].y)<.001f
                    && Mathf.Abs(vertices[k].z)<.8f),"Missing paving "+bay);
                Assert.IsTrue(span.Any(k=>vertices[k].y>3 && Mathf.Abs(vertices[k].z)<1.14f),
                    "Missing rafters "+bay);
                foreach(int side in new[]{-1,1})
                {
                    bool open=bay==1 && side==1;
                    Assert.AreEqual(!open,span.Any(k=>vertices[k].z*side>1 &&
                        vertices[k].y>.25f && vertices[k].y<2.14f),"Railing "+bay+" / "+side);
                }
            }

            // In the campaign the second bridge is an intentional dead end.
            // Swap it for the staircase without disturbing the first bridge.
            Assert.IsTrue(yard.window.TryCommit(Piece.Bridge));
            Assert.IsTrue(yard.secondWindow.TryCommit(Piece.Bridge));
            CheckSolid(yard.secondWindow,Piece.Bridge);
            Assert.IsTrue(yard.secondWindow.TryCommit(Piece.Stairs));
            Assert.IsFalse(yard.secondWindow.bridge.solid.activeInHierarchy);
            CheckSolid(yard.secondWindow,Piece.Stairs);
            CheckSolid(yard.window,Piece.Bridge);
        }

        [UnityTest]
        public IEnumerator CascadeClearsTheGalleryAndDoorPullsStayOnTheTower()
        {
            yield return LoadAndSettle();
            var yard=Yard.transform;
            var falls=yard.Find("Outer scenery/Twin cascades").GetComponent<MeshFilter>();
            var water=falls.sharedMesh.vertices.Select(p=>falls.transform.TransformPoint(p)).ToArray();
            var deck=Yard.trial.longWalk.bounds;
            // Include the slab and the rail, even between two successive rows
            // of vertices on the overhanging sheet.
            var indices=falls.sharedMesh.triangles;
            float closest=float.PositiveInfinity;
            for(int i=0;i<indices.Length;i+=3)
            for(int edge=0;edge<3;edge++)
            {
                var a=water[indices[i+edge]];
                var b=water[indices[i+(edge+1)%3]];
                if(a.y<deck.min.y) continue;
                closest=Mathf.Min(closest,a.z);
                if(b.y<deck.min.y)
                {
                    float cut=Mathf.InverseLerp(a.y,b.y,deck.min.y);
                    closest=Mathf.Min(closest,Mathf.Lerp(a.z,b.z,cut));
                }
            }
            Assert.IsFalse(float.IsInfinity(closest));
            Assert.Greater(closest,deck.max.z+.1f,"Water crosses the north rail");
            // P8 round 3 (frame 05040): the curtain also clears the bridge eave (roof edge z 9.71) by 1.2 m.
            Assert.Greater(closest,10.9f,"Water falls inside the bridge eave");
            var trim=yard.Find("Tower plinth");
            Assert.IsNull(trim.GetComponent<Collider>());
            var mesh=trim.GetComponent<MeshFilter>().sharedMesh;
            var tags=mesh.colors32;
            var vertices=mesh.vertices;
            var normals=mesh.normals;
            foreach(int side in new[]{-1,1})
            {
                var ring=Enumerable.Range(0,vertices.Length)
                    .Where(i=>tags[i].a==94 && vertices[i].x*side>0).ToArray();
                Assert.IsNotEmpty(ring);
                Assert.Greater(ring.Max(i=>vertices[i].y)-ring.Min(i=>vertices[i].y),.26f);
                Assert.Greater(ring.Max(i=>vertices[i].z)-ring.Min(i=>vertices[i].z),.038f);
                Assert.IsTrue(ring.All(i=>normals[i].sqrMagnitude>.98f));
                Assert.IsTrue(ring.Any(i=>normals[i].z>.95f) && ring.Any(i=>normals[i].z<-.95f));
            }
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
            var lattice=sea.sharedMaterial.GetTexture("_GardenGrid");
            Assert.IsNotNull(lattice);
            Assert.AreEqual(TextureWrapMode.Repeat,lattice.wrapMode);
            foreach(var surface in new[]{RenderSettings.skybox,sea.sharedMaterial,patches[0].sharedMaterial})
            {
                Assert.IsTrue(surface.IsKeywordEnabled("_GARDEN_GRID"),surface.name);
                Assert.AreSame(lattice,surface.GetTexture("_GardenGrid"),surface.name);
            }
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
            foreach (string part in new[]{"Rain gallery frame","Study foundation"})
            {
                var frame=outside.Find(part);
                Assert.IsNotNull(frame,part);
                Assert.IsTrue(frame.GetComponent<MeshFilter>().sharedMesh.vertexCount>24,part);
                Assert.IsEmpty(frame.GetComponentsInChildren<Collider>(true),part);
            }
            // Round 2 (还亭登塔): the shaft under the return terrace, the podium and the borrowed pavilion's stair body
            // are visual batches; the podium block loses only its drawing, and no new collider appears.
            Assert.IsNull(outside.Find("Pavilion retaining courses"));
            foreach (string batch in new[]{"PavShaft","PavPodium","NightGate","IslandCourt","GorgePierD","GorgePierGate"})
            {
                var art=yard.transform.Find(batch);
                Assert.IsNotNull(art,batch);
                Assert.Greater(art.GetComponentsInChildren<MeshRenderer>().Length,2,batch);
                Assert.IsEmpty(art.GetComponentsInChildren<Collider>(true),batch);
            }
            Assert.IsNull(yard.transform.Find("Geometry/PavilionBase").GetComponent<MeshRenderer>());
            foreach (var copy in new[]{yard.pavilion.crops[0].source,yard.pavilion.crops[0].solid})
            {
                var stair=copy.transform.Find("PavStair");
                Assert.IsNotNull(stair,copy.name);
                Assert.IsEmpty(stair.GetComponentsInChildren<Collider>(true),copy.name);
            }
            var gallery=outside.Find("Rain gallery frame").GetComponent<MeshFilter>();
            foreach (var vertex in gallery.sharedMesh.vertices)
            {
                var v=gallery.transform.TransformPoint(vertex);
                if (v.x>-6.78f && v.x<20.2f && v.y>8.045f && v.y<10)
                    Assert.IsFalse(v.z>17.12f && v.z<19.44f,"Gallery blocks passage at "+v);
            }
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
                var mask=pond.GetComponent<MeshFilter>().sharedMesh.uv;
                var wet=mask.Where(v=>v.y< -1).ToArray();
                Assert.Greater(wet.Length,0);
                Assert.Less(wet.Min(v=>v.x),.05f,"Missing shallow stone edge");
                Assert.Greater(wet.Max(v=>v.x),.95f,"Missing pool centre");
                Assert.IsTrue(mask.Skip(wet.Length).All(v=>v.y==0),"Water spilled onto stone or foliage");
                Assert.Less(pond.GetComponent<MeshRenderer>().bounds.max.y,root.transform.position.y);
                // P8 round 3 (frames 06060, 06840): a carved socket under the posts instead of a flat red box,
                // and the moon ring only on the desk model, where it fits.
                var chip=root.transform.Find("Geometry/Chip");
                Assert.AreEqual("Pier socket",chip.GetComponent<MeshFilter>().sharedMesh.name);
                bool desk=root==yard.model.crops[1].source;
                Assert.AreEqual(desk,root.transform.Find("Ring")!=null,"Ring");
                Assert.AreEqual(desk,root.transform.Find("Carved moon")!=null,"Carved moon");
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
        public IEnumerator GardenOffersTideAfterWinAndOnlyChangesCheckpointOnSubmit()
        {
            var progress = GameProgress.Current;
            progress.MarkChapterCompleted(Chapters.Of(OperaSanctuaryProgress.Street).Id);
            Assert.IsFalse(TideCampaign.Enter());
            Assert.IsTrue(LevelFlow.EnterGarden());
            yield return Settle(SceneName);
            Motor.Teleport(new Vector3(28.4f,8.02f,19.55f),Quaternion.identity);
            yield return WaitSeconds(.35f);
            var h = Yard.model;
            h.axis.Interact();
            h.Cycle(1);
            h.Confirm();
            Assert.IsTrue(h.TryCommit(Piece.Garden));
            yield return null;
            Motor.Teleport(new Vector3(23.4f,8.02f,64),Quaternion.identity);
            yield return WaitSeconds(.6f);
            Assert.IsTrue(Yard.Reached);
            GamePause.Pause();
            yield return GameClock.WaitUnscaled(.2f);
            Assert.AreEqual(SceneName,LevelFlow.ContinueTarget);
            Assert.IsTrue(CheckpointStore.TryLoad(SceneName,Yard.trial.layout,out _));
            Submit(Yard.hud.rootVisualElement.Q<Button>("NextTide"));
            yield return Settle(TideCampaign.LevelId);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.AreEqual(TideCampaign.LevelId,LevelFlow.ContinueTarget);
            Assert.IsTrue(CheckpointStore.TryLoad(TideCampaign.LevelId,"ATT.12.1",out _));
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            Assert.IsFalse(GameProgress.Current.GameCompleted);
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
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch8"));
            Assert.IsTrue(GameProgress.Current.IsLevelUnlocked(TideCampaign.LevelId));
            Assert.IsFalse(GameProgress.Current.GameCompleted);
            Assert.AreEqual(SceneName, LevelFlow.ContinueTarget);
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
