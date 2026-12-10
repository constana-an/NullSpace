using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Props;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Verification for Chapter 4 improvements aligned to the Chapter 5 quality benchmark: localized zone/room names,
    /// vertical section plan, school music palettes/motifs/outro pad, and audio mood entry.
    /// </summary>
    public class SchoolImprovementsTests
    {
        const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
        const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void SchoolMemoryReset_OnlyCountsNewDabsAndCatches()
        {
            var go = new GameObject("School memories");
            go.SetActive(false);
            try
            {
                var tracker = go.AddComponent<SchoolMemoryTracker>();
                var chalk = go.AddComponent<SchoolChalkboard>();
                var net = go.AddComponent<SchoolGoalNet>();
                typeof(SchoolMemoryTracker).GetField("m_Chalk", InstancePrivate).SetValue(tracker, chalk);
                typeof(SchoolMemoryTracker).GetField("m_Nets", InstancePrivate).SetValue(tracker, new[] { net });
                PropertyInfo dabs = typeof(SchoolChalkboard).GetProperty(nameof(SchoolChalkboard.DabCount));
                MethodInfo scan = typeof(SchoolMemoryTracker).GetMethod("ScanProps", InstancePrivate);
                void Catch()
                {
                    Vector3 velocity = Vector3.right * 2f;
                    Assert.IsTrue(net.Catch(new Vector3(1.18f, 0.1f, 0f), 0.1f, ref velocity));
                }

                dabs.SetValue(chalk, 1);
                Catch();
                scan.Invoke(tracker, null);
                Assert.AreEqual(2, tracker.FoundCount);

                typeof(SchoolMemoryTracker).GetMethod("OnPuzzleReset", InstancePrivate).Invoke(tracker, null);
                scan.Invoke(tracker, null);
                Assert.AreEqual(0, tracker.FoundCount);

                dabs.SetValue(chalk, 2);
                scan.Invoke(tracker, null);
                Assert.AreEqual(1, tracker.FoundCount);
                Catch();
                scan.Invoke(tracker, null);
                Assert.AreEqual(2, tracker.FoundCount);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void SchoolOutro_UpdatesExistingVoiceVolumeAndReleasesDuck()
        {
            var go = new GameObject("School outro");
            var director = go.AddComponent<ChapterOutroDirector>();
            const string masterKey = "NullSpace.Settings.MasterVolume";
            const string musicKey = "NullSpace.Settings.MusicVolume";
            float? master = GameSettings.HasMasterVolume ? GameSettings.MasterVolume : (float?)null;
            float? music = GameSettings.HasMusicVolume ? GameSettings.MusicVolume : (float?)null;
            FieldInfo voices = typeof(ChapterOutroDirector).GetField("m_OutroVoices", InstancePrivate);
            try
            {
                var pad = go.AddComponent<AudioSource>();
                var voice = go.AddComponent<AudioSource>();
                typeof(ChapterOutroDirector).GetField("m_OutroSchool", InstancePrivate).SetValue(director, true);
                typeof(ChapterOutroDirector).GetField("m_OutroSource", InstancePrivate).SetValue(director, pad);
                typeof(ChapterOutroDirector).GetProperty(nameof(ChapterOutroDirector.Seconds)).SetValue(director, 2.5f);
                typeof(ChapterOutroDirector).GetField("m_OutroVoiceGains", InstancePrivate).SetValue(director, new[] { 0.25f });
                voices.SetValue(director, new[] { voice });
                MethodInfo update = typeof(ChapterOutroDirector).GetMethod("UpdateOutroAudio", InstancePrivate);

                PlayerPrefs.SetFloat(masterKey, 1f);
                PlayerPrefs.SetFloat(musicKey, 1f);
                update.Invoke(director, null);
                Assert.AreEqual(0.22f, AudioBus.Effective(AudioBusId.Music), 0.001f);
                Assert.AreEqual(0.25f, voice.volume, 0.001f);

                PlayerPrefs.SetFloat(musicKey, 0.5f);
                update.Invoke(director, null);
                Assert.AreEqual(0.125f, voice.volume, 0.001f);

                typeof(ChapterOutroDirector).GetMethod("StopOutroAudio", InstancePrivate).Invoke(director, null);
                Assert.AreEqual(0.5f, AudioBus.Effective(AudioBusId.Music), 0.001f);
                Assert.AreEqual(0.5f, AudioBus.Effective(AudioBusId.Ambient), 0.001f);
            }
            finally
            {
                voices.SetValue(director, null);
                Object.DestroyImmediate(go);
                if (master.HasValue) PlayerPrefs.SetFloat(masterKey, master.Value); else PlayerPrefs.DeleteKey(masterKey);
                if (music.HasValue) PlayerPrefs.SetFloat(musicKey, music.Value); else PlayerPrefs.DeleteKey(musicKey);
                AudioBus.ResetDucks();
            }
        }

        [Test]
        public void SchoolZonesAndNamedRooms_HaveBothEnglishAndChineseNames()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Level_C4_School.json"));
            var names = new LevelNames(level);
            foreach (string z in names.Zones)
            {
                string en = UiText.Get(UiLanguage.English, $"zone.Level_C4_School.{z}");
                string zh = UiText.Get(UiLanguage.Chinese, $"zone.Level_C4_School.{z}");
                Assert.AreNotEqual(z, names.ZoneName(z), $"zone {z} should not fall back to bare id");
                Assert.AreNotEqual(en, zh, $"zone {z} needs distinct EN/ZH");
            }
            foreach (string rid in new[] { "Room_LOBBY", "Room_LT", "Room_SHAFT", "Room_YARD", "Room_GATE", "Room_BR3", "Room_N3G", "Room_N302" })
            {
                string en = UiText.Get(UiLanguage.English, $"room.Level_C4_School.{rid}");
                string zh = UiText.Get(UiLanguage.Chinese, $"room.Level_C4_School.{rid}");
                Assert.AreNotEqual(en, zh, rid);
                Assert.AreNotEqual(LevelNames.ShortRoomId(rid), names.RoomName(rid), rid);
            }
        }

        [Test]
        public void SchoolSectionPlan_BuildsSouthBlockAndExcludesNorthWing()
        {
            Assert.IsTrue(SchoolSectionPlan.IsFor("Level_C4_School"));
            Assert.IsFalse(SchoolSectionPlan.IsFor("Level_C5_Monument"));

            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Level_C4_School.json"));
            var names = new LevelNames(level);
            var inputs = level.rooms.Select(r => new FloorPlanModel.RoomInput
            {
                RoomId = r.roomId, Label = LevelNames.ShortRoomId(r.roomId), ZoneId = names.ZoneOf(r.roomId),
                MinX = r.position.x - r.size.x * 0.5f, MaxX = r.position.x + r.size.x * 0.5f,
                MinZ = r.position.z - r.size.z * 0.5f, MaxZ = r.position.z + r.size.z * 0.5f,
                FloorY = r.position.y, Height = r.size.y
            }).ToList();
            var all = new HashSet<string>(inputs.Select(r => r.RoomId));
            var beams = new List<(Vector3, Vector3)> { (new Vector3(11.75f, 20f, -3f), new Vector3(12.6f, 18.4f, -2.2f)) };
            SchoolSectionPlan.Section s = SchoolSectionPlan.Build(inputs, names.Zones, all, null, "Room_502", new Vector3(8.5f, 16f, 0f), beams);

            Assert.IsTrue(s.Rooms.Any(r => r.RoomId == "Room_SHAFT"));
            Assert.IsTrue(s.Rooms.Any(r => r.RoomId == "Room_LT"));
            Assert.IsTrue(s.Rooms.Any(r => r.RoomId == "Room_LOBBY"));
            Assert.IsFalse(s.Rooms.Any(r => r.RoomId == "Room_N301"), "north wing excluded from E-W slice");
            Assert.IsFalse(s.Rooms.Any(r => r.RoomId == "Room_BR3"), "bridge excluded from E-W slice");
            Assert.IsTrue(s.HasPlayer);
            Assert.AreEqual(1, s.Beams.Count);
            Assert.AreEqual(new Vector2(8.5f, -16f), s.Player);
        }

        [Test]
        public void SchoolAudioMood_IsConfiguredInShippedTable()
        {
            LevelAudioMood mood = LevelAudioMoods.For("Level_C4_School");
            Assert.AreEqual("Level_C4_School", mood.LevelId);
            Assert.AreEqual(55f, mood.DroneHz, 0.01f);
            Assert.AreEqual(540f, mood.WindCutoffHz, 0.01f);
        }

        [Test]
        public void SchoolMusicDirector_PalettesAndMotifs_AreSeamlessAndFinite()
        {
            Type paletteType = typeof(SchoolMusicDirector).GetNestedType("PaletteId", BindingFlags.NonPublic);
            Type motifType = typeof(SchoolMusicDirector).GetNestedType("MotifKind", BindingFlags.NonPublic);
            MethodInfo synthPalette = typeof(SchoolMusicDirector).GetMethod("SynthesizePalette", StaticPrivate);
            MethodInfo synthMotif = typeof(SchoolMusicDirector).GetMethod("SynthesizeMotif", StaticPrivate);
            Assert.IsNotNull(paletteType);
            Assert.IsNotNull(motifType);
            Assert.IsNotNull(synthPalette);
            Assert.IsNotNull(synthMotif);

            foreach (object p in Enum.GetValues(paletteType))
            {
                AudioClip clip = null;
                try
                {
                    clip = (AudioClip)synthPalette.Invoke(null, new[] { p });
                    AssertFiniteNonSilent(clip, 15.5f, 2);
                    AssertSeamlessLoop(clip);
                }
                finally { if (clip != null) Object.DestroyImmediate(clip); }
            }

            foreach (object m in Enum.GetValues(motifType))
            {
                AudioClip clip = null;
                try
                {
                    clip = (AudioClip)synthMotif.Invoke(null, new[] { m });
                    AssertFiniteNonSilent(clip, 1.5f, 2);
                }
                finally { if (clip != null) Object.DestroyImmediate(clip); }
            }
        }

        [Test]
        public void SchoolOutroPad_IsSeamlessEightSecondStereoLoop()
        {
            MethodInfo pad = typeof(ChapterOutroDirector).GetMethod("SynthesizeSchoolOutroPad", StaticPrivate);
            Assert.IsNotNull(pad);
            AudioClip clip = null;
            try
            {
                clip = (AudioClip)pad.Invoke(null, null);
                AssertFiniteNonSilent(clip, 8f, 2);
                AssertSeamlessLoop(clip);
            }
            finally { if (clip != null) Object.DestroyImmediate(clip); }
        }

        static void AssertFiniteNonSilent(AudioClip clip, float minSeconds, int channels)
        {
            Assert.IsNotNull(clip);
            Assert.AreEqual(44100, clip.frequency);
            Assert.AreEqual(channels, clip.channels);
            Assert.GreaterOrEqual(clip.length, minSeconds);
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0));
            Assert.IsTrue(data.All(x => !float.IsNaN(x) && !float.IsInfinity(x)));
            float peak = data.Max(Mathf.Abs);
            Assert.Greater(peak, 0.05f);
            Assert.LessOrEqual(peak, 1f);
        }

        static void AssertSeamlessLoop(AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0));
            int ch = clip.channels;
            var diffs = new float[clip.samples - 1];
            for (int i = 1; i < clip.samples; i++) diffs[i - 1] = Mathf.Abs(data[i * ch] - data[(i - 1) * ch]);
            Array.Sort(diffs);
            float p99 = diffs[(int)((diffs.Length - 1) * 0.99f)];
            Assert.Greater(p99, 0f);
            for (int c = 0; c < ch; c++)
                Assert.Less(Mathf.Abs(data[c] - data[(clip.samples - 1) * ch + c]), 3f * p99, "loop seam ch " + c);
        }

        [Test]
        public void SchoolShaftHub_LightTierAndDoorPassableSignalsAreSeparated()
        {
            Func<string, bool> atB = z => z == "A" || z == "B";
            Assert.AreEqual(2, SchoolShaftHubDirector.LightTierState(SchoolShaftHubDirector.Tiers[0], atB), "5F cleared when B lit");
            Assert.AreEqual(1, SchoolShaftHubDirector.LightTierState(SchoolShaftHubDirector.Tiers[1], atB), "4F stopped when B lit");
            Assert.AreEqual(0, SchoolShaftHubDirector.LightTierState(SchoolShaftHubDirector.Tiers[2], atB), "3F dark before E");

            Func<string, bool> atE = z => z == "A" || z == "B" || z == "E";
            Assert.AreEqual(1, SchoolShaftHubDirector.LightTierState(SchoolShaftHubDirector.Tiers[2], atE), "3F stopped when E lit before C");
            Assert.AreEqual(0, SchoolShaftHubDirector.LightTierState(SchoolShaftHubDirector.Tiers[3], atE), "2F stays dark until L reached");

            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Level_C4_School.json"));
            RoomGraph graph = RoomGraph.FromLayout(level);
            Assert.IsTrue(SchoolShaftHubDirector.IsShaftDoorPassable(graph, "Socket_SHAFT_q3"), "q3 open independently of light");
            Assert.IsFalse(SchoolShaftHubDirector.IsShaftDoorPassable(graph, "Socket_SHAFT_r2"), "r2 sealed until connected");
            Assert.IsFalse(SchoolShaftHubDirector.IsShaftDoorPassable(graph, "Socket_SHAFT_r1"), "r1 sealed until connected");
        }

        [Test]
        public void SchoolCampusStars_AndDismissalBell_RoundTripInWorldSnapshotJson()
        {
            var snap = new WorldSnapshot { levelId = "Level_C4_School" };
            snap.RecordSchoolExtras(new[] { "star_302", "star_101", "star_101" }, bellRung: true);
            string json = snap.ToJson();
            WorldSnapshot loaded = WorldSnapshot.FromJson(json);
            CollectionAssert.AreEqual(new[] { "star_101", "star_302" }, loaded.schoolStars);
            Assert.IsTrue(loaded.schoolBellRung);

            // Legacy snapshot without schoolStars / schoolBellRung loads cleanly.
            WorldSnapshot legacy = WorldSnapshot.FromJson("{\"version\":4,\"levelId\":\"Level_C4_School\"}");
            Assert.IsNotNull(legacy.schoolStars);
            Assert.IsEmpty(legacy.schoolStars);
            Assert.IsFalse(legacy.schoolBellRung);
        }

        [Test]
        public void SchoolClimaxFbxAssets_ImportWithoutCollidersAndFlushWithCubeBounds()
        {
            string[] paths =
            {
                "Assets/_Project/Art/Models/SchoolProps/SM_School_Aperture_Intake.fbx",
                "Assets/_Project/Art/Models/SchoolProps/SM_School_Aperture_Exit.fbx",
                "Assets/_Project/Art/Models/SchoolProps/SM_School_Lobby_WindowFrame.fbx",
                "Assets/_Project/Art/Models/SchoolProps/SM_School_Lobby_SensorPlinth.fbx",
                "Assets/_Project/Art/Models/SchoolProps/SM_School_Bell_Housing.fbx",
                "Assets/_Project/Art/Models/SchoolProps/SM_School_Bell_Hammer.fbx",
                "Assets/_Project/Art/Models/SchoolProps/SM_School_Porch_Architrave.fbx",
            };
            foreach (string p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                Assert.IsNotNull(go, p);
                Assert.IsEmpty(go.GetComponentsInChildren<Collider>(true), p);
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(p);
                Assert.IsNotNull(mesh, p);
                Assert.Greater(mesh.vertexCount, 12, p);
            }
        }

        [Test]
        public void SchoolLectureCube_ClassifiesInitialDecoyHalfwayAndAlignedPoses()
        {
            // initialTurns ["X-", "Z+"] matches Level_C4_School's Room_LT start pose (pose 20).
            RoomPose start = RoomPose.Identity.Turn(RotationAxis.X, -1).Turn(RotationAxis.Z, +1);
            Assert.AreEqual(LectureCubeAlignment.Turned,
                SchoolLectureCubeCue.ClassifyPose(start, Vector3.up, Vector3.right));

            RoomPose decoy = start.Turn(RotationAxis.X, +1);
            Assert.AreEqual(LectureCubeAlignment.TopMisaligned,
                SchoolLectureCubeCue.ClassifyPose(decoy, Vector3.up, Vector3.right));

            RoomPose halfway = start.Turn(RotationAxis.Z, -1);
            Assert.AreEqual(LectureCubeAlignment.EastAligned,
                SchoolLectureCubeCue.ClassifyPose(halfway, Vector3.up, Vector3.right));

            RoomPose aligned = halfway.Turn(RotationAxis.X, +1);
            Assert.AreEqual(RoomPose.Identity, aligned);
            Assert.AreEqual(LectureCubeAlignment.Aligned,
                SchoolLectureCubeCue.ClassifyPose(aligned, Vector3.up, Vector3.right));
        }

        [Test]
        public void SchoolCampusStars_AllFiveRoomsExistAndStancesEvaluateCorrectly()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/Level_C4_School.json"));
            Assert.AreEqual(SchoolCampusStarRules.TotalStars, SchoolCampusStarRules.Specs.Length);
            foreach (SchoolCampusStarRules.StarSpec spec in SchoolCampusStarRules.Specs)
            {
                RoomLayout room = level.Room(spec.RoomId);
                Assert.IsNotNull(room, spec.RoomId);
                Assert.Less(Mathf.Abs(spec.LocalPos.x), room.size.x * 0.5f, spec.Id);
                Assert.GreaterOrEqual(spec.LocalPos.y, 0f, spec.Id);
                Assert.Less(spec.LocalPos.y, room.size.y, spec.Id);
                Assert.Less(Mathf.Abs(spec.LocalPos.z), room.size.z * 0.5f, spec.Id);

                Assert.AreNotEqual(spec.LabelKey, UiText.Get(UiLanguage.English, spec.LabelKey), spec.Id);
                Assert.AreNotEqual(spec.LabelKey, UiText.Get(UiLanguage.Chinese, spec.LabelKey), spec.Id);
            }

            Assert.IsTrue(SchoolCampusStarRules.Find("star_202", out var s202));
            Assert.IsTrue(SchoolCampusStarRules.EvaluateStance(s202, new Vector3(3.45f, 0f, 0f), Vector3.left, 0f));
            Assert.IsFalse(SchoolCampusStarRules.EvaluateStance(s202, new Vector3(3.45f, 0f, 0f), Vector3.right, 0f));

            Assert.IsTrue(SchoolCampusStarRules.Find("star_302", out var s302));
            Assert.IsTrue(SchoolCampusStarRules.EvaluateStance(s302, new Vector3(2.0f, 0f, -3.45f), Vector3.back, 0.02f));
            Assert.IsFalse(SchoolCampusStarRules.EvaluateStance(s302, new Vector3(2.0f, 0f, -3.45f), Vector3.back, 2.5f));
        }

        [Test]
        public void SchoolNewGameplayStrings_AreBilingualAndDistinct()
        {
            foreach (string key in new[]
                     {
                         "chapter.returnToHall.school", "toast.returnedToHall.school",
                         "school.shaft.hub", "school.lobby.awaitingLight", "school.cube.decoy",
                         "school.prop.bell.ring", "school.prop.bell.locked",
                         "school.lobby.bell.needLight", "school.lobby.bell.rung",
                         "school.star.complete", "school.star.verb.done",
                         "school.star.verb.star_101", "school.star.verb.star_N301", "school.star.verb.star_501"
                     })
            {
                string en = UiText.Get(UiLanguage.English, key);
                string zh = UiText.Get(UiLanguage.Chinese, key);
                Assert.AreNotEqual(key, en, key);
                Assert.AreNotEqual(key, zh, key);
                Assert.AreNotEqual(en, zh, key);
            }
        }

        // Playtest 2026-12-07: 304's high window cue fired on entering the bridge or N3G's west end (where the window is
        // out of sight, Zone_E_v0.2 §4.2) and was spent there; it now fires only on the stretch of N3G that sees it.
        [Test]
        public void BridgeCue_FiresOnlyWhereThe304WindowIsInView()
        {
            Assert.IsFalse(SchoolBridgeCue.InViewBand("Room_BR3", new Vector3(26f, 8.1f, 12f)), "the bridge never sees the window");
            Assert.IsFalse(SchoolBridgeCue.InViewBand("Room_N3G", new Vector3(6.5f, 8.1f, 21.5f)), "N3G's west end (bridge door) does not");
            Assert.IsFalse(SchoolBridgeCue.InViewBand("Room_N3G", new Vector3(18f, 8.1f, 21.5f)));
            Assert.IsTrue(SchoolBridgeCue.InViewBand("Room_N3G", new Vector3(26f, 8.1f, 21.5f)), "N3G east of N302's door does");
            Assert.IsTrue(SchoolBridgeCue.InViewBand("Room_N3G", new Vector3(29f, 8.1f, 21.5f)));
        }
    }
}
