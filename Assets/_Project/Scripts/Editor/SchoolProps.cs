using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Props;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 4 interactive props (playtest requests 2026-11-19), built after the style's decoration of a School_v1
    /// level: the chalk and eraser at 501's lectern with a free strip at the bottom of the blackboard, a specimen-cabinet
    /// cell in N302 whose glazed door opens, an openable window in the third-floor bridge (BR3) on the courtyard side,
    /// an old tape recorder in the 504 storeroom and a wash basin with a tap in T5. Flavour only: never part of a puzzle,
    /// never in a path (every collider sits on furniture or against a wall, small enough for the interaction ray only).
    /// Positions come from the level JSON's room coordinates (room-local: origin = floor-top centre); the level JSON is
    /// not touched. Where a compiled room already draws the thing (501's eraser, the N302 cabinet cell), that world box
    /// of the compiled shell is hidden by the room material's <c>_CLIPBOX</c> keyword (SHD_School_Compiled) and the
    /// interactive copy takes its place. Runs outside the style's collider check on purpose: these are gameplay-side
    /// objects (Props/*.cs) with their own colliders.
    /// </summary>
    public static class SchoolProps
    {
        public const string RootName = "SchoolProps";
        const string Prefix = SchoolLevelStyle.MaterialPrefix + "Prop_";

        public const string ChalkRoom = "Room_501";

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        static Material Lit(string name, string hex, float smoothness = 0.2f, float metallic = 0f)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", Hex(hex));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Builds every prop whose room exists in the level; returns a log line (null = not a school level).</summary>
        public static string Build(LevelBuildContext ctx)
        {
            var built = new List<string>();
            if (Chalk(ctx)) built.Add("chalk 501");
            if (Cabinet(ctx)) built.Add("specimen cell N302");
            if (Window(ctx)) built.Add("window BR3");
            if (Recorder(ctx)) built.Add("recorder 504");
            int taps = Taps(ctx);
            if (taps > 0) built.Add($"{taps} taps T5");
            if (DismissalBell(ctx)) built.Add("bell LOBBY");
            return built.Count == 0 ? null : $"[SchoolProps] {ctx.Level.levelId}: {string.Join(", ", built)}";
        }

        // ------------------------------------------------------------------------------------------ helpers

        static Transform PropsRoot(Transform room)
        {
            Transform t = room.Find(RootName);
            if (t != null) return t;
            var go = new GameObject(RootName);
            go.transform.SetParent(room, false);
            return go.transform;
        }

        static Mesh Cube => Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        static Mesh Cylinder => Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        static Mesh Quad => Resources.GetBuiltinResource<Mesh>("Quad.fbx");

        /// <summary>A renderer-only part (no collider), local position / scale.</summary>
        static Renderer Part(Transform parent, string name, Vector3 position, Vector3 scale, Mesh mesh, Material material,
            Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        static GameObject Node(Transform parent, string name, Vector3 localPosition, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            return go;
        }

        static BoxCollider Box(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            return c;
        }

        /// <summary>Hides one world box of a compiled room (the interactive copy replaces what was drawn there).</summary>
        static void HideCompiled(Transform room, Bounds world)
        {
            Transform shell = room.Find($"{GreyboxRoomBuilder.GeometryName}/{SchoolLevelStyle.ShellName}");
            if (shell == null || !shell.TryGetComponent(out MeshRenderer mr)) return;
            Material m = mr.sharedMaterial;
            m.EnableKeyword("_CLIPBOX");
            m.SetVector("_ClipMin", world.min);
            m.SetVector("_ClipMax", world.max);
            EditorUtility.SetDirty(m);
        }

        // ------------------------------------------------------------------------------------------ 1. chalk (501)

        /// <summary>
        /// Room_501: the front blackboard is found in the compiled shell (as SchoolBoards does); the strip under the class
        /// chalk (Tools/Blender/school/boards: lowest baseline 0.49 of the board height) is the player's. The lectern
        /// (SchoolLectern_501_E01, compile_school_room / sfurniture.lectern) carries a chalk box and an eraser on top.
        /// </summary>
        static bool Chalk(LevelBuildContext ctx)
        {
            RoomLayout room = ctx.Level.rooms.Find(r => r.roomId == ChalkRoom);
            if (room == null || !ctx.Rooms.TryGetValue(ChalkRoom, out Transform root)) return false;
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            Transform shell = geometry != null ? geometry.Find(SchoolLevelStyle.ShellName) : null;
            if (shell == null || !SchoolCompiledRoom.TryLoad(ctx.Level.levelId, ChalkRoom, out SchoolCompiledRoom asset, out _)) return false;
            FixtureLayout lectern = room.fixtures?.Find(f => f.id.StartsWith("SchoolLectern_", StringComparison.Ordinal));
            if (lectern == null) return false;

            Mesh mesh = shell.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 toGeo = Matrix4x4.TRS(shell.localPosition, shell.localRotation, shell.localScale);
            SchoolBoards.Board board = SchoolBoards.Board.Find(SchoolBoards.MeshSource.Of(mesh), toGeo, SchoolBoards.Inward(asset.Blackboard));
            if (board == null) throw new InvalidOperationException($"[SchoolProps] {ChalkRoom}: no front blackboard in the compiled shell");

            Transform props = PropsRoot(root);
            // --- the strip
            float u0 = board.U0 + 0.12f, u1 = board.U1 - 0.12f, v0 = board.V0 + 0.05f, v1 = board.V0 + 0.50f;
            Vector3 centre = geometry.TransformPoint(board.Point((u0 + u1) * 0.5f, (v0 + v1) * 0.5f, 0.031f));
            Vector3 into = geometry.TransformDirection(-board.In);
            var strip = new GameObject("Prop_Chalkboard");
            strip.transform.SetParent(props, false);
            strip.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(into, Vector3.up));
            strip.transform.localScale = new Vector3(u1 - u0, v1 - v0, 1f);
            strip.AddComponent<MeshFilter>().sharedMesh = Quad;
            var layer = strip.AddComponent<MeshRenderer>();
            layer.sharedMaterial = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "ChalkLayer", "NullSpace/SHD_School_ChalkLayer");
            layer.shadowCastingMode = ShadowCastingMode.Off;
            layer.receiveShadows = false;
            BoxCollider surface = Box(strip, Vector3.zero, new Vector3(1f, 1f, 0.012f));
            var chalkboard = strip.AddComponent<SchoolChalkboard>();
            chalkboard.RoomId = ChalkRoom;
            int texW = Mathf.Clamp(Mathf.RoundToInt((u1 - u0) / 0.0019f / 8f) * 8, 256, 2048);
            int texH = Mathf.Clamp(Mathf.RoundToInt((v1 - v0) / 0.0019f / 8f) * 8, 64, 512);

            // --- lectern top (sfurniture.lectern: top 4.5 cm under the block top; chalk box and eraser in the block frame,
            // facing East = +x, across = +z for this room)
            Vector3 c = lectern.center, s = lectern.size;
            float top = c.y - s.y * 0.5f + (s.y - 0.045f);
            float hw = s.z * 0.5f - 0.035f;
            Vector3 boxAt = new Vector3(c.x - 0.05f, top, c.z + hw - 0.28f);
            Vector3 eraserAt = new Vector3(c.x + 0.08f, top, c.z + hw - 0.5f);

            Material chalkMat = Lit("Chalk", "#EEECE4", 0.05f);
            var chalkGo = Node(props, "Prop_ChalkBox", boxAt);
            Box(chalkGo, new Vector3(0f, 0.045f, 0f), new Vector3(0.2f, 0.1f, 0.16f));
            var stick = Node(chalkGo.transform, "ChalkStick", Vector3.zero);
            Part(stick.transform, "Stick", Vector3.zero, new Vector3(0.0105f, 0.038f, 0.0105f), Cylinder, chalkMat, Quaternion.Euler(90f, 0f, 0f));
            var chalkPickup = chalkGo.AddComponent<SchoolChalkPickup>();
            chalkPickup.RoomId = ChalkRoom;
            chalkPickup.Configure(ChalkTool.Chalk, chalkboard, stick.transform, rests: false);

            Material felt = Lit("EraserFelt", "#3C4048", 0.0f), wood = Lit("EraserWood", "#B98A55", 0.25f);
            var eraserGo = Node(props, "Prop_Eraser", eraserAt);
            // the lectern's block collider stands 4.5 cm over its drawn top, i.e. over the eraser: a box wide and tall enough
            // that a ray aimed at the drawn eraser from standing height enters this box before the block's top face
            Box(eraserGo, new Vector3(0f, 0.055f, 0f), new Vector3(0.22f, 0.12f, 0.16f));
            var eraserBody = Node(eraserGo.transform, "Eraser", Vector3.zero);
            Part(eraserBody.transform, "Felt", new Vector3(0f, 0.007f, 0f), new Vector3(0.11f, 0.014f, 0.05f), Cube, felt);
            Part(eraserBody.transform, "Back", new Vector3(0f, 0.022f, 0f), new Vector3(0.108f, 0.016f, 0.048f), Cube, wood);
            var eraserPickup = eraserGo.AddComponent<SchoolChalkPickup>();
            eraserPickup.RoomId = ChalkRoom;
            eraserPickup.Configure(ChalkTool.Eraser, chalkboard, eraserBody.transform, rests: true);
            Vector3 e = root.TransformPoint(eraserAt);
            HideCompiled(root, new Bounds(e + new Vector3(0f, 0.0185f, 0f), new Vector3(0.124f, 0.036f, 0.062f)));

            chalkboard.Configure(texW, texH, layer, surface, chalkPickup, eraserPickup);
            return true;
        }

        // ------------------------------------------------------------------------------------------ shared looks

        /// <summary>URP Lit, transparent with preserved specular (glass that catches a light along its edges).</summary>
        static Material Glass(string name, Color c, float smoothness, int queueOffset)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material TwoSided(string name, string hex, float smoothness)
        {
            Material m = Lit(name, hex, smoothness);
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Unlit(string name, Color c) => GreyboxLevelStyle.GetOrCreateUnlitMaterial(Prefix + name, c);

        /// <summary>A box spanning two room-local corners (renderer only).</summary>
        static Renderer Span(Transform parent, string name, Vector3 lo, Vector3 hi, Material m) =>
            Part(parent, name, (lo + hi) * 0.5f, new Vector3(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y), Mathf.Abs(hi.z - lo.z)), Cube, m);

        static RoomLayout Room(LevelBuildContext ctx, string id, out Transform root)
        {
            root = null;
            RoomLayout room = ctx.Level.rooms.Find(r => r.roomId == id);
            if (room == null || !ctx.Rooms.TryGetValue(id, out root)) return null;
            return room;
        }

        // ------------------------------------------------------------------------------------------ 2. specimen cell (N302)

        public const string CabinetRoom = "Room_N302";
        public const string CabinetFixture = "SchoolCabinet_N302_E02";

        /// <summary>
        /// N302: the north door column (k = 5 of 6) of the east-facing cabinet on the west wall. sfurniture.cabinet frame:
        /// x = facing (+X here), a = across (+Z), z = up from the block bottom; x0 = −L/2, door from x1 = L/2 − 0.05 to
        /// x1 + 0.02, six door columns over the inner width, odd columns hinge on their high-a side; upper doors are
        /// glazed from the split (0.82) to H − 0.004 with shelves at a third and two thirds. That column of the compiled
        /// shell is hidden (door, bottles, shelf pieces) and rebuilt here: two shelves, a partition, a glazed door on a
        /// real hinge, a ginkgo specimen jar with a handwritten label on the middle shelf, reagent bottles below, and a
        /// small warm light inside the north side of the cabinet (the "side light" on glass and leaves).
        /// </summary>
        static bool Cabinet(LevelBuildContext ctx)
        {
            RoomLayout room = Room(ctx, CabinetRoom, out Transform root);
            FixtureLayout cab = room?.fixtures?.Find(f => f.id == CabinetFixture);
            if (cab == null || root.Find($"{GreyboxRoomBuilder.GeometryName}/{SchoolLevelStyle.ShellName}") == null) return false;
            float L = cab.size.x, W = cab.size.z, H = cab.size.y;
            Vector3 o = new Vector3(cab.center.x, cab.center.y - H * 0.5f, cab.center.z);
            Vector3 P(float x, float a, float z) => o + new Vector3(x, z, a);       // cabinet frame -> room local
            const float th = 0.018f, split = 0.82f;
            float x0 = -L / 2f, x1 = L / 2f - 0.05f, hw = W / 2f, inner = 2f * hw - 2f * th;
            int nd = inner > 0.75f ? Mathf.Max(2, 2 * (int)Math.Round(inner / 1.0, MidpointRounding.ToEven)) : 1;
            float dw = inner / nd;
            int k = nd - 1;
            float a0 = -hw + th + k * dw + 0.002f, a1 = -hw + th + (k + 1) * dw - 0.002f;
            float zTop = H - 0.004f, z0 = split + 0.003f;
            float[] shelves = { split + (H - th - split) / 3f, split + (H - th - split) * 2f / 3f };

            // hide the compiled column (door, knob, bottles, shelf pieces): back panel, sides and top stay
            Vector3 hideLo = root.TransformPoint(P(x0 + 0.0085f, a0 - 0.0015f, split + 0.0005f));
            Vector3 hideHi = root.TransformPoint(P(x1 + 0.046f, hw - th - 0.0005f, zTop + 0.0005f));
            var hide = new Bounds((hideLo + hideHi) * 0.5f, Vector3.zero);
            hide.Encapsulate(hideLo);
            hide.Encapsulate(hideHi);
            HideCompiled(root, hide);

            Transform props = PropsRoot(root);
            var cell = Node(props, "Prop_SpecimenCell", Vector3.zero).transform;
            Material carcass = Lit("Cabinet", "#C8CCC4", 0.25f), back = Lit("CabinetBack", "#E4E2D6", 0.2f), door = Lit("CabinetDoor", "#BCC1B8", 0.3f);
            Material knob = Lit("Knob", "#A9AEAC", 0.6f, 0.6f);
            // carcass pieces of the column: partition toward the next column, top liner (the clip bites the top board's
            // underside), two shelves
            Span(cell, "Partition", P(x0 + 0.008f, a0 - 0.0095f, split), P(x1, a0 + 0.0025f, H - th), carcass);
            Span(cell, "TopLiner", P(x0 + 0.008f, a0 - 0.0095f, H - th - 0.006f), P(x1 + 0.02f, hw - th, zTop + 0.0035f), carcass);
            Span(cell, "SideLiner", P(x0 + 0.008f, hw - th - 0.0015f, split), P(x1, hw - th, H - th), back);
            Span(cell, "BackLiner", P(x0 + 0.0082f, a0 + 0.0025f, split), P(x0 + 0.0095f, hw - th, H - th - 0.006f), back);
            foreach (float zs in shelves) Span(cell, "Shelf", P(x0 + 0.0095f, a0 + 0.0025f, zs - 0.014f), P(x1 - 0.03f, hw - th, zs), carcass);

            // the door: hinge on the high-a side (odd column), swings out into the room
            float fx0 = x1, fx1 = x1 + 0.02f, st = 0.045f;
            var hinge = Node(cell, "DoorHinge", P((fx0 + fx1) * 0.5f, a1, z0));
            Vector3 D(float a, float z) => new Vector3(0f, z - z0, a - a1);            // door-local (hinge at a1, bottom)
            Transform h = hinge.transform;
            void DBox(string n, float aLo, float aHi, float zLo, float zHi, Material m, float depth = 0.02f) =>
                Part(h, n, (D(aLo, zLo) + D(aHi, zHi)) * 0.5f, new Vector3(depth, zHi - zLo, aHi - aLo), Cube, m);
            DBox("StileFree", a0, a0 + st, z0, zTop, door);
            DBox("StileHinge", a1 - st, a1, z0, zTop, door);
            DBox("RailBottom", a0 + st, a1 - st, z0, z0 + st, door);
            DBox("RailTop", a0 + st, a1 - st, zTop - st, zTop, door);
            float mid = (z0 + zTop) * 0.5f;
            DBox("GlazingBar", a0 + st, a1 - st, mid - 0.012f, mid + 0.012f, door, 0.018f);
            Material doorGlass = Glass("CabinetGlass", new Color(0.86f, 0.92f, 0.93f, 0.10f), 0.96f, 2);
            DBox("Glass", a0 + st, a1 - st, z0 + st, zTop - st, doorGlass, 0.004f);
            Part(h, "Knob", D(a0 + 0.027f, mid - 0.1f) + new Vector3(0.021f, 0f, 0f), new Vector3(0.02f, 0.012f, 0.02f), Cylinder, knob,
                Quaternion.Euler(0f, 0f, 90f));
            // swing: the free edge (low a) must move out (+x): about +y that is a negative angle
            float swing = -100f;

            // contents. Middle compartment: the ginkgo jar
            float ac = (a0 + hw - th) * 0.5f;
            Vector3 jarBase = P(-0.03f, ac, shelves[0]);
            Jar(cell, jarBase);
            // lower compartment: two brown reagent bottles; upper: a short jar of seeds
            Material brown = Glass("BrownBottle", new Color(0.30f, 0.16f, 0.06f, 0.93f), 0.9f, 1);
            Material cap = Lit("BottleCap", "#33302C", 0.3f);
            foreach (var (da, r, ht) in new[] { (-0.1f, 0.032f, 0.13f), (0.07f, 0.026f, 0.11f) })
            {
                Vector3 b = P(-0.06f, ac + da, split);
                Part(cell, "Bottle", b + Vector3.up * (ht * 0.5f), new Vector3(r * 2f, ht * 0.5f, r * 2f), Cylinder, brown);
                Part(cell, "BottleCap", b + Vector3.up * (ht + 0.012f), new Vector3(r * 1.0f, 0.012f, r * 1.0f), Cylinder, cap);
            }
            Material clear = Glass("SeedJar", new Color(0.9f, 0.95f, 0.95f, 0.16f), 0.95f, 1);
            Material seeds = Lit("Seeds", "#8A6A3C", 0.1f);
            Vector3 sj = P(-0.05f, ac + 0.04f, shelves[1]);
            Part(cell, "SeedJar", sj + Vector3.up * 0.06f, new Vector3(0.09f, 0.06f, 0.09f), Cylinder, clear);
            Part(cell, "Seeds", sj + Vector3.up * 0.025f, new Vector3(0.082f, 0.024f, 0.082f), Cylinder, seeds);
            Part(cell, "SeedLid", sj + Vector3.up * 0.126f, new Vector3(0.094f, 0.008f, 0.094f), Cylinder, cap);

            // side light: inside the cabinet against the north side panel, aimed across the middle shelf
            var lightGo = Node(cell, "SideLight", P(x1 - 0.06f, hw - th - 0.02f, shelves[0] + 0.28f));
            lightGo.transform.rotation = Quaternion.LookRotation(root.TransformDirection((jarBase + Vector3.up * 0.12f) - lightGo.transform.localPosition), Vector3.up);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 0.9f;
            light.spotAngle = 75f;
            light.innerSpotAngle = 35f;
            light.intensity = 0.55f;
            light.color = new Color(1f, 0.93f, 0.80f);
            light.shadows = LightShadows.None;

            // the interaction plate over the column front (static: the door itself has no collider)
            var plate = Node(props, "Prop_SpecimenCabinet", P(L / 2f + 0.004f, (a0 + a1) * 0.5f, (z0 + zTop) * 0.5f));
            Box(plate, Vector3.zero, new Vector3(0.008f, zTop - z0, a1 - a0));
            var prop = plate.AddComponent<SchoolCabinetDoor>();
            prop.RoomId = CabinetRoom;
            prop.Configure(hinge.transform, swing);
            return true;
        }

        /// <summary>The ginkgo specimen: a tall jar of pale liquid, three pressed leaves, a cork-and-wax lid, a handwritten
        /// paper label facing the room (+x).</summary>
        static void Jar(Transform parent, Vector3 basePos)
        {
            const float r = 0.074f, h = 0.27f;
            var jar = Node(parent, "SpecimenJar", basePos).transform;
            Material glass = Glass("JarGlass", new Color(0.88f, 0.94f, 0.93f, 0.05f), 0.97f, 1);
            Material liquid = Glass("JarLiquid", new Color(0.80f, 0.66f, 0.30f, 0.10f), 0.5f, 0);
            Material lid = Lit("JarLid", "#5A3B26", 0.35f), wax = Lit("JarWax", "#8E2F25", 0.5f);
            Part(jar, "Glass", new Vector3(0f, h * 0.5f, 0f), new Vector3(r * 2f, h * 0.5f, r * 2f), Cylinder, glass);
            Part(jar, "Liquid", new Vector3(0f, h * 0.42f, 0f), new Vector3(r * 1.9f, h * 0.41f, r * 1.9f), Cylinder, liquid);
            Part(jar, "Lid", new Vector3(0f, h + 0.012f, 0f), new Vector3(r * 2.08f, 0.012f, r * 2.08f), Cylinder, lid);
            Part(jar, "Wax", new Vector3(0f, h - 0.004f, 0f), new Vector3(r * 2.04f, 0.007f, r * 2.04f), Cylinder, wax);
            Material leaf = TwoSided("GinkgoLeaf", "#D2A92C", 0.25f);
            Mesh fan = GinkgoLeaf();
            var leaves = new[] { (new Vector3(-0.012f, 0.05f, 0.01f), new Vector3(-8f, 70f, 12f), 1f),
                                 (new Vector3(0.015f, 0.09f, -0.018f), new Vector3(10f, 120f, -18f), 0.85f),
                                 (new Vector3(0.0f, 0.125f, 0.015f), new Vector3(-14f, 95f, 6f), 0.95f) };
            int i = 0;
            foreach (var (pos, euler, scale) in leaves)
                Part(jar, $"Leaf_{i++}", pos * 1.15f, Vector3.one * (scale * 1.35f), fan, leaf, Quaternion.Euler(euler));
            // the label: paper on the room side, handwritten in blue-black ink
            Material paper = Lit("Label", "#EFE7CF", 0.05f);
            var label = Node(jar, "Label", new Vector3(r + 0.0015f, h * 0.48f, 0f), Quaternion.LookRotation(Vector3.left, Vector3.up)).transform;
            Part(label, "Paper", Vector3.zero, new Vector3(0.1f, 0.072f, 0.0006f), Cube, paper);
            Handwrite(label, new[] { ("银杏叶", 0.016f), ("Ginkgo biloba", 0.0095f), ("1998.10  初二(3)班", 0.0088f) }, new Vector3(-0.044f, 0.018f, -0.001f));
        }

        static Mesh s_Leaf;

        /// <summary>A ginkgo fan (radius 4.5 cm, notched in the middle of its edge) on a 3 cm stalk; local +y up, faces ±z.</summary>
        static Mesh GinkgoLeaf()
        {
            if (s_Leaf != null) return s_Leaf;
            var v = new List<Vector3> { Vector3.zero };
            var tri = new List<int>();
            const int seg = 28;
            for (int i = 0; i <= seg; i++)
            {
                float t = Mathf.Lerp(28f, 152f, i / (float)seg);
                float notch = 1f - 0.28f * Mathf.Exp(-Mathf.Pow((t - 90f) / 7f, 2f));
                float rr = 0.045f * notch * (0.96f + 0.04f * Mathf.Sin(t * Mathf.Deg2Rad * 9f));
                v.Add(new Vector3(Mathf.Cos(t * Mathf.Deg2Rad) * rr, Mathf.Sin(t * Mathf.Deg2Rad) * rr, 0f));
                if (i > 0) tri.AddRange(new[] { 0, i + 1, i });
            }
            int s0 = v.Count;
            v.AddRange(new[] { new Vector3(-0.0012f, 0f, 0f), new Vector3(0.0012f, 0f, 0f), new Vector3(0.0012f, -0.03f, 0f), new Vector3(-0.0012f, -0.03f, 0f) });
            tri.AddRange(new[] { s0, s0 + 2, s0 + 1, s0, s0 + 3, s0 + 2 });
            s_Leaf = new Mesh { name = "Prop_GinkgoLeaf" };
            s_Leaf.SetVertices(v);
            s_Leaf.SetNormals(v.Select(_ => Vector3.back).ToList());
            s_Leaf.SetTriangles(tri, 0);
            s_Leaf.RecalculateBounds();
            return s_Leaf;
        }

        /// <summary>Handwriting: one TextMesh per character, each a little rotated, raised and resized (a steady hand
        /// with a fountain pen). Lines run along local +x, downward; readable from local −z.</summary>
        static void Handwrite(Transform parent, (string text, float cap)[] lines, Vector3 start)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(LevelPresentationBuilder.WorldTextMaterialName, NullSpace.Rendering.WorldTextFont.ShaderName);
            if (mat.mainTexture == null) mat.mainTexture = font.material.mainTexture;
            var rng = new System.Random(1998);
            float R(float span) => (float)(rng.NextDouble() * 2.0 - 1.0) * span;
            Vector3 cursor = start;
            var ink = new Color(0.10f, 0.14f, 0.32f);
            foreach (var (text, cap) in lines)
            {
                float x = cursor.x + R(0.001f);
                foreach (char ch in text)
                {
                    float adv = ch > 0x2E7F ? cap * 1.02f : ch == ' ' ? cap * 0.35f : char.IsUpper(ch) ? cap * 0.72f : cap * 0.56f;
                    if (ch != ' ')
                    {
                        var go = new GameObject($"Ink_{ch}");
                        go.transform.SetParent(parent, false);
                        go.transform.localPosition = new Vector3(x + adv * 0.5f, cursor.y + R(cap * 0.06f), cursor.z);
                        go.transform.localRotation = Quaternion.Euler(0f, 0f, R(5f) - 2f);
                        var tm = go.AddComponent<TextMesh>();
                        tm.text = ch.ToString();
                        tm.font = font;
                        tm.fontSize = 64;
                        float size = cap * (1f + R(0.07f));
                        tm.characterSize = size / 6.4f;
                        tm.anchor = TextAnchor.LowerCenter;
                        tm.color = ink;
                        var mr = go.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = mat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    x += adv * (1f + R(0.05f));
                }
                cursor.y -= cap * 1.55f + 0.004f;
            }
        }

        // ------------------------------------------------------------------------------------------ 3. window (BR3)

        public const string WindowRoom = "Room_BR3";

        /// <summary>
        /// BR3's east window faces the courtyard. compile_school_room.window_frame: steel frame 4.5 cm, n = round(w / 0.75)
        /// bays, a transom at v1 − min(0.6, 0.28 h), one casement sash per bay under it (32 mm bars, 36 mm deep, set 14 mm
        /// toward the room from the wall centre, a glazing bar when taller than 1 m), even bays hinge on their low-u side.
        /// The East wall's u runs from its north end toward −Z. The middle bay's compiled sash (bars, hinges, lever) is
        /// hidden and rebuilt on a real hinge; the base style's single pane is split so the bay is open behind the sash.
        /// </summary>
        static bool Window(LevelBuildContext ctx)
        {
            RoomLayout room = Room(ctx, WindowRoom, out Transform root);
            WindowLayout win = room?.windows?.Find(w => w.Side == WallSide.East);
            Transform geometry = root != null ? root.Find(GreyboxRoomBuilder.GeometryName) : null;
            if (win == null || geometry == null || geometry.Find(SchoolLevelStyle.ShellName) == null) return false;
            float hx = room.size.x * 0.5f, hz = room.size.z * 0.5f, t = room.wallThickness;
            float u0 = hz - win.offset - win.width * 0.5f, width = win.width, v0 = win.elevation, v1 = win.elevation + win.height;
            const float f = 0.045f, m = 0.04f, s = 0.032f, sd = 0.036f;
            int n = Mathf.Max(1, (int)Math.Round(width / 0.75, MidpointRounding.ToEven));
            float Edge(int i) => u0 + f + (width - 2f * f) * i / n;
            int bay = n / 2;
            float a0 = Edge(bay) + (bay > 0 ? m / 2f : 0f) + 0.004f, a1 = Edge(bay + 1) - (bay < n - 1 ? m / 2f : 0f) - 0.004f;
            float vt = v1 - Mathf.Min(0.6f, win.height * 0.28f);
            float b0 = v0 + f + 0.004f, b1 = vt - m / 2f - 0.004f;
            float sy = t / 2f - 0.014f, yi = sy - sd / 2f;
            bool hingeLow = bay % 2 == 0;
            float Z(float u) => hz - u;                      // East wall: u from the north end toward −Z
            float X(float depth) => hx + depth;              // depth outward from the inner face

            Vector3 lo = root.TransformPoint(new Vector3(X(yi - 0.035f), b0 - 0.002f, Z(a1 + 0.002f)));
            Vector3 hi = root.TransformPoint(new Vector3(X(sy + sd / 2f + 0.0005f), b1 + 0.002f, Z(a0 - 0.002f)));
            var hide = new Bounds((lo + hi) * 0.5f, Vector3.zero);
            hide.Encapsulate(lo);
            hide.Encapsulate(hi);
            HideCompiled(root, hide);

            // split the base style's pane: the bay behind the sash is open
            string paneName = $"Window_East_{win.offset:0.##}_Glass";
            Transform pane = geometry.Find(paneName);
            MeshRenderer paneR = null;
            if (pane != null && pane.TryGetComponent(out paneR))
            {
                Bounds pb = paneR.bounds;
                Vector3 pmin = root.InverseTransformPoint(pb.min), pmax = root.InverseTransformPoint(pb.max);
                float zs = Z(a1 + 0.004f), zn = Z(a0 - 0.004f), yb = b0 - 0.004f, yt = vt - m / 2f;
                var pieces = new[]
                {
                    (new Vector3(pmin.x, pmin.y, pmin.z), new Vector3(pmax.x, pmax.y, zs)),
                    (new Vector3(pmin.x, pmin.y, zn), new Vector3(pmax.x, pmax.y, pmax.z)),
                    (new Vector3(pmin.x, yt, zs), new Vector3(pmax.x, pmax.y, zn)),
                    (new Vector3(pmin.x, pmin.y, zs), new Vector3(pmax.x, yb, zn)),
                };
                int i = 0;
                foreach (var (plo, phi) in pieces)
                    if (phi.y - plo.y > 0.005f && phi.z - plo.z > 0.005f)
                        Span(geometry, $"{paneName}_Part{i++}", plo, phi, paneR.sharedMaterial);
                paneR.enabled = false;
            }

            Transform props = PropsRoot(root);
            Material sashMat = Lit("Sash", "#7FA9A0", 0.35f), handleMat = Lit("WindowHandle", "#2F3533", 0.45f, 0.3f);
            float hingeA = hingeLow ? a0 : a1;
            var pivot = Node(props, "WindowSash", new Vector3(X(yi), b0, Z(hingeA)));
            Transform sp = pivot.transform;
            float sign = hingeLow ? -1f : 1f;                 // toward the free edge, in z
            float w = a1 - a0, hgt = b1 - b0;
            void SBox(string nm, float along0, float along1, float up0, float up1, Material mat, float d0 = 0f, float d1 = sd)
            {
                Vector3 c0 = new Vector3(d0, up0, sign * along0), c1 = new Vector3(d1, up1, sign * along1);
                Part(sp, nm, (c0 + c1) * 0.5f, new Vector3(d1 - d0, up1 - up0, Mathf.Abs(along1 - along0)), Cube, mat);
            }
            SBox("BarBottom", 0f, w, 0f, s, sashMat);
            SBox("BarTop", 0f, w, hgt - s, hgt, sashMat);
            SBox("StileHinge", 0f, s, s, hgt - s, sashMat);
            SBox("StileFree", w - s, w, s, hgt - s, sashMat);
            if (hgt > 1.0f) SBox("GlazingBar", s, w - s, hgt * 0.5f - 0.009f, hgt * 0.5f + 0.009f, sashMat, 0.007f, 0.029f);
            Material glass = paneR != null ? paneR.sharedMaterial : Glass("WindowGlass", new Color(0.9f, 0.95f, 0.95f, 0.1f), 0.95f, 0);
            SBox("Glass", s, w - s, s, hgt - s, glass, sd * 0.5f - 0.002f, sd * 0.5f + 0.002f);
            // the catch: a back plate and a lever hanging down, on the free stile's room face
            float lz = Mathf.Min(0.75f, hgt * 0.45f) + 0.004f;
            var latch = Node(sp, "Latch", new Vector3(-0.0025f, lz, sign * (w - s / 2f)), Quaternion.LookRotation(Vector3.right, Vector3.up));
            Transform lt = latch.transform;           // local z = out of the room (the throw axis), y = up
            Part(lt, "Plate", new Vector3(0f, 0f, 0f), new Vector3(0.018f, 0.07f, 0.005f), Cube, handleMat);
            Part(lt, "Boss", new Vector3(0f, 0f, -0.012f), new Vector3(0.01f, 0.019f / 2f, 0.01f), Cylinder, handleMat, Quaternion.Euler(90f, 0f, 0f));
            Part(lt, "Lever", new Vector3(0f, -0.04f, -0.021f), new Vector3(0.009f, 0.09f, 0.009f), Cube, handleMat);
            foreach (float hz2 in new[] { 0.16f, hgt - 0.16f })
                Part(props, "Hinge", new Vector3(X(yi - 0.006f), b0 + hz2, Z(hingeA + (hingeLow ? s / 2f : -s / 2f))), new Vector3(0.012f, 0.03f, 0.012f), Cylinder, sashMat);

            // interaction plate inside the reveal, in front of the bay (glass for gaze and light: never blocks them)
            var plate = Node(props, "Prop_Window", new Vector3(X(0.065f), (b0 + b1) * 0.5f, Z((a0 + a1) * 0.5f)));
            Box(plate, Vector3.zero, new Vector3(0.01f, hgt, w));
            plate.AddComponent<WindowGlass>();
            var prop = plate.AddComponent<SchoolWindowSash>();
            prop.RoomId = WindowRoom;
            // opening inward: the free edge moves toward −x; about +y a free edge at −z needs +angle, at +z −angle
            prop.Configure(lt, sp, hingeLow ? 9f : -9f);
            return true;
        }

        // ------------------------------------------------------------------------------------------ 4. recorder (504)

        public const string RecorderRoom = "Room_504";

        /// <summary>A 1980s portable cassette recorder on the 504 crate stack, turned toward the room.</summary>
        static bool Recorder(LevelBuildContext ctx)
        {
            RoomLayout room = Room(ctx, RecorderRoom, out Transform root);
            FixtureLayout crates = room?.fixtures?.Find(f => f.id.StartsWith("Crates_", StringComparison.Ordinal));
            if (crates == null) return false;
            float top = crates.center.y + crates.size.y * 0.5f;
            Vector3 corner = new Vector3(crates.center.x - crates.size.x * 0.5f + 0.32f, top, crates.center.z + crates.size.z * 0.5f - 0.3f);
            Vector3 toRoom = new Vector3(-corner.x, 0f, -corner.z).normalized;
            Transform props = PropsRoot(root);
            var go = Node(props, "Prop_TapeRecorder", corner, Quaternion.LookRotation(toRoom, Vector3.up));
            Transform r = go.transform;                        // local +z = the front (speaker, keys) toward the room
            Material body = Lit("RecorderBody", "#3E454C", 0.35f), trim = Lit("RecorderTrim", "#B7B9B3", 0.55f, 0.5f);
            Material grille = Lit("RecorderGrille", "#1E2226", 0.2f), keyMat = Lit("RecorderKey", "#9A9C97", 0.45f, 0.3f);
            Material window = Glass("CassetteWindow", new Color(0.25f, 0.22f, 0.20f, 0.45f), 0.92f, 1);
            Material reelMat = Lit("Reel", "#E9E5DA", 0.3f), tape = Lit("Tape", "#4A3324", 0.2f);
            const float W = 0.34f, Hb = 0.10f, D = 0.085f;
            Part(r, "Body", new Vector3(0f, Hb * 0.5f, 0f), new Vector3(W, Hb, D), Cube, body);
            Part(r, "TrimBand", new Vector3(0f, Hb * 0.5f, D * 0.5f + 0.0006f), new Vector3(W - 0.01f, 0.006f, 0.002f), Cube, trim);
            // speaker grille, left half of the front
            Part(r, "Grille", new Vector3(-W * 0.24f, Hb * 0.48f, D * 0.5f + 0.0012f), new Vector3(W * 0.42f, Hb * 0.72f, 0.002f), Cube, grille);
            for (int i = 0; i < 9; i++)
                Part(r, "Slot", new Vector3(-W * 0.24f, Hb * 0.2f + i * 0.0075f, D * 0.5f + 0.0026f), new Vector3(W * 0.38f, 0.0022f, 0.0015f), Cube, trim);
            // cassette door on the right: smoked window, two reels and the tape between them
            Vector3 cw = new Vector3(W * 0.22f, Hb * 0.52f, D * 0.5f);
            Part(r, "CassetteBack", cw + new Vector3(0f, 0f, -0.006f), new Vector3(0.11f, 0.062f, 0.002f), Cube, grille);
            var reels = new List<Transform>();
            foreach (float dx in new[] { -0.03f, 0.03f })
            {
                var reel = Node(r, "Reel", cw + new Vector3(dx, 0.004f, -0.004f), Quaternion.Euler(90f, 0f, 0f));
                Part(reel.transform, "Hub", Vector3.zero, new Vector3(0.022f, 0.002f, 0.022f), Cylinder, reelMat);
                Part(reel.transform, "Spoke", Vector3.zero, new Vector3(0.026f, 0.0025f, 0.004f), Cube, tape);
                Part(reel.transform, "Spoke", Vector3.zero, new Vector3(0.004f, 0.0025f, 0.026f), Cube, tape);
                Part(reel.transform, "Pack", new Vector3(0f, -0.0012f, 0f), new Vector3(dx < 0 ? 0.044f : 0.034f, 0.001f, dx < 0 ? 0.044f : 0.034f), Cylinder, tape);
                reels.Add(reel.transform);
            }
            Part(r, "Window", cw + new Vector3(0f, 0f, -0.001f), new Vector3(0.105f, 0.056f, 0.002f), Cube, window);
            // piano keys along the top front edge; the second from the left is PLAY (a green dot)
            Transform playKey = null;
            for (int i = 0; i < 6; i++)
            {
                var key = Node(r, i == 1 ? "PlayKey" : "Key", new Vector3(W * 0.08f + i * 0.022f, Hb + 0.006f, D * 0.5f - 0.016f));
                Part(key.transform, "Cap", Vector3.zero, new Vector3(0.019f, 0.012f, 0.03f), Cube, keyMat);
                if (i == 1)
                {
                    Part(key.transform, "Mark", new Vector3(0f, 0.0062f, 0.004f), new Vector3(0.008f, 0.0006f, 0.008f), Cube, Unlit("PlayMark", new Color(0.3f, 0.7f, 0.35f)));
                    playKey = key.transform;
                }
            }
            // carrying handle, telescopic aerial, the tape-run lamp
            Part(r, "HandleL", new Vector3(-W * 0.36f, Hb + 0.012f, 0f), new Vector3(0.008f, 0.024f, 0.012f), Cube, trim);
            Part(r, "HandleR", new Vector3(W * 0.36f, Hb + 0.012f, 0f), new Vector3(0.008f, 0.024f, 0.012f), Cube, trim);
            Part(r, "Handle", new Vector3(0f, Hb + 0.026f, 0f), new Vector3(W * 0.73f, 0.008f, 0.014f), Cube, trim);
            Part(r, "Aerial", new Vector3(W * 0.46f, Hb + 0.09f, -D * 0.3f), new Vector3(0.004f, 0.09f, 0.004f), Cylinder, trim, Quaternion.Euler(0f, 0f, -12f));
            Renderer lamp = Part(r, "Lamp", new Vector3(W * 0.42f, Hb * 0.82f, D * 0.5f + 0.0015f), new Vector3(0.006f, 0.006f, 0.003f), Cube, Lit("RecorderLamp", "#401512", 0.6f));
            Box(go, new Vector3(0f, Hb * 0.55f, 0f), new Vector3(W + 0.02f, Hb + 0.04f, D + 0.04f));
            var prop = go.AddComponent<SchoolTapeRecorder>();
            prop.RoomId = RecorderRoom;
            prop.Configure(playKey, reels.ToArray(), lamp);
            return true;
        }

        // ------------------------------------------------------------------------------------------ 5. taps (T5)

        public const string TapRoom = "Room_T5";

        /// <summary>
        /// T5's wash trough belongs to the interior dressing (SchoolDressing, "SchoolWashroom_T5": Tap_1..3 on the supply
        /// pipe, spout tip at (0, −0.07, 0.13) in the tap's frame, trough bottom 0.61 m). Each tap becomes interactive: its
        /// handle and lever move onto a pivot that turns, a stream and a ripple disc are added. Without the dressing
        /// (style override, older checkout) there is no trough and no tap.
        /// </summary>
        static int Taps(LevelBuildContext ctx)
        {
            RoomLayout room = Room(ctx, TapRoom, out Transform root);
            if (room == null) return 0;
            var taps = root.GetComponentsInChildren<Transform>(true).Where(x => x.name.StartsWith("Tap_", StringComparison.Ordinal)).ToList();
            if (taps.Count == 0) return 0;
            Transform props = PropsRoot(root);
            Material stream = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "WaterStream", "NullSpace/SHD_School_Water");
            stream.SetFloat("_Mode", 0f);
            Material ripple = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "WaterRipple", "NullSpace/SHD_School_Water");
            ripple.SetFloat("_Mode", 1f);
            EditorUtility.SetDirty(stream);
            EditorUtility.SetDirty(ripple);
            int built = 0;
            foreach (Transform tap in taps)
            {
                Transform handle = tap.Find("Handle"), lever = tap.Find("Lever");
                if (handle == null || lever == null) continue;
                var pivot = new GameObject("HandlePivot").transform;
                pivot.SetParent(tap, false);
                pivot.localPosition = new Vector3(0f, 0f, 0.04f);
                handle.SetParent(pivot, true);
                lever.SetParent(pivot, true);
                Vector3 tip = tap.TransformPoint(new Vector3(0f, -0.075f, 0.13f));
                Vector3 bottom = new Vector3(tip.x, root.TransformPoint(new Vector3(0f, 0.612f, 0f)).y, tip.z);
                var node = new GameObject($"Prop_{tap.name}");
                node.transform.SetParent(props, false);
                node.transform.position = tap.TransformPoint(new Vector3(0f, 0.01f, 0.07f));
                node.transform.rotation = tap.rotation;
                Box(node, Vector3.zero, new Vector3(0.1f, 0.12f, 0.16f));
                float len = tip.y - bottom.y;
                Renderer s = Part(node.transform, "Stream", node.transform.InverseTransformPoint((tip + bottom) * 0.5f), new Vector3(0.011f, len * 0.5f, 0.011f), Cylinder, stream);
                Renderer rp = Part(node.transform, "Ripple", node.transform.InverseTransformPoint(bottom + Vector3.up * 0.002f), new Vector3(0.13f, 0.0005f, 0.13f), Cylinder, ripple);
                s.enabled = rp.enabled = false;
                var prop = node.AddComponent<SchoolTap>();
                prop.RoomId = TapRoom;
                prop.Configure(pivot, new[] { s, rp });
                built++;
            }
            return built;
        }

        // ------------------------------------------------------------------------------------------ 6. dismissal bell (LOBBY)

        static bool DismissalBell(LevelBuildContext ctx)
        {
            RoomLayout lobby = Room(ctx, "Room_LOBBY", out Transform root);
            if (lobby == null) return false;
            Mesh housingMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/SchoolProps/SM_School_Bell_Housing.fbx");
            Mesh hammerMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/SchoolProps/SM_School_Bell_Hammer.fbx");
            if (housingMesh == null || hammerMesh == null) return false;

            Transform props = PropsRoot(root);
            GameObject go = Node(props, "SchoolDismissalBell", new Vector3(-1.62f, 1.40f, -6.92f));
            Box(go, new Vector3(0f, 0f, 0.04f), new Vector3(0.28f, 0.36f, 0.18f));
            Material bronze = Lit("BellBronze", "#B68D45", 0.58f, 0.78f);
            Material iron = Lit("BellIron", "#2C2E30", 0.35f, 0.85f);
            Material indicatorMat = GreyboxLevelStyle.GetOrCreateShaderMaterial(Prefix + "BellIndicator", "Universal Render Pipeline/Unlit");
            indicatorMat.SetColor("_BaseColor", new Color(0.26f, 0.24f, 0.24f, 1f));
            EditorUtility.SetDirty(indicatorMat);

            Renderer body = Part(go.transform, "BellHousing", Vector3.zero, Vector3.one, housingMesh, bronze);
            Renderer ind = Part(go.transform, "BellIndicator", new Vector3(0f, -0.07f, 0.025f), new Vector3(0.06f, 0.06f, 0.025f), Cube, indicatorMat);
            GameObject pivot = Node(go.transform, "BellHammerPivot", new Vector3(0f, 0.01f, 0.115f));
            Part(pivot.transform, "BellHammer", Vector3.zero, Vector3.one, hammerMesh, iron);

            GameObject pulseGo = Node(go.transform, "BellPulse", new Vector3(0f, 0.04f, 0.26f));
            Light pulse = pulseGo.AddComponent<Light>();
            pulse.type = LightType.Point;
            pulse.color = new Color(1f, 0.88f, 0.56f);
            pulse.range = 6f;
            pulse.intensity = 0f;
            pulse.shadows = LightShadows.None;
            pulse.enabled = false;

            var bell = go.AddComponent<NullSpace.Puzzles.SchoolDismissalBell>();
            bell.RoomId = "Room_LOBBY";
            bell.ConfigureParts(ind, pulse, pivot.transform);
            _ = body;
            return true;
        }
    }
}
