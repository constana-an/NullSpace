using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// c5-look2 (2026-11-29): the second Boullée look pass's wiring. Every run-time wash the compiler reports for
    /// Level_C5_Monument has a latch to follow, each latch is a real latchable source of the level (the three locks'
    /// wings: Sensor_W4 / Plate_E5 / D3_Sensor), the three carved lintels sit over N1-N3's locked doors with three
    /// different motifs, and the compiler's script list includes blook2.py on both sides of the hash.
    /// </summary>
    public class BoulleeLook2Tests
    {
        const string Level = "Level_C5_Monument";

        [System.Serializable] sealed class Manifest { public Report report; }
        [System.Serializable] sealed class Report { public Wash[] look2; }
        [System.Serializable] sealed class Wash { public string id, kind, motif; public float[] c; }

        static Wash[] WashesOf(string roomId)
        {
            string path = $"{BoulleeCompiledRoom.FolderOf(Level, roomId)}/manifest.json";
            Assert.That(File.Exists(path), Is.True, $"{path} missing");
            return JsonUtility.FromJson<Manifest>(File.ReadAllText(path)).report?.look2 ?? new Wash[0];
        }

        [Test]
        public void Lintels_OverTheThreeLockedDoors_WithThreeMotifs()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{Level}.json"));
            var motifs = new System.Collections.Generic.List<string>();
            foreach (string n in new[] { "N1", "N2", "N3" })
            {
                Wash w = WashesOf($"Room_{n}").Single(x => x.id == $"Lintel_Socket_{n}_N");
                Assert.That(w.kind, Is.EqualTo("rect"));
                RoomLayout room = level.rooms.Single(r => r.roomId == $"Room_{n}");
                Assert.That(w.c[2], Is.EqualTo(room.size.z / 2f).Within(0.3f), $"{n}: the carving is on the north wall");
                Assert.That(w.c[1], Is.GreaterThan(3.3f), $"{n}: above the door's attic");
                motifs.Add(w.motif);
            }
            CollectionAssert.AreEquivalent(new[] { "books", "squares", "slit" }, motifs);
        }

        [Test]
        public void EveryReportedWash_FollowsALatchableSourceOfTheLevel()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{Level}.json"));
            var latchable = level.timeSwitch.requires.latched;
            int n = 0;
            foreach (string room in new[] { "Room_N1", "Room_N2", "Room_N3", "Room_W4" })
                foreach (Wash w in WashesOf(room))
                {
                    Assert.That(BoulleeLook2Style.LatchWashes.ContainsKey(w.id), Is.True, $"{room}: wash {w.id} has no latch");
                    Assert.That(latchable, Does.Contain(BoulleeLook2Style.LatchWashes[w.id].source), w.id);
                    n++;
                }
            Assert.That(n, Is.EqualTo(BoulleeLook2Style.LatchWashes.Count));
        }

        [Test]
        public void CompilerScripts_IncludeBlook2()
        {
            Assert.That(BoulleeLevelStyle.RoomScripts, Does.Contain("blook2.py"));
            StringAssert.Contains("\"blook2.py\"", File.ReadAllText("Tools/Blender/ch5/boullee/bhash.py"));
        }

        [Test]
        public void TombMarks_AndInlayFigure_Exist()
        {
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(BoulleeLook2Style.TombMarksModel), Is.Not.Null);
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{Level}.json"));
            Assert.That(level.objects.Any(o => o.id == BoulleeLook2Style.TombStoneId), Is.True);
            foreach (string id in BoulleeLook2Style.InlayFigures)
                Assert.That(level.figures.Any(f => f.id == id && f.IsBridge), Is.True, id);
        }
    
        [Test]
        public void TimedBridgeInlays_GoOutBackToFront_LastOneWhenTheLingerEnds()
        {
            const int n = BoulleeLook2Style.TimedInlayPairs;
            float linger = NullSpace.Spatial.AnamorphMath.TimedLinger;
            Assert.That(BoulleeTimedBridgeLook.LitPairs(n, true, 0f, linger), Is.EqualTo(n));
            Assert.That(BoulleeTimedBridgeLook.LitPairs(n, false, linger, linger), Is.EqualTo(n));
            Assert.That(BoulleeTimedBridgeLook.LitPairs(n, false, linger * 0.5f, linger), Is.EqualTo(n / 2));
            Assert.That(BoulleeTimedBridgeLook.LitPairs(n, false, 0.01f, linger), Is.EqualTo(1));
            Assert.That(BoulleeTimedBridgeLook.LitPairs(n, false, 0f, linger), Is.EqualTo(0));
            int prev = n;
            for (float left = linger; left >= 0f; left -= 0.05f)
            {
                int lit = BoulleeTimedBridgeLook.LitPairs(n, false, left, linger);
                Assert.That(lit, Is.LessThanOrEqualTo(prev));
                prev = lit;
            }
        }

        [Test]
        public void TimedBridge_AndSensorPlate_AndDustRoom_ExistInTheLevel()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{Level}.json"));
            Assert.That(level.figures.Any(f => f.IsBridge && f.timed), Is.True);
            Assert.That(level.rooms.Any(r => r.roomId == BoulleeLook2Style.DustRoom), Is.True);
            Assert.That(Shader.Find(BoulleeLook2Style.DustShader), Is.Not.Null);
            Assert.That(File.ReadAllText($"Assets/_Project/Data/Levels/{Level}.json"), Does.Contain(BoulleeLook2Style.PlateSensorId));
        }

        [Test]
        public void DoorForming_OnlyOnTheFirstDoor_ItsFigureIsADoorOnThatSocket_AndShadowsComeAfterTheLineRuns()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{Level}.json"));
            var fig = level.figures.Single(f => f.id == BoulleeLook2Style.FormingFigure);
            Assert.That(fig.socket, Is.EqualTo(BoulleeLook2Style.FormingSocket));
            Assert.That(level.rooms.Single(r => r.roomId == BoulleeLook2Style.FarRoom).doors.Any(d => d.socketId == fig.socket), Is.True);
            Assert.That(Shader.Find(BoulleeLook2Style.FormShader), Is.Not.Null);
            Assert.That(BoulleeDoorForming.ShadowStart, Is.GreaterThan(0f).And.LessThan(BoulleeDoorForming.RunSeconds + BoulleeDoorForming.LineFade));
        }

        [Test]
        public void FarSilhouette_OptionA_Layers_FitTheStudyRules_AndStayInsideS1Sky()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{Level}.json"));
            RoomLayout s1 = level.rooms.First(r => r.roomId == BoulleeLook2Style.FarRoom);
            Vector3 eye = s1.position + Vector3.up * 1.66f;
            Vector3 pc = BoulleeLook2Style.FarPlinthCentre, ps = BoulleeLook2Style.FarPlinthSize;
            Vector3 wc = BoulleeLook2Style.FarWallCentre, ws = BoulleeLook2Style.FarWallSize;
            Vector3 sc = BoulleeLook2Style.FarSphereCentre;
            float r = BoulleeLook2Style.FarSphereRadius;
            float crown = sc.y + r, wallTop = wc.y + ws.y / 2f;
            Assert.That(ws.x, Is.LessThanOrEqualTo(ps.x), "thick wall no wider than the plinth");
            Assert.That(wallTop, Is.LessThan(crown), "thick wall below the crown");
            Assert.That(crown - wallTop, Is.GreaterThanOrEqualTo(r), "at least half the crown above the wall");
            Assert.That(wc.z - ws.z / 2f, Is.GreaterThan(pc.z - ps.z / 2f), "plinth in front of the wall");
            Assert.That(sc.z, Is.GreaterThan(wc.z), "ball behind the wall");
            foreach (Vector3 corner in Corners(pc, ps).Concat(Corners(wc, ws)))
                Assert.That(Vector3.Distance(eye, corner), Is.LessThan(160f), "inside S1's sky");
            Assert.That(Vector3.Distance(eye, sc) + r, Is.LessThan(160f), "ball inside S1's sky");
            Assert.That(Shader.Find(BoulleeLook2Style.FarShader), Is.Not.Null);
        }

        static Vector3[] Corners(Vector3 c, Vector3 s)
        {
            var o = new Vector3[8];
            for (int i = 0; i < 8; i++)
                o[i] = c + Vector3.Scale(s / 2f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            return o;
        }
    }
}
