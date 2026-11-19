using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Per-class blackboard chalk in chapter 4 (Issue #48, Editor/SchoolBoards.cs): the compiled board set is
    /// fresh against its content file, every classroom says something different, and the generated scene draws it
    /// (one renderer per listed room, no collider) without touching the compiled rooms' hash.</summary>
    public class SchoolBoardsTests
    {
        const string Level = "Level_C4_School";
        static string ScenePath => $"Assets/_Project/Scenes/{Level}.unity";

        [Test]
        public void CompiledBoards_AreFreshAgainstTheContentFile()
        {
            Assert.IsTrue(File.Exists(SchoolBoards.SourcePath(Level)), SchoolBoards.SourcePath(Level));
            Assert.IsTrue(File.Exists(SchoolBoards.CompiledPath(Level)), SchoolBoards.CompiledPath(Level));
            var set = JsonUtility.FromJson<SchoolBoards.Set>(File.ReadAllText(SchoolBoards.CompiledPath(Level)));
            Assert.AreEqual(SchoolBoards.SourceHash(SchoolBoards.SourcePath(Level)), set.source,
                "re-run Blender -b --factory-startup -P Tools/Blender/school/compile_school_boards.py -- " + Level);
            Assert.IsNotNull(SchoolBoards.Load(Level));
        }

        [Test]
        public void EveryClassroom_HasItsOwnBoard()
        {
            SchoolBoards.Set set = SchoolBoards.Load(Level);
            Assume.That(set, Is.Not.Null, "no compiled board set");
            var fronts = new HashSet<string>();
            var titles = new HashSet<string>();
            foreach (SchoolBoards.Room r in set.rooms)
            {
                Assert.IsNotEmpty(r.front, r.roomId);
                foreach (SchoolBoards.Line l in r.front)
                {
                    Assert.IsNotEmpty(l.tri, $"{r.roomId}: '{l.t}' has no outline");
                    Assert.Greater(l.cap, 0.08f, $"{r.roomId}: '{l.t}' too small to read");
                }
                Assert.IsTrue(fronts.Add(string.Join("|", r.front.Select(l => l.t).Skip(2))), $"{r.roomId}: same front board as another room");
                if (r.back != null && !string.IsNullOrEmpty(r.back.t))
                    Assert.IsTrue(titles.Add(r.back.t), $"{r.roomId}: 黑板报 title '{r.back.t}' repeats");
            }
            // every compiled room with a front blackboard is listed
            foreach (string dir in Directory.GetDirectories($"{SchoolLevelStyle.CompiledFolder}/{Level}"))
            {
                string manifest = Path.Combine(dir, "manifest.json");
                if (!File.Exists(manifest)) continue;
                var m = JsonUtility.FromJson<SchoolCompiledRoom.ManifestData>(File.ReadAllText(manifest));
                if (string.IsNullOrEmpty(m.blackboard)) continue;
                string id = Path.GetFileName(dir);
                Assert.IsTrue(set.rooms.Any(r => r.roomId == id), $"{id} has a blackboard but no entry in {SchoolBoards.SourcePath(Level)}");
            }
        }

        [Test]
        public void GeneratedScene_DrawsTheBoardsWithoutColliders()
        {
            Assume.That(File.Exists(ScenePath), "scene not generated");
            SchoolBoards.Set set = SchoolBoards.Load(Level);
            Assume.That(set, Is.Not.Null, "no compiled board set");
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var chalk = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == SchoolBoards.ObjectName).ToList();
                var shells = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Where(t => t.name == SchoolLevelStyle.ShellName).ToList();
                Assume.That(shells, Is.Not.Empty, "no compiled school asset is fresh");
                foreach (SchoolBoards.Room r in set.rooms)
                {
                    Transform shell = shells.FirstOrDefault(s => s.GetComponentInParent<NullSpace.Rooms.RoomShell>(true)?.RoomId == r.roomId);
                    if (shell == null) continue;          // room not compiled: the base look has no board
                    Transform c = chalk.FirstOrDefault(t => t.parent == shell);
                    Assert.IsNotNull(c, $"{r.roomId}: no {SchoolBoards.ObjectName}");
                    Assert.IsTrue(c.GetComponent<MeshRenderer>().enabled, r.roomId);
                    Assert.Greater(c.GetComponent<MeshFilter>().sharedMesh.vertexCount, 100, r.roomId);
                    Assert.IsEmpty(c.GetComponentsInChildren<Collider>(true), r.roomId);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
