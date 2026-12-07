using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Shared helper base for P2 PlayMode audio tests across Chapters 1-6: pause/resume/reset,
    /// immediate mute response (including Ch6 Snowfall/Onsen/Steam loops), and 64-voice ceiling check.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public abstract class AudioP2FixtureBase : LevelRobotFixture
    {
        public override void TearDown()
        {
            GameSettings.ResetToDefaults(includeComfort: false);
            GamePause.Resume();
            Time.timeScale = 1f;
            AudioBus.ResetDucks();
            base.TearDown();
        }

        protected static AudioSource[] SourcesOf(MonoBehaviour director) =>
            director != null ? director.GetComponentsInChildren<AudioSource>(true) : Array.Empty<AudioSource>();

        protected static bool AnySourceAudible(MonoBehaviour director, float minVolume = 0.002f) =>
            SourcesOf(director).Any(s => s != null && s.isPlaying && s.volume > minVolume);

        protected static void AssertAllSourcesSilent(MonoBehaviour director, string label, float maxVolume = 1e-4f)
        {
            foreach (AudioSource s in SourcesOf(director))
            {
                if (s == null) continue;
                Assert.IsTrue(!s.isPlaying || s.volume <= maxVolume,
                    $"{label}: expected silent AudioSource '{s.name}', got isPlaying={s.isPlaying}, volume={s.volume:F5}");
            }
        }

        protected static AudioSource FieldSource(object target, string fieldName)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(fi, $"Missing private AudioSource field '{fieldName}' on {target.GetType().Name}");
            return fi.GetValue(target) as AudioSource;
        }

        protected static int CountPlayingVoices() =>
            Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Count(s => s != null && s.isPlaying);

        protected static IEnumerator SampleVoicesFor(float seconds, Action<int> onSample)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                onSample?.Invoke(CountPlayingVoices());
                yield return null;
                elapsed += GameClock.UnscaledDeltaTime;
            }
        }
    }

    public class AudioP2ChamberPlayTests : AudioP2FixtureBase
    {
        protected override string SceneName => "Level_01_Entry";

        [UnityTest]
        public IEnumerator Pause_SuspendsPlaybackAndQueue_ResumeRestores_AndResetClearsQueue()
        {
            yield return LoadAndSettle();
            ChamberMusicDirector dir = ChamberMusicDirector.Active;
            Assert.IsNotNull(dir, "ChamberMusicDirector.Active");
            Assert.IsTrue(dir.Spec.Enabled, "Level_01_Entry should enable ChamberMusicDirector");

            yield return WaitUntil(() => AnySourceAudible(dir), 4f);
            Assert.IsTrue(AnySourceAudible(dir), "Expected audible music bed/voices on Level_01_Entry");

            // Wait for opening motif/phrase notes to populate queue so pause queue freezing is verified.
            yield return WaitUntil(() => dir.Engine.QueuedNotes > 0 || dir.MotifCount > 0, 4f);

            GamePause.Pause();
            yield return null;
            yield return null;

            foreach (AudioSource s in SourcesOf(dir))
                Assert.IsFalse(s.isPlaying, $"Paused AudioSource '{s.name}' should not keep playing");

            int queuedWhilePaused = dir.Engine.QueuedNotes;
            for (int i = 0; i < 8; i++) yield return null;
            Assert.AreEqual(queuedWhilePaused, dir.Engine.QueuedNotes, "Queued notes must not drain while paused");

            GamePause.Resume();
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(AnySourceAudible(dir), "Music should resume after GamePause.Resume()");

            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > 0 && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.25f);
            Assert.AreEqual(0, dir.Engine.QueuedNotes, "Puzzle reset must clear pending note queue");
        }

        [UnityTest]
        public IEnumerator MusicVolumeZero_SilencesAllDirectorSourcesWithin03Seconds()
        {
            yield return LoadAndSettle();
            ChamberMusicDirector dir = ChamberMusicDirector.Active;
            Assert.IsNotNull(dir, "ChamberMusicDirector.Active");

            yield return WaitUntil(() => AnySourceAudible(dir), 4f);
            Assert.IsTrue(AnySourceAudible(dir), "Expected audible music before mute");

            GameSettings.SetMusicVolume(0f);
            yield return WaitSeconds(0.25f);
            AssertAllSourcesSilent(dir, "Ch1-3 ChamberMusicDirector muted");
        }
    }

    public class AudioP2SchoolPlayTests : AudioP2FixtureBase
    {
        protected override string SceneName => "Level_C4_School";

        [UnityTest]
        public IEnumerator MusicVolumeZero_SilencesAllDirectorSourcesWithin03Seconds()
        {
            yield return LoadAndSettle();
            SchoolMusicDirector dir = SchoolMusicDirector.Active;
            Assert.IsNotNull(dir, "SchoolMusicDirector.Active");

            yield return WaitUntil(() => AnySourceAudible(dir), 4f);
            Assert.IsTrue(AnySourceAudible(dir), "Expected audible Ch4 music before mute");

            GameSettings.SetMusicVolume(0f);
            yield return WaitSeconds(0.25f);
            AssertAllSourcesSilent(dir, "Ch4 SchoolMusicDirector muted");
        }
    }

    public class AudioP2MonumentPlayTests : AudioP2FixtureBase
    {
        protected override string SceneName => "Level_C5_Monument";

        [UnityTest]
        public IEnumerator MusicVolumeZero_SilencesAllDirectorSourcesWithin03Seconds()
        {
            yield return LoadAndSettle();
            MonumentMusicDirector dir = MonumentMusicDirector.Active;
            Assert.IsNotNull(dir, "MonumentMusicDirector.Active");

            yield return WaitUntil(() => AnySourceAudible(dir), 4f);
            Assert.IsTrue(AnySourceAudible(dir), "Expected audible Ch5 music before mute");

            GameSettings.SetMusicVolume(0f);
            yield return WaitSeconds(0.25f);
            AssertAllSourcesSilent(dir, "Ch5 MonumentMusicDirector muted");
        }
    }

    public class AudioP2SnowInnPlayTests : AudioP2FixtureBase
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        [UnityTest]
        public IEnumerator MusicVolumeZero_SilencesAllLoopsIncludingSteamSnowfallAndOnsen_AndVerify64Voices()
        {
            yield return LoadAndSettle();
            SnowInnMusicDirector dir = SnowInnMusicDirector.Active;
            Assert.IsNotNull(dir, "SnowInnMusicDirector.Active");

            int realVoices = AudioSettings.GetConfiguration().numRealVoices;
            Assert.AreEqual(64, realVoices, "AudioManager real voice count must be 64");

            AudioSource snowfall = FieldSource(dir, "m_SnowfallSource");
            AudioSource onsen = FieldSource(dir, "m_OnsenSource");
            Assert.IsNotNull(snowfall, "m_SnowfallSource");
            Assert.IsNotNull(onsen, "m_OnsenSource");

            int peakVoices = 0;
            void RecordPeak(int count) { if (count > peakVoices) peakVoices = count; }

            // 1. Dusk: bed + voices
            yield return WaitUntil(() =>
            {
                RecordPeak(CountPlayingVoices());
                return AnySourceAudible(dir);
            }, 4f);
            yield return SampleVoicesFor(0.8f, RecordPeak);
            Assert.IsTrue(AnySourceAudible(dir), "Ch6 Dusk music should play before mute");

            GameSettings.SetMusicVolume(0f);
            yield return WaitSeconds(0.25f);
            AssertAllSourcesSilent(dir, "Ch6 Dusk muted");

            // 2. Night: snowfall + bed + voices
            GameSettings.SetMusicVolume(1f);
            Assert.IsTrue(Puzzle.RequestActSwitch(1, "Socket_UP_01"), "Switch to Night act");
            yield return WaitUntil(() =>
            {
                RecordPeak(CountPlayingVoices());
                return ActDirector.CurrentActId == "night" && Puzzle.State == PuzzleState.Playing && Puzzle.FadeAlpha <= 0f;
            }, 8f);
            yield return WaitUntil(() =>
            {
                RecordPeak(CountPlayingVoices());
                return snowfall.isPlaying && snowfall.volume > 1e-4f;
            }, 4f);
            yield return SampleVoicesFor(0.8f, RecordPeak);
            Assert.IsTrue(snowfall.isPlaying && snowfall.volume > 1e-4f, "Ch6 Night snowfall should play before mute");

            GameSettings.SetMusicVolume(0f);
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(!snowfall.isPlaying || snowfall.volume <= 1e-4f,
                $"Ch6 Night snowfall did not mute within 0.25s (volume={snowfall.volume:F5})");
            AssertAllSourcesSilent(dir, "Ch6 Night muted");

            // 3. Dawn (Room_BATH): onsen water + bed + voices
            GameSettings.SetMusicVolume(1f);
            Assert.IsTrue(Puzzle.RequestActSwitch(2, "Socket_BATH_01"), "Switch to Dawn act");
            yield return WaitUntil(() =>
            {
                RecordPeak(CountPlayingVoices());
                return ActDirector.CurrentActId == "dawn" && Puzzle.State == PuzzleState.Playing && Puzzle.FadeAlpha <= 0f;
            }, 8f);
            yield return WaitUntil(() =>
            {
                RecordPeak(CountPlayingVoices());
                return onsen.isPlaying && onsen.volume > 1e-4f;
            }, 4f);
            yield return SampleVoicesFor(1.0f, RecordPeak);
            Assert.IsTrue(onsen.isPlaying && onsen.volume > 1e-4f, "Ch6 Dawn onsen should play before mute");

            GameSettings.SetMusicVolume(0f);
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(!onsen.isPlaying || onsen.volume <= 1e-4f,
                $"Ch6 Dawn onsen did not mute within 0.25s (volume={onsen.volume:F5})");
            AssertAllSourcesSilent(dir, "Ch6 Dawn muted");

            Debug.Log($"[AudioP2] Ch6 numRealVoices={realVoices} peakPlayingVoices={peakVoices}");
            Assert.Greater(peakVoices, 0, "Expected playing AudioSources across Ch6 acts");
            Assert.LessOrEqual(peakVoices, realVoices, "Playing AudioSources exceeded 64-voice ceiling");
        }
    }

    public class AudioP2SnowInnSteamPlayTests : AudioP2FixtureBase
    {
        protected override string SceneName => SandboxSnowInnMeltAutoplay.Id;

        [UnityTest]
        public IEnumerator MusicVolumeZero_ImmediatelySilencesSteamAirLoop()
        {
            yield return LoadAndSettle();
            SnowInnMusicDirector dir = SnowInnMusicDirector.Active;
            Assert.IsNotNull(dir, "SnowInnMusicDirector.Active");
            AudioSource steam = FieldSource(dir, "m_SteamAirSource");
            Assert.IsNotNull(steam, "m_SteamAirSource");

            yield return WalkThrough(SandboxSnowInnMeltAutoplay.BeyondP02, Traversal.TraversalCount + 1, 10f);
            yield return ConnectByInput("Socket_R_01", "Socket_P_01");

            yield return WaitUntil(() => steam.isPlaying && steam.volume > 1e-4f, 4f);
            Assert.IsTrue(steam.isPlaying && steam.volume > 1e-4f, "Ch6 steam air loop should play when steam flows");

            GameSettings.SetMusicVolume(0f);
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(!steam.isPlaying || steam.volume <= 1e-4f,
                $"Ch6 steam air did not mute within 0.25s (volume={steam.volume:F5})");
            AssertAllSourcesSilent(dir, "Ch6 Steam muted");
        }
    }
}
