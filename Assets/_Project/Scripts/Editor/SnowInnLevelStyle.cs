using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 6 snow-inn look (ArtBible/Chapter6_SnowInn_Direction.md, SnowInn_v1), Blender first: the Greybox style
    /// decorates the level (door frames, membranes, glass, nameplates, EXIT, the standing doors' see-through films);
    /// then every room with a fresh compiled asset (Art/CompiledSnowInn/&lt;levelId&gt;/&lt;roomId&gt;: Room.fbx + Light.exr +
    /// manifest, hash = level JSON + room + style + compiler scripts) shows the Blender-compiled shell (plaster, posts,
    /// nageshi, coffers, tatami, shoji, hearth, hanging lamp; Cycles-baked, OIDN-denoised light) instead of Greybox's
    /// walls / floor / ceiling / window frames, and the level's exterior asset (Exterior/: snow ground, yard walls,
    /// lanterns, pines, the inn, the bath, mountains) replaces the exterior room's floor and the Blocks it draws.
    /// A room without a fresh asset keeps the Greybox look and warns.
    /// Real-time only: the moon (cool, low, from the north) and ambient for gameplay objects, the dusk sky, fog, one
        /// Volume (Neutral, bloom on amber), falling snow (world down) and bath steam (world up). Gameplay renderers keep their
    /// names; frames turn lacquer red / navy, membranes shoji paper, the safety band a faint wash. Never a collider.
    /// </summary>
    public sealed partial class SnowInnLevelStyle : ILevelStyle
    {
        public const string StyleName = "SnowInn_v1";
        public const string StyleVersion = "snowinn-compiled-1";          // = ihash.py STYLE_VERSION
        public const string CompiledFolder = "Assets/_Project/Art/CompiledSnowInn";
        public const string TexturesFolder = "Assets/_Project/Art/Textures/SnowInn";
        public const string ScriptsFolder = "Tools/Blender/ch6/inn";
        /// <summary>= ihash.py ROOM_SCRIPTS / EXTERIOR_SCRIPTS (their text is part of the hash).</summary>
        public const string DressingInput = "Assets/_Project/Data/Styles/SnowInnDressing.json";
        public static readonly string[] RoomScripts = { "igeom.py", "ihash.py", "ipal.py", "iparts.py", "compile_inn_room.py" };
        public static readonly string[] ExteriorScripts = { "igeom.py", "ihash.py", "ipal.py", "iparts.py", "compile_inn_exterior.py" };
        public const string ExteriorId = "Exterior";
        public const string ShellShader = "NullSpace/SHD_SnowInn_Compiled";
        public const string SkyShader = "NullSpace/SHD_SnowInn_Sky";
        public const string BandShader = "NullSpace/SHD_SnowInn_Band";
        public const string ParticleShader = "NullSpace/SHD_SnowInn_Particle";
        public const string IceShader = "NullSpace/SHD_SnowInn_Ice";
        public const string BlobShader = "NullSpace/SHD_SnowInn_Blob";
        public const string LacquerShader = "NullSpace/SHD_SnowInn_Lacquer";
        public const string MembraneViewShader = "NullSpace/SHD_SnowInn_MembraneView";
        public const string ShellName = "SnowInnShell";
        public const string ExteriorRootName = "SnowInnExterior";
        public const string SnowName = "SnowInn_Snowfall";
        public const string SteamPrefix = "SnowInn_Steam_";
        public const string MaterialPrefix = "MAT_Art_SnowInn_";   // generated (MAT_Art_* is git-ignored)
        public const float Exposure = 1.0f;
        /// <summary>The moon's travel direction (Unity): 9° above the horizon, from the north (§3).</summary>
        public static readonly Vector3 MoonDirection = new Vector3(0f, -Mathf.Sin(9f * Mathf.Deg2Rad), -Mathf.Cos(9f * Mathf.Deg2Rad));

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        public static readonly Color Lacquer = Hex("#C8322B"), FixedNavy = Hex("#1F2A3C"), Moon = Hex("#FFE0CC"), Amber = Hex("#FFC27A");
        public static readonly Color Wood = Hex("#3A2A24"), Indigo = Hex("#2F3566"), FogColour = Hex("#978784");

        readonly ILevelStyle m_Inner;

        public SnowInnLevelStyle(ILevelStyle inner) => m_Inner = inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        /// <summary>Greybox renderers a compiled room replaces (gameplay renderers are never in this list).</summary>
        /// <summary>A Greybox room renderer the compiled shell replaces. "Lamp" only as the room's own ceiling lamp
        /// (directly under Geometry): power indicators have a gameplay "Lamp" too.</summary>
        public static bool Replaced(Renderer r) =>
            r.name == "Lamp" ? r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.GeometryName
                             : Replaced(r.name);

        public static bool Replaced(string n)
        {
            if (n.EndsWith("_Glass", StringComparison.Ordinal)) return false;
            if (n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
                || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal)) return true;
            if (n.StartsWith("AxisDisc_", StringComparison.Ordinal)) return true;   // the shell draws the big disc + navy ring
            if (n.StartsWith("Window_", StringComparison.Ordinal) && n.Contains("_Frame")) return true;
            return n.StartsWith("Aperture_", StringComparison.Ordinal)
                   && (n.Contains("_Wall_") || n.Contains("_Floor") || n.Contains("_Ceiling"));
        }

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            var compiled = new List<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                if (!SnowInnCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, out SnowInnCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[SnowInnLevelStyle] {ctx.Level.levelId}/{room.roomId}: {why}; Greybox room kept.");
                    continue;
                }
                if (Apply(root, room, asset)) compiled.Add(room.roomId);
            }
            SnowInnCompiledRoom exterior = ApplyExterior(ctx);
            int restyled = RestyleGameplay(ctx);
            int tags = WoodenTags(ctx);
            int exits = ExitMats(ctx);
            int posts = StandingPosts(ctx);
            Atmosphere(ctx);
            int vents = Weather(ctx, exterior);
            if (ctx.Level.levelId == "Level_C6_SnowInn") InnAir.Dress(ctx, TexturesFolder);
            bool steam = InstallSteam();
            int p2 = InstallFootprints(ctx, compiled) + InstallShoji();
            int water = InstallWater(ctx, compiled);
            InstallMech(ctx);   // C6-MECH (SnowInnLevelStyle.Mech.cs): paper lattice under the kumiko, gate plaques
            int plaques = PlacePlaques(ctx), rules = RuleIcons(ctx);   // review 2026-12-08 c (SnowInnLevelStyle.Signs.cs): place names, rule pictograms
            ClearOfWallRelief(ctx);   // review v2 §2-5: plaques and door power tags stand in front of the compiled posts / nageshi
            BathWear(ctx);      // review 2026-12-08 (SnowInnLevelStyle.Review1208.cs): wet rim / margins / prints in the inner bath
            JunctionWear(ctx);  // review 2026-12-08 c (SnowInnLevelStyle.Junctions.cs): damp deck, trodden thresholds, melt at posts
            Debug.Log($"[SnowInnLevelStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}], exterior {exterior != null}, " +
                      $"{restyled} gameplay renderers restyled, {tags} wooden door tags ({plaques} place plaques, {rules} rule pictograms), {exits} exit mats, {posts} standing-door frame parts widened, {vents} steam vents, door steam {(steam ? "SnowInn" : "none")}, {p2} footprint / shoji parts restyled, {water} water parts restyled");
        }

        // ------------------------------------------------------------------------------------------ compiled shells

        static bool Apply(Transform root, RoomLayout room, SnowInnCompiledRoom asset)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            if (!Place(asset, "Shell", geometry, out GameObject go, out string error))
            {
                Debug.LogWarning($"[SnowInnLevelStyle] {room.roomId}: {error}; Greybox room kept.");
                return false;
            }
            // Only the decorative south bath has painted water in the shell. The
            // puzzle pools keep their independent, readable mirror surfaces.
            var bath = room.roomId == "Room_BATH"
                ? room.fixtures?.FirstOrDefault(f => f.id == "Dressing_SouthBath") : null;
            Material shellMaterial = go.GetComponent<MeshRenderer>().sharedMaterial;
            Vector4 origin = Vector4.zero;
            if (bath != null)
            {
                Vector3 p = root.TransformPoint(bath.center + Vector3.up * (bath.size.y * .5f));
                origin = new Vector4(p.x, p.y, p.z, 1f);
                // zw locates the centre of the five south bays built by InnAir.Screens relative to the bath.
                Vector3 screen = InnAir.ScreenCenter(room) - bath.center;
                shellMaterial.SetVector("_BathHalfSize", new Vector4(bath.size.x * .5f, bath.size.z * .5f,
                    screen.x, screen.z));
            }
            shellMaterial.SetVector("_BathOrigin", origin);
            EditorUtility.SetDirty(shellMaterial);
            int hidden = 0;
            GameObject shafts = PlaceShafts(asset, geometry);   // C6-L2: light shafts (no collider, not baked)
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (r.gameObject != go && r.gameObject != shafts && (Replaced(r) ||
                    r.transform.parent == geometry && r.name.StartsWith("Fixture_Dressing_", StringComparison.Ordinal)))
                { r.enabled = false; hidden++; } // Dressing Blocks are physics-only proxies for the baked props.
            foreach (string id in asset.Manifest.furniture ?? Array.Empty<string>())
            {
                Transform block = geometry.Find($"Fixture_{id}");
                if (block != null && block.TryGetComponent(out Renderer br)) br.enabled = false;
            }
            // The existing pass restriction sign stands 2 cm off the greybox wall;
            // the compiled 8 cm nageshi can cover its glyphs. Keep the same runtime sign
            // and its doorway association, moving just the renderer into the room.
            var sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
            if (sockets != null)
                foreach (Transform socket in sockets)
                {
                    var gate = socket.Find(GreyboxRoomBuilder.GateSignName);
                    if (gate != null) gate.localPosition += Vector3.back * 0.10f;
                }
            // the room light hangs where the compiled lamp is drawn, and is warm (lights gameplay objects only)
            Transform lightT = root.Find("RoomLight");
            if (lightT != null && lightT.TryGetComponent(out Light l))
            {
                // Clear, low neutral fill only: the guest-corridor's portable andon controls all warm light.
                if (asset.Manifest.dressingKind == "guest_corridor")
                {
                    l.color = Color.white;
                    l.intensity = 0.22f;
                }
                else
                {
                    l.color = Color.Lerp(Amber, Color.white, 0.35f);
                    l.intensity = room.IsRotatable ? 1.6f : 1.2f;
                }
            }
            Debug.Log($"[SnowInnLevelStyle] {room.roomId}: compiled shell ({go.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3} tris), {hidden} Greybox renderers hidden");
            return true;
        }

        static SnowInnCompiledRoom ApplyExterior(LevelBuildContext ctx)
        {
            RoomLayout yard = ctx.Level.rooms.FirstOrDefault(r => r.IsExterior);
            if (!SnowInnCompiledRoom.TryLoad(ctx.Level.levelId, ExteriorId, out SnowInnCompiledRoom asset, out string why))
            {
                if (why != null) Debug.LogWarning($"[SnowInnLevelStyle] {ctx.Level.levelId}/{ExteriorId}: {why}; no exterior shown.");
                return null;
            }
            var root = new GameObject(ExteriorRootName).transform;
            if (!Place(asset, ExteriorId, root, out _, out string error))
            {
                Debug.LogWarning($"[SnowInnLevelStyle] {ctx.Level.levelId}: {error}; no exterior shown.");
                UnityEngine.Object.DestroyImmediate(root.gameObject);
                return null;
            }
            if (yard != null && ctx.Rooms.TryGetValue(yard.roomId, out Transform yardRoot))
            {
                Transform geometry = yardRoot.Find(GreyboxRoomBuilder.GeometryName);
                foreach (Renderer r in yardRoot.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Floor" || r.name.StartsWith("Gatehouse_", StringComparison.Ordinal)) r.enabled = false;
                foreach (string id in asset.Manifest.furniture ?? Array.Empty<string>())
                {
                    Transform block = geometry.Find($"Fixture_{id}");
                    if (block != null && block.TryGetComponent(out Renderer br)) br.enabled = false;
                }
            }
            return asset;
        }

        /// <summary>The model's mesh named <paramref name="part"/> under <paramref name="parent"/>, axis-fixed by the two
        /// markers, with the asset's baked-light material.</summary>
        static bool Place(SnowInnCompiledRoom asset, string part, Transform parent, out GameObject go, out string error)
        {
            go = null;
            MeshFilter[] parts = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter body = parts.FirstOrDefault(p => p.name == part);
            if (body == null) { error = $"{asset.Folder} has no '{part}' mesh"; return false; }
            Matrix4x4 fix = AxisFix(parts, out float err);
            if (err > 0.05f) { error = $"axis markers off by {err:F3} m"; return false; }
            go = new GameObject(part == ExteriorId ? ExteriorId : ShellName);
            go.transform.SetParent(parent, false);
            SetLocal(go.transform, fix * LocalOf(body));
            go.AddComponent<MeshFilter>().sharedMesh = body.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = asset.CreateMaterial();
            r.shadowCastingMode = ShadowCastingMode.On;   // keeps the moon out of rooms (gameplay objects inside)
            r.receiveShadows = false;                     // the static light is baked
            error = null;
            return true;
        }

        public const string ShaftsName = "SnowInnLightShafts";
        public const string ShaftShader = "NullSpace/SHD_SnowInn_Shaft";

        /// <summary>C6-L2: the compiled room's "LightShafts" mesh (crossed soft slices from each window / clerestory to its
        /// sun patch), axis-fixed like the shell, with the additive shaft material; null when the room has none.</summary>
        static GameObject PlaceShafts(SnowInnCompiledRoom asset, Transform parent)
        {
            MeshFilter[] parts = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter body = parts.FirstOrDefault(p => p.name == "LightShafts");
            if (body == null) return null;
            Matrix4x4 fix = AxisFix(parts, out _);
            var go = new GameObject(ShaftsName);
            go.transform.SetParent(parent, false);
            SetLocal(go.transform, fix * LocalOf(body));
            go.AddComponent<MeshFilter>().sharedMesh = body.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "LightShaft", ShaftShader);
            m.SetFloat("_Strength", 1f);
            m.SetVector("_NearFade", new Vector4(0.9f, 2.4f, 0f, 0f));
            EditorUtility.SetDirty(m);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>FBX axis fix-up: the rotation (+ mirror) that puts Axis_X at (1, 0.5, 0) and Axis_Z at (0, 0.5, 1).</summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, out float bestErr)
        {
            var refs = new List<(MeshFilter, Vector3)>();
            foreach (var (n, p) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter m = parts.FirstOrDefault(x => x.name == n);
                if (m != null) refs.Add((m, p));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = refs.Count < 2 ? float.MaxValue : float.MaxValue;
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

        // ------------------------------------------------------------------------------------------ gameplay look

        static Material Lit(string name, Color colour, float smoothness)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Shaded(string name, string shader, Color colour, Color floor, float sheen)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + name, shader);
            m.SetColor("_BaseColor", colour);
            m.SetColor("_Floor", floor);
            m.SetFloat("_Sheen", sheen);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Frames lacquer red / navy, the safety band a faint indigo wash with dark-wood edge lines, the axis
        /// disc lacquer, membranes shoji paper (sealed grey; open amber unless the standing doors' see-through films
        /// already own the open look).</summary>
        static int RestyleGameplay(LevelBuildContext ctx)
        {
            // review r1 P0-3: the red frames are the most saturated thing on screen (warm floor under the cool moon)
            Material lacquer = Shaded("Lacquer", LacquerShader, Lacquer, Hex("#A08E80"), 0.35f);
            Material navy = Shaded("FixedNavy", LacquerShader, FixedNavy, Hex("#6E6A78"), 0.2f);
            // round 2 (user): the band reads a little more (indigo wash + indigo edge lines), still not a stripe of paint
            Material bandLine = Lit("BandLine", Hex("#3A4486"), 0.25f);
            Material band = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Band", BandShader);
            band.SetColor("_BaseColor", new Color(Indigo.r, Indigo.g, Indigo.b, 0.35f));   // review r1 P1-5
            EditorUtility.SetDirty(band);
            Material ice = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Ice", IceShader);
            ice.SetFloat("_Floor", 0f);
            Material iceFloor = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "IceFloor", IceShader);
            iceFloor.SetFloat("_Floor", 1f);
            EditorUtility.SetDirty(ice);
            EditorUtility.SetDirty(iceFloor);
            Material woodLight = Lit("WoodLight", Hex("#8B6A4E"), 0.25f);
            Material plate = Lit("PlateStone", Hex("#8E8A98"), 0.15f);
            Material crate = Lit("Crate", Color.white, 0.2f);
            crate.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Crate.png"));
            // review r1 P1-4: clearer window glass (the snowy yard must read through it, no milky film)
            Material glass = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Glass", "NullSpace/SHD_Glass");
            glass.SetColor("_BaseColor", new Color(0.86f, 0.88f, 0.96f, 0.025f));
            glass.SetColor("_RimColor", new Color(0.86f, 0.88f, 0.96f, 0.16f));
            glass.SetColor("_StreakColor", new Color(1f, 1f, 1f, 0.06f));
            EditorUtility.SetDirty(glass);
            int n = 0;
            foreach (Transform root in ctx.Rooms.Values)
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                string mn = m != null ? m.name : "";
                bool inBand = r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.SafetyBandName;
                // review r1 P1-5: only the band's two outer edge lines (the centre line + tatami joints read as a grid)
                if (inBand && r.name.Contains("BandLine_") && r.name.Contains("_Axis")) { r.enabled = false; n++; }
                else if (inBand && r.name.Contains("BandLine_")) { r.sharedMaterial = bandLine; n++; }
                else if (inBand && r.name.Contains("Band_")) { r.sharedMaterial = band; r.shadowCastingMode = ShadowCastingMode.Off; n++; }
                else if (mn == "MAT_Greybox_SignalRed") { r.sharedMaterial = lacquer; n++; }
                else if (mn == "MAT_Greybox_Navy") { r.sharedMaterial = navy; n++; }
                else if (mn == "MAT_Greybox_Glass") { r.sharedMaterial = glass; n++; }
                else if (mn == "MAT_Greybox_Ch6_Ice") { r.sharedMaterial = IsSeal(r) ? SealMaterial(ice, r, root) : ice; n++; }
                else if (mn == "MAT_Greybox_Ch6_IceFloor")
                {
                    r.sharedMaterial = iceFloor;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    // r7 (review r1 phase 2): the sheet really reflects (door frames, lamps, the films): a third-
                    // resolution planar reflection, rendered only while the sheet is in view and within 12 m
                    if (!r.TryGetComponent(out NullSpace.Rendering.PlanarMirror mirror))
                        mirror = r.gameObject.AddComponent<NullSpace.Rendering.PlanarMirror>();
                    mirror.Configure(r, Vector3.up, new Vector3(0f, 0.5f, 0f));
                    mirror.ResolutionScale = IceReflectionResolution;
                    mirror.Hdr = true;
                    // lead r4: the sheet needs a visible edge where it meets the tatami - 4 mm -> 2 cm, grown upward
                    // from the floor (renderer only; the floor's collision is the shell's, unchanged)
                    Transform it = r.transform;
                    Vector3 sc = it.localScale;
                    if (sc.y < Mathf.Min(sc.x, sc.z) && sc.y < IceFloorThickness && Vector3.Dot(it.up, Vector3.up) > 0.99f)
                    {
                        it.localPosition += Vector3.up * ((IceFloorThickness - sc.y) * 0.5f);
                        it.localScale = new Vector3(sc.x, IceFloorThickness, sc.z);
                    }
                    n++;
                }
                else if (r.enabled && r.name.StartsWith("Plate_", StringComparison.Ordinal) && r.name.EndsWith("_Surface", StringComparison.Ordinal))
                { r.sharedMaterial = plate; n++; }
                else if (r.enabled && (mn == "MAT_Greybox_Ivory" || mn == "MAT_Greybox_Salmon" || mn == "MAT_Greybox_Peach")
                         && r.name.StartsWith("Fixture_", StringComparison.Ordinal)) { r.sharedMaterial = woodLight; n++; }
            }
            // movable boxes: wooden crates with a contact shadow on the baked floor (review r1 P1-3)
            Material blob = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "ContactShadow", BlobShader);
            foreach (var (layout, go) in ctx.Objects)
            {
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("MAT_Greybox_", StringComparison.Ordinal))
                    { r.sharedMaterial = crate; n++; }
                if (go.GetComponent<NullSpace.Rendering.SnowInnContactShadow>() == null)
                    go.AddComponent<NullSpace.Rendering.SnowInnContactShadow>().Material = blob;
            }
            Texture2D shoji = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Shoji.png");
            Material sealedPaper = Lit("ShojiSealed", Hex("#9A9AAE"), 0.05f);
            sealedPaper.SetTexture("_BaseMap", shoji);
            ctx.Graph.MembraneSealed = sealedPaper;
            // review r1 P0-4: a connected film is an amber shoji veil over the partner room (kumiko bars, warm thin edge,
            // clear within 1.6 m) in every SnowInn level; standing-door levels already have the view (Greybox Decorate)
            Material film = ThroughViewSetup.Material(MaterialPrefix + "MembraneView", ThroughViewSetup.SnowInn, MembraneViewShader);
            film.SetColor("_Lattice", Wood);
            film.SetFloat("_LatticeCell", 0.34f);
            EditorUtility.SetDirty(film);
            // only a view in THIS level's scene counts (an additive generation in the Editor may have other scenes open)
            if (!UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.MembraneThroughView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Any(v => v.gameObject.scene == ctx.Graph.gameObject.scene))
                ThroughViewSetup.Install(ctx, film, -1).CubeSize = StandingDoorThroughView.CubeSize;
            else ctx.Graph.MembraneOpen = film;
            return n;
        }

        /// <summary>Visible thickness of an ice floor sheet in SnowInn (m; gameplay draws 4 mm).</summary>
        public const float IceFloorThickness = 0.02f;
        /// <summary>Ice floor reflection texture size relative to the screen (it is blurred in the shader anyway).</summary>
        public const float IceReflectionResolution = 0.34f;

        /// <summary>A seal: an ice box much thinner along one axis (it fills a door / hatch opening).</summary>
        static bool IsSeal(Renderer r)
        {
            Vector3 s = r.transform.lossyScale;
            float lo = Mathf.Min(Mathf.Abs(s.x), Mathf.Min(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            float hi = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            return lo < 0.4f * hi;
        }

        /// <summary>
        /// Round 3 (lead 2026-12-01): a seal reads as a thick slab of ice with its door frame faintly showing through the
        /// margin. The tint is the colour of the frame that actually surrounds it (the nearest DoorFrame renderer in the
        /// room): red only round a reconfigurable door, navy round a fixed one - ice must never fake a red frame.
        /// </summary>
        static Material SealMaterial(Material ice, Renderer seal, Transform root)
        {
            Renderer best = null;
            float bestD = 2.5f;
            foreach (Renderer f in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!f.name.StartsWith("DoorFrame_", StringComparison.Ordinal)) continue;
                float d = Vector3.Distance(f.bounds.ClosestPoint(seal.bounds.center), seal.bounds.center);
                if (d < bestD) { bestD = d; best = f; }
            }
            bool red = best != null && best.sharedMaterial != null && (best.sharedMaterial.name.EndsWith("Lacquer", StringComparison.Ordinal) || best.sharedMaterial.name.EndsWith("SignalRed", StringComparison.Ordinal));
            string name = red ? "IceSealRed" : "IceSealNavy";
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + name, IceShader);
            m.CopyPropertiesFromMaterial(ice);
            m.SetFloat("_Seal", 1f);
            m.SetFloat("_ZWrite", 1f);   // the door's film sits inside the slab and draws later: hide it under the ice
            m.SetColor("_FrameTint", best == null ? new Color(0, 0, 0, 0) : red ? Lacquer : new Color(0.16f, 0.22f, 0.34f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------------------------------ exit mat, standing posts

        /// <summary>
        /// Review r1 P1-8: the pink Greybox EXIT pad with its Navy letters is replaced by a dark-wood framed mat set into
        /// the floor, a faint amber glow in its middle and no text. Renderers on the goal zone only; no collider (the
        /// frame stands 1.2 cm, the mat 0.6 cm: paint, not a step).
        /// </summary>
        static int ExitMats(LevelBuildContext ctx)
        {
            Material frame = Shaded("ExitFrame", LacquerShader, Wood, Hex("#7A6656"), 0.25f);
            Material mat = Shaded("ExitMat", LacquerShader, Hex("#5E5034"), Hex("#8A7A5C"), 0.05f);
            Material glow = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "ExitGlow", BlobShader);
            glow.SetColor("_Color", new Color(1.5f, 0.95f, 0.5f, 0.55f));
            EditorUtility.SetDirty(glow);
            int n = 0;
            foreach (var (goal, _, zone) in ctx.Goals)
            {
                Transform z = zone.transform;
                foreach (string hide in new[] { "ExitPad", "ExitLabel" })
                {
                    Transform h = z.Find(hide);
                    if (h != null && h.TryGetComponent(out Renderer hr)) hr.enabled = false;
                }
                if (goal.IsWalkOutro)
                {
                    // Review 2026-12-08: at the end of the walk down the mat read as a yellow plate. The exit there is the
                    // stone threshold + lantern pair of ArtParts SM_R8_ExitThreshold, so no mat; the peach skylight spot
                    // becomes the lanterns' warm pool (a low point light at the uphill edge, where the walk arrives).
                    Transform sky = z.Find("Skylight");
                    if (sky != null && sky.TryGetComponent(out Light l))
                    {
                        sky.localPosition = new Vector3(0f, 0.85f, goal.size.z / 2f - 0.35f);
                        sky.localRotation = Quaternion.identity;
                        l.type = LightType.Point;
                        l.color = Hex("#FFC27A");
                        l.intensity = 1.6f;
                        l.range = 4.5f;
                    }
                    n++;
                    continue;
                }
                float sx = goal.size.x, sz = goal.size.z, b = 0.12f;
                Part("SnowInnExit_Mat", z, new Vector3(0f, 0.003f, 0f), new Vector3(sx - 2 * b, 0.006f, sz - 2 * b), mat);
                Part("SnowInnExit_FrameN", z, new Vector3(0f, 0.006f, (sz - b) / 2), new Vector3(sx, 0.012f, b), frame);
                Part("SnowInnExit_FrameS", z, new Vector3(0f, 0.006f, -(sz - b) / 2), new Vector3(sx, 0.012f, b), frame);
                Part("SnowInnExit_FrameE", z, new Vector3((sx - b) / 2, 0.006f, 0f), new Vector3(b, 0.012f, sz - 2 * b), frame);
                Part("SnowInnExit_FrameW", z, new Vector3(-(sx - b) / 2, 0.006f, 0f), new Vector3(b, 0.012f, sz - 2 * b), frame);
                var g = new GameObject("SnowInnExit_Glow");
                g.transform.SetParent(z, false);
                g.transform.localPosition = new Vector3(0f, 0.008f, 0f);
                g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                g.transform.localScale = new Vector3((sx - 2 * b) * 0.8f, (sz - 2 * b) * 0.8f, 1f);
                g.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var gr = g.AddComponent<MeshRenderer>();
                gr.sharedMaterial = glow;
                gr.shadowCastingMode = ShadowCastingMode.Off;
                n++;
            }
            return n;
        }

        static void Part(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Extra width of a standing door's posts and head in SnowInn (review r1 second phase: posts &gt;= 0.2 m;
        /// the gameplay frame is 0.15 m). Renderers only, outward from the opening: the collider stays 0.15 m.</summary>
        public const float StandingPostGrow = 0.07f;

        /// <summary>
        /// Review r1 second phase: standing-door posts read as posts (&gt;= 0.2 m). Each face's JambL / JambR / Head
        /// renderer grows outward (away from the opening) and the head upward, so the opening stays the 2.2 m the
        /// colliders give. The halves are already split at the door plane and coloured by their face's kind.
        /// </summary>
        static int StandingPosts(LevelBuildContext ctx)
        {
            int n = 0;
            float g = StandingPostGrow;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.standingDoors == null || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                foreach (StandingDoorLayout sd in room.standingDoors)
                {
                    Vector3 t = sd.Tangent;
                    Vector3 at = new Vector3(Mathf.Abs(t.x), Mathf.Abs(t.y), Mathf.Abs(t.z));
                    foreach (bool back in new[] { false, true })
                    {
                        string prefix = $"DoorFrame_{sd.FaceDoor(back).socketId}";
                        foreach (string part in new[] { "_JambL", "_JambR" })
                        {
                            Transform j = geometry.Find(prefix + part);
                            if (j == null) continue;
                            float sign = Mathf.Sign(Vector3.Dot(j.localPosition - sd.center, t));
                            j.localPosition += t * (sign * g * 0.5f) + Vector3.up * (g * 0.5f);
                            j.localScale += at * g + Vector3.up * g;
                            n++;
                        }
                        Transform head = geometry.Find(prefix + "_Head");
                        if (head == null) continue;
                        head.localPosition += Vector3.up * (g * 0.5f);
                        head.localScale += at * (2f * (StandingDoorLayout.FrameThickness + g)) + Vector3.up * g;
                        n++;
                    }
                }
            }
            return n;
        }

        // ------------------------------------------------------------------------------------------ door tags

        public const string TagName = "SnowInnTag";
        public const float TagWidth = 0.44f, TagHeight = 0.6f, TagNameSize = 0.17f, TagLinkSize = 0.1f;

        /// <summary>
        /// User 2026-11-30 (review r1 P0-5): the door names become small dark-wood tags with Ivory letters beside the jamb
        /// at about eye height, half the Greybox board, flush on the wall; a hatch's tag lies outside its frame. Only the
        /// look and the plate's place change: the DoorNameplate, its two TextMesh lines and their text stay (the scanner /
        /// nameplate text tests read them). The Greybox board is removed. Never a collider.
        /// </summary>
        static int WoodenTags(LevelBuildContext ctx)
        {
            // warm floor: the tag stays dark wood brown under the cool moon (URP Lit turned it navy)
            Material wood = Shaded("TagWood", LacquerShader, Hex("#4A3226"), Hex("#8C7A6C"), 0.12f);
            Material cap = Shaded("TagCap", LacquerShader, Hex("#2A1E18"), Hex("#8C7A6C"), 0.1f);
            var timber = AssetDatabase.LoadAssetAtPath<GameObject>(
                ArtParts.ModelPath("WayfindingAndArtV2/SM_NSW_C6_CedarTag"));
            var timberMesh = timber != null ? timber.GetComponentInChildren<MeshFilter>(true) : null;
            var timberRenderer = timberMesh != null ? timberMesh.GetComponent<MeshRenderer>() : null;
            bool crafted = Environment.GetEnvironmentVariable("NULLSPACE_CEDAR_TAGS_OFF") != "1" &&
                timberRenderer != null && timberMesh.sharedMesh != null && timberMesh.sharedMesh.bounds.size.z > .001f;
            Material endgrain = crafted ? Shaded("TagEndgrain", LacquerShader, Hex("#725441"), Hex("#9A8172"), 0.1f) : null;
            const float safeTextWidth = 0.384f;
            var linkSamples = crafted ? DoorLabels.DisplayNames(ctx.Level).Values
                .Select(DoorNameplate.LinkText).Append(DoorNameplate.Unlinked).Distinct().ToArray() : Array.Empty<string>();
            int n = 0;
            foreach (NullSpace.Rooms.DoorNameplate plate in UnityEngine.Object.FindObjectsByType<NullSpace.Rooms.DoorNameplate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform pt = plate.transform;
                Transform nameLine = pt.Find(GreyboxRoomBuilder.NameplateNameLine);
                Transform linkLine = pt.Find(GreyboxRoomBuilder.NameplateLinkLine);
                if (nameLine == null || linkLine == null || pt.Find(NameplateDecor.BoardName) != null) continue;
                Transform socket = pt.parent;
                if (socket == null) continue;
                RoomLayout room = null;
                DoorLayout door = null;
                foreach (RoomLayout r0 in ctx.Level.rooms)
                {
                    door = r0.FindDoorOrFace(socket.name);   // socket objects are named by their socket id
                    if (door != null) { room = r0; break; }
                }
                if (door == null) continue;
                // C6-E3b: only the POND wall-mounted tags need a longer view distance.
                // The floor hatch keeps its orientation and reveal, with a wider low-profile tag.
                bool pondRoom = ctx.Level.levelId == "Level_C6_SnowInn" && room.roomId == "Room_POND";
                bool pondHatch = pondRoom && door.IsHatch;
                bool pondTag = pondRoom && !door.IsHatch;
                bool pondUpper = pondTag && socket.name == "Socket_POND_UP";
                float tagWidth = pondUpper ? 1.12f : pondTag ? 1.04f : pondHatch ? 0.66f : TagWidth;
                float tagHeight = pondTag ? 0.52f : pondHatch ? 0.50f : TagHeight;
                float numberSize = pondUpper ? 0.42f : pondTag ? 0.35f : pondHatch ? 0.27f : TagNameSize;
                float lineWidth = pondTag || pondHatch ? tagWidth - 0.10f : safeTextWidth;
                float jamb = door.width * 0.5f + door.frameThickness + tagWidth * 0.5f + 0.06f;
                float y = door.IsHatch ? door.height * 0.5f : Mathf.Min(1.5f, door.height - 0.4f);
                float x = BestSide(socket, room, door, jamb, y);
                if (pondTag)
                {
                    // Above the lintel on all but the upper entrance, where the eaves start
                    // immediately above its head. The BOX ONLY strip stays independent.
                    x = pondUpper ? -1.87f : 0f;
                    y = pondUpper ? 2.23f
                        : socket.name == "Socket_POND_R" ? door.height + 0.82f : door.height + 0.52f;
                }
                pt.localPosition = new Vector3(x, y, pt.localPosition.z);
                nameLine.localPosition = new Vector3(0f, 0.1f, 0f);
                linkLine.localPosition = new Vector3(0f, -0.12f, 0f);
                foreach (var (line, size) in new[] { (nameLine, numberSize), (linkLine, pondTag ? 0.14f : TagLinkSize) })
                {
                    TextMesh t = line.GetComponent<TextMesh>();
                    t.characterSize = size / 6.4f;
                    t.color = NullSpacePalette.Ivory;
                }
                // Shift the rendered stack, not the socket's nameplate transform (runtime layout contract).
                float tagStandOff = !crafted || door.IsStandingFace ? 0f
                    : room.roomId == "Room_YARD" ? 0.15f : room.roomId == "Room_GATE" ? 0.33f : 0f;
                if (crafted)
                {
                    nameLine.localPosition -= new Vector3(0f, 0f, tagStandOff);
                    linkLine.localPosition -= new Vector3(0f, 0f, tagStandOff);
                    FitTagLine(nameLine.GetComponent<TextMesh>(), lineWidth, Array.Empty<string>());
                    FitTagLine(linkLine.GetComponent<TextMesh>(), lineWidth, linkSamples);
                }
                // named as Greybox's board: NameplateDecor (runs later) adds none, and the board contract (Ivory letters
                // on a board) still holds
                var tag = new GameObject(NameplateDecor.BoardName);
                tag.transform.SetParent(pt, false);
                tag.transform.localPosition = new Vector3(0f, 0f, 0.012f);
                tag.transform.localScale = new Vector3(tagWidth, tagHeight, 0.02f);
                tag.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var r = tag.AddComponent<MeshRenderer>();
                r.sharedMaterial = wood;
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (crafted)
                {
                    var mb = timberMesh.sharedMesh.bounds;
                    // Match the selected plaque dimensions without changing the socket or any collider.
                    var sc = new Vector3(tagWidth / mb.size.x, tagHeight / mb.size.y, 0.02f / mb.size.z);
                    tag.transform.localScale = sc;
                    tag.transform.localPosition = new Vector3(-mb.center.x * sc.x, -mb.center.y * sc.y, 0.002f - mb.min.z * sc.z - tagStandOff);
                    tag.GetComponent<MeshFilter>().sharedMesh = timberMesh.sharedMesh;
                    r.sharedMaterials = timberRenderer.sharedMaterials.Select(m =>
                        m != null && m.name.IndexOf("Endgrain", StringComparison.OrdinalIgnoreCase) >= 0 ? endgrain : wood).ToArray();
                }
                // The cap follows the selected board width; the thin depth stays the same.
                var top = new GameObject(TagName + "_Cap");
                top.transform.SetParent(pt, false);
                top.transform.localPosition = new Vector3(0f, tagHeight * 0.5f + 0.015f, -tagStandOff);
                top.transform.localScale = new Vector3(tagWidth + 0.06f, 0.03f, 0.05f);
                top.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var tr = top.AddComponent<MeshRenderer>();
                tr.sharedMaterial = cap;
                tr.shadowCastingMode = ShadowCastingMode.Off;
                if (pondRoom)
                {
                    // Keep the gameplay nameplate in its original depth and orientation.
                    // Apply the same reviewed visual placement to its four renderers instead.
                    float depth = pondUpper ? 0.109f : pondTag ? 0.065f : pondHatch ? 0.026f : 0f;
                    Quaternion rotation = pondHatch ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
                    foreach (Transform part in new[] { nameLine, linkLine, tag.transform, top.transform })
                    {
                        part.localPosition = rotation * part.localPosition - Vector3.forward * depth;
                        part.localRotation = rotation * part.localRotation;
                    }
                }
                n++;
            }
            return n;
        }

        // Narrow the line, not its glyph height. Reconnects use the same live TextMesh and any destination fits.
        static void FitTagLine(TextMesh text, float maxWidth, string[] samples)
        {
            if (!text.TryGetComponent(out MeshRenderer r)) return;
            string kept = text.text;
            float measured = r.localBounds.size.x;
            foreach (string sample in samples)
            {
                text.text = sample;
                measured = Mathf.Max(measured, r.localBounds.size.x);
            }
            text.text = kept;
            Vector3 sc = text.transform.localScale;
            if (measured * sc.x > maxWidth)
            {
                sc.x = maxWidth / measured;
                text.transform.localScale = sc;
            }
        }

        /// <summary>The jamb side (socket-local x = +-<paramref name="jamb"/>) that keeps the tag on the wall: inside the
        /// room's face and clear of the other doors and windows on it; the right side by default.</summary>
        static float BestSide(Transform socket, RoomLayout room, DoorLayout door, float jamb, float y)
        {
            Transform roomRoot = socket.parent != null ? socket.parent.parent : null;   // DoorSockets / room root
            // a standing door's two faces put their tags back to back: the same world side for both
            if (door.IsStandingFace)
                return Vector3.Dot(socket.TransformDirection(Vector3.right), new Vector3(1f, 0f, 0.01f)) >= 0f ? jamb : -jamb;
            foreach (float sx in new[] { 1f, -1f })
            {
                if (roomRoot == null) return sx * jamb;
                Vector3 p = roomRoot.InverseTransformPoint(socket.TransformPoint(new Vector3(sx * jamb, y, 0f)));
                float halfX = room.size.x * 0.5f - TagWidth * 0.5f - 0.05f, halfZ = room.size.z * 0.5f - TagWidth * 0.5f - 0.05f;
                bool inside = Mathf.Abs(p.x) <= halfX + room.wallThickness + 0.3f && Mathf.Abs(p.z) <= halfZ + room.wallThickness + 0.3f
                              && (door.IsHatch ? Mathf.Abs(p.x) <= halfX && Mathf.Abs(p.z) <= halfZ
                                               : (Mathf.Abs(Vector3.Dot(socket.localRotation * Vector3.right, Vector3.right)) > 0.5f ? Mathf.Abs(p.x) <= halfX : Mathf.Abs(p.z) <= halfZ));
                bool clear = true;
                foreach (DoorLayout other in room.doors)
                {
                    if (other == door || other.wall != door.wall) continue;
                    Transform os = socket.parent.Find(other.socketId);
                    if (os == null) continue;
                    Vector3 q = socket.InverseTransformPoint(os.position);
                    if (Mathf.Abs(q.x - sx * jamb) < other.width * 0.5f + other.frameThickness + TagWidth * 0.5f + 0.05f) clear = false;
                }
                if (inside && clear) return sx * jamb;
            }
            return jamb;
        }

        // ------------------------------------------------------------------------------------------ sky, light, post

        static void Atmosphere(LevelBuildContext ctx)
        {
            Material sky = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Sky", SkyShader);
            sky.SetFloat("_Exposure", 1f);
            // = igeom.py SKY_STOPS (set here: an existing material keeps old property values)
            // Review 2026-12-08: the dusk ramp was a saturated red block over the gate; one step toward rose-grey (the
            // compiled rooms' bake keeps igeom SKY_STOPS, which only light the interiors).
            sky.SetColor("_Horizon", Hex("#E29A8E"));
            sky.SetColor("_Low", Hex("#C98C9A"));
            sky.SetColor("_Mid", Hex("#96709A"));
            sky.SetColor("_Zenith", Hex("#4E4474"));
            sky.SetVector("_GlowDir", new Vector4(0.35f, 0f, 1f, 0f));   // review r1 P1-1: the rose glow ahead of the player (yard looks north)
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            ctx.PlayerCamera.clearFlags = CameraClearFlags.Skybox;
            ctx.PlayerCamera.farClipPlane = Mathf.Max(ctx.PlayerCamera.farClipPlane, 700f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColour;
            // Dusk fog (review 2026-12-08: the far ridges recede a step, greyer); night / dawn keep
            // SnowInnActLook.NightDawnFog (45-420 m).
            RenderSettings.fogStartDistance = 26f;
            RenderSettings.fogEndDistance = 300f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#EBD7C5") * 0.9f;
            RenderSettings.ambientEquatorColor = Hex("#C8B4A6") * 0.7f;
            RenderSettings.ambientGroundColor = Hex("#524941");

            GameObject sun = GameObject.Find("Directional Light");
            if (sun != null && sun.TryGetComponent(out Light moon))
            {
                sun.name = "Moon";
                sun.transform.rotation = Quaternion.LookRotation(MoonDirection, Vector3.up);
                moon.color = Moon;
                moon.intensity = 0.7f;
                moon.shadows = LightShadows.Soft;
            }
            // C6-L1: the act look (dusk / night / dawn) follows ActDirector at runtime; dusk = everything above as built
            new GameObject("SnowInnActLook").AddComponent<NullSpace.Rendering.SnowInnActLook>();

            var cameraData = ctx.PlayerCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            var volume = new GameObject("SnowInnVolume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = VolumeProfileAsset();
        }

        static T Override<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet(out T c))
            {
                c = p.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, p);
            }
            EditorUtility.SetDirty(c);
            return c;
        }

        static VolumeProfile VolumeProfileAsset()
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}Volume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            // Repair profiles generated before the overrides were saved as sub-assets.
            profile.components.RemoveAll(component => component == null);
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);   // user 2026-11-30: ACES pushed red to magenta
            var bloom = Override<Bloom>(profile);
            bloom.intensity.Override(0.4f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(Hex("#FFD7B0"));
            bloom.highQualityFiltering.Override(true);
            var colour = Override<ColorAdjustments>(profile);
            colour.postExposure.Override(0.3f);
            colour.contrast.Override(8f);
            colour.saturation.Override(6f);
            Override<Vignette>(profile).intensity.Override(0.22f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ------------------------------------------------------------------------------------------ snow and steam

        /// <summary>Levels with steam doors (a SteamSystem): the SnowInn presenter (billows along the sill, never a
        /// light shaft) instead of the greybox one; it registers itself through ISteamPresenter at runtime.</summary>
        static bool InstallSteam()
        {
            var system = UnityEngine.Object.FindAnyObjectByType<NullSpace.Puzzles.SteamSystem>(FindObjectsInactive.Include);
            if (system == null) return false;
            Material puff = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "SteamPuff", ParticleShader);
            puff.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Steam.png"));
            puff.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(puff);
            // the melt effects (IceBlock.SetEffectsMaterial: crack lines, vapour / burst puffs) copy SteamSystem's steam
            // material: give them the SnowInn particle shader (soft, cool grey, same names _BaseMap / _BaseColor)
            Material effects = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "MeltEffects", ParticleShader);
            effects.SetColor("_BaseColor", new Color(0.86f, 0.88f, 0.93f, 0.85f));
            effects.SetFloat("_SoftFade", 0.25f);
            EditorUtility.SetDirty(effects);
            system.SteamMaterial = effects;
            EditorUtility.SetDirty(system);
            // the melt sounds are synthesised on first play (~47 ms): build them at level start (measured spikes)
            system.gameObject.AddComponent<NullSpace.Rendering.SnowInnMeltPrewarm>();
            var presenter = system.gameObject.AddComponent<NullSpace.Rendering.SnowInnSteamPresenter>();
            presenter.PuffMaterial = puff;
            // r7: the wet track from the sill to the ice the steam melts
            presenter.TrailMaterial = ShaderDefaults(MaterialPrefix + "SteamTrail", SteamTrailShader);
            return true;
        }

        // ------------------------------------------------------------------------------------------ Ch6 P2 footprints / shoji

        public const string WaterShader = "NullSpace/SHD_SnowInn_Water";
        public const string SteamTrailShader = "NullSpace/SHD_SnowInn_SteamTrail";

        /// <summary>
        /// A generated material whose look lives entirely in its shader's defaults (water, steam trail): reset to them on
        /// every generate, so tuning a default reaches the existing (gitignored) asset in every worktree.
        /// </summary>
        static Material ShaderDefaults(string name, string shaderName)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, shaderName);
            var defaults = new Material(mat.shader);
            mat.CopyPropertiesFromMaterial(defaults);
            mat.renderQueue = -1;
            UnityEngine.Object.DestroyImmediate(defaults);
            return mat;
        }

        /// <summary>Ch6 P2 §9 ③ levels with pools: the hot-spring look (Rendering/SnowInnWaterPresenter, registered at runtime
        /// through IWaterPresenter). Each pool's mirror pane draws SHD_SnowInn_Water (its PlanarMirror is the reflection); the
        /// inlet stream is pale translucent water, the waterline a wet stain, valve / inlet hardware iron and brass (red stays
        /// on reconfigurable frames only), a pool's float a hinoki deck with stone rims. In a compiled bath hall the greybox
        /// navy block edges go (the shell draws a stone coping). Renderers only, never a collider.</summary>
        static int InstallWater(LevelBuildContext ctx, List<string> compiledRooms)
        {
            var system = UnityEngine.Object.FindAnyObjectByType<NullSpace.Puzzles.WaterSystem>(FindObjectsInactive.Include);
            if (system == null) return 0;
            Material water = ShaderDefaults(MaterialPrefix + "Water", WaterShader);
            if (ctx.Rooms.ContainsKey("Room_POND"))
            {
                Material frozen = ShaderDefaults(MaterialPrefix + "PondFrozen", IceShader);
                frozen.SetFloat("_Floor", 1f);
                frozen.SetFloat("_PondSheet", 1f);
                frozen.SetFloat("_Smoothness", 0.48f);
                EditorUtility.SetDirty(frozen);
                system.GardenIceLook = frozen;
            }
            Material stream = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "WaterStream", "Universal Render Pipeline/Unlit");
            stream.SetColor("_BaseColor", new Color(0.78f, 0.88f, 0.94f, 0.5f));
            stream.SetFloat("_Surface", 1f);
            stream.SetFloat("_Blend", 0f);
            stream.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            stream.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            stream.SetFloat("_ZWrite", 0f);
            stream.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            stream.SetOverrideTag("RenderType", "Transparent");
            stream.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(stream);
            Material line = Lit("WaterLine", Hex("#3A4652"), 0.7f);
            Material iron = Lit("Iron", Hex("#2B3140"), 0.45f);
            Material brass = Lit("Brass", Hex("#B08A4A"), 0.55f);
            Material hinoki = Lit("Hinoki", Hex("#A88A5C"), 0.25f);
            Material coping = Lit("Coping", Hex("#8E8A9C"), 0.2f);
            var floats = new HashSet<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
                foreach (PoolLayout pool in room.pools)
                    foreach (string f in pool.floats) floats.Add("Platform_" + f);
            int n = 0;
            foreach (KeyValuePair<string, Transform> pair in ctx.Rooms)
            {
                bool compiled = compiledRooms.Contains(pair.Key);
                foreach (Renderer r in pair.Value.GetComponentsInChildren<Renderer>(true))
                {
                    string mn = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                    string parent = r.transform.parent != null ? r.transform.parent.name : "";
                    if (r.name.StartsWith("Pool_", StringComparison.Ordinal) && r.name.EndsWith("_Mirror", StringComparison.Ordinal))
                    {
                        r.sharedMaterial = water;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                    else if (mn == "MAT_Greybox_Ch6_WaterRipple") r.sharedMaterial = stream;
                    else if (mn == "MAT_Greybox_Ch6_WaterLine") r.sharedMaterial = line;
                    else if (mn == "MAT_Greybox_Ch6_WaterMetal") r.sharedMaterial = iron;
                    else if (mn == "MAT_Greybox_Ch6_WaterHandle") r.sharedMaterial = brass;
                    else if (compiled && r.name.StartsWith("FixtureEdge_", StringComparison.Ordinal)) r.enabled = false;
                    else if (floats.Contains(parent)) r.sharedMaterial = r.name.EndsWith("_Deck", StringComparison.Ordinal) ? hinoki : coping;
                    else continue;
                    n++;
                }
            }
            if (system.GetComponent<NullSpace.Rendering.SnowInnWaterPresenter>() == null)
                system.gameObject.AddComponent<NullSpace.Rendering.SnowInnWaterPresenter>();
            return n;
        }

        public const string FootprintShader = "NullSpace/SHD_SnowInn_Footprint", ShojiPaperShader = "NullSpace/SHD_SnowInn_ShojiPaper";

        /// <summary>Ch6 P2 §6: the SnowInn footprint presenter (lit dents in the snow, registered through
        /// IFootprintPresenter). In a compiled courtyard the trail's stone lantern is drawn by the shell: the greybox
        /// lantern's stone / fire renderers are hidden (its collider and bell stay; the bell turns bronze), the start
        /// circle becomes a faint stone-grey ring.</summary>
        static int InstallFootprints(LevelBuildContext ctx, List<string> compiledRooms)
        {
            var system = UnityEngine.Object.FindAnyObjectByType<NullSpace.Puzzles.FootprintSystem>(FindObjectsInactive.Include);
            if (system == null) return 0;
            Material print = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Footprint", FootprintShader);
            EditorUtility.SetDirty(print);
            system.gameObject.AddComponent<NullSpace.Rendering.SnowInnFootprintPresenter>().PrintMaterial = print;
            Material bell = Lit("Bell", Hex("#8A5A34"), 0.55f);
            Material ring = Lit("StartRing", Hex("#8C88A6"), 0.1f);
            int n = 0;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.footprints == null || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                bool shell = compiledRooms.Contains(room.roomId);
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.name.StartsWith("Lantern_", StringComparison.Ordinal) && !(r.transform.parent != null && r.transform.parent.name == "StartCircle")) continue;
                    if (r.name.EndsWith("_Bell", StringComparison.Ordinal)) { r.sharedMaterial = bell; n++; }
                    else if (shell && (r.name.EndsWith("_Base", StringComparison.Ordinal) || r.name.EndsWith("_Post", StringComparison.Ordinal)
                                       || r.name.EndsWith("_Fire", StringComparison.Ordinal) || r.name.EndsWith("_Cap", StringComparison.Ordinal)))
                    { r.enabled = false; n++; }
                    else if (r.transform.parent != null && r.transform.parent.name == "StartCircle") { r.sharedMaterial = ring; n++; }
                }
            }
            return n;
        }

        /// <summary>Ch6 P2 §7: the SnowInn shoji presenter (amber paper, soft silhouettes, registered through
        /// IShojiPresenter); paper in SHD_SnowInn_ShojiPaper (it draws the lattice: the greybox kumiko bars are hidden),
        /// frames / stands / lantern wood dark, the lantern's paper glowing, and the held lantern smaller and nearer the
        /// screen edge (SnowInnHeldLamp: children only).</summary>
        static int InstallShoji()
        {
            var system = UnityEngine.Object.FindAnyObjectByType<NullSpace.Puzzles.ShojiSystem>(FindObjectsInactive.Include);
            if (system == null) return 0;
            Material paper = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "ShojiPaper", ShojiPaperShader);
            EditorUtility.SetDirty(paper);
            paper.SetColor("_Shadow", new Color(0.13f, 0.08f, 0.09f));   // lead r2: near-black silhouettes, readable from 5 m
            Material lampPaper = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "LampPaper", ShojiPaperShader);
            lampPaper.SetFloat("_Lit", 1f);
            lampPaper.SetVector("_Cell", new Vector4(0.1f, 0.11f, 0f, 0f));
            lampPaper.SetFloat("_Bar", 0.008f);
            lampPaper.SetVector("_Hot", new Vector4(0f, 0f, 0.35f, 0f));
            lampPaper.SetFloat("_GlowIntensity", 2.2f);
            EditorUtility.SetDirty(lampPaper);
            Material wood = Lit("ShojiWood", Wood, 0.3f);
            system.gameObject.AddComponent<NullSpace.Rendering.SnowInnShojiPresenter>().PaperMaterial = paper;
            int n = 0;
            foreach (NullSpace.Puzzles.ShojiPanel panel in UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.ShojiPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (Renderer r in panel.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.EndsWith("_Paper", StringComparison.Ordinal)) { r.sharedMaterial = paper; n++; }
                else if (r.name.Contains("_Kumiko")) { r.enabled = false; n++; }
                else if (r.name.Contains("_Frame")) { r.sharedMaterial = wood; n++; }
            }
            foreach (NullSpace.Puzzles.LampSocket stand in UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.LampSocket>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (Renderer r in stand.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = wood; n++; }
            foreach (NullSpace.Puzzles.ShojiLamp lamp in UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.ShojiLamp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (Renderer r in lamp.GetComponentsInChildren<Renderer>(true))
                { r.sharedMaterial = r.name.EndsWith("_Paper", StringComparison.Ordinal) ? lampPaper : wood; n++; }
                lamp.gameObject.AddComponent<NullSpace.Rendering.SnowInnHeldLamp>();
            }
            return n;
        }

        static int Weather(LevelBuildContext ctx, SnowInnCompiledRoom exterior)
        {
            RoomLayout yard = ctx.Level.rooms.FirstOrDefault(r => r.IsExterior);
            if (yard == null) return 0;
            Texture2D flake = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Flake.png");
            Texture2D puff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Steam.png");
            Material snowMat = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Snow", ParticleShader);
            snowMat.SetTexture("_BaseMap", flake);
            snowMat.SetColor("_BaseColor", new Color(0.92f, 0.9f, 1.05f, 0.9f));
            // review r1 P2: far flakes went sub-pixel and twinkled - keep them at least ~1 px and fade them out by 36 m
            snowMat.SetFloat("_SoftFade", 0f);
            snowMat.SetFloat("_FarStart", 22f);
            snowMat.SetFloat("_FarFade", 14f);
            EditorUtility.SetDirty(snowMat);

            // snow over the open ground in front of the buildings (never inside a room: the box stops at the rooms)
            Vector3 c = yard.position;
            float zMax = c.z + yard.size.z * 0.5f + 0.2f;
            foreach (RoomLayout r in ctx.Level.rooms)
                if (!r.IsExterior && r.position.y > -1f && r.position.y < 6f)
                    zMax = Mathf.Min(zMax, r.position.z - r.size.z * 0.5f - r.wallThickness - 0.2f);
            float zMin = c.z - yard.size.z * 0.5f - 10f;
            var snow = new GameObject(SnowName);
            snow.transform.position = new Vector3(c.x + 4f, 14f, (zMin + zMax) * 0.5f);
            var ps = snow.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = 18f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // §1.5: snow falls world-down, never with a shell
            main.maxParticles = 7000;
            main.startColor = new Color(1f, 1f, 1f, 1f);
            var emission = ps.emission;
            emission.rateOverTime = 300f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(yard.size.x + 26f, 0.5f, zMax - zMin);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.95f, -0.7f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;
            var pr = snow.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = snowMat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.maxParticleSize = 0.012f;
            pr.minParticleSize = 0.0011f;

            if (exterior?.Manifest.steam == null) return 0;
            Material steamMat = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Steam", ParticleShader);
            steamMat.SetTexture("_BaseMap", puff);
            steamMat.SetColor("_BaseColor", new Color(1f, 0.96f, 1f, 0.16f));
            EditorUtility.SetDirty(steamMat);
            float[] s = exterior.Manifest.steam;
            int vents = 0;
            for (int i = 0; i + 3 < s.Length; i += 4, vents++)
            {
                var go = new GameObject($"{SteamPrefix}{vents}");
                go.transform.position = new Vector3(s[i], s[i + 1], s[i + 2]);
                go.transform.rotation = Quaternion.LookRotation(Vector3.up);
                var st = go.AddComponent<ParticleSystem>();
                st.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = st.main;
                m.loop = true;
                m.prewarm = true;
                m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.maxParticles = 60;
                var e = st.emission;
                e.rateOverTime = 4.5f; // scenery only, steam doors use SnowInnSteamPresenter
                var sh = st.shape;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = s[i + 3];
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var v = st.velocityOverLifetime;
                v.enabled = true;
                v.space = ParticleSystemSimulationSpace.World;
                v.x = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
                v.y = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);   // steam rises world-up (−CellGravity)
                v.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                var sz = st.sizeOverLifetime;
                sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                var col = st.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var rot = st.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = steamMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sortingFudge = 1f;
            }
            return vents;
        }
    }

    /// <summary>One compiled snow-inn room / exterior on disk: manifest + model + light atlas, checked against the inputs.</summary>
    public sealed class SnowInnCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public ManifestData Manifest;

        public static string FolderOf(string levelId, string roomId) => $"{SnowInnLevelStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with why == null when there simply is no compiled asset.</summary>
        public static bool TryLoad(string levelId, string roomId, out SnowInnCompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string folder = FolderOf(levelId, roomId);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            var manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath));
            string expected;
            try { expected = HashOf($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json", roomId); }
            catch (IOException e)
            {
                why = $"compiled asset input missing or unreadable: {e.Message}";
                return false;
            }
            if (manifest.hash != expected)
            {
                why = $"stale compiled asset (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run Tools/Blender/ch6/inn/compile_level.sh {levelId}";
                return false;
            }
            string fbx = roomId == SnowInnLevelStyle.ExteriorId ? "Exterior.fbx" : "Room.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{fbx}");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = $"manifest without {fbx} / Light.exr"; return false; }
            room = new SnowInnCompiledRoom { Folder = folder, Model = model, Light = light, Manifest = manifest };
            return true;
        }

        public Material CreateMaterial()
        {
            string level = Path.GetFileName(Path.GetDirectoryName(Folder));
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(
                $"{SnowInnLevelStyle.MaterialPrefix}Compiled_{level}_{Path.GetFileName(Folder)}", SnowInnLevelStyle.ShellShader);
            mat.SetTexture("_Light", Light);
            mat.SetTexture("_Detail", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SnowInnLevelStyle.TexturesFolder}/TEX_SnowInn_Detail.png"));
            mat.SetFloat("_Exposure", SnowInnLevelStyle.Exposure);
            // C6-L2: rooms baked as sun / sky / lamp layers (R / G / B) are mixed per act by the shader
            mat.SetFloat("_Layered", Manifest.lightLayers == "sun,sky,lamp" ? 1f : 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        static byte[] Lf(string path) => Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n", "\n"));

        /// <summary>Matches ihash.py: canonical level projection, script version and room dressing sources.</summary>
        public static string HashOf(string levelJsonPath, string roomId)
        {
            bool exterior = roomId == SnowInnLevelStyle.ExteriorId;
            string[] scripts = exterior ? SnowInnLevelStyle.ExteriorScripts : SnowInnLevelStyle.RoomScripts;
            using var sha = SHA256.Create();
            JObject level;
            using (var file = File.OpenText(levelJsonPath))
            using (var reader = new JsonTextReader(file) { FloatParseHandling = FloatParseHandling.Decimal,
                                                         DateParseHandling = DateParseHandling.None })
                level = JObject.Load(reader);
            var data = new List<byte>(Encoding.UTF8.GetBytes(CanonicalDressing(LevelInputs(level, roomId))));
            data.AddRange(Encoding.UTF8.GetBytes($"\n{roomId}\n{SnowInnLevelStyle.StyleVersion}\n{ScriptVersion(scripts)}"));
            if (!exterior)
            {
                string levelId = (string)level["levelId"];
                JToken room = null;
                if (File.Exists(SnowInnLevelStyle.DressingInput))
                {
                    using var file = File.OpenText(SnowInnLevelStyle.DressingInput);
                    using var reader = new JsonTextReader(file) { FloatParseHandling = FloatParseHandling.Decimal,
                                                                   DateParseHandling = DateParseHandling.None };
                    room = JObject.Load(reader)["levels"]?[levelId]?[roomId];
                }
                data.AddRange(Encoding.UTF8.GetBytes("\n" + CanonicalDressing(room ?? new JObject())));
                var props = (room as JObject)?["props"] as JArray;
                if (props != null)
                {
                    foreach (string rel in props.OfType<JObject>().Select(obj => (string)obj["source"])
                               .Where(x => x != null).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal))
                    {
                        if (!System.Text.RegularExpressions.Regex.IsMatch(rel, @"\Aprops/[A-Za-z0-9_-]+\.blend\z"))
                            throw new InvalidDataException($"Unexpected SnowInn room prop path: {rel}");
                        using var source = File.OpenRead($"{SnowInnLevelStyle.ScriptsFolder}/{rel}");
                        var propHash = Hex(sha.ComputeHash(source));
                        data.AddRange(Encoding.UTF8.GetBytes($"\n{rel}\t{propHash}"));
                    }
                }
            }
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        // Keep in sync with ihash.py; list order is significant to geometry and its seeded dressing.
        static JObject LevelInputs(JObject level, string roomId)
        {
            static JObject Pick(JToken obj, string keys)
            {
                var output = new JObject();
                foreach (string key in keys.Split(' '))
                    if (obj?[key] is JToken value) output.Add(key, value.DeepClone());
                return output;
            }
            static IEnumerable<JObject> Objects(JToken obj, string key) =>
                (obj?[key] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>();
            static JArray Items(JToken obj, string key, string fields) =>
                new JArray(Objects(obj, key).Select(x => Pick(x, fields)));
            static JArray Blocks(JToken obj, bool exterior)
            {
                string[] prefixes = { "Yard_Wall", "Yard_Fence", "Lantern", "Pine", "Rock", "Onsen" };
                return new JArray(Objects(obj, "fixtures").Where(x =>
                {
                    string id = (string)x["id"];
                    return ((string)x["type"] ?? "Block") == "Block" && (exterior
                        ? prefixes.Any(p => id.StartsWith(p, StringComparison.Ordinal))
                        : !id.StartsWith("Dressing_", StringComparison.Ordinal));
                }).Select(x => Pick(x, "id center size")));
            }

            var rooms = Objects(level, "rooms");
            if (roomId != SnowInnLevelStyle.ExteriorId)
            {
                var r = rooms.First(x => (string)x["roomId"] == roomId);
                var output = Pick(r, "roomId type size position wallThickness");
                output["rotation"] = Pick(r["rotation"] as JObject, "allowedAxes");
                output["doors"] = Items(r, "doors", "wall width height frameThickness elevation up offset offsetZ socketId");
                output["windows"] = Items(r, "windows", "wall width height frameThickness elevation offset");
                output["shoji"] = Items(r, "shoji", "wall offset width elevation height");
                output["pools"] = Items(r, "pools", "id center");
                output["footprints"] = Items(r, "footprints", "id lantern");
                output["iceFloors"] = Items(r, "iceFloors", "face center size");
                output["fixtures"] = Blocks(r, false);
                return output;
            }

            var selected = new JArray();
            foreach (var r in rooms)
            {
                var entry = Pick(r, "type position size wallThickness");
                if (string.Equals((string)r["type"], "Exterior", StringComparison.OrdinalIgnoreCase))
                {
                    entry["roomId"] = r["roomId"].DeepClone();
                    entry["fixtures"] = Blocks(r, true);
                    entry["standingDoors"] = Items(r, "standingDoors", "center facing");
                }
                else
                {
                    decimal y = (decimal?)r["position"]?["y"] ?? 0;
                    if (y > -0.5m && y < 4m)
                        entry["windows"] = Items(r, "windows", "wall offset elevation height width");
                }
                selected.Add(entry);
            }
            return new JObject { ["rooms"] = selected, ["playerSpawn"] = Pick(level["playerSpawn"], "position") };
        }

        static string CanonicalDressing(JToken selected)
        {
            static string Quoted(string text) => JsonConvert.ToString(text, '"', StringEscapeHandling.EscapeNonAscii)
                .Replace("\u007f", "\\u007f");
            static string Encode(JToken value)
            {
                if (value is JObject obj)
                    return "{" + string.Join(",", obj.Properties().OrderBy(p => p.Name, StringComparer.Ordinal)
                        .Select(p => Quoted(p.Name) + ":" + Encode(p.Value))) + "}";
                if (value is JArray arr)
                    return "[" + string.Join(",", arr.Select(Encode)) + "]";
                if (value.Type == JTokenType.Float)
                    return ((decimal)value).ToString("0.############################", CultureInfo.InvariantCulture);
                if (value.Type == JTokenType.String)
                    return Quoted((string)value);
                return value.ToString(Formatting.None);
            }
            return Encode(selected);
        }

        public static string ScriptVersion(string[] scripts)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>();
            foreach (string rel in scripts)
            {
                data.AddRange(Encoding.UTF8.GetBytes(Path.GetFileName(rel) + "\n"));
                data.AddRange(Lf($"{SnowInnLevelStyle.ScriptsFolder}/{rel}"));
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
            public string dressingKind;
            /// <summary>Exterior only: steam vents, flat (Unity x, y, z, radius) per vent.</summary>
            public float[] steam;
            public int lightmap;
            public float texelsPerMetre;
            /// <summary>C6-L2: "sun,sky,lamp" = Light.exr packs three luminance layers in R / G / B; empty = one mixed bake.</summary>
            public string lightLayers;
        }
    }

    /// <summary>Import settings for the compiled snow-inn assets (as the Boullée compiled import).</summary>
    public sealed class SnowInnCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(SnowInnLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);
        bool Texture => assetPath.StartsWith(SnowInnLevelStyle.TexturesFolder + "/", StringComparison.Ordinal);

        public override uint GetVersion() => 3;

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
            mi.weldVertices = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.generateSecondaryUV = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = false;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;
        }

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (Compiled)
            {
                ti.sRGBTexture = false;
                // review r1 P2: the exterior's 2048 atlas gets mips (far snow shimmered without them); the shader clamps
                // to mip 2 because islands sit 4 texels apart. Rooms stay without (seen close, mip 0 anyway).
                ti.mipmapEnabled = assetPath.Contains("/Exterior/");
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 4096;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
                ps.overridden = true;
                ps.maxTextureSize = 4096;
                ps.format = TextureImporterFormat.BC6H;
                ps.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(ps);
            }
            else if (Texture)
            {
                bool shoji = assetPath.Contains("Shoji");
                bool data = assetPath.Contains("Detail");     // tiling detail map: linear data, repeats
                ti.sRGBTexture = !data;
                ti.alphaIsTransparency = !shoji && !data;
                ti.mipmapEnabled = true;
                ti.wrapMode = data ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = shoji ? 4 : 1;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
