using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// School_v1 looks of the gameplay objects (chapter 4 P3, ArtBible Chapter4_School_Direction.md). Presentation only:
    /// renderers and one animator per door, never a collider; every gameplay object keeps its name (frames, panels and
    /// bands are found by name at run time and flashed through <c>_BaseColor</c>).
    /// <list type="bullet">
    /// <item>Doors: Fixed = varnished wood casing, Reconfigurable = red gloss paint; two panelled leaves with a lever
    /// handle fill the opening while the door is closed and slide into the wall while it is passable
    /// (<see cref="SchoolDoorLeaves"/>).</item>
    /// <item>Fold panels: a sheet of cream paper with a red crease; cut lines: chalk-dark dashes.</item>
    /// <item>Rotating room: the safety band is floor-marking yellow, its lines ochre.</item>
    /// <item>Nameplates: white enamel plate with a red head band; signs: white plates, 安全出口 = green light box.</item>
    /// <item>Boxes: wooden crates with edge battens. Light beam: warm sunlight.</item>
    /// </list>
    /// </summary>
    public static class SchoolObjects
    {
        const string Prefix = SchoolLevelStyle.MaterialPrefix + "Obj_";
        public const string LeavesPrefix = "SchoolDoor_";
        public const string LabelsFolder = "Tools/Blender/school/labels";
        public const float LeafThickness = 0.045f, SwingSeconds = 0.4f;

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        static Material Lit(string name, string hex, float smoothness = 0.2f)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", Hex(hex));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Unlit(string name, Color c) => GreyboxLevelStyle.GetOrCreateUnlitMaterial(Prefix + name, c);

        public static string Apply(LevelBuildContext ctx)
        {
            Material wood = Lit("DoorWood", "#9C6B43", 0.3f), woodDark = Lit("DoorCasing", "#7A4F2E", 0.3f);
            Material red = Lit("RedPaint", "#C4352B", 0.45f), redLeaf = Lit("RedLeaf", "#B93229", 0.45f);
            Material metal = Lit("Handle", "#B9BDC0", 0.6f);
            Material paper = Lit("FoldPaper", "#F2EAD3", 0.05f), crease = Lit("FoldCrease", "#C4352B", 0.1f);
            Material cutPanel = Lit("CutPanel", "#E4E1D9", 0.05f), chalk = Lit("CutLine", "#2F3B46", 0.05f), concrete = Lit("CutEdge", "#B9B5AB", 0.05f);
            Material band = Lit("Band", "#DDD9CF", 0.05f), bandLine = Lit("BandLine", "#A9A59B", 0.05f);

            Material plywood = Lit("Plywood", "#C8A66F", 0.1f), plant = Lit("Plant", "#5E8F56", 0.05f);
            Material hoarding = Lit("Hoarding", "#5F8FB0", 0.1f), steel = Lit("Steel", "#6F8F84", 0.3f);
            RoomGraph initial = RoomGraph.FromLayout(ctx.Level);
            int doors = 0, recoloured = 0;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                if (geometry == null) continue;
                foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name;
                    Material m = null;
                    if (n.StartsWith("DoorFrame_", StringComparison.Ordinal))
                    {
                        DoorLayout d = room.doors.Find(x => n.StartsWith($"DoorFrame_{x.socketId}_", StringComparison.Ordinal));
                        m = d != null && d.IsReconfigurable ? red : woodDark;
                    }
                    else if (n.StartsWith("FoldFrame_", StringComparison.Ordinal)) m = red;
                    else if (n.StartsWith("FoldPanel_", StringComparison.Ordinal)) m = n.Contains("_Crease_") ? crease : paper;
                    else if (n.StartsWith("CutPanel_", StringComparison.Ordinal)) m = n.Contains("_Dash") || n.Contains("_Scissors") ? chalk : cutPanel;     // dashes and scissors
                    else if (n.StartsWith("CutEdge_", StringComparison.Ordinal)) m = concrete;
                    else if (n.StartsWith("OpenFrame_", StringComparison.Ordinal)) m = woodDark;
                    else if (n.StartsWith("BandLine_", StringComparison.Ordinal)) m = bandLine;
                    else if (n.StartsWith("Band_", StringComparison.Ordinal)) m = band;
                    else if (n.StartsWith("AxisDisc_", StringComparison.Ordinal)) m = red;
                    else if (n.StartsWith("Fixture_", StringComparison.Ordinal) && r.enabled)
                    {
                        // blocks without a compiled look (scenery and puzzle fittings): painted, not greybox ivory
                        string id = n.Substring("Fixture_".Length);
                        m = id.StartsWith("plant", StringComparison.OrdinalIgnoreCase) ? plant
                            : id.StartsWith("bench", StringComparison.OrdinalIgnoreCase) || id.StartsWith("shelf", StringComparison.OrdinalIgnoreCase)
                              || id.StartsWith("crates", StringComparison.OrdinalIgnoreCase) || id.StartsWith("Desk", StringComparison.Ordinal) ? plywood
                            : id.StartsWith("Hoarding", StringComparison.Ordinal) ? hoarding : steel;
                    }
                    // skylight / aperture frame bars (gameplay parts, kept): their faces lay exactly in the shell's
                    // reveal planes and flickered; 3 mm proud on every side puts the bar in front
                    if (n.StartsWith("ApertureFrame_", StringComparison.Ordinal)) r.transform.localScale += Vector3.one * 0.006f;
                    if (m == null) continue;
                    r.sharedMaterial = m;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    recoloured++;
                }
                if (sockets == null) continue;
                foreach (DoorLayout door in room.doors)
                {
                    if (door.IsFold || door.IsCut) continue;
                    Transform s = sockets.Find(door.socketId);
                    if (s == null) continue;
                    SeatFrame(geometry, s, room, door);
                    bool open = !initial.IsSealed(door.socketId) && initial.IsTraversable(door.socketId);
                    Leaves(geometry, s, room, door, door.IsReconfigurable ? redLeaf : wood, metal, open);
                    doors++;
                }
                HideCoveredNameplates(geometry, sockets);
                ClearProgressLamps(geometry, sockets, room);
            }

            ctx.Graph.MembraneSealed = Lit("MembraneSealed", "#E4E1D9", 0.05f);   // a cut panel is a marked patch of wall; closed doors hide theirs behind the leaves
            ctx.Graph.MembraneOffline = ctx.Graph.MembraneSealed;
            // open films show the partner room (chapter 1's through-view) under the warm-white film; default renderer
            ThroughViewSetup.Install(ctx, ThroughViewSetup.Material(Prefix + "MembraneView", ThroughViewSetup.School), -1);

            LabCabinets(ctx);
            Crates(ctx);
            Nameplates();
            Signs();
            Beam(ctx);
            return $"{doors} doors with leaves, {recoloured} gameplay parts recoloured, {ctx.Objects.Count} crates";
        }

        // ------------------------------------------------------------------------------------------ doors

        /// <summary>
        /// Door-frame bars against the compiled shell without coplanar faces (they shimmered when the view turned):
        /// the shell lines a door hole with reveal faces exactly on the opening's edge, where the base frame bars'
        /// inner faces are, and two rooms back to back each bring a frame 5 cm proud of the wall, so the two frames
        /// overlapped over 10 cm. Each bar's inner face moves 4 mm into the opening (in front of the reveal); a wall
        /// door's frame stops 1 mm short of the wall's outer face (never inside the neighbour's); a hatch ring sits
        /// 2 mm inside its slab (the shell's floor / ceiling covers it). Renderers only: colliders are not touched.
        /// </summary>
        static void SeatFrame(Transform geometry, Transform s, RoomLayout room, DoorLayout door)
        {
            const float Lip = 0.004f;
            Vector3 n = geometry.InverseTransformDirection(s.forward), up = geometry.InverseTransformDirection(s.up);
            Vector3 centre = geometry.InverseTransformPoint(s.position) + up * (door.height * 0.5f);
            Vector3 across = Vector3.Cross(n, up);
            string prefix = $"DoorFrame_{door.socketId}_";
            foreach (Transform bar in geometry)
            {
                if (!bar.name.StartsWith(prefix, StringComparison.Ordinal) || bar.GetComponent<Renderer>() == null) continue;
                Vector3 c = bar.localPosition, size = bar.localScale;
                foreach ((Vector3 axis, float half) in new[] { (up, door.height * 0.5f), (across, door.width * 0.5f) })
                {
                    float d = Vector3.Dot(c - centre, axis);
                    if (Mathf.Abs(d) < half - 0.01f) continue;         // the bar spans the opening on this axis
                    size += Abs(axis) * Lip;
                    c -= axis * (Mathf.Sign(d) * Lip * 0.5f);
                }
                if (door.IsHatch) size -= Abs(n) * 0.004f;
                else
                {
                    const float Trim = 0.051f;                          // 5 cm proud outside -> 1 mm inside the wall
                    size -= Abs(n) * Trim;
                    c -= n * (Trim * 0.5f);
                }
                bar.localPosition = c;
                bar.localScale = size;
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static void Leaves(Transform geometry, Transform s, RoomLayout room, DoorLayout door, Material leaf, Material metal, bool open)
        {
            Vector3 f = geometry.InverseTransformDirection(s.forward), u = geometry.InverseTransformDirection(s.up);
            var root = new GameObject($"{LeavesPrefix}{door.socketId}");
            root.transform.SetParent(geometry, false);
            root.transform.localPosition = geometry.InverseTransformPoint(s.position);
            root.transform.localRotation = Quaternion.LookRotation(f, u);
            float t = room.wallThickness, half = door.width * 0.5f;
            float z = -t * 0.5f + 0.012f + LeafThickness * 0.5f;      // 12 mm behind the room-side wall face
            var leaves = new List<Transform>();
            var slides = new List<Vector3>();
            foreach (int side in new[] { -1, 1 })
            {
                var go = new GameObject(side < 0 ? "LeafL" : "LeafR");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(side * half, 0f, z);
                go.AddComponent<MeshFilter>().sharedMesh = LeafMesh(-side, half - 0.003f, door.height, !door.IsHatch);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { leaf, metal };
                mr.shadowCastingMode = ShadowCastingMode.Off;
                leaves.Add(go.transform);
                slides.Add(new Vector3(side * (half + 0.02f), 0f, 0f));      // into the wall beside the opening
            }
            var anim = root.AddComponent<SchoolDoorLeaves>();
            anim.socketId = door.socketId;
            anim.leaves = leaves.ToArray();
            anim.slide = slides.ToArray();
            anim.seconds = SwingSeconds;
            anim.SetOpen(open ? 1f : 0f);
        }

        static readonly Dictionary<string, Mesh> s_Leaves = new Dictionary<string, Mesh>();

        /// <summary>One leaf in hinge space: x from the hinge toward the opening centre (dir = ±1), y up from the
        /// threshold, z out of the room. A slab with proud stiles and rails (two sunk panels, a kick rail) on both
        /// faces; submesh 1 = back plate and lever handle on the room side.</summary>
        static Mesh LeafMesh(int dir, float w, float h, bool handle)
        {
            string key = $"{dir}_{w:F3}_{h:F3}_{handle}";
            if (s_Leaves.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var b = new Boxes(2);
            float ht = LeafThickness * 0.5f, sunk = ht - 0.008f;
            void X(int sub, float x0, float x1, float y0, float y1, float zLo, float zHi)
            {
                float a = dir * x0, c = dir * x1;
                b.Add(sub, new Vector3(Mathf.Min(a, c), y0, zLo), new Vector3(Mathf.Max(a, c), y1, zHi));
            }
            const float stile = 0.11f, top = 0.13f, kick = 0.22f, mid = 0.12f;
            float midY = Mathf.Min(1.0f, h * 0.45f);
            X(0, stile, w - stile, kick, h - top, -sunk, sunk);                 // sunk panels
            X(0, 0f, stile, 0f, h, -ht, ht);
            X(0, w - stile, w, 0f, h, -ht, ht);
            X(0, stile, w - stile, 0f, kick, -ht, ht);
            X(0, stile, w - stile, h - top, h, -ht, ht);
            X(0, stile, w - stile, midY, midY + mid, -ht, ht);
            if (handle)
            {
                float hx = w - stile * 0.5f, hy = midY + mid * 0.5f;
                X(1, hx - 0.02f, hx + 0.02f, hy - 0.08f, hy + 0.08f, -ht - 0.004f, -ht);
                X(1, hx - 0.008f, hx + 0.008f, hy - 0.008f, hy + 0.008f, -ht - 0.03f, -ht - 0.004f);
                X(1, hx - 0.11f, hx + 0.01f, hy - 0.009f, hy + 0.009f, -ht - 0.03f, -ht - 0.014f);
            }
            Mesh mesh = b.Build($"School_Leaf_{key}", insideOut: false);
            s_Leaves[key] = mesh;
            return mesh;
        }

        /// <summary>Axis-aligned boxes with flat normals, per submesh.</summary>
        sealed class Boxes
        {
            readonly List<Vector3> m_V = new List<Vector3>(), m_N = new List<Vector3>();
            readonly List<int>[] m_T;
            public Boxes(int submeshes) { m_T = Enumerable.Range(0, submeshes).Select(_ => new List<int>()).ToArray(); }

            public void Add(int sub, Vector3 lo, Vector3 hi)
            {
                for (int axis = 0; axis < 3; axis++)
                    foreach (int sign in new[] { -1, 1 })
                    {
                        int a = (axis + 1) % 3, c = (axis + 2) % 3;
                        Vector3 n = Vector3.zero;
                        n[axis] = sign;
                        Vector3 P(float ta, float tc)
                        {
                            Vector3 p = Vector3.zero;
                            p[axis] = sign > 0 ? hi[axis] : lo[axis];
                            p[a] = ta > 0f ? hi[a] : lo[a];
                            p[c] = tc > 0f ? hi[c] : lo[c];
                            return p;
                        }
                        int s = m_V.Count;
                        m_V.AddRange(new[] { P(0, 0), P(1, 0), P(1, 1), P(0, 1) });
                        for (int k = 0; k < 4; k++) m_N.Add(n);
                        // A Unity triangle (a, b, c) faces the side Cross(b - a, c - a) points to. This test was the wrong
                        // way round: every leaf was inside out (its inner faces showed, and the inside of the bottom
                        // face lay in the threshold plane and fought the floor whenever the view turned).
                        bool front = Vector3.Dot(Vector3.Cross(m_V[s + 1] - m_V[s], m_V[s + 2] - m_V[s]), n) > 0f;
                        m_T[sub].AddRange(front ? new[] { s, s + 1, s + 2, s, s + 2, s + 3 } : new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                    }
            }

            public Mesh Build(string name, bool insideOut)
            {
                var mesh = new Mesh { name = name, subMeshCount = m_T.Length };
                mesh.SetVertices(m_V);
                mesh.SetNormals(insideOut ? m_N.Select(n => -n).ToList() : m_N);
                for (int i = 0; i < m_T.Length; i++)
                {
                    List<int> t = m_T[i];
                    if (insideOut) for (int k = 0; k + 2 < t.Count; k += 3) (t[k + 1], t[k + 2]) = (t[k + 2], t[k + 1]);
                    mesh.SetTriangles(t, i);
                }
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // ------------------------------------------------------------------------------------------ labels

        /// <summary>A nameplate with a furniture block standing right in front of it (503's fold panel behind the display
        /// board) can never be read: it is not drawn.</summary>
        static void HideCoveredNameplates(Transform geometry, Transform sockets)
        {
            if (sockets == null) return;
            List<Bounds> blocks = geometry.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.StartsWith("Fixture_", StringComparison.Ordinal)).Select(r => r.bounds).ToList();
            if (blocks.Count == 0) return;
            foreach (DoorNameplate plate in sockets.GetComponentsInChildren<DoorNameplate>(true))
            {
                Transform socket = plate.transform.parent;
                Vector3 centre = plate.transform.TransformPoint(new Vector3(0f, GreyboxRoomBuilder.NameplateHeight * 0.5f, 0f));
                var ray = new Ray(centre, -socket.forward);
                if (blocks.Any(b => b.IntersectRay(ray, out float d) && d < 1.2f))
                    foreach (Renderer r in plate.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
        }

        /// <summary>A nameplate over a door that a zone progress lamp row also hangs over is raised clear of the row
        /// (the lobby's exit door): DoorLabelLayout does not know the lamps.</summary>
        static void ClearProgressLamps(Transform geometry, Transform sockets, RoomLayout room)
        {
            List<Bounds> lamps = geometry.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.StartsWith("ProgressLamp_", StringComparison.Ordinal) && r.name.EndsWith("_Plate", StringComparison.Ordinal))
                .Select(r => r.bounds).ToList();
            if (lamps.Count == 0) return;
            float w = GreyboxRoomBuilder.NameplateWidth, h = GreyboxRoomBuilder.NameplateHeight;
            foreach (DoorNameplate plate in sockets.GetComponentsInChildren<DoorNameplate>(true))
            {
                Transform t = plate.transform;
                foreach (Bounds lamp in lamps)
                {
                    var box = new Bounds(t.TransformPoint(new Vector3(0f, h * 0.5f, 0f)), Vector3.zero);
                    box.Encapsulate(t.TransformPoint(new Vector3(-w * 0.5f, 0f, -0.1f)));
                    box.Encapsulate(t.TransformPoint(new Vector3(w * 0.5f, h, 0.1f)));
                    if (!box.Intersects(lamp)) continue;
                    float lift = Vector3.Dot(lamp.max - box.min, t.up) + 0.12f;
                    float top = Vector3.Dot(box.max - t.root.position, Vector3.up) + lift;
                    if (lift > 0f && top < room.size.y - 0.1f) t.localPosition += Vector3.up * lift;
                }
            }
        }

        /// <summary>White enamel plates with a red head band and dark lettering (before NameplateDecor, which skips
        /// plates that already have a board).</summary>
        static void Nameplates()
        {
            Material board = Unlit("Plate", Hex("#F3F0E6")), head = Unlit("PlateHead", Hex("#C4352B"));
            Color ink = NullSpace.Core.NullSpacePalette.Navy;
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (DoorNameplate plate in UnityEngine.Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform name = plate.transform.Find(GreyboxRoomBuilder.NameplateNameLine);
                Transform link = plate.transform.Find(GreyboxRoomBuilder.NameplateLinkLine);
                if (name == null || link == null || !name.gameObject.activeSelf || plate.transform.Find(NameplateDecor.StylePlateName) != null) continue;
                name.GetComponent<TextMesh>().color = ink;
                link.GetComponent<TextMesh>().color = ink;
                float centre = (name.localPosition.y + link.localPosition.y) * 0.5f + 0.02f;
                float w = GreyboxRoomBuilder.NameplateWidth, h = GreyboxRoomBuilder.NameplateHeight;
                // The display case covers half of the 401 east plate at eye height. Keep the live link over the lintel.
                if (plate.transform.parent.name == "Socket_401_e")
                {
                    var t = plate.transform;
                    t.localScale = Vector3.one * 0.84f;
                    t.localPosition = new Vector3(0f, 2.93f - centre * t.localScale.y, t.localPosition.z);
                }
                bool on = name.GetComponent<Renderer>().enabled;
                var backing = Part(plate.transform, NameplateDecor.StylePlateName, new Vector3(0f, centre, 0.012f), new Vector3(w, h, 0.01f), cube, board);
                backing.enabled=on;
                bool crafted=Environment.GetEnvironmentVariable("NULLSPACE_CH4_BOARDS_OFF") != "1" &&
                    ChapterBoardSurface.Fit(backing.transform, "SM_NSW_C4_EnamelWayfinding", (source,i) =>
                    {
                        string n=source!=null?source.name:"";
                        return n.Contains("ForestHeader") ? head : n.Contains("Iron") ? Unlit("PlateFastener",Hex("#61584E")) : board;
                    });
                if(!crafted)
                    Part(plate.transform, "BoardHead", new Vector3(0f, centre + h * 0.5f - 0.035f, 0.0105f), new Vector3(w, 0.07f, 0.011f), cube, head).enabled = on;
            }
        }

        /// <summary>Level signs: a white enamel plate behind the lettering; 安全出口 = a green light box, white letters.</summary>
        static void Signs()
        {
            Material plate = Unlit("SignPlate", Hex("#F3F0E6")), exit = Unlit("ExitBox", new Color(0.10f, 0.72f, 0.36f) * 1.25f);
            Material exitCase = Lit("ExitCase", "#D9DDDA", 0.3f);
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            GameObject root = GameObject.Find(GreyboxLevelStyle.SignsRootName);
            if (root == null) return;
            foreach (TextMesh text in root.GetComponentsInChildren<TextMesh>(true))
            {
                string[] lines = text.text.Split('\n');
                float letter = text.characterSize * 6.4f;
                float width = lines.Max(l => l.Sum(ch => ch > 0x2E7F ? 1.0f : ch == ' ' ? 0.3f : 0.56f)) * letter + letter * 1.2f;
                float height = lines.Length * letter * 1.22f + letter * 0.9f;
                if (text.text.Contains("安全出口"))
                {
                    text.color = Color.white;
                    Part(text.transform, "Board", new Vector3(0f, 0f, 0.012f), new Vector3(width, height, 0.008f), cube, exit);
                    Part(text.transform, "Case", new Vector3(0f, 0f, 0.045f), new Vector3(width + 0.04f, height + 0.04f, 0.05f), cube, exitCase);
                }
                else
                {
                    text.color = Hex("#27313C");
                    Part(text.transform, "Board", new Vector3(0f, 0f, 0.012f), new Vector3(width, height, 0.008f), cube, plate);
                }
            }
        }

        // ------------------------------------------------------------------------------------------ objects

        // Unit-space meshes replace only the renderers. The two physics blocks and the push lane keep their bounds.
        static void LabCabinets(LevelBuildContext ctx)
        {
            if (!ctx.Rooms.TryGetValue("Room_401", out Transform room)) return;
            var b = new Boxes(4);
            void Panel(int m, float x, float y, float z, float w, float h, float d)
            {
                Vector3 c = new Vector3(x, y, z), half = new Vector3(w, h, d) * 0.5f;
                b.Add(m, c - half, c + half);
            }
            Panel(0, 0, 0, 0, .99f, 1f, .92f);
            // Six enamel doors on each long face. Recessed plinth, inset vents, card holders and paired pulls.
            foreach (int side in new[] { -1, 1 })
            {
                Panel(1, 0, .487f, side * .478f, 1f, .026f, .038f);
                for (int i = 0; i < 6; i++)
                {
                    float x = (i - 2.5f) * .165f;
                    Panel(1, x, .01f, side * .472f, .161f, .915f, .024f);
                    for (int j = 0; j < 4; j++)
                        Panel(0, x, .375f - j * .014f, side * .486f, .089f, .006f, .004f);
                    Panel(2, x, .23f, side * .488f, .062f, .041f, .008f);
                    Panel(3, x, .23f, side * .494f, .054f, .03f, .004f);
                    Panel(2, x + (i % 2 == 0 ? .064f : -.064f), -.02f, side * .492f, .008f, .086f, .016f);
                }
                // Ribbed end panels are visible straight down the lane.
                Panel(1, side * .497f, .01f, 0, .004f, .95f, .93f);
                foreach (float z in new[] { -.33f, .33f })
                    Panel(0, side * .4995f, .01f, z, .001f, .88f, .014f);
            }
            Mesh mesh = b.Build("School_LabCabinet", false);
            Material[] finishes = { Lit("LockerFrame", "#374F4B", .28f), Lit("LockerEnamel", "#83A69A", .45f),
                Lit("LockerPull", "#C4A270", .6f), Lit("LockerCard", "#E4DFC7", .09f) };
            foreach (string id in new[] { "Fixture_Cabinet_401_N", "Fixture_Cabinet_401_S" })
            {
                Transform block = room.Find($"{GreyboxRoomBuilder.GeometryName}/{id}");
                if (block == null || !block.TryGetComponent(out MeshFilter filter)) continue;
                filter.sharedMesh = mesh;
                block.GetComponent<Renderer>().sharedMaterials = finishes;
            }
        }

        static void LabParcel(GameObject go, Material kraft)
        {
            // One renderer instead of a body and twelve separate wooden battens.
            var b = new Boxes(4);
            b.Add(0, Vector3.one * -.495f, Vector3.one * .495f);
            b.Add(1, new Vector3(-.497f, -.497f, -.055f), new Vector3(.497f, .497f, .055f));
            b.Add(3, new Vector3(-.498f, .497f, -.002f), new Vector3(.498f, .498f, .002f));
            foreach (int side in new[] { -1, 1 })
            {
                void Mark(int m, float x, float y, float w, float h, float depth)
                {
                    Vector3 c = new Vector3(side * depth, y, side * x);
                    Vector3 half = new Vector3(.0008f, h, w) * .5f;
                    b.Add(m, c - half, c + half);
                }
                Mark(2, .273f, .235f, .29f, .192f, .496f);
                Mark(3, .273f, .285f, .234f, .023f, .497f);
                Mark(3, .242f, .24f, .172f, .009f, .497f);
                for (int i = 0; i < 14; i++)
                    Mark(3, .164f + .016f * i, .187f, i % 3 == 0 ? .009f : .004f, .04f, .497f);
                Mark(3, -.276f, -.318f, .21f, .015f, .496f);
                foreach (float x in new[] { -.32f, -.232f })
                {
                    Mark(3, x, -.25f, .016f, .094f, .496f);
                    for (int j = 0; j < 5; j++) Mark(3, x, -.198f + j * .008f, .064f - .012f * j, .008f, .496f);
                }
            }
            go.GetComponent<MeshFilter>().sharedMesh = b.Build("School_LabParcel", false);
            go.GetComponent<Renderer>().sharedMaterials = new[] { kraft, Lit("ParcelTape", "#E8BE7C", .55f),
                Lit("ParcelLabel", "#F0E9D3", .1f), Lit("ParcelInk", "#44372D", .08f) };
        }

        static void Crates(LevelBuildContext ctx)
        {
            Material body = Lit("Crate", "#C89A5E", 0.15f), batten = Lit("CrateBatten", "#A8773F", 0.15f);
            var finishes = new[] { body, batten, Lit("CrateIron", "#465051", .58f), Lit("CrateRivet", "#C0AA78", .65f) };
            var models = new Dictionary<float, Mesh>();
            foreach (var (layout, go) in ctx.Objects)
            {
                if (layout.id == "Box_B401") { LabParcel(go, body); continue; }
                float size = go.transform.lossyScale.x;
                if (!models.TryGetValue(size, out Mesh model)) models.Add(size, model = ShippingBox(size));
                go.GetComponent<MeshFilter>().sharedMesh = model;
                go.GetComponent<Renderer>().sharedMaterials = finishes;
            }
        }

        // Four draws per case, shared by size. Inset slats and edge hardware stay inside
        // the old battens' envelope. Nothing is attached to the moving physics body.
        static Mesh ShippingBox(float size)
        {
            var b = new Boxes(4);
            float trim = .072f / size, edge = .5f - trim;
            b.Add(1, Vector3.one * -.48f, Vector3.one * .48f);
            for (int axis = 0; axis < 3; ++axis)
            foreach (int sign in new[] { -1, 1 })
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                void Slab(int sub, float x, float y, float depth, float w, float h, float thick)
                {
                    Vector3 p = Vector3.zero, d = Vector3.zero;
                    p[u] = x; p[v] = y; p[axis] = sign * depth;
                    d[u] = w; d[v] = h; d[axis] = thick;
                    b.Add(sub, p - d * .5f, p + d * .5f);
                }
                for (int i = -2; i <= 2; i++)
                    Slab(0, i * edge * .4f, 0, .483f, edge * .4f - .005f, 2 * edge, .021f);
                foreach (int k in new[] { -1, 1 })
                {
                    Slab(1, k * (.5f - trim / 2), 0, .49f, trim, .999f, .02f);
                    Slab(1, 0, k * (.5f - trim / 2), .49f, edge * 2, trim, .02f);
                    foreach (int j in new[] { -1, 1 })
                    {
                        float x = k * (.5f - trim / 2), y = j * (.5f - trim / 2);
                        Slab(2, k * .42f, y, .5f, .16f, trim, .005f);
                        Slab(2, x, j * (edge - .05f), .5f, trim, .1f, .005f);
                        Slab(3, k * .371f, y, .503f, .012f, .012f, .004f);
                        Slab(3, x, j * (edge - .07f), .503f, .012f, .012f, .004f);
                    }
                }
                if (axis == 1) continue;
                // Recessed pulls, upright on both pairs of sides.
                void Pull(int m, float x, float y, float z, float w, float h) =>
                    Slab(m, axis == 0 ? y : x, axis == 0 ? x : y, z, axis == 0 ? h : w, axis == 0 ? w : h, .004f);
                Pull(2, 0, .223f, .495f, .25f, .079f);
                Pull(3, 0, .24f, .499f, .19f, .016f);
                foreach (int k in new[] { -1, 1 }) Pull(3, k * .09f, .222f, .499f, .01f, .022f);
            }
            return b.Build("School_ShippingBox", false);
        }

        static void Beam(LevelBuildContext ctx)
        {
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            foreach (LightBeamSystem system in UnityEngine.Object.FindObjectsByType<LightBeamSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (system.gameObject.scene != scene) continue;
                Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "LightBeam", "NullSpace/SHD_LightBeam");
                m.SetColor("_BaseColor", new Color(1f, 0.90f, 0.62f, 0.26f));
                EditorUtility.SetDirty(m);
                var so = new SerializedObject(system);
                so.FindProperty("beamMaterial").objectReferenceValue = m;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static Renderer Part(Transform parent, string name, Vector3 position, Vector3 scale, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        // ------------------------------------------------------------------------------------------ label audit

        /// <summary>
        /// On the generated scene (after DoorLabelLayout): writes every label's world box to
        /// <c>Tools/Blender/school/labels/&lt;level&gt;.json</c> (the room compiler keeps slogans, plaques and boards clear
        /// of them) and logs labels that overlap each other.
        /// </summary>
        public static int ExportLabels(LevelLayout level)
        {
            var groups = new Dictionary<Transform, Bounds>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                Transform key = LabelRoot(r.transform);
                if (key == null) continue;
                if (groups.TryGetValue(key, out Bounds b)) { b.Encapsulate(r.bounds); groups[key] = b; }
                else groups[key] = r.bounds;
            }
            var rows = new List<(string room, string name, Bounds b)>();
            foreach (var pair in groups)
            {
                RoomShell shell = pair.Key.GetComponentInParent<RoomShell>();
                string room = shell != null ? shell.RoomId : RoomAt(level, pair.Value.center);
                string name = pair.Key.name == GreyboxRoomBuilder.NameplateName || pair.Key.name == GreyboxRoomBuilder.GateSignName
                    ? $"{pair.Key.parent.name}/{pair.Key.name}" : pair.Key.name;
                rows.Add((room ?? "", name, pair.Value));
            }
            // Position breaks ties between same-named labels (three "安全出口" signs in G1), so a regenerate does not
            // reorder them and leave a noise diff in the labels file.
            rows = rows.OrderBy(x => x.room, StringComparer.Ordinal).ThenBy(x => x.name, StringComparer.Ordinal)
                .ThenBy(x => x.b.min.x).ThenBy(x => x.b.min.y).ThenBy(x => x.b.min.z).ToList();
            var sb = new StringBuilder("{\"labels\": [\n");
            string F(float v) => v.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < rows.Count; i++)
            {
                Bounds b = rows[i].b;
                sb.Append($"  {{\"room\": \"{rows[i].room}\", \"name\": \"{rows[i].name.Replace("\"", "'").Replace("\n", " ")}\", " +
                          $"\"min\": [{F(b.min.x)}, {F(b.min.y)}, {F(b.min.z)}], \"max\": [{F(b.max.x)}, {F(b.max.y)}, {F(b.max.z)}]}}{(i + 1 < rows.Count ? "," : "")}\n");
            }
            sb.Append("]}\n");
            Directory.CreateDirectory(LabelsFolder);
            File.WriteAllText($"{LabelsFolder}/{level.levelId}.json", sb.ToString());
            int overlaps = 0;
            for (int i = 0; i < rows.Count; i++)
                for (int k = i + 1; k < rows.Count; k++)
                {
                    if (rows[i].room != rows[k].room) continue;
                    Bounds a = rows[i].b, c = rows[k].b;
                    a.Expand(-0.02f);
                    c.Expand(-0.02f);
                    if (!a.Intersects(c)) continue;
                    overlaps++;
                    Debug.LogWarning($"[SchoolLabels] overlap in {rows[i].room}: {rows[i].name} x {rows[k].name}");
                }
            Debug.Log($"[SchoolLabels] {rows.Count} labels of {level.levelId} written to {LabelsFolder}, {overlaps} overlaps");
            return overlaps;
        }

        static Transform LabelRoot(Transform t)
        {
            Transform found = null;
            for (Transform p = t; p != null; p = p.parent)
            {
                string n = p.name;
                if (n == GreyboxRoomBuilder.NameplateName || n == GreyboxRoomBuilder.GateSignName
                    || n.StartsWith(PowerIndicator.SignPrefix, StringComparison.Ordinal) || n.StartsWith("RoomPlate_", StringComparison.Ordinal)
                    || n.StartsWith("Sign_", StringComparison.Ordinal) || n.StartsWith("ProgressLamp_", StringComparison.Ordinal))
                    found = p;
            }
            return found;
        }

        static string RoomAt(LevelLayout layout, Vector3 p)
        {
            foreach (RoomLayout r in layout.rooms)
            {
                Vector3 lo = r.position - new Vector3(r.size.x * 0.5f + 0.3f, 0.1f, r.size.z * 0.5f + 0.3f);
                Vector3 hi = r.position + new Vector3(r.size.x * 0.5f + 0.3f, r.size.y + 0.1f, r.size.z * 0.5f + 0.3f);
                if (p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z) return r.roomId;
            }
            return null;
        }
    }
}
