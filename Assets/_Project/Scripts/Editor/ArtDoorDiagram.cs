using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Polish 2026-11-19 (user playtest, chapter 2 F1): a box-only "drop slot" door carried three or four separate
    /// labels (two level signs, the BOX ONLY gate sign, the nameplate) that nobody read at a glance. This draws one
    /// picture board beside the door instead and hides the labels it replaces:
    /// <code>
    ///   BOX ONLY
    ///   [crate] → [door] ✓     [person] → [door] ✗
    ///   [crate ↓ on plate] → [door A-2 lit]
    /// </code>
    /// Art data (<c>Data/Styles/DoorDiagrams.json</c>), not level data: door, side and height of the board, the door
    /// the plate powers (its player-facing name is printed under it), and the level signs it replaces. Built after
    /// the bake is applied and not a bake input (like the wall numeral): a renderer named <c>Sign_Diagram_…</c>
    /// (so door labels are laid out around it), no collider, no shadow.
    /// </summary>
    public static class ArtDoorDiagram
    {
        /// <summary>Before/after captures: "1" builds nothing (shared by <see cref="ArtWayLights"/> and <see cref="ArtDoorDiagram"/>).</summary>
        public const string OffVariable = "NULLSPACE_WAYDECOR_OFF";
        public const string DataPath = "Assets/_Project/Data/Styles/DoorDiagrams.json";
        public const string Prefix = "Sign_Diagram_";
        public const float Width = 2.3f, Height = 1.95f, FooterHeight = 0.36f;
        /// <summary>Stands this far off the wall's inner face (clear of the 2 cm panel relief).</summary>
        public const float Lift = 0.035f;

        [Serializable]
        public class Entry
        {
            public string levelId, socketId, poweredSocketId, side = "Left";
            /// <summary>Optional small line under the pictures (kept from a replaced sign that names a room).</summary>
            public string footer = "";
            /// <summary>Uniform size of the board (1 = <see cref="Width"/> × <see cref="Height"/> m, plus the footer).</summary>
            public float gap = 0.45f, centreY = 1.75f, scale = 1f;
            public List<string> replacesSigns = new List<string>();
            public bool hideGateSign = true;
        }

        [Serializable]
        class Table { public List<Entry> diagrams = new List<Entry>(); }

        public static List<Entry> Load(string path = DataPath)
        {
            if (!File.Exists(path)) return new List<Entry>();
            Table t = JsonUtility.FromJson<Table>(File.ReadAllText(path));
            foreach (Entry e in t.diagrams)
            {
                string where = $"DoorDiagrams.json: level '{e.levelId}' door '{e.socketId}'";
                if (string.IsNullOrEmpty(e.levelId) || string.IsNullOrEmpty(e.socketId)) throw new InvalidOperationException($"{where}: levelId and socketId are required.");
                if (e.side != "Left" && e.side != "Right") throw new InvalidOperationException($"{where}: side '{e.side}' must be Left or Right.");
                if (e.scale <= 0.2f || e.scale > 2f) throw new InvalidOperationException($"{where}: scale {e.scale} out of range (0.2, 2].");
            }
            return t.diagrams;
        }

        /// <summary>
        /// Hides the labels each diagram replaces. Called before the bake (ArtBake.Apply), so the hidden signs are not
        /// bake inputs and leave no baked shadow above the door (they did in F1 until 2026-11-19).
        /// </summary>
        public static void HideReplaced(LevelBuildContext ctx, IEnumerable<Entry> table = null)
        {
            if (Environment.GetEnvironmentVariable(OffVariable) == "1") return;
            foreach (Entry e in (table ?? Load()).Where(n => n.levelId == ctx.Level.levelId))
            {
                string where = $"DoorDiagrams.json: level '{e.levelId}' door '{e.socketId}'";
                RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.doors.Any(d => d.socketId == e.socketId))
                                  ?? throw new InvalidOperationException($"{where}: no such door.");
                Transform root = ctx.Rooms[room.roomId];
                foreach (string text in e.replacesSigns)
                {
                    GameObject sign = FindSign(root.gameObject.scene, text)
                                      ?? throw new InvalidOperationException($"{where}: no level sign '{text}' to replace.");
                    sign.SetActive(false);
                }
                if (e.hideGateSign)
                    root.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{e.socketId}/{GreyboxRoomBuilder.GateSignName}")?.gameObject.SetActive(false);
            }
        }

        /// <summary>Builds every diagram of <paramref name="ctx"/>'s level. Returns the boards built.</summary>
        public static List<GameObject> Build(LevelBuildContext ctx, ArtKit kit, ArtMaterials mats, IEnumerable<Entry> table = null)
        {
            var built = new List<GameObject>();
            if (Environment.GetEnvironmentVariable(OffVariable) == "1") return built;
            List<Entry> entries = (table ?? Load()).Where(n => n.levelId == ctx.Level.levelId).ToList();
            if (entries.Count == 0) return built;
            Dictionary<string, string> names = DoorLabels.DisplayNames(ctx.Level);
            foreach (Entry e in entries)
            {
                string where = $"DoorDiagrams.json: level '{e.levelId}' door '{e.socketId}'";
                RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.doors.Any(d => d.socketId == e.socketId))
                                  ?? throw new InvalidOperationException($"{where}: no such door.");
                DoorLayout door = room.doors.First(d => d.socketId == e.socketId);
                if (door.IsHatch) throw new InvalidOperationException($"{where}: diagrams go beside wall doors, not hatches.");
                string powered = null;
                if (!string.IsNullOrEmpty(e.poweredSocketId) && !names.TryGetValue(e.poweredSocketId, out powered))
                    throw new InvalidOperationException($"{where}: no powered door '{e.poweredSocketId}'.");
                Transform root = ctx.Rooms[room.roomId];
                Transform socket = root.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{door.socketId}");

                var go = new GameObject(Prefix + door.socketId);
                go.transform.SetParent(socket, false);
                float sideSign = e.side == "Left" ? -1f : 1f;
                float x = sideSign * (door.width * 0.5f + door.frameThickness + e.gap + Width * e.scale * 0.5f);
                // Socket space: +Z out of the room, the viewer stands inside looking along +Z (so +X is their right).
                go.transform.localPosition = new Vector3(x, e.centreY, -(room.wallThickness * 0.5f + Lift));
                go.transform.localScale = new Vector3(e.scale, e.scale, 1f);
                if (!string.IsNullOrEmpty(e.footer) && !GlyphText.Supports(kit, e.footer))
                    throw new InvalidOperationException($"{where}: footer '{e.footer}' has characters the glyph kit lacks.");
                go.AddComponent<MeshFilter>().sharedMesh = BuildMesh(kit, powered, e.footer, Prefix + door.socketId);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { mats.SignPlate, mats.SignLetters, mats.Crate, mats.FrameRed, mats.ExitGlow };
                r.shadowCastingMode = ShadowCastingMode.Off;
                built.Add(go);
            }
            return built;
        }

        static GameObject FindSign(UnityEngine.SceneManagement.Scene scene, string text)
        {
            string name = ArtLevelStyle.SignObjectName(text);
            foreach (GameObject g in scene.GetRootGameObjects())
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t.gameObject;
                if (t.name.StartsWith("Sign_", StringComparison.Ordinal) && t.TryGetComponent(out TextMesh tm) && tm.text == text) return t.gameObject;
            }
            return null;
        }

        // Sub-meshes: 0 board (Navy), 1 strokes (Ivory), 2 crate (Peach), 3 "no" cross (Signal Red), 4 lit door (glow).
        const int Board = 0, Ink = 1, Crate = 2, Red = 3, Glow = 4;
        const float Stroke = 0.045f;

        /// <summary>
        /// The board in its own space: centred on the origin, letters and pictograms on the -Z face (towards the
        /// viewer), the back of the board at z = 0.
        /// </summary>
        public static Mesh BuildMesh(ArtKit kit, string poweredName, string footer, string meshName)
        {
            var b = new PartMeshBuilder();
            const float depth = 0.03f;
            float front = -depth;
            bool foot = !string.IsNullOrEmpty(footer);
            float h = Height + (foot ? FooterHeight : 0f), cy = foot ? -FooterHeight * 0.5f : 0f;
            b.Box(new Vector3(0f, cy, -depth * 0.5f), new Vector3(Width, h, depth), Board);
            // A thin Ivory rule inside the edge, like the room plates' border.
            Frame(b, new Vector3(0f, cy, front), Width - 0.1f, h - 0.1f, 0.02f, Ink);

            float z = front - 0.004f;
            // Row 1: title.
            GlyphText.Add(b, kit, "BOX ONLY", new Vector3(0f, 0.72f, z), Vector3.right, Vector3.up, Vector3.back, 0.2f, Ink);
            // Divider.
            Rect(b, new Vector2(0f, 0.5f), new Vector2(Width - 0.3f, 0.02f), z, Ink);

            // Row 2: crate → door ✓ | person → door ✗ (everything inside ±0.98 of the 1.1 m half-width frame).
            float y2 = 0.12f;
            CrateIcon(b, new Vector2(-0.78f, y2 - 0.08f), 0.32f, z);
            Arrow(b, new Vector2(-0.55f, y2 - 0.08f), new Vector2(-0.38f, y2 - 0.08f), z, Ink);
            DoorIcon(b, new Vector2(-0.16f, y2 - 0.25f), 0.32f, 0.5f, z, false);
            Check(b, new Vector2(-0.16f, y2), 0.16f, z);
            Rect(b, new Vector2(0.12f, y2), new Vector2(0.02f, 0.55f), z, Ink); // column rule
            PersonIcon(b, new Vector2(0.36f, y2 - 0.25f), 0.5f, z);
            Arrow(b, new Vector2(0.5f, y2 - 0.02f), new Vector2(0.64f, y2 - 0.02f), z, Ink);
            DoorIcon(b, new Vector2(0.82f, y2 - 0.25f), 0.32f, 0.5f, z, false);
            Cross(b, new Vector2(0.82f, y2), 0.15f, z - 0.003f);

            Rect(b, new Vector2(0f, -0.28f), new Vector2(Width - 0.3f, 0.02f), z, Ink);

            // Row 3: crate drops onto the plate → the named door lights.
            float y3 = -0.56f;
            Arrow(b, new Vector2(-0.72f, y3 + 0.2f), new Vector2(-0.72f, y3 + 0.07f), z, Ink);
            CrateIcon(b, new Vector2(-0.72f, y3 - 0.1f), 0.28f, z);
            Rect(b, new Vector2(-0.72f, y3 - 0.285f), new Vector2(0.5f, 0.08f), z, Glow);           // the plate, lit
            Line(b, new Vector2(-1.0f, y3 - 0.345f), new Vector2(-0.44f, y3 - 0.345f), z - 0.002f, Ink); // the floor
            Arrow(b, new Vector2(-0.38f, y3 - 0.1f), new Vector2(-0.12f, y3 - 0.1f), z, Ink);
            DoorIcon(b, new Vector2(0.14f, y3 - 0.345f), 0.32f, 0.5f, z, true);
            if (!string.IsNullOrEmpty(poweredName))
                GlyphText.Add(b, kit, poweredName, new Vector3(0.62f, y3 - 0.1f, z), Vector3.right, Vector3.up, Vector3.back, 0.17f, Ink);
            if (foot)
            {
                Rect(b, new Vector2(0f, -Height * 0.5f), new Vector2(Width - 0.3f, 0.02f), z, Ink);
                GlyphText.Add(b, kit, footer, new Vector3(0f, -Height * 0.5f - FooterHeight * 0.5f + 0.02f, z), Vector3.right, Vector3.up, Vector3.back, 0.13f, Ink);
            }
            return b.Bake(meshName);
        }

        static void Rect(PartMeshBuilder b, Vector2 centre, Vector2 size, float z, int sub)
        {
            Vector3 c = new Vector3(centre.x, centre.y, z);
            float hx = size.x * 0.5f, hy = size.y * 0.5f;
            b.Quad(c + new Vector3(-hx, -hy, 0f), c + new Vector3(-hx, hy, 0f), c + new Vector3(hx, hy, 0f), c + new Vector3(hx, -hy, 0f), Vector3.back, sub);
        }

        /// <summary>A stroke from a to b, <see cref="Stroke"/> wide.</summary>
        static void Line(PartMeshBuilder b, Vector2 a, Vector2 c, float z, int sub, float width = Stroke)
        {
            Vector2 d = (c - a).normalized, n = new Vector2(-d.y, d.x) * (width * 0.5f);
            a -= d * (width * 0.5f);
            c += d * (width * 0.5f);
            Vector3 P(Vector2 p) => new Vector3(p.x, p.y, z);
            b.Quad(P(a - n), P(a + n), P(c + n), P(c - n), Vector3.back, sub);
        }

        static void Frame(PartMeshBuilder b, Vector3 at, float w, float h, float t, int sub)
        {
            float z = at.z - 0.002f, y = at.y;
            Rect(b, new Vector2(0f, y + h * 0.5f), new Vector2(w, t), z, sub);
            Rect(b, new Vector2(0f, y - h * 0.5f), new Vector2(w, t), z, sub);
            Rect(b, new Vector2(-w * 0.5f, y), new Vector2(t, h), z, sub);
            Rect(b, new Vector2(w * 0.5f, y), new Vector2(t, h), z, sub);
        }

        static void Arrow(PartMeshBuilder b, Vector2 from, Vector2 to, float z, int sub)
        {
            Vector2 d = (to - from).normalized, n = new Vector2(-d.y, d.x);
            Line(b, from, to - d * 0.03f, z, sub);
            Vector3 P(Vector2 p) => new Vector3(p.x, p.y, z);
            Vector2 tip = to + d * 0.04f, l = to - d * 0.08f + n * 0.08f, r = to - d * 0.08f - n * 0.08f;
            b.Tri(P(tip), P(l), P(r), Vector3.back, Vector3.back, sub);
        }

        /// <summary>Peach crate with a Navy band.</summary>
        static void CrateIcon(PartMeshBuilder b, Vector2 centre, float size, float z)
        {
            // Like the game's crate: Peach faces, a Navy band round the middle (no diagonal: that would read as "no").
            Rect(b, centre, new Vector2(size, size), z, Crate);
            Line(b, centre + new Vector2(-size * 0.5f, 0f), centre + new Vector2(size * 0.5f, 0f), z - 0.002f, Board, size * 0.1f);
        }

        /// <summary>Doorway outline (sill at <paramref name="sill"/>): two jambs and a lintel; lit = glowing fill.</summary>
        static void DoorIcon(PartMeshBuilder b, Vector2 sill, float w, float h, float z, bool lit)
        {
            if (lit) Rect(b, sill + new Vector2(0f, h * 0.5f), new Vector2(w, h), z, Glow);
            float zi = z - 0.002f;
            Line(b, sill + new Vector2(-w * 0.5f, 0f), sill + new Vector2(-w * 0.5f, h), zi, Ink);
            Line(b, sill + new Vector2(w * 0.5f, 0f), sill + new Vector2(w * 0.5f, h), zi, Ink);
            Line(b, sill + new Vector2(-w * 0.5f, h), sill + new Vector2(w * 0.5f, h), zi, Ink);
            Line(b, sill + new Vector2(-w * 0.75f, 0f), sill + new Vector2(w * 0.75f, 0f), zi, Ink);
        }

        static void PersonIcon(PartMeshBuilder b, Vector2 feet, float h, float z)
        {
            // Head (an octagon), body, arms, legs: a pictogram walker.
            Vector2 head = feet + new Vector2(0f, h * 0.88f);
            float r = h * 0.11f;
            Vector3 P(Vector2 p) => new Vector3(p.x, p.y, z);
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * Mathf.PI / 4f, a1 = (i + 1) * Mathf.PI / 4f;
                b.Tri(P(head), P(head + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r), P(head + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r), Vector3.back, Vector3.back, Ink);
            }
            Vector2 neck = feet + new Vector2(0f, h * 0.72f), hip = feet + new Vector2(0f, h * 0.36f);
            float w = h * 0.12f;
            Line(b, neck, hip, z, Ink, w);
            Line(b, neck + new Vector2(0f, -h * 0.05f), feet + new Vector2(-h * 0.17f, h * 0.42f), z, Ink, w * 0.7f);
            Line(b, neck + new Vector2(0f, -h * 0.05f), feet + new Vector2(h * 0.17f, h * 0.46f), z, Ink, w * 0.7f);
            Line(b, hip, feet + new Vector2(-h * 0.13f, 0f), z, Ink, w * 0.8f);
            Line(b, hip, feet + new Vector2(h * 0.15f, 0.02f), z, Ink, w * 0.8f);
        }

        static void Check(PartMeshBuilder b, Vector2 c, float s, float z)
        {
            Line(b, c + new Vector2(-s * 0.5f, 0f), c + new Vector2(-s * 0.12f, -s * 0.4f), z - 0.002f, Glow, Stroke * 1.4f);
            Line(b, c + new Vector2(-s * 0.12f, -s * 0.4f), c + new Vector2(s * 0.6f, s * 0.5f), z - 0.002f, Glow, Stroke * 1.4f);
        }

        static void Cross(PartMeshBuilder b, Vector2 c, float s, float z)
        {
            Line(b, c + new Vector2(-s, -s), c + new Vector2(s, s), z, Red, Stroke * 1.5f);
            Line(b, c + new Vector2(-s, s), c + new Vector2(s, -s), z, Red, Stroke * 1.5f);
        }
    }
}
