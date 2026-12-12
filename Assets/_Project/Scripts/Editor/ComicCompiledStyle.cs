using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 3 comic look v2 (ArtBible/Chapter3_Comic_Direction.md, concept G_1 / G_2): Comic_v1 plus rooms modelled
    /// in Blender by the comic room compiler (Tools/Blender/comic/compile_comic_room.py). Comic_v1 decorates the level
    /// unchanged; then every room that has a fresh compiled asset (Art/CompiledComic/&lt;levelId&gt;/&lt;roomId&gt;,
    /// manifest hash = level JSON + room + style + compiler scripts) shows the compiled shell (walls, dado, checker
    /// floor with tile joints, lit cream ceiling, skylight well, window frames with mullions, props, baked room-space light) instead
    /// of Comic_v1's real-time shell. A room without a fresh asset keeps Comic_v1.
    /// Gameplay renderers stay real-time with Comic_v1's look (membranes, sensors, beams, boxes, EXIT pad, nameplates);
    /// doors, hatches, fold panels and safety bands get the Comic_v3 treatment of <see cref="ComicDoorDecor"/> (wooden
    /// leaves, casings, paper fold sheets, a band that only shows when it flashes). Level-JSON Block fixtures with a
    /// "look" are drawn as furniture by the compiled shell (their plain box renderer is hidden; the collider stays).
    /// Chapter 3's style in Resources/Chapters.json (2026-11-13); NULLSPACE_STYLE_OVERRIDE can still force it per level.
    /// Presentation only: never a collider (LevelPresentationBuilder checks).
    /// </summary>
    public sealed class ComicCompiledStyle : ILevelStyle
    {
        public const string StyleName = "Comic_v2";
        public const string StyleVersion = "comic-compiled-1";          // = compile_comic_room.py STYLE_VERSION
        public const string CompiledFolder = "Assets/_Project/Art/CompiledComic";
        public const string ScriptsRoot = "Tools/Blender";
        /// <summary>= compile_comic_room.py ROOM_SCRIPTS (their text is part of the room hash).</summary>
        public static readonly string[] RoomScripts =
        {
            "comic/cgeom.py", "comic/compile_comic_room.py", "comic/cpalette.py", "comic/cprops.py", "hero/common.py", "hero/layout.py",
            "../../Assets/_Project/Data/Styles/LevelNumerals.json",   // the painted level numeral (2026-11-17)
            // framed pictures naming the rooms a player comes back to (2026-11-19)
            "comic/cpictures.py", "../../Assets/_Project/Data/Styles/ComicPictures.json",
        };
        /// <summary>= compile_comic_exterior.py EXTERIOR_SCRIPTS.</summary>
        public static readonly string[] ExteriorScripts = { "comic/cgeom.py", "comic/compile_comic_exterior.py", "comic/cpalette.py" };
        public const string ExteriorRootName = "ComicExterior";
        public const string ShellShader = "NullSpace/SHD_Comic_Compiled";
        public const string BandShader = "NullSpace/SHD_Comic_Band";
        public const string ShellName = "ComicShell";
        public const string MarkerPrefix = "Opening_";

        /// <summary>Comic_v1 renderers a compiled room replaces (gameplay renderers are never in this list).</summary>
        static bool Replaced(Renderer r)
        {
            string n = r.name;
            if (n.EndsWith("_Glass", StringComparison.Ordinal)) return false;
            if (n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
                || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal)) return true;
            if (n == "Comic_SkylightCut" || n == "Comic_SkylightSky") return true;
            if (n.StartsWith("Window_", StringComparison.Ordinal) && n.Contains("_Frame")) return true;
            // aperture cuts of the shell (GreyboxRoomSolver.AddAperture: Aperture_<id>_<piece>_<i>)
            if (n.StartsWith("Aperture_", StringComparison.Ordinal)
                && (n.Contains("_Wall_") || n.Contains("_Floor") || n.Contains("_Ceiling"))) return true;
            return false;
        }

        readonly ComicLevelStyle m_Inner;

        public ComicCompiledStyle(ComicLevelStyle inner) => m_Inner = inner;
        internal ComicLevelStyle Inner => m_Inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            int doors = ComicDoorDecor.Apply(ctx, m_Inner.Mat);
            // open films show the partner room (chapter 1's through-view), captured with the comic renderer (ink lines)
            ThroughViewSetup.Install(ctx, ThroughViewSetup.Material(ComicLevelStyle.MaterialPrefix + "MembraneView", ThroughViewSetup.Comic),
                ComicLevelStyle.EnsureComicRenderer());
            var (shafts, sensors) = ComicBeamDecor.Apply(ctx, m_Inner);
            var compiled = new List<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior) continue;
                if (!ComicCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, out ComicCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[ComicCompiledStyle] {ctx.Level.levelId}/{room.roomId}: {why}; Comic_v1 room kept.");
                    continue;
                }
                if (Apply(ctx.Rooms[room.roomId], ctx.Level.levelId, room, asset))
                {
                    compiled.Add(room.roomId);
                    // the real-time shaft follows the skylight the compiler placed (Comic_v4: kept off door approaches)
                    Transform geometry = ctx.Rooms[room.roomId].Find(GreyboxRoomBuilder.GeometryName);
                    if (asset.Skylight.HasValue) m_Inner.MoveSkylightShaft(geometry, room, asset.Skylight.Value);
                    else ComicLevelStyle.RemoveSkylightShaft(geometry);   // no valid spot: no decorative shaft here
                }
            }
            int marks = ComicLandingMarks.Apply(ctx, m_Inner.Mat("Plate"));
            int plinths = RestylePlainBlocks(ctx);
            bool exterior = ApplyExterior(ctx.Level.levelId);
            if (compiled.Count > 0) RestyleLettering(ctx);
            Debug.Log($"[ComicCompiledStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}], exterior {exterior}, {doors} wooden doors, {shafts} beam systems, {sensors} sensor rings, {plinths} plain blocks restyled, {marks} landing frames");
        }

        /// <summary>
        /// Comic_v4: Block fixtures without a furniture look (ledges, ridges: architecture, not furniture) read as part of
        /// the room: cream sides with the teal dado band up to the room's dado height (a flat brown slab read as a prop).
        /// Their collider is untouched.
        /// </summary>
        int RestylePlainBlocks(LevelBuildContext ctx)
        {
            int n = 0;
            // Comic_v4 gap 4: the wall cream with a low shade threshold, so the vertical sides read like the (baked, lit)
            // walls instead of the grey-lavender shade tone
            Material plinth = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "PlinthCream", ComicLevelStyle.ToonShader);
            plinth.CopyPropertiesFromMaterial(m_Inner.Mat("WallCream"));
            plinth.SetFloat("_ShadeThreshold", -0.6f);
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                foreach (FixtureLayout f in room.fixtures)
                {
                    if (f.HasLook || f.IsSensor || f.IsTray) continue;
                    Transform block = geometry != null ? geometry.Find($"Fixture_{f.id}") : null;
                    if (block == null || !block.TryGetComponent(out MeshRenderer mr) || !block.TryGetComponent(out MeshFilter mf)) continue;
                    Mesh split = ComicLevelStyle.ComicPartRenderer.WallMesh(
                        new BoxSpec(block.name, GreyboxPart.Fixture, block.localPosition, block.localScale));
                    if (split != null) mf.sharedMesh = split;
                    mr.sharedMaterial = plinth;
                    // the toon shader ignores receiveShadows: a casting block self-shadows its sides into the shade tone
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    n++;
                }
            }
            return n;
        }

        /// <summary>The compiled desert (Exterior.fbx, level space) under a root at the world origin; no colliders.</summary>
        static bool ApplyExterior(string levelId)
        {
            string folder = $"{CompiledFolder}/{levelId}/Exterior";
            if (!File.Exists($"{folder}/manifest.json")) return false;
            string hash = JsonUtility.FromJson<ComicCompiledRoom.ManifestData>(File.ReadAllText($"{folder}/manifest.json")).hash;
            if (hash != ComicCompiledRoom.ExteriorHashOf($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"))
            {
                Debug.LogWarning($"[ComicCompiledStyle] {levelId}: stale exterior (re-run compile_level.sh); none shown.");
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Exterior.fbx");
            if (model == null) return false;
            MeshFilter[] parts = model.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter body = parts.FirstOrDefault(p => p.name == "Exterior");
            if (body == null) return false;
            Matrix4x4 fix = AxisFix(parts, new List<(MeshFilter, Vector3)>(), out float err);
            if (err > 0.05f) { Debug.LogWarning($"[ComicCompiledStyle] {levelId}: exterior axis markers off by {err:F3} m; none shown."); return false; }
            var go = new GameObject(ExteriorRootName);
            SetLocal(go.transform, fix * LocalOf(body));
            go.AddComponent<MeshFilter>().sharedMesh = body.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{ComicLevelStyle.MaterialPrefix}Compiled_Exterior", ShellShader);
            mat.SetTexture("_LightMask", Texture2D.whiteTexture);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return true;
        }

        /// <summary>
        /// FBX axis fix-up: the rotation (+ mirror) that puts every reference marker where it belongs, including the two
        /// axis markers (Axis_X at (1, 0.5, 0), Axis_Z at (0, 0.5, 1)) that make it unambiguous. err = worst miss (m).
        /// </summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, List<(MeshFilter marker, Vector3 reference)> references, out float bestErr)
        {
            foreach (var (axisName, expected) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter axis = parts.FirstOrDefault(p => p.name == axisName);
                if (axis != null) references.Add((axis, expected));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = float.MaxValue;
            foreach (float mirror in new[] { 1f, -1f })
            foreach (int tilt in new[] { 0, -90, 90 })
            foreach (int turn in new[] { 0, 90, 180, 270 })
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(tilt, 0f, 0f),
                    new Vector3(mirror, 1f, 1f));
                float err = 0f;
                foreach (var (marker, reference) in references)
                    err = Mathf.Max(err, (m.MultiplyPoint3x4(LocalOf(marker).MultiplyPoint3x4(marker.sharedMesh.bounds.center)) - reference).magnitude);
                if (err < bestErr - 1e-4f) { bestErr = err; best = m; }
            }
            if (references.Count == 0) bestErr = float.MaxValue;
            return best;
        }

        public const string GlyphsPath = CompiledFolder + "/_Glyphs/ComicGlyphs.json";
        public const string GlyphObjectName = "ComicGlyphs";
        public const float NameCap = 0.26f, LinkCap = 0.15f, PlateDepth = 0.016f;

        /// <summary>
        /// Concept plates (G_1 / G_2 "H-1"): bold dark letters on a cream board sized to the text, the board's outline
        /// inked by the comic edge pass (its id differs from the wall); letters share the board's id (no line round each
        /// letter). The EXIT pad gets the same bold letters. TextMeshes stay the text source (ComicGlyphText).
        /// </summary>
        void RestyleLettering(LevelBuildContext ctx)
        {
            var set = AssetDatabase.LoadAssetAtPath<TextAsset>(GlyphsPath);
            if (set == null) { Debug.LogWarning($"[ComicCompiledStyle] {GlyphsPath} missing: Comic_v1 lettering kept."); return; }
            Material plate = m_Inner.Mat("Plate");
            Material letter = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "PlateLetter", ComicLevelStyle.ToonShader);
            letter.CopyPropertiesFromMaterial(plate);
            letter.SetColor("_BaseColor", ComicLevelStyle.Letter);
            letter.SetColor("_AltColor", ComicLevelStyle.Letter);
            Material pad = m_Inner.Mat("ExitPad");
            Material exitLetter = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "ExitLetter", ComicLevelStyle.ToonShader);
            exitLetter.CopyPropertiesFromMaterial(pad);
            exitLetter.SetColor("_BaseColor", ComicLevelStyle.ExitLetter);
            exitLetter.SetColor("_AltColor", ComicLevelStyle.ExitLetter);
            exitLetter.SetFloat("_Unlit", 1f);
            // the arrow gets its own outline (Comic_v4 polish): an id below the pad's, so the edge pass draws the line on the
            // pad side of the boundary and the slim shaft keeps its fill (the plate id: plates never touch the pad)
            Material exitArrow = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "ExitArrow", ComicLevelStyle.ToonShader);
            exitArrow.CopyPropertiesFromMaterial(exitLetter);
            exitArrow.SetFloat("_ComicId", plate.GetFloat("_ComicId"));
            exitArrow.SetFloat("_AltId", plate.GetFloat("_ComicId"));

            foreach (DoorNameplate np in UnityEngine.Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform name = np.transform.Find(GreyboxRoomBuilder.NameplateNameLine);
                Transform link = np.transform.Find(GreyboxRoomBuilder.NameplateLinkLine);
                Transform board = np.transform.Find(NameplateDecor.StylePlateName) ?? np.transform.Find(NameplateDecor.BoardName);
                if (name == null || link == null || board == null || !name.gameObject.activeSelf) continue;
                float centre = (name.localPosition.y + link.localPosition.y) * 0.5f;
                name.localPosition = new Vector3(name.localPosition.x, centre + 0.11f, name.localPosition.z);
                link.localPosition = new Vector3(link.localPosition.x, centre - 0.15f, link.localPosition.z);
                float w = Mathf.Max(Glyphs(name, set, NameCap, letter), Glyphs(link, set, LinkCap, letter));
                board.localPosition = new Vector3(0f, centre - 0.01f, 0.012f);
                board.localScale = new Vector3(Mathf.Max(0.8f, w + 0.32f), 0.62f, PlateDepth);
                board.GetComponent<Renderer>().sharedMaterial = plate;
                if (ctx.Level.levelId == "Level_C3_T1_FirstCrease" &&
                    Environment.GetEnvironmentVariable("NULLSPACE_CH3_BOARDS_OFF") != "1")
                    ChapterBoardSurface.Fit(board, "SM_NSW_C3_FoldedPaperPlate", (source, i) =>
                    {
                        string n=source!=null?source.name:"";
                        Color tint = n.Contains("Paper") ? new Color32(230,217,198,255) :
                                     n.Contains("Ivory") ? new Color32(247,233,209,255) :
                                     n.Contains("Concrete") ? new Color32(164,141,131,255) :
                                     new Color32(110,91,85,255);
                        var res=GreyboxLevelStyle.GetOrCreateShaderMaterial(
                            ComicLevelStyle.MaterialPrefix+"FoldedBoard_"+i,ComicLevelStyle.ToonShader);
                        res.CopyPropertiesFromMaterial(plate);
                        res.SetColor("_BaseColor",tint);
                        res.SetColor("_AltColor",tint);
                        EditorUtility.SetDirty(res);
                        return res;
                    });
            }
            foreach (var (_, _, zone) in ctx.Goals)
            {
                Transform label = zone.transform.Find("ExitLabel");
                if (label == null || !label.TryGetComponent(out TextMesh _)) continue;
                Glyphs(label, set, 0.4f, exitLetter, 0f);
                // concept G_2: an arrow above the letters (the letters move down to make room)
                Transform glyphs = label.Find(GlyphObjectName);
                if (glyphs != null) glyphs.localPosition += new Vector3(0f, -0.22f, 0f);
                var arrow = new GameObject(ExitArrowName);
                arrow.transform.SetParent(label, false);
                arrow.AddComponent<MeshFilter>().sharedMesh = ExitArrowMesh();
                var ar = arrow.AddComponent<MeshRenderer>();
                ar.sharedMaterial = exitArrow;
                ar.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        public const string ExitArrowName = "ComicExitArrow";
        static Mesh s_ExitArrow;

        /// <summary>A flat arrow in the label's text plane (x right, y up the text, facing -z), above the letters.</summary>
        static Mesh ExitArrowMesh()
        {
            if (s_ExitArrow != null) return s_ExitArrow;
            const float y0 = 0.08f, y1 = 0.44f, tip = 0.7f, shaft = 0.035f, head = 0.15f;
            var v = new List<Vector3>
            {
                new Vector3(-shaft, y0, 0f), new Vector3(shaft, y0, 0f), new Vector3(shaft, y1, 0f), new Vector3(-shaft, y1, 0f),
                new Vector3(-head, y1, 0f), new Vector3(head, y1, 0f), new Vector3(0f, tip, 0f),
            };
            s_ExitArrow = new Mesh { name = "Comic_ExitArrow" };
            s_ExitArrow.SetVertices(v);
            s_ExitArrow.SetNormals(Enumerable.Repeat(Vector3.back, v.Count).ToList());
            s_ExitArrow.SetColors(Enumerable.Repeat(new Color(0f, 0f, 0f, 1f), v.Count).ToList());
            // both windings: the label's handedness is not worth betting on
            s_ExitArrow.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 0, 1, 2, 0, 2, 3, 4, 5, 6 }, 0);
            s_ExitArrow.RecalculateBounds();
            return s_ExitArrow;
        }

        /// <summary>Hides a TextMesh and draws its text with the bold glyph set (child, just in front of the board).</summary>
        static float Glyphs(Transform line, TextAsset set, float cap, Material mat, float z = 0.0035f)
        {
            var text = line.GetComponent<TextMesh>();
            line.GetComponent<MeshRenderer>().enabled = false;
            // the hidden TextMesh is only the text source now; keep DoorLabelsTests colour contract (Board=Ivory, StylePlate=Navy)
            if (line.parent != null && line.parent.Find(NameplateDecor.BoardName) != null) text.color = NullSpace.Core.NullSpacePalette.Ivory;
            else if (line.parent != null && line.parent.Find(NameplateDecor.StylePlateName) != null) text.color = NullSpace.Core.NullSpacePalette.Navy;
            var go = new GameObject(GlyphObjectName);
            go.transform.SetParent(line, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var g = go.AddComponent<NullSpace.Rendering.ComicGlyphText>();
            g.Configure(set, text, cap);
            return g.Width;
        }

        // Keep the print in the shell's local frame, including the importer's FBX axis correction.
        // A renderer can rotate or move between portals without having to update these rows.
        public static void BindPrint(Material material, Matrix4x4 meshToRoom, Vector3 size)
        {
            material.SetVector("_PrintX", meshToRoom.GetRow(0));
            material.SetVector("_PrintY", meshToRoom.GetRow(1));
            material.SetVector("_PrintZ", meshToRoom.GetRow(2));
            material.SetVector("_PrintBox", new Vector4(size.x * .5f, size.y, size.z * .5f, 1f));
        }

        static bool Apply(Transform root, string levelId, RoomLayout room, ComicCompiledRoom asset)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
            MeshFilter[] parts = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter shell = parts.FirstOrDefault(p => p.name == "Shell");
            List<MeshFilter> markers = parts.Where(p => p.name.StartsWith(MarkerPrefix, StringComparison.Ordinal)).ToList();
            if (shell == null || markers.Count == 0)
            {
                Debug.LogWarning($"[ComicCompiledStyle] {room.roomId}: Room.fbx has no Shell / opening markers; Comic_v1 room kept.");
                return false;
            }
            var references = new List<(MeshFilter marker, Vector3 reference)>();
            foreach (MeshFilter m in markers)
            {
                string id = m.name.Substring(MarkerPrefix.Length);
                Transform s = sockets != null ? sockets.Find(id) : null;
                DoorLayout door = room.doors.Find(d => d.socketId == id);
                if (s == null || door == null) continue;
                Vector3 world = s.position + s.up * (door.height * 0.5f) - s.forward * (room.wallThickness * 0.5f + 0.01f);
                references.Add((m, geometry.InverseTransformPoint(world)));
            }
            int openings = references.Count;
            Matrix4x4 best = AxisFix(parts, references, out float bestErr);
            if (openings == 0 || bestErr > 0.05f)
            {
                Debug.LogWarning($"[ComicCompiledStyle] {room.roomId}: openings do not match the sockets (worst {bestErr:F3} m over {references.Count}); Comic_v1 room kept.");
                return false;
            }

            int hidden = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (Replaced(r)) { r.enabled = false; hidden++; }

            // furniture: the compiled room draws a model inside each listed Block's box; the Block's plain box renderer
            // goes (its collider, under Collision, is gameplay and stays)
            int furniture = 0;
            foreach (string id in asset.Furniture ?? Array.Empty<string>())
            {
                Transform block = geometry.Find($"Fixture_{id}");
                if (block != null && block.TryGetComponent(out Renderer br)) { br.enabled = false; furniture++; }
            }

            var go = new GameObject(ShellName);
            go.transform.SetParent(geometry, false);
            SetLocal(go.transform, best * LocalOf(shell));
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = shell.sharedMesh;
            if (levelId == "Level_C3_T1_FirstCrease" && room.roomId == "Room_P")
                ShiftFirstCreaseMullion(filter);
            var renderer = go.AddComponent<MeshRenderer>();
            var finish = asset.CreateMaterial();
            BindPrint(finish, Matrix4x4.TRS(go.transform.localPosition, go.transform.localRotation, go.transform.localScale), room.size);
            renderer.sharedMaterial = finish;
            renderer.shadowCastingMode = ShadowCastingMode.Off;   // closed rooms: the world key light must still reach real-time objects
            renderer.receiveShadows = true;
            Debug.Log($"[ComicCompiledStyle] {room.roomId}: compiled shell ({shell.sharedMesh.triangles.Length / 3} tris), axis fix {best.rotation.eulerAngles} x{best.lossyScale.x}, worst opening error {bestErr:F3} m, {hidden} Comic_v1 renderers hidden, {furniture} furniture blocks drawn by the shell");
            return true;
        }

        // Window trim is part of the compiled visual mesh. Move only this bar's eight corners on a
        // scene-owned copy; the opening, glass collider, light atlas and discovery ray stay unchanged.
        static void ShiftFirstCreaseMullion(MeshFilter filter)
        {
            const float barHalf = 0.03f, tolerance = 0.001f;
            const float centreX = -2f, centreZ = 4.125f, sill = 0.8f, head = 3.2f;
            const float shift = 0.36f; // east: clear the sightline arriving from the player's left
            Mesh source = filter.sharedMesh;
            Vector3[] vertices = source.vertices;
            Transform mesh = filter.transform;
            var toRoom = Matrix4x4.TRS(mesh.localPosition, mesh.localRotation, mesh.localScale);
            Vector3 delta = toRoom.inverse.MultiplyVector(Vector3.right * shift);
            int cornerMask = 0;
            for (int index = 0; index < vertices.Length; index++)
            {
                Vector3 p = toRoom.MultiplyPoint3x4(vertices[index]);
                if (Mathf.Abs(Mathf.Abs(p.x - centreX) - barHalf) > tolerance ||
                    Mathf.Abs(Mathf.Abs(p.z - centreZ) - barHalf) > tolerance ||
                    Mathf.Min(Mathf.Abs(p.y - sill), Mathf.Abs(p.y - head)) > tolerance) continue;
                int corner = (p.x > centreX ? 1 : 0) | (p.z > centreZ ? 2 : 0) | (p.y > sill + tolerance ? 4 : 0);
                cornerMask |= 1 << corner;
                vertices[index] += delta;
            }
            if (cornerMask != 0xff)
            {
                Debug.LogWarning("[ComicCompiledStyle] First Crease P window mullion no longer matches its authored profile; trim kept.");
                return;
            }
            Mesh copy = UnityEngine.Object.Instantiate(source);
            copy.name = "ComicShell_FirstCrease_ClearSightline";
            copy.vertices = vertices;
            copy.RecalculateBounds();
            filter.sharedMesh = copy;
        }

        static Matrix4x4 LocalOf(MeshFilter f)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (Transform t = f.transform; t != null && t.parent != null; t = t.parent)
                m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            return m;
        }

        /// <summary>TRS from a matrix that may be mirrored (negative determinant: the mirror goes into scale.x).</summary>
        static void SetLocal(Transform t, Matrix4x4 m)
        {
            t.localPosition = m.GetColumn(3);
            if (m.determinant < 0f)
            {
                Matrix4x4 u = m * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
                t.localRotation = u.rotation;
                Vector3 sc = u.lossyScale;
                t.localScale = new Vector3(-sc.x, sc.y, sc.z);
            }
            else
            {
                t.localRotation = m.rotation;
                t.localScale = m.lossyScale;
            }
        }
    }

    /// <summary>One compiled comic room on disk: manifest + model + light mask, validated against the current inputs.</summary>
    public sealed class ComicCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D LightMask;
        public string Hash;
        /// <summary>Block fixture ids the compiled shell draws as furniture (manifest "furniture").</summary>
        public string[] Furniture;
        /// <summary>The compiled skylight's centre (room-local x, z), or null when the room has none.</summary>
        public Vector2? Skylight;

        public static string FolderOf(string levelId, string roomId) => $"{ComicCompiledStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with why == null when the room simply has no compiled asset.</summary>
        public static bool TryLoad(string levelId, string roomId, out ComicCompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string folder = FolderOf(levelId, roomId);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            var manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath));
            string expected = HashOf($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json", roomId);
            if (manifest.hash != expected)
            {
                why = $"stale compiled room (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run Tools/Blender/comic/compile_level.sh";
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Room.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.png");
            if (model == null || light == null) { why = "manifest without Room.fbx / Light.png"; return false; }
            room = new ComicCompiledRoom { Folder = folder, Model = model, LightMask = light, Hash = manifest.hash, Furniture = manifest.furniture,
                Skylight = manifest.skylight != null && manifest.skylight.Length == 2 ? new Vector2(manifest.skylight[0], manifest.skylight[1]) : (Vector2?)null };
            return true;
        }

        public Material CreateMaterial()
        {
            string level = Path.GetFileName(Path.GetDirectoryName(Folder));
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{ComicLevelStyle.MaterialPrefix}Compiled_{level}_{Path.GetFileName(Folder)}",
                ComicCompiledStyle.ShellShader);
            mat.SetTexture("_LightMask", LightMask);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        static byte[] Lf(string path) => Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n", "\n"));

        /// <summary>= compile_comic_room.py room_hash: sha256(level JSON (LF) \n roomId \n style \n script version).</summary>
        public static string HashOf(string levelJsonPath, string roomId) => HashOf(levelJsonPath, roomId, ComicCompiledStyle.RoomScripts);

        /// <summary>= compile_comic_exterior.py ext_hash.</summary>
        public static string ExteriorHashOf(string levelJsonPath) => HashOf(levelJsonPath, "Exterior", ComicCompiledStyle.ExteriorScripts);

        static string HashOf(string levelJsonPath, string roomId, string[] scripts)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>(Lf(levelJsonPath));
            data.AddRange(Encoding.UTF8.GetBytes($"\n{roomId}\n{ComicCompiledStyle.StyleVersion}\n{ScriptVersion(scripts)}"));
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        public static string ScriptVersion(string[] scripts)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>();
            foreach (string rel in scripts)
            {
                data.AddRange(Encoding.UTF8.GetBytes(Path.GetFileName(rel) + "\n"));
                data.AddRange(Lf($"{ComicCompiledStyle.ScriptsRoot}/{rel}"));
                data.Add((byte)'\n');
            }
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
            public string[] furniture;
            /// <summary>Skylight centre (room-local x, z) the compiler chose, or empty: no skylight.</summary>
            public float[] skylight;
        }
    }

    /// <summary>Import settings for compiled comic rooms: no materials / colliders, file normals, linear one-channel BC4
    /// light masks.</summary>
    public sealed class ComicCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(ComicCompiledStyle.CompiledFolder + "/", StringComparison.Ordinal);

        void OnPreprocessModel()
        {
            if (!Compiled) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.addCollider = false;
            mi.isReadable = false;
            mi.weldVertices = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.generateSecondaryUV = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = false;
        }

        /// <summary>
        /// Design thresholds of the baked light mask (SHD_Comic_Compiled: lit = key above 0.12 OR lamp above 0.5).
        /// </summary>
        public const float KeyThreshold = 0.12f, LampThreshold = 0.5f;

        /// <summary>Bumped when the light-mask encoding changes, so every compiled mask is re-imported.</summary>
        public override uint GetVersion() => 2;

        static bool IsLightMask(string path) => path.EndsWith("/Light.png", StringComparison.Ordinal);

        void OnPreprocessTexture()
        {
            if (!Compiled) return;
            var ti = (TextureImporter)assetImporter;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            if (!IsLightMask(assetPath)) return;
            // One channel (see OnPostprocessTexture) → BC4, 4 bits per texel: half of BC7 / BC5 at the same resolution.
            TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
            ps.overridden = true;
            ps.maxTextureSize = 4096;
            ps.format = TextureImporterFormat.BC4;
            ps.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(ps);
        }

        /// <summary>
        /// The shader only needs "key above its threshold OR lamp above its threshold", so the light mask's R (key) and
        /// G (lamp) are folded into one channel whose 0.5 level is exactly that boundary: each channel is remapped
        /// piecewise-linearly so its threshold lands on 0.5, then the larger one is kept. Linear on either side of the
        /// boundary, so the shader's one-pixel anti-aliasing of the 0.5 crossing (fwidth) draws the same edge.
        /// Runs per mip level, after Unity filtered the mips from the source RG and before it compresses.
        /// </summary>
        void OnPostprocessTexture(Texture2D texture)
        {
            if (!Compiled || !IsLightMask(assetPath)) return;
            for (int mip = 0; mip < texture.mipmapCount; mip++)
            {
                Color32[] px = texture.GetPixels32(mip);
                for (int i = 0; i < px.Length; i++)
                {
                    byte v = FoldLightMask(px[i].r, px[i].g);
                    px[i] = new Color32(v, v, v, 255);
                }
                texture.SetPixels32(px, mip);
            }
            texture.Apply(updateMipmaps: false);
        }

        /// <summary>One-channel light mask value (0..255): above 127.5 ⇔ key &gt; <see cref="KeyThreshold"/> or lamp &gt;
        /// <see cref="LampThreshold"/>.</summary>
        public static byte FoldLightMask(byte key, byte lamp)
        {
            float v = Math.Max(Remap(key / 255f, KeyThreshold), Remap(lamp / 255f, LampThreshold));
            return (byte)Math.Round(Math.Clamp(v, 0f, 1f) * 255f);
        }

        static float Remap(float v, float threshold) =>
            v <= threshold ? 0.5f * v / threshold : 0.5f + 0.5f * (v - threshold) / (1f - threshold);
    }
}
