using System;
using System.Collections.Generic;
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
    }
}
