using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S14 M2 (Paper_v1): baked one-bounce indirect light for rooms that never rotate, per vertex, at generation time.
    /// For every vertex of the room's paper meshes: cosine-weighted rays over the hemisphere; a ray that leaves the room
    /// sees the sky (zenith / horizon / ground colours), a ray that hits a room surface sees that surface's albedo times
    /// the light arriving there (sun with a shadow ray, the room lamps with occlusion rays, a small multi-bounce floor).
    /// Result in mesh COLOR (linear irradiance, normalised over the level), flagged by uv2.w = 2; SHD_PaperFacet uses
    /// it instead of its analytic hemisphere. Rays run in a throw-away preview physics scene with temporary mesh
    /// colliders: the level scene never gets a collider. Deterministic (fixed per-vertex sample sets).
    /// </summary>
    public static class PaperBake
    {
        public const int Rays = 160;
        /// <summary>Mean baked luminance the level is normalised to (the shader's ambient scale, M1 ≈ 0.25–0.35).</summary>
        public const float TargetMean = 0.3f;
        public const float BakedFlag = 2f;
        /// <summary>Exponent on (luminance / mean): above 1 the occluded pockets get darker and open areas lighter.</summary>
        public const float Contrast = 2.0f;

        public struct Sky
        {
            public Color Zenith, Horizon, Ground;
            public float Radiance;
            public Vector3 ToSun;
            public Color SunColor;
            public float SunIntensity;
        }

        sealed class Surface
        {
            public Color[] Albedo;          // per sub-mesh, linear
            public int[] SubmeshEnd;        // exclusive triangle index end per sub-mesh
        }

        public static void BakeLevel(IReadOnlyList<(Transform root, RoomLayout room)> rooms, IEnumerable<Renderer> extraOccluders, Sky sky)
        {
            if (rooms.Count == 0) return;
            Scene ps = EditorSceneManager.NewPreviewScene();
            try
            {
                PhysicsScene physics = ps.GetPhysicsScene();
                var surfaces = new Dictionary<Collider, Surface>();
                var all = new List<Renderer>();
                foreach (var (root, _) in rooms) all.AddRange(root.GetComponentsInChildren<Renderer>(true));
                all.AddRange(extraOccluders);
                foreach (Renderer r in all.Distinct())
                {
                    if (!(r is MeshRenderer) || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (r.name.StartsWith("Membrane_")) continue;   // films change state at runtime: treat as open
                    // TextMesh lettering (door nameplates) has a MeshRenderer but no MeshFilter; ?. on a missing component throws.
                    Mesh mesh = r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    if (mesh == null || !mesh.isReadable || mesh.vertexCount == 0) continue;
                    Material[] mats = r.sharedMaterials;
                    if (mats.Length == 0 || mats.Any(m => m == null || m.renderQueue >= 2450)) continue;   // glass, vellum
                    var go = new GameObject("bake_" + r.name);
                    SceneManager.MoveGameObjectToScene(go, ps);
                    go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    go.transform.localScale = r.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    var s = new Surface { Albedo = new Color[mesh.subMeshCount], SubmeshEnd = new int[mesh.subMeshCount] };
                    int end = 0;
                    for (int i = 0; i < mesh.subMeshCount; i++)
                    {
                        end += (int)mesh.GetIndexCount(i) / 3;
                        s.SubmeshEnd[i] = end;
                        Material m = mats[Mathf.Min(i, mats.Length - 1)];
                        Color c = m.HasColor("_BaseColor") ? m.GetColor("_BaseColor") : m.HasColor("_Color") ? m.GetColor("_Color") : new Color(0.8f, 0.8f, 0.8f);
                        s.Albedo[i] = c.linear;
                    }
                    surfaces[mc] = s;
                }
                // No Physics.SyncTransforms(): it would also sync the level's colliders (LevelPresentationBuilder's
                // collider signature compares their bounds). The bake colliders are created already in place.

                var lamps = new List<Light>();
                foreach (var (root, _) in rooms) lamps.AddRange(root.GetComponentsInChildren<Light>(true).Where(l => l.enabled && l.type != LightType.Directional));

                Color SkyAt(Vector3 d)
                {
                    Color c = d.y >= 0f ? Color.Lerp(sky.Horizon.linear, sky.Zenith.linear, Mathf.Sqrt(d.y)) : Color.Lerp(sky.Horizon.linear, sky.Ground.linear, Mathf.Sqrt(-d.y));
                    return c * sky.Radiance;
                }
                Color sunE = sky.SunColor.linear * sky.SunIntensity;
                Color skyAvg = (SkyAt(Vector3.up) + SkyAt(Vector3.forward)) * 0.5f;

                Color DirectAt(Vector3 p, Vector3 n)
                {
                    Color e = skyAvg * 0.15f;   // crude multi-bounce floor
                    float ns = Vector3.Dot(n, sky.ToSun);
                    if (ns > 0f && !physics.Raycast(p + n * 0.01f, sky.ToSun, 400f)) e += sunE * ns;
                    foreach (Light l in lamps)
                    {
                        Vector3 toL = l.transform.position - p;
                        float d = toL.magnitude;
                        if (d > l.range || d < 1e-3f) continue;
                        Vector3 dir = toL / d;
                        float nl = Vector3.Dot(n, dir);
                        if (nl <= 0f) continue;
                        if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, -dir) > l.spotAngle * 0.5f) continue;
                        if (physics.Raycast(p + n * 0.01f, dir, d - 0.05f)) continue;
                        float fall = Mathf.Clamp01(1f - (d * d) / (l.range * l.range));
                        e += l.color.linear * (l.intensity * nl * fall * fall / Mathf.Max(d * d, 0.25f));
                    }
                    return e;
                }

                // Fixed cosine-weighted sample set (rotated per vertex by a hashed angle).
                var local = new Vector3[Rays];
                var rng = new System.Random(1234);
                for (int i = 0; i < Rays; i++)
                {
                    float u1 = (i + (float)rng.NextDouble()) / Rays, u2 = (float)rng.NextDouble();
                    float r = Mathf.Sqrt(u1), phi = 2f * Mathf.PI * u2;
                    local[i] = new Vector3(r * Mathf.Cos(phi), Mathf.Sqrt(Mathf.Max(0f, 1f - u1)), r * Mathf.Sin(phi));
                }

                var results = new List<(Mesh mesh, Color[] colors)>();
                var cache = new Dictionary<(Vector3Int, Vector3Int), Color>();
                double lumSum = 0, rSum = 0, gSum = 0, bSum = 0;
                long lumCount = 0;
                var seen = new HashSet<Mesh>();
                foreach (var (root, room) in rooms)
                foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = f.GetComponent<MeshRenderer>();
                    Mesh mesh = f.sharedMesh;
                    if (mr == null || mesh == null || !mesh.isReadable || !seen.Add(mesh)) continue;
                    if (mr.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name != PaperLevelStyle.FacetShader)) continue;
                    var uv2 = new List<Vector4>();
                    mesh.GetUVs(2, uv2);
                    if (uv2.Count != mesh.vertexCount) continue;   // not room space-baked
                    Vector3[] v = mesh.vertices, nrm = mesh.normals;
                    var colors = new Color[v.Length];
                    Matrix4x4 l2w = f.transform.localToWorldMatrix;
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3 p = l2w.MultiplyPoint3x4(v[i]);
                        Vector3 n = l2w.MultiplyVector(nrm[i]).normalized;
                        var key = (Vector3Int.RoundToInt(p * 50f), Vector3Int.RoundToInt(n * 20f));
                        if (!cache.TryGetValue(key, out Color e))
                        {
                            e = Gather(physics, surfaces, p, n, local, SkyAt, DirectAt, (key.Item1.x * 73856093) ^ (key.Item1.y * 19349663) ^ (key.Item1.z * 83492791));
                            cache[key] = e;
                        }
                        colors[i] = e;
                        lumSum += e.r * 0.2126 + e.g * 0.7152 + e.b * 0.0722;
                        rSum += e.r; gSum += e.g; bSum += e.b;
                        lumCount++;
                        uv2[i] = new Vector4(uv2[i].x, uv2[i].y, uv2[i].z, BakedFlag);
                    }
                    mesh.SetUVs(2, uv2);
                    results.Add((mesh, colors));
                }
                float scale = lumCount > 0 && lumSum > 1e-6 ? (float)(TargetMean / (lumSum / lumCount)) : 1f;
                // White balance: the level's mean bounce colour becomes neutral, so only local hue shifts remain (warm
                // sunlit bounce, orange next to frames, cooler under the skylight) — not a blue cast over everything.
                double lm = lumSum / System.Math.Max(1, lumCount);
                var wb = new Color(
                    (float)(lm / System.Math.Max(1e-6, rSum / System.Math.Max(1, lumCount))),
                    (float)(lm / System.Math.Max(1e-6, gSum / System.Math.Max(1, lumCount))),
                    (float)(lm / System.Math.Max(1e-6, bSum / System.Math.Max(1, lumCount))), 1f);
                foreach (var (mesh, colors) in results)
                {
                    for (int i = 0; i < colors.Length; i++)
                    {
                        Color c = colors[i] * wb * scale;
                        // Deepen pockets / lift open areas around the mean (soft GI look of the reference, not flat fog).
                        float lum = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                        c *= lum > 1e-5f ? Mathf.Pow(lum / TargetMean, Contrast - 1f) : 0f;
                        c.a = 1f;
                        colors[i] = c;
                    }
                    mesh.colors = colors;
                }
                Debug.Log($"[PaperBake] {results.Count} meshes, {lumCount} vertices ({cache.Count} unique), {Rays} rays, scale {scale:F3}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(ps);
            }
        }

        static Color Gather(PhysicsScene physics, Dictionary<Collider, Surface> surfaces, Vector3 p, Vector3 n, Vector3[] local,
            System.Func<Vector3, Color> skyAt, System.Func<Vector3, Vector3, Color> directAt, int hash)
        {
            Quaternion basis = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.AngleAxis((hash & 1023) * 0.3519f, Vector3.up);
            Vector3 o = p + n * 0.015f;
            Color sum = Color.black;
            foreach (Vector3 l in local)
            {
                Vector3 d = basis * l;
                if (physics.Raycast(o, d, out RaycastHit hit, 80f) && surfaces.TryGetValue(hit.collider, out Surface s))
                {
                    int sub = 0;
                    while (sub < s.SubmeshEnd.Length - 1 && hit.triangleIndex >= s.SubmeshEnd[sub]) sub++;
                    sum += s.Albedo[sub] * directAt(hit.point, hit.normal);
                }
                else sum += skyAt(d) * Mathf.PI;
            }
            return sum / local.Length;
        }
    }
}
