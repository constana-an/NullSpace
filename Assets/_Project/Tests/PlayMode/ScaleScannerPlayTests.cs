using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch4 S5 (Big-level systems §3.4) on the 60-room <c>Sandbox_Scale_01</c>: the scanner never shows more than
    /// <see cref="ScannerView.MaxRows"/> rows in any room of the committed route (also with every socket discovered),
    /// the location line follows the player, and the CONNECT / FOLD target tables list only the source's zone.
    /// The player is teleported from room to room (the route's doors are walked by the S4 autoplay driver).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ScaleScannerPlayTests : LevelRobotFixture
    {
        const string Level = "Sandbox_Scale_01";
        const string RoutePath = "Documentation/GDD/c4/Sandbox_Scale_01_route.json";
        protected override string SceneName => Level;

        [Serializable] class RouteStart { public string roomId; }
        [Serializable] class RouteStep { public string roomId; public string leave; }
        [Serializable] class Route { public RouteStart start; public List<RouteStep> steps; public string goalRoomId; }

        /// <summary>
        /// The committed route. Tools/verify.sh runs PlayMode shards in sibling copies (<c>&lt;repo&gt;-shardN</c>) that
        /// sync Assets / Packages / ProjectSettings / Tools only, so a shard reads it from the main tree.
        /// </summary>
        static string RouteFile()
        {
            if (File.Exists(RoutePath)) return RoutePath;
            string cwd = Directory.GetCurrentDirectory();
            string main = System.Text.RegularExpressions.Regex.Replace(cwd, "-shard[0-9]+$", "");
            string path = Path.Combine(main, RoutePath);
            Assert.IsTrue(File.Exists(path), $"route file not found in {cwd} or {main}");
            return path;
        }

        static LevelLayout Layout => LevelLayout.FromJson(Graph.LevelJson.text);

        /// <summary>Feet a little off the room centre (classroom boxes and corridor checkpoints stay clear).</summary>
        static Vector3 FeetIn(RoomLayout room) => room.position + new Vector3(0.6f, 0f, room.size.z > 6f ? -2.5f : -0.6f);

        static IEnumerator Visit(RoomLayout room)
        {
            Motor.Teleport(FeetIn(room), Quaternion.identity);
            yield return WaitUntil(() => Graph.PlayerRoom != null && Graph.PlayerRoom.RoomId == room.roomId, 1f);
            Assert.AreEqual(room.roomId, RoomName, "teleported into the room");
            yield return WaitSeconds(0.25f); // scanner refresh is 0.15 s
        }

        static void AssertScannerFits(LevelNames names, RoomLayout room)
        {
            string[] lines = Scanner.Text.Split('\n');
            Assert.LessOrEqual(Scanner.RowCount, ScannerView.MaxRows, $"{room.roomId}:\n{Scanner.Text}");
            Assert.LessOrEqual(lines.Length, ScannerView.MaxRows, room.roomId);
            Assert.AreEqual(UiText.Get("scanner.location", names.ZoneName(names.ZoneOf(room.roomId)), names.RoomName(room.roomId)),
                lines[0], "location line follows the player");
            if (Scanner.RowCount == ScannerView.MaxRows)
                StringAssert.StartsWith("…", lines[lines.Length - 1], $"a full scanner ends with the 'more' line ({room.roomId})");
        }

        [UnityTest]
        public IEnumerator Scanner_NeverExceeds24Rows_AlongTheRoute_InBothLanguages()
        {
            yield return LoadAndSettle();
            UiText.Language = UiLanguage.English;
            var route = JsonUtility.FromJson<Route>(File.ReadAllText(RouteFile()));
            LevelLayout layout = Layout;
            var names = new LevelNames(layout);
            var rooms = new List<string> { route.start.roomId };
            rooms.AddRange(route.steps.Skip(1).Select(s => s.roomId));
            rooms.Add(route.goalRoomId);
            Assert.Greater(rooms.Distinct().Count(), 15);

            Scanner.Open = true;
            int truncated = 0;
            foreach (string id in rooms)
            {
                RoomLayout room = layout.Room(id);
                yield return Visit(room);
                AssertScannerFits(names, room);
                if (Scanner.RowCount == ScannerView.MaxRows) truncated++;
            }
            Assert.AreEqual("1F · 1F Corridor", UiText.Get(UiLanguage.English, "scanner.location",
                UiText.Get(UiLanguage.English, "zone.scale.f1"), UiText.Get(UiLanguage.English, "room.scale.f1cor")));

            // Worst case: every socket of the level discovered, then every corridor and stairwell again (both languages).
            foreach (DoorSocketInfo socket in G.Sockets.ToList()) G.Discover(socket.SocketId);
            foreach (UiLanguage language in new[] { UiLanguage.English, UiLanguage.Chinese })
            {
                UiText.Language = language;
                foreach (RoomLayout room in layout.rooms.Where(r => r.roomId.EndsWith("COR") || r.roomId.EndsWith("SH")))
                {
                    yield return Visit(room);
                    AssertScannerFits(names, room);
                    Assert.AreEqual(ScannerView.MaxRows, Scanner.RowCount, $"{room.roomId}: a full level overflows the scanner");
                    string more = Scanner.Text.Split('\n').Last();
                    StringAssert.StartsWith(language == UiLanguage.Chinese ? "…… 还有" : "…", more);
                    // Other zones collapse to one count line each; a 15-door corridor leaves room for only the
                    // first link rows. A classroom keeps every link row: FullScanner_KeepsEveryLinkRow.
                }
            }
            UiText.Language = UiLanguage.Chinese;
            yield return Visit(layout.Room("Room_F3COR"));
            StringAssert.StartsWith("三楼 · 三楼走廊", Scanner.Text);
            UiText.Language = UiLanguage.English;
            Debug.Log($"[ScaleScanner] {rooms.Count} route rooms, {truncated} with the 'more' line before full discovery");
        }

        /// <summary>
        /// Over the row cap the current room's block and the LINKS section survive whole (the cap cuts the
        /// discovered-elsewhere block first): a fully discovered level overflows the scanner even in a classroom, yet
        /// every link of the zone is listed right under the LINKS header, and the last row is the "more" line.
        /// </summary>
        [UnityTest]
        public IEnumerator FullScanner_KeepsEveryLinkRow()
        {
            yield return LoadAndSettle();
            UiText.Language = UiLanguage.English;
            foreach (DoorSocketInfo socket in G.Sockets.ToList()) G.Discover(socket.SocketId);
            LevelLayout layout = Layout;
            Scanner.Open = true;
            yield return Visit(layout.Room("Room_F1C1"));

            Assert.AreEqual(ScannerView.MaxRows, Scanner.RowCount, $"a full level overflows the scanner:\n{Scanner.Text}");
            string[] lines = Scanner.Text.Split('\n');
            StringAssert.StartsWith("…", lines[lines.Length - 1], "the last row says how many rows were cut");
            StringAssert.Contains(UiText.Get("scanner.thisRoom"), Scanner.Text, "the current room's block is kept");

            string zone = G.ZoneOf("Socket_F1_C1_r");
            var expected = G.Connections
                .Where(c => G.Socket(c.SourceSocketId).Kind != SocketKind.Fold && G.Socket(c.SourceSocketId).Kind != SocketKind.Cut
                    && G.Socket(c.SourceSocketId).IsDiscovered && G.Socket(c.TargetSocketId).IsDiscovered
                    && (G.ZoneOf(c.SourceSocketId) == zone || G.ZoneOf(c.TargetSocketId) == zone))
                .Select(c => (a: RoomGraphManager.ShortName(c.SourceSocketId), b: RoomGraphManager.ShortName(c.TargetSocketId)))
                .OrderBy(l => l.a).Select(l => $"  {l.a} <-> {l.b}").ToList();
            Assert.Greater(expected.Count, 5, "the zone has links worth keeping");
            int header = Array.IndexOf(lines, UiText.Get("scanner.links"));
            Assert.GreaterOrEqual(header, 0, "the LINKS header is shown");
            CollectionAssert.AreEqual(expected, lines.Skip(header + 1).Take(expected.Count).ToArray(),
                $"every link row, whole and in order:\n{Scanner.Text}");
        }

        [UnityTest]
        public IEnumerator ConnectAndFoldTargets_AreSameZoneOnly()
        {
            yield return LoadAndSettle();
            LevelLayout layout = Layout;
            // Floor 1: corridor and the two red-door classrooms → Z1 red doors and fold panels are discovered.
            foreach (string id in new[] { "Room_F1COR", "Room_F1C1", "Room_F1C3", "Room_F2C1" })
                yield return Visit(layout.Room(id));
            Assert.IsTrue(G.Socket("Socket_F1_Cor_r2").IsDiscovered && G.Socket("Socket_F1_C1_r").IsDiscovered);
            Assert.IsTrue(G.Socket("Socket_F1_Cor_f1").IsDiscovered);

            // Floor 2 corridor, 3 m south of the unlinked red door Cor_r2.
            RoomLayout corridor = layout.Room("Room_F2COR");
            DoorFrame red = Graph.FrameOf("Socket_F2_Cor_r2");
            Motor.Teleport(new Vector3(red.Center.x, corridor.position.y, red.Center.z - 3f), Quaternion.identity);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_F2COR", RoomName);
            yield return AimAt(red.Center);
            Assert.IsTrue(Connect.Enter());
            yield return WaitUntil(() => Connect.AimedSocket == "Socket_F2_Cor_r2", 1f);
            Assert.AreEqual("Socket_F2_Cor_r2", Connect.AimedSocket);
            Connect.Confirm();
            Assert.AreEqual(ConnectMode.SelectTarget, Connect.Mode, "source accepted");
            Assert.IsNotEmpty(Connect.Targets);
            foreach (string target in Connect.Targets)
                Assert.AreEqual("Z2", G.ZoneOf(target), $"CONNECT target {target}");
            CollectionAssert.Contains(Connect.Targets, "Socket_F2_C1_r");
            CollectionAssert.DoesNotContain(Connect.Targets, "Socket_F1_Cor_r2", "discovered, but another zone");
            yield return WaitSeconds(0.25f);
            string text = Scanner.Text;
            StringAssert.DoesNotContain(RoomGraphManager.ShortName("Socket_F1_Cor_r2"), text.Substring(text.IndexOf(UiText.Get("scanner.targets"), StringComparison.Ordinal)));
            Assert.LessOrEqual(Scanner.RowCount, ScannerView.MaxRows);
            Connect.Exit();
            yield return null;

            // FOLD: aim at panel Cor_f1 of floor 2; the targets are floor-2 panels only.
            DoorFrame fold = Graph.FrameOf("Socket_F2_Cor_f1");
            Motor.Teleport(new Vector3(fold.Center.x, corridor.position.y, fold.Center.z - 3f), Quaternion.identity);
            yield return WaitSeconds(0.3f);
            yield return AimAt(fold.Center);
            FoldController folds = Object.FindAnyObjectByType<FoldController>();
            Assert.IsTrue(folds.Enter());
            yield return WaitUntil(() => folds.AimedPanel == "Socket_F2_Cor_f1", 1f);
            folds.Confirm();
            Assert.AreEqual(FoldMode.SelectTarget, folds.Mode, "fold source accepted");
            Assert.IsNotEmpty(folds.Targets);
            foreach (string target in folds.Targets)
                Assert.AreEqual("Z2", G.ZoneOf(target), $"FOLD target {target}");
            CollectionAssert.DoesNotContain(folds.Targets, "Socket_F1_Cor_f1", "discovered, but another zone");
            folds.Exit();
        }
    }
}
