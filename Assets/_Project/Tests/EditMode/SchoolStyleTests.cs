using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 4 school look (School_v1, ArtBible/Chapter4_School_Direction.md): hash parity with the Blender
    /// compiler, the presentation contract (no colliders), the stale-asset fallback and style resolution.</summary>
    public class SchoolStyleTests
    {
        const string Level = "Level_C4_School";
        static string LevelJson => $"{LevelSceneGenerator.LevelsFolder}/{Level}.json";
        static string ScenePath => $"Assets/_Project/Scenes/{Level}.unity";

        static string Python(params string[] args)
        {
            var psi = new ProcessStartInfo("/usr/bin/env", "python3 " + string.Join(" ", args.Select(a => $"\"{a}\"")))
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            };
            try
            {
                using Process p = Process.Start(psi);
                string output = p.StandardOutput.ReadToEnd().Trim();
                p.WaitForExit(30000);
                return p.ExitCode == 0 ? output : null;
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        [TestCase("Room_502")]
        [TestCase("Room_G5")]
        [TestCase("Exterior")]
        public void InputHash_MatchesThePythonCompiler(string roomId)
        {
            string py = Python("Tools/Blender/school/shash.py", LevelJson, roomId);
            Assume.That(py, Is.Not.Null, "python3 not available");
            string cs = roomId == "Exterior" ? SchoolCompiledRoom.ExteriorHashOf(LevelJson) : SchoolCompiledRoom.HashOf(LevelJson, roomId);
            Assert.AreEqual(py, cs);
        }

        [Test]
        public void InputHash_ChangesWithTheLevelJsonAndTheRoom()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "school_hash_test.json");
            File.WriteAllText(tmp, File.ReadAllText(LevelJson) + " ");
            try
            {
                Assert.AreNotEqual(SchoolCompiledRoom.HashOf(LevelJson, "Room_502"), SchoolCompiledRoom.HashOf(tmp, "Room_502"));
                Assert.AreNotEqual(SchoolCompiledRoom.HashOf(LevelJson, "Room_502"), SchoolCompiledRoom.HashOf(LevelJson, "Room_503"));
                // CRLF and LF level files hash the same (the Python side folds CRLF too)
                File.WriteAllText(tmp, File.ReadAllText(LevelJson).Replace("\n", "\r\n"));
                Assert.AreEqual(SchoolCompiledRoom.HashOf(LevelJson, "Room_502"), SchoolCompiledRoom.HashOf(tmp, "Room_502"));
            }
            finally { File.Delete(tmp); }
        }

        [Test]
        public void StaleOrIncompleteAsset_IsRejectedWithAReason()
        {
            string dir = Path.Combine(Path.GetTempPath(), "school_stale_test");
            Directory.CreateDirectory(dir);
            try
            {
                Assert.IsFalse(SchoolCompiledRoom.TryLoad(dir, LevelJson, "Room_502", out _, out string none));
                Assert.IsNull(none, "no manifest = no asset, not an error");
                File.WriteAllText(Path.Combine(dir, "manifest.json"), "{\"hash\": \"deadbeef\"}");
                Assert.IsFalse(SchoolCompiledRoom.TryLoad(dir, LevelJson, "Room_502", out _, out string stale));
                StringAssert.Contains("stale", stale);
                File.WriteAllText(Path.Combine(dir, "manifest.json"), $"{{\"hash\": \"{SchoolCompiledRoom.HashOf(LevelJson, "Room_502")}\"}}");
                Assert.IsFalse(SchoolCompiledRoom.TryLoad(dir, LevelJson, "Room_502", out _, out string missing));
                StringAssert.Contains("Room.fbx", missing);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void TheSchoolLevel_ResolvesToSchoolV1()
        {
            Assert.AreEqual(SchoolLevelStyle.StyleName, LevelStyleResolver.StyleNameFor(Level));
            CollectionAssert.Contains(LevelStyleResolver.StyleNames, SchoolLevelStyle.StyleName);
            Assert.IsInstanceOf<SchoolLevelStyle>(LevelPresentationBuilder.LoadStyles()(Level));
        }

        [Test]
        public void CompiledModels_ImportWithoutCollidersOrMaterials()
        {
            string[] models = Directory.Exists(SchoolLevelStyle.CompiledFolder)
                ? Directory.GetFiles(SchoolLevelStyle.CompiledFolder, "*.fbx", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).ToArray()
                : new string[0];
            Assume.That(models, Is.Not.Empty, "no compiled school rooms");
            foreach (string path in models)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(go, path);
                Assert.IsEmpty(go.GetComponentsInChildren<Collider>(true), path);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(ModelImporterMaterialImportMode.None, mi.materialImportMode, path);
            }
            foreach (string path in Directory.GetFiles(SchoolLevelStyle.CompiledFolder, "Light.exr", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.IsFalse(ti.sRGBTexture, path);
                Assert.AreEqual(TextureImporterFormat.BC6H, ti.GetPlatformTextureSettings("Standalone").format, path);
            }
        }

        /// <summary>The generated scene (Tools/verify.sh generates before EditMode): compiled shells and the exterior carry
        /// no collider; a compiled room hides the base walls, a room without a compiled asset keeps them.</summary>
        [Test]
        public void GeneratedScene_CompiledRoomsReplaceTheBaseShellWithoutColliders()
        {
            Assume.That(File.Exists(ScenePath), "scene not generated");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var shells = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == SchoolLevelStyle.ShellName || t.name == SchoolLevelStyle.ExteriorRootName).ToList();
                Assume.That(shells, Is.Not.Empty, "no compiled school asset is fresh");
                foreach (Transform s in shells)
                    Assert.IsEmpty(s.GetComponentsInChildren<Collider>(true), s.name);
                foreach (var shell in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == SchoolLevelStyle.ShellName))
                {
                    Transform room = shell.parent.parent;
                    var walls = room.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Wall_")).ToList();
                    Assert.IsNotEmpty(walls, room.name);
                    Assert.IsTrue(walls.All(r => !r.enabled), $"{room.name}: base walls still drawn under the compiled shell");
                }
                var compiledRooms = new HashSet<Transform>(roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == SchoolLevelStyle.ShellName).Select(t => t.parent.parent));
                var plainRoom = roots.SelectMany(r => r.GetComponentsInChildren<NullSpace.Rooms.RoomShell>(true))
                    .Where(r => !r.IsExterior)        // the playground is drawn by the exterior backdrop, no walls to keep
                    .Select(r => r.transform).FirstOrDefault(t => !compiledRooms.Contains(t));
                if (plainRoom != null)
                    Assert.IsTrue(plainRoom.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Wall_")).Any(r => r.enabled),
                        $"{plainRoom.name} has no compiled asset and must keep its base walls");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void Lab401_ClearDoorPlateAndSingleMeshParcel()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true)).ToList();
                Transform socket = objects.Single(t => t.name == "Socket_401_e");
                var plate = socket.Find("Nameplate");
                var cabinet = objects.Single(t => t.name == "Fixture_SchoolCabinet_401_W01" && t.GetComponent<BoxCollider>() != null);
                float top = cabinet.GetComponent<BoxCollider>().bounds.max.y;
                foreach (Renderer r in plate.GetComponentsInChildren<Renderer>().Where(r => r.enabled))
                    Assert.Greater(r.bounds.min.y, top, r.name);
                var box = objects.Single(t => t.name == "Box_B401" && t.GetComponent<BoxCollider>() != null);
                Assert.AreEqual(1, box.GetComponentsInChildren<MeshRenderer>().Length);
                Assert.AreEqual("School_LabParcel", box.GetComponent<MeshFilter>().sharedMesh.name);
                foreach (string suffix in new[] { "N", "S" })
                {
                    var filter = objects.Single(t => t.name == "Fixture_Cabinet_401_" + suffix && t.GetComponent<MeshFilter>() != null)
                        .GetComponent<MeshFilter>();
                    Assert.AreEqual("School_LabCabinet", filter.sharedMesh.name);
                    Assert.AreEqual(Vector3.one, filter.sharedMesh.bounds.size);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void ReplacedRenderers_NeverIncludeGameplayParts()
        {
            foreach (string n in new[] { "Membrane_Socket_502_n", "FoldPanel_Socket_502_fH", "FoldFrame_Socket_502_fH_Left",
                         "CutPanel_Socket_502_cE", "DoorFrame_Socket_503_n_JambL", "ApertureFrame_Sky_502_Left", "Window_South_-2_Glass",
                         "Fixture_Board_503_Front", "Sensor_Sensor_402", "Band_X_A" })
                Assert.IsFalse(SchoolLevelStyle.Replaced(n), n);
            foreach (string n in new[] { "Wall_North_00", "Floor", "Floor_01", "Ceiling_02", "Window_South_-2_FrameL", "Aperture_Sky_502_Ceiling_00_1" })
                Assert.IsTrue(SchoolLevelStyle.Replaced(n), n);
        }
    }
}
