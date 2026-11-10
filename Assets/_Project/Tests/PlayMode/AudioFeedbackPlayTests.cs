using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    // LastId alone loses start + loop (and contact + scrape) when they happen in one Update.
    // Snapshot the existing development log synchronously with its public counters and bank name.
    sealed class AudioPlaybackTrace : IDisposable
    {
        sealed class Playback
        {
            public SoundId Id;
            public int Count;
            public string PickedName, Line;
        }

        readonly List<Playback> m_Plays = new List<Playback>();
        int m_Before;

        public AudioPlaybackTrace()
        {
            Assert.IsTrue(Debug.isDebugBuild, "audio ordering uses the contract's development log");
            Clear();
            Application.logMessageReceived += Record;
        }

        void Record(string line, string stack, LogType type)
        {
            const string prefix = "[Audio] play ";
            if (type != LogType.Log || !line.StartsWith(prefix, StringComparison.Ordinal)) return;
            string word = line.Substring(prefix.Length).Split(' ')[0];
            if (!Enum.TryParse(word, out SoundId id)) return;
            m_Plays.Add(new Playback { Id = SoundPlayer.LastId, Count = SoundPlayer.PlayedCount,
                PickedName = SoundBank.LastPickedName(id), Line = line });
        }

        public void Clear()
        {
            m_Plays.Clear();
            m_Before = SoundPlayer.PlayedCount;
        }

        public bool Contains(SoundId id) => m_Plays.Any(p => p.Id == id);

        public void AssertPlayed(params SoundId[] ids)
        {
            Assert.Greater(SoundPlayer.PlayedCount, m_Before, "global playback counter advanced");
            foreach (SoundId id in ids)
            {
                Playback play = m_Plays.FirstOrDefault(p => p.Id == id);
                Assert.IsNotNull(play, "missing sound: " + id);
                Assert.Greater(play.Count, m_Before, id.ToString());
                StringAssert.StartsWith("[Audio] play " + id + " ", play.Line, "LastId agrees with the log");
                if (SoundBank.HasClips(id))
                {
                    Assert.IsNotEmpty(play.PickedName, id.ToString());
                    StringAssert.Contains("clip=" + play.PickedName + " ", play.Line);
                }
                else StringAssert.Contains("clip=synth ", play.Line);
            }
        }

        public void AssertSequence(params SoundId[] ids)
        {
            AssertPlayed(ids);
            CollectionAssert.AreEqual(ids, m_Plays.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToArray());
        }

        public void AssertBus(SoundId id, AudioBusId bus)
        {
            AssertPlayed(id);
            foreach (Playback play in m_Plays.Where(p => p.Id == id))
                StringAssert.EndsWith(" bus=" + bus, play.Line);
        }

        public void Dispose() => Application.logMessageReceived -= Record;
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class AudioFeedbackPlayTests : ObjectsRotationRobotFixture
    {
        protected override string SceneName => "Sandbox_Objects_01";

        public override void Setup()
        {
            base.Setup();
            AudioBus.ResetDucks();
        }

        public override void TearDown()
        {
            try { base.TearDown(); }
            finally
            {
                GameSettings.ResetToDefaults(includeComfort: false);
                AudioBus.ResetDucks();
            }
        }

        [UnityTest]
        public IEnumerator Rotation_RealInput_PlaysStartLoopThenSettle()
        {
            yield return EnterRByInput();
            using (var trace = new AudioPlaybackTrace())
            {
                yield return RotateByInput(+1);
                trace.AssertSequence(SoundId.RotateStart, SoundId.RotateLoop, SoundId.RotateSettle);
                Assert.AreEqual(SoundId.RotateSettle, SoundPlayer.LastId);
            }
        }

        [UnityTest]
        public IEnumerator Connect_RealInput_RejectsThenCommits_AndReplacementSealsOldPartner()
        {
            yield return SceneManager.LoadSceneAsync("Level_03_Connection", LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            yield return WalkTo(new Vector3(1.5f, 0f, 0f));
            yield return Discover("Socket_L_01");
            yield return Discover("Socket_D_01");
            yield return WalkTo(new Vector3(0f, 0f, 2f));
            using (var trace = new AudioPlaybackTrace())
            {
                yield return AimAt(new Vector3(4f, 1.5f, 2f)); // wall, not a door
                yield return Tap(m_Keyboard.cKey);
                Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
                Assert.IsNull(Connect.AimedSocket);
                yield return Tap(m_Keyboard.rKey);
                trace.AssertPlayed(SoundId.Reject);
                Assert.AreEqual(SoundId.Reject, SoundPlayer.LastId);
                yield return Tap(m_Keyboard.cKey);
                trace.Clear();
                yield return ConnectByInput("Socket_H_01", "Socket_L_01");
                trace.AssertPlayed(SoundId.ConnectSelect, SoundId.ConnectCommit);
                trace.Clear();
                yield return ConnectByInput("Socket_H_01", "Socket_D_01");
                trace.AssertPlayed(SoundId.ConnectCommit, SoundId.ConnectSeal);
                Assert.IsTrue(G.IsSealed("Socket_L_01"));
            }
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

        [UnityTest]
        public IEnumerator Traversal_RealCrossing_PlaysAllThreePhasesInOrder()
        {
            yield return LoadAndSettle();
            yield return AtIncompatibleDoor();
            using (var trace = new AudioPlaybackTrace())
            {
                // Assert at the arrival: the 8 m drop from R_02 lands hard right after, and the trace records a
                // landing by SoundPlayer.LastId, which LandSoft does not update.
                FaceToward(BeyondX01);
                Press(m_Keyboard.wKey);
                yield return WaitUntil(() => Traversal.TraversalCount == 1, 8f);
                Release(m_Keyboard.wKey);
                Assert.AreEqual(1, Traversal.TraversalCount);
                Assert.IsFalse(Traversal.LastResult.Compatible);
                trace.AssertSequence(SoundId.TraverseStart, SoundId.TraversePass, SoundId.TraverseArrive);
            }
        }

        [UnityTest]
        public IEnumerator Traversal_SeamlessCrossing_PlaysOnlyTheSoftPass()
        {
            yield return LoadAndSettle();
            using (var trace = new AudioPlaybackTrace())
            {
                yield return WalkThrough(new Vector3(0f, 0f, 12f), 1);
                Assert.IsTrue(Traversal.LastTraversalSeamless);
                trace.AssertPlayed(SoundId.TraversePass);
                Assert.IsFalse(trace.Contains(SoundId.TraverseStart) || trace.Contains(SoundId.TraverseArrive),
                    "no transition phases on a seamless crossing");
            }
        }

        [UnityTest]
        public IEnumerator Box_RealCollisionPush_PlaysContactAndSynthScrape_ThenHardLanding()
        {
            yield return EnterRByInput();
            yield return PlacePlayer(new Vector3(-3.6f, 0f, 16f));
            using (var trace = new AudioPlaybackTrace())
            {
                FaceToward(Motor.FeetPosition + Vector3.right);
                Press(m_Keyboard.wKey);
                try { yield return WaitUntil(() => trace.Contains(SoundId.BoxScrape), 2f); }
                finally { Release(m_Keyboard.wKey); }
                trace.AssertPlayed(SoundId.BoxContact, SoundId.BoxScrape);
                Assert.IsFalse(SoundBank.HasClips(SoundId.BoxScrape));
                yield return WaitSeconds(0.5f);
                trace.Clear();
                PlaceBox(new Vector3(-2.5f, 6.5f, 16f));
                yield return WaitUntil(() => Box.IsGrounded, 3f);
                Assert.IsTrue(Box.IsGrounded);
                Assert.Greater(Box.LastLandingSpeed, 2.5f);
                trace.AssertPlayed(SoundId.BoxLand);
            }
        }

        [UnityTest]
        public IEnumerator Plate_DebouncedPressAndRelease_PlayMatchingIds()
        {
            yield return EnterRByInput();
            yield return RotateByInput(+1);
            using (var trace = new AudioPlaybackTrace())
            {
                yield return PlacePlayer(new Vector3(1.5f, 0f, 12f));
                yield return WaitUntil(() => Plate.IsPressed, 2f);
                Assert.IsTrue(Plate.IsPressed);
                trace.AssertPlayed(SoundId.PlatePress);
                trace.Clear();
                yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
                yield return WaitUntil(() => !Plate.IsPressed, 2f);
                Assert.IsFalse(Plate.IsPressed);
                trace.AssertPlayed(SoundId.PlateRelease);
            }
        }

        [UnityTest]
        public IEnumerator WalkingAndJumpLanding_TriggerSeparatePlayerSounds()
        {
            yield return LoadAndSettle();
            using (var trace = new AudioPlaybackTrace())
            {
                Press(m_Keyboard.wKey);
                try { yield return WaitUntil(() => trace.Contains(SoundId.FootstepConcrete), 2f); }
                finally { Release(m_Keyboard.wKey); }
                trace.AssertPlayed(SoundId.FootstepConcrete);
                yield return WaitSeconds(0.4f);
                trace.Clear();
                yield return Tap(m_Keyboard.spaceKey);
                yield return WaitUntil(() => trace.Contains(SoundId.LandSoft), 2f);
                Assert.IsTrue(Motor.IsGrounded);
                trace.AssertPlayed(SoundId.LandSoft);
            }
        }

        [UnityTest]
        public IEnumerator SynthOnlyWind_HasGeneratedClipAndObeysEffectsBusWithoutDevicePlayback()
        {
            yield return LoadAndSettle();
            var fall = UnityEngine.Object.FindAnyObjectByType<FallFeedback>();
            Assert.IsNotNull(fall);
            AudioSource source = fall.GetComponents<AudioSource>().Single(s => s.clip != null);
            Assert.IsNotNull(source.clip);
            Assert.Greater(source.clip.samples, 0);
            Assert.IsTrue(source.loop);
            Assert.IsFalse(SoundBank.HasClips(SoundId.FallWind));
            // Arrange a fall in the tall room; this exercises the normal FallFeedback Update and synth source.
            Motor.Teleport(new Vector3(-1.5f, 6f, 14f), Quaternion.identity);
            Traversal.ResetState();
            yield return WaitUntil(() => fall.WindVolume > 0.01f, 2f);
            Assert.Greater(fall.WindVolume, 0f);
            GameSettings.SetEffectsVolume(0f);
            yield return null;
            Assert.AreEqual(0f, source.volume, 1e-6f, "synth wind also follows the effects setting");
        }

        [UnityTest]
        public IEnumerator EmptyBank_UsesExistingSynthFallbacksWithoutExceptions_AndRestoresBank()
        {
            yield return LoadAndSettle();
            SO_SoundBank bank = Resources.Load<SO_SoundBank>("SO_SoundBank");
            Assert.IsNotNull(bank);
            List<SoundBankEntry> original = bank.entries;
            var footstep = Motor.GetComponent<PlayerFootstepAudio>();
            var rotation = UnityEngine.Object.FindAnyObjectByType<RoomRotationAudio>();
            var spatial = UnityEngine.Object.FindAnyObjectByType<SpatialFeedbackAudio>();
            Assert.IsNotNull(footstep);
            Assert.IsNotNull(rotation);
            Assert.IsNotNull(spatial);
            try
            {
                bank.entries = new List<SoundBankEntry>(); // in-memory only; never SetDirty/SaveAssets
                Assert.IsFalse(SoundBank.HasClips(SoundId.RotateStart));
                using (var trace = new AudioPlaybackTrace())
                {
                    Assert.DoesNotThrow(() => rotation.Play(0.15f));
                    yield return WaitSeconds(0.3f);
                    trace.AssertSequence(SoundId.RotateStart, SoundId.RotateLoop, SoundId.RotateSettle);
                    trace.Clear();
                    Assert.DoesNotThrow(() => spatial.Play(SpatialCue.Select));
                    Assert.DoesNotThrow(() => spatial.Play(SpatialCue.Reject));
                    trace.AssertSequence(SoundId.ConnectSelect, SoundId.Reject);
                }
                int before = footstep.PlayedCount;
                Press(m_Keyboard.wKey);
                try { yield return WaitUntil(() => footstep.PlayedCount > before, 2f); }
                finally { Release(m_Keyboard.wKey); }
                Assert.Greater(footstep.PlayedCount, before, "player's local synth path is observable without a device");
                yield return WaitSeconds(0.4f);
                before = footstep.PlayedCount;
                yield return Tap(m_Keyboard.spaceKey);
                yield return WaitUntil(() => footstep.PlayedCount > before && Motor.IsGrounded, 2f);
                Assert.Greater(footstep.PlayedCount, before, "synth landing fallback");
                Assert.IsTrue(Motor.IsGrounded);
                Assert.DoesNotThrow(() => SoundPlayer.Play2D(SoundId.UiTick)); // null is the documented no-fallback result
            }
            finally
            {
                rotation.Stop();
                bank.entries = original;
            }
            Assert.IsTrue(SoundBank.HasClips(SoundId.RotateStart), "bank restored for subsequent fixtures");
        }
    }
}
