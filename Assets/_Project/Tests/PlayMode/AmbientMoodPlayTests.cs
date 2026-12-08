using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class AmbientMoodPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_05_Recursion";
        static readonly string[] LevelIds =
        {
            "Level_01_Entry", "Level_02_Rotation", "Level_03_Connection",
            "Level_04_Gravity", "Level_05_Recursion", "Level_06_Outside"
        };
        const float Tolerance = 1e-5f;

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
                foreach (AmbientDirector director in Object.FindObjectsByType<AmbientDirector>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Object.DestroyImmediate(director.gameObject);
            }
        }

        static Dictionary<string, LevelAudioMood> ShippedTable()
        {
            TextAsset asset = Resources.Load<TextAsset>(LevelAudioMoods.ResourcePath);
            Assert.IsNotNull(asset, "shipped Resources/LevelAudioMoods.json");
            return LevelAudioMoods.Parse(asset.text);
        }

        static IEnumerator LoadMoodScene(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
        }

        static AudioSource[] AssertMoodAndLoops(AmbientDirector director, string id, LevelAudioMood expected)
        {
            Assert.IsNotNull(director, "scene load creates the ambient director");
            Assert.AreEqual(1, Object.FindObjectsByType<AmbientDirector>(
                FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "one persistent director");
            Assert.AreEqual(id, director.CurrentMoodLevelId);
            Assert.AreEqual(expected, director.CurrentMood, "all mood fields, including fade-in, match the table");
            float wholeCycleHz = Mathf.Round(expected.DroneHz * 8f) / 8f;
            Assert.AreEqual(wholeCycleHz, director.DroneHz, Tolerance, "whole cycles per 8-second loop");
            Assert.AreEqual(expected.WindCutoffHz, director.WindCutoffHz, Tolerance);
            Assert.AreEqual(expected.DroneGain, director.DroneGainTarget, Tolerance);
            Assert.AreEqual(expected.WindGain, director.WindGainTarget, Tolerance);

            AudioSource[] sources = director.GetComponentsInChildren<AudioSource>(includeInactive: true);
            Assert.AreEqual(2, sources.Length, "no third source, including inactive sources");
            CollectionAssert.AreEquivalent(new[] { "AmbientDrone", "AmbientWind" },
                sources.Select(s => s.clip != null ? s.clip.name : "missing").ToArray());
            foreach (AudioSource source in sources)
            {
                Assert.IsTrue(source.enabled && source.gameObject.activeInHierarchy);
                Assert.IsTrue(source.loop);
                Assert.AreEqual(44100, source.clip.frequency, source.clip.name);
                Assert.AreEqual(8 * 44100, source.clip.samples, source.clip.name + " exact 8-second sample count");
                Assert.AreEqual(8f, source.clip.length, Tolerance, source.clip.name);
            }
            AssertCurrentClip(director, "m_DroneClip", sources.Single(s => s.clip.name == "AmbientDrone").clip);
            AssertCurrentClip(director, "m_WindClip", sources.Single(s => s.clip.name == "AmbientWind").clip);
            // Stable role order lets callers verify that each layer keeps its own original source.
            return sources.OrderBy(s => s.clip.name).ToArray();
        }

        static void AssertCurrentClip(AmbientDirector director, string fieldName, AudioClip expected)
        {
            FieldInfo field = typeof(AmbientDirector).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, fieldName + " inspection hook");
            Assert.AreSame(expected, field.GetValue(director), fieldName + " points to the current source clip");
        }

        [Exhaustive] // 32 s (audit 2026-12-08)
        [UnityTest]
        public IEnumerator AllSixLevels_ApplyTheirTableMood_AndKeepExactNamedEightSecondLoops()
        {
            Dictionary<string, LevelAudioMood> moods = ShippedTable();
            foreach (string id in LevelIds)
            {
                yield return LoadMoodScene(id);
                AssertMoodAndLoops(Object.FindAnyObjectByType<AmbientDirector>(), id, moods[id]);
            }
        }

        [UnityTest]
        public IEnumerator Level01To02To01_ReusesTheSameDirectorAndTwoLayerSources()
        {
            Dictionary<string, LevelAudioMood> moods = ShippedTable();
            yield return LoadMoodScene(LevelIds[0]);
            AmbientDirector director = Object.FindAnyObjectByType<AmbientDirector>();
            AudioSource[] original = AssertMoodAndLoops(director, LevelIds[0], moods[LevelIds[0]]);
            AudioClip firstWind = original.Single(s => s.clip.name == "AmbientWind").clip;
            foreach (string id in new[] { LevelIds[1], LevelIds[0] })
            {
                yield return LoadMoodScene(id);
                Assert.AreSame(director, Object.FindAnyObjectByType<AmbientDirector>());
                AudioSource[] current = AssertMoodAndLoops(director, id, moods[id]);
                CollectionAssert.AreEqual(original, current, "same source for each layer across scene loads");
                if (id == LevelIds[1])
                    Assert.AreNotSame(firstWind, current.Single(s => s.clip.name == "AmbientWind").clip,
                        "02's different wind cutoff replaces the clip on the original wind source");
            }
        }

        [UnityTest]
        public IEnumerator MainMenu_AfterANonBaselineLevel_RestoresBaselineMoodWithoutStackingSources()
        {
            yield return LoadAndSettle();
            AmbientDirector director = Object.FindAnyObjectByType<AmbientDirector>();
            AudioSource[] original = AssertMoodAndLoops(director, SceneName, ShippedTable()[SceneName]);
            yield return LoadMoodScene(LevelSequence.MainMenuScene);
            Assert.AreSame(director, Object.FindAnyObjectByType<AmbientDirector>());
            Assert.IsNull(director.CurrentMoodLevelId);
            CollectionAssert.AreEqual(original, AssertMoodAndLoops(director, null, LevelAudioMood.Baseline));
        }

        [UnityTest]
        public IEnumerator ResetPuzzleByKey_KeepsNonBaselineMoodClipsAndTwoSources()
        {
            yield return LoadAndSettle();
            AmbientDirector director = Object.FindAnyObjectByType<AmbientDirector>();
            LevelAudioMood expected = ShippedTable()[SceneName];
            AudioSource[] original = AssertMoodAndLoops(director, SceneName, expected);
            AudioClip[] clips = original.Select(s => s.clip).ToArray();
            for (int i = 0; i < 2; i++)
            {
                int before = Puzzle.ResetCount;
                yield return ResetByKey();
                Assert.AreEqual(before + 1, Puzzle.ResetCount, "the real Reset Puzzle action completed");
                Assert.AreSame(director, Object.FindAnyObjectByType<AmbientDirector>());
                AudioSource[] current = AssertMoodAndLoops(director, SceneName, expected);
                CollectionAssert.AreEqual(original, current, "reset keeps both layer sources");
                CollectionAssert.AreEqual(clips, current.Select(s => s.clip).ToArray(), "reset keeps the current loops");
            }
        }

        /// <summary>
        /// 2026-12-02: a chapter 1–3 level gets the JSON-driven chamber score (scene-scoped, configured from its mood row),
        /// plays its opening motif through real voices, and the chapter 4 level keeps its own director instead.
        /// </summary>
        [UnityTest]
        public IEnumerator Chapter1And3Levels_GetTheirChamberScore_Chapter4KeepsSchoolDirector()
        {
            Dictionary<string, LevelAudioMood> moods = ShippedTable();
            foreach (string level in new[] { "Level_05_Recursion", Chapters.ById("ch3").Levels[0] })
            {
                yield return LoadMoodScene(level);
                ChamberMusicDirector chamber = ChamberMusicDirector.Active;
                Assert.IsNotNull(chamber, level + ": chamber director created");
                Assert.AreEqual(level, chamber.LevelId);
                Assert.AreEqual(moods[level].Music, chamber.Spec, level + ": spec from the mood row");
                Assert.AreEqual(SceneManager.GetActiveScene(), chamber.gameObject.scene, "dies with the level scene");
                Assert.AreEqual(1, Object.FindObjectsByType<ChamberMusicDirector>(FindObjectsSortMode.None).Length);
                // The opening waits for a chapter card (ch3 T1 opens its chapter), then ~1.4 s.
                yield return WaitUntil(() => chamber.LastMotif == "Opening", 12f);
                Assert.AreEqual("Opening", chamber.LastMotif, level + ": opening motif");
                Assert.Greater(chamber.Engine.ActiveVoices + chamber.Engine.QueuedNotes, 0, level + ": sampled notes in flight");
            }
            yield return LoadMoodScene("Level_C4_School");
            yield return WaitSeconds(0.5f);
            Assert.IsNull(ChamberMusicDirector.Active, "chapter 4 has no chamber score");
            Assert.AreEqual(0, Object.FindObjectsByType<ChamberMusicDirector>(FindObjectsSortMode.None).Length);
            Assert.IsNotNull(Object.FindAnyObjectByType<SchoolMusicDirector>(), "chapter 4 keeps its own director");
        }
    }
}
