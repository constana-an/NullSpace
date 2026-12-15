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
            float edge=deck.min.x;
            foreach (var stone in paving)
            {
                Assert.AreEqual(edge,stone.bounds.min.x,.009f,"Gap between groups");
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
                    Assert.AreEqual("Cliff",bed.sharedMaterial.name);
                    Assert.Greater(bed.bounds.size.z,20);
                    Assert.Less(bed.bounds.max.z,-20);
                    Assert.Less(bed.bounds.min.y,-10);
                }
            }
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
            foreach (string part in new[]{"Rain gallery frame","Bamboo retaining courses",
                "Pavilion retaining courses","Study foundation"})
            {
                var frame=outside.Find(part);
                Assert.IsNotNull(frame,part);
                Assert.IsTrue(frame.GetComponent<MeshFilter>().sharedMesh.vertexCount>24,part);
                Assert.IsEmpty(frame.GetComponentsInChildren<Collider>(true),part);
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
