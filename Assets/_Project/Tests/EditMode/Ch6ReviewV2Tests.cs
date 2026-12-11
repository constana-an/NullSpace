using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// 「雪宿」 expert review v2 (Documentation/Testing/Playtest_Ch6_ExpertReview_v2.md), checked on the generated
    /// <c>Level_C6_SnowInn</c>: no exterior roof over an open-air room (§2-1, the black lid), plaques wide enough for every
    /// place their door names in any act (§2-5), floor plate labels read along their ice slot (§2-9).
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class Ch6ReviewV2Tests
    {
        const string Level = "Level_C6_SnowInn";

        static LevelLayout Layout() =>
            LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{Level}.json"));

        static void InScene(Action<GameObject[]> check)
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/{Level}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try { check(scene.GetRootGameObjects()); }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        /// <summary>
        /// §2-1: every open-air room (exterior, no ceiling, or a footprint courtyard - as compile_inn_exterior.py decides)
        /// has nothing of the compiled exterior over its floor above its walls (the review counted 8-12 roof triangles in
        /// each before the fix). 0.8 m in from the walls: eaves may overhang the wall line (the gatehouse roof over GATE's
        /// north wall reaches 0.5 m in).
        /// </summary>
        [Test]
        public void Exterior_NoRoofOverAnOpenAirRoom()
        {
            LevelLayout level = Layout();
            InScene(roots =>
            {
                Transform ext = roots.Select(r => r.transform).FirstOrDefault(t => t.name == SnowInnLevelStyle.ExteriorRootName);
                Assert.IsNotNull(ext, "the compiled exterior is in the scene (not stale)");
                MeshFilter mf = ext.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == SnowInnLevelStyle.ExteriorId);
                Vector3[] v = mf.sharedMesh.vertices;
                int[] tri = mf.sharedMesh.triangles;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                var world = v.Select(p => m.MultiplyPoint3x4(p)).ToArray();
                var report = new List<string>();
                int open = 0;
                foreach (RoomLayout room in level.rooms)
                {
                    bool openAir = room.IsExterior || !room.ceiling || (room.footprints != null && room.footprints.Count > 0);
                    if (!openAir) continue;
                    open++;
                    Vector3 c = room.position, s = room.size;
                    const float margin = 0.8f;
                    float x0 = c.x - s.x / 2 + margin, x1 = c.x + s.x / 2 - margin, z0 = c.z - s.z / 2 + margin, z1 = c.z + s.z / 2 - margin;
                    float top = c.y + s.y + 0.1f;
                    int n = 0;
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        Vector3 g = (world[tri[i]] + world[tri[i + 1]] + world[tri[i + 2]]) / 3f;
                        if (g.y > top && g.x > x0 && g.x < x1 && g.z > z0 && g.z < z1) n++;
                    }
                    if (n > 0) report.Add($"{room.roomId}: {n}");
                }
                Assert.Greater(open, 5, "YARD, COURT, GATE, POND, SIDE, BFRONT, BYARD ...");
                Assert.IsEmpty(report, "exterior triangles over open-air rooms: " + string.Join(", ", report));
            });
        }

        /// <summary>§2-5: a plaque's name and sub lines fit its board for every place its door names in any act (the act
        /// tables rewire fixed doors: "浴场门口" on a board sized for the dusk partner overflowed).</summary>
        [Test]
        public void Plaques_FitEveryPlaceTheirDoorNames_InAnyAct()
        {
            LevelLayout level = Layout();
            var places = SnowInnLevelStyle.LoadPlaces(Level);
            RoomGraph initial = RoomGraph.FromLayout(level);
            InScene(roots =>
            {
                var bad = new List<string>();
                int n = 0;
                foreach (PlacePlaque pp in roots.SelectMany(r => r.GetComponentsInChildren<PlacePlaque>(true)))
                {
                    var rooms = new HashSet<string>();
                    string p0 = initial.PartnerOf(pp.SocketId);
                    if (p0 != null) rooms.Add(initial.Socket(p0).RoomId);
                    foreach (ActLayout act in level.acts)
                        foreach (ConnectionLayout c in act.connections)
                        {
                            string other = c.a == pp.SocketId ? c.b : c.b == pp.SocketId ? c.a : null;
                            if (other != null) rooms.Add(initial.Socket(other).RoomId);
                        }
                    Transform board = pp.transform.Find("Board");
                    Renderer br = board.GetComponent<Renderer>();
                    float width = Vector3.Dot(br.bounds.size, Abs(pp.transform.right));
                    string before = pp.Text;
                    foreach (string room in rooms)
                    {
                        pp.Show(room);
                        foreach (TextMesh tm in pp.GetComponentsInChildren<TextMesh>(true))
                        {
                            float w = TextWidth(tm);
                            if (w > width + 0.005f) bad.Add($"{pp.SocketId} '{tm.text}' {w:F2} m on {width:F2} m");
                        }
                        n++;
                    }
                    pp.Show(initial.PartnerOf(pp.SocketId) is string q ? initial.Socket(q).RoomId : null);
                }
                Assert.Greater(n, 20);
                Assert.IsEmpty(bad, "text wider than its plaque: " + string.Join("; ", bad));
            });
        }

        static float EdgeDistance(IceRect r, Vector3 p)
        {
            Vector3 local = Quaternion.Inverse(r.Rotation) * (p - r.Center);
            float dx = Mathf.Max(0f, Mathf.Abs(local.x) - r.HalfSize.x), dz = Mathf.Max(0f, Mathf.Abs(local.z) - r.HalfSize.y);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>World width of a TextMesh line from the font's advances (the same metrics the mesh is built from).</summary>
        static float TextWidth(TextMesh tm)
        {
            Font f = tm.font;
            int size = tm.fontSize > 0 ? tm.fontSize : f.fontSize;
            f.RequestCharactersInTexture(tm.text, size, tm.fontStyle);
            float px = 0f;
            foreach (char ch in tm.text)
                if (f.GetCharacterInfo(ch, out CharacterInfo info, size, tm.fontStyle)) px += info.advance;
            return px * tm.characterSize * 0.1f * tm.transform.lossyScale.x;
        }

        /// <summary>§2-9: a floor plate's "→ place" label beside an ice slot reads from the slot's head: its up runs along
        /// the slot (towards the plate's end), its face up.</summary>
        [Test]
        public void FloorPlateLabels_ReadAlongTheirSlot()
        {
            InScene(roots =>
            {
                int n = 0;
                foreach (TextMesh tm in roots.SelectMany(r => r.GetComponentsInChildren<TextMesh>(true)))
                {
                    Transform sign = tm.transform.parent;
                    if (tm.name != "PlateLabel" || sign == null || !sign.name.StartsWith(PowerIndicator.SignPrefix, StringComparison.Ordinal)
                        || sign.name.StartsWith(PowerIndicator.SignPrefix + "Door_", StringComparison.Ordinal)) continue;
                    if (Vector3.Dot(-sign.forward, Vector3.up) < 0.9f) continue;
                    Transform room = sign.parent.parent;
                    IceSurface near = room.GetComponentsInChildren<IceSurface>(true)
                        .OrderBy(s => EdgeDistance(s.WorldRect, tm.transform.position)).FirstOrDefault();
                    if (near == null || EdgeDistance(near.WorldRect, tm.transform.position) > 2.5f) continue;
                    IceRect r = near.WorldRect;
                    Vector3 axis = r.Rotation * (r.HalfSize.x >= r.HalfSize.y ? Vector3.right : Vector3.forward);
                    Assert.Greater(Mathf.Abs(Vector3.Dot(tm.transform.up, axis)), 0.99f, $"{room.name}/{sign.name}: reads along the slot");
                    Assert.Greater(Vector3.Dot(tm.transform.forward, Vector3.down), 0.99f, $"{room.name}/{sign.name}: face up");
                    n++;
                }
                Assert.Greater(n, 0, "LANE's plate label at least");
            });
        }
    }
}
