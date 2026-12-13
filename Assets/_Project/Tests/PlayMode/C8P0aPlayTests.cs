#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Tests.PlayMode
{
    public class C8P0aSetup : IPrebuildSetup
    {
        public void Setup()
        {
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor", true);
            var generate = builder.GetMethod("Generate");
            generate.Invoke(null, null);
            generate.Invoke(null, null); // A second build must replace the previous scene, including when open.
        }
    }

    [PrebuildSetup(typeof(C8P0aSetup))]
    public class C8P0aPlayTests : InputTestFixture
    {
        const string Path = "Assets/_Project/Scenes/C8_P0a.unity";
        Keyboard keys;
        Mouse mouse;
        Gamepad pad;
        C8Courtyard court;
        C8Window W => court.window;
        PlayerMotor M => W.input.Motor;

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
            Assert.AreEqual(1, Object.FindObjectsByType<C8Window>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None).Length);
            Assert.AreSame(court.nearBank, M.GroundCollider);
            Assert.AreSame(W, W.input.Interaction.CurrentTarget);
        }

        IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        // Face the window throughout: local left is +X. Stop with room for ground deceleration.
        IEnumerator Walk(float x)
        {
            float sign = Mathf.Sign(x - M.FeetPosition.x);
            var key = sign > 0 ? keys.aKey : keys.dKey;
            Press(key);
            float end = Time.time + 7;
            while (sign * (x - M.FeetPosition.x) > .19f && Time.time < end) yield return null;
            Release(key);
            yield return new WaitForSeconds(.22f);
            Assert.That(M.FeetPosition.x, Is.EqualTo(x).Within(.2f), M.FeetPosition.ToString());
            Assert.IsTrue(M.IsGrounded);
        }

        internal static void Shot(Camera camera, string id, string folder = "Logs/C8P0a")
        {
            if (System.Environment.GetEnvironmentVariable("C8_SHOTS") != "1") return;
            Directory.CreateDirectory(folder);
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(960,540,24);
            var image = new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0,0,960,540),0,0);
                image.Apply();
                File.WriteAllBytes(System.IO.Path.Combine(folder, id + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }

        [UnityTest]
        public IEnumerator BorrowClimbCancelReplaceCrossReturnAndBorrowAgain()
        {
            yield return Load();
            var eye = W.input.PlayerCamera;
            Shot(eye.ViewCamera,"window");
            yield return Tap(keys.eKey);
            Assert.IsTrue(W.Framing);
            Shot(W.overview,"preview-stairs");
            Assert.AreEqual(0, W.stairs.preview.GetComponentsInChildren<Collider>(true).Length);
            Assert.IsFalse(Physics.CheckSphere(new Vector3(2,1.4f,0),.15f));
            yield return Tap(mouse.leftButton);
            Assert.AreEqual(Piece.Stairs,W.Current);
            yield return Walk(4.65f);
            Assert.That(M.FeetPosition.y,Is.EqualTo(3.6f).Within(.08f));
            Debug.Log($"[C8 route] top={M.FeetPosition:F3}");
            yield return Walk(-1);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Bridge,W.Selection);
            Shot(W.overview,"preview-bridge");
            Assert.IsTrue(Physics.CheckSphere(new Vector3(2,1.4f,0),.15f));
            Assert.IsFalse(Physics.CheckSphere(new Vector3(8,-.1f,0),.05f));
            yield return Tap(mouse.rightButton);
            Assert.AreEqual(Piece.Stairs,W.Current);
            Assert.AreEqual(Piece.Stairs,W.LastBorrowed);
            yield return Walk(2);
            Assert.Greater(M.FeetPosition.y,1.35f);
            yield return Walk(-1);
            yield return Tap(keys.eKey);
            yield return Tap(keys.rKey);
            Assert.AreEqual(Piece.Bridge,W.Current);
            Assert.IsFalse(Physics.CheckSphere(new Vector3(2,1.4f,0),.15f));
            Assert.IsTrue(Physics.CheckSphere(new Vector3(12,4.5f,2.4f),.05f));
            eye.AddLookDegrees(new Vector2(-90,0));
            yield return null;
            Shot(eye.ViewCamera,"crossing");
            eye.AddLookDegrees(new Vector2(90,0));
            yield return Walk(14.5f);
            Assert.IsTrue(court.Reached);
            Assert.AreSame(court.farBank,M.GroundCollider);
            Assert.IsTrue(W.bridge.source.activeInHierarchy);
            Debug.Log($"[C8 route] far={M.FeetPosition:F3}");
            eye.AddLookDegrees(new Vector2(30,0));
            yield return null;
            Shot(eye.ViewCamera,"lookback");
            eye.AddLookDegrees(new Vector2(-30,0));
            yield return Walk(-1);
            yield return Tap(keys.eKey);
            yield return Tap(keys.dKey);
            Assert.AreEqual(Piece.None,W.Selection);
            yield return Tap(mouse.leftButton);
            Assert.AreEqual(Piece.None,W.Current);
            Assert.AreEqual(Piece.Bridge,W.LastBorrowed);
            Assert.IsFalse(Physics.CheckSphere(new Vector3(12,4.5f,2.4f),.05f));
            Assert.IsFalse(Physics.CheckSphere(new Vector3(8,-.1f,0),.05f));
            yield return Tap(keys.eKey);
            yield return Tap(keys.aKey);
            yield return Tap(mouse.leftButton);
            Assert.AreEqual(Piece.Bridge,W.Current);
        }

        [UnityTest]
        public IEnumerator RejectFootingIntrusionAndSameFrameResidue()
        {
            yield return Load();
            Assert.IsTrue(W.TryCommit(Piece.Bridge));
            M.Teleport(new Vector3(6,.01f,0),Quaternion.identity);
            yield return null;
            Assert.IsFalse(W.TryCommit(Piece.None));
            Assert.IsFalse(W.TryCommit(Piece.Stairs));
            Assert.AreEqual("c8.support",W.ErrorKey);
            Assert.IsTrue(M.GroundCollider.transform.IsChildOf(W.Active.transform));
            M.Teleport(new Vector3(2,1,0),Quaternion.identity);
            Assert.IsFalse(W.TryCommit(Piece.Stairs));
            Assert.AreEqual("c8.blocked",W.ErrorKey);
            Assert.AreEqual(Piece.Bridge,W.LastBorrowed);
            Assert.IsTrue(Physics.CheckSphere(new Vector3(8,-.1f,0),.05f));
            M.Teleport(new Vector3(-1,.02f,0),Quaternion.identity);
            Assert.IsTrue(W.TryCommit(Piece.Stairs));
            Assert.IsFalse(Physics.CheckSphere(new Vector3(8,-.1f,0),.05f));
            Assert.IsFalse(Physics.CheckSphere(new Vector3(12,4.5f,2.4f),.05f));
            M.Teleport(new Vector3(4.66f,3.61f,0),Quaternion.identity);
            yield return null;
            Assert.IsFalse(W.TryCommit(Piece.Bridge));
            Assert.AreEqual("c8.support",W.ErrorKey);
        }

        [UnityTest]
        public IEnumerator InputEdgesFocusPauseAndOcclusion()
        {
            yield return Load();
            var input = W.input;
            var info = LevelInfo.Find();
            Assert.AreSame(info,input.Level);
            Assert.IsFalse(info.InSequence);
            foreach (PlayerVerb verb in System.Enum.GetValues(typeof(PlayerVerb)))
                Assert.IsFalse(LevelInfo.IsAllowed(input.Level,verb));
            int scans = 0;
            input.ScanToggled += () => scans++;
            yield return Tap(keys.tabKey);
            yield return Tap(pad.selectButton);
            Assert.Zero(scans);
            yield return Tap(keys.gKey);
            Assert.AreEqual(Vector3.down,input.Gravity.Down);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(-1,1.6f,-.7f);
            wall.transform.localScale = new Vector3(2,2,.12f);
            Physics.SyncTransforms();
            yield return Tap(keys.eKey);
            Assert.IsFalse(W.Framing);
            Assert.IsNull(input.Interaction.CurrentTarget);
            Object.Destroy(wall);
            yield return null;
            Press(keys.eKey);
            Press(keys.rKey);
            Press(keys.spaceKey);
            yield return new WaitForSeconds(.25f);
            Assert.IsTrue(W.Framing);
            Assert.IsFalse(M.JumpBuffered);
            Assert.AreEqual(Piece.None,W.Current);
            Release(keys.rKey);
            Release(keys.spaceKey);
            Release(keys.eKey);
            yield return null;
            yield return Tap(mouse.rightButton);
            Assert.IsFalse(M.InStasis);
            yield return Tap(keys.eKey);
            Assert.IsTrue(W.Framing);
            GamePause.Pause();
            Assert.IsFalse(W.Framing);
            GamePause.Resume();
            yield return null;
            yield return Tap(keys.eKey);
            Assert.IsTrue(W.Framing);
            input.NotifyFocusChanged(false);
            yield return null;
            Assert.IsFalse(W.Framing);
            Assert.IsFalse(M.InStasis);
            input.NotifyFocusChanged(true);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GamepadHoldAndDoubleConfirm()
        {
            yield return Load();
            Press(pad.buttonWest);
            Press(pad.rightShoulder);
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(Piece.None,W.Current);
            Assert.IsTrue(W.Framing);
            Release(pad.buttonWest);
            Release(pad.rightShoulder);
            yield return null;
            Press(pad.dpad.right);
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(Piece.Bridge,W.Selection);
            Assert.AreEqual(Vector2.zero,M.MoveInput);
            Release(pad.dpad.right);
            yield return null;
            Press(pad.rightTrigger);
            Press(pad.rightShoulder);
            yield return new WaitForSeconds(.4f);
            Assert.IsFalse(W.Framing);
            Assert.AreEqual(Piece.Bridge,W.Current);
            Assert.AreEqual(PlayerInputController.GamepadScheme,W.input.ActiveScheme);
            Release(pad.rightTrigger);
            Release(pad.rightShoulder);
            yield return null;
            yield return Tap(pad.buttonWest);
            yield return Tap(pad.buttonEast);
            Assert.IsFalse(W.Framing);
            Assert.AreEqual(Piece.Bridge,W.Current);
        }

        [UnityTest]
        public IEnumerator NearestPanelAndForeignVolume()
        {
            yield return Load();
            // A duplicate target exists only for this test. It shares sources but owns its solids.
            var rear = Object.Instantiate(W, W.transform.position + Vector3.back*.55f, Quaternion.identity);
            rear.landing = Object.Instantiate(W.landing);
            rear.stairs = new C8Window.Option {source=W.stairs.source,solid=rear.landing.Find("Stairs").gameObject};
            rear.bridge = new C8Window.Option {source=W.bridge.source,solid=rear.landing.Find("Bridge").gameObject};
            Physics.SyncTransforms();
            yield return Tap(keys.eKey);
            Assert.IsTrue(W.Framing);
            Assert.IsFalse(rear.Framing);
            yield return Tap(keys.rKey);
            Assert.AreEqual(Piece.Stairs,W.Current);
            Assert.IsFalse(rear.TryCommit(Piece.Bridge));
            Assert.AreEqual("c8.overlap",rear.ErrorKey);
            Assert.AreEqual(Piece.None,rear.LastBorrowed);
            // Translate the parallel ramps so the long sides just touch.
            rear.landing.position = Vector3.forward*1.6f;
            Assert.IsTrue(rear.TryCommit(Piece.Stairs));
            Assert.IsTrue(rear.TryCommit(Piece.None));
            Assert.IsTrue(W.Active.activeInHierarchy);
            Assert.AreEqual(Piece.Stairs,W.Current);
        }

        [UnityTest]
        public IEnumerator WaterReturnsToLastSafeBank()
        {
            yield return Load();
            M.Teleport(new Vector3(8,-.7f,0),Quaternion.identity);
            yield return new WaitForSeconds(.2f);
            Assert.AreSame(court.nearBank,M.GroundCollider);
            Assert.IsFalse(court.Reached);
            M.Teleport(new Vector3(14,.02f,0),Quaternion.identity);
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(court.Reached);
            M.Teleport(new Vector3(1,-.7f,0),Quaternion.identity);
            yield return new WaitForSeconds(.2f);
            Assert.AreSame(court.farBank,M.GroundCollider);
        }

        // The same substeps as PlayerMotor.Update. No rendering or wall-clock FPS claims.
        internal static void Step(PlayerMotor M, int hz)
        {
            int n = Mathf.CeilToInt(60f/hz);
            for (int i=0;i<n;i++) M.Simulate(1f/(hz*n));
        }

        [UnityTest]
        public IEnumerator EmptyAndWrongStairJumpSweep()
        {
            yield return Load();
            Sweep(W);
        }

        internal static void Sweep(C8Window W)
        {
            var M = W.input.Motor;
            foreach (bool stairs in new[]{false,true})
            {
                if (stairs)
                {
                    W.input.Respawn.Respawn();
                    Assert.IsTrue(W.TryCommit(Piece.Stairs));
                }
                foreach (int hz in new[]{30,60,120})
                {
                    int count=0, jumps=0, expired=0;
                    float reach=0, upper=0, lastGround=0;
                    void Jumped() => jumps++;
                    M.Jumped += Jumped;
                    foreach (float side in new[]{0f,.43f,-.43f})
                    foreach (float turn in new[]{0f,.23f,-.23f})
                    for (int index=0;index<(stairs ? 21 : 4);index++)
                    {
                        // Last three cases jump after losing support. Keep requesting jumps on landing.
                        int regular = stairs ? 18 : 1;
                        M.Teleport(new Vector3(-2,.01f,side),Quaternion.Euler(0,90,0));
                        M.MoveInput = Vector2.up;
                        float target = stairs ? (index+.35f)*4.8f/18 : -.09f;
                        int before=jumps, air=0;
                        bool requested=false;
                        for (int t=0;t<5*hz;t++)
                        {
                            var feet = M.FeetPosition;
                            if (feet.y < -.5f) break;
                            if (!requested)
                            {
                                if (M.IsGrounded) air=0;
                                else if (feet.x > (stairs ? 4.6f : 0f)) air++;
                                if (index < regular ? feet.x >= target : air >= 1 + Mathf.FloorToInt((index-regular)*.04f*hz))
                                {
                                    requested=true;
                                    M.MoveInput=new Vector2(-turn,1);
                                    M.RequestJump();
                                }
                            }
                            else if (M.IsGrounded) M.RequestJump();
                            Step(M, hz);
                            feet = M.FeetPosition;
                            if (feet.y >= -.35f) reach=Mathf.Max(reach,feet.x);
                            if (feet.y >= 3.25f) upper=Mathf.Max(upper,feet.x);
                            if (M.IsGrounded)
                            {
                                lastGround=Mathf.Max(lastGround,feet.x);
                                Assert.Less(feet.x,stairs ? 5.2f : .4f,$"{hz} step={index} {M.GroundCollider.name}");
                            }
                        }
                        Assert.IsTrue(requested,$"{hz} step={index} {M.FeetPosition}");
                        if (jumps == before)
                        {
                            Assert.AreEqual(regular+2,index,$"Unexpected missing jump at {hz} Hz, step {index}");
                            expired++;
                        }
                        count++;
                    }
                    M.Jumped -= Jumped;
                    Debug.Log($"[C8 sweep] stairs={stairs} Hz={hz} trials={count} expired={expired} jumps={jumps} furthestGroundX={lastGround:F3} xAtY>=3.25={upper:F3} xAtY>=-0.35={reach:F3}");
                    Assert.GreaterOrEqual(jumps,count-expired);
                    Assert.Less(upper,10.6f);
                    Assert.Less(reach,13f);
                }
            }
        }

        [UnityTest]
        public IEnumerator RailCornersAndPlatformEdges()
        {
            yield return Load();
            Assert.IsTrue(W.TryCommit(Piece.Bridge));
            foreach (int hz in new[]{30,60,120})
            {
                float highest=0;
                foreach (float side in new[]{-1f,1f})
                foreach (float x in new[]{.25f,2.75f,5.25f,10.25f,12.75f})
                {
                    M.Teleport(new Vector3(x,.01f,0),Quaternion.identity);
                    M.MoveInput = new Vector2(.22f,side);
                    for (int i=0;i<hz*3;i++)
                    {
                        Step(M, hz);
                        if (M.FeetPosition.y < -.5f) break;
                        if (!M.IsGrounded) continue;
                        highest = Mathf.Max(highest,M.FeetPosition.y);
                        M.RequestJump();
                    }
                }
                Assert.Less(highest,.1f);
                M.Teleport(new Vector3(21,3.61f,2.4f),Quaternion.identity);
                M.MoveInput = Vector2.left;
                for (int i=0;i<4*hz;i++)
                {
                    Step(M, hz);
                    if (M.IsGrounded) M.RequestJump();
                    Assert.Greater(M.FeetPosition.x,12.5f);
                }
                Debug.Log($"[C8 edges] Hz={hz} railGroundY={highest:F3} eaveStop={M.FeetPosition:F3}");
                Assert.Less(M.FeetPosition.x,13.1f);
                Assert.IsTrue(W.TryCommit(Piece.None));
                for (int i=0;i<hz;i++) Step(M, hz);
                Assert.Less(M.FeetPosition.x,11.4f);
                W.input.Respawn.Respawn();
                Assert.IsTrue(W.TryCommit(Piece.Bridge));
            }
        }
    }
}
#endif
