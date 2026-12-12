using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class AudioFixesPlayTests : ObjectsRotationRobotFixture
    {
        protected override string SceneName => "Sandbox_Objects_01";
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
        readonly List<Object> m_Owned = new List<Object>();
        SO_SoundBank m_TestBank;
        object m_SavedBank, m_SavedLoaded;
        int[] m_SavedVariants;
        string[] m_SavedNames;
        UnityEngine.Random.State m_SavedRandom;

        static FieldInfo BankField(string name) => typeof(SoundBank).GetField(name, PrivateStatic);

        static T Field<T>(object owner, string name)
        {
            FieldInfo field = owner.GetType().GetField(name, PrivateInstance);
            Assert.IsNotNull(field, owner.GetType().Name + "." + name);
            return (T)field.GetValue(owner);
        }

        // Reflection stays at the existing private boundary; no runtime test hooks or InternalsVisibleTo needed.
        static object Call(object owner, string name, params object[] args)
        {
            MethodInfo method = owner.GetType().GetMethod(name, PrivateInstance);
            Assert.IsNotNull(method, owner.GetType().Name + "." + name);
            return method.Invoke(owner, args);
        }

        public override void Setup()
        {
            base.Setup();
            AudioBus.ResetDucks();
            m_SavedRandom = UnityEngine.Random.state;
            m_SavedBank = BankField("s_Bank").GetValue(null);
            m_SavedLoaded = BankField("s_Loaded").GetValue(null);
            m_SavedVariants = (int[])((int[])BankField("s_LastVariant").GetValue(null)).Clone();
            m_SavedNames = (string[])((string[])BankField("s_LastPickedName").GetValue(null)).Clone();
            m_TestBank = ScriptableObject.CreateInstance<SO_SoundBank>();
            _ = WorldFeedbackAudio.Instance; // Bootstrap runs once per Play session, not once per test.
        }

        void EmptyBank()
        {
            m_TestBank.entries.Clear();
            BankField("s_Bank").SetValue(null, m_TestBank);
            BankField("s_Loaded").SetValue(null, true);
        }

        AudioClip TestClip(string name = "AudioFixes_LongClip")
        {
            var clip = AudioClip.Create(name, 4 * 44100, 1, 44100, false);
            m_Owned.Add(clip);
            return clip;
        }

        public override void TearDown()
        {
            try
            {
                GamePause.Resume();
                Time.timeScale = 1f;
                // Stop persistent feedback before destroying its pooled sources. Keep the bootstrap service usable
                // for other fixtures: WorldFeedbackAudio has no static scene-load recreation handler.
                foreach (WorldFeedbackAudio world in Object.FindObjectsByType<WorldFeedbackAudio>(FindObjectsSortMode.None))
                    world.enabled = false;
                foreach (SoundPlayer player in Object.FindObjectsByType<SoundPlayer>(FindObjectsSortMode.None))
                    Object.DestroyImmediate(player.gameObject);
                foreach (AmbientDirector ambient in Object.FindObjectsByType<AmbientDirector>(FindObjectsSortMode.None))
                    Object.DestroyImmediate(ambient.gameObject);
                foreach (Object obj in m_Owned) if (obj != null) Object.DestroyImmediate(obj);
                m_Owned.Clear();
            }
            finally
            {
                BankField("s_Bank").SetValue(null, m_SavedBank);
                BankField("s_Loaded").SetValue(null, m_SavedLoaded);
                Array.Copy(m_SavedVariants, (int[])BankField("s_LastVariant").GetValue(null), m_SavedVariants.Length);
                Array.Copy(m_SavedNames, (string[])BankField("s_LastPickedName").GetValue(null), m_SavedNames.Length);
                if (m_TestBank != null) Object.DestroyImmediate(m_TestBank);
                UnityEngine.Random.state = m_SavedRandom;
                GameSettings.ResetToDefaults(includeComfort: false);
                AudioBus.ResetDucks();
                base.TearDown();
                WorldFeedbackAudio.Instance.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator OneShotPool_HasIndependentSlots_AndSecond3DPlayDoesNotMoveFirst()
        {
            yield return LoadAndSettle();
            EmptyBank();
            AudioClip clip = TestClip();
            SoundPlayer player = SoundPlayer.Instance;
            var slots = player.GetComponentsInChildren<AudioSource>().Where(s => s.name.StartsWith("OneShot_")).ToArray();
            Assert.AreEqual(SoundPlayer.PoolSize, slots.Length);
            Assert.AreEqual(SoundPlayer.PoolSize, slots.Select(s => s.transform).Distinct().Count());
            for (int i = 0; i < SoundPlayer.PoolSize; i++)
                Assert.IsNotNull(player.transform.Find("OneShot_" + i));
            Assert.IsTrue(slots.All(s => s.transform.parent == player.transform));
            Vector3 p1 = new Vector3(2f, 3f, 4f), p2 = new Vector3(-7f, 5f, 9f);
            AudioSource first = SoundPlayer.PlayAt(SoundId.BoxContact, p1, 1f, 1f, AudioBusId.Sfx, () => clip);
            Assert.IsNotNull(first);
            CollectionAssert.Contains(slots, first);
            Assert.AreEqual(p1, first.transform.position);
            if (!first.isPlaying)
            {
                TestContext.WriteLine("Native audio inactive: independent slot structure checked; concurrent-play position assertion skipped.");
                yield break;
            }
            AudioSource second = SoundPlayer.PlayAt(SoundId.BoxLand, p2, 1f, 1f, AudioBusId.Sfx, () => clip);
            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second);
            Assert.AreNotSame(first.transform, second.transform);
            Assert.AreEqual(p1, first.transform.position);
            Assert.AreEqual(p2, second.transform.position);
            SoundPlayer.Play2D(SoundId.UiTick, 1f, 1f, AudioBusId.Ui, () => clip);
            Assert.AreEqual(p1, first.transform.position, "2D playback must not move existing 3D slots either");
            Assert.AreEqual(p2, second.transform.position);
        }

        [UnityTest]
        public IEnumerator CrossfadeLoop_OffsetsSecondPlayhead_AndOwnerDestructionInvalidatesHandle()
        {
            yield return LoadAndSettle();
            EmptyBank();
            AudioClip clip = TestClip();
            SoundPlayer.Loop loop = SoundPlayer.PlayLoop(SoundId.RotateLoop, AudioBusId.Sfx, 0.7f, () => clip, crossfade: true);
            Assert.IsNotNull(loop);
            Assert.IsTrue(loop.IsPlaying);
            AudioSource a = Field<AudioSource>(loop, "m_A"), b = Field<AudioSource>(loop, "m_B");
            Assert.AreNotSame(a, b);
            Assert.AreSame(clip, a.clip);
            Assert.AreSame(clip, b.clip);
            if (a.isPlaying && b.isPlaying)
            {
                int offset = (b.timeSamples - a.timeSamples + clip.samples) % clip.samples;
                Assert.AreEqual(clip.samples / 2, offset, 2048, "B starts half a clip away (allow a DSP buffer)");
            }
            else TestContext.WriteLine("Native audio inactive: half-clip playhead assertion skipped; handle lifecycle still checked.");
            Object.Destroy(SoundPlayer.Instance.gameObject);
            yield return null;
            Assert.IsFalse(loop.IsPlaying);
            Assert.DoesNotThrow(() => loop.SetGain(0.5f, 1.1f));
            Assert.DoesNotThrow(() => loop.Stop(0.1f));
            Assert.DoesNotThrow(() => loop.Stop(0f));
            Assert.IsFalse(loop.IsPlaying);
        }

        [UnityTest]
        public IEnumerator Loop_SetGainAfterWarmup_DoesNotAllocateForSingleOrCrossfadeSources()
        {
            yield return LoadAndSettle();
            EmptyBank();
            AudioClip clip = TestClip();
            SoundPlayer.Loop single = SoundPlayer.PlayLoop(SoundId.BoxScrape, AudioBusId.Sfx, 0.7f, () => clip);
            SoundPlayer.Loop crossfade = SoundPlayer.PlayLoop(SoundId.RotateLoop, AudioBusId.Sfx, 0.7f, () => clip, crossfade: true);
            Assert.IsNotNull(single);
            Assert.IsNotNull(crossfade);
            // Warm the bus registry, native bindings and allocation counter outside the measured interval.
            _ = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 128; i++) { single.SetGain(0.5f); crossfade.SetGain(0.5f); }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1024; i++)
            {
                float gain = (i % 10) / 10f;
                single.SetGain(gain, 1f);
                crossfade.SetGain(gain, 1f);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            single.Stop(0f);
            crossfade.Stop(0f);
            Assert.AreEqual(0L, allocated, "per-frame SetGain must not allocate an iterator for its sources");
        }


        /// <summary>
        /// Step 1: compatible crossings (E_01 → R_01) are seamless with a single pass cue, so the three-phase transition
        /// is exercised on the incompatible X_01 (west wall) → R_02 (ceiling hatch) link: power R_02 and stand in X.
        /// </summary>
        static IEnumerator AtIncompatibleDoor()
        {
            G.SetPowered("Socket_R_02", true);
            yield return PlacePlayer(new Vector3(12.5f, 0f, 14f));
        }

        static readonly Vector3 BeyondX01 = new Vector3(8f, 0f, 14f);

        // Pause synchronously on Start: no batch-mode long frame can advance the controller past Pass first.
        IEnumerator StartCrossingPaused(AudioPlaybackTrace trace)
        {
            yield return AtIncompatibleDoor();
            void PauseAtStart(string line, string stack, LogType type)
            {
                if (line.StartsWith("[Audio] play TraverseStart ", StringComparison.Ordinal)) GamePause.Pause();
            }
            Application.logMessageReceived += PauseAtStart;
            FaceToward(BeyondX01);
            Press(m_Keyboard.wKey);
            try { yield return WaitUntil(() => trace.Contains(SoundId.TraverseStart), 8f); }
            finally
            {
                Release(m_Keyboard.wKey);
                Application.logMessageReceived -= PauseAtStart;
            }
            Assert.IsTrue(GamePause.IsPaused);
            Assert.IsTrue(Traversal.IsTransitioning);
            Assert.AreEqual(0, Traversal.TraversalCount);
            trace.AssertSequence(SoundId.TraverseStart);
        }

        static void AssertNoArrival(AudioPlaybackTrace trace)
        {
            Assert.IsFalse(trace.Contains(SoundId.TraversePass), "no pending pass after cancel / while paused");
            Assert.IsFalse(trace.Contains(SoundId.TraverseArrive), "no pending arrival after cancel / while paused");
        }

        [UnityTest]
        public IEnumerator Traversal_PauseHoldsBothLaterPhases_ResumePlaysPassThenArrive_WithEmptyBank()
        {
            yield return LoadAndSettle();
            EmptyBank();
            using (var trace = new AudioPlaybackTrace())
            {
                yield return StartCrossingPaused(trace);
                float alpha = Traversal.FadeAlpha;
                yield return WaitSeconds(0.3f);
                Assert.AreEqual(0f, Time.timeScale);
                Assert.AreEqual(alpha, Traversal.FadeAlpha, 1e-6f);
                AssertNoArrival(trace);
                GamePause.Resume();
                yield return WaitUntil(() => trace.Contains(SoundId.TraverseArrive), 2f);
                trace.AssertSequence(SoundId.TraverseStart, SoundId.TraversePass, SoundId.TraverseArrive);
                Assert.AreEqual(1, Traversal.TraversalCount);
                Assert.AreEqual("None", Field<object>(Traversal.FeedbackAudio, "m_Phase").ToString());
            }
        }

        [UnityTest]
        public IEnumerator Traversal_DisablingControllerMidCrossing_DropsPassAndArriveIncludingSynchronousCallbacks()
        {
            yield return LoadAndSettle();
            using (var trace = new AudioPlaybackTrace())
            {
                yield return StartCrossingPaused(trace);
                trace.Clear();
                Traversal.enabled = false;
                AssertNoArrival(trace); // OnDisable may synchronously raise Traversed; it must not count as an arrival.
                GamePause.Resume();
                yield return WaitSeconds(0.4f);
                AssertNoArrival(trace);
                Assert.AreEqual("None", Field<object>(Traversal.FeedbackAudio, "m_Phase").ToString());
            }
        }

        [UnityTest]
        public IEnumerator Traversal_DisablingAudioMidCrossing_ClearsPhaseAndNeverReplaysItAfterEnable()
        {
            yield return LoadAndSettle();
            using (var trace = new AudioPlaybackTrace())
            {
                yield return StartCrossingPaused(trace);
                SpatialFeedbackAudio spatial = Traversal.FeedbackAudio;
                spatial.enabled = false;
                Assert.AreEqual("None", Field<object>(spatial, "m_Phase").ToString());
                trace.Clear();
                GamePause.Resume();
                yield return WaitUntil(() => !Traversal.IsTransitioning, 2f);
                Assert.IsFalse(Traversal.IsTransitioning);
                spatial.enabled = true;
                yield return WaitSeconds(0.3f);
                AssertNoArrival(trace);
            }
        }

        [UnityTest]
        public IEnumerator Traversal_BlackFrameWithoutAudioUpdate_BackfillsPassBeforeArrive()
        {
            yield return LoadAndSettle();
            EmptyBank();
            using (var trace = new AudioPlaybackTrace())
            {
                yield return StartCrossingPaused(trace);
                // Call the controller's real black-frame path before SpatialFeedbackAudio.Update gets a turn.
                Call(Traversal, "Apply");
                trace.AssertSequence(SoundId.TraverseStart, SoundId.TraversePass, SoundId.TraverseArrive);
                Assert.AreEqual("None", Field<object>(Traversal.FeedbackAudio, "m_Phase").ToString());
            }
        }

        [UnityTest]
        public IEnumerator Traversal_PuzzleResettingAndResetEvent_ClearPendingPhase()
        {
            yield return LoadAndSettle();
            using (var trace = new AudioPlaybackTrace())
            {
                yield return StartCrossingPaused(trace);
                SpatialFeedbackAudio spatial = Traversal.FeedbackAudio;
                trace.Clear();
                // RequestReset intentionally waits for traversal to finish. Exercise the existing reset boundary
                // directly to cover the guard when ResetState must finish an already pending traversal.
                Call(Puzzle, "SetState", PuzzleState.Resetting);
                Call(Traversal, "Apply");
                AssertNoArrival(trace);
                Assert.AreEqual("None", Field<object>(spatial, "m_Phase").ToString());
                spatial.Play(SpatialCue.Traverse);
                Call(Puzzle, "ApplyReset"); // emits the real PuzzleReset event
                Assert.AreEqual("None", Field<object>(spatial, "m_Phase").ToString());
                trace.Clear();
                Call(spatial, "OnTraversed", "Socket_E_01", "Socket_R_01", Traversal.LastResult);
                AssertNoArrival(trace);
            }
        }

        [UnityTest]
        public IEnumerator Ambient_ResumeCancelsOldFade_AndRestartsTwoAndAHalfSecondFadeIn()
        {
            yield return LoadAndSettle();
            AmbientDirector ambient = AmbientDirector.Instance;
            yield return WaitSeconds(2.6f);
            ambient.StopMusicLayer(2f);
            yield return WaitSeconds(0.5f);
            Assert.IsNotNull(Field<Coroutine>(ambient, "m_FadeOut"));
            ambient.Resume();
            Assert.IsNull(Field<Coroutine>(ambient, "m_FadeOut"));
            Assert.AreEqual(1f, Field<float>(ambient, "m_MusicFade"));
            Assert.AreEqual(0f, Field<float>(ambient, "m_Gain"), "restart fade-in rather than snap to full gain");
            yield return WaitSeconds(2.6f); // passes the OLD coroutine's deadline too
            AudioSource drone = Field<AudioSource>(ambient, "m_Music");
            Assert.Greater(drone.volume, 0f);
            Assert.AreEqual(1f, Field<float>(ambient, "m_Gain"), 1e-4f);
            Assert.AreEqual(1f, Field<float>(ambient, "m_MusicFade"), 1e-4f);
            bool nativePlaying = ambient.GetComponentsInChildren<AudioSource>().All(s => s.isPlaying);
            Assert.AreEqual(nativePlaying, ambient.MusicLayerActive);
            if (nativePlaying) Assert.IsTrue(ambient.MusicLayerActive);
            else TestContext.WriteLine("Native audio inactive: audible gain / fade recovery checked; MusicLayerActive depends on isPlaying.");
        }

        [UnityTest]
        public IEnumerator Ambient_DestroyedWhileDucked_SceneLoadRecreatesAndResetsTheNewInstance()
        {
            yield return LoadAndSettle();
            AmbientDirector original = AmbientDirector.Instance;
            AudioClip drone = Field<AudioClip>(original, "m_DroneClip"), wind = Field<AudioClip>(original, "m_WindClip");
            AudioBus.SetDuck(AudioBusId.Music, 0f);
            AudioBus.SetDuck(AudioBusId.Ambient, 0f);
            Object.Destroy(original.gameObject);
            yield return null;
            yield return null; // owned clip destruction is deferred from OnDestroy
            Assert.IsTrue(drone == null && wind == null, "director destroys both native clips it created");
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            var directors = Object.FindObjectsByType<AmbientDirector>(FindObjectsSortMode.None);
            Assert.AreEqual(1, directors.Length, "static scene callback creates exactly one replacement");
            Assert.AreEqual(0.6f, AudioBus.Effective(AudioBusId.Music), 1e-5f);
            Assert.AreEqual(0.6f, AudioBus.Effective(AudioBusId.Ambient), 1e-5f);
            Assert.Greater(Field<AudioSource>(directors[0], "m_Music").volume, 0f);
        }

        IEnumerator BeginRealPush(AudioPlaybackTrace trace)
        {
            yield return PlacePlayer(new Vector3(-3.6f, 0f, 16f));
            trace.Clear();
            FaceToward(Motor.FeetPosition + Vector3.right);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => trace.Contains(SoundId.BoxScrape) && Box.IsBeingPushed, 2f);
            trace.AssertPlayed(SoundId.BoxContact, SoundId.BoxScrape);
            Assert.IsTrue(Box.IsBeingPushed);
        }

        [UnityTest]
        public IEnumerator WorldScrape_PauseFadesAndStopsWithinPointThreeUnscaledSeconds()
        {
            yield return ScrapeStopsWhilePaused(usePauseMenu: true);
        }

        [UnityTest]
        public IEnumerator WorldScrape_RawZeroTimeScaleAlsoFadesAndStopsWithinPointThreeSeconds()
        {
            yield return ScrapeStopsWhilePaused(usePauseMenu: false);
        }

        IEnumerator ScrapeStopsWhilePaused(bool usePauseMenu)
        {
            yield return EnterRByInput();
            using (var trace = new AudioPlaybackTrace())
            {
                try
                {
                    yield return BeginRealPush(trace);
                    WorldFeedbackAudio world = WorldFeedbackAudio.Instance;
                    SoundPlayer.Loop loop = Field<SoundPlayer.Loop>(world, "m_Scrape");
                    Assert.IsNotNull(loop);
                    Assert.IsTrue(loop.IsPlaying);
                    if (usePauseMenu) GamePause.Pause();
                    else Time.timeScale = 0f;
                    float start = RobotClock.Now;
                    yield return WaitUntil(() => !loop.IsPlaying, 0.3f);
                    Assert.IsFalse(loop.IsPlaying, "scrape stops on unscaled time while the box push state is frozen");
                    Assert.LessOrEqual(RobotClock.Now - start, 0.3f + Time.maximumDeltaTime);
                    Assert.AreEqual(0f, Field<float>(world, "m_ScrapeGain"), 1e-5f);
                    Assert.AreEqual(0f, Time.timeScale);
                }
                finally { Release(m_Keyboard.wKey); GamePause.Resume(); Time.timeScale = 1f; }
            }
        }

        [UnityTest]
        public IEnumerator World_DisableUnsubscribesAndStopsLoop_ReenableRescansAndPlaysOneContact()
        {
            yield return EnterRByInput();
            using (var trace = new AudioPlaybackTrace())
            {
                WorldFeedbackAudio world = WorldFeedbackAudio.Instance;
                try
                {
                    yield return BeginRealPush(trace);
                    SoundPlayer.Loop loop = Field<SoundPlayer.Loop>(world, "m_Scrape");
                    Assert.IsNotNull(loop);
                    world.enabled = false;
                    Assert.IsFalse(loop.IsPlaying, "disable stops scrape immediately");
                    Assert.IsNull(Field<SoundPlayer.Loop>(world, "m_Scrape"));
                    Assert.IsEmpty(Field<List<MovableBody>>(world, "m_Bodies"));
                    Assert.IsEmpty(Field<List<PressurePlate>>(world, "m_Plates"));
                    AssertNoWorldSubscription(world);
                    Release(m_Keyboard.wKey);
                    yield return WaitSeconds(0.4f);
                    int before = SoundPlayer.PlayedCount;
                    Assert.Greater(Box.TryPush(Vector3.right, 0.02f), 0f, "real body event while feedback is disabled");
                    Assert.AreEqual(before, SoundPlayer.PlayedCount, "old disabled instance cannot play on a push");
                    yield return WaitSeconds(0.4f);
                    world.enabled = true;
                    Assert.Contains(Box, Field<List<MovableBody>>(world, "m_Bodies"));
                    trace.Clear();
                    before = SoundPlayer.PlayedCount;
                    Assert.Greater(Box.TryPush(Vector3.right, 0.02f), 0f);
                    Assert.AreEqual(before + 1, SoundPlayer.PlayedCount, "synchronous contact event occurs once");
                    Assert.AreEqual(SoundId.BoxContact, SoundPlayer.LastId);
                    trace.AssertSequence(SoundId.BoxContact);
                }
                finally { Release(m_Keyboard.wKey); world.enabled = true; }
            }
        }

        void AssertNoWorldSubscription(WorldFeedbackAudio world)
        {
            foreach (string name in new[] { "PushStarted", "PushStopped", "Landed" })
            {
                var callback = (Delegate)typeof(MovableBody).GetField(name, PrivateInstance).GetValue(Box);
                Assert.IsFalse(callback != null && callback.GetInvocationList().Any(d => ReferenceEquals(d.Target, world)), name);
            }
            var changed = (Delegate)typeof(PressurePlate).GetField("Changed", PrivateInstance).GetValue(Plate);
            Assert.IsFalse(changed != null && changed.GetInvocationList().Any(d => ReferenceEquals(d.Target, world)), "plate Changed");
        }

        [UnityTest]
        public IEnumerator World_ContactRearmsOnlyAfterNeitherPushedNorMovingForQuarterSecond()
        {
            yield return EnterRByInput();
            using (var trace = new AudioPlaybackTrace())
            {
                // Use the body's own stop method so a host hitch cannot turn a short gap into a >=0.25 s rest.
                Assert.Greater(Box.TryPush(Vector3.right, 0.02f), 0f);
                trace.AssertSequence(SoundId.BoxContact);
                Call(Box, "EndPush");
                Assert.IsFalse(Box.IsBeingPushed);
                trace.Clear();
                Assert.Greater(Box.TryPush(Vector3.right, 0.02f), 0f);
                Assert.IsFalse(trace.Contains(SoundId.BoxContact), "short stop/start belongs to the same push");
                Call(Box, "EndPush");
                // Move while not pushed: more than 0.25 s of sliding must not rearm the contact.
                float end = RobotClock.Now + 0.35f;
                while (RobotClock.Now < end)
                {
                    Box.transform.position += Vector3.right * 0.001f;
                    Physics.SyncTransforms();
                    yield return null;
                }
                trace.Clear();
                Assert.Greater(Box.TryPush(Vector3.right, 0.02f), 0f);
                Assert.IsFalse(trace.Contains(SoundId.BoxContact), "moving without pushing is still active");
                yield return WaitSeconds(0.4f);
                Assert.IsFalse(Box.IsBeingPushed);
                trace.Clear();
                Assert.Greater(Box.TryPush(Vector3.right, 0.02f), 0f);
                trace.AssertSequence(SoundId.BoxContact);
            }
        }

        [UnityTest]
        public IEnumerator World_DestroyUnsubscribesStopsLoopAndDestroysItsOwnedScrapeClip()
        {
            yield return EnterRByInput();
            using (var trace = new AudioPlaybackTrace())
            {
                try
                {
                    yield return BeginRealPush(trace);
                    WorldFeedbackAudio world = WorldFeedbackAudio.Instance;
                    SoundPlayer.Loop loop = Field<SoundPlayer.Loop>(world, "m_Scrape");
                    AudioClip scrape = Field<AudioClip>(world, "m_ScrapeClip");
                    Object.Destroy(world.gameObject);
                    yield return null;
                    yield return null;
                    Assert.IsFalse(loop.IsPlaying);
                    Assert.IsTrue(scrape == null, "native clip owned by the destroyed component is released");
                    AssertNoWorldSubscription(world);
                }
                finally { Release(m_Keyboard.wKey); }
            }
        }

        [UnityTest]
        public IEnumerator SceneAudioOwners_DestroyTheirGeneratedFallbackClips()
        {
            yield return LoadAndSettle();
            EmptyBank();
            var rotation = Object.FindAnyObjectByType<RoomRotationAudio>();
            SpatialFeedbackAudio spatial = Traversal.FeedbackAudio;
            var footstep = Motor.GetComponent<PlayerFootstepAudio>();
            var fall = Object.FindAnyObjectByType<FallFeedback>();
            Assert.IsNotNull(rotation);
            Assert.IsNotNull(footstep);
            Assert.IsNotNull(fall);
            rotation.Play(0.1f);
            rotation.Stop();
            spatial.Play(SpatialCue.Seal);
            spatial.Play(SpatialCue.Traverse);
            Call(spatial, "OnTraversed", "Socket_E_01", "Socket_R_01", Traversal.LastResult);
            Call(footstep, "OnFootstep");
            Call(footstep, "OnLanded", 4f);
            var endingObject = new GameObject("AudioFixes_EndingClipOwner");
            m_Owned.Add(endingObject);
            var ending = endingObject.AddComponent<EndingDirector>();
            Call(ending, "StartWind"); // only the clip ownership path; real ending mix is covered in AmbientPlayTests
            var clips = new List<AudioClip>
            {
                Field<AudioClip>(rotation, "m_StartClip"), Field<AudioClip>(rotation, "m_SettleClip"),
                Field<AudioClip>(rotation, "m_LoopClip"), Field<AudioClip>(spatial, "m_SealClip"),
                Field<AudioClip>(spatial, "m_PassClip"), Field<AudioClip>(spatial, "m_ArriveClip"),
                Field<AudioClip>(footstep, "m_Land"), Field<AudioSource>(fall, "m_Source").clip,
                Field<AudioSource>(ending, "m_Wind").clip,
            };
            // V12 (01): the six spatial cues are shared for the whole process (SpatialFeedbackAudio.SharedCues), so they
            // must survive their owner instead; checked below. Everything else is still released with its owner.
            AudioClip[] sharedCues = Field<AudioClip[]>(spatial, "m_Clips");
            clips.AddRange(Field<AudioClip[]>(footstep, "m_Steps"));
            Assert.IsTrue(clips.All(c => c != null), "exercise the lazy fallback creation paths before destruction");
            string[] names = clips.Select(c => c.name).ToArray();
            Object.Destroy(rotation);
            Object.Destroy(spatial);
            Object.Destroy(footstep);
            Object.Destroy(fall);
            Object.Destroy(endingObject);
            yield return null;
            yield return null;
            for (int i = 0; i < clips.Count; i++) Assert.IsTrue(clips[i] == null, "owned native clip released: " + names[i]);
            Assert.IsTrue(sharedCues.Length == 6 && sharedCues.All(c => c != null), "shared spatial cues outlive their owner");
            var next = new GameObject("AudioFixes_SharedCueOwner", typeof(AudioSource));
            m_Owned.Add(next);
            var again = next.AddComponent<SpatialFeedbackAudio>();
            CollectionAssert.AreEqual(sharedCues, Field<AudioClip[]>(again, "m_Clips"), "a later level reuses the same clips");
        }

        [UnityTest]
        public IEnumerator EmptyBank_RealBoxLandingAndPlateChanges_ReachPlayerWithSynthLogs()
        {
            yield return EnterRByInput();
            EmptyBank();
            using (var trace = new AudioPlaybackTrace())
            {
                PlaceBox(new Vector3(-2.5f, 6.5f, 16f));
                yield return WaitUntil(() => Box.IsGrounded, 3f);
                Assert.IsTrue(Box.IsGrounded);
                Assert.Greater(Box.LastLandingSpeed, 2.5f);
                trace.AssertPlayed(SoundId.BoxLand);
                Assert.AreEqual(SoundId.BoxLand, SoundPlayer.LastId);
                Assert.AreEqual("BoxLand_Synth", Field<AudioClip>(WorldFeedbackAudio.Instance, "m_LandClip").name);
                yield return RotateByInput(+1);
                trace.Clear();
                yield return PlacePlayer(new Vector3(1.5f, 0f, 12f));
                yield return WaitUntil(() => Plate.IsPressed, 2f);
                Assert.IsTrue(Plate.IsPressed);
                trace.AssertPlayed(SoundId.PlatePress);
                Assert.AreEqual("PlatePress_Synth", Field<AudioClip>(WorldFeedbackAudio.Instance, "m_PressClip").name);
                trace.Clear();
                yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
                yield return WaitUntil(() => !Plate.IsPressed, 2f);
                Assert.IsFalse(Plate.IsPressed);
                trace.AssertPlayed(SoundId.PlateRelease);
                Assert.AreEqual("PlateRelease_Synth", Field<AudioClip>(WorldFeedbackAudio.Instance, "m_ReleaseClip").name);
            }
        }

        [UnityTest]
        public IEnumerator EmptyBank_SealAndUiFallbacksReachSoundPlayer_BareUiTickStillReturnsNull()
        {
            yield return LoadAndSettle();
            EmptyBank();
            using (var trace = new AudioPlaybackTrace())
            {
                Traversal.FeedbackAudio.Play(SpatialCue.Seal);
                trace.AssertSequence(SoundId.ConnectSeal);
                trace.Clear();
                yield return WaitSeconds(0.1f); // clear both public UI throttles using unscaled time
                UiSounds.Hover();
                trace.AssertSequence(SoundId.UiHover);
                Assert.AreEqual("UiHover_Synth", ((AudioClip)typeof(UiSounds).GetField("s_HoverSynth", PrivateStatic).GetValue(null)).name);
                trace.Clear();
                UiSounds.Confirm();
                trace.AssertSequence(SoundId.UiConfirm);
                Assert.AreEqual("UiConfirm_Synth", ((AudioClip)typeof(UiSounds).GetField("s_ConfirmSynth", PrivateStatic).GetValue(null)).name);
                trace.Clear();
                UiSounds.Tick();
                trace.AssertSequence(SoundId.UiTick);
                Assert.AreEqual("UiTick_Synth", ((AudioClip)typeof(UiSounds).GetField("s_TickSynth", PrivateStatic).GetValue(null)).name);
                int before = SoundPlayer.PlayedCount;
                Assert.IsNull(SoundPlayer.Play2D(SoundId.UiTick));
                Assert.AreEqual(before, SoundPlayer.PlayedCount, "no fallback provided means no playback");
            }
        }

        [UnityTest]
        public IEnumerator EmptyBank_RealFootstepAndLanding_AdvanceGlobalCounterAndLogSynthIds()
        {
            yield return LoadAndSettle();
            EmptyBank();
            using (var trace = new AudioPlaybackTrace())
            {
                Press(m_Keyboard.wKey);
                try { yield return WaitUntil(() => trace.Contains(SoundId.FootstepConcrete), 2f); }
                finally { Release(m_Keyboard.wKey); }
                trace.AssertPlayed(SoundId.FootstepConcrete);
                Assert.AreEqual(SoundId.FootstepConcrete, SoundPlayer.LastId);
                yield return WaitSeconds(0.4f);
                trace.Clear();
                yield return Tap(m_Keyboard.spaceKey);
                yield return WaitUntil(() => trace.Contains(SoundId.LandSoft), 2f);
                trace.AssertPlayed(SoundId.LandSoft);
                Assert.AreEqual(SoundId.LandSoft, SoundPlayer.LastId);
                Assert.IsTrue(Motor.IsGrounded);
            }
        }

        static void Submit(Button button)
        {
            Assert.IsNotNull(button);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        [UnityTest]
        public IEnumerator Settings_DetachUnhooksAllControls_RebindMasterChangesAndTicksExactlyOnce()
        {
            yield return LoadAndSettle();
            EmptyBank();
            GamePause.Pause();
            Menu.ChooseSettings();
            VisualElement root = Menu.GetComponent<UIDocument>().rootVisualElement;
            Menu.Settings.Detach();
            var first = new SettingsView(root);
            SettingsView second = null;
            int changed = 0;
            void Changed() => changed++;
            UiLanguage language = UiText.Language;
            RotationComfort comfort = ComfortSettings.Rotation;
            GameSettings.Changed += Changed;
            try
            {
                first.Open();
                first.Detach();
                using (var trace = new AudioPlaybackTrace())
                {
                    // All seven registered value callbacks must be gone, even before a replacement view exists.
                    root.Q<Slider>("settings-sensitivity").value = 6f;
                    root.Q<Slider>("settings-fov").value = 95f;
                    root.Q<Slider>("settings-bob").value = 0.25f;
                    root.Q<Toggle>("settings-invert").value = true;
                    root.Q<Slider>("settings-master-volume").value = 0.4f;
                    root.Q<Slider>("settings-music-volume").value = 0.3f;
                    root.Q<Slider>("settings-effects-volume").value = 0.2f;
                    foreach (string name in new[] { "comfort", "language", "defaults", "back" })
                        Submit(root.Q<Button>("settings-" + name));
                    Assert.AreEqual(0, changed);
                    Assert.IsTrue(first.IsOpen, "detached Back handler cannot close the old view");
                    Assert.AreEqual(language, UiText.Language);
                    Assert.AreEqual(comfort, ComfortSettings.Rotation);
                    Assert.IsFalse(trace.Contains(SoundId.UiConfirm));
                    Assert.IsFalse(trace.Contains(SoundId.UiTick));
                    second = new SettingsView(root);
                    second.Open();
                    yield return WaitSeconds(0.1f);
                    trace.Clear();
                    changed = 0;
                    int before = SoundPlayer.PlayedCount;
                    root.Q<Slider>("settings-master-volume").value = 0.45f;
                    Assert.AreEqual(0.45f, GameSettings.MasterVolume, 1e-5f);
                    Assert.AreEqual(1, changed, "one surviving value callback");
                    Assert.AreEqual(before + 1, SoundPlayer.PlayedCount);
                    trace.AssertSequence(SoundId.UiTick);
                }
            }
            finally
            {
                GameSettings.Changed -= Changed;
                first.Detach();
                second?.Detach();
                UiText.Language = language;
                ComfortSettings.Rotation = comfort;
            }
        }

        [UnityTest]
        public IEnumerator UiSounds_AttachTwiceConfirmsOnce_DetachRemovesConfirmHoverAndFocus()
        {
            yield return LoadAndSettle();
            EmptyBank();
            VisualElement root = Menu.GetComponent<UIDocument>().rootVisualElement;
            var button = new Button { name = "audio-fixes-button" };
            root.Add(button);
            try
            {
                UiSounds.Attach(button);
                UiSounds.Attach(button);
                using (var trace = new AudioPlaybackTrace())
                {
                    int before = SoundPlayer.PlayedCount;
                    Submit(button);
                    Assert.AreEqual(before + 1, SoundPlayer.PlayedCount);
                    trace.AssertSequence(SoundId.UiConfirm);
                    UiSounds.Detach(button);
                    yield return WaitSeconds(0.1f);
                    trace.Clear();
                    before = SoundPlayer.PlayedCount;
                    Submit(button);
                    using (var enter = MouseEnterEvent.GetPooled()) { enter.target = button; button.SendEvent(enter); }
                    // A bare FocusInEvent has no FocusController (NRE in PostDispatch): move real focus instead.
                    button.focusable = true;
                    button.Blur();
                    button.Focus();
                    Assert.AreEqual(before, SoundPlayer.PlayedCount);
                    Assert.IsFalse(trace.Contains(SoundId.UiConfirm));
                    Assert.IsFalse(trace.Contains(SoundId.UiHover));
                }
            }
            finally { UiSounds.Detach(button); button.RemoveFromHierarchy(); }
        }
    }
}
