using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Step 2A (ArtBible §18): baked indirect light for the Art styles, one Cycles lightmap per room.
    /// The lightmap holds sky light + every bounce relative to the room's mean (1 = typical surface, neutral colour).
    /// Direct lamps remain realtime. Normally so does direct sun; an explicit static aperture receiver keeps
    /// direct sun in the atlas and uses room-local occluders, without accumulating the realtime sun a second time.
    /// SHD_Stylized_Flat layers the atlas over its bands: occluded places lean to shadow; warm bounce leans warm.
    ///
    /// Per room, at generation time:
    ///  1. chart unwrap of the room's visible wall / floor / ceiling / trim faces into uv2 (planar charts on the part
    ///     axes, uniform texel density, shelf-packed) — deterministic, so the texture drops onto regenerated meshes;
    ///  2. the bake input (those faces, the applicable opaque occluders / bouncers and the lights) is hashed;
    ///  3. if Art/Baked/&lt;level&gt;/&lt;room&gt;/manifest.json carries that hash, Light.exr is shown through per-room
    ///     copies of the room's materials (_BAKED_LIGHTMAP); otherwise the room keeps its unbaked look and a warning
    ///     is logged. With NULLSPACE_ART_BAKE_EXPORT=&lt;dir&gt; the input of every room without a matching bake is
    ///     written there for Tools/Blender/art_bake/bake_room.py (driver: Tools/Blender/art_bake/bake_all.sh).
    /// Rotatable rooms are baked in their generation pose with only their own shell-fixed lamps (no sun, no sky, v1.1
    /// §1.3.4: no windows), so the result stays right in every pose. Exterior cells are not baked.
    /// Never adds a collider to the level scene and never renames a part or removes its renderer (presentation
    /// contract); rooms with no manifest and no export are not touched at all.
    /// </summary>
    public static class ArtBake
    {
        public const string BakedFolder = "Assets/_Project/Art/Baked";
        public const string ExportVariable = "NULLSPACE_ART_BAKE_EXPORT";
        /// <summary>Set (to anything) to generate without the bakes: before / after images and fingerprint diffs.</summary>
        public const string OffVariable = "NULLSPACE_ART_BAKE_OFF";
        /// <summary>Bumped when the unwrap, the light model or the export format changes (part of the input hash).</summary>
        public const string Version = "art-bake-3";
        /// <summary>Sun irradiance (perpendicular, at the style's default sun intensity) and sky radiance scale.</summary>
        public const float SunIrradiance = 3.0f, SkyRadiance = 0.35f, DefaultSunIntensity = 5f;
        /// <summary>Lamp radiant intensity per unit of Unity light intensity (which is tuned for the banded shader).</summary>
        public const float LampScale = 0.12f;
        /// <summary>Shader overlay strengths on the baked copies (SHD_Stylized_Flat _BakeShade / _BakeLift / _BakeWarm).</summary>
        public const float Shade = 0.62f, Lift = 0.1f, Warm = 0.5f;
        /// <summary>
        /// The smallest atlas (512², 1024², 2048²) with at least this many texels per metre. Baked light is soft: 12
        /// texels / m (8 cm) holds corner and door-frame gradients; more only costs disk and build size.
        /// </summary>
        public const float MinTexelsPerMetre = 12f;
        const int PadTexels = 2;
        /// <summary>A chart emptier than this (area / bounding box) is regrown as compact pieces.</summary>
        const float SparseFill = 0.75f;

        static string ExportDir => Environment.GetEnvironmentVariable(ExportVariable);

        public static string FolderOf(string levelId, string roomId) => $"{BakedFolder}/{levelId}/{roomId}";

        // ------------------------------------------------------------------------------------------ entry

        public static void Apply(LevelBuildContext ctx, LevelStyleSettings s, ArtMaterials mats, IReadOnlyCollection<MeshRenderer> solarReceivers = null)
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(OffVariable))) return;
            string levelId = ctx.Level.levelId;
            bool exporting = !string.IsNullOrEmpty(ExportDir);
            // Ch5 §1.4: a scalable room changes size at runtime, so a baked lightmap would not fit it; never bake one.
            foreach (RoomLayout scalable in ctx.Level.rooms.Where(r => r.IsScalable))
                Debug.Log($"[ArtBake] {levelId}/{scalable.roomId}: scalable room, not baked");
            var rooms = ctx.Level.rooms.Where(r => !r.IsExterior && !r.IsScalable && (exporting || File.Exists($"{FolderOf(levelId, r.roomId)}/manifest.json"))).ToList();
            if (rooms.Count == 0) return;

            var watch = System.Diagnostics.Stopwatch.StartNew();
            Scene scene = ctx.Rooms.Values.First().gameObject.scene;
            var excluded = new HashSet<Transform>(ctx.Objects.Select(o => o.go.transform).Concat(ctx.Interactables.Select(i => i.go.transform)));
            if (ctx.PlayerCamera != null) excluded.Add(ctx.PlayerCamera.transform.root);
            // The ending city (step 2C) is distant scenery: keeping it out of the bake input means dressing it never
            // makes a room's bake stale.
            foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == ArtEndingCity.RootName) excluded.Add(t);
            List<MeshRenderer> all = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.gameObject.scene == scene && r.enabled && !excluded.Any(e => r.transform.IsChildOf(e)))
                .OrderBy(r => HierarchyPath(r.transform), StringComparer.Ordinal).ThenBy(r => SiblingPath(r.transform), StringComparer.Ordinal).ToList();
            List<Light> lamps = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(l => l.gameObject.scene == scene && l.enabled && l.type != LightType.Directional)
                .OrderBy(l => HierarchyPath(l.transform), StringComparer.Ordinal).ThenBy(l => SiblingPath(l.transform), StringComparer.Ordinal).ToList();
            var targetMats = new HashSet<Material>(new[] { mats.Floor, mats.Wall, mats.Ceiling, mats.FrameNavy }.Where(m => m != null));

            var sunTuning = solarReceivers?.Count > 0
                ? ArtParts.Load().parts.Where(e => e.levelId == levelId && e.receivesBakedSun
                    && (e.bakedSunElevation > 0 || e.bakedSunScale > 0)).ToDictionary(e => e.roomId)
                : new Dictionary<string, ArtParts.Entry>();
            int applied = 0, exported = 0;
            string levelSoup = null;
            using (var world = new CoverWorld(all))
            {
                foreach (RoomLayout room in rooms)
                {
                    Transform root = ctx.Rooms[room.roomId];
                    var solar = new HashSet<MeshRenderer>((solarReceivers ?? Array.Empty<MeshRenderer>())
                        .Where(r => r.transform.IsChildOf(root)));
                    var roomTargetMats = new HashSet<Material>(targetMats);
                    foreach (MeshRenderer mr in solar)
                        foreach (Material m in mr.sharedMaterials)
                            if (m != null) roomTargetMats.Add(m);
                    List<MeshFilter> targets = root.GetComponentsInChildren<MeshFilter>(false)
                        .Where(f => f.sharedMesh != null && f.sharedMesh.isReadable && f.TryGetComponent(out MeshRenderer mr) && mr.enabled
                                    && (mr.sharedMaterials.Any(targetMats.Contains) || solar.Contains(mr)) && !f.name.StartsWith("Membrane_"))
                        .OrderBy(f => HierarchyPath(f.transform), StringComparer.Ordinal).ThenBy(f => SiblingPath(f.transform), StringComparer.Ordinal).ToList();
                    if (targets.Count == 0) continue;

                    // Imported aperture receivers share the FBX mesh. UV charts must be saved on a
                    // scene-owned copy; in-memory edits to the imported asset disappear on runtime load.
                    foreach (MeshFilter target in targets.Where(f => solar.Contains(f.GetComponent<MeshRenderer>())))
                    {
                        Mesh source = target.sharedMesh;
                        Mesh instance = UnityEngine.Object.Instantiate(source);
                        instance.name = source.name;
                        target.sharedMesh = instance;
                    }
                    Unwrap(targets, roomTargetMats, world, solar, out string targetsJson, out int res, out float density, out int charts);

                    // The scene placement of an impossible-space interior is not its physical exterior.
                    // Explicit aperture receivers see the level's sun/sky but not geometry in other rooms
                    // (e.g. the courtyard's distant vista plane above a hall parked below the playable map).
                    bool own = room.IsRotatable;
                    bool localOptics = own || solar.Count > 0;
                    string soup = localOptics
                        ? Soup(all.Where(r => r.transform.IsChildOf(root)), includeImported: solar.Count > 0)
                        : levelSoup ??= Soup(all);
                    List<Light> roomLamps = localOptics ? lamps.Where(l => l.transform.IsChildOf(root)).ToList() : lamps;
                    // Static aperture staging can tilt the rays without turning their horizontal heading.
                    sunTuning.TryGetValue(room.roomId, out ArtParts.Entry tuning);
                    float elevation = tuning != null && tuning.bakedSunElevation > 0 ? tuning.bakedSunElevation : s.sunElevation;
                    float sunScale = tuning != null && tuning.bakedSunScale > 0 ? tuning.bakedSunScale : 1f;
                    Vector3 sunDirection = ArtLevelStyle.TowardSun(s, elevation);
                    string input = InputJson(levelId, room.roomId, res, density, targetsJson, soup, s, roomLamps, own,
                        solar.Count > 0, sunDirection, sunScale);
                    if (solar.Count > 0)
                        Debug.Log($"[ArtBake] {levelId}/{room.roomId}: baked sun from {sunDirection:F4} / elevation {elevation:F1}° / scale {sunScale:F2}; {solar.Count} receivers");
                    string hash = Hash128.Compute(input).ToString();

                    string folder = FolderOf(levelId, room.roomId), exr = $"{folder}/Light.exr", manifest = $"{folder}/manifest.json";
                    bool match = File.Exists(exr) && File.Exists(manifest) && File.ReadAllText(manifest).Contains($"\"{hash}\"");
                    if (match)
                    {
                        float roomShade = tuning != null && tuning.bakedRoomShade > 0f ? Mathf.Clamp01(tuning.bakedRoomShade) : Shade;
                        Show(levelId, room.roomId, exr, targets, roomTargetMats, mats, solar, roomShade);
                        applied++;
                    }
                    else if (exporting)
                    {
                        Directory.CreateDirectory(ExportDir);
                        File.WriteAllText(Path.Combine(ExportDir, $"{levelId}__{room.roomId}.json"), input.Insert(1, $"\"hash\":\"{hash}\","));
                        exported++;
                    }
                    else Debug.LogWarning($"[ArtBake] {levelId}/{room.roomId}: the bake in {folder} is stale (input {hash}); the room keeps its unbaked look. Run Tools/Blender/art_bake/bake_all.sh.");
                    Debug.Log($"[ArtBake] {levelId}/{room.roomId}: {charts} charts, {res}², {density:F1} texels/m, input {hash}, {(match ? "applied" : exporting ? "exported" : "STALE")}");
                }
            }
            Debug.Log($"[ArtBake] {levelId}: {applied} room(s) baked, {exported} exported, {watch.Elapsed.TotalSeconds:F1} s");
        }

        static string HierarchyPath(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        /// <summary>
        /// Tie-break for objects with the same <see cref="HierarchyPath"/> (two signs with the same text): the sibling
        /// indices from the root down. Without it their order, and so the room's input hash, changed from run to run
        /// (Level_C2_A2_TwoSizes: bakes matched in one generation and were STALE in the next).
        /// </summary>
        static string SiblingPath(Transform t)
        {
            var sb = new StringBuilder();
            for (Transform p = t; p != null; p = p.parent) sb.Insert(0, p.GetSiblingIndex().ToString("D5") + "/");
            return sb.ToString();
        }

        static bool Opaque(MeshRenderer r, out Mesh mesh, out bool film, bool includeImported = false)
        {
            mesh = r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            film = r.name.StartsWith("Membrane_");   // sealed, or showing another room: never an opening to the sky
            if (mesh == null || (!mesh.isReadable && !includeImported) || mesh.vertexCount == 0) return false;
            if (r.name == ArtLevelNumeral.ObjectName) return false; // paint on the wall: neither occluder nor bounce
            Material[] mats = r.sharedMaterials;
            return film || (mats.Length > 0 && !mats.Any(m => m == null || m.renderQueue >= 2450));
        }

        static Color AlbedoOf(Material m)
        {
            Color c = m.HasColor("_BaseColor") ? m.GetColor("_BaseColor") : m.HasColor("_Color") ? m.GetColor("_Color") : new Color(0.8f, 0.8f, 0.8f);
            return c.linear;
        }

        // ------------------------------------------------------------------------------------------ hidden faces

        /// <summary>Temporary mesh colliders of every opaque renderer in a preview physics scene (never in the level).</summary>
        sealed class CoverWorld : IDisposable
        {
            readonly Scene m_Scene;
            readonly PhysicsScene m_Physics;
            readonly List<Mesh> m_Copies = new List<Mesh>();

            public CoverWorld(IEnumerable<MeshRenderer> renderers)
            {
                m_Scene = EditorSceneManager.NewPreviewScene();
                m_Physics = m_Scene.GetPhysicsScene();
                foreach (MeshRenderer r in renderers)
                {
                    if (!Opaque(r, out Mesh mesh, out _)) continue;
                    var go = new GameObject("bake_" + r.name);
                    SceneManager.MoveGameObjectToScene(go, m_Scene);
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    go.transform.localScale = r.transform.lossyScale;
                    // A copy: Unwrap rebuilds the level's meshes while these colliders are still in use.
                    Mesh copy = UnityEngine.Object.Instantiate(mesh);
                    m_Copies.Add(copy);
                    go.AddComponent<MeshCollider>().sharedMesh = copy;
                }
            }

            /// <summary>
            /// A face behind another one (a backing slab under its panels): at least 80 % of a sample grid has a
            /// same-facing surface within 3 cm in front. Cast from in front back onto the face, because ray casts only
            /// hit front faces and a panel has no back.
            /// </summary>
            public bool MostlyCovered(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                const float range = 0.03f;
                int covered = 0, total = 0;
                for (int i = 0; i < 5; i++)
                for (int j = 0; j < 5 - i; j++)
                {
                    Vector3 p = a + (b - a) * ((i + 0.33f) / 5f) + (c - a) * ((j + 0.33f) / 5f);
                    total++;
                    if (m_Physics.Raycast(p + n * range, -n, range - 0.0015f)) covered++;
                }
                return covered >= total * 0.8f;
            }

            public void Dispose()
            {
                EditorSceneManager.ClosePreviewScene(m_Scene);
                foreach (Mesh copy in m_Copies) UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        // ------------------------------------------------------------------------------------------ unwrap

        sealed class Chart
        {
            public int Mesh, Sub, Axis;                      // projection axis (object space)
            public List<int> Triangles = new List<int>();    // triangle start indices in the sub-mesh
            public Vector2 Min, Size, Offset;                // metres (projected); Offset = place in the atlas
        }

        static Vector2 Project(Vector3 p, int axis) => axis == 0 ? new Vector2(p.z, p.y) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);

        /// <summary>Writes uv2 of every target mesh (one atlas for the room) and returns the baked faces as JSON.</summary>
        static void Unwrap(List<MeshFilter> targets, HashSet<Material> targetMats, CoverWorld world,
            HashSet<MeshRenderer> preservePartUV, out string targetsJson, out int res, out float density, out int chartCount)
        {
            var charts = new List<Chart>();
            var meshData = new List<(Vector3[] p, Vector3[] n, Vector2[] uv0, int[][] tris)>();
            for (int mi = 0; mi < targets.Count; mi++)
            {
                MeshFilter f = targets[mi];
                Mesh mesh = f.sharedMesh;
                MeshRenderer renderer = f.GetComponent<MeshRenderer>();
                Material[] mats = renderer.sharedMaterials;
                Matrix4x4 l2w = f.transform.localToWorldMatrix;
                Vector3[] p = mesh.vertices, n = mesh.normals;
                Vector2[] uv0 = preservePartUV.Contains(renderer) ? mesh.uv : Array.Empty<Vector2>();
                var tris = new int[mesh.subMeshCount][];
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    tris[s] = mesh.GetTriangles(s);
                    if (!targetMats.Contains(mats[Mathf.Min(s, mats.Length - 1)])) continue;
                    // Charts: visible triangles of one sub-mesh with the same dominant object-space axis, connected
                    // through shared corner positions (union-find).
                    int[] st = tris[s];
                    int count = st.Length / 3;
                    var axis = new int[count];
                    var visible = new bool[count];
                    int[] parent = Enumerable.Range(0, count).ToArray();
                    int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
                    var byCorner = new Dictionary<(Vector3Int, int), int>();
                    for (int t = 0; t < count; t++)
                    {
                        Vector3 a = p[st[t * 3]], b = p[st[t * 3 + 1]], c = p[st[t * 3 + 2]];
                        Vector3 gn = Vector3.Cross(b - a, c - a);
                        if (gn.sqrMagnitude < 1e-12f) continue;   // degenerate
                        gn.Normalize();
                        var an = new Vector3(Mathf.Abs(gn.x), Mathf.Abs(gn.y), Mathf.Abs(gn.z));
                        int k = an.x >= an.y && an.x >= an.z ? 0 : an.y >= an.z ? 1 : 2;
                        axis[t] = k * 2 + (gn[k] < 0f ? 1 : 0);
                        visible[t] = !world.MostlyCovered(l2w.MultiplyPoint3x4(a), l2w.MultiplyPoint3x4(b), l2w.MultiplyPoint3x4(c), l2w.MultiplyVector(gn).normalized);
                        if (!visible[t]) continue;
                        foreach (Vector3 corner in new[] { a, b, c })
                        {
                            var key = (Vector3Int.RoundToInt(corner * 5000f), axis[t]);
                            if (byCorner.TryGetValue(key, out int other)) parent[Find(t)] = Find(other);
                            else byCorner[key] = t;
                        }
                    }
                    var byRoot = new Dictionary<int, Chart>();
                    var fresh = new List<Chart>();
                    for (int t = 0; t < count; t++)
                    {
                        if (!visible[t]) continue;
                        int r = Find(t);
                        if (!byRoot.TryGetValue(r, out Chart ch))
                        {
                            byRoot[r] = ch = new Chart { Mesh = mi, Sub = s, Axis = axis[t] / 2 };
                            fresh.Add(ch);
                        }
                        ch.Triangles.Add(t * 3);
                    }
                    // Rings, L shapes and grids (door surrounds, skirting, coffer beams) would reserve their whole bounding
                    // box in the atlas: regrow sparse charts as compact pieces.
                    foreach (Chart ch in fresh)
                    {
                        float area = Measure(ch, p, st);
                        if (ch.Triangles.Count > 1 && area < ch.Size.x * ch.Size.y * SparseFill) charts.AddRange(SplitSparse(ch, p, st));
                        else charts.Add(ch);
                    }
                }
                meshData.Add((p, n, uv0, tris));
            }
            chartCount = charts.Count;

            // Shelf packing at one texel density; the density is searched so the atlas is just full.
            int size = 512;
            float Pack(float texelsPerMetre, bool assign)
            {
                float pad = PadTexels / texelsPerMetre, side = size / texelsPerMetre, min = 1f / texelsPerMetre;
                float x = pad, y = pad, shelf = 0f;
                foreach (Chart ch in charts.OrderByDescending(c => Mathf.Max(c.Size.y, min)).ThenByDescending(c => c.Size.x)
                             .ThenBy(c => c.Mesh).ThenBy(c => c.Sub).ThenBy(c => c.Triangles[0]))
                {
                    float w = Mathf.Max(ch.Size.x, min) + pad, h = Mathf.Max(ch.Size.y, min) + pad;
                    if (w + pad > side) return float.PositiveInfinity;
                    if (x + w > side) { x = pad; y += shelf; shelf = 0f; }
                    if (assign) ch.Offset = new Vector2(x, y);
                    x += w;
                    shelf = Mathf.Max(shelf, h);
                }
                return (y + shelf) / side;
            }
            float Search()
            {
                float lo = 0.5f, hi = 400f;
                for (int i = 0; i < 40; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Pack(mid, false) <= 1f) lo = mid; else hi = mid;
                }
                return lo;
            }
            density = Search();
            while (density < MinTexelsPerMetre && size < 2048)
            {
                size *= 2;
                density = Search();
            }
            // Round down so the hash does not depend on the last bits of the search.
            density = Mathf.Floor(density * 100f) / 100f;
            res = size;
            Pack(density, true);
            float atlasSide = size / density;

            // Rebuild every mesh with one vertex per (chart, source vertex); triangles outside the atlas keep uv2 = 0.
            var inv = CultureInfo.InvariantCulture;
            var objects = new List<string>();
            for (int mi = 0; mi < targets.Count; mi++)
            {
                var (p, n, uv0, tris) = meshData[mi];
                Mesh mesh = targets[mi].sharedMesh;
                Matrix4x4 l2w = targets[mi].transform.localToWorldMatrix;
                var np = new List<Vector3>(p);
                var nn = new List<Vector3>(n);
                var detail = uv0.Length == p.Length ? new List<Vector2>(uv0) : null;
                var uv = new List<Vector2>(Enumerable.Repeat(Vector2.zero, p.Length));
                var used = new bool[p.Length];
                var ev = new StringBuilder();
                var et = new StringBuilder();
                var outIndex = new Dictionary<int, int>();
                foreach (Chart ch in charts.Where(c => c.Mesh == mi))
                {
                    var map = new Dictionary<int, int>();
                    foreach (int t in ch.Triangles)
                    {
                        for (int c = 0; c < 3; c++)
                        {
                            int v = tris[ch.Sub][t + c];
                            if (!map.TryGetValue(v, out int nv))
                            {
                                Vector2 q = (Project(p[v], ch.Axis) - ch.Min + ch.Offset) / atlasSide;
                                if (!used[v]) { nv = v; used[v] = true; }
                                else
                                {
                                    nv = np.Count;
                                    np.Add(p[v]); nn.Add(n[v]); uv.Add(Vector2.zero);
                                    detail?.Add(uv0[v]);
                                }
                                uv[nv] = q;
                                map[v] = nv;
                                Vector3 wp = l2w.MultiplyPoint3x4(np[nv]);
                                if (outIndex.Count > 0) ev.Append(',');
                                outIndex[nv] = outIndex.Count;
                                ev.AppendFormat(inv, "[{0:0.#####},{1:0.#####},{2:0.#####},{3:0.######},{4:0.######}]", wp.x, wp.y, wp.z, q.x, q.y);
                            }
                            tris[ch.Sub][t + c] = nv;
                        }
                        if (et.Length > 0) et.Append(',');
                        et.Append('[').Append(outIndex[tris[ch.Sub][t]]).Append(',').Append(outIndex[tris[ch.Sub][t + 1]]).Append(',').Append(outIndex[tris[ch.Sub][t + 2]]).Append(']');
                    }
                }
                int subs = mesh.subMeshCount;
                mesh.Clear();
                mesh.indexFormat = np.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(np);
                mesh.SetNormals(nn);
                if (detail != null) mesh.SetUVs(0, detail);
                mesh.SetUVs(1, uv);
                mesh.subMeshCount = subs;
                for (int s = 0; s < subs; s++) mesh.SetTriangles(tris[s], s);
                mesh.RecalculateBounds();
                if (outIndex.Count > 0) objects.Add($"{{\"v\":[{ev}],\"t\":[{et}]}}");
            }
            targetsJson = "[" + string.Join(",", objects) + "]";
        }

        /// <summary>
        /// Greedy regrowth of a sparse chart: start at the first free triangle and keep adding the edge neighbour that
        /// leaves the piece fullest (area / bounding box), as long as the piece stays at least <see cref="SparseFill"/>
        /// full or, below that, does not get emptier. Deterministic: ties go to the lower triangle index.
        /// </summary>
        static List<Chart> SplitSparse(Chart source, Vector3[] p, int[] tris)
        {
            List<int> list = source.Triangles;
            int count = list.Count;
            var a2 = new Vector2[count * 3];
            var triArea = new float[count];
            var byEdge = new Dictionary<(Vector3Int, Vector3Int), List<int>>();
            for (int i = 0; i < count; i++)
            {
                for (int c = 0; c < 3; c++) a2[i * 3 + c] = Project(p[tris[list[i] + c]], source.Axis);
                Vector2 a = a2[i * 3], b = a2[i * 3 + 1], d = a2[i * 3 + 2];
                triArea[i] = Mathf.Abs((b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x)) * 0.5f;
                for (int c = 0; c < 3; c++)
                {
                    Vector3Int k0 = Vector3Int.RoundToInt(p[tris[list[i] + c]] * 5000f), k1 = Vector3Int.RoundToInt(p[tris[list[i] + (c + 1) % 3]] * 5000f);
                    bool swap = k0.x != k1.x ? k0.x > k1.x : k0.y != k1.y ? k0.y > k1.y : k0.z > k1.z;
                    var key = swap ? (k1, k0) : (k0, k1);
                    if (!byEdge.TryGetValue(key, out List<int> at)) byEdge[key] = at = new List<int>(2);
                    at.Add(i);
                }
            }
            var neighbours = new List<int>[count];
            for (int i = 0; i < count; i++) neighbours[i] = new List<int>(3);
            foreach (List<int> at in byEdge.Values)
                for (int x = 0; x < at.Count; x++)
                for (int y = x + 1; y < at.Count; y++)
                {
                    neighbours[at[x]].Add(at[y]);
                    neighbours[at[y]].Add(at[x]);
                }

            var result = new List<Chart>();
            var taken = new bool[count];
            for (int seed = 0; seed < count; seed++)
            {
                if (taken[seed]) continue;
                var piece = new Chart { Mesh = source.Mesh, Sub = source.Sub, Axis = source.Axis };
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                float area = 0f, fill = 0f;
                var frontier = new SortedSet<int>();
                void Take(int i)
                {
                    taken[i] = true;
                    piece.Triangles.Add(list[i]);
                    for (int c = 0; c < 3; c++) { min = Vector2.Min(min, a2[i * 3 + c]); max = Vector2.Max(max, a2[i * 3 + c]); }
                    area += triArea[i];
                    fill = area / Mathf.Max((max.x - min.x) * (max.y - min.y), 1e-8f);
                    frontier.Remove(i);
                    foreach (int nb in neighbours[i]) if (!taken[nb]) frontier.Add(nb);
                }
                Take(seed);
                while (frontier.Count > 0)
                {
                    int best = -1;
                    float bestFill = -1f;
                    foreach (int i in frontier)
                    {
                        Vector2 lo = min, hi = max;
                        for (int c = 0; c < 3; c++) { lo = Vector2.Min(lo, a2[i * 3 + c]); hi = Vector2.Max(hi, a2[i * 3 + c]); }
                        float f = (area + triArea[i]) / Mathf.Max((hi.x - lo.x) * (hi.y - lo.y), 1e-8f);
                        if (f > bestFill + 1e-5f) { bestFill = f; best = i; }
                    }
                    if (bestFill < Mathf.Min(SparseFill, fill) - 1e-4f) break;
                    Take(best);
                }
                Measure(piece, p, tris);
                result.Add(piece);
            }
            return result;
        }

        /// <summary>Sets the chart's projected bounds; returns its projected triangle area.</summary>
        static float Measure(Chart ch, Vector3[] p, int[] tris)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            float area = 0f;
            foreach (int t in ch.Triangles)
            {
                Vector2 a = Project(p[tris[t]], ch.Axis), b = Project(p[tris[t + 1]], ch.Axis), c = Project(p[tris[t + 2]], ch.Axis);
                min = Vector2.Min(min, Vector2.Min(a, Vector2.Min(b, c)));
                max = Vector2.Max(max, Vector2.Max(a, Vector2.Max(b, c)));
                area += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * 0.5f;
            }
            ch.Min = min;
            ch.Size = max - min;
            return area;
        }

        // ------------------------------------------------------------------------------------------ bake input

        /// <summary>Every opaque triangle of the renderers (world space), one soup per albedo, as a JSON array.</summary>
        static string Soup(IEnumerable<MeshRenderer> renderers, bool includeImported = false)
        {
            var inv = CultureInfo.InvariantCulture;
            var soups = new SortedDictionary<string, (Color albedo, StringBuilder v)>(StringComparer.Ordinal);
            foreach (MeshRenderer r in renderers)
            {
                if (!Opaque(r, out Mesh mesh, out bool film, includeImported)) continue;
                Material[] mats = r.sharedMaterials;
                Matrix4x4 l2w = r.transform.localToWorldMatrix;
                // Imported ceiling and ties still cast shadows even if Read/Write is disabled.
                // This editor-only snapshot changes neither the importer nor the level's renderers or colliders.
                if (!mesh.isReadable)
                {
                    using var snapshot = MeshUtility.AcquireReadOnlyMeshData(mesh);
                    Mesh.MeshData data = snapshot[0];
                    using var verts = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
                    data.GetVertices(verts);
                    for (int s = 0; s < data.subMeshCount; s++)
                    {
                        SubMeshDescriptor sub = data.GetSubMesh(s);
                        if (sub.topology != MeshTopology.Triangles) continue;
                        using var indices = new NativeArray<int>(sub.indexCount, Allocator.Temp);
                        data.GetIndices(indices, s);
                        Color albedo = film ? NullSpacePalette.Membrane.linear : AlbedoOf(mats[Mathf.Min(s, mats.Length - 1)]);
                        string key = ColorUtility.ToHtmlStringRGB(albedo);
                        if (!soups.TryGetValue(key, out var slot)) slot = soups[key] = (albedo, new StringBuilder());
                        foreach (int i in indices)
                        {
                            Vector3 wp = l2w.MultiplyPoint3x4(verts[i]);
                            if (slot.v.Length > 0) slot.v.Append(',');
                            slot.v.AppendFormat(inv, "{0:0.####},{1:0.####},{2:0.####}", wp.x, wp.y, wp.z);
                        }
                    }
                    continue;
                }
                Vector3[] p = mesh.vertices;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Color albedo = film ? NullSpacePalette.Membrane.linear : AlbedoOf(mats[Mathf.Min(s, mats.Length - 1)]);
                    string key = ColorUtility.ToHtmlStringRGB(albedo);
                    if (!soups.TryGetValue(key, out var soup)) soups[key] = soup = (albedo, new StringBuilder());
                    foreach (int i in mesh.GetTriangles(s))
                    {
                        Vector3 wp = l2w.MultiplyPoint3x4(p[i]);
                        if (soup.v.Length > 0) soup.v.Append(',');
                        soup.v.AppendFormat(inv, "{0:0.####},{1:0.####},{2:0.####}", wp.x, wp.y, wp.z);
                    }
                }
            }
            return "[" + string.Join(",", soups.Values.Select(k =>
                string.Format(inv, "{{\"albedo\":[{0:0.#####},{1:0.#####},{2:0.#####}],\"v\":[{3}]}}", k.albedo.r, k.albedo.g, k.albedo.b, k.v))) + "]";
        }

        static string InputJson(string levelId, string roomId, int res, float density, string targetsJson, string soup,
            LevelStyleSettings s, List<Light> lamps, bool ownLightOnly, bool keepDirectSun, Vector3 sunDirection, float sunScale)
        {
            var inv = CultureInfo.InvariantCulture;
            string V(Vector3 v) => string.Format(inv, "[{0:0.#####},{1:0.#####},{2:0.#####}]", v.x, v.y, v.z);
            string C(Color c) => string.Format(inv, "[{0:0.#####},{1:0.#####},{2:0.#####}]", c.r, c.g, c.b);
            float sky = ownLightOnly ? 0f : SkyRadiance;
            Color sun = ownLightOnly ? Color.black
                : Color.Lerp(NullSpacePalette.Peach, NullSpacePalette.Ivory, 0.5f).linear * (SunIrradiance * s.sunIntensity / DefaultSunIntensity * sunScale);
            var sb = new StringBuilder();
            sb.Append("{\"version\":\"").Append(Version).Append("\",\"level\":\"").Append(levelId).Append("\",\"room\":\"").Append(roomId)
                .Append("\",\"res\":").Append(res).Append(",\"texelsPerMetre\":").Append(density.ToString("0.###", inv));
            if (keepDirectSun) sb.Append(",\"keepDirectSun\":true");
            sb.Append(",\"sun\":{\"toSun\":").Append(V(sunDirection)).Append(",\"irradiance\":").Append(C(sun)).Append('}');
            // The sky shader's ground is Navy, but the vista ground and buildings stand in front of most of it.
            sb.Append(",\"sky\":{\"zenith\":").Append(C(NullSpacePalette.Peach.linear * sky)).Append(",\"horizon\":").Append(C(NullSpacePalette.Salmon.linear * sky))
                .Append(",\"ground\":").Append(C(Color.Lerp(NullSpacePalette.Salmon, NullSpacePalette.NavyViolet, 0.62f).linear * sky)).Append('}');
            sb.Append(",\"lamps\":[").Append(string.Join(",", lamps.Select(l =>
                $"{{\"pos\":{V(l.transform.position)},\"dir\":{V(l.transform.forward)},\"color\":{C(l.color.linear * (l.intensity * LampScale))}," +
                string.Format(inv, "\"range\":{0:0.###},\"spot\":{1:0.###},\"inner\":{2:0.###},\"isSpot\":{3}}}", l.range, l.spotAngle, l.innerSpotAngle,
                    l.type == LightType.Spot ? "true" : "false")))).Append(']');
            sb.Append(",\"targets\":").Append(targetsJson).Append(",\"occluders\":").Append(soup).Append('}');
            return sb.ToString();
        }

        // ------------------------------------------------------------------------------------------ show

        static void Show(string levelId, string roomId, string exr, List<MeshFilter> targets, HashSet<Material> targetMats, ArtMaterials mats, HashSet<MeshRenderer> solar, float roomShade)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(exr);
            if (importer == null)
            {
                AssetDatabase.ImportAsset(exr);
                importer = (TextureImporter)AssetImporter.GetAtPath(exr);
            }
            if (importer.sRGBTexture || importer.wrapMode != TextureWrapMode.Clamp || !importer.mipmapEnabled || importer.maxTextureSize != 2048
                || importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(exr);
            var copies = new Dictionary<(Material source, bool hasSun), Material>();
            foreach (MeshFilter f in targets)
            {
                var mr = f.GetComponent<MeshRenderer>();
                Material[] ms = mr.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    Material src = ms[i];
                    if (!targetMats.Contains(src)) continue;
                    bool hasSun = solar.Contains(mr);
                    var key = (src, hasSun);
                    if (!copies.TryGetValue(key, out Material copy))
                    {
                        // Generated like every MAT_Art_* (gitignored); the name keeps the source's mood suffix.
                        string path = $"{GreyboxLevelStyle.MaterialsFolder}/{src.name}_Baked_{levelId}_{roomId}{(hasSun ? "_Sun" : "")}.mat";
                        copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (copy == null)
                        {
                            copy = new Material(src);
                            AssetDatabase.CreateAsset(copy, path);
                        }
                        copy.shader = src.shader;
                        copy.CopyPropertiesFromMaterial(src);
                        copy.SetTexture("_BakeTex", tex);
                        copy.EnableKeyword("_BAKED_LIGHTMAP");
                        // Navy trim only deepens in corners; lift and warm bounce would turn it muddy.
                        bool trim = src == mats.FrameNavy;
                        copy.SetFloat("_BakeShade", hasSun ? Shade : roomShade);
                        copy.SetFloat("_BakeLift", trim ? 0f : Lift);
                        copy.SetFloat("_BakeWarm", trim ? 0f : Warm);
                        copy.SetFloat("_BakeSolar", hasSun ? 1f : 0f);
                        EditorUtility.SetDirty(copy);
                        copies[key] = copy;
                    }
                    ms[i] = copy;
                }
                mr.sharedMaterials = ms;
            }
        }
    }
}
