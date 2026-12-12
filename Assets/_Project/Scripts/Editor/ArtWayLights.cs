using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Polish 2026-11-19 (user playtest, chapter 1 level 04): the way on and the way back read by light alone. Art data
    /// (<c>Data/Styles/WayLights.json</c>), not level data. SHD_Stylized_Flat bands a light's luminance (its colour is
    /// ignored), so "warm vs cool" is made with light vs shade: lit floors read Peach-Ivory (plus the baked warm bounce),
    /// shaded ones fall into the Navy-violet shade band.
    /// <list type="bullet">
    /// <item><b>spills</b>: a light just inside a door shining into its room (the way on), on the socket so it turns with
    /// a shell; <see cref="DoorLightSpill"/> eases it between <c>open</c> (door walkable) and <c>closed</c>. Added
    /// disabled, so never a bake input (a rotatable shell's bake stays valid).</item>
    /// <item><b>shafts</b>: an open-roofed room gets an open Navy lattice on its wall tops and a high shadowed spot behind
    /// it, so a beam-striped pool of light lies on the floor in front of the wall named by <c>toward</c>.</item>
    /// <item><b>shades</b>: an open-roofed room gets a close louvred canopy (the room you came from sits in shade, with
    /// thin sun slits).</item>
    /// </list>
    /// Shafts and shades are real light and geometry: the level's fixed rooms re-bake. Renderers and lights only, no colliders.
    /// </summary>
    public static class ArtWayLights
    {
        /// <summary>Before/after captures: "1" builds nothing (shared by <see cref="ArtWayLights"/> and <see cref="ArtDoorDiagram"/>).</summary>
        public const string OffVariable = "NULLSPACE_WAYDECOR_OFF";
        public const string DataPath = "Assets/_Project/Data/Styles/WayLights.json";
        public const string ShaftPrefix = "WayShaft_";
        public const string LatticePrefix = "WayLattice_";
        public const string ShadePrefix = "WayShade_";
        /// <summary>Peach towards Ivory: only its luminance matters to the flat shader, the hue is for other styles.</summary>
        public static readonly Color LightColor = Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.15f);

        [Serializable]
        public class Spill
        {
            public string socketId;
            public bool softPoint;
            public float open = 6f, closed = 1f, range = 7f, angle = 110f, depth = 0.35f;
        }

        [Serializable]
        public class Shaft
        {
            public string roomId, toward;
            public float intensity = 30f, elevation = 62f, height = 14f, pitch = 1f, bar = 0.18f;
        }

        [Serializable]
        public class Shade
        {
            public string roomId;
            public float pitch = 1f, bar = 0.78f;
        }

        /// <summary>
        /// A small point light on one spot (Ch1 playtest v2 §4 #2, 2026-12-10: 1-06's box on S's glass, seen from H, sits
        /// on its "floor" with its lit faces turned away from H and read as a dark panel). Room-local
        /// <c>position</c>; added disabled (no bake input), <see cref="WayFillLight"/> switches it on at runtime.
        /// </summary>
        [Serializable]
        public class Fill
        {
            public string roomId, name;
            public Vector3 position;
            /// <summary>Room-local direction for a spot light (cone <c>spotAngle</c>); zero = a point light.</summary>
            public Vector3 aim;
            public float intensity = 5f, range = 2.5f, spotAngle = 40f;
        }

        /// <summary>
        /// A sealed door that reads as a lit room behind it (decision 2026-12-11, ch1 finale review v2: 06's shed doors, the
        /// hall of 1-02 behind them): a box just around the door's film drawn as a warm-lit room behind it (SHD_DoorGlow,
        /// interior mapping) and a warm spot on the ground in front of it. A standing-door face shines towards the side it faces (front: <c>facing</c>, back: the other).
        /// Both added disabled (no bake input); <see cref="WayDoorGlow"/> switches them on at runtime. Renderer and light
        /// only: the film keeps its collider and its RoomGraph state.
        /// </summary>
        [Serializable]
        public class Glow
        {
            public string socketId;
            public float intensity = 14f, range = 6.5f, angle = 120f;
            /// <summary>Gain of the light pool on the ground in front (0 = none).</summary>
            public float pool = 0.9f;
        }

        public const string GlowShader = "NullSpace/SHD_DoorGlow";
        public const string GlowMaterialPrefix = "MAT_Art_WayGlow_";   // generated (MAT_Art_* is git-ignored)

        [Serializable]
        public class Entry
        {
            public string levelId;
            public List<Glow> glows = new List<Glow>();
            public List<Fill> fills = new List<Fill>();
            public List<Spill> spills = new List<Spill>();
            public List<Shaft> shafts = new List<Shaft>();
            public List<Shade> shades = new List<Shade>();
        }

        [Serializable]
        class Table { public List<Entry> levels = new List<Entry>(); }

        public static List<Entry> Load(string path = DataPath)
        {
            if (!File.Exists(path)) return new List<Entry>();
            Table t = JsonUtility.FromJson<Table>(File.ReadAllText(path));
            var seen = new HashSet<string>();
            foreach (Entry e in t.levels)
            {
                string where = $"WayLights.json: level '{e.levelId}'";
                if (string.IsNullOrEmpty(e.levelId) || !seen.Add(e.levelId)) throw new InvalidOperationException($"{where}: missing or duplicate levelId.");
                foreach (Shaft s in e.shafts)
                {
                    if (!Enum.TryParse(s.toward, out WallSide w) || w == WallSide.Ceiling || w == WallSide.Floor)
                        throw new InvalidOperationException($"{where} shaft '{s.roomId}': toward '{s.toward}' must be North, South, East or West.");
                }
                foreach (Shade s in e.shades)
                    if (s.bar <= 0f || s.bar >= s.pitch) throw new InvalidOperationException($"{where} shade '{s.roomId}': bar must be in (0, pitch).");
            }
            return t.levels;
        }

        /// <summary>Builds the level's way lights, if the table has an entry. Call before the bake is applied.</summary>
        public static void Build(LevelBuildContext ctx, Material lattice, IEnumerable<Entry> table = null)
        {
            Entry e = (table ?? Load()).FirstOrDefault(n => n.levelId == ctx.Level.levelId);
            if (e == null) return;
            if (Environment.GetEnvironmentVariable(OffVariable) == "1") return;

            string where = $"WayLights.json: level '{e.levelId}'";
            foreach (Fill f in e.fills) BuildFill(ctx, f, where);
            foreach (Glow g in e.glows) BuildGlow(ctx, g, where);
            foreach (Spill s in e.spills) BuildSpill(ctx, s, where);
            foreach (Shaft s in e.shafts) BuildShaft(ctx, s, lattice, where);
            foreach (Shade s in e.shades) BuildShade(ctx, s, lattice, where);
        }

        static (RoomLayout room, DoorLayout door, Transform root) FindDoor(LevelBuildContext ctx, string socketId, string where)
        {
            foreach (RoomLayout room in ctx.Level.rooms)
            foreach (DoorLayout door in room.doors)
                if (door.socketId == socketId) return (room, door, ctx.Rooms[room.roomId]);
            throw new InvalidOperationException($"{where}: no door '{socketId}'.");
        }

        static (RoomLayout room, Transform root) FindRoom(LevelBuildContext ctx, string roomId, string where)
        {
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == roomId);
            if (room == null) throw new InvalidOperationException($"{where}: no room '{roomId}'.");
            return (room, ctx.Rooms[roomId]);
        }

        static void BuildFill(LevelBuildContext ctx, Fill f, string where)
        {
            var (_, root) = FindRoom(ctx, f.roomId, where);
            if (string.IsNullOrEmpty(f.name)) throw new InvalidOperationException($"{where} fill in '{f.roomId}': missing name.");
            var go = new GameObject(WayFillLight.Prefix + f.name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = f.position;
            var light = go.AddComponent<Light>();
            light.type = f.aim.sqrMagnitude > 1e-6f ? LightType.Spot : LightType.Point;
            if (light.type == LightType.Spot)
            {
                go.transform.localRotation = Quaternion.LookRotation(f.aim.normalized,
                    Mathf.Abs(f.aim.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
                light.spotAngle = f.spotAngle;
                light.innerSpotAngle = Mathf.Max(1f, f.spotAngle - 4f); // near-hard edge: the cone is sized to the lit face
            }
            light.color = LightColor;
            light.range = f.range;
            light.shadows = LightShadows.None;
            light.intensity = f.intensity;
            go.AddComponent<WayFillLight>().Configure(light);
        }

        static void BuildGlow(LevelBuildContext ctx, Glow g, string where)
        {
            // the door and the side it is seen from (room-local): a wall door from inside its room, a standing-door face
            // from the side it faces
            Transform root = null;
            Vector3 toward = Vector3.zero;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                foreach (DoorLayout door in room.doors)
                    if (door.socketId == g.socketId)
                    {
                        root = ctx.Rooms[room.roomId];
                        toward = -GreyboxRoomSolver.OutwardNormal(door);
                    }
                foreach (StandingDoorLayout sd in room.standingDoors)
                {
                    if (sd.front?.socketId == g.socketId) { root = ctx.Rooms[room.roomId]; toward = sd.FacingVector; }
                    if (sd.back?.socketId == g.socketId) { root = ctx.Rooms[room.roomId]; toward = -sd.FacingVector; }
                }
            }
            if (root == null) throw new InvalidOperationException($"{where} glow: no door '{g.socketId}'.");
            string name = GreyboxRoomBuilder.MembranePrefix + g.socketId;
            Renderer film = root.Find(GreyboxRoomBuilder.GeometryName)?.Cast<Transform>()
                .FirstOrDefault(t => t.name == name)?.GetComponent<Renderer>();
            if (film == null) throw new InvalidOperationException($"{where} glow: '{g.socketId}' has no film renderer '{name}'.");

            // a box just around the film: 12 mm proud of both faces, 2 mm inside the frame
            Bounds b = film.bounds;
            Vector3 size = b.size;
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            for (int i = 0; i < 3; i++) size[i] = i == thin ? size[i] + 0.024f : Mathf.Max(0.01f, size[i] - 0.004f);
            var go = new GameObject(WayDoorGlow.Prefix + g.socketId);
            go.transform.SetParent(film.transform.parent, false);
            go.transform.SetPositionAndRotation(b.center, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            var box = new PartMeshBuilder();
            box.Box(Vector3.zero, size, 0);
            go.AddComponent<MeshFilter>().sharedMesh = box.Bake(WayDoorGlow.Prefix + g.socketId);
            var r = go.AddComponent<MeshRenderer>();
            // an imagined warm room behind the door (interior mapping, SHD_DoorGlow): one material per door (its frame)
            Vector3 outward = root.TransformDirection(toward).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, outward).normalized;
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(GlowMaterialPrefix + g.socketId, GlowShader);
            m.SetVector("_DoorCenter", b.center);
            m.SetVector("_DoorOut", outward);
            m.SetVector("_DoorHalf", new Vector4(Mathf.Abs(Vector3.Dot(b.extents, across)), b.extents.y, 0f, 0f));
            m.SetColor("_EdgeColor", Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.25f));
            UnityEditor.EditorUtility.SetDirty(m);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            // the spill: from just inside the opening's top, out and down onto the ground in front
            var lightGo = new GameObject(WayDoorGlow.Prefix + g.socketId + "_Spill");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.position = b.center + Vector3.up * (b.extents.y * 0.7f) - outward * 0.05f;
            lightGo.transform.rotation = Quaternion.LookRotation((outward + Vector3.down * 0.9f).normalized, Vector3.up);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = LightColor;
            light.intensity = g.intensity;
            light.range = g.range;
            light.spotAngle = g.angle;
            light.innerSpotAngle = Mathf.Max(1f, g.angle - 50f);
            light.shadows = LightShadows.None;

            // the spill as paving sees it: the yard's paving is sunlit to the top of the flat shader's bands, where a spot
            // light no longer shows, so a light wash (SHD_Boullee_LightWash: dst x (1 + warm)) lies on the ground in front,
            // brightest at the sill and gone ~2.6 m out
            const float poolDepth = 2.6f;
            float poolWidth = 2f * Mathf.Abs(Vector3.Dot(b.extents, across)) + 0.6f;
            var pool = new GameObject(WayDoorGlow.Prefix + g.socketId + "_Pool");
            pool.transform.SetParent(go.transform, false);
            pool.AddComponent<MeshFilter>().sharedMesh = UnitQuad(WayDoorGlow.Prefix + g.socketId + "_Pool");
            pool.AddComponent<MeshRenderer>();
            pool.transform.position = new Vector3(b.center.x, b.min.y + 0.012f, b.center.z) + outward * (poolDepth * 0.5f + 0.05f);
            pool.transform.rotation = Quaternion.LookRotation(Vector3.down, -outward); // faces up, v towards the door
            pool.transform.localScale = new Vector3(poolWidth, poolDepth, 1f);
            Material wash = GreyboxLevelStyle.GetOrCreateShaderMaterial(GlowMaterialPrefix + "Pool", "NullSpace/SHD_Boullee_LightWash");
            wash.SetColor("_Colour", new Color(1f, 0.72f, 0.48f));
            wash.SetFloat("_Gain", g.pool);
            wash.SetFloat("_Wash", 1f);
            wash.SetFloat("_Mode", 0f);
            wash.SetVector("_Size", new Vector4(poolWidth, poolDepth, 0f, 0f));
            wash.SetFloat("_Soft", 0.45f);
            wash.SetFloat("_TopBias", 1f);
            UnityEditor.EditorUtility.SetDirty(wash);
            var pr = pool.GetComponent<MeshRenderer>();
            pr.sharedMaterial = wash;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            go.AddComponent<WayDoorGlow>().Configure(r, light, pr);
        }

        /// <summary>A 1 × 1 quad in the XY plane facing −Z, uv 0..1 (the generator's own mesh: Art scenes use no built-in
        /// primitives, ExteriorArtTests).</summary>
        static Mesh UnitQuad(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.RecalculateBounds();
            return mesh;
        }

        static void BuildSpill(LevelBuildContext ctx, Spill s, string where)
        {
            var (_, door, root) = FindDoor(ctx, s.socketId, where);
            Transform socket = root.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{door.socketId}");
            var go = new GameObject(DoorLightSpill.Prefix + door.socketId);
            go.transform.SetParent(socket, false);
            // Socket: origin = sill centre on the wall's centre plane, +Z out of the room, +Y sill → lintel.
            go.transform.localPosition = new Vector3(0f, door.height * 0.5f, -s.depth);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = s.softPoint ? LightType.Point : LightType.Spot;
            light.color = LightColor;
            light.range = s.range;
            if (!s.softPoint)
            {
                light.spotAngle = s.angle;
                light.innerSpotAngle = Mathf.Max(1f, s.angle - 40f);
            }
            light.shadows = LightShadows.None;
            light.intensity = s.closed;
            go.AddComponent<DoorLightSpill>().Configure(door.socketId, light, s.open, s.closed);
        }

        static void BuildShaft(LevelBuildContext ctx, Shaft s, Material latticeMat, string where)
        {
            var (room, root) = FindRoom(ctx, s.roomId, where);
            if (room.ceiling || room.IsRotatable) throw new InvalidOperationException($"{where} shaft '{s.roomId}': needs an open-roofed fixed room.");
            Enum.TryParse(s.toward, out WallSide toward);
            Vector3 wall = toward == WallSide.East ? Vector3.right : toward == WallSide.West ? Vector3.left
                : toward == WallSide.North ? Vector3.forward : Vector3.back;

            Lattice(room, root, LatticePrefix, s.pitch, s.bar, s.bar * 0.5f, latticeMat);

            // The light: from above and behind the lattice, leaning away from `toward`, aimed at the floor in front of
            // that wall, so the striped pool lies on the floor and climbs the wall.
            float el = s.elevation * Mathf.Deg2Rad;
            Vector3 aim = wall * (Mathf.Abs(Vector3.Dot(wall, room.size)) * 0.5f - 1.2f) + Vector3.up * 0.2f;
            Vector3 dir = (-wall * Mathf.Cos(el) + Vector3.up * Mathf.Sin(el)).normalized;
            var go = new GameObject(ShaftPrefix + room.roomId);
            go.transform.SetParent(root, false);
            go.transform.localPosition = aim + dir * s.height;
            go.transform.localRotation = Quaternion.LookRotation(-dir, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = LightColor;
            light.intensity = s.intensity;
            light.range = s.height * 2f;
            light.spotAngle = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Max(room.size.x, room.size.z) * 0.6f / s.height);
            light.innerSpotAngle = light.spotAngle * 0.8f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            var data = light.GetUniversalAdditionalLightData();
            data.usePipelineSettings = false;
            light.shadowBias = 0.02f;
            light.shadowNormalBias = 0.05f;
            light.shadowNearPlane = 0.5f;
        }

        static void BuildShade(LevelBuildContext ctx, Shade s, Material latticeMat, string where)
        {
            var (room, root) = FindRoom(ctx, s.roomId, where);
            if (room.ceiling || room.IsRotatable) throw new InvalidOperationException($"{where} shade '{s.roomId}': needs an open-roofed fixed room.");
            Lattice(room, root, ShadePrefix, s.pitch, s.bar, 0.12f, latticeMat);
        }

        /// <summary>
        /// Bars on the wall tops, inside the walls' inner faces: <paramref name="barX"/> wide every
        /// <paramref name="pitch"/> along X (deep slats), <paramref name="barZ"/> wide every metre along Z (thin ties on top).
        /// </summary>
        static void Lattice(RoomLayout room, Transform root, string prefix, float pitch, float barX, float barZ, Material mat)
        {
            float hx = room.size.x * 0.5f, hz = room.size.z * 0.5f, y = room.size.y + 0.09f;
            var b = new PartMeshBuilder();
            for (float x = -hx + pitch; x < hx - 0.01f; x += pitch)
                b.Box(new Vector3(x, y, 0f), new Vector3(barX, 0.18f, room.size.z + room.wallThickness));
            for (float z = -hz + 1f; z < hz - 0.01f; z += 1f)
                b.Box(new Vector3(0f, y + 0.12f, z), new Vector3(room.size.x + room.wallThickness, 0.06f, barZ));
            var go = new GameObject(prefix + room.roomId);
            go.transform.SetParent(root.Find(GreyboxRoomBuilder.GeometryName), false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(prefix + room.roomId);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
