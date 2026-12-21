using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Review 2026-12-08 (art direction): "the door plates turn a good building into a test level". Player-facing names and
    /// developer door codes were on the same layer. Chapter 6 now separates them:
    ///  - the wall plaque names the place a door leads to (<c>Data/Styles/SnowInnPlaces.json</c>, a serif CJK subset font,
    ///    <see cref="PlacePlaque"/> follows the live graph); the codes (POND-2 → UP-1) stay in the scanner. The gameplay
    ///    <see cref="DoorNameplate"/> and its two lines are kept (tests and the scanner read them) with their renderers off;
    ///  - a door's pass rule (BOX ONLY / PLAYER ONLY) is a small iron pictogram fixed to its jamb instead of floating text;
    ///  - the pressure-plate plaques say place names instead of plate ids / door codes.
    /// Chapter 1 still teaches with words; only levels listed in SnowInnPlaces.json change. Renderers only, no collider.
    /// </summary>
    public sealed partial class SnowInnLevelStyle
    {
        public const string PlacesFile = "Assets/_Project/Data/Styles/SnowInnPlaces.json";
        public const string PlaceFontPath = "Assets/ThirdParty/NotoSerifSC/NullSpaceSerifSC-Places.ttf";
        public const string PlacePlaquePrefix = "Sign_Place_";
        public const string RuleIconPrefix = "Sign_Rule_";

        [Serializable] sealed class PlaceRow { public string roomId, zh, en; }
        [Serializable] sealed class PlaceLevel { public string levelId; public PlaceRow[] places; }
        [Serializable] sealed class PlaceFile { public PlaceLevel[] levels; }

        /// <summary>roomId → (zh, en) for the level, or null if the level keeps its door codes.</summary>
        public static Dictionary<string, (string zh, string en)> LoadPlaces(string levelId)
        {
            if (!File.Exists(PlacesFile)) return null;
            PlaceFile f = JsonUtility.FromJson<PlaceFile>(File.ReadAllText(PlacesFile));
            PlaceLevel level = f?.levels?.FirstOrDefault(l => l.levelId == levelId);
            if (level?.places == null) return null;
            var map = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
            foreach (PlaceRow p in level.places)
            {
                if (string.IsNullOrEmpty(p.roomId) || string.IsNullOrEmpty(p.zh) || string.IsNullOrEmpty(p.en) || !map.TryAdd(p.roomId, (p.zh, p.en)))
                    throw new InvalidDataException($"{PlacesFile}: level '{levelId}': bad or duplicate place row '{p.roomId}'");
            }
            return map;
        }

        /// <summary>The plaque font as a static atlas of exactly the characters the plaques can show (every place name,
        /// "闭 / CLOSED", ASCII, → ·): a dynamic font's atlas is rebuilt as characters are requested, which left the
        /// generated text pointing at a stale texture (garbled glyphs) and would lean on OS fallback fonts in builds.</summary>
        internal static Font PlaceFont()
        {
            var importer = AssetImporter.GetAtPath(PlaceFontPath) as TrueTypeFontImporter
                           ?? throw new InvalidOperationException($"{PlaceFontPath} missing");
            var chars = new SortedSet<char>(Enumerable.Range(0x20, 0x5F).Select(i => (char)i)) { '·', '→' };
            foreach (char ch in PlacePlaque.ClosedName + PlacePlaque.ClosedSub) chars.Add(ch);
            PlaceFile f = JsonUtility.FromJson<PlaceFile>(File.ReadAllText(PlacesFile));
            foreach (PlaceRow p in f.levels.SelectMany(l => l.places)) foreach (char ch in p.zh + p.en) chars.Add(ch);
            string set = new string(chars.ToArray());
            if (importer.fontTextureCase != FontTextureCase.CustomSet || importer.customCharacters != set || importer.fontSize != PlaceFontSize)
            {
                importer.fontTextureCase = FontTextureCase.CustomSet;
                importer.customCharacters = set;
                importer.fontSize = PlaceFontSize;
                importer.fontRenderingMode = FontRenderingMode.Smooth;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Font>(PlaceFontPath) ?? throw new InvalidOperationException($"{PlaceFontPath} missing");
        }

        const int PlaceFontSize = 56;

        internal static Material PlaceTextMaterial(Font font)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "PlaceText", WorldTextFont.ShaderName);
            m.mainTexture = font.material.mainTexture;
            EditorUtility.SetDirty(m);
            return m;
        }

        static TextMesh PlaceLine(Transform parent, string name, Font font, Material mat, float lineHeight, Vector3 local, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 0;                                   // static atlas: the import size
            tm.characterSize = lineHeight * 10f / PlaceFontSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = colour;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return tm;
        }

        // ------------------------------------------------------------------------------------------ place plaques

        const float PlaqueStandOff = 0.025f;
        static readonly Color PlaceInk = new Color(0.949f, 0.902f, 0.812f);   // #F2E6CF, the plate labels' ivory

        static int PlacePlaques(LevelBuildContext ctx)
        {
            var places = LoadPlaces(ctx.Level.levelId);
            if (places == null) return 0;
            Font font = PlaceFont();
            Material text = PlaceTextMaterial(font);
            Material wood = Shaded("TagWood", LacquerShader, Hex("#4A3226"), Hex("#8C7A6C"), 0.12f);
            Material cap = Shaded("TagCap", LacquerShader, Hex("#2A1E18"), Hex("#8C7A6C"), 0.1f);
            Material endgrain = Shaded("TagEndgrain", LacquerShader, Hex("#725441"), Hex("#9A8172"), 0.1f);
            var timber = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath("WayfindingAndArtV2/SM_NSW_C6_CedarTag"));
            MeshFilter timberMesh = timber != null ? timber.GetComponentInChildren<MeshFilter>(true) : null;
            RoomGraph initial = RoomGraph.FromLayout(ctx.Level);
            string[] ids = places.Keys.ToArray();
            string[] zh = ids.Select(i => places[i].zh).ToArray(), en = ids.Select(i => places[i].en).ToArray();
            int n = 0;
            foreach (DoorNameplate plate in UnityEngine.Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform pt = plate.transform, socket = pt.parent;
                if (socket == null) continue;
                RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.FindDoorOrFace(socket.name) != null);
                if (room == null) continue;
                DoorLayout door = room.FindDoorOrFace(socket.name);
                // where the reviewed tag sat (its board's centre and facing), then the old tag goes dark
                Transform oldBoard = pt.Find(NameplateDecor.BoardName);
                Vector3 centre = oldBoard != null && oldBoard.TryGetComponent(out Renderer ob) ? ob.bounds.center : pt.position;
                Quaternion facing = oldBoard != null ? oldBoard.rotation : pt.rotation;
                // into the old tag's lettering plane, then a little proud of it (the rotatable room's shoji bands stand
                // 3 cm off its walls and hid a board at the old depth)
                Vector3 outward = facing * Vector3.back;
                centre += outward * (Mathf.Max(0f, Vector3.Dot(pt.position - centre, outward)) + PlaqueStandOff);
                foreach (Renderer r in pt.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

                bool pond = room.roomId == "Room_POND" && !door.IsHatch;   // seen from across the pool: larger
                float h = pond ? 0.19f : 0.115f, hs = h * 0.34f;
                // Review v2 §2-5: a fixed door's partner changes with the act tables (the act-2 / act-3 rewiring): size the
                // board for every place it will name, not only the dusk one ("浴场门口" outgrew a board sized for "内汤").
                IEnumerable<int> shown = door.IsReconfigurable ? Enumerable.Range(0, ids.Length)
                    : PartnerRooms(ctx.Level, initial, door.socketId).Select(r => Array.IndexOf(ids, r)).Where(i => i >= 0).Distinct();
                int zhChars = Math.Max(2, shown.Select(i => zh[i].Length).DefaultIfEmpty(1).Max());
                int enChars = Math.Max(6, shown.Select(i => en[i].Length).DefaultIfEmpty(6).Max());
                float w = Mathf.Max(zhChars * h * 0.98f, enChars * hs * 0.66f) + h * 0.7f;
                float ht = h + hs + h * 0.62f;

                var go = new GameObject(PlacePlaquePrefix + socket.name);
                go.transform.SetParent(socket, false);
                go.transform.SetPositionAndRotation(centre, facing);
                // board: the approved cedar tag mesh, scaled to the text; front face at local z = 0 (text in front, -z)
                var board = new GameObject("Board");
                board.transform.SetParent(go.transform, false);
                var mr = board.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                if (timberMesh != null && timberMesh.sharedMesh != null && timberMesh.sharedMesh.bounds.size.z > .001f)
                {
                    Bounds mb = timberMesh.sharedMesh.bounds;
                    var sc = new Vector3(w / mb.size.x, ht / mb.size.y, 0.022f / mb.size.z);
                    board.transform.localScale = sc;
                    board.transform.localPosition = new Vector3(-mb.center.x * sc.x, -mb.center.y * sc.y, -mb.min.z * sc.z);
                    board.AddComponent<MeshFilter>().sharedMesh = timberMesh.sharedMesh;
                    mr.sharedMaterials = timberMesh.GetComponent<MeshRenderer>().sharedMaterials.Select(m =>
                        m != null && m.name.IndexOf("Endgrain", StringComparison.OrdinalIgnoreCase) >= 0 ? endgrain : wood).ToArray();
                }
                else
                {
                    board.transform.localScale = new Vector3(w, ht, 0.022f);
                    board.transform.localPosition = new Vector3(0f, 0f, 0.011f);
                    board.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    mr.sharedMaterial = wood;
                }
                var top = new GameObject("Cap");
                top.transform.SetParent(go.transform, false);
                top.transform.localPosition = new Vector3(0f, ht * 0.5f + 0.012f, 0.004f);
                top.transform.localScale = new Vector3(w + 0.05f, 0.024f, 0.045f);
                top.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var tr = top.AddComponent<MeshRenderer>();
                tr.sharedMaterial = cap;
                tr.shadowCastingMode = ShadowCastingMode.Off;

                float gap = h * 0.12f;
                float zhY = (hs + gap) * 0.5f, enY = -(h + gap) * 0.5f;
                TextMesh nameLine = PlaceLine(go.transform, "Place", font, text, h, new Vector3(0f, zhY, -0.003f), PlaceInk);
                TextMesh subLine = PlaceLine(go.transform, "PlaceEn", font, text, hs, new Vector3(0f, enY, -0.003f), PlaceInk * new Color(1f, 1f, 1f, 0.82f));
                var pp = go.AddComponent<PlacePlaque>();
                pp.Configure(socket.name, nameLine, subLine, ids, zh, en);
                pp.Show(PartnerRoom(initial, door.socketId));
                n++;
            }
            return n;
        }

        /// <summary>Every room a fixed door leads to in some act: the level's own (dusk) graph and each act table's links.</summary>
        static IEnumerable<string> PartnerRooms(LevelLayout level, RoomGraph initial, string socketId)
        {
            string first = PartnerRoom(initial, socketId);
            if (first != null) yield return first;
            if (level.acts == null) yield break;
            foreach (ActLayout act in level.acts)
                foreach (ConnectionLayout c in act.connections)
                {
                    string other = c.a == socketId ? c.b : c.b == socketId ? c.a : null;
                    string room = other != null ? initial.Socket(other)?.RoomId : null;
                    if (room != null) yield return room;
                }
        }

        static string PartnerRoom(RoomGraph g, string socketId)
        {
            string partner = g.PartnerOf(socketId);
            if (partner == null || g.IsConcealed(partner)) return null;
            return g.Socket(partner)?.RoomId;
        }

        // ------------------------------------------------------------------------------------------ rule pictograms

        /// <summary>Iron pictogram plates on the jamb for BOX ONLY (a crate) and PLAYER ONLY (a figure); the floating rule
        /// text and its lintel board go dark. Doors with a size limit keep their text (none in chapter 6).</summary>
        static int RuleIcons(LevelBuildContext ctx)
        {
            if (LoadPlaces(ctx.Level.levelId) == null) return 0;
            Material iron = Lit("RuleIron", Hex("#2A2724"), 0.35f);
            Material ink = Shaded("RuleInk", LacquerShader, Hex("#EADFC8"), Hex("#B8AC98"), 0.1f);
            Mesh crate = RuleGlyph(true), figure = RuleGlyph(false);
            int n = 0;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                if (sockets == null) continue;
                foreach (DoorLayout door in room.DoorsAndFaces())
                {
                    if (door.PassRule == DoorPasses.Both || door.maxObjectSize > 0f) continue;
                    Transform socket = sockets.Find(door.socketId);
                    if (socket == null) continue;
                    if (door.socketId == "Socket_FLIP_H" && door.IsHatch)
                        TrimFreightHatch(socket, room, door);
                    foreach (string dark in new[] { GreyboxRoomBuilder.GateSignName, GateSignBoardName })
                    {
                        Transform t = socket.Find(dark);
                        if (t != null) foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    }
                    var go = new GameObject(RuleIconPrefix + door.socketId);
                    go.transform.SetParent(socket, false);
                    go.transform.localRotation = Quaternion.identity;
                    float size = Mathf.Max(door.PassRule == DoorPasses.ObjectOnly ? 0.24f : 0.16f, door.frameThickness + 0.02f);
                    go.transform.localPosition = RuleIconSpot(socket, geometry, room, door);
                    var plateGo = new GameObject("Plate");
                    plateGo.transform.SetParent(go.transform, false);
                    plateGo.transform.localPosition = new Vector3(0f, 0f, 0.004f);
                    plateGo.transform.localScale = new Vector3(size, size, 0.008f);
                    plateGo.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    var pr = plateGo.AddComponent<MeshRenderer>();
                    pr.sharedMaterial = iron;
                    pr.shadowCastingMode = ShadowCastingMode.Off;
                    var glyph = new GameObject(door.PassRule == DoorPasses.ObjectOnly ? "Crate" : "Figure");
                    glyph.transform.SetParent(go.transform, false);
                    glyph.transform.localPosition = new Vector3(0f, 0f, -0.0015f);
                    glyph.transform.localScale = Vector3.one * (size / 0.13f);
                    glyph.AddComponent<MeshFilter>().sharedMesh = door.PassRule == DoorPasses.ObjectOnly ? crate : figure;
                    var gr = glyph.AddComponent<MeshRenderer>();
                    gr.sharedMaterial = ink;
                    gr.shadowCastingMode = ShadowCastingMode.Off;
                    n++;
                }
            }
            return n;
        }

        // The aperture is cut into the shell. Apply a deep lining outside its clear width and height,
        // with a worn edge at the sill that becomes horizontal only after rotation. No colliders.
        static void TrimFreightHatch(Transform socket, RoomLayout room, DoorLayout door)
        {
            Material oak = Shaded("FreightHatchOak", LacquerShader, Hex("#5F4336"), Hex("#796862"), .17f);
            Material worn = Shaded("FreightHatchWear", LacquerShader, Hex("#B39979"), Hex("#8E8278"), .24f);
            float w = door.width, h = door.height;
            float depth = room.wallThickness + .14f;
            foreach (float side in new[] { -1f, 1f })
                Part(side < 0f ? "FreightHatchJambL" : "FreightHatchJambR", socket,
                    new Vector3(side * (w * .5f + .065f), h * .5f, -.05f), new Vector3(.13f, h, depth), oak);
            Part("FreightHatchLintel", socket, new Vector3(0f, h + .07f, -.05f),
                new Vector3(w + .26f, .14f, depth), oak);
            Part("FreightHatchSill", socket, new Vector3(0f, -.075f, -.05f),
                new Vector3(w + .26f, .15f, depth), oak);
            Part("FreightHatchSillWear", socket, new Vector3(0f, -.021f, -.05f - depth * .5f - .003f),
                new Vector3(w + .08f, .034f, .012f), worn);
        }

        /// <summary>Socket-space centre of the pictogram: on the room face of a jamb at 1.45 m (the side away from the
        /// place plaque), or for a hatch on the room face of its sill bar.</summary>
        static Vector3 RuleIconSpot(Transform socket, Transform geometry, RoomLayout room, DoorLayout door)
        {
            float face = -(room.wallThickness * 0.5f) - 0.004f;
            if (door.IsHatch)
            {
                // This ceiling hatch becomes a vertical freight opening. Mark its head rather than the icy sill.
                if (room.roomId == "Room_FLIP" && door.PassRule == DoorPasses.ObjectOnly)
                    return new Vector3(0f, door.height + 0.23f, face);
                return new Vector3(0f, -door.frameThickness * 0.5f, face);
            }
            Transform plaque = socket.Find(PlacePlaquePrefix + door.socketId);
            float plaqueSide = plaque != null ? Mathf.Sign(socket.InverseTransformPoint(plaque.position).x + 1e-4f) : 1f;
            float y = Mathf.Min(1.45f, door.height - 0.25f);
            foreach (string part in new[] { "_JambL", "_JambR" })
            {
                Transform jamb = geometry != null ? geometry.Find($"DoorFrame_{door.socketId}{part}") : null;
                if (jamb == null || !jamb.TryGetComponent(out Renderer jr)) continue;
                Bounds b = LocalBounds(socket, jr);
                if (Mathf.Sign(b.center.x) == plaqueSide) continue;
                return new Vector3(b.center.x, y, Mathf.Min(face, b.min.z - 0.004f));
            }
            return new Vector3(-plaqueSide * (door.width * 0.5f + door.frameThickness * 0.5f), y, face);
        }

        /// <summary>Flat pictogram in a 0.13 m plate's frame (x right, y up, facing -z): a braced crate or a standing figure.</summary>
        static Mesh RuleGlyph(bool crate)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            void Bar(Vector2 p0, Vector2 p1, float width)
            {
                Vector2 d = (p1 - p0).normalized, nrm = new Vector2(-d.y, d.x) * width * 0.5f;
                Quad(p0 - nrm, p0 + nrm, p1 + nrm, p1 - nrm);
            }
            void Disc(Vector2 c, float r)
            {
                int i0 = v.Count;
                v.Add(c);
                for (int k = 0; k <= 20; k++)
                {
                    float a = k / 20f * Mathf.PI * 2f;
                    v.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                    if (k > 0) t.AddRange(new[] { i0, i0 + k + 1, i0 + k });
                }
            }
            if (crate)
            {
                const float s = 0.036f, b = 0.011f;
                Bar(new Vector2(-s, -s), new Vector2(s, -s), b);
                Bar(new Vector2(-s, s), new Vector2(s, s), b);
                Bar(new Vector2(-s, -s - b * .5f), new Vector2(-s, s + b * .5f), b);
                Bar(new Vector2(s, -s - b * .5f), new Vector2(s, s + b * .5f), b);
                Bar(new Vector2(-s, -s), new Vector2(s, s), b * 0.8f);
            }
            else
            {
                Disc(new Vector2(0f, 0.034f), 0.012f);
                Quad(new Vector2(-0.019f, 0.016f), new Vector2(0.019f, 0.016f), new Vector2(0.013f, -0.014f), new Vector2(-0.013f, -0.014f));
                Bar(new Vector2(-0.007f, -0.012f), new Vector2(-0.009f, -0.046f), 0.011f);
                Bar(new Vector2(0.007f, -0.012f), new Vector2(0.009f, -0.046f), 0.011f);
                Bar(new Vector2(-0.018f, 0.014f), new Vector2(-0.025f, -0.012f), 0.008f);
                Bar(new Vector2(0.018f, 0.014f), new Vector2(0.025f, -0.012f), 0.008f);
            }
            // the shapes above are wound either way: emit both windings (it is a few dozen triangles)
            int count = t.Count;
            for (int i = 0; i < count; i += 3) t.AddRange(new[] { t[i], t[i + 2], t[i + 1] });
            var mesh = new Mesh { name = crate ? "C6_RuleGlyph_Crate" : "C6_RuleGlyph_Figure" };
            mesh.SetVertices(v);
            mesh.SetNormals(v.Select(_ => Vector3.back).ToList());
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------------------------------ plate labels

        /// <summary>The pressure-plate plaques (SnowInnLevelStyle.Mech Finish) said "LANE" beside a door and "→ POND-2" at the
        /// plate: plate ids and door codes. They now say the plate's place beside the door, and the door's place at the plate.</summary>
        static int PlacePlateLabels(LevelBuildContext ctx)
        {
            var places = LoadPlaces(ctx.Level.levelId);
            if (places == null) return 0;
            Font font = PlaceFont();
            Material mat = PlaceTextMaterial(font);
            var plateRoom = new Dictionary<string, string>();
            var doorRoom = new Dictionary<string, string>();
            var platesOfDoor = new Dictionary<string, List<string>>();
            var doorsOfPlate = new Dictionary<string, List<string>>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                foreach (DoorLayout d in room.DoorsAndFaces()) doorRoom[d.socketId] = room.roomId;
                foreach (FixtureLayout f in room.fixtures)
                    if (f.HasPlate)
                    {
                        plateRoom[f.plate.id] = room.roomId;
                        foreach (string id in f.plate.powers)
                        {
                            if (!platesOfDoor.TryGetValue(id, out var a)) platesOfDoor[id] = a = new List<string>();
                            a.Add(f.plate.id);
                            if (!doorsOfPlate.TryGetValue(f.plate.id, out var b)) doorsOfPlate[f.plate.id] = b = new List<string>();
                            b.Add(id);
                        }
                    }
            }
            string Place(string roomId) => roomId != null && places.TryGetValue(roomId, out var p) ? p.zh : null;
            int n = 0;
            foreach (TextMesh tm in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tm.name != "PlateLabel" || tm.transform.parent == null) continue;
                string sign = tm.transform.parent.name;
                List<string> names = null;
                if (sign.StartsWith(SnowInnPowerLook.DoorTagPrefix, StringComparison.Ordinal)
                    && platesOfDoor.TryGetValue(sign.Substring(SnowInnPowerLook.DoorTagPrefix.Length), out var plates))
                    names = plates.Select(p => Place(plateRoom[p])).Where(s => s != null).Distinct().ToList();
                else if (sign.StartsWith(PowerIndicator.SignPrefix, StringComparison.Ordinal)
                         && doorsOfPlate.TryGetValue(sign.Substring(PowerIndicator.SignPrefix.Length), out var doors))
                    names = doors.Select(d => doorRoom.TryGetValue(d, out string r) ? Place(r) : null).Where(s => s != null).Distinct()
                        .Select(s => "→ " + s).ToList();
                if (names == null || names.Count == 0) continue;
                tm.text = string.Join(" · ", names);
                tm.font = font;
                tm.characterSize *= 1.15f * tm.fontSize / PlaceFontSize;
                tm.fontSize = 0;
                tm.GetComponent<MeshRenderer>().sharedMaterial = mat;
                if (!sign.StartsWith(SnowInnPowerLook.DoorTagPrefix, StringComparison.Ordinal)) ReadAlongSlot(tm.transform);
                n++;
            }
            return n;
        }

        /// <summary>
        /// Review v2 §2-9: a floor plate's "→ place" label lay along the ice slot (its up = the tray face's north), so from
        /// the head of the slot - where the player stands to push - it read turned 90°. Beside a slot, the label's up now
        /// runs along the slot towards the plate's end: read from the slot's head, the far end is "up".
        /// </summary>
        static void ReadAlongSlot(Transform label)
        {
            Transform sign = label.parent, room = sign != null && sign.parent != null ? sign.parent.parent : null;
            if (room == null) return;
            Vector3 up = room.up;
            if (Vector3.Dot(-sign.forward, up) < 0.9f) return;            // wall signs read upright already
            NullSpace.Puzzles.IceRect best = default;
            float bestD = 3f;                                              // a slot beside the sign, not one across the room
            foreach (NullSpace.Puzzles.IceSurface ice in room.GetComponentsInChildren<NullSpace.Puzzles.IceSurface>(true))
            {
                NullSpace.Puzzles.IceRect r = ice.WorldRect;
                if (!r.FacesUp(up)) continue;
                Vector3 local = Quaternion.Inverse(r.Rotation) * (label.position - r.Center);
                float dx = Mathf.Max(0f, Mathf.Abs(local.x) - r.HalfSize.x), dz = Mathf.Max(0f, Mathf.Abs(local.z) - r.HalfSize.y);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < bestD) { bestD = d; best = r; }
            }
            if (bestD >= 3f) return;
            Vector3 axis = best.Rotation * (best.HalfSize.x >= best.HalfSize.y ? Vector3.right : Vector3.forward);
            if (Vector3.Dot(sign.position - best.Center, axis) < 0f) axis = -axis;   // towards the plate's end
            label.rotation = Quaternion.LookRotation(-up, axis);
            // Below the plaque as read from the head (towards the head), the line running away from the slot.
            Transform board = sign.Find(NameplateDecor.BoardName);
            Vector3 centre = board != null && board.TryGetComponent(out Renderer br) ? br.bounds.center : sign.position;
            Vector3 right = Vector3.Cross(up, axis);
            bool slotOnRight = Vector3.Dot(best.Center - centre, right) > 0f;
            var tm = label.GetComponent<TextMesh>();
            tm.anchor = slotOnRight ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            tm.alignment = slotOnRight ? TextAlignment.Right : TextAlignment.Left;
            Vector3 onFloor = label.position - up * Vector3.Dot(label.position - centre, up);
            label.position = centre - axis * 0.42f + right * (slotOnRight ? 0.3f : -0.3f) + (label.position - onFloor);
        }

        /// <summary>
        /// Review v2 §2-5 (b61 / b62 / b74: "冰槽 回廊" and "庭池 GARDEN P…" cut by a post): a compiled room's wall relief
        /// stands proud of the plaster - posts 6 cm, the nageshi 8 cm (compile_inn_room.py) - and a plaque or door power tag
        /// placed a few cm off the wall was cut by the post framing its door. In a compiled room each plaque and door tag
        /// (with its label) moves out until its back is <see cref="ReliefClearance"/> off the wall's inner face.
        /// </summary>
        public const float ReliefClearance = 0.095f;

        static int ClearOfWallRelief(LevelBuildContext ctx)
        {
            int n = 0;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                if (!root.GetComponentsInChildren<Transform>(true).Any(t => t.name == ShellName)) continue;
                var signs = root.GetComponentsInChildren<Transform>(true).Where(t =>
                    t.name.StartsWith(PlacePlaquePrefix, StringComparison.Ordinal)
                    || t.name.StartsWith(SnowInnPowerLook.DoorTagPrefix, StringComparison.Ordinal)).ToList();
                foreach (Transform sign in signs)
                {
                    Renderer[] rs = sign.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
                    if (rs.Length == 0) continue;
                    // the wall it hangs on: the room-local axis its face points along (into the room)
                    Vector3 inward = sign.rotation * Vector3.back;
                    Vector3 local = Quaternion.Inverse(root.rotation) * inward;
                    if (Mathf.Abs(local.y) > 0.5f) continue;                       // not on a wall
                    bool alongX = Mathf.Abs(local.x) > Mathf.Abs(local.z);
                    float half = (alongX ? room.size.x : room.size.z) * 0.5f;
                    Vector3 wallLocal = alongX ? new Vector3(-Mathf.Sign(local.x) * half, 0f, 0f) : new Vector3(0f, 0f, -Mathf.Sign(local.z) * half);
                    Vector3 nrm = root.rotation * (alongX ? new Vector3(Mathf.Sign(local.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(local.z)));
                    float wall = Vector3.Dot(root.TransformPoint(wallLocal), nrm);
                    float back = float.MaxValue;
                    foreach (Renderer r in rs)
                    {
                        Bounds b = r.bounds;
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                            back = Mathf.Min(back, Vector3.Dot(c, nrm));
                        }
                    }
                    float push = ReliefClearance - (back - wall);
                    if (push <= 0.002f || push > 0.3f) continue;                   // already clear / not on this wall
                    sign.position += nrm * push;
                    n++;
                }
            }
            return n;
        }

        /// <summary>A plate-powered door also gets a power tag beside its jamb (placed after the plaques); where the place
        /// plaque would cover it, the plaque moves up to clear the tag (and its label) by 5 cm.</summary>
        static int ClearPlaquesOffPowerTags(LevelBuildContext ctx)
        {
            if (LoadPlaces(ctx.Level.levelId) == null) return 0;
            int n = 0;
            foreach (PlacePlaque pp in UnityEngine.Object.FindObjectsByType<PlacePlaque>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform plaque = pp.transform, socket = plaque.parent;
                Transform tag = socket != null ? socket.Find(SnowInnPowerLook.DoorTagPrefix + socket.name) : null;
                if (tag == null) continue;
                Renderer[] mine = plaque.GetComponentsInChildren<Renderer>(), theirs = tag.GetComponentsInChildren<Renderer>();
                if (mine.Length == 0 || theirs.Length == 0) continue;
                Bounds a = LocalBounds(socket, mine[0]), b = LocalBounds(socket, theirs[0]);
                foreach (Renderer r in mine) a.Encapsulate(LocalBounds(socket, r));
                foreach (Renderer r in theirs) b.Encapsulate(LocalBounds(socket, r));
                bool overlap = a.min.x < b.max.x && b.min.x < a.max.x && a.min.y < b.max.y && b.min.y < a.max.y;
                if (!overlap) continue;
                plaque.localPosition += new Vector3(0f, b.max.y + 0.05f - a.min.y, 0f);
                n++;
            }
            return n;
        }
    }
}
