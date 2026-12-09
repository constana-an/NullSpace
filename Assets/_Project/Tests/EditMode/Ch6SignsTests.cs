using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Review 2026-12-08 c (chapter 6 art direction): the wall names places, the door codes stay in the scanner, pass rules
    /// are pictograms on the jamb (SnowInnLevelStyle.Signs.cs), and the junction wear adds no collider.
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class Ch6SignsTests
    {
        const string Level = "Level_C6_SnowInn";
        static readonly Regex DoorCode = new Regex(@"\b[A-Z]{2,}-\d+\b");

        static LevelLayout Layout() =>
            LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{Level}.json"));

        [Test]
        public void Places_CoverEveryRoom_AndThePlaqueFontHasEveryCharacter()
        {
            var places = SnowInnLevelStyle.LoadPlaces(Level);
            Assert.IsNotNull(places, "chapter 6 has place names");
            CollectionAssert.AreEquivalent(Layout().rooms.Select(r => r.roomId), places.Keys, "one place per room");
            var font = AssetDatabase.LoadAssetAtPath<Font>(SnowInnLevelStyle.PlaceFontPath);
            Assert.IsNotNull(font, SnowInnLevelStyle.PlaceFontPath);
            Assert.IsFalse(font.dynamic, "static atlas (a dynamic atlas garbled the generated lettering)");
            string all = string.Concat(places.Values.Select(p => p.zh + p.en)) + PlacePlaque.ClosedName + PlacePlaque.ClosedSub + "→·";
            foreach (char ch in all.Where(c => c != ' ').Distinct())
                Assert.IsTrue(font.HasCharacter(ch), $"plaque font lacks '{ch}' (re-run Tools/subset_place_font.py)");
            Assert.IsNull(SnowInnLevelStyle.LoadPlaces("Level_01_Entry"), "chapter 1 keeps its door codes");
        }

        [Test]
        public void Plaque_ShowsThePlaceOfTheRoom_OrClosed()
        {
            var go = new GameObject("Sign_Place_Test");
            try
            {
                TextMesh a = new GameObject("A").AddComponent<TextMesh>(), b = new GameObject("B").AddComponent<TextMesh>();
                a.transform.SetParent(go.transform);
                b.transform.SetParent(go.transform);
                var p = go.AddComponent<PlacePlaque>();
                p.Configure("Socket_X", a, b, new[] { "Room_UP" }, new[] { "二楼回廊" }, new[] { "UPPER GALLERY" });
                p.Show("Room_UP");
                Assert.AreEqual(("二楼回廊", "UPPER GALLERY"), (p.Text, p.SubText));
                p.Show(null);
                Assert.AreEqual((PlacePlaque.ClosedName, PlacePlaque.ClosedSub), (p.Text, p.SubText));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void GeneratedScene_WallsNamePlaces_RulesArePictograms_NoDoorCodeOnTheWalls()
        {
            LevelLayout level = Layout();
            var places = SnowInnLevelStyle.LoadPlaces(Level);
            RoomGraph initial = RoomGraph.FromLayout(level);
            string path = $"{LevelSceneGenerator.ScenesFolder}/{Level}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                foreach (DoorNameplate plate in roots.SelectMany(r => r.GetComponentsInChildren<DoorNameplate>(true)))
                {
                    Transform socket = plate.transform.parent;
                    string where = $"{Level}/{socket.name}";
                    Assert.IsTrue(plate.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled), $"{where}: the door-code tag is dark");
                    Transform sign = socket.Find(SnowInnLevelStyle.PlacePlaquePrefix + socket.name);
                    Assert.IsNotNull(sign, $"{where}: place plaque");
                    Assert.IsEmpty(sign.GetComponentsInChildren<Collider>(true), where);
                    var pp = sign.GetComponent<PlacePlaque>();
                    string partner = initial.PartnerOf(socket.name);
                    if (partner != null && initial.IsConcealed(partner)) partner = null;
                    string expect = partner == null ? PlacePlaque.ClosedName : places[initial.Socket(partner).RoomId].zh;
                    Assert.AreEqual(expect, pp.Text, where);
                }
                foreach (RoomLayout room in level.rooms)
                    foreach (DoorLayout door in room.DoorsAndFaces().Where(d => d.PassRule != DoorPasses.Both && d.maxObjectSize <= 0f))
                    {
                        Transform socket = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).First(t => t.name == door.socketId && t.parent != null && t.parent.name == GreyboxRoomBuilder.DoorSocketsName);
                        Assert.IsNotNull(socket.Find(SnowInnLevelStyle.RuleIconPrefix + door.socketId), $"{door.socketId}: rule pictogram");
                        Transform text = socket.Find(GreyboxRoomBuilder.GateSignName);
                        if (text != null) Assert.IsFalse(text.GetComponent<Renderer>().enabled, $"{door.socketId}: the rule text is dark");
                    }
                foreach (TextMesh tm in roots.SelectMany(r => r.GetComponentsInChildren<TextMesh>(true)))
                {
                    var r = tm.GetComponent<Renderer>();
                    if (r.enabled && tm.gameObject.activeInHierarchy)
                        Assert.IsFalse(DoorCode.IsMatch(tm.text), $"door code on a wall: '{tm.text}' at {tm.transform.parent?.name}/{tm.name}");
                }
                foreach (Transform wear in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "SnowInnJunctionWear"))
                    Assert.IsEmpty(wear.GetComponentsInChildren<Collider>(true), "junction wear adds no collider");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
