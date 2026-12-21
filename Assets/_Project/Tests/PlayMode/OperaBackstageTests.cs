using NullSpace.Core;
using System.Collections;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class OperaBackstageTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C7_Opera";

        IEnumerator Interval()
        {
            yield return LoadAndSettle();
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == "intermission");
            Assert.IsTrue(Puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == "intermission" && Puzzle.State == PuzzleState.Playing && Puzzle.FadeAlpha <= 0f, 12f);
        }

        [UnityTest]
        public IEnumerator PitAndFlats_FittingsFollowTheFullStrokeWithoutExtraColliders()
        {
            yield return LoadAndSettle();
            foreach (var id in new[] { "PitLift", "Fly_MoonL", "Fly_MoonR", "GrandCurtain" })
            {
                var drive = PlatformSystem.Find().Platform(id);
                string[] names = id == "PitLift" ? new[] { "PitPlanks", "PitChannel", "PitStuds" } :
                    id == "GrandCurtain" ? new[] { "Velvet and woven borders" } :
                    new[] { "Scenic back rail", "Pick return", "Pick plate", "Pick pin" };
                drive.Snap(0);
                var fittings = drive.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => names.Contains(r.name)).ToArray();
                Assert.AreEqual(names.Length * (id.StartsWith("Fly_") ? 2 : 1), fittings.Length, id);
                foreach (var piece in fittings)
                {
                    Assert.IsNull(piece.GetComponent<Collider>(),piece.name);
                    Assert.IsTrue(piece.enabled,piece.name);
                }
                var low = fittings.Select(r => r.bounds.center).ToArray();
                var travel = drive.Motion.StopOffset(1) - drive.Motion.StopOffset(0);
                foreach (float fraction in new[] { .5f, 1f, 0f })
                {
                    if (fraction == .5f) drive.Restore(travel * fraction,1);
                    else drive.Snap((int)fraction);
                    for (int i=0; i<fittings.Length; i++)
                        Assert.Less(Vector3.Distance(low[i] + Vector3.up * (travel * fraction),
                            fittings[i].bounds.center),.002f,id + " " + fittings[i].name);
                }
            }
        }

        [UnityTest]
        public IEnumerator WingCovers_SlideOnExistingPlatformsWithoutMovingTheCases()
        {
            yield return LoadAndSettle();
            foreach (string id in new[] { "WinchCover", "PromptRoll" })
            {
                var drive = PlatformSystem.Find().Platform(id);
                var leaf = drive.transform.Find("OperaCover_" + id + "Leaf");
                Assert.IsNotNull(leaf, id);
                var room = drive.GetComponentInParent<RoomShell>();
                var frame = room.transform.Find("Geometry/OperaCover_" + id + "Case");
                Assert.IsNotNull(frame, id);
                Assert.IsNull(leaf.GetComponentInChildren<Collider>(true));
                Assert.IsNull(frame.GetComponentInChildren<Collider>(true));
                var renderer = leaf.GetComponent<MeshRenderer>();
                Assert.AreEqual(3, renderer.sharedMaterials.Length);
                Assert.IsFalse(drive.transform.Find($"Platform_{id}_Deck").GetComponent<MeshRenderer>().enabled);
                var start = renderer.bounds;
                var fixedStart = frame.position;
                Assert.Less(Vector3.Distance(start.center, drive.Box.bounds.center), .05f, id);
                Assert.Less((start.size - drive.Box.bounds.size).magnitude, .065f, id);
                float travel = drive.Motion.StopOffset(1) - drive.Motion.StopOffset(0);
                drive.Restore(travel * .5f, 1);
                Assert.AreEqual(start.center.y + travel * .5f, renderer.bounds.center.y, .002f, id);
                drive.Snap(1);
                Assert.AreEqual(start.center.y + travel, renderer.bounds.center.y, .002f, id);
                Assert.AreEqual(fixedStart, frame.position);
                drive.Snap(0);
                Assert.AreEqual(start.center.y, renderer.bounds.center.y, .002f, id);
            }
        }

        [UnityTest]
        public IEnumerator WorkshopFinishes_AreBoundToTheIntendedSurfaces()
        {
            yield return Interval();
            foreach (var (room, slot, mode) in new[]
            {
                ("Room_CUBE", "SideCubeBoard", 1), ("Room_CUBE", "SideCubeBoardAlt", 1),
                ("Room_CUBE", "SideCubeEdge", 2), ("Room_CUBE", "SideRecessSteel", 3),
                ("Room_CUBE", "SideBrick", 0), ("Room_STORE", "MachDeck", 5),
                ("Room_XCORR", "MachDeck", 5), ("Room_UNDER", "m4backUnderStone", 4)
            })
            {
                var materials = GameObject.Find(room).GetComponentsInChildren<MeshRenderer>(true)
                    .SelectMany(r => r.sharedMaterials)
                    .Where(m => m && m.name.Contains("_Shell_M_C7R_" + slot))
                    .Distinct().ToArray();
                Assert.IsNotEmpty(materials, room + " " + slot);
                foreach (var material in materials)
                {
                    Assert.IsTrue(material.HasProperty("_WorkshopSurface"), material.name);
                    Assert.AreEqual(mode, material.GetFloat("_WorkshopSurface"), .001f, material.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator FourQuarterTurns_ShowFourUprightPrints_AndReturnToTheStoreDoor()
        {
            yield return Interval();
            var cube = GameObject.Find("Room_CUBE").GetComponent<RoomShell>();
            var boards = cube.GetComponentsInChildren<MeshRenderer>(true).Single(r =>
                r.sharedMaterials.Any(m => m && m.name.EndsWith("_Shell_M_C7R_SideCubeEdge")));
            Vector3 startNormal = boards.transform.up;
            var signs = cube.GetComponentsInChildren<DoorNameplate>(true)
                .Select(plate => plate.transform.Find("StylePlate")).ToArray();
            Assert.AreEqual(2, signs.Length);
            Assert.IsTrue(signs.All(sign => sign != null));
            var anchors = signs.Select(sign => cube.transform.InverseTransformPoint(sign.position)).ToArray();
            var prints = cube.GetComponentsInChildren<TextMesh>()
                .Where(text => text.transform.parent.name.StartsWith("Playbill_")).ToArray();
            Assert.AreEqual(4, prints.Length);
            var seen = new System.Collections.Generic.HashSet<string>();
            Vector3 floor = cube.PivotWorld + Vector3.down * 4f;
            Motor.Teleport(floor + new Vector3(1.8f,.03f,0), Quaternion.identity);
            yield return WaitSeconds(.25f);
            for (int i = 0; i < 4; i++)
            {
                for (int k = 0; k < signs.Length; k++)
                {
                    // The letters turn upright in world space, but the centre
                    // must never swing back into the frame in room space.
                    Vector3 actual = cube.transform.InverseTransformPoint(signs[k].position);
                    Assert.Less(Vector3.Distance(actual, anchors[k]), .002f, $"sign {k}, turn {i}");
                }
                Assert.Greater(Vector3.Dot(boards.transform.up,
                    Quaternion.AngleAxis(90f * i, Vector3.right) * startNormal), .999f);
                var print = prints.Single(text => Vector3.Dot(text.transform.up,Vector3.up) > .99f);
                Transform art = print.transform.parent.Find("Print");
                Assert.Less(Mathf.Abs(art.position.y-floor.y-1.72f), .1f);
                Assert.IsTrue(seen.Add(print.text));
                yield return AimAt(art.position);
                var eye = Camera.ViewCamera.transform.position;
                Assert.Greater(Vector3.Dot(-art.forward,(eye-art.position).normalized),.9f);
                Assert.IsFalse(Physics.Linecast(eye,art.position,~0,QueryTriggerInteraction.Ignore), print.text);
                Assert.IsTrue(Rotation.RotateNow(1), Rotation.LastRejection.ToString());
                yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 6f);
            }
            Assert.AreEqual(4, seen.Count);
            Assert.IsTrue(G.IsTraversable("Socket_CUBE_S"));
            Assert.Greater(Vector3.Dot(cube.transform.up, Vector3.up), .99f);
            yield return LeaveThrough("Socket_CUBE_S", "Room_STORE");
        }

        [UnityTest]
        public IEnumerator OrdinaryPulls_RaiseBothHalves_ResumeIndependentlyOfTheWinch()
        {
            yield return Interval();
            var rig = GameObject.Find("SceneryLines").transform;
            var left = rig.Find("Weight_Left").GetComponent<OperaFlyLine>();
            var right = rig.Find("Weight_Right").GetComponent<OperaFlyLine>();
            Transform cloth = rig.Find("NightCloth_Left");
            float startY = cloth.localPosition.y;
            Vector3 stand = rig.TransformPoint(new Vector3(-.65f,.02f,-1.85f));
            Motor.Teleport(stand, rig.rotation);
            yield return WaitSeconds(.3f);
            yield return Pull(right);
            Assert.AreEqual(startY, cloth.localPosition.y, .001f);
            Assert.IsFalse(right.CanInteract);
            yield return Pull(left);
            Assert.Greater(cloth.localPosition.y, startY);
            Assert.IsTrue(left.CanInteract);
            yield return LoadAndSettle();
            rig = GameObject.Find("SceneryLines").transform;
            left = rig.Find("Weight_Left").GetComponent<OperaFlyLine>();
            right = rig.Find("Weight_Right").GetComponent<OperaFlyLine>();
            Motor.Teleport(stand, rig.rotation);
            yield return WaitSeconds(.3f);
            Assert.IsFalse(right.CanInteract);
            Assert.IsTrue(left.CanInteract);
            yield return Pull(left);
            Assert.IsFalse(left.CanInteract);
            foreach (var name in new[] {"NightCloth_Left","NightCloth_Right"})
            {
                var half = rig.Find(name);
                Assert.AreEqual(startY + half.localScale.y, half.localPosition.y, .005f);
            }
            Assert.AreEqual("Page_Curtain", CarrySystem.Find().ItemIn("WinchShelf"));
            Assert.AreEqual(0, PlatformSystem.Find().Platform("WinchCover").Motion.Target);
            yield return LeaveThrough("Socket_WL_N", "Room_XCORR");
        }

        [UnityTest]
        public IEnumerator RideFromTheStalls_StepOntoTheGallery_AndReturnToTheFoyer()
        {
            yield return Interval();
            var gallery = GameObject.Find("ChandelierGallery").transform;
            var lift = gallery.GetComponentInChildren<MovingPlatform>();
            var call = gallery.Find("StallsCall").GetComponent<OperaChandelierControl>();
            var pull = lift.transform.Find("RiderPull").GetComponent<OperaChandelierControl>();
            var upper = gallery.Find("GalleryCall").GetComponent<OperaChandelierControl>();
            Assert.AreEqual(1,lift.Motion.Target);
            Motor.Teleport(new Vector3(1.3f,.03f,8.6f),Quaternion.identity);
            yield return WaitSeconds(.25f);
            yield return LeaveThrough("Socket_FOY_N","Room_STALLS");
            yield return WalkTo(gallery.TransformPoint(new Vector3(-2.05f,0,-.25f)));
            yield return Use(call);
            yield return WaitUntil(() => !lift.IsMoving,8f);
            Assert.AreEqual(0,lift.Motion.Target);
            Assert.IsFalse(pull.CanInteract);
            yield return WalkTo(lift.transform.position,.15f);
            Assert.AreSame(lift,Motor.GroundSurface);
            Assert.IsFalse(GameProgress.Current.HasSeen(OperaChandelierControl.RiddenKey));
            yield return Use(pull);
            Assert.IsTrue(GameProgress.Current.HasSeen(OperaChandelierControl.RiddenKey));
            yield return WaitUntil(() => !lift.IsMoving,8f);
            Assert.AreSame(lift,Motor.GroundSurface);
            yield return WalkTo(gallery.TransformPoint(new Vector3(0,7.25f,2.9f)));
            Assert.AreEqual("GalleryWalk",Motor.GroundCollider.name);
            var fresco = gallery.Find("CeilingRose/DomeFresco");
            yield return AimAt(fresco.position);
            Vector3 eye = Camera.ViewCamera.transform.position;
            Assert.Greater(Vector3.Dot(-fresco.up,(eye-fresco.position).normalized), .6f);
            Assert.Less(Vector3.Distance(eye,fresco.position),3.2f);
            Assert.IsFalse(Physics.Linecast(eye,fresco.position,~0,QueryTriggerInteraction.Ignore));
            Assert.IsFalse(upper.CanInteract);
            // A rider who finds the footboard downstairs can call it without stepping into the shaft.
            lift.SetTarget(0);
            yield return WaitUntil(() => !lift.IsMoving,8f);
            yield return WalkTo(gallery.TransformPoint(new Vector3(0,7.25f,1.75f)),.16f);
            yield return Use(upper);
            yield return WaitUntil(() => !lift.IsMoving,8f);
            Assert.AreEqual(1,lift.Motion.Target);
            yield return WalkTo(lift.transform.position,.15f);
            yield return Use(pull);
            yield return WaitUntil(() => !lift.IsMoving,8f);
            Assert.AreEqual(0,lift.Motion.Target);
            Assert.Less(Motor.FeetPosition.y,.25f);
            yield return WalkTo(gallery.TransformPoint(new Vector3(-2.8f,0,-.65f)));
            yield return LeaveThrough("Socket_STALLS_S","Room_FOYER");
            var director = Object.FindAnyObjectByType<CheckpointDirector>();
            var snapshot = WorldSnapshot.Capture(Graph,MovableBody.All,director.Layout,SceneName,
                director.LayoutHash,"cp_intermission","MAIN",0f,default);
            snapshot.RecordPlatforms(PlatformSystem.Find().CaptureSaved());
            var saved = WorldSnapshot.FromJson(JsonUtility.ToJson(snapshot));
            saved.ValidateMechanics(director.Layout);
            Assert.AreEqual(0,saved.platforms.Single(p => p.id == lift.Id).stop);
        }

        [UnityTest]
        public IEnumerator ReturnTheMask_SevenBulbsLight_AndTheRightWingStillLeadsNorth()
        {
            yield return Interval();
            var nook = GameObject.Find("DressingRoom").transform;
            Motor.Teleport(nook.TransformPoint(new Vector3(1.94f,.03f,-1.05f)),Quaternion.identity);
            yield return WaitSeconds(.25f);
            yield return WalkTo(nook.TransformPoint(new Vector3(.06f,0,-.67f)),.17f);
            yield return WalkTo(nook.TransformPoint(new Vector3(0,0,.21f)),.14f);
            var tray = nook.GetComponentInChildren<OperaDressingMask>();
            Transform stand = nook.Find("MaskOnBust");
            Transform mask = nook.Find("SM_C7_Item_Mask");
            var bulbs = nook.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("Vanity_Bulb_")).ToArray();
            Material off = bulbs[0].sharedMaterial;
            Assert.AreEqual(13,bulbs.Length);
            Assert.IsTrue(bulbs.All(b => b.sharedMaterial == off));
            yield return Use(tray);
            yield return WaitSeconds(1f);
            int first = bulbs.Count(b => b.sharedMaterial != off);
            Assert.That(first,Is.InRange(1,6));
            yield return WaitSeconds(.75f);
            Assert.Less(Vector3.Distance(mask.position,stand.position),.005f);
            Assert.AreEqual(7,bulbs.Count(b => b.sharedMaterial != off));
            Assert.IsFalse(tray.CanInteract);
            yield return WalkTo(nook.TransformPoint(new Vector3(0,0,-.68f)),.17f);
            yield return WalkTo(nook.TransformPoint(new Vector3(1.94f,0,-.68f)),.2f);
            yield return LeaveThrough("Socket_WR_N","Room_XCORR");
            NullSpace.Core.GameProgress.Reload();
            yield return LoadAndSettle();
            nook = GameObject.Find("DressingRoom").transform;
            Assert.IsFalse(nook.GetComponentInChildren<OperaDressingMask>().CanInteract);
            Assert.Less(Vector3.Distance(nook.Find("SM_C7_Item_Mask").position,nook.Find("MaskOnBust").position),.005f);
            var lights = nook.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("Vanity_Bulb_") && r.sharedMaterial.name == "M_C7R_ChandelierFlame");
            CollectionAssert.AreEquivalent(new[]{"Vanity_Bulb_04","Vanity_Bulb_05","Vanity_Bulb_09","Vanity_Bulb_10",
                "Vanity_Bulb_11","Vanity_Bulb_12","Vanity_Bulb_13"}, lights.Select(r => r.name));
        }

        IEnumerator Use<T>(T handle) where T : MonoBehaviour, NullSpace.Core.IInteractable
        {
            yield return AimAt(handle.transform.position);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.AreSame(handle,interaction.CurrentTarget,handle.name);
            yield return Tap(m_Keyboard.eKey);
        }


        IEnumerator LeaveThrough(string socket, string destination)
        {
            var door = Graph.FrameOf(socket);
            yield return WalkTo(door.Center - door.Normal * 1.1f);
            yield return WalkThrough(door.Center + door.Normal * 1.5f, Traversal.TraversalCount + 1);
            Assert.AreEqual(destination, RoomName);
        }

        IEnumerator Pull(OperaFlyLine line)
        {
            yield return AimAt(line.transform.position);
            var interaction = Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.AreSame(line, interaction.CurrentTarget);
            yield return Tap(m_Keyboard.eKey);
            yield return WaitSeconds(.6f);
        }
    }
}
