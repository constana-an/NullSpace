using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 4 interior dressing (School_v1, 2026-11-19 playtest notes): static set dressing laid over the compiled
    /// rooms at generate time, so no compiled room goes stale (the textures come from
    /// Tools/Blender/school/dressing/gen_dressing_textures.py, outside the room hash).
    /// <list type="bullet">
    /// <item>Use marks: a worn patch on a few desk tops, a rolled exam paper in a desk's book box, a pale walked-in strip
    /// on the podium nosing (501 foreground, a little in 303 / 201 / 301 / 302).</item>
    /// <item>301 (geography): an open atlas on the lectern. 503: the display board's blank sheets become student work.</item>
    /// <item>G3: the hoarding reads as a temporary site screen (corrugated steel, posts, counterweights, notices).</item>
    /// <item>T5: a wash trough with taps, a mirror, wall and floor tiles.</item>
    /// <item>Room_LT: axis colours (<see cref="SchoolAxisMarkings"/>, preview and HUD) and the raked seating painted as a
    /// section on the two side walls.</item>
    /// <item>Light-only glass hatches (#47): steel trim, bolts, green glass edge, anti-slip frit.</item>
    /// </list>
    /// Every object hangs under its room's Geometry (room culling hides it with the room), renderers only, no collider.
    /// </summary>
    public static class SchoolDressing
    {
        public const string RootName = "SchoolDressing";
        public const string TexturesFolder = "Assets/_Project/Art/Textures/SchoolDressing";
        const string Prefix = SchoolLevelStyle.MaterialPrefix + "Dress_";

        /// <summary>Room_LT's painted tiers (= gen_dressing_textures.py LT_HALF etc.).</summary>
        public const float LtHalf = 3.85f;

        /// <summary>Axis colours of the dual-axis room (preview, HUD, bands, discs): X blue, Z amber; Y neutral.</summary>
        public static readonly Color AxisX = new Color(0.25f, 0.56f, 0.92f), AxisZ = new Color(0.98f, 0.60f, 0.12f),
            AxisNeutral = new Color(0.80f, 0.79f, 0.75f);

        /// <summary>The washroom group (the faucet interaction may hang its components on the Tap_* children).</summary>
        public const string PlanarMirrorShader = "NullSpace/SHD_School_Mirror";
        public const string WashroomName = "SchoolWashroom_T5";

        static Mesh s_Cube, s_Cylinder;
        static Mesh Cube => s_Cube != null ? s_Cube : s_Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        static Mesh Cylinder => s_Cylinder != null ? s_Cylinder : s_Cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");

        public static string Apply(LevelBuildContext ctx)
        {
            var notes = new List<string>();
            notes.Add(UseMarks(ctx));
            notes.Add(Atlas(ctx));
            notes.Add(Exhibition(ctx));
            notes.Add(Hoarding(ctx));
            notes.Add(Washroom(ctx));
            notes.Add(LectureTheatre(ctx));
            notes.Add(GlassHatches(ctx));
            notes.Add(SunDust(ctx));
            notes.Add(LobbyWash(ctx));
            notes.Add(Window304Sill(ctx));
            notes.Add(ArchitecturalRichness(ctx));
            return "dressing: " + string.Join("; ", notes.Where(n => !string.IsNullOrEmpty(n)));
        }

        // ------------------------------------------------------------------------------------------ helpers

        static Transform Root(LevelBuildContext ctx, string roomId)
        {
            if (!ctx.Rooms.TryGetValue(roomId, out Transform room)) return null;
            Transform geometry = room.Find(GreyboxRoomBuilder.GeometryName);
            if (geometry == null) return null;
            Transform root = geometry.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName).transform;
                root.SetParent(geometry, false);
            }
            return root;
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static FixtureLayout Fixture(LevelBuildContext ctx, string roomId, string id) =>
            ctx.Level.rooms.FirstOrDefault(r => r.roomId == roomId)?.fixtures.FirstOrDefault(f => f.id == id);

        /// <summary>Facing of a furniture block from its id (&lt;Look&gt;_&lt;room&gt;_&lt;E|W|N|S&gt;&lt;nn&gt;).</summary>
        internal static Vector3 Facing(string id)
        {
            string tail = id.Substring(id.LastIndexOf('_') + 1);
            switch (tail.Length > 0 ? tail[0] : 'W')
            {
                case 'E': return Vector3.right;
                case 'N': return Vector3.forward;
                case 'S': return Vector3.back;
                default: return Vector3.left;
            }
        }

        static Texture2D Tex(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_Dress_{name}.png");
            if (t == null) Debug.LogWarning($"[SchoolDressing] texture TEX_Dress_{name} missing (run Tools/Blender/school/dressing/gen_dressing_textures.py)");
            return t;
        }

        static Material Lit(string name, Color c, float smooth = 0.2f, float metal = 0f, Texture2D tex = null, Vector2? tiling = null)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + name, "Universal Render Pipeline/Lit");
            m.shaderKeywords = Array.Empty<string>();
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Alpha-blended URP Lit decal (wear marks): lit like the surface under it, with its own gloss.</summary>
        static Material LitDecal(string name, Color c, Texture2D tex, float smooth, int queueOffset = 0)
        {
            Material m = Lit(name, c, smooth, 0f, tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_ReceiveShadows", 1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            EditorUtility.SetDirty(m);
            return m;
        }

        enum Blend { Opaque, Cutout, Transparent }

        static Material Unlit(string name, Color c, Texture2D tex = null, Blend blend = Blend.Opaque, Vector2? tiling = null, int queueOffset = 0)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + name, "Universal Render Pipeline/Unlit");
            m.shaderKeywords = Array.Empty<string>();
            m.SetColor("_BaseColor", c);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            m.SetFloat("_Surface", blend == Blend.Transparent ? 1f : 0f);
            m.SetFloat("_AlphaClip", blend == Blend.Cutout ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", 2f);
            if (blend == Blend.Transparent)
            {
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            }
            else
            {
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", (float)BlendMode.Zero);
                m.SetFloat("_ZWrite", 1f);
                if (blend == Blend.Cutout)
                {
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.SetOverrideTag("RenderType", "TransparentCutout");
                    m.renderQueue = (int)RenderQueue.AlphaTest + queueOffset;
                }
                else
                {
                    m.SetOverrideTag("RenderType", "Opaque");
                    m.renderQueue = (int)RenderQueue.Geometry + queueOffset;
                }
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Renderer Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        static Renderer Box(Transform parent, string name, Material mat, Vector3 centre, Vector3 size, Quaternion? rot = null) =>
            Part(parent, name, Cube, mat, centre, rot ?? Quaternion.identity, size);

        /// <summary>A cylinder between two points (local space of parent).</summary>
        static Renderer Rod(Transform parent, string name, Material mat, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = b - a;
            return Part(parent, name, Cylinder, mat, (a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d.normalized),
                new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f));
        }

        /// <summary>A one-sided rectangle facing <paramref name="normal"/>: corners origin + u·[u0,u1] + v·[v0,v1]; texture
        /// coordinates = the corner's (u, v) / <paramref name="texSize"/> (metres per texture repeat), or 0..1 when null.</summary>
        static Renderer Patch(Transform parent, string name, Material mat, Vector3 origin, Vector3 u, Vector3 v, Vector3 normal,
            float u0, float u1, float v0, float v1, Vector2? texSize = null, Rect? uvRect = null)
        {
            var mesh = new Mesh { name = $"Dress_{name}" };
            Vector3[] p = { origin + u * u0 + v * v0, origin + u * u1 + v * v0, origin + u * u1 + v * v1, origin + u * u0 + v * v1 };
            Vector2[] uv;
            if (texSize.HasValue)
                uv = new[] { new Vector2(u0 / texSize.Value.x, v0 / texSize.Value.y), new Vector2(u1 / texSize.Value.x, v0 / texSize.Value.y),
                             new Vector2(u1 / texSize.Value.x, v1 / texSize.Value.y), new Vector2(u0 / texSize.Value.x, v1 / texSize.Value.y) };
            else
            {
                Rect r = uvRect ?? new Rect(0f, 0f, 1f, 1f);
                uv = new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax) };
            }
            mesh.vertices = p;
            mesh.uv = uv;
            mesh.normals = Enumerable.Repeat(normal.normalized, 4).ToArray();
            bool front = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), normal) > 0f;
            mesh.triangles = front ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            return Part(parent, name, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        /// <summary>A centred textured card: width along <paramref name="right"/>, height along <paramref name="up"/>.</summary>
        static Renderer Card(Transform parent, string name, Material mat, Vector3 centre, Vector3 right, Vector3 up, float w, float h,
            Rect? uvRect = null) =>
            Patch(parent, name, mat, centre, right.normalized, up.normalized, Vector3.Cross(up, right).normalized,
                -w * 0.5f, w * 0.5f, -h * 0.5f, h * 0.5f, null, uvRect);

        // ------------------------------------------------------------------------------------------ 1. use marks

        static string UseMarks(LevelBuildContext ctx)
        {
            Texture2D wearTex = Tex("Wear"), stripTex = Tex("PodiumWear"), paperTex = Tex("ExamPaper");
            if (wearTex == null || stripTex == null) return null;
            // lit decals: paler, greyer rubbed wood that catches the ceiling lights (polished), readable from ~3 m
            Material wear = LitDecal("DeskWear", Color.white, wearTex, 0.78f);
            Material podiumWear = LitDecal("PodiumWear", Color.white, stripTex, 0.62f);
            Material paper = Lit("ExamPaper", new Color(0.97f, 0.96f, 0.93f), 0.1f, 0f, paperTex);
            int marks = 0;
            // (room, desk, seat side (+1 / −1 along the desk's right), roll?)
            var desks = new (string room, string id, int seat, bool roll)[]
            {
                ("Room_501", "SchoolDesk_501_W03", -1, true),      // by the aisle on the door side, seen first from the door
                ("Room_501", "SchoolDesk_501_W05", 1, false),
                ("Room_501", "SchoolDesk_501_W08", -1, false),
                ("Room_303", "SchoolDesk_303_W07", 1, true),
                ("Room_201", "SchoolDesk_201_W05", -1, false),
                ("Room_302", "SchoolDesk_302_W11", -1, true),
            };
            foreach (var (roomId, id, seat, roll) in desks)
            {
                FixtureLayout f = Fixture(ctx, roomId, id);
                Transform root = Root(ctx, roomId);
                if (f == null || root == null) continue;
                Vector3 face = Facing(id), side = Vector3.Cross(Vector3.up, face);     // side: the desk's right as seen from the pupil
                float depth = Mathf.Abs(Vector3.Dot(f.size, face));
                float top = f.center.y + f.size.y * 0.5f;
                // sfurniture.desk: front edge at +L/2 along the facing, 0.44 deep; book box open toward the pupil
                Vector3 pupilEdge = f.center + face * (depth * 0.5f - 0.44f);
                Vector3 seatCentre = pupilEdge + side * (seat * 0.3f);
                var g = Group(root, $"UseMarks_{id}");
                Card(g, "Worn", wear, new Vector3(seatCentre.x, top + 0.0008f, seatCentre.z) + face * 0.11f, side, face, 0.46f, 0.24f);
                marks++;
                if (!roll || paperTex == null) continue;
                // a rolled test paper, half out of the book box (bottom board top at 0.590 m, open side 3 cm in)
                Vector3 inner = seatCentre + face * 0.17f, outer = seatCentre - face * 0.11f;
                inner.y = 0.612f;
                outer.y = 0.628f;
                Rod(g, "ExamRoll", paper, inner, outer, 0.021f);
                Rod(g, "ExamRollInner", Lit("ExamPaperIn", new Color(0.78f, 0.77f, 0.73f), 0.05f), outer - (outer - inner).normalized * 0.002f,
                    outer + (outer - inner).normalized * 0.0005f, 0.016f);
            }
            foreach (string roomId in new[] { "Room_501", "Room_303", "Room_301", "Room_302" })
            {
                RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == roomId);
                Transform root = Root(ctx, roomId);
                FixtureLayout f = room?.fixtures.FirstOrDefault(x => x.id.StartsWith("SchoolPodium_", StringComparison.Ordinal));
                if (f == null || root == null) continue;
                Vector3 face = Facing(f.id), side = Vector3.Cross(Vector3.up, face);
                float depth = Mathf.Abs(Vector3.Dot(f.size, face)), length = Mathf.Abs(Vector3.Dot(f.size, side));
                float top = f.center.y + f.size.y * 0.5f;
                Vector3 edge = f.center + face * (depth * 0.5f);
                var g = Group(root, $"UseMarks_{f.id}");
                // nosing (7 cm, rounded) and the first boards behind it: a pale scuffed band, densest where the lectern is
                Card(g, "WornTread", podiumWear, new Vector3(edge.x, top + 0.0008f, edge.z) - face * 0.15f, side, face, length * 0.98f, 0.30f);
                Card(g, "WornNosing", podiumWear, new Vector3(edge.x, top - 0.012f, edge.z) + face * 0.0012f, Vector3.Cross(face, Vector3.up), Vector3.up,
                    length * 0.98f, 0.026f, new Rect(0f, 0.8f, 1f, 0.2f));
                marks++;
            }
            return $"{marks} use marks";
        }

        // ------------------------------------------------------------------------------------------ 2. 301 atlas

        static string Atlas(LevelBuildContext ctx)
        {
            const string roomId = "Room_301";
            FixtureLayout lectern = ctx.Level.rooms.FirstOrDefault(r => r.roomId == roomId)?.fixtures
                .FirstOrDefault(f => f.id.StartsWith("SchoolLectern_", StringComparison.Ordinal));
            Transform root = Root(ctx, roomId);
            Texture2D pages = Tex("Atlas");
            if (lectern == null || root == null || pages == null) return null;
            Vector3 face = Facing(lectern.id), side = Vector3.Cross(Vector3.up, face);
            // sfurniture.lectern: top 4.5 cm under the block top; chalk box and eraser on the +side half
            float top = lectern.center.y + lectern.size.y * 0.5f - 0.045f;
            var g = Group(root, "Atlas_301");
            Quaternion yaw = Quaternion.AngleAxis(-14f, Vector3.up);
            // read from the class side: the page tops point away from the class, the viewer's right is −side
            Vector3 right = yaw * -side, away = yaw * -face;
            Vector3 c = new Vector3(lectern.center.x, top, lectern.center.z) + side * 0.30f + face * 0.02f;   // chalk box and eraser are on −side
            const float W = 0.44f, H = 0.30f, block = 0.011f;
            Material board = Lit("AtlasBoard", new Color(0.16f, 0.43f, 0.59f), 0.25f);
            Material pageEdge = Lit("AtlasEdge", new Color(0.93f, 0.91f, 0.85f), 0.05f);
            Material pageMat = Lit("AtlasPages", new Color(0.98f, 0.97f, 0.95f), 0.08f, 0f, pages);
            Quaternion rot = Quaternion.LookRotation(away, Vector3.up);
            Box(g, "Cover", board, c + Vector3.up * 0.002f, new Vector3(W + 0.016f, 0.004f, H + 0.012f), rot);
            Box(g, "PageBlock", pageEdge, c + Vector3.up * (0.004f + block * 0.5f), new Vector3(W - 0.004f, block, H - 0.006f), rot);
            // two pages, each lifted toward the gutter a little (a book lying open)
            float y = 0.004f + block + 0.0008f;
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 gutter = c + Vector3.up * (y + 0.006f), outer = c + right * (s * W * 0.5f) + Vector3.up * y;
                Vector3 mid = (gutter + outer) * 0.5f;
                Vector3 across = (outer - gutter).normalized * s;
                Card(g, s < 0 ? "PageLeft" : "PageRight", pageMat, mid, across, away, W * 0.5f, H - 0.008f,
                    s < 0 ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0.5f, 0f, 0.5f, 1f));
            }
            return "atlas in 301";
        }

        // ------------------------------------------------------------------------------------------ 3. 503 exhibition

        static string Exhibition(LevelBuildContext ctx)
        {
            const string roomId = "Room_503";
            Transform root = Root(ctx, roomId);
            FixtureLayout front = Fixture(ctx, roomId, "Board_503_Front"), back = Fixture(ctx, roomId, "Board_503_Return");
            if (root == null || front == null) return null;
            var g = Group(root, "StudentWork_503");
            string[] works = { "Exhibit_Poster", "Exhibit_Essay", "Exhibit_Circuit", "Exhibit_Ginkgo" };
            Material pinRed = Lit("PinRed", new Color(0.80f, 0.18f, 0.16f), 0.5f), pinBlue = Lit("PinBlue", new Color(0.16f, 0.38f, 0.78f), 0.5f);
            int n = 0;
            // compile_school_room.display_boards: posters on both faces, 4 per 3.75 m, 1.6 m tall, centred 0.15 m above the
            // block centre, 3 mm thick on the board face; only the room-side face (+X) is seen
            void Sheets(FixtureLayout f, Vector3 normal, Vector3 along, string[] names)
            {
                float thick = Mathf.Abs(Vector3.Dot(f.size, normal)), length = Mathf.Abs(Vector3.Dot(f.size, along));
                int count = Mathf.Max(1, (int)(length / 0.9f));
                float w = length / count - 0.12f, h = Mathf.Min(1.6f, f.size.y - 0.5f);
                for (int k = 0; k < count && k < names.Length; k++)
                {
                    Texture2D tex = Tex(names[k]);
                    if (tex == null) continue;
                    Vector3 c = f.center + normal * (thick * 0.5f + 0.0025f) + along * (-length * 0.5f + length * (k + 0.5f) / count);
                    c.y = f.center.y + 0.15f;
                    // tilt 0.4° so the sheets do not look machine-flush; dark side of the board keeps the compiled paper
                    Vector3 up = Quaternion.AngleAxis(k % 2 == 0 ? 0.4f : -0.5f, normal) * Vector3.up;
                    Vector3 right = Vector3.Cross(up, normal).normalized * -1f;
                    Card(g, $"Work_{names[k]}", Unlit($"Work_{names[k]}", new Color(0.93f, 0.93f, 0.91f), tex), c, right, up, w, h);
                    foreach (int s in new[] { -1, 1 })
                        Rod(g, $"Pin_{names[k]}_{(s < 0 ? "L" : "R")}", k % 2 == 0 ? pinRed : pinBlue,
                            c + right * (s * (w * 0.5f - 0.05f)) + up * (h * 0.5f - 0.04f) + normal * 0.0005f,
                            c + right * (s * (w * 0.5f - 0.05f)) + up * (h * 0.5f - 0.04f) + normal * 0.011f, 0.007f);
                    n++;
                }
            }
            Vector3 frontN = Vector3.right;            // the board's room side faces the podium (+X)
            Sheets(front, frontN, Vector3.forward, works);
            if (back != null) Sheets(back, Vector3.forward, Vector3.right, new[] { "Exhibit_Sun" });
            return $"{n} student works in 503";
        }

        // ------------------------------------------------------------------------------------------ 4. G3 hoarding

        static string Hoarding(LevelBuildContext ctx)
        {
            const string roomId = "Room_G3", id = "Hoarding_G3";
            FixtureLayout f = Fixture(ctx, roomId, id);
            Transform root = Root(ctx, roomId);
            if (f == null || root == null) return null;
            Transform geometry = root.parent;
            Transform block = geometry.Find($"Fixture_{id}");
            if (block != null && block.TryGetComponent(out Renderer br)) br.enabled = false;   // collider (Collision/) stays
            var g = Group(root, "SiteHoarding_G3");
            Material steel = Lit("HoardingSheet", new Color(0.17f, 0.42f, 0.72f), 0.45f, 0.25f);
            Material seam = Lit("HoardingSeam", new Color(0.12f, 0.33f, 0.58f), 0.4f, 0.3f);
            Material white = Lit("HoardingWhite", new Color(0.90f, 0.91f, 0.90f), 0.35f, 0.1f);
            Material post = Lit("HoardingPost", new Color(0.36f, 0.38f, 0.40f), 0.4f, 0.6f);
            Material concrete = Lit("HoardingWeight", new Color(0.62f, 0.61f, 0.58f), 0.08f);
            Material dark = Unlit("HoardingGap", new Color(0.05f, 0.05f, 0.06f));
            Material rivet = Lit("HoardingRivet", new Color(0.75f, 0.77f, 0.79f), 0.6f, 0.8f);
            Texture2D signTex = Tex("HoardingSign"), bannerTex = Tex("HoardingBanner"), hazardTex = Tex("Hazard");
            float x0 = f.center.x - f.size.x * 0.5f, x1 = f.center.x + f.size.x * 0.5f;
            float z0 = f.center.z - f.size.z * 0.5f, z1 = f.center.z + f.size.z * 0.5f, top = f.size.y;
            const float sheetBottom = 0.22f, sheetTop = 3.36f;
            foreach (int side in new[] { -1, 1 })          // −1: the west face (the way the player comes), +1: the east face
            {
                float face = side < 0 ? x0 : x1;
                Vector3 outN = Vector3.right * side;
                // corrugated sheet: trapezoid ribs every 0.2 m, 22 mm deep into the block
                var mesh = Corrugated(face, side, z0 + 0.01f, z1 - 0.01f, sheetBottom, sheetTop);
                Part(g, $"Sheet_{(side < 0 ? "W" : "E")}", mesh, steel, Vector3.zero, Quaternion.identity, Vector3.one);
                // panel laps every 0.84 m with a rivet line; white cover stiles at the posts
                for (float z = z0 + 0.84f; z < z1 - 0.2f; z += 0.84f)
                {
                    Box(g, "Lap", seam, new Vector3(face + side * 0.004f, (sheetBottom + sheetTop) * 0.5f, z), new Vector3(0.008f, sheetTop - sheetBottom, 0.035f));
                    for (float y = sheetBottom + 0.25f; y < sheetTop; y += 0.75f)
                        Box(g, "Rivet", rivet, new Vector3(face + side * 0.009f, y, z), new Vector3(0.006f, 0.014f, 0.014f));
                }
                // top rail, kick strip (yellow / black), dark gap to the ceiling (the screen stops short of the slab)
                Box(g, "TopRail", white, new Vector3(face + side * 0.012f, sheetTop + 0.03f, f.center.z), new Vector3(0.024f, 0.06f, z1 - z0 - 0.02f));
                Box(g, "Gap", dark, new Vector3(face - side * 0.02f, (sheetTop + 0.06f + top) * 0.5f, f.center.z),
                    new Vector3(0.006f, top - sheetTop - 0.06f, z1 - z0 - 0.004f));
                if (hazardTex != null)
                {
                    Material hazard = Lit("HoardingHazard", Color.white, 0.3f, 0f, hazardTex, new Vector2((z1 - z0) / 0.8f, 1f));
                    Box(g, "Kick", Lit("HoardingKickBack", new Color(0.2f, 0.2f, 0.2f), 0.2f), new Vector3(face + side * 0.006f, sheetBottom * 0.5f, f.center.z),
                        new Vector3(0.012f, sheetBottom, z1 - z0 - 0.02f));
                    Patch(g, "KickStripes", hazard, new Vector3(face + side * 0.0125f, 0f, z0 + 0.01f), Vector3.forward, Vector3.up, outN,
                        0f, z1 - z0 - 0.02f, 0.02f, sheetBottom - 0.01f, new Vector2(0.8f, sheetBottom - 0.03f));
                }
                // posts with base plates and concrete counterweights
                foreach (float z in new[] { z0 + 0.12f, f.center.z, z1 - 0.12f })
                {
                    float px = face + side * (side > 0 ? 0.04f : 0.025f);
                    Vector3 size = side > 0 ? new Vector3(0.08f, sheetTop + 0.06f, 0.08f) : new Vector3(0.05f, sheetTop - sheetBottom, 0.07f);
                    Box(g, side > 0 ? "Post" : "Stile", side > 0 ? post : white, new Vector3(px, side > 0 ? size.y * 0.5f : (sheetTop + sheetBottom) * 0.5f, z), size);
                    Box(g, "Weight", concrete, new Vector3(face + side * 0.13f, 0.09f, z), new Vector3(0.24f, 0.18f, 0.36f));
                    Box(g, "WeightStripe", Lit("HoardingWeightStripe", new Color(0.95f, 0.75f, 0.10f), 0.3f),
                        new Vector3(face + side * 0.13f, 0.16f, z), new Vector3(0.245f, 0.03f, 0.365f));
                }
                if (side > 0)        // the back of the screen: horizontal rails between the posts
                    foreach (float y in new[] { 0.45f, 1.75f, 3.05f })
                        Box(g, "Rail", post, new Vector3(face + 0.025f, y, f.center.z), new Vector3(0.05f, 0.05f, z1 - z0 - 0.06f));
                // notices: the big one on the approach side, a small one behind
                if (signTex != null)
                {
                    Material sign = Unlit("HoardingSign", new Color(0.92f, 0.92f, 0.90f), signTex);
                    float s = side < 0 ? 1f : 0.6f;
                    Vector3 c = new Vector3(face + side * 0.03f, side < 0 ? 1.62f : 1.5f, side < 0 ? f.center.z + 0.55f : f.center.z - 0.6f);
                    Card(g, "Notice", sign, c, Vector3.forward * side, Vector3.up, 0.74f * s, 1.02f * s);
                    Box(g, "NoticeBack", white, c - outN * 0.006f, new Vector3(0.008f, 1.06f * s, 0.78f * s));
                    foreach (int k in new[] { -1, 1 })
                        foreach (int m in new[] { -1, 1 })
                            Box(g, "Tie", Lit("HoardingTie", new Color(0.12f, 0.12f, 0.12f), 0.3f),
                                c + Vector3.forward * (k * 0.34f * s) + Vector3.up * (m * 0.48f * s) + outN * 0.004f, new Vector3(0.006f, 0.03f, 0.008f));
                }
                if (side < 0 && bannerTex != null)
                    Card(g, "Banner", Unlit("HoardingBanner", new Color(0.92f, 0.92f, 0.90f), bannerTex),
                        new Vector3(face - 0.03f, 2.78f, f.center.z - 0.1f), Vector3.back, Vector3.up, 2.4f, 0.3f);
            }
            return "site hoarding in G3";
        }

        /// <summary>Corrugated sheet on the plane x = face (crests on the plane, valleys 22 mm into the block, ribs
        /// every 0.2 m along z), facing −X when side = −1.</summary>
        static Mesh Corrugated(float face, int side, float z0, float z1, float y0, float y1)
        {
            const float period = 0.2f, depth = 0.022f;
            float[] ts = { 0f, 0.3f, 0.5f, 0.8f, 1f };      // crest 0..0.3, slope, valley 0.5..0.8 (flat), slope
            float[] ds = { 0f, 0f, depth, depth, 0f };
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            for (float zs = z0; zs < z1 - 1e-4f; zs += period)
                for (int i = 0; i < 4; i++)
                {
                    float za = Mathf.Min(z1, zs + ts[i] * period), zb = Mathf.Min(z1, zs + ts[i + 1] * period);
                    if (zb - za < 1e-4f) continue;
                    float xa = face - side * ds[i], xb = face - side * ds[i + 1];
                    Vector3 a0 = new Vector3(xa, y0, za), b0 = new Vector3(xb, y0, zb), b1 = new Vector3(xb, y1, zb), a1 = new Vector3(xa, y1, za);
                    Vector3 nn = Vector3.Cross(b0 - a0, Vector3.up).normalized;
                    if (Vector3.Dot(nn, Vector3.right * side) < 0f) nn = -nn;
                    int s = v.Count;
                    v.AddRange(new[] { a0, b0, b1, a1 });
                    n.AddRange(new[] { nn, nn, nn, nn });
                    bool front = Vector3.Dot(Vector3.Cross(b0 - a0, b1 - a0), nn) > 0f;
                    tri.AddRange(front ? new[] { s, s + 1, s + 2, s, s + 2, s + 3 } : new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
            var mesh = new Mesh { name = $"Dress_Corrugated_{(side < 0 ? "W" : "E")}" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------------------------------ 5. T5 washroom

        static string Washroom(LevelBuildContext ctx)
        {
            const string roomId = "Room_T5";
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == roomId);
            Transform root = Root(ctx, roomId);
            if (room == null || root == null) return null;
            var g = Group(root, WashroomName);
            float hx = room.size.x * 0.5f, hz = room.size.z * 0.5f;
            Texture2D wallTex = Tex("WallTiles"), floorTex = Tex("FloorTiles");
            const float tileTop = 1.8f;
            if (wallTex != null)
            {
                Material tiles = Lit("WallTiles", new Color(.86f, .95f, .94f), .42f, 0f, wallTex);
                Material trim = Lit("TileTrim", new Color(.22f, .42f, .43f), .44f);
                var walls = new (string name, Vector3 origin, Vector3 u, Vector3 n, float len)[]
                {
                    ("South", new Vector3(-hx, 0f, -hz + 0.0015f), Vector3.right, Vector3.forward, room.size.x),
                    ("North", new Vector3(hx, 0f, hz - 0.0015f), Vector3.left, Vector3.back, room.size.x),
                    ("East", new Vector3(hx - 0.0015f, 0f, -hz), Vector3.forward, Vector3.left, room.size.z),
                    ("West", new Vector3(-hx + 0.0015f, 0f, hz), Vector3.back, Vector3.right, room.size.z),
                };
                foreach (var (name, origin, u, n, wallLen) in walls)
                {
                    // openings on this wall (doors and windows), with 6 cm for frames
                    var holes = new List<Rect>();
                    WallSide wall = (WallSide)Enum.Parse(typeof(WallSide), name);
                    foreach (DoorLayout d in room.doors.Where(d => d.Side == wall))
                        holes.Add(OpeningRect(d.offset, d.elevation, d.width, d.height, u, wall, wallLen));
                    foreach (WindowLayout w in room.windows.Where(w => w.Side == wall))
                        holes.Add(OpeningRect(w.offset, w.elevation, w.width, w.height, u, wall, wallLen));
                    var pieces = new List<Rect> { new Rect(0f, 0f, wallLen, tileTop) };
                    foreach (Rect hole in holes) pieces = pieces.SelectMany(p => Cut(p, hole)).ToList();
                    int i = 0;
                    foreach (Rect p in pieces.Where(p => p.width > 0.02f && p.height > 0.02f))
                        Patch(g, $"Tiles_{name}_{i++}", tiles, origin, u, Vector3.up, n, p.xMin, p.xMax, p.yMin, p.yMax, new Vector2(0.4f, 0.6f));
                    var caps = new List<Rect> { new Rect(0f, tileTop, wallLen, 0.03f) };
                    foreach (Rect hole in holes) caps = caps.SelectMany(q => Cut(q, hole)).ToList();
                    // the mirror over the trough (south wall, x from −hx + 0.9 to hx − 0.4) sits on the tiles: no cap across it
                    if (name == "South")
                        caps = caps.SelectMany(q => Cut(q, new Rect(0.9f - 0.04f, 0f, wallLen - 1.3f + 0.08f, 3f))).ToList();
                    foreach (Rect q in caps.Where(q => q.width > 0.02f))
                        Box(g, $"TileCap_{name}", trim, origin + u * q.center.x + Vector3.up * (tileTop + 0.012f) + n * 0.006f,
                            Abs(u) * q.width + Vector3.up * 0.024f + Abs(n) * 0.012f);
                }
            }
            if (floorTex != null)
                Patch(g, "FloorTiles", Lit("FloorTiles", Color.white, 0.25f, 0f, floorTex), new Vector3(0f, 0.0015f, 0f), Vector3.right, Vector3.forward, Vector3.up,
                    -hx + 0.01f, hx - 0.01f, -hz + 0.01f, hz - 0.01f, new Vector2(0.6f, 0.6f));

            // wash trough along the south wall: white tiled body, terrazzo rim, a sunk trough, a row of taps on a pipe
            Material body = Lit("TroughBody", new Color(0.93f, 0.94f, 0.93f), 0.5f);
            Material rim = Lit("TroughRim", new Color(.56f, .70f, .68f), .38f);
            Material basin = Lit("TroughBasin", new Color(.70f, .83f, .82f), .48f);
            Material chrome = Lit("Chrome", new Color(0.75f, 0.80f, 0.81f), 0.63f, 0.79f);
            Material drain = Lit("Drain", new Color(0.35f, 0.36f, 0.38f), 0.6f, 0.8f);
            float xa = -hx + 0.75f, xb = hx - 0.25f, zw = -hz, depth = 0.55f, h = 0.8f;
            float cx = (xa + xb) * 0.5f, len = xb - xa;
            var basinRoot = Group(g, "Basin");
            Box(basinRoot, "Front", body, new Vector3(cx, (h - 0.04f) * 0.5f, zw + depth - 0.03f), new Vector3(len, h - 0.04f, 0.06f));
            if (wallTex != null)   // the front is tiled like the walls
                Patch(basinRoot, "FrontTiles", Lit("WallTiles", new Color(.86f, .95f, .94f), .42f, 0f, wallTex), new Vector3(xa, 0f, zw + depth + 0.0008f), Vector3.right,
                    Vector3.up, Vector3.forward, 0f, len, 0f, h - 0.04f, new Vector2(0.4f, 0.6f));
            foreach (int s in new[] { -1, 1 })
                Box(basinRoot, "End", body, new Vector3(cx + s * (len * 0.5f - 0.03f), (h - 0.04f) * 0.5f, zw + depth * 0.5f), new Vector3(0.06f, h - 0.04f, depth));
            Box(basinRoot, "RimFront", rim, new Vector3(cx, h - 0.02f, zw + depth - 0.04f), new Vector3(len + 0.02f, 0.04f, 0.09f));
            Box(basinRoot, "RimBack", rim, new Vector3(cx, h - 0.02f, zw + 0.06f), new Vector3(len + 0.02f, 0.04f, 0.12f));
            foreach (int s in new[] { -1, 1 })
                Box(basinRoot, "RimEnd", rim, new Vector3(cx + s * (len * 0.5f - 0.035f), h - 0.02f, zw + depth * 0.5f), new Vector3(0.09f, 0.04f, depth - 0.2f));
            Box(basinRoot, "Trough", basin, new Vector3(cx, h - 0.2f, zw + depth * 0.5f + 0.005f), new Vector3(len - 0.12f, 0.02f, depth - 0.2f));
            Box(basinRoot, "TroughBack", basin, new Vector3(cx, h - 0.11f, zw + 0.125f), new Vector3(len - 0.12f, 0.17f, 0.01f));
            Box(basinRoot, "TroughFront", basin, new Vector3(cx, h - 0.11f, zw + depth - 0.085f), new Vector3(len - 0.12f, 0.17f, 0.01f));
            Box(basinRoot, "Splash", body, new Vector3(cx, h + 0.12f, zw + 0.0035f), new Vector3(len, 0.24f, 0.005f));
            // The long cylindrical pipe otherwise projects a narrow overexposed stripe
            // across multiple taps as the eye turns. It needs a rougher finish than the flat frame.
            Material brushed = Lit("BrushedPipe", new Color(.58f, .67f, .69f), .39f, .52f);
            // supply pipe along the wall, three taps over the trough
            Rod(g, "Pipe", brushed, new Vector3(xa + 0.05f, 1.02f, zw + 0.045f), new Vector3(xb - 0.05f, 1.02f, zw + 0.045f), 0.013f);
            Rod(g, "PipeDrop", brushed, new Vector3(xb - 0.05f, 1.02f, zw + 0.045f), new Vector3(xb - 0.05f, 1.4f, zw + 0.045f), 0.013f);
            int taps = 0;
            for (int k = 0; k < 3; k++)
            {
                float x = xa + len * (k + 0.5f) / 3f;
                var tap = Group(g, $"Tap_{k + 1}");
                tap.localPosition = new Vector3(x, 1.02f, zw + 0.045f);
                Rod(tap, "Body", brushed, Vector3.zero, new Vector3(0f, 0f, 0.09f), 0.016f);
                Rod(tap, "Spout", brushed, new Vector3(0f, 0f, 0.085f), new Vector3(0f, -0.07f, 0.13f), 0.009f);
                Rod(tap, "Handle", brushed, new Vector3(0f, 0.0f, 0.04f), new Vector3(0f, 0.05f, 0.04f), 0.006f);
                Box(tap, "Lever", brushed, new Vector3(0f, 0.055f, 0.04f), new Vector3(0.07f, 0.008f, 0.012f));
                Rod(g, $"Drain_{k + 1}", drain, new Vector3(x, h - 0.19f, zw + depth * 0.5f), new Vector3(x, h - 0.186f, zw + depth * 0.5f), 0.03f);
                taps++;
            }
            // mirror: a stainless-framed pane over the splashback, plus a small "save water" card
            float my0 = 1.25f, my1 = 2.05f;
            var mirror = Group(g, "Mirror");
            Box(mirror, "Backing", Lit("MirrorPane", new Color(0.50f, 0.58f, 0.60f), 0.46f, 0.55f),
                new Vector3(cx, (my0 + my1) * 0.5f, zw + 0.006f), new Vector3(len - 0.3f, my1 - my0, 0.006f));
            // the pane: a planar reflection (PlanarMirror + SHD_School_Mirror), 0.5 mm proud of the backing
            Material glassMat = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "Mirror", PlanarMirrorShader);
            float mx0 = cx - (len - 0.3f) * 0.5f, mx1 = cx + (len - 0.3f) * 0.5f, mz = zw + 0.0095f, ymid = (my0 + my1) * 0.5f;
            glassMat.SetColor("_Tint", new Color(0.88f, 0.91f, 0.91f));
            glassMat.SetColor("_FallbackColor", new Color(0.62f, 0.66f, 0.68f));
            glassMat.SetFloat("_EdgeDarken", 0.25f);
            glassMat.SetColor("_SheenColor", new Color(1f, 1f, 1f, 0.07f));
            // the sheen band crosses the pane a little right of centre (object space = room space for this patch)
            glassMat.SetVector("_SheenParams", new Vector4(0.9f, 0.10f, -(cx + 0.35f) - 0.9f * ymid, 0.08f));
            EditorUtility.SetDirty(glassMat);
            Renderer paneR = Patch(mirror, "Pane", glassMat, new Vector3(0f, 0f, mz), Vector3.right, Vector3.up, Vector3.forward, mx0, mx1, my0, my1);
            var planar = mirror.gameObject.AddComponent<NullSpace.Rendering.PlanarMirror>();
            planar.Configure(paneR, mirror.InverseTransformDirection(root.TransformDirection(Vector3.forward)),
                mirror.InverseTransformPoint(root.TransformPoint(new Vector3(cx, ymid, mz))));
            foreach (int s in new[] { -1, 1 })
            {
                Box(mirror, "FrameSide", chrome, new Vector3(cx + s * ((len - 0.3f) * 0.5f + 0.018f), (my0 + my1) * 0.5f, zw + 0.009f), new Vector3(0.036f, my1 - my0 + 0.072f, 0.016f));
                Box(mirror, "FrameEdge", chrome, new Vector3(cx, s < 0 ? my0 - 0.018f : my1 + 0.018f, zw + 0.009f), new Vector3(len - 0.3f, 0.036f, 0.016f));
            }
            WashroomTrim(g, cx, zw, len, depth, my0, my1);
            Texture2D waterTex = Tex("WaterSign");
            if (waterTex != null)
                Card(g, "SaveWater", Unlit("WaterSign", new Color(0.92f, 0.92f, 0.90f), waterTex),
                    new Vector3(xa - 0.38f, 1.45f, zw + 0.004f), Vector3.left, Vector3.up, 0.42f, 0.21f);
            return $"washroom in T5 ({taps} taps)";
        }

        // Three shared batches in room space. All brackets and ceramics stay behind the
        // front of the trough. The tap roots, interaction colliders and mirror are independent.
        static void WashroomTrim(Transform parent, float cx, float wall, float len, float depth, float low, float high)
        {
            var enamel = new List<CombineInstance>();
            var edge = new List<CombineInstance>();
            var opal = new List<CombineInstance>();
            void Bar(List<CombineInstance> group, float x, float y, float z, float w, float h, float d)
            {
                group.Add(new CombineInstance { mesh = Cube, transform = Matrix4x4.TRS(
                    new Vector3(cx + x, y, wall + z), Quaternion.identity, new Vector3(w, h, d)) });
            }
            void Bake(string name, List<CombineInstance> items, Material material)
            {
                var mesh = new Mesh { name = "Dress_" + name };
                mesh.CombineMeshes(items.ToArray(), true, true);
                Part(parent, name, mesh, material, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            // Glazed sea-green tile course, with a dark lip under the terrazzo and a toe kick.
            Bar(enamel, 0, .687f, depth + .003f, len, .108f, .003f);
            Bar(edge, 0, .750f, depth + .004f, len, .018f, .004f);
            Bar(enamel, 0, .053f, depth + .003f, len, .095f, .003f);
            Bar(edge, 0, .617f, depth + .003f, len, .014f, .003f);
            for (int i = -1; i <= 1; i++)
            {
                float x = i * len / 3;
                Bar(opal, x, .687f, depth + .006f, .215f, .045f, .002f);
                Bar(enamel, x, .687f, depth + .008f, .15f, .021f, .001f);
                Bar(edge, x, 1.024f, .015f, .076f, .104f, .013f);
                Bar(enamel, x, 1.024f, .026f, .052f, .080f, .012f);
            }
            // Recessed mirror surround, projecting sill and one long porcelain light.
            float width = len - .3f;
            Bar(enamel, 0, low - .065f, .045f, width + .18f, .052f, .08f);
            Bar(edge, 0, low - .106f, .018f, width + .1f, .030f, .024f);
            Bar(enamel, 0, high + .069f, .027f, width + .18f, .064f, .042f);
            Bar(edge, 0, high + .192f, .041f, width * .73f, .107f, .064f);
            Bar(opal, 0, high + .192f, .084f, width * .69f, .072f, .044f);
            foreach (int sign in new[] { -1, 1 })
            {
                Bar(enamel, sign * (width * .5f + .061f), (low + high) * .5f, .018f, .046f, high - low + .074f, .020f);
                Bar(enamel, sign * width * .352f, high + .192f, .088f, .037f, .108f, .061f);
                Bar(edge, sign * width * .27f, high + .12f, .027f, .046f, .047f, .032f);
            }
            Bake("BasinEnamel", enamel, Lit("BasinEnamel", new Color(.18f,.426f,.43f), .42f));
            Bake("BasinRecess", edge, Lit("BasinRecess", new Color(.12f,.21f,.23f), .35f));
            Bake("BasinOpal", opal, Unlit("BasinOpal", new Color(1f,.95f,.79f)));
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>An opening's rectangle in wall coordinates (u from the patch origin along <paramref name="u"/>, v up),
        /// with 6 cm for the frame. Offsets are measured along +X (N/S) or +Z (E/W) from the wall centre.</summary>
        static Rect OpeningRect(float offset, float elevation, float width, float height, Vector3 u, WallSide wall, float len)
        {
            bool alongX = wall == WallSide.North || wall == WallSide.South;
            float sign = alongX ? Mathf.Sign(u.x) : Mathf.Sign(u.z);
            float centre = len * 0.5f + offset * sign;
            const float m = 0.06f;
            return Rect.MinMaxRect(centre - width * 0.5f - m, elevation - m, centre + width * 0.5f + m, elevation + height + m);
        }

        static IEnumerable<Rect> Cut(Rect r, Rect hole)
        {
            if (!r.Overlaps(hole)) { yield return r; yield break; }
            float y0 = Mathf.Max(r.yMin, hole.yMin), y1 = Mathf.Min(r.yMax, hole.yMax);
            if (hole.yMin > r.yMin) yield return Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, hole.yMin);
            if (hole.yMax < r.yMax) yield return Rect.MinMaxRect(r.xMin, hole.yMax, r.xMax, r.yMax);
            if (hole.xMin > r.xMin) yield return Rect.MinMaxRect(r.xMin, y0, hole.xMin, y1);
            if (hole.xMax < r.xMax) yield return Rect.MinMaxRect(hole.xMax, y0, r.xMax, y1);
        }

        // ------------------------------------------------------------------------------------------ 6. lecture theatre

        static readonly Vector3[] FaceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        /// <summary>Room-local axis (0 X, 1 Y, 2 Z) a band strip runs along, from its name (GreyboxRoomSolver
        /// AddDualAxisRotationMarkings: Band_&lt;Face&gt;_&lt;A|B&gt;…, BandLine_&lt;Face&gt;_&lt;A|B&gt;_…; A runs along X on the floor
        /// and ceiling, along Y on the walls; B = face normal × A), or −1.</summary>
        public static int StripAxis(string name)
        {
            int at = name.IndexOf("BandLine_", StringComparison.Ordinal);
            int skip = "BandLine_".Length;
            if (at < 0) { at = name.IndexOf("Band_", StringComparison.Ordinal); skip = "Band_".Length; }
            if (at < 0) return -1;
            string[] parts = name.Substring(at + skip).Split('_');
            if (parts.Length < 2) return -1;
            Vector3 n;
            switch (parts[0])
            {
                case "Ceiling": n = Vector3.up; break;
                case "Floor": n = Vector3.down; break;
                case "East": n = Vector3.right; break;
                case "West": n = Vector3.left; break;
                case "North": n = Vector3.forward; break;
                case "South": n = Vector3.back; break;
                default: return -1;
            }
            Vector3 a = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 dir = parts[1] == "A" ? a : parts[1] == "B" ? Vector3.Cross(n, a) : Vector3.zero;
            if (dir == Vector3.zero) return -1;
            return Mathf.Abs(dir.x) > 0.5f ? 0 : Mathf.Abs(dir.y) > 0.5f ? 1 : 2;
        }

        static string LectureTheatre(LevelBuildContext ctx)
        {
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.IsRotatable && r.rotation.Axes.Count > 1);
            if (room == null || !ctx.Rooms.TryGetValue(room.roomId, out Transform shellRoot)) return null;
            Transform root = Root(ctx, room.roomId);
            Transform geometry = root.parent;
            float half = room.size.x * 0.5f;

            // Leave the safety stripe in its true position. LT-1 hangs below the upper
            // threshold, in the clear space between the rail and the stripe.
            bool lecture = room.roomId == "Room_LT" && ctx.Level.levelId == "Level_C4_School";
            if (lecture)
            {
                Transform plate = shellRoot.Find($"{GreyboxRoomBuilder.DoorSocketsName}/Socket_LT_u/{GreyboxRoomBuilder.NameplateName}");
                if (plate)
                {
                    Vector3 p = plate.localPosition;
                    // From the foot of the rake, the handrail projects over
                    // the first letter. Keep the sign within the header width.
                    p.x = .32f;
                    p.y = half - .63f - plate.parent.localPosition.y;
                    plate.localPosition = p;
                }
            }

            // axis colours: preview + HUD
            if (ctx.RotationPreview != null)
            {
                ctx.RotationPreview.SetAxisColours(AxisX, AxisNeutral, AxisZ);
                ctx.RotationPreview.UseLandingPreviewFor(room.roomId);
                EditorUtility.SetDirty(ctx.RotationPreview);
            }
            Color Fill(Color c, float a) => new Color(c.r, c.g, c.b, a);
            var fills = new[]
            {
                Unlit("BandFillX", Fill(AxisX, 0.12f), null, Blend.Transparent, null, 10),
                Unlit("BandFillY", Fill(AxisNeutral, 0.0f), null, Blend.Transparent, null, 10),
                Unlit("BandFillZ", Fill(AxisZ, 0.12f), null, Blend.Transparent, null, 10),
            };
            var lines = new[]
            {
                Lit("BandLineX", Color.Lerp(AxisX, Color.black, 0.15f), 0.2f),
                Lit("BandLineY", AxisNeutral, 0.1f),
                Lit("BandLineZ", Color.Lerp(AxisZ, Color.black, 0.12f), 0.2f),
            };
            Transform band = geometry.Find(GreyboxRoomBuilder.SafetyBandName);
            var strips = new List<Renderer>();
            var axes = new List<int>();
            var isLine = new List<bool>();
            if (band != null)
                foreach (Renderer r in band.GetComponentsInChildren<Renderer>(true))
                {
                    int axis = StripAxis(r.name);
                    if (axis < 0) continue;
                    strips.Add(r);
                    axes.Add(axis);
                    isLine.Add(r.name.Contains("BandLine_"));
                }
            // discs: hide the base ones, one disc per face in both variants
            foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("AxisDisc_", StringComparison.Ordinal)) r.enabled = false;
            var faceDiscs = new Transform[6];
            var xs = new List<Renderer>();
            var zs = new List<Renderer>();
            var xFaces = new List<int>();
            var zFaces = new List<int>();
            Color mutedX = Color.Lerp(AxisX, new Color(0.56f, 0.56f, 0.54f), 0.45f);
            Color mutedZ = Color.Lerp(AxisZ, new Color(0.56f, 0.55f, 0.52f), 0.45f);
            Material discX = Lit("DiscX", mutedX, 0.22f), discZ = Lit("DiscZ", mutedZ, 0.22f), letter = Lit("DiscLetter", new Color(0.92f, 0.91f, 0.88f), 0.25f);
            Vector3 pivot = room.LocalPivot;
            var blockers = geometry.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name.StartsWith("DoorFrame_", StringComparison.Ordinal) || r.name.StartsWith("ApertureFrame_", StringComparison.Ordinal))
                .Select(r => LocalBounds(geometry, r)).ToList();
            // the shell's lamp sits in the middle of one face: that face gets a wider disc with two small letters beside it
            var lamps = geometry.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name == "Lamp").Select(r => LocalBounds(geometry, r)).ToList();
            for (int fi = 0; fi < 6; fi++)
            {
                Vector3 n = FaceNormals[fi];
                Vector3 centre = pivot + n * half;
                Bounds lampBox = lamps.FirstOrDefault(b => b.SqrDistance(centre) < 0.04f);
                // The compiled theatre has a flush fluorescent fitting on each face.
                // Keep each dial on the paint line but clear of the fitting at both scales.
                if (lecture)
                    centre += (Mathf.Abs(n.y) > .5f ? Vector3.forward : Vector3.up) * .84f - n * .016f;
                bool lampFace = !lecture && lampBox.size != Vector3.zero;
                // letters sit just clear of the lamp, the disc just clear of the letters
                float lampHalf = lampFace ? Vector3.Scale(lampBox.extents, Vector3.one - Abs(n)).magnitude * 0.7072f : 0f;
                float letterX = lampHalf + 0.28f;
                float size = lampFace ? 2f * (letterX + 0.28f) + 0.2f : 1.2f;
                var probe = new Bounds(centre, (Vector3.one - Abs(n)) * (size + 0.1f) + Abs(n) * 0.4f);
                if (blockers.Any(b => b.Intersects(probe))) continue;
                var disc = Group(root, $"AxisMark_{FaceName(n)}");
                disc.localPosition = centre;
                disc.localRotation = Quaternion.LookRotation(n, Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up);
                faceDiscs[fi] = disc;
                foreach (int axis in new[] { 0, 2 })
                {
                    if (!room.rotation.Axes.Contains(axis == 0 ? RotationAxis.X : RotationAxis.Z)) continue;
                    var parts = new List<Renderer>();
                    // disc in the disc root's XY plane, 2 cm proud of the face (−Z is into the room)
                    parts.Add(Part(disc, $"Disc{(axis == 0 ? "X" : "Z")}", Cylinder, axis == 0 ? discX : discZ, new Vector3(0f, 0f, -0.012f),
                        Quaternion.Euler(90f, 0f, 0f), new Vector3(size, 0.012f, size)));
                    parts.Add(Part(disc, "Ring", Cylinder, letter, new Vector3(0f, 0f, -0.0245f), Quaternion.Euler(90f, 0f, 0f),
                        new Vector3(size - 0.16f, 0.0005f, size - 0.16f)));
                    parts.Add(Part(disc, "RingIn", Cylinder, axis == 0 ? discX : discZ, new Vector3(0f, 0f, -0.0252f), Quaternion.Euler(90f, 0f, 0f),
                        new Vector3(size - 0.24f, 0.0005f, size - 0.24f)));
                    const float d = -0.027f;
                    float k = lampFace ? 0.65f : 1f, bar = 0.085f * k;
                    foreach (float ox in lampFace ? new[] { -letterX, letterX } : new[] { 0f })
                    {
                        if (axis == 0)
                        {
                            parts.Add(Box(disc, "LetterX_a", letter, new Vector3(ox, 0f, d), new Vector3(0.62f * k, bar, 0.004f), Quaternion.Euler(0f, 0f, 52f)));
                            parts.Add(Box(disc, "LetterX_b", letter, new Vector3(ox, 0f, d - 0.0005f), new Vector3(0.62f * k, bar, 0.004f), Quaternion.Euler(0f, 0f, -52f)));
                        }
                        else
                        {
                            // the disc root looks out of the room, so a viewer inside sees its +X on the right: the diagonal runs "/"
                            parts.Add(Box(disc, "LetterZ_top", letter, new Vector3(ox, 0.2f * k, d), new Vector3(0.42f * k, bar, 0.004f)));
                            parts.Add(Box(disc, "LetterZ_bottom", letter, new Vector3(ox, -0.2f * k, d), new Vector3(0.42f * k, bar, 0.004f)));
                            parts.Add(Box(disc, "LetterZ_diag", letter, new Vector3(ox, 0f, d - 0.0005f), new Vector3(0.52f * k, bar, 0.004f), Quaternion.Euler(0f, 0f, 48f)));
                        }
                    }
                    foreach (Renderer p in parts)
                    {
                        (axis == 0 ? xs : zs).Add(p);
                        (axis == 0 ? xFaces : zFaces).Add(fi);
                    }
                }
            }
            if (!shellRoot.TryGetComponent(out SchoolAxisMarkings markings)) markings = shellRoot.gameObject.AddComponent<SchoolAxisMarkings>();
            int mask = room.rotation.Axes.Aggregate(0, (m, a) => m | (1 << (int)a));
            markings.Configure(strips.ToArray(), axes.ToArray(), isLine.ToArray(), fills, lines, faceDiscs,
                xs.ToArray(), xFaces.ToArray(), zs.ToArray(), zFaces.ToArray(), mask);
            markings.Refresh();

            // raked seating, painted as a section on the two walls the rows run between (under the band paint)
            int tiers = 0;
            foreach (int s in new[] { 1, -1 })
            {
                Texture2D tex = Tex(s > 0 ? "LtTiers_N" : "LtTiers_S");
                if (tex == null) continue;
                Material m = Unlit(s > 0 ? "LtTiersN" : "LtTiersS", new Color(0.9f, 0.9f, 0.88f), tex, Blend.Cutout);
                float z = s * (half - 0.0012f);
                Patch(root, s > 0 ? "Tiers_North" : "Tiers_South", m, new Vector3(-half, 0f, z), Vector3.right, Vector3.up, Vector3.back * s,
                    0f, 2f * half, 0f, 2f * half, new Vector2(2f * half, 2f * half));
                tiers++;
            }
            return $"lecture theatre {room.roomId}: {strips.Count} band strips, {faceDiscs.Count(d => d != null)} face discs, {tiers} tier walls";
        }


        // ------------------------------------------------------------------------------------------ sun dust, wash & architectural richness

        static string SunDust(LevelBuildContext ctx)
        {
            if (Shader.Find("NullSpace/SHD_Boullee_SunDust") == null) return null;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "SunDust", "NullSpace/SHD_Boullee_SunDust");
            mat.SetColor("_Colour", new Color(1.0f, 0.91f, 0.72f, 1f));
            mat.SetFloat("_Strength", 0.42f);
            mat.SetFloat("_Near", 3.5f);
            mat.SetFloat("_Far", 14.0f);
            EditorUtility.SetDirty(mat);

            int total = 0;
            total += BuildDustShaft(ctx, "Room_502", "SunDust_502", new Vector3(3.25f, 3.95f, -3.125f), new Vector3(4.0f, 2.5f, -2.25f), 0.38f, 280, null);
            total += BuildDustShaft(ctx, "Room_304", "SunDust_304", new Vector3(0.5625f, 3.45f, -0.5f), new Vector3(2.4375f, 0.1f, 1.375f), 0.34f, 320, "E");
            total += BuildDustShaft(ctx, "Room_LOBBY", "SunDust_Lobby", new Vector3(-6.0f, 3.75f, 0.4375f), new Vector3(-4.125f, 0.1f, 2.3125f), 0.42f, 380, "L");
            return total > 0 ? $"{total} dust motes" : null;
        }

        static int BuildDustShaft(LevelBuildContext ctx, string roomId, string name, Vector3 from, Vector3 to, float radius, int motes, string requiredZone)
        {
            Transform root = Root(ctx, roomId);
            if (root == null) return 0;
            var rng = new System.Random(roomId.GetHashCode() ^ 4099);
            float R() => (float)rng.NextDouble();
            var verts = new List<Vector3>(motes * 4);
            var uv = new List<Vector2>(motes * 4);
            var uv2 = new List<Vector2>(motes * 4);
            var tris = new List<int>(motes * 6);
            for (int i = 0; i < motes; i++)
            {
                float t = R();
                float angle = R() * Mathf.PI * 2f;
                float rad = Mathf.Sqrt(R()) * radius;
                Vector3 c = Vector3.Lerp(from, to, t) + new Vector3(Mathf.Cos(angle) * rad, (R() - 0.5f) * 0.2f, Mathf.Sin(angle) * rad);
                int b = verts.Count;
                var data = new Vector2(R(), Mathf.Lerp(0.0035f, 0.0075f, R()));
                verts.Add(c); uv.Add(new Vector2(0f, 0f)); uv2.Add(data);
                verts.Add(c); uv.Add(new Vector2(1f, 0f)); uv2.Add(data);
                verts.Add(c); uv.Add(new Vector2(1f, 1f)); uv2.Add(data);
                verts.Add(c); uv.Add(new Vector2(0f, 1f)); uv2.Add(data);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
            var mesh = new Mesh { name = $"Dress_{name}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv2);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds((from + to) * 0.5f, new Vector3(Mathf.Abs(to.x - from.x) + 2f, Mathf.Abs(to.y - from.y) + 2f, Mathf.Abs(to.z - from.z) + 2f));
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "SunDust", "NullSpace/SHD_Boullee_SunDust");
            Renderer r = Part(root, name, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one);
            r.gameObject.AddComponent<SchoolSunDust>().Configure(r, requiredZone);
            return motes;
        }

        static string LobbyWash(LevelBuildContext ctx)
        {
            if (Shader.Find("NullSpace/SHD_Boullee_LightWash") == null) return null;
            Transform root = Root(ctx, "Room_LOBBY");
            if (root == null) return null;
            Transform g = Group(root, "LobbyLightWash");

            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "LobbyWash", "NullSpace/SHD_Boullee_LightWash");
            mat.SetColor("_Colour", new Color(1.0f, 0.86f, 0.60f, 1f));
            mat.SetFloat("_Gain", 1.35f);
            mat.SetFloat("_Mode", 0f);
            mat.SetVector("_Size", new Vector4(4.4f, 4.4f, 0f, 0f));
            mat.SetFloat("_Soft", 1.1f);
            mat.SetFloat("_TopBias", 0.25f);
            EditorUtility.SetDirty(mat);

            Renderer floorWash = Card(g, "WashFloor", mat, new Vector3(-4.125f, 0.012f, 2.3125f), Vector3.right, Vector3.forward, 4.4f, 4.4f);
            Renderer wallWash = Card(g, "WashWall", mat, new Vector3(-5.975f, 2.4f, 0.4375f), Vector3.forward, Vector3.up, 3.6f, 3.6f);

            var lightGo = new GameObject("WashFillLight");
            lightGo.transform.SetParent(g, false);
            lightGo.transform.localPosition = new Vector3(-3.8f, 2.2f, 2.3f);
            var fill = lightGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 10f;
            fill.color = new Color(1.0f, 0.88f, 0.68f);
            fill.shadows = LightShadows.None;
            fill.intensity = 0f;
            fill.enabled = false;

            g.gameObject.AddComponent<SchoolLightWash>().Configure("L", new[] { floorWash, wallWash }, fill, 2.1f);
            return "lobby wash";
        }

        /// <summary>
        /// Review 2026-12-08: from the north gallery the row of 3F openings had no accent, nothing said which high window
        /// to look through. Only 304's high window gets a warm lit sill, and only under its middle pane (the one in line
        /// with the red door), on the gallery-side and the classroom-side reveal (the wall pair 304 N / G3 S). The door
        /// itself is untouched, so the player still has to find the spot where its frame shows. Renderers only.
        /// </summary>
        static string Window304Sill(LevelBuildContext ctx)
        {
            Transform root = Root(ctx, "Room_304");
            RoomLayout room = ctx.Level.Room("Room_304");
            if (root == null || room == null) return null;
            Material warm = GreyboxLevelStyle.GetOrCreateUnlitMaterial(Prefix + "Sill304", new Color(1.0f, 0.80f, 0.50f));
            Transform g = Group(root, "Window304Sill");
            // 304 local: high window offset 2.0, sill 2.2, 2.4 x 0.9 -> middle pane x 1.6..2.4. Interior faces at +-size/2,
            // each wall t thick outside its room: 304's north wall z 4.0..4.25, the gallery's south wall 4.25..4.5.
            float half = room.size.z * 0.5f, t = room.wallThickness;
            Box(g, "Sill_304", warm, new Vector3(2.0f, 2.2f + 0.02f, half + t * 0.5f), new Vector3(0.74f, 0.04f, t - 0.02f));
            Box(g, "Sill_G3", warm, new Vector3(2.0f, 2.2f + 0.02f, half + t * 1.5f), new Vector3(0.74f, 0.04f, t - 0.02f));
            // a warm tube lamp left on in the locked room, hung behind the window and above every sightline from the north
            // gallery to the door (those cross z 2.6 at y 2.3-3.1), so it reads as "a light in that window" without lighting
            // or covering the door
            Material tube = GreyboxLevelStyle.GetOrCreateUnlitMaterial(Prefix + "Tube304", new Color(1.0f, 0.78f, 0.46f));
            Box(g, "WarmTube", tube, new Vector3(2.0f, 3.3f, 2.6f), new Vector3(1.15f, 0.05f, 0.07f));
            Box(g, "WarmTubeHousing", Lit("Tube304Housing", new Color(0.86f, 0.85f, 0.80f), 0.3f), new Vector3(2.0f, 3.34f, 2.6f), new Vector3(1.22f, 0.04f, 0.14f));
            return "304 window sill";
        }

        static string ArchitecturalRichness(LevelBuildContext ctx)
        {
            var notes = new List<string>();
            Material wood = Lit("RichWood", new Color(0.48f, 0.33f, 0.20f), 0.35f);
            Material brass = Lit("RichBrass", new Color(0.77f, 0.60f, 0.28f), 0.6f, 0.8f);
            Material plaster = Lit("RichPlaster", new Color(0.92f, 0.90f, 0.85f), 0.1f);
            Material slate = Lit("RichSlate", new Color(0.24f, 0.27f, 0.31f), 0.2f);
            Material steel = Lit("RichSteel", new Color(0.41f, 0.44f, 0.46f), 0.55f, 0.75f);

            // 1. Room_LOBBY: 7.5 m tall east wall gallery moldings & ceiling coffer beams (no colliders)
            Transform lobby = Root(ctx, "Room_LOBBY");
            if (lobby != null)
            {
                Transform lg = Group(lobby, "LobbyArchitecture");
                foreach (float z in new[] { -4.0f, 0.0f, 4.0f })
                    Box(lg, $"CeilingRib_{z:+0;-0;0}", plaster, new Vector3(0f, 7.41f, z), new Vector3(11.8f, 0.18f, 0.26f));
                foreach (float z in new[] { -3.2f, 0.0f, 3.2f })
                {
                    Box(lg, $"EastPlaqueFrame_{z:+0;-0;0}", wood, new Vector3(5.982f, 4.65f, z), new Vector3(0.025f, 1.55f, 2.15f));
                    Box(lg, $"EastPlaqueMat_{z:+0;-0;0}", plaster, new Vector3(5.974f, 4.65f, z), new Vector3(0.018f, 1.38f, 1.98f));
                    Box(lg, $"EastPlaqueInner_{z:+0;-0;0}", brass, new Vector3(5.968f, 4.65f, z), new Vector3(0.012f, 1.18f, 1.78f));
                }
                notes.Add("lobby ceiling & plaques");
            }

            // 2. Room_101: recessed notice board on west wall (flush, no collider)
            Transform r101 = Root(ctx, "Room_101");
            if (r101 != null)
            {
                Transform g101 = Group(r101, "NoticeBoard101");
                Box(g101, "BoardFrame", wood, new Vector3(-3.982f, 1.65f, 0f), new Vector3(0.025f, 1.25f, 2.25f));
                Box(g101, "BoardCork", slate, new Vector3(-3.974f, 1.65f, 0f), new Vector3(0.016f, 1.10f, 2.10f));
                notes.Add("101 board");
            }

            // 3. Room_404: rail caps & guide strips on Tray_404 / Rail_404_N
            Transform r404 = Root(ctx, "Room_404");
            if (r404 != null)
            {
                Transform g404 = Group(r404, "RailTrim404");
                FixtureLayout rail = Fixture(ctx, "Room_404", "Rail_404_N");
                if (rail != null)
                {
                    Box(g404, "RailCap", steel, new Vector3(rail.center.x, rail.center.y + 0.13f, rail.center.z), new Vector3(4.0f, 0.012f, 0.14f));
                    Box(g404, "GuideLineN", brass, new Vector3(rail.center.x, 0.004f, rail.center.z - 0.15f), new Vector3(3.8f, 0.004f, 0.035f));
                    Box(g404, "GuideLineS", brass, new Vector3(rail.center.x, 0.004f, rail.center.z - 1.48f), new Vector3(3.8f, 0.004f, 0.035f));
                    notes.Add("404 rail trim");
                }
            }

            // 4. Room_LT: bespoke Blender optical aperture housings (distinct square intake vs bronze exit vanes,
            // strictly flush in the 0.15 m shell so the 0.60 m hole clearance & rotation envelope never shrink)
            if (ctx.Rooms.TryGetValue("Room_LT", out Transform ltRoot))
            {
                Transform ltDress = Root(ctx, "Room_LT");
                RoomLayout ltLayout = ctx.Level.Room("Room_LT");
                Mesh intakeMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/SchoolProps/SM_School_Aperture_Intake.fbx");
                Mesh exitMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/SchoolProps/SM_School_Aperture_Exit.fbx");
                if (ltDress != null && ltLayout != null && ltLayout.apertures != null)
                {
                    Transform apGroup = Group(ltDress, "CubeApertureCollars");
                    Material bronze = Lit("ApertureBronze", new Color(0.58f, 0.44f, 0.22f), 0.52f, 0.72f);
                    int collars = 0;
                    foreach (ApertureLayout ap in ltLayout.apertures)
                    {
                        bool isExit = ap.id == "Hole_LTE";
                        Mesh mesh = isExit ? exitMesh : intakeMesh;
                        if (mesh == null) continue;
                        Vector3 pos;
                        Quaternion rot;
                        if (ap.Side == WallSide.Ceiling)
                        {
                            pos = new Vector3(ap.offset, ltLayout.size.y + ltLayout.wallThickness * 0.5f, ap.offsetZ);
                            rot = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                        }
                        else if (ap.Side == WallSide.East)
                        {
                            pos = new Vector3(ltLayout.size.x * 0.5f + ltLayout.wallThickness * 0.5f, ap.elevation, ap.offset); // aperture elevation is its centre (ApertureLayout)
                            rot = Quaternion.LookRotation(Vector3.left, Vector3.up);
                        }
                        else continue;
                        Part(apGroup, $"Housing_{ap.id}_{collars++}", mesh, isExit ? bronze : steel, pos, rot, Vector3.one);
                    }
                    if (collars > 0) notes.Add($"LT optical housings ({collars})");
                }
            }

            // 5. Room_LOBBY climax framing: deep steel surround on west trunk window + chamfered floor plinth on Sensor_LOBBY
            Transform rLobby = Root(ctx, "Room_LOBBY");
            RoomLayout lobbyLayout = ctx.Level.Room("Room_LOBBY");
            if (rLobby != null && lobbyLayout != null)
            {
                Transform lobbyGroup = Group(rLobby, "LobbyClimaxTrim");
                Mesh winMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/SchoolProps/SM_School_Lobby_WindowFrame.fbx");
                WindowLayout westWin = lobbyLayout.windows?.FirstOrDefault(w => w.Side == WallSide.West);
                if (winMesh != null && westWin != null)
                {
                    Vector3 winPos = new Vector3(-lobbyLayout.size.x * 0.5f - lobbyLayout.wallThickness * 0.5f,
                        westWin.elevation + westWin.height * 0.5f, westWin.offset);
                    Part(lobbyGroup, "LobbyWestTrunkSurround", winMesh, slate, winPos,
                        Quaternion.LookRotation(Vector3.right, Vector3.up), Vector3.one);
                    notes.Add("Lobby window surround");
                }
                Mesh plinthMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/SchoolProps/SM_School_Lobby_SensorPlinth.fbx");
                FixtureLayout sensor = lobbyLayout.fixtures?.FirstOrDefault(f => f.id == "Sensor_LOBBY");
                if (plinthMesh != null && sensor != null)
                {
                    Part(lobbyGroup, "LobbySensorPlinth", plinthMesh, brass,
                        new Vector3(sensor.center.x, 0.001f, sensor.center.z), Quaternion.identity, Vector3.one);
                    notes.Add("Lobby sensor plinth");
                }
            }

            // 6. Room_GATE exterior porch architrave + overhang shadow soffit for yard look-back depth
            Transform rGate = Root(ctx, "Room_GATE");
            RoomLayout gateLayout = ctx.Level.Room("Room_GATE");
            if (rGate != null && gateLayout != null)
            {
                Transform porchGroup = Group(rGate, "GatePorchDepth");
                Mesh archMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/SchoolProps/SM_School_Porch_Architrave.fbx");
                if (archMesh != null)
                {
                    Vector3 portalPos = new Vector3(0f, 1.10f, -gateLayout.size.z * 0.5f - gateLayout.wallThickness * 0.5f);
                    Part(porchGroup, "PorchArchitrave", archMesh, slate, portalPos,
                        Quaternion.LookRotation(Vector3.back, Vector3.up), Vector3.one);
                }
                Box(porchGroup, "PorchEaveSoffit", slate,
                    new Vector3(0f, gateLayout.size.y - 0.12f, -gateLayout.size.z * 0.5f - 0.36f),
                    new Vector3(gateLayout.size.x + 0.4f, 0.24f, 0.52f));
                notes.Add("Gate porch depth");
            }
            return string.Join(", ", notes);
        }

        static string FaceName(Vector3 n) =>
            n == Vector3.up ? "Ceiling" : n == Vector3.down ? "Floor" : n == Vector3.right ? "East" : n == Vector3.left ? "West" : n == Vector3.forward ? "North" : "South";

        static Bounds LocalBounds(Transform space, Renderer r)
        {
            Bounds lb = r.localBounds;
            var b = new Bounds(space.InverseTransformPoint(r.transform.TransformPoint(lb.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                b.Encapsulate(space.InverseTransformPoint(r.transform.TransformPoint(c)));
            }
            return b;
        }

        // ------------------------------------------------------------------------------------------ 7. glass hatches

        static string GlassHatches(LevelBuildContext ctx)
        {
            int n = 0;
            Texture2D fritTex = Tex("Frit");
            foreach (Transform roomRoot in ctx.Rooms.Values)
            foreach (LightOnlyHatch hatch in roomRoot.GetComponentsInChildren<LightOnlyHatch>(true))
            {
                Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
                Transform pane = geometry != null ? geometry.Find($"LightOnly_{hatch.SocketId}_Glass") : null;
                if (pane == null) continue;
                Transform root = Root(ctx, roomRoot.name);
                var g = Group(root, $"GlassHatch_{hatch.SocketId}");
                Vector3 c = pane.localPosition;
                float hx = pane.localScale.x * 0.5f, hz = pane.localScale.z * 0.5f;
                // greener, thicker-looking walk-on glass
                Material glass = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "WalkGlass", GreyboxLevelStyle.GlassShader);
                glass.SetColor("_BaseColor", new Color(0.70f, 0.88f, 0.82f, 0.30f));
                glass.SetColor("_RimColor", new Color(0.55f, 0.82f, 0.70f, 0.75f));
                glass.SetColor("_StreakColor", new Color(1f, 1f, 1f, 0.45f));
                glass.SetVector("_StreakParams", new Vector4(0.7f, 0.06f, 0.14f, 0.1f));
                EditorUtility.SetDirty(glass);
                pane.GetComponent<Renderer>().sharedMaterial = glass;
                Material edge = Unlit("GlassEdge", new Color(0.30f, 0.62f, 0.50f, 0.85f), null, Blend.Transparent, null, 5);
                Material trim = Lit("HatchTrim", new Color(0.66f, 0.69f, 0.71f), 0.65f, 0.85f);
                Material bolt = Lit("HatchBolt", new Color(0.42f, 0.44f, 0.46f), 0.55f, 0.9f);
                float y = 0f;           // floor top
                const float flange = 0.055f, lip = 0.02f, proud = 0.004f;
                foreach (int s in new[] { -1, 1 })
                {
                    // steel angle: a flange on the floor overlapping the opening by 2 cm, a leg down the reveal
                    Box(g, "TrimX", trim, new Vector3(c.x + s * (hx + flange * 0.5f - lip), y + proud * 0.5f, c.z), new Vector3(flange, proud, 2f * hz + 2f * (flange - lip)));
                    Box(g, "TrimZ", trim, new Vector3(c.x, y + proud * 0.5f, c.z + s * (hz + flange * 0.5f - lip)), new Vector3(2f * hx + 2f * (flange - lip), proud, flange));
                    Box(g, "LegX", trim, new Vector3(c.x + s * (hx - lip - 0.002f), y - 0.03f, c.z), new Vector3(0.004f, 0.06f, 2f * (hz - lip)));
                    Box(g, "LegZ", trim, new Vector3(c.x, y - 0.03f, c.z + s * (hz - lip - 0.002f)), new Vector3(2f * (hx - lip), 0.06f, 0.004f));
                    // the pane's edge seen through its face: deep green
                    Box(g, "EdgeX", edge, new Vector3(c.x + s * (hx - lip - 0.011f), c.y, c.z), new Vector3(0.016f, pane.localScale.y - 0.002f, 2f * (hz - lip) - 0.03f));
                    Box(g, "EdgeZ", edge, new Vector3(c.x, c.y, c.z + s * (hz - lip - 0.011f)), new Vector3(2f * (hx - lip) - 0.03f, pane.localScale.y - 0.002f, 0.016f));
                }
                // bolts: corners and mid-sides, on the flange
                foreach (int i in new[] { -1, 0, 1 })
                    foreach (int k in new[] { -1, 0, 1 })
                    {
                        if (i == 0 && k == 0) continue;
                        float bx = c.x + i * (hx + flange * 0.5f - lip), bz = c.z + k * (hz + flange * 0.5f - lip);
                        if (i == 0) bx = c.x;
                        if (k == 0) bz = c.z;
                        var b = Part(g, "Bolt", Cylinder, bolt, new Vector3(bx, y + proud + 0.002f, bz), Quaternion.Euler(0f, 30f, 0f), new Vector3(0.022f, 0.002f, 0.022f));
                        Part(b.transform, "Slot", Cube, trim, new Vector3(0f, 1.1f, 0f), Quaternion.identity, new Vector3(0.75f, 0.4f, 0.12f));
                    }
                // anti-slip frit on the top face (between the glass top, 5 mm down, and the floor)
                if (fritTex != null)
                {
                    float w = 2f * (hx - lip), d = 2f * (hz - lip);
                    Material frit = Unlit("GlassFrit", new Color(0.92f, 0.96f, 0.94f, 0.75f), fritTex, Blend.Transparent, new Vector2(w / 0.24f, d / 0.24f), 20);
                    Card(g, "Frit", frit, new Vector3(c.x, -0.0042f, c.z), Vector3.right, Vector3.forward, w, d);
                }
                n++;
            }
            return n > 0 ? $"{n} glass hatches" : null;
        }
    }

    /// <summary>Import settings for the dressing textures: sRGB, mipmaps, repeat for the tiled ones, clamp otherwise.</summary>
    public sealed class SchoolDressingImport : AssetPostprocessor
    {
        static readonly string[] Tiled = { "WallTiles", "FloorTiles", "Frit", "Hazard" };

        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SchoolDressing.TexturesFolder + "/", StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = true;
            ti.wrapMode = Tiled.Any(t => assetPath.Contains(t)) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
