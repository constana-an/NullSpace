using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// V12-04 night-street corner greybox for the campaign sanctuary (Level_ParadoxSanctuary), placed by
    /// <see cref="ParadoxCampaignScene.Build"/>. Two silhouettes on the lit (+X, left when arriving from door 113) wall,
    /// both in the stretch of brick between the arrival and the steps, at the blind frame the V11 shot shows there:
    /// <list type="bullet">
    /// <item>A — a closed theatre stage door: tall stone surround, small hood, barred dark leaf, a blank plaque.</item>
    /// <item>B — a shuttered ticket window: low counter, closed shutter, blank signboard under a wide hood.</item>
    /// </list>
    /// Both add a curb along each wall foot and one dark downpipe on the shaded (−X) wall, which otherwise stays a
    /// large dark plane. One merged mesh, two existing finishes (M_PS_LimestonePale, M_PS_V10_3_Street_Dark_Bed), no
    /// collider, no light. Nothing reaches more than <see cref="MaxReachBelowHead"/> into the street below head height,
    /// less than the walk capsule's radius (0.265 m), so the walkable area and every collision are unchanged.
    /// The wall planes, floor, stair front and portal end are measured from the scene's own collision meshes.
    /// Pick the variant with <see cref="Current"/> or NULLSPACE_V12_STREET=A|B|None, then run
    /// NULL SPACE/Levels/Update Paradox Sanctuary campaign scene.
    /// </summary>
    public static class V12StreetCorner
    {
        public enum Variant { None, A, B }

        /// <summary>The silhouette the campaign scene gets. NULLSPACE_V12_STREET overrides it.</summary>
        public const Variant Current = Variant.A;

        public static Variant Selected =>
            Enum.TryParse(Environment.GetEnvironmentVariable("NULLSPACE_V12_STREET"), true, out Variant v)
            && Enum.IsDefined(typeof(Variant), v) ? v : Current;

        public const string RootName = "V12 Street Corner";
        public const string MeshFolder = "Assets/_Project/Art/Chapter7/V12StreetCorner";
        public const string StoneMaterial = "M_PS_LimestonePale";
        public const string DarkMaterial = "M_PS_V10_3_Street_Dark_Bed";

        /// <summary>Largest reach into the street (from the wall face) of anything below 2.4 m.</summary>
        public const float MaxReachBelowHead = 0.33f;

        // V11 street shot (camera fitted to the two lit wall lamps): the left wall's blind frame starts near z 22.0,
        // its warm window spans z 16.8–18.9, the wall lamps hang at z 19.54 and 25.09 (left) / 17.44 and 22.99 (right).
        // The feature is centred where the blind frame is, clear of both left lamps.
        /// <summary>Where the door / window is centred along the wall: the first of these whose wall is clear.</summary>
        public static readonly float[] FeatureCentres = { 22.9f, 22.5f, 23.3f, 22.1f };
        static readonly float[] LeftLampsZ = { 19.54f, 25.09f };
        static readonly float[] RightLampsZ = { 17.44f, 22.99f };
        static readonly Vector3 StreetAxis = new Vector3(3.3f, 1.2f, 21f);

        /// <summary>A box in wall-local coordinates: along the wall (world z), height above the floor, depth into the street.</summary>
        public readonly struct Piece
        {
            public readonly string Name;
            public readonly float A0, A1, Y0, Y1, D0, D1;
            public readonly int Sub;   // 0 stone, 1 dark
            public readonly bool Right;   // on the shaded −X wall
            public Piece(string name, float a0, float a1, float y0, float y1, float d0, float d1, int sub, bool right = false)
            { Name = name; A0 = a0; A1 = a1; Y0 = y0; Y1 = y1; D0 = d0; D1 = d1; Sub = sub; Right = right; }
        }

        /// <summary>What the scene's collision says about the street.</summary>
        public struct Frame
        {
            public float FloorY, LeftX, RightX, StairsZ, PortalZ, RightWallTop, CentreZ;
        }

        /// <summary>The pieces for <paramref name="variant"/>; pure, so it can be checked without Unity.</summary>
        public static List<Piece> Plan(Variant variant, Frame f)
        {
            var p = new List<Piece>();
            if (variant == Variant.None) return p;
            const float bury = -0.05f;   // every piece starts inside the wall, so no face lies on the wall plane
            float c = f.CentreZ;
            float curb0 = f.StairsZ + 0.35f, curb1 = f.PortalZ - 0.35f;
            // Curbs: a narrow raised edge at both wall feet, ending short of the steps and the portal trim.
            p.Add(new Piece("Curb left", curb0, curb1, -0.03f, 0.10f, bury, 0.30f, 0));
            p.Add(new Piece("Curb right", curb0 + 0.12f, curb1 - 0.12f, -0.03f, 0.09f, bury, 0.26f, 0, true));
            // The shaded side keeps its large dark plane: one downpipe between its far lamp and the portal.
            float pipe = Mathf.Max(RightLampsZ.Max() + 0.9f, f.PortalZ - 1.6f);
            float pipeTop = Mathf.Min(5.2f, f.RightWallTop - 0.3f);
            if (pipe < f.PortalZ - 0.6f && pipeTop > 3f)
            {
                p.Add(new Piece("Downpipe", pipe - 0.06f, pipe + 0.06f, -0.04f, pipeTop + 0.1f, bury, 0.14f, 1, true));
                p.Add(new Piece("Downpipe hopper", pipe - 0.14f, pipe + 0.14f, pipeTop, pipeTop + 0.26f, bury, 0.22f, 1, true));
                p.Add(new Piece("Downpipe shoe", pipe - 0.09f, pipe + 0.09f, -0.02f, 0.22f, bury, 0.19f, 1, true));
            }

            if (variant == Variant.A)
            {
                // A tall, narrow, plainly closed stage door: the hood and lintel carry the silhouette.
                p.Add(new Piece("Door step", c - 0.95f, c + 0.95f, -0.03f, 0.16f, bury, 0.26f, 0));
                p.Add(new Piece("Door jamb near", c - 1.05f, c - 0.75f, 0.12f, 2.78f, bury, 0.20f, 0));
                p.Add(new Piece("Door jamb far", c + 0.75f, c + 1.05f, 0.12f, 2.78f, bury, 0.20f, 0));
                p.Add(new Piece("Door lintel", c - 1.15f, c + 1.15f, 2.75f, 3.05f, bury, 0.24f, 0));
                p.Add(new Piece("Door hood", c - 1.30f, c + 1.30f, 3.03f, 3.17f, bury, 0.55f, 0));
                p.Add(new Piece("Hood bracket near", c - 1.12f, c - 1.00f, 2.86f, 3.08f, 0.18f, 0.50f, 1));
                p.Add(new Piece("Hood bracket far", c + 1.00f, c + 1.12f, 2.86f, 3.08f, 0.18f, 0.50f, 1));
                // The leaf is recessed and dark, barred across, with no handle and no light: nothing to press.
                p.Add(new Piece("Door leaf", c - 0.78f, c + 0.78f, 0.14f, 2.77f, bury, 0.07f, 1));
                p.Add(new Piece("Leaf rail low", c - 0.70f, c + 0.70f, 0.90f, 0.98f, 0.05f, 0.10f, 1));
                p.Add(new Piece("Leaf rail high", c - 0.70f, c + 0.70f, 1.90f, 1.98f, 0.05f, 0.10f, 1));
                p.Add(new Piece("Locking bar", c - 0.90f, c + 0.90f, 1.16f, 1.26f, 0.05f, 0.16f, 1));
                // A blank plaque towards the arrival, below the far lamp.
                p.Add(new Piece("Plaque frame", c + 1.43f, c + 1.97f, 1.33f, 1.97f, bury, 0.05f, 0));
                p.Add(new Piece("Plaque board", c + 1.48f, c + 1.92f, 1.38f, 1.92f, bury, 0.07f, 1));
            }
            else if (variant == Variant.B)
            {
                // A low, wide, shuttered ticket window: a horizontal band under a long hood.
                p.Add(new Piece("Counter wall", c - 1.40f, c + 1.40f, -0.03f, 1.00f, bury, 0.18f, 0));
                p.Add(new Piece("Counter ledge", c - 1.50f, c + 1.50f, 0.98f, 1.08f, bury, 0.32f, 0));
                p.Add(new Piece("Window jamb near", c - 1.40f, c - 1.18f, 1.06f, 2.47f, bury, 0.16f, 0));
                p.Add(new Piece("Window jamb far", c + 1.18f, c + 1.40f, 1.06f, 2.47f, bury, 0.16f, 0));
                p.Add(new Piece("Shutter", c - 1.20f, c + 1.20f, 1.03f, 2.49f, bury, 0.06f, 1));
                for (int i = 0; i < 4; ++i)
                {
                    float y = 1.30f + 0.30f * i;
                    p.Add(new Piece("Shutter rib " + i, c - 1.15f, c + 1.15f, y, y + 0.05f, 0.04f, 0.09f, 1));
                }
                p.Add(new Piece("Window head", c - 1.50f, c + 1.50f, 2.45f, 2.70f, bury, 0.22f, 0));
                p.Add(new Piece("Sign frame", c - 1.18f, c + 1.18f, 2.68f, 3.36f, bury, 0.06f, 0));
                p.Add(new Piece("Sign board", c - 1.10f, c + 1.10f, 2.78f, 3.28f, bury, 0.08f, 1));
                p.Add(new Piece("Ticket hood", c - 1.70f, c + 1.70f, 3.34f, 3.46f, bury, 0.40f, 0));
            }
            return p;
        }

        /// <summary>First rule a plan breaks, or null (used by the generator before building, and by the review harness).</summary>
        public static string Check(List<Piece> plan, Frame f)
        {
            foreach (var x in plan)
            {
                if (x.A1 <= x.A0 || x.Y1 <= x.Y0 || x.D1 <= x.D0) return x.Name + ": empty box";
                if (x.Y0 < 2.4f && x.D1 > MaxReachBelowHead) return x.Name + $": reaches {x.D1:F2} m into the street below head height";
                if (x.D0 > 0f && !plan.Any(o => !o.Equals(x) && o.Right == x.Right && o.D0 < 0f && Touch(o, x)))
                    return x.Name + ": floats off the wall";
                if (x.A0 < f.StairsZ + 0.2f || x.A1 > f.PortalZ - 0.2f) return x.Name + ": runs into the steps or the portal";
                if (!x.Right && x.Y1 > 2.2f && x.Y0 < 3.4f && LeftLampsZ.Any(z => x.A0 < z + 0.45f && x.A1 > z - 0.45f))
                    return x.Name + ": hits a wall lamp";
                if (x.Right && x.Y1 > 2.2f && x.Y0 < 3.4f && RightLampsZ.Any(z => x.A0 < z + 0.45f && x.A1 > z - 0.45f))
                    return x.Name + ": hits a wall lamp";
            }
            // No two faces on one plane over a shared area (z-fighting): compare every pair of faces.
            for (int i = 0; i < plan.Count; ++i)
                for (int j = i + 1; j < plan.Count; ++j)
                {
                    var a = plan[i]; var b = plan[j];
                    if (a.Right != b.Right) continue;
                    string clash = Coplanar(a, b);
                    if (clash != null) return $"{a.Name} / {b.Name}: share the {clash} plane";
                }
            return null;
        }

        static bool Touch(Piece a, Piece b) =>
            a.A0 <= b.A1 && b.A0 <= a.A1 && a.Y0 <= b.Y1 && b.Y0 <= a.Y1 && a.D0 <= b.D1 && b.D0 <= a.D1;

        static string Coplanar(Piece a, Piece b)
        {
            const float eps = 0.004f;
            bool Over(float a0, float a1, float b0, float b1) => Mathf.Min(a1, b1) - Mathf.Max(a0, b0) > eps;
            foreach (float pa in new[] { a.A0, a.A1 }) foreach (float pb in new[] { b.A0, b.A1 })
                if (Mathf.Abs(pa - pb) < eps && Over(a.Y0, a.Y1, b.Y0, b.Y1) && Over(a.D0, a.D1, b.D0, b.D1)) return "along";
            foreach (float pa in new[] { a.Y0, a.Y1 }) foreach (float pb in new[] { b.Y0, b.Y1 })
                if (pa > 0f && Mathf.Abs(pa - pb) < eps && Over(a.A0, a.A1, b.A0, b.A1) && Over(a.D0, a.D1, b.D0, b.D1)) return "height";
            foreach (float pa in new[] { a.D0, a.D1 }) foreach (float pb in new[] { b.D0, b.D1 })
                if (pa > 0f && Mathf.Abs(pa - pb) < eps && Over(a.A0, a.A1, b.A0, b.A1) && Over(a.Y0, a.Y1, b.Y0, b.Y1)) return "depth";
            return null;
        }

        /// <summary>Measure the street, build the selected variant and add it to <paramref name="scene"/>. Returns null for None.</summary>
        public static GameObject Build(Scene scene)
        {
            var variant = Selected;
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == RootName)) UnityEngine.Object.DestroyImmediate(old);
            if (variant == Variant.None) { Debug.Log("[V12 Street] variant None: no corner."); return null; }

            var colliders = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshCollider>(true))
                .Where(m => m.enabled && m.sharedMesh).ToArray();
            if (colliders.Length == 0) throw new InvalidOperationException("V12 street corner: no collision to measure.");
            Physics.SyncTransforms();
            float Cast(Vector3 origin, Vector3 dir, float max = 30f)
            {
                float best = float.PositiveInfinity;
                foreach (var col in colliders)
                    if (col.Raycast(new Ray(origin, dir), out RaycastHit hit, max) && hit.distance < best) best = hit.distance;
                if (float.IsInfinity(best)) throw new InvalidDataException($"V12 street corner: nothing hit from {origin} towards {dir}.");
                return best;
            }
            float Wall(Vector3 dir)
            {
                var hits = new[] { 20.5f, 21.5f, 22.5f, 23.5f, 24.5f }
                    .Select(z => StreetAxis.x + dir.x * Cast(new Vector3(StreetAxis.x, StreetAxis.y, z), dir)).OrderBy(x => x).ToArray();
                if (hits[^1] - hits[0] > 0.06f)
                    throw new InvalidDataException($"V12 street corner: wall towards {dir} is not flat ({hits[0]:F2}..{hits[^1]:F2}).");
                return hits[2];
            }
            var f = new Frame { FloorY = StreetAxis.y + 0.8f - Cast(StreetAxis + Vector3.up * 0.8f, Vector3.down) };
            f.LeftX = Wall(Vector3.right);
            f.RightX = Wall(Vector3.left);
            var nearLeft = new Vector3(f.LeftX - 0.6f, f.FloorY + 1.2f, StreetAxis.z);
            f.PortalZ = nearLeft.z + Cast(nearLeft, Vector3.forward);
            f.StairsZ = nearLeft.z - Cast(new Vector3(nearLeft.x, f.FloorY + 0.08f, nearLeft.z), Vector3.back);
            // How high the shaded wall goes at the pipe: cast at rising heights until the wall stops answering.
            f.RightWallTop = 0f;
            for (float y = 1f; y <= 7f; y += 0.5f)
            {
                var o = new Vector3(StreetAxis.x, f.FloorY + y, f.PortalZ - 1.6f);
                var ray = new Ray(o, Vector3.left);
                bool hitWall = colliders.Any(col => col.Raycast(ray, out RaycastHit h, 12f) && Mathf.Abs(o.x - h.distance - f.RightX) < 0.1f);
                if (!hitWall) break;
                f.RightWallTop = f.FloorY + y;
            }
            f.RightWallTop -= f.FloorY;
            if (Mathf.Abs(f.FloorY) > 0.3f || f.LeftX < 6f || f.LeftX > 10f || f.RightX > 0f || f.RightX < -5f
                || f.StairsZ < 13f || f.StairsZ > 17.5f || f.PortalZ < 25.5f || f.PortalZ > 32f)
                throw new InvalidDataException($"V12 street corner: unexpected street {Describe(f)}.");

            // The art meshes carry details the collision leaves out (frames, lamps, plinths). Survey them with
            // temporary colliders and take the first centre where every piece lands on a flat, empty wall.
            List<Piece> plan = null;
            var survey = new List<MeshCollider>();
            try
            {
                var street = new Bounds(new Vector3((f.LeftX + f.RightX) * .5f, 3f, (f.StairsZ + f.PortalZ) * .5f),
                    new Vector3(f.LeftX - f.RightX + 2f, 8f, f.PortalZ - f.StairsZ + 2f));
                foreach (var mf in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (!mr || !mr.enabled || !mf.sharedMesh || !mr.bounds.Intersects(street) || mf.GetComponent<Collider>()) continue;
                    var temp = mf.gameObject.AddComponent<MeshCollider>();
                    temp.sharedMesh = mf.sharedMesh;
                    survey.Add(temp);
                }
                Physics.SyncTransforms();
                var art = survey.Concat(colliders).ToArray();
                var rejected = new List<string>();
                foreach (float centre in FeatureCentres)
                {
                    f.CentreZ = centre;
                    var candidate = Plan(variant, f);
                    string problem = Check(candidate, f) ?? Clear(candidate, f, art);
                    if (problem == null) { plan = candidate; break; }
                    rejected.Add($"z {centre:F1}: {problem}");
                }
                if (plan == null)
                {
                    // Don't stop the campaign build over a greybox: say why and leave the street as it was.
                    Debug.LogWarning("[V12 Street] no clear place, corner skipped. " + string.Join("; ", rejected) + ". " + Describe(f));
                    return null;
                }
                if (rejected.Count > 0) Debug.LogWarning("[V12 Street] moved along the wall. " + string.Join("; ", rejected));
            }
            finally
            {
                foreach (var temp in survey) UnityEngine.Object.DestroyImmediate(temp);
                Physics.SyncTransforms();
            }

            Material Find(string name) => scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
                .SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m && m.name == name)
                ?? AssetDatabase.LoadAssetAtPath<Material>(ParadoxWalkLookdev.Folder + "/Materials/" + name + ".mat")
                ?? throw new FileNotFoundException("V12 street corner: material " + name);
            var materials = new[] { Find(StoneMaterial), Find(DarkMaterial) };

            Mesh mesh = Bake(plan, f, "V12_StreetCorner_" + variant);
            Directory.CreateDirectory(MeshFolder);
            string path = $"{MeshFolder}/V12_StreetCorner_{variant}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.isStatic = false;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            Debug.Log($"[V12 Street] variant {variant}: {plan.Count} boxes, {mesh.triangles.Length / 3} triangles, " +
                      $"{mesh.vertexCount} vertices, 1 renderer, 2 existing materials. {Describe(f)}");
            return go;
        }

        /// <summary>
        /// Every wall-mounted piece must land on the wall plane (±4 cm) over its whole footprint: nothing in the art
        /// sticks out where it goes and there is no recess behind it. Curbs only need the wall foot to sit inside them.
        /// </summary>
        static string Clear(List<Piece> plan, Frame f, Collider[] art)
        {
            foreach (var x in plan.Where(x => x.D0 < 0f))
            {
                bool curb = x.Name.StartsWith("Curb", StringComparison.Ordinal);
                float wall = x.Right ? f.RightX : f.LeftX, s = x.Right ? 1f : -1f;
                for (int i = 0; i <= 4; ++i)
                    for (int j = 0; j <= 2; ++j)
                    {
                        float z = Mathf.Lerp(x.A0 + 0.02f, x.A1 - 0.02f, i / 4f);
                        float y = f.FloorY + Mathf.Lerp(Mathf.Max(x.Y0, 0.03f), x.Y1 - 0.02f, j / 2f);
                        var origin = new Vector3(wall + s * 1.2f, y, z);
                        var ray = new Ray(origin, new Vector3(-s, 0f, 0f));
                        float best = float.PositiveInfinity;
                        foreach (var col in art)
                            if (col.Raycast(ray, out RaycastHit hit, 2f) && hit.distance < best) best = hit.distance;
                        float proud = 1.2f - best;   // how far in front of the wall plane the first surface is
                        if (float.IsInfinity(best)) return $"{x.Name}: no wall behind it at z {z:F2} y {y:F2}";
                        if (curb ? proud > x.D1 - 0.03f || proud < -0.04f : Mathf.Abs(proud) > 0.04f)
                            return $"{x.Name}: wall is {proud * 100f:F0} cm off plane at z {z:F2} y {y:F2}";
                    }
            }
            return null;
        }

        static string Describe(Frame f) =>
            $"floor {f.FloorY:F3}, left wall x {f.LeftX:F3}, right wall x {f.RightX:F3}, steps z {f.StairsZ:F3}, " +
            $"portal z {f.PortalZ:F3}, right wall top {f.RightWallTop:F1}";

        /// <summary>World-space boxes with metre-scale UVs (so the reused masonry maps keep their scale) and tangents.</summary>
        static Mesh Bake(List<Piece> plan, Frame f, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var subs = new[] { new List<int>(), new List<int>() };
            foreach (var x in plan)
            {
                // Left wall: street is −X from the wall face. Right wall: street is +X.
                float wall = x.Right ? f.RightX : f.LeftX, s = x.Right ? 1f : -1f;
                float d0 = wall + s * x.D0, d1 = wall + s * x.D1;
                var min = new Vector3(Mathf.Min(d0, d1), f.FloorY + x.Y0, x.A0);
                var max = new Vector3(Mathf.Max(d0, d1), f.FloorY + x.Y1, x.A1);
                AddBox(min, max, v, n, uv, subs[x.Sub]);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(subs[0], 0); mesh.SetTriangles(subs[1], 1);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static void AddBox(Vector3 min, Vector3 max, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            foreach (var normal in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(normal.y) > .5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(normal, u);
                Vector3 centre = (min + max) * .5f, half = (max - min) * .5f;
                Vector3 fc = centre + Vector3.Scale(normal, half);
                Vector3 hu = Vector3.Scale(u, half), hw = Vector3.Scale(w, half);
                hu = new Vector3(Mathf.Abs(hu.x), Mathf.Abs(hu.y), Mathf.Abs(hu.z));
                hw = new Vector3(Mathf.Abs(hw.x), Mathf.Abs(hw.y), Mathf.Abs(hw.z));
                var corners = new[] { fc - hu - hw, fc + hu - hw, fc + hu + hw, fc - hu + hw };
                int i = v.Count;
                foreach (var c in corners)
                {
                    v.Add(c); n.Add(normal);
                    // Planar UV in metres on the face's two in-plane axes.
                    Vector2 p = Mathf.Abs(normal.x) > .5f ? new Vector2(c.z, c.y) : Mathf.Abs(normal.y) > .5f ? new Vector2(c.x, c.z) : new Vector2(c.x, c.y);
                    uv.Add(p);
                }
                bool flip = Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), normal) < 0f;
                if (!flip) tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
        }
    }
}
