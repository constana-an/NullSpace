using System.Collections;
using NullSpace.Audio;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 6 「雪宿」 audio smoke test (<c>Ch6_Music_Plan_v0.1.md</c> §5):
    /// verifies SnowInnMusicDirector starts in dusk, crossfades decks and fires transition motifs once on act switches,
    /// and that <c>Level_C6_SnowInn</c> binds its mood and director without spawning <c>ChamberMusicDirector</c>.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Ch6AudioPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_SnowInn_Acts_01";

        [UnityTest]
        public IEnumerator ActSwitches_CrossfadeBedDecks_AndFireTransitionMotifOnce()
        {
            yield return LoadAndSettle();

            SnowInnMusicDirector music = SnowInnMusicDirector.Active;
            Assert.IsNotNull(music, "SnowInnMusicDirector attached in SnowInn act sandbox");
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.DuskMajor, music.CurrentPalette);

            // Wait past the opening hook delay (~1.25 s).
            yield return WaitUntil(() => music.MotifCount >= 1, 4f);
            Assert.AreEqual("ChapterOpeningHook", music.LastMotif);
            int motifsBeforeNight = music.MotifCount;

            // Switch dusk -> night.
            Assert.IsTrue(Puzzle.RequestActSwitch(1, "B_01"));
            yield return WaitUntil(() => ActDirector.CurrentActId == "night" && Puzzle.State == PuzzleState.Playing
                                         && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.NightDorian, music.CurrentPalette);
            Assert.Less(music.DeckBlend, 1f, "bed decks are actively crossfading on act switch");
            Assert.AreEqual(motifsBeforeNight + 2, music.MotifCount, "NightfallTransition + NightOpening fired once");
            Assert.AreEqual("NightOpening", music.LastMotif);
            Assert.Greater(music.Engine.ActiveVoices + music.Engine.QueuedNotes, 0, "transition + opening notes in flight");

            // Switch night -> dawn.
            int motifsBeforeDawn = music.MotifCount;
            Assert.IsTrue(Puzzle.RequestActSwitch(2, "C_01"));
            yield return WaitUntil(() => ActDirector.CurrentActId == "dawn" && Puzzle.State == PuzzleState.Playing
                                         && !Puzzle.ResetPending && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual(SnowInnMusicDirector.PaletteId.DawnLydian, music.CurrentPalette);
            Assert.Less(music.DeckBlend, 1f, "bed decks crossfade into dawn");
            Assert.AreEqual(motifsBeforeDawn + 2, music.MotifCount, "DawnTransition + DawnOpening fired once");
            Assert.AreEqual("DawnOpening", music.LastMotif);
        }

        [UnityTest]
        public IEnumerator LevelC6SnowInn_UsesSnowInnMusicDirectorAndMood()
        {
            yield return SceneManager.LoadSceneAsync("Level_C6_SnowInn", LoadSceneMode.Single);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Level_C6_SnowInn", AmbientDirector.Instance.CurrentMoodLevelId);
            Assert.IsNotNull(SnowInnMusicDirector.Active);
            Assert.IsNull(ChamberMusicDirector.Active);
            Assert.IsTrue(SoundBank.HasClips(SoundId.OnsenWater));
        }
    }
}
