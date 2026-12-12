using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 7 formal art (Opera_v1, Documentation/Architecture/C7_Opera_Compiled_Contract.md): Greybox first (so every
    /// ch7 gameplay look - C7GreyboxDressing's emblems and foyer, the stage-cue / finale / backstage passes run by the
    /// generator - is unchanged), then every room with a fresh compiled asset (Art/CompiledOpera/&lt;levelId&gt;/&lt;roomId&gt;:
    /// Room.fbx + Light.exr + manifest.json, made by Tools/Blender/ch7/opera/compile_level.sh) gets the Blender-compiled
    /// shell and the Greybox shell renderers it replaces are hidden. Freshness = the manifest hash equals what
    /// Tools/Blender/ch7/opera/ohash.py says now (the one implementation of the hash, contract §4). A room without a fresh
    /// asset keeps the Greybox look and warns. Renderers and lights only: no colliders (Decorate checks).
    /// </summary>
    public sealed class OperaLevelStyle : ILevelStyle
    {
        public const string StyleName = "Opera_v1";
        public const string CompiledFolder = "Assets/_Project/Art/CompiledOpera";
        public const string ScriptsFolder = "Tools/Blender/ch7/opera";
        public const string HashScript = ScriptsFolder + "/ohash.py";
        public const string ShellShader = "NullSpace/SHD_C7_Compiled";
        public const string MaterialPrefix = "MAT_Art_C7Opera_";   // generated (MAT_Art_* is git-ignored)
        public const string ShellName = "OperaShell";
        public static readonly string[] Parts = { "Shell", "Glass", "Emissive", "Vista" };

        readonly ILevelStyle m_Inner;

        public OperaLevelStyle(ILevelStyle inner) => m_Inner = inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            Dictionary<string, string> hashes = CurrentHashes(ctx.Level.levelId, out string hashError);
            var compiled = new List<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                if (!OperaCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, hashes, hashError, out OperaCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[OperaLevelStyle] {ctx.Level.levelId}/{room.roomId}: {why}; Greybox room kept.");
                    continue;
                }
                if (Apply(root, room, asset)) compiled.Add(room.roomId);
            }
            int vistas = HideCoveredVistas(ctx, compiled);
            int spots = DressFollowSpots(ctx);
            int restyled = RestyleRuntime(ctx, compiled);
            Debug.Log($"[OperaLevelStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}], {restyled} runtime parts restyled, {vistas} stand-in vistas hidden, {spots} follow spots dressed");
        }

        /// <summary>True once <see cref="Apply"/> has put a compiled shell into this room.</summary>
        public static bool IsCompiled(Transform roomRoot) =>
            roomRoot != null && roomRoot.Find($"{GreyboxRoomBuilder.GeometryName}/{ShellName}") != null;

        /// <summary>A room's Vista is a stand-in for the space seen through its windows (the boxes' rough stalls). Once
        /// the room it stands in for is compiled itself, the stand-in would sit inside the real room, so it goes: the
        /// Vista's bounds centre lies inside another compiled room's shell bounds. A neighbour falling back to greybox
        /// keeps the stand-in.</summary>
        static int HideCoveredVistas(LevelBuildContext ctx, List<string> compiled)
        {
            var shells = new List<(string id, Bounds bounds)>();
            foreach (string id in compiled)
                if (ctx.Rooms.TryGetValue(id, out Transform root) &&
                    root.Find($"{GreyboxRoomBuilder.GeometryName}/{ShellName}/Shell") is Transform s &&
                    s.TryGetComponent(out Renderer r))
                    shells.Add((id, r.bounds));
            int n = 0;
            foreach (string id in compiled)
            {
                if (!ctx.Rooms.TryGetValue(id, out Transform root)) continue;
                Transform vista = root.Find($"{GreyboxRoomBuilder.GeometryName}/{ShellName}/Vista");
                if (vista == null || !vista.TryGetComponent(out Renderer vr)) continue;
                foreach ((string other, Bounds b) in shells)
                {
                    if (other == id || !b.Contains(vr.bounds.center)) continue;
                    vr.enabled = false;
                    Debug.Log($"[OperaLevelStyle] {id}: Vista hidden, {other} is compiled");
                    n++;
                    break;
                }
            }
            return n;
        }

        public const string FollowSpotModel = "Assets/_Project/Art/Chapter7/OperaKit/m2b/SM_C7_FollowSpot.fbx";
        const string FollowSpotTextures = "Assets/_Project/Art/Chapter7/OperaKit/m2b/T_C7_m2b_FollowSpot_";

        /// <summary>M2b: the follow spots (LevelGameplayBuilder.Ch7Spot: <c>_Base</c>, <c>_Head/_Lamp</c>, <c>_Head/_Lens</c>)
        /// take the theatre lamp's meshes. The model's three parts all pivot on the head's turning centre, so each
        /// renderer goes to the origin of its parent at scale 1; names, the head pivot, the lens material, the hanger,
        /// the port rims and the collider stay as built.</summary>
        static int DressFollowSpots(LevelBuildContext ctx)
        {
            var spots = new List<Transform>();
            foreach (Transform room in ctx.Rooms.Values)
                foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("FollowSpot_", StringComparison.Ordinal) && t.GetComponent<BoxCollider>() != null) spots.Add(t);
            if (spots.Count == 0) return 0;
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(FollowSpotModel);
            if (model == null) { Debug.LogWarning($"[OperaLevelStyle] {FollowSpotModel} missing; greybox follow spots kept."); return 0; }
            Mesh Part(string n) => model.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == n)?.sharedMesh;
            Mesh baseMesh = Part("Base"), lampMesh = Part("Lamp"), lensMesh = Part("Lens");
            if (baseMesh == null || lampMesh == null || lensMesh == null) { Debug.LogWarning("[OperaLevelStyle] follow spot model lacks Base / Lamp / Lens"); return 0; }
            Material body = Lit("FollowSpot", Color.white, 0.5f);
            body.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FollowSpotTextures + "Base.png"));
            body.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FollowSpotTextures + "N.png"));
            body.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FollowSpotTextures + "Mask.png"));
            body.EnableKeyword("_NORMALMAP");
            body.EnableKeyword("_METALLICSPECGLOSSMAP");
            body.SetFloat("_Metallic", 1f);
            body.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(body);
            int n = 0;
            foreach (Transform spot in spots)
            {
                string id = spot.name;
                n += Swap(spot.Find(id + "_Base"), baseMesh, body);
                n += Swap(spot.Find($"{id}_Head/{id}_Lamp"), lampMesh, body);
                n += Swap(spot.Find($"{id}_Head/{id}_Lens"), lensMesh, null);
            }
            return n > 0 ? spots.Count : 0;
        }

        static int Swap(Transform part, Mesh mesh, Material material)
        {
            if (part == null || !part.TryGetComponent(out MeshFilter filter)) return 0;
            filter.sharedMesh = mesh;
            part.localPosition = Vector3.zero;
            part.localRotation = Quaternion.identity;
            part.localScale = Vector3.one;
            if (material != null) part.GetComponent<Renderer>().sharedMaterial = material;
            return 1;
        }

        // ------------------------------------------------------------------------------------------ runtime parts

        public const string PlaqueName = NameplateDecor.StylePlateName;
        static readonly Color Lacquer = Hex("#B3201B"), FixedLacquer = Hex("#1C2233"), Walnut = Hex("#3A2518"), Brass = Hex("#B08A4A");
        /// <summary>Warm ivory letters on the walnut plaque (DoorLabelsTests checks it).</summary>
        public static readonly Color PlaqueText = Hex("#EADBB8");

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        static Material Lit(string name, Color colour, float smoothness, float metallic = 0f)
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.SetColor("_BaseColor", colour);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The runtime-built door frames, window frames, glass and nameplates of the compiled rooms take the
        /// theatre's materials: the reconfigurable red stays the most saturated thing on screen (a glossy lacquer), the
        /// fixed navy becomes a near-black blue lacquer, window frames walnut, glass clear; nameplates get a walnut plaque
        /// with a brass edge and warm ivory letters (NameplateDecor then skips its greybox board). Material swaps only:
        /// runtime look-ups by name and colour flashes (Renderer.material) keep working.</summary>
        static int RestyleRuntime(LevelBuildContext ctx, List<string> compiled)
        {
            if (compiled.Count == 0) return 0;
            Material red = Lit("ReconfigurableLacquer", Lacquer, 0.62f);
            Material navy = Lit("FixedLacquer", FixedLacquer, 0.5f);
            Material walnut = Lit("WindowWalnut", Walnut, 0.42f);
            Material brass = Lit("PlaqueBrass", Brass, 0.55f, 0.85f);
            Material glass = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Glass", GreyboxLevelStyle.GlassShader);
            // a box window has a pane on each side (the box's and the stalls'): keep each nearly clear (M2 review: haze)
            glass.SetColor("_BaseColor", new Color(0.88f, 0.9f, 0.95f, 0.015f));
            glass.SetColor("_RimColor", new Color(0.95f, 0.9f, 0.8f, 0.05f));
            glass.SetColor("_StreakColor", new Color(1f, 1f, 1f, 0.03f));
            EditorUtility.SetDirty(glass);
            // M2 review: door films. Connected = a dim gilt veil over the partner room (thin warm edge, clear up close)
            // instead of the greybox peach; sealed = a dark walnut leaf. Whole level (the films are graph-wide).
            ctx.Graph.MembraneSealed = Lit("SealedLeaf", Hex("#2B1B14"), 0.35f);
            Material film = ThroughViewSetup.Material(MaterialPrefix + "MembraneView", FilmLook);
            if (UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.MembraneThroughView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Any(v => v.gameObject.scene == ctx.Graph.gameObject.scene))
                ctx.Graph.MembraneOpen = film;
            else
                ThroughViewSetup.Install(ctx, film, -1).CubeSize = StandingDoorThroughView.CubeSize;
            // the build-time films carry the greybox materials until RoomGraphManager's first refresh: same look from frame 0
            foreach (Transform room in ctx.Rooms.Values)
                foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.name.StartsWith("Membrane_", StringComparison.Ordinal) || r.sharedMaterial == null) continue;
                    string mn = r.sharedMaterial.name;
                    if (mn == "MAT_Greybox_Membrane") r.sharedMaterial = ctx.Graph.MembraneSealed;
                    else if (mn == "MAT_Greybox_MembraneOpen" || mn == StandingDoorThroughView.MaterialName) r.sharedMaterial = film;
                }
            int n = 0;
            foreach (string id in compiled)
                if (ctx.Rooms.TryGetValue(id, out Transform banded)) n += StyleSafetyBand(banded, brass);
            foreach (string id in compiled)
            {
                if (!ctx.Rooms.TryGetValue(id, out Transform root)) continue;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.GetComponentInParent<NullSpace.Rooms.DoorNameplate>(true) != null) continue;
                    string mn = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                    bool window = r.name.StartsWith("Window_", StringComparison.Ordinal) && r.name.Contains("_Frame");
                    if (mn == "MAT_Greybox_SignalRed") { r.sharedMaterial = red; n++; }
                    else if (window) { r.sharedMaterial = walnut; n++; }
                    else if (mn == "MAT_Greybox_Navy") { r.sharedMaterial = navy; n++; }
                    else if (mn == "MAT_Greybox_Glass") { r.sharedMaterial = glass; n++; }
                }
                foreach (NullSpace.Rooms.DoorNameplate plate in root.GetComponentsInChildren<NullSpace.Rooms.DoorNameplate>(true))
                    if (Plaque(plate.transform, walnut, brass)) n++;
            }
            return n + MatchNeighbourFrames(ctx, compiled, red, navy);
        }

        /// <summary>Z-fighting (2026-12-11): where two rooms' walls overlap at a connected pair (111 foyer / green room),
        /// both rooms' door frames stand in the same place and their jambs share planes. A Greybox neighbour's frame piece
        /// that overlaps a compiled room's takes the same lacquer, so the shared faces are one material.</summary>
        static int MatchNeighbourFrames(LevelBuildContext ctx, List<string> compiled, Material red, Material navy)
        {
            IEnumerable<Renderer> Frames(Transform room) =>
                room.Find(GreyboxRoomBuilder.GeometryName)?.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.name.StartsWith("DoorFrame_", StringComparison.Ordinal)) ?? Enumerable.Empty<Renderer>();
            var lacquered = compiled.Where(ctx.Rooms.ContainsKey).SelectMany(id => Frames(ctx.Rooms[id])).Select(r => r.bounds).ToList();
            int n = 0;
            foreach (KeyValuePair<string, Transform> room in ctx.Rooms)
            {
                if (compiled.Contains(room.Key)) continue;
                foreach (Renderer r in Frames(room.Value))
                {
                    string mn = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                    Material to = mn == "MAT_Greybox_SignalRed" ? red : mn == "MAT_Greybox_Navy" ? navy : null;
                    if (to == null || !lacquered.Any(b => Overlaps(b, r.bounds))) continue;
                    r.sharedMaterial = to;
                    n++;
                }
            }
            return n;
        }

        static bool Overlaps(Bounds a, Bounds b)
        {
            for (int i = 0; i < 3; i++)
                if (Mathf.Min(a.max[i], b.max[i]) - Mathf.Max(a.min[i], b.min[i]) < 0.001f) return false;
            return true;
        }

        /// <summary>Opera_v1 door film: a dim gilt veil, a thin warm edge, the partner room slightly darker.</summary>
        public static ThroughViewSetup.Look FilmLook => new ThroughViewSetup.Look
        {
            Film = Hex("#B8925C"), Edge = Hex("#E2C48A"), Ring = Hex("#E2C48A"),
            See = 0.7f, Tint = 0.25f, ClearNear = 1.6f, ClearFar = 6f, EdgeGlow = 0.25f, EdgeWidth = 0.04f, Sheen = 0.1f,
            Exposure = 0.9f, EdgeMode = 0,
        };

        /// <summary>M4 review (CUBE): the rotatable room's safety band (Geometry/SafetyBand, same boxes and names) no
        /// longer paints the compiled boards salmon. Its edge lines become brass strips (they still mark the safe zone);
        /// the fill is a clear coat (alpha 0) that RoomRotationController's refusal flash (_BaseColor = Signal Red, alpha 1
        /// via a property block) floods red, as before.</summary>
        static int StyleSafetyBand(Transform root, Material brass)
        {
            Transform band = root.Find($"{GreyboxRoomBuilder.GeometryName}/{GreyboxRoomBuilder.SafetyBandName}");
            if (band == null) return 0;
            Material clear = Lit("BandClearCoat", new Color(0.70f, 0.08f, 0.07f, 0f), 0.3f);
            clear.SetFloat("_Surface", 1f);
            clear.SetFloat("_Blend", 0f);
            clear.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            clear.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            clear.SetFloat("_ZWrite", 0f);
            clear.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            clear.SetOverrideTag("RenderType", "Transparent");
            clear.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(clear);
            int n = 0;
            // M4 (CoplanarFaceCheck): the band, the axis discs and the door frames were drawn in the planes of the
            // greybox walls, which the compiled shell's skins now occupy: draw them 0.05 % towards the pivot (≤2 mm in
            // an 8 m cube; 4 mm put the band in the hatch nameplate's board plane). Renderers only (none of them has a collider); rotation snaps the root, not these.
            if (root.GetComponent<RoomShell>() is RoomShell shell)
            {
                Vector3 pivot = shell.PivotWorld;
                const float k = 0.9995f;
                var parts = band.GetComponentsInChildren<Renderer>(true).Select(r => r.transform).ToList();
                foreach (Transform t in root.Find(GreyboxRoomBuilder.GeometryName))
                    if (t.name.StartsWith("AxisDisc_", StringComparison.Ordinal) || t.name.StartsWith("DoorFrame_", StringComparison.Ordinal))
                        parts.Add(t);
                foreach (Transform t in parts)
                {
                    if (t.GetComponent<Collider>() != null) continue;
                    t.position = pivot + (t.position - pivot) * k;
                    t.localScale *= k;
                }
            }
            foreach (Renderer r in band.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.Contains("BandLine_")) r.sharedMaterial = brass;
                else if (r.name.Contains("Band_")) r.sharedMaterial = clear;
                else continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                n++;
            }
            return n;
        }

        static bool Plaque(Transform plate, Material board, Material edge)
        {
            Transform name = plate.Find(GreyboxRoomBuilder.NameplateNameLine);
            Transform link = plate.Find(GreyboxRoomBuilder.NameplateLinkLine);
            if (name == null || link == null || plate.Find(PlaqueName) != null) return false;
            // the greybox board (NameplateDecor, already built by the Greybox pass) gives way to the plaque
            Transform greyBoard = plate.Find(NameplateDecor.BoardName);
            if (greyBoard != null && greyBoard.TryGetComponent(out Renderer greyRenderer)) greyRenderer.enabled = false;
            foreach (Transform line in new[] { name, link })
                if (line.TryGetComponent(out TextMesh text)) text.color = PlaqueText;
            float centre = (name.localPosition.y + link.localPosition.y) * 0.5f + 0.02f;
            // 3 mm narrower each side than the greybox plate: its edge sat in the side plane of the green room's door casing
            float w = GreyboxRoomBuilder.NameplateWidth - 0.006f, h = GreyboxRoomBuilder.NameplateHeight;
            var root = new GameObject(PlaqueName).transform;
            root.SetParent(plate, false);
            root.localPosition = new Vector3(0f, centre, 0.014f);
            void Box(string n, Vector3 pos, Vector3 size, Material m)
            {
                var go = new GameObject(n);
                go.transform.SetParent(root, false);
                go.transform.localPosition = pos;
                go.transform.localScale = size;
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            const float e = 0.035f;   // brass edge
            // Z-fighting (CoplanarFaceCheck): the board's sides stay 2 mm inside the brass frame, and no face of either lies
            // in a plane of the compiled walls behind (wall face root +0.006, panel and moulding faces at +0.004 and
            // -0.008, +0.0025; the green room's door trim at -0.015): board -0.0105..0, frame -0.0165..+0.001.
            Box("Board", new Vector3(0f, 0f, -0.00525f), new Vector3(w - 0.004f, h - 0.004f, 0.0105f), board);
            Box("EdgeTop", new Vector3(0f, (h - e) * 0.5f, -0.00775f), new Vector3(w, e, 0.0175f), edge);
            Box("EdgeBottom", new Vector3(0f, -(h - e) * 0.5f, -0.00775f), new Vector3(w, e, 0.0175f), edge);
            Box("EdgeLeft", new Vector3(-(w - e) * 0.5f, 0f, -0.00775f), new Vector3(e, h, 0.0175f), edge);
            Box("EdgeRight", new Vector3((w - e) * 0.5f, 0f, -0.00775f), new Vector3(e, h, 0.0175f), edge);
            return true;
        }

        // ------------------------------------------------------------------------------------------ hash (ohash.py)

        /// <summary>roomId → current input hash, from one <c>ohash.py --all</c> run; empty (with an error) when the level
        /// has no compiled folder yet (no python call then), python is missing or the script fails.</summary>
        public static Dictionary<string, string> CurrentHashes(string levelId, out string error)
        {
            var result = new Dictionary<string, string>();
            error = null;
            if (!Directory.Exists($"{CompiledFolder}/{levelId}")) return result;
            if (!File.Exists(HashScript)) { error = $"{HashScript} missing"; return result; }
            string json = $"Assets/_Project/Data/Levels/{levelId}.json";
            try
            {
                var psi = new ProcessStartInfo(PythonPath(), $"\"{HashScript}\" \"{json}\" --all")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                };
                using Process p = Process.Start(psi);
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(120000)) { error = "ohash.py timed out"; return result; }
                if (p.ExitCode != 0) { error = $"ohash.py failed ({p.ExitCode}): {stderr.Trim()}"; return result; }
                foreach (string line in stdout.Split('\n'))
                {
                    string[] f = line.Trim().Split(' ');
                    if (f.Length == 2) result[f[0]] = f[1];
                }
            }
            catch (Exception e)
            {
                error = $"cannot run ohash.py: {e.Message}";
            }
            return result;
        }

        static string PythonPath()
        {
            foreach (string p in new[] { "/usr/bin/python3", "/opt/homebrew/bin/python3", "/usr/local/bin/python3", "/opt/miniconda3/bin/python3" })
                if (File.Exists(p)) return p;
            return "python3";
        }

        // ------------------------------------------------------------------------------------------ apply

        /// <summary>Greybox shell renderers a compiled room replaces (gameplay renderers - door frames, membranes, glass,
        /// emblems, slots, machinery - are never in this list).</summary>
        public static bool Replaced(Renderer r)
        {
            string n = r.name;
            if (n == "Lamp") return r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.GeometryName;
            if (n.EndsWith("_Glass", StringComparison.Ordinal)) return false;
            return n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
                || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal);
            // window frames stay: the compiled shell leaves their clearance (contract §5.2); RestyleRuntime re-materials them
        }

        static bool Apply(Transform root, RoomLayout room, OperaCompiledRoom asset)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            if (geometry == null) return false;
            MeshFilter[] meshes = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 fix = AxisFix(meshes, out float err);
            if (err > 0.05f)
            {
                Debug.LogWarning($"[OperaLevelStyle] {room.roomId}: axis markers off by {err:F3} m; Greybox room kept.");
                return false;
            }
            MeshFilter shell = meshes.FirstOrDefault(m => m.name == "Shell");
            if (shell == null)
            {
                Debug.LogWarning($"[OperaLevelStyle] {room.roomId}: {asset.Folder} has no 'Shell' mesh; Greybox room kept.");
                return false;
            }

            var holder = new GameObject(ShellName).transform;
            holder.SetParent(geometry, false);
            var placed = new HashSet<GameObject>();
            int tris = 0;
            foreach (string part in Parts)
            {
                MeshFilter src = meshes.FirstOrDefault(m => m.name == part);
                if (src == null) continue;
                var go = new GameObject(part);
                go.transform.SetParent(holder, false);
                SetLocal(go.transform, fix * LocalOf(src));
                go.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                Material[] mats = asset.Materials(src, part);
                if (room.roomId == C7GreyboxDressing.FoyerRoomId && part == "Shell")
                {
                    Vector3 p = root.position;
                    foreach (var mat in mats)
                    {
                        if (!mat || !mat.HasProperty("_FoyerOrigin")) continue;
                        mat.SetVector("_FoyerOrigin", new Vector4(p.x,p.y,p.z,1));
                        EditorUtility.SetDirty(mat);
                    }
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = part == "Shell" ? ShadowCastingMode.On : ShadowCastingMode.Off;   // gameplay lights stay inside
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = part == "Vista" ? ReflectionProbeUsage.Off : ReflectionProbeUsage.BlendProbes;
                placed.Add(go);
                tris += src.sharedMesh.triangles.Length / 3;
            }

            int hidden = 0;
            var hide = new HashSet<string>(asset.Manifest.hide ?? Array.Empty<string>(), StringComparer.Ordinal);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (placed.Contains(r.gameObject)) continue;
                if (Replaced(r) || hide.Contains(r.name)) { r.enabled = false; hidden++; }
            }

            int lights = 0;
            foreach (OperaCompiledRoom.LightSpec spec in asset.Manifest.lights ?? Array.Empty<OperaCompiledRoom.LightSpec>())
            {
                if (!spec.realtime) continue;
                var go = new GameObject($"OperaLight_{spec.name}");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = V(spec.position);
                var l = go.AddComponent<Light>();
                l.type = spec.kind == "spot" ? LightType.Spot : LightType.Point;
                if (l.type == LightType.Spot)
                {
                    Vector3 dir = V(spec.target) - V(spec.position);
                    if (dir.sqrMagnitude > 1e-6f) go.transform.localRotation = Quaternion.LookRotation(dir.normalized);
                    l.spotAngle = spec.angle > 0 ? spec.angle : 60f;
                }
                l.color = ColorUtility.TryParseHtmlString(spec.color, out Color c) ? c : Color.white;
                l.intensity = spec.intensity;
                l.range = spec.range > 0 ? spec.range : 5f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                lights++;
            }

            int probes = 0;
            foreach (OperaCompiledRoom.ProbeSpec spec in asset.Manifest.probes ?? Array.Empty<OperaCompiledRoom.ProbeSpec>())
            {
                var go = new GameObject($"OperaProbe_{probes}");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = V(spec.center);
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.boxProjection = true;
                probe.size = V(spec.size);
                probe.resolution = 128;
                probe.hdr = true;
                probe.shadowDistance = 0;
                probes++;
            }

            Debug.Log($"[OperaLevelStyle] {room.roomId}: compiled shell ({tris} tris), {hidden} Greybox renderers hidden, {lights} lights, {probes} probes");
            return true;
        }

        static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        /// <summary>FBX axis conversion fix found from the two markers (as SnowInnLevelStyle.AxisFix).</summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, out float bestErr)
        {
            var refs = new List<(MeshFilter, Vector3)>();
            foreach (var (n, p) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter m = parts.FirstOrDefault(x => x.name == n);
                if (m != null) refs.Add((m, p));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = float.MaxValue;
            if (refs.Count < 2) return best;
            foreach (float mirror in new[] { 1f, -1f })
            foreach (int tilt in new[] { 0, -90, 90 })
            foreach (int turn in new[] { 0, 90, 180, 270 })
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(tilt, 0f, 0f), new Vector3(mirror, 1f, 1f));
                float e = 0f;
                foreach (var (marker, reference) in refs)
                    e = Mathf.Max(e, (m.MultiplyPoint3x4(LocalOf(marker).MultiplyPoint3x4(marker.sharedMesh.bounds.center)) - reference).magnitude);
                if (e < bestErr - 1e-4f) { bestErr = e; best = m; }
            }
            return best;
        }

        static Matrix4x4 LocalOf(MeshFilter f)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (Transform t = f.transform; t != null && t.parent != null; t = t.parent)
                m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            return m;
        }

        static void SetLocal(Transform t, Matrix4x4 m)
        {
            t.localPosition = m.GetColumn(3);
            t.localRotation = m.rotation;
            t.localScale = m.lossyScale;
        }
    }

    /// <summary>One compiled opera room on disk: manifest + model + light atlas, checked against ohash.py.</summary>
    public sealed class OperaCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public ManifestData Manifest;

        public static string FolderOf(string levelId, string roomId) => $"{OperaLevelStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with <paramref name="why"/> null = this room was never compiled (quietly Greybox).</summary>
        public static bool TryLoad(string levelId, string roomId, Dictionary<string, string> hashes, string hashError,
            out OperaCompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string folder = FolderOf(levelId, roomId);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            ManifestData manifest;
            try { manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath)); }
            catch (Exception e) { why = $"unreadable manifest: {e.Message}"; return false; }
            if (hashError != null) { why = hashError; return false; }
            if (!hashes.TryGetValue(roomId, out string expected)) { why = "ohash.py gave no hash for this room"; return false; }
            if (manifest.hash != expected)
            {
                why = $"stale compiled asset (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run {OperaLevelStyle.ScriptsFolder}/compile_level.sh {levelId} {roomId}";
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Room.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = "manifest without Room.fbx / Light.exr"; return false; }
            room = new OperaCompiledRoom { Folder = folder, Model = model, Light = light, Manifest = manifest };
            return true;
        }

        /// <summary>One material per sub-mesh, matched by the FBX material slot name to the manifest's entry (the
        /// importer keeps slot names on the sub-meshes through the source materials list).</summary>
        public Material[] Materials(MeshFilter src, string part)
        {
            Renderer renderer = src.GetComponent<Renderer>();
            Material[] slots = renderer != null ? renderer.sharedMaterials : Array.Empty<Material>();
            int count = src.sharedMesh.subMeshCount;
            var mats = new Material[count];
            string room = Path.GetFileName(Folder);
            for (int i = 0; i < count; i++)
            {
                string slot = i < slots.Length && slots[i] != null ? slots[i].name : $"slot{i}";
                MaterialSpec spec = (Manifest.materials ?? Array.Empty<MaterialSpec>()).FirstOrDefault(m => m.slot == slot);
                mats[i] = Create(room, part, slot, spec);
            }
            return mats;
        }

        Material Create(string room, string part, string slot, MaterialSpec spec)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{OperaLevelStyle.MaterialPrefix}{room}_{part}_{Sanitise(slot)}", OperaLevelStyle.ShellShader);
            mat.SetTexture("_BaseMap", Tex(spec?.baseMap));
            mat.SetTexture("_NormalMap", Tex(spec?.normalMap));
            var mask = Tex(spec?.maskMap);
            mat.SetTexture("_MaskMap", mask);
            mat.SetTexture("_Light", Light);
            mat.SetColor("_BaseColor", spec != null && ColorUtility.TryParseHtmlString(spec.tint, out Color c) ? c : Color.white);
            mat.SetFloat("_Metallic", spec?.metallic ?? 0f);
            mat.SetFloat("_Smoothness", spec?.smoothness ?? 0.3f);
            mat.SetFloat("_HasNormal", string.IsNullOrEmpty(spec?.normalMap) ? 0f : 1f);
            // The importer swizzle runs before BC4 compression. Use the same
            // mapping on platforms which fall back to an uncompressed format.
            var importer = mask ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mask)) as TextureImporter : null;
            mat.SetFloat("_HasMask", !mask ? 0f : importer && importer.swizzleR == TextureImporterSwizzle.A ? 2f : 1f);
            mat.SetFloat("_Exposure", Manifest.exposure > 0 ? Manifest.exposure : 1f);
            mat.SetFloat("_Mode", part == "Emissive" ? 1f : part == "Vista" ? 2f : part == "Glass" ? 3f : 0f);
            if (part == "Glass")
            {
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
            }
            else
            {
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = -1;
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Tex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path.StartsWith("Assets/", StringComparison.Ordinal) ? path : $"Assets/{path}";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t == null) Debug.LogWarning($"[OperaLevelStyle] texture not found: {p}");
            return t;
        }

        static string Sanitise(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
            public string room;
            public int tris;
            public float texelsPerMetre;
            public float exposure;
            public MaterialSpec[] materials;
            public string[] hide;
            public LightSpec[] lights;
            public ProbeSpec[] probes;
        }

        [Serializable]
        public sealed class MaterialSpec
        {
            public string slot, baseMap, normalMap, maskMap, tint;
            public float smoothness, metallic;
        }

        [Serializable]
        public sealed class LightSpec
        {
            public string name, kind, color;
            public float[] position, target;
            public float intensity, range, angle;
            public bool realtime;
        }

        [Serializable]
        public sealed class ProbeSpec
        {
            public float[] center, size;
        }
    }

    /// <summary>Import settings for the compiled opera rooms: keep the Blender normals, tangents for the normal maps, the
    /// second UV as written (light atlas), no material import (OperaLevelStyle makes them); Light.exr linear BC6H.</summary>
    public sealed class OperaCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(OperaLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!Compiled) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // slot names only; materials replaced
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.addCollider = false;
            mi.isReadable = false;
            mi.weldVertices = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.generateSecondaryUV = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = false;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;
        }

        void OnPreprocessTexture()
        {
            if (!Compiled || !assetPath.EndsWith("/Light.exr", StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 8192;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
            ps.overridden = true;
            ps.maxTextureSize = 8192;
            ps.format = TextureImporterFormat.BC6H;
            ps.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(ps);
        }
    }
}
