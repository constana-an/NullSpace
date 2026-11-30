using System.Diagnostics;
using System.IO;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Per-room palette overrides (BoulleeRooms.json entry "palette": {bpal key: "#RRGGBB"}, Tools/Blender/ch5/boullee
    /// bpal.apply_palette): a room's own tints stale only that room. The override reaches only the room that writes it;
    /// unknown keys / bad colours fail naming the room. Runs palette_check.py (no Blender).
    /// </summary>
    public class BoulleePaletteTests
    {
        const string Rooms = "Assets/_Project/Data/Styles/BoulleeRooms.json";
        const string Script = "Tools/Blender/ch5/boullee/palette_check.py";

        static (int code, string output, string error) Python(params string[] args)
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
                string error = p.StandardError.ReadToEnd().Trim();
                p.WaitForExit(30000);
                return (p.ExitCode, output, error);
            }
            catch (System.ComponentModel.Win32Exception) { return (-1, null, null); }
        }

        [Test]
        public void Override_ReachesOnlyTheRoomThatWritesIt()
        {
            var e1 = Python(Script, Rooms, "Level_C5_Monument", "Room_E1", "court_podium", "court_line", "wall");
            Assume.That(e1.code, Is.Not.EqualTo(-1), "python3 not available");
            Assert.AreEqual(0, e1.code, e1.error);
            var e2 = Python(Script, Rooms, "Level_C5_Monument", "Room_E2", "court_podium", "court_line", "wall");
            Assert.AreEqual(0, e2.code, e2.error);
            string[] a = e1.output.Split('\n'), b = e2.output.Split('\n');
            // E1 writes court_podium / court_line (r3: pale kerbs on a dark podium); E2 keeps the bpal defaults
            Assert.AreNotEqual(a[0], b[0]);
            Assert.AreNotEqual(a[1], b[1]);
            Assert.AreEqual(b[2], a[2], "keys E1 does not override stay the bpal defaults");
            Assert.AreEqual(0, Python(Script, Rooms, "--all").code, "every entry's palette is valid");
        }

        [TestCase("{\"nope\": \"#000000\"}", "unknown keys ['nope']")]
        [TestCase("{\"wall\": \"grey\"}", "palette wall: not #RRGGBB")]
        public void BadPalette_FailsNamingTheRoom(string palette, string message)
        {
            string path = Path.Combine(Path.GetTempPath(), "BoulleePaletteTests.json");
            File.WriteAllText(path, "{\"rooms\": [{\"levelId\": \"L\", \"roomId\": \"Room_Fine\"}, " +
                                    "{\"levelId\": \"L\", \"roomId\": \"Room_Bad\", \"palette\": " + palette + "}]}");
            try
            {
                var r = Python(Script, path, "--all");
                Assume.That(r.code, Is.Not.EqualTo(-1), "python3 not available");
                Assert.AreEqual(1, r.code);
                StringAssert.Contains("L/Room_Bad", r.error);
                StringAssert.Contains(message, r.error);
                Assert.AreEqual(0, Python(Script, path, "L", "Room_Fine", "wall").code, "a room without a palette compiles as before");
            }
            finally { File.Delete(path); }
        }
    }
}
