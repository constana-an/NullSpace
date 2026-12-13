#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Tests.PlayMode
{
    public class C8P0bSetup : IPrebuildSetup
    {
        public void Setup()
        {
            var list = EditorBuildSettings.scenes.Select(s => (s.path, s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor", true);
            var generate = builder.GetMethod("GenerateDouble");
            int count = 0;
            for (int i=0; i<2; i++)
            {
                generate.Invoke(null, null);
                var scene = EditorSceneManager.OpenScene(C8P0bPlayTests.Path, OpenSceneMode.Additive);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    Assert.AreEqual(2, roots.Length);
                    int total = roots.Sum(r => r.GetComponentsInChildren<Transform>(true).Length);
                    if (i == 1) Assert.AreEqual(count, total);
                    count = total;
                    Debug.Log($"[C8 P0b build] pass={i+1} roots={roots.Length} objects={count}");
                }
                finally { EditorSceneManager.CloseScene(scene, true); }
                CollectionAssert.AreEqual(list, EditorBuildSettings.scenes.Select(s => (s.path, s.enabled)).ToArray());
            }
        }
    }

    [PrebuildSetup(typeof(C8P0bSetup))]
    public class C8P0bPlayTests : InputTestFixture
    {
        public const string Path = "Assets/_Project/Scenes/C8_P0b.unity";
        Keyboard keys;
        Mouse mouse;
        Gamepad pad;
        C8Courtyard court;
        C8Window A => court.window;
        C8Window B => court.secondWindow;
        PlayerMotor M => A.input.Motor;
        IInteractable Target => A.input.Interaction.CurrentTarget;
        C8ReturnPanel bank, topA, topB;

        public override void Setup()
        {
            base.Setup();
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            pad = InputSystem.AddDevice<Gamepad>();
        }

        IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Path, new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForSeconds(.2f);
            court = Object.FindAnyObjectByType<C8Courtyard>();
            Assert.AreEqual(1,Object.FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(2,Object.FindObjectsByType<C8Window>(FindObjectsSortMode.None).Length);
            var panels = Object.FindObjectsByType<C8ReturnPanel>(FindObjectsSortMode.None);
            Assert.AreEqual(3,panels.Length);
            bank = panels.Single(p => p.transform.position.y < 2);
            topA = panels.Single(p => p != bank && p.window == A);
            topB = panels.Single(p => p.window == B);
            Assert.AreEqual(1.4f, Vector3.Distance(topA.transform.position,topB.transform.position),.001f);
            Assert.AreSame(A,Target);
            Assert.AreSame(A.input,B.input);
            Assert.AreSame(A.bridge.source,B.bridge.source);
            Assert.AreSame(A.stairs.source,B.stairs.source);
            Assert.AreNotSame(A.bridge.preview,B.bridge.preview);
            Assert.AreNotSame(A.stairs.outline,B.stairs.outline);
            Assert.IsTrue(A.input.DisableDebugMovement);
            Assert.AreSame(LevelInfo.Find(),A.input.Level);
            Assert.IsFalse(A.input.Level.InSequence);
            foreach (PlayerVerb verb in System.Enum.GetValues(typeof(PlayerVerb)))
                Assert.IsFalse(LevelInfo.IsAllowed(A.input.Level,verb));
            foreach (var p in panels)
            {
                Assert.IsFalse(p.GetComponent<BoxCollider>().isTrigger);
                Assert.IsFalse(p.CanInteract);
            }
        }

        IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        IEnumerator Face(float yaw, float pitch=0)
        {
            A.input.PlayerCamera.AddLookDegrees(new Vector2(Mathf.DeltaAngle(M.transform.eulerAngles.y,yaw),0));
            A.input.PlayerCamera.SetPitch(pitch);
            yield return null;
            yield return null;
        }

        IEnumerator Walk(float coordinate, bool alongZ=false)
        {
            float Position() => alongZ ? M.FeetPosition.z : M.FeetPosition.x;
            float sign = Mathf.Sign(coordinate - Position());
            yield return Face(alongZ ? (sign > 0 ? 0 : 180) : sign*90);
            Press(keys.wKey);
            float end = Time.time + 7;
            while (sign*(coordinate-Position()) > .19f && Time.time < end) yield return null;
            Release(keys.wKey);
            yield return new WaitForSeconds(.25f);
            Assert.That(Position(),Is.EqualTo(coordinate).Within(.2f),M.FeetPosition.ToString());
            Assert.IsTrue(M.IsGrounded);
        }

        void Shot(string id, Camera view=null) =>
            C8P0aPlayTests.Shot(view ? view : A.input.PlayerCamera.ViewCamera,id,"Logs/C8P0b");

        IEnumerator Cross()
        {
            yield return Load();
            yield return Face(80,-14);
            Shot("exit-from-near");
            yield return Face(180);
            Shot("window-a");
            yield return Tap(keys.eKey);
            yield return Tap(keys.aKey);
            yield return Tap(mouse.leftButton);
            Assert.AreEqual(Piece.Bridge,A.Current);
            yield return Walk(14);
            Assert.AreSame(court.farBank,M.GroundCollider);
            Assert.IsFalse(court.Reached);
            yield return Face(0);
            Assert.AreSame(bank,Target);
            Shot("bank");
        }

        IEnumerator BorrowB(bool bridge=false)
        {
            yield return Walk(-1.88f,true);
            yield return Face(212);
            Assert.AreSame(B,Target);
            Shot("window-b");
            yield return Tap(keys.eKey);
            Assert.IsTrue(B.Framing);
            Assert.IsFalse(A.Framing);
            Assert.IsTrue(B.overview.enabled);
            if (bridge) yield return Tap(keys.dKey);
            Shot(bridge ? "preview-bridge" : "preview-stairs",B.overview);
            yield return Tap(keys.rKey);
            Assert.AreEqual(bridge ? Piece.Bridge : Piece.Stairs,B.Current);
            yield return Walk(0,true);
        }

        IEnumerator Climb()
        {
            yield return Walk(20.7f);
            Assert.AreEqual("Platform",M.GroundCollider.name);
            Assert.IsFalse(court.Reached);
            Debug.Log($"[C8 P0b] platform={M.FeetPosition:F3} A={A.Current} B={B.Current}");
            yield return Walk(1.8f,true);
            yield return Face(90,14);
            Shot("panels");
            Assert.AreSame(topA,Target);
        }

        IEnumerator Finish()
        {
            yield return Walk(2.4f,true);
            yield return Face(-90);
            Shot("open");
            yield return Walk(11.2f);
            Assert.AreSame(court.gallery,M.GroundCollider);
            Assert.IsTrue(court.Reached);
            Debug.Log($"[C8 P0b] exit={M.FeetPosition:F3} A={A.Current} B={B.Current}");
        }

        [UnityTest]
        public IEnumerator MainSolution_ReturnFromPlatform()
        {
            int start = Time.frameCount;
            double clock = Time.realtimeSinceStartupAsDouble;
            yield return Cross();
            yield return BorrowB();
            Assert.AreEqual(Piece.Bridge,A.Current);
            yield return Climb();
            yield return Face(-90);
            Shot("blocked");
            yield return Face(90,14);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,A.Current);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.IsFalse(Physics.CheckSphere(new(12,4.5f,2.4f),.05f));
            Assert.IsFalse(Physics.CheckSphere(new(8,-.1f,0),.05f));
            yield return Finish();
            double seconds = Time.realtimeSinceStartupAsDouble - clock;
            int frames = Time.frameCount - start;
            Debug.Log($"[C8 route clock] frames={frames} elapsed={seconds:F3}s batchFPS={frames/seconds:F1} captureHz={Time.captureFramerate}");
        }

        [UnityTest]
        public IEnumerator EarlyReturnFromBank()
        {
            yield return Cross();
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,A.Current);
            yield return BorrowB();
            yield return Climb();
            yield return Finish();
        }

        [UnityTest]
        public IEnumerator WrongBridgeDeadEndReplaceThenReborrowBothAndWalkBack()
        {
            yield return Cross();
            yield return BorrowB(true);
            Assert.AreNotSame(A.Active,B.Active);
            var roof = B.Active.transform.Find("Collision/Roof").GetComponent<BoxCollider>();
            var platform = court.transform.Find("Collision/Platform").GetComponent<BoxCollider>();
            Assert.IsTrue(Physics.ComputePenetration(roof,roof.transform.position,roof.transform.rotation,
                platform,platform.transform.position,platform.transform.rotation,out _,out float depth));
            Assert.AreEqual(.12f,depth,.001f);
            yield return Walk(28);
            Assert.Less(M.FeetPosition.y,.05f);
            yield return Walk(14);
            yield return BorrowB();
            yield return Climb();
            yield return Tap(keys.eKey);
            yield return Walk(.4f,true);
            yield return Face(90,14);
            Assert.AreSame(topB,Target);
            yield return Tap(pad.buttonWest);
            Assert.AreEqual(Piece.None,B.Current);
            Assert.IsFalse(court.Reached);
            yield return Tap(pad.buttonWest);
            Assert.AreEqual(Piece.Stairs,B.Current);
            yield return Walk(0,true);
            yield return Walk(14);
            yield return Face(0);
            Assert.AreSame(bank,Target);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Bridge,A.Current);
            yield return Walk(-1);
            Assert.AreSame(court.nearBank,M.GroundCollider);
            Assert.AreEqual(Piece.Stairs,B.Current);
        }

        [UnityTest]
        public IEnumerator FarWindowFrameClearsStairFootAndSourceMarks()
        {
            yield return Cross();
            yield return Walk(-1.72f,true);
            yield return Face(212);
            Assert.AreSame(B,Target);
            var eye = B.input.PlayerCamera.ViewCamera;
            var frame = court.transform.Find("Lattice_B").GetComponentsInChildren<Renderer>();
            var stairs = B.stairs.source.transform.Find("Geometry");
            var marks = B.bridge.source.GetComponentsInChildren<Renderer>().Where(r => r.name == "Notch").ToArray();
            Assert.AreEqual(2,marks.Length);
            foreach (var detail in new[]{stairs.Find("Tread_1"),stairs.Find("Chip"),marks[0].transform,marks[1].transform})
            {
                var point = eye.WorldToViewportPoint(detail.position);
                Assert.Greater(point.z,0);
                Assert.That(point.x,Is.InRange(0f,1f));
                Assert.That(point.y,Is.InRange(0f,1f));
                var sight = new Ray(eye.transform.position,detail.position-eye.transform.position);
                foreach (var bar in frame)
                    Assert.IsFalse(bar.bounds.IntersectRay(sight),$"{bar.name} hides {detail.name}");
            }
            Shot("window-b-marks");
        }

        [UnityTest]
        public IEnumerator UpperPanelRefusesStairSupportUntilPlayerStepsOntoStone()
        {
            yield return Cross();
            yield return BorrowB();
            var bridge = A.Active;
            var stairs = B.Active;
            // The upper B panel is already within reach from the final tread.
            yield return Walk(19.65f);
            yield return Face(80,10);
            Assert.AreSame(topB,Target);
            Assert.IsTrue(M.GroundCollider.transform.IsChildOf(stairs.transform));
            yield return Tap(keys.eKey);
            Assert.AreEqual("c8.support",B.ErrorKey);
            Assert.AreSame(stairs,B.Active);
            Assert.AreEqual(Piece.Stairs,B.LastBorrowed);
            Assert.IsTrue(M.IsGrounded && M.GroundCollider.transform.IsChildOf(stairs.transform));
            Assert.AreSame(bridge,A.Active);

            yield return Walk(20.7f);
            yield return Face(72,14);
            Assert.AreEqual("Platform",M.GroundCollider.name);
            Assert.AreSame(topB,Target);
            yield return Tap(keys.eKey);
            Assert.IsNull(B.ErrorKey);
            Assert.AreEqual(Piece.None,B.Current);
            Assert.IsFalse(stairs.activeInHierarchy);
            yield return Tap(keys.eKey);
            Assert.AreSame(stairs,B.Active);
            Assert.AreEqual(Piece.Stairs,B.LastBorrowed);
            Assert.AreSame(bridge,A.Active);
            Assert.AreEqual(Piece.Bridge,A.LastBorrowed);
            yield return Walk(14);
            Assert.AreSame(court.farBank,M.GroundCollider);
        }

        [UnityTest]
        public IEnumerator BothStairsAfterWalkingBackThenRestoreBridgeAndFinish()
        {
            yield return Cross();
            yield return BorrowB();
            var farStairs = B.Active;
            yield return Walk(-1);
            yield return Face(180);
            Assert.AreSame(A,Target);
            yield return Tap(keys.eKey);
            yield return Tap(mouse.leftButton);
            Assert.AreEqual(Piece.Stairs,A.Current);
            Assert.AreNotSame(A.Active,farStairs);
            Assert.AreSame(farStairs,B.Active);
            yield return Walk(4.65f);
            Assert.IsTrue(M.GroundCollider.transform.IsChildOf(A.Active.transform));
            yield return Walk(-1);
            yield return Face(180);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Bridge,A.Selection);
            yield return Tap(mouse.rightButton);
            Assert.AreEqual(Piece.Stairs,A.Current);
            Assert.AreEqual(Piece.Stairs,A.LastBorrowed);
            Assert.IsTrue(farStairs.activeInHierarchy);
            yield return Tap(keys.eKey);
            yield return Tap(mouse.leftButton);
            Assert.AreEqual(Piece.Bridge,A.Current);
            Assert.AreSame(farStairs,B.Active);
            Assert.AreEqual(Piece.Stairs,B.LastBorrowed);
            yield return Climb();
            yield return Tap(keys.eKey);
            yield return Finish();
        }

        [UnityTest]
        public IEnumerator OccupancyAndEmptyHistoryMatrix()
        {
            // Direct calls include states that cannot be set up from the far bank (e.g. two stairs).
            var states = new[] { Piece.None, Piece.Stairs, Piece.Bridge };
            void SetState(C8Window w, Piece current, Piece history)
            {
                if (history == Piece.None) return;
                Assert.IsTrue(w.TryCommit(history));
                if (current == Piece.None) Assert.IsTrue(w.TryCommit(Piece.None));
            }
            void Toggle(C8ReturnPanel panel, C8Window other)
            {
                var w = panel.window;
                var history = w.LastBorrowed;
                var initial = w.Current;
                var untouched = other.Active;
                var record = other.LastBorrowed;
                Assert.AreEqual(history != Piece.None,panel.CanInteract);
                panel.Interact();
                Assert.AreEqual(initial == Piece.None ? history : Piece.None,w.Current);
                Assert.AreEqual(history,w.LastBorrowed);
                Assert.AreSame(untouched,other.Active);
                if (untouched) Assert.IsTrue(untouched.activeInHierarchy);
                panel.Interact();
                Assert.AreEqual(initial,w.Current);
                Assert.AreEqual(record,other.LastBorrowed);
                Assert.AreSame(untouched,other.Active);
            }

            int cases=0;
            foreach (var a in states)
            foreach (var b in states)
            foreach (var lastA in a == Piece.None ? states : new[]{a})
            foreach (var lastB in b == Piece.None ? states : new[]{b})
            {
                yield return Load();
                SetState(A,a,lastA);
                SetState(B,b,lastB);
                Toggle(bank,B);
                Toggle(topA,B);
                Toggle(topB,A);
                Assert.AreEqual(a,A.Current);
                Assert.AreEqual(b,B.Current);
                Assert.AreEqual(lastA,A.LastBorrowed);
                Assert.AreEqual(lastB,B.LastBorrowed);
                cases++;
            }
            Assert.AreEqual(25,cases);
        }

        [UnityTest]
        public IEnumerator RemoteInputOcclusionCancellationAndFocus()
        {
            yield return Load();
            M.Teleport(new Vector3(14,.01f,0),Quaternion.identity);
            yield return new WaitForSeconds(.15f);
            Assert.IsNull(Target);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,A.LastBorrowed);
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new(14,1.5f,.65f);
            wall.transform.localScale = new(1,2,.1f);
            Physics.SyncTransforms();
            yield return Tap(keys.eKey);
            Assert.IsNull(Target);
            Assert.AreEqual(Piece.Bridge,A.Current);
            Object.Destroy(wall);
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            var rear = Object.Instantiate(topB,bank.transform.position + Vector3.forward*.6f,Quaternion.identity);
            yield return null;
            Press(pad.buttonWest);
            Press(pad.rightShoulder);
            yield return new WaitForSeconds(.35f);
            Assert.AreSame(bank,Target);
            Assert.AreEqual(Piece.None,A.Current);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Release(pad.buttonWest);
            Release(pad.rightShoulder);
            yield return null;
            Object.Destroy(rear.gameObject);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Bridge,A.Current);
            yield return Walk(-1.88f,true);
            Press(keys.eKey);
            Press(keys.rKey);
            yield return new WaitForSeconds(.25f);
            Assert.IsTrue(B.Framing);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.IsTrue(B.bridge.preview.activeSelf);
            Assert.IsFalse(A.bridge.preview.activeSelf);
            Assert.IsTrue(A.Active.activeInHierarchy);
            Assert.IsFalse(bank.CanInteract);
            Release(keys.eKey);
            Release(keys.rKey);
            yield return null;
            yield return Tap(mouse.rightButton);
            yield return Tap(keys.eKey);
            Assert.IsTrue(B.Framing);
            GamePause.Pause();
            Assert.IsFalse(B.Framing);
            GamePause.Resume();
            yield return null;
            yield return Tap(keys.eKey);
            Assert.IsTrue(B.Framing);
            B.input.NotifyFocusChanged(false);
            yield return null;
            Assert.IsFalse(B.Framing);
            Assert.IsTrue(A.input.PlayerCamera.ViewCamera.enabled);
            Assert.IsFalse(B.overview.enabled);
            B.input.NotifyFocusChanged(true);
            yield return null;
            Assert.AreEqual(Piece.Stairs,B.LastBorrowed);
            Assert.AreEqual(Piece.Bridge,A.Current);
        }

        [UnityTest]
        public IEnumerator ActualSupportsSeamsAndFixedEdges()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            foreach (float x in new[]{.08f,6,12.92f,13.1f,16,18,19.7f,19.92f})
            {
                float y = Mathf.Clamp((x-15)*3.6f/(4.8f-4.8f/18),0,3.6f);
                M.Teleport(new(x,y+.2f,0),Quaternion.identity);
                yield return new WaitForSeconds(.4f);
                Assert.IsTrue(M.IsGrounded);
                var w = x < 15 ? A : B;
                var other = w == A ? B : A;
                var original = w.Current;
                var kept = other.Active;
                bool borrowed = x < 13 || (x >= 15 && x < 19.8f);
                Assert.AreEqual(borrowed,M.GroundCollider.transform.IsChildOf(w.Active.transform),$"x={x} {M.GroundCollider}");
                if (borrowed)
                {
                    Assert.IsFalse(w.TryCommit(Piece.None));
                    Assert.AreEqual("c8.support",w.ErrorKey);
                    Assert.IsFalse(w.TryCommit(w == A ? Piece.Stairs : Piece.Bridge));
                    Assert.AreEqual("c8.support",w.ErrorKey);
                    Assert.AreEqual(original,w.LastBorrowed);
                    Assert.AreEqual(original,w.Current);
                }
                else
                {
                    Assert.IsTrue(w.TryCommit(Piece.None));
                    Assert.IsTrue(w.TryCommit(original));
                }
                Assert.AreSame(kept,other.Active);
            }
            M.Teleport(new(12,3.61f,2.4f),Quaternion.identity);
            Assert.IsTrue(A.TryCommit(Piece.None));
            yield return new WaitForSeconds(.1f);
            topA.Interact();
            Assert.AreEqual("c8.blocked",A.ErrorKey);
            Assert.AreEqual(Piece.None,A.Current);
            Assert.AreEqual(Piece.Bridge,A.LastBorrowed);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.IsFalse(court.Reached);
        }

        [UnityTest]
        public IEnumerator RemoteOverlapIsAtomicAndSurfaceContactAllowed()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Stairs));
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            topB.Interact();
            B.landing.position = Vector3.forward*1.59f;
            topB.Interact();
            Assert.AreEqual("c8.overlap",B.ErrorKey);
            Assert.AreEqual(Piece.None,B.Current);
            Assert.AreEqual(Piece.Stairs,B.LastBorrowed);
            B.landing.position = Vector3.forward*1.6f;
            topB.Interact();
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.IsFalse(B.TryCommit(Piece.Bridge));
            Assert.AreEqual("c8.overlap",B.ErrorKey);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.AreEqual(Piece.Stairs,B.LastBorrowed);
            Assert.IsTrue(A.Active.activeInHierarchy);
            Assert.IsTrue(B.Active.activeInHierarchy);
            Assert.AreEqual(Piece.Stairs,A.Current);
        }

        [UnityTest]
        public IEnumerator FallOnEitherSideRetainsBothRecords()
        {
            yield return Cross();
            yield return BorrowB();
            M.Teleport(new(8,-.7f,2),Quaternion.identity);
            yield return new WaitForSeconds(.25f);
            Assert.AreSame(court.farBank,M.GroundCollider);
            yield return Walk(-1);
            M.Teleport(new(8,-.7f,2),Quaternion.identity);
            yield return new WaitForSeconds(.25f);
            Assert.AreSame(court.nearBank,M.GroundCollider);
            Assert.AreEqual(Piece.Bridge,A.Current);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.IsFalse(court.Reached);
        }

        [UnityTest]
        public IEnumerator NoBridgeJumpSweep()
        {
            yield return Load();
            C8P0aPlayTests.Sweep(A);
        }

        [UnityTest]
        public IEnumerator BridgeStaysFromStartThroughGalleryJumpAttempts()
        {
            yield return Cross();
            yield return BorrowB();
            yield return Climb();
            yield return Walk(2.4f,true);
            yield return Face(-90);
            Press(keys.wKey);
            yield return new WaitForSeconds(2.5f);
            yield return Tap(keys.spaceKey);
            yield return new WaitForSeconds(1);
            Release(keys.wKey);
            Assert.IsFalse(court.Reached);
            Assert.That(M.FeetPosition.x,Is.InRange(12.9f,13.1f));
            Assert.AreEqual(Piece.Bridge,A.Current);
            foreach (int hz in new[]{30,60,120})
            {
                float stop=100;
                foreach (float z in new[]{1.96f,2.4f,2.84f})
                foreach (float side in new[]{-.25f,0,.25f})
                {
                    M.Teleport(new(20.6f,3.61f,z),Quaternion.identity);
                    M.MoveInput = new(-1,side);
                    for (int i=0;i<4*hz;i++)
                    {
                        if (M.IsGrounded && M.FeetPosition.x < 16) M.RequestJump();
                        C8P0aPlayTests.Step(M,hz);
                        stop = Mathf.Min(stop,M.FeetPosition.x);
                        Assert.Less(M.FeetPosition.y,4.6f);
                    }
                }
                Assert.Greater(stop,12.8f);
                Debug.Log($"[C8 blocked] Hz={hz} minX={stop:F3}");
            }
        }

        [UnityTest]
        public IEnumerator PlatformSideJumpsCannotLandOnRoofOrBehindEave()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            foreach (int hz in new[]{30,60,120})
            foreach (float z in new[]{-.6f,0,.8f,1.1f,2.4f,2.85f})
            foreach (float side in new[]{-.45f,0,.45f})
            {
                M.Teleport(new(21,3.61f,z),Quaternion.identity);
                M.MoveInput = new(-1,0);
                bool launched = false;
                for (int i=0;i<3*hz;i++)
                {
                    if (M.FeetPosition.y < -.5f) break;
                    if (!launched && M.IsGrounded && M.FeetPosition.x < 20.4f)
                    {
                        M.RequestJump();
                        M.MoveInput = new(-1,side);
                        launched = true;
                    }
                    C8P0aPlayTests.Step(M,hz);
                    if (!M.IsGrounded) continue;
                    Assert.AreNotEqual("Roof",M.GroundCollider.name);
                    Assert.AreNotEqual("Eave",M.GroundCollider.name);
                    if (M.FeetPosition.y > 3) Assert.Greater(M.FeetPosition.x,12.6f);
                }
                Assert.IsTrue(launched);
            }
        }

        [UnityTest]
        public IEnumerator DoubleBridgeRailingAndPlatformJumps()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(B.TryCommit(Piece.Bridge));
            foreach (int hz in new[]{30,60,120})
            {
                float highest=0;
                foreach (float side in new[]{-1f,1f})
                foreach (float x in new[]{.25f,2.75f,5.25f,12.75f,14,15.25f,17.75f,19.8f,20.25f,22,27.75f})
                {
                    M.Teleport(new(x,.01f,0),Quaternion.identity);
                    M.MoveInput = new(.2f,side);
                    for (int i=0;i<3*hz;i++)
                    {
                        C8P0aPlayTests.Step(M,hz);
                        if (M.FeetPosition.y < -.5f) break;
                        if (!M.IsGrounded) continue;
                        highest = Mathf.Max(highest,M.FeetPosition.y);
                        M.RequestJump();
                    }
                }
                Debug.Log($"[C8 double bridge] Hz={hz} maxGroundY={highest:F3}");
                Assert.Less(highest,.1f);
            }
        }
    }
}
#endif
