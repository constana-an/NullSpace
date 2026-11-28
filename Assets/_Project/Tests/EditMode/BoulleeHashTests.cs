using System.Diagnostics;
using System.IO;
using NullSpace.EditorTools;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// The Boullee compiled-room input hash (Editor/BoulleeLevelStyle.cs <see cref="BoulleeCompiledRoom.HashOf"/> =
    /// Tools/Blender/ch5/boullee/bhash.py): both sides must agree, and a room's data version covers only its own
    /// BoulleeRooms.json entry (editing one room leaves the others fresh).
    /// </summary>
    public class BoulleeHashTests
    {
        const string LevelJson = "Assets/_Project/Data/Levels/Level_C5_Monument.json";

        static string Python(params string[] args)
        {
            var psi = new ProcessStartInfo("python3", string.Join(" ", args))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = Directory.GetCurrentDirectory()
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

        [TestCase("Room_N5")]
        [TestCase("Room_W2")]
        [TestCase("Room_H1@Night")]
        [TestCase("Room_NoEntry")]
        public void InputHash_MatchesThePythonCompiler(string roomId)
        {
            string py = Python("Tools/Blender/ch5/boullee/bhash.py", LevelJson, roomId);
            Assume.That(py, Is.Not.Null, "python3 not available");
            Assert.AreEqual(py, BoulleeCompiledRoom.HashOf(LevelJson, roomId));
        }

        /// <summary>C5M run-time rooms (form "rt…", compile_dynamic_room.py): = bdynhash.py; every other room's
        /// bdynhash equals its bhash (the dynamic scripts never stale a baked room).</summary>
        [TestCase("Room_E2")]
        [TestCase("Room_W3@Night")]
        [TestCase("Room_N5")]
        public void DynamicInputHash_MatchesThePythonCompiler(string roomId)
        {
            string py = Python("Tools/Blender/ch5/boullee/bdynhash.py", LevelJson, roomId);
            Assume.That(py, Is.Not.Null, "python3 not available");
            Assert.AreEqual(py, BoulleeCompiledRoom.HashOf(LevelJson, roomId));
            bool dynamic = BoulleeCompiledRoom.DynamicForm("Level_C5_Monument", roomId) != null;
            Assert.AreEqual(roomId != "Room_N5", dynamic);
            if (!dynamic) Assert.AreEqual(Python("Tools/Blender/ch5/boullee/bhash.py", LevelJson, roomId), py);
        }

        [Test]
        public void EntryText_IsEachRoomsOwnObject()
        {
            string n5 = BoulleeCompiledRoom.EntryText("Level_C5_Monument", "Room_N5");
            StringAssert.StartsWith("{", n5);
            StringAssert.EndsWith("}", n5);
            StringAssert.Contains("\"roomId\": \"Room_N5\"", n5);
            StringAssert.DoesNotContain("Room_W2", n5);
            Assert.AreNotEqual(BoulleeCompiledRoom.DataVersion("Level_C5_Monument", "Room_N5"),
                BoulleeCompiledRoom.DataVersion("Level_C5_Monument", "Room_W2"));
            Assert.AreEqual("", BoulleeCompiledRoom.EntryText("Level_C5_Monument", "Room_NoEntry"));
            // H1 and its night look are separate entries
            StringAssert.DoesNotContain("@Night", BoulleeCompiledRoom.EntryText("Level_C5_Monument", "Room_H1"));
        }

        [Test]
        public void EntryObjects_IgnoresBracesInStringsAndNestedObjects()
        {
            const string json = "{\"rooms\": [ {\"levelId\": \"L\", \"roomId\": \"A\", \"note\": \"a } { ] \\\" [\", " +
                                "\"sun\": {\"x\": [1, 2]}}, {\"levelId\": \"L\", \"roomId\": \"B\"} ]}";
            var objs = BoulleeCompiledRoom.EntryObjects(json);
            Assert.AreEqual(2, objs.Count);
            StringAssert.EndsWith("\"sun\": {\"x\": [1, 2]}}", objs[0]);
            Assert.AreEqual("{\"levelId\": \"L\", \"roomId\": \"B\"}", objs[1]);
        }
    }
}
