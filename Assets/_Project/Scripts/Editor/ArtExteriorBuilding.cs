using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// S10A exterior art (SYS-32, contract S10A_ExteriorArt_Design §1–§2): the building the player has been inside all
    /// along, seen from outside in level 06 and in the ending pull-back.
    /// - <c>ExteriorVista/ExteriorBuilding</c>: a ~48 m cube with a notch carved out of its +n / top edge (n = the exterior
    ///   cell's "up" = −gravity). The notch is the exterior cell's air: its back wall is the facade plane (the cell's
    ///   gravity slab sits on it, untouched), the gatehouses stand on that back wall, and it is open towards n and
    ///   towards world +Y, so the sky shows past the facade's upper edge. The interior rooms sit inside the cube.
    ///   2-level <see cref="LODGroup"/>: LOD0 = shape + storey bands + punched windows (same 1.4 × 2.2 m / 3 m bay / 4 m
    ///   storey module as the facade slab) + cornice + notch-wall seams; LOD1 = shape + flush band colour.
    ///   Faces are single-sided, so from inside a room the cube is invisible (window views keep the vista).
    /// - <c>ExteriorVista/FloatingCubes</c>: <see cref="FloatingCubeCount"/> cubes 1–6 m, 40–200 m outside the building in the
    ///   upper hemisphere, above the vista towers; one shared mesh, the vista materials (no per-cube material instances).
    /// - <c>ExteriorVista/CloudSlabs</c>: <see cref="CloudSlabCount"/> thin horizontal slabs (flat Ivory top, Salmon-Ivory
    ///   sides / underside), over and around the building.
    /// Presentation only: no colliders, no shadow casting; deterministic per level id; built only for levels with an
    /// exterior cell whose gravity is horizontal (the facade is vertical and world +Y is the building's top).
    /// </summary>
    public static class ArtExteriorBuilding
    {
        public const string RootName = "ExteriorVista";
        public const string BuildingName = "ExteriorBuilding";
        public const string Lod0Name = "ExteriorBuilding_LOD0";
        public const string Lod1Name = "ExteriorBuilding_LOD1";
        public const string FloatingCubesName = "FloatingCubes";
        public const string FloatingCubePrefix = "FloatingCube_";
        public const string CloudSlabsName = "CloudSlabs";
        public const string CloudSlabPrefix = "CloudSlab_";
        public const string GatehouseTrimName = "GatehouseTrim";

        /// <summary>
        /// LOD0 → LOD1 screenRelativeTransitionHeight. 0.40, not the contract's first 0.20 (lead ruling 2026-11-06): the PC
        /// quality level has lodBias 2, so the K3 frame (≈ 0.10 × 2 = 0.20 at FOV 75, 0.28 at FOV 60) must fall below it;
        /// on the facade the building is ≈ 3.4. See ArtBible §12.
        /// </summary>
        public const float Lod0Transition = 0.40f;
        public const float Lod1Cull = 0.01f;
        public const int Lod0TriangleBudget = 20000, Lod1TriangleBudget = 2000;

        /// <summary>Edge of the building cube (m).</summary>
        public const float Edge = 48f;
        public const int FloatingCubeCount = 32;
        public const int CloudSlabCount = 10;
        public const float Storey = 4f;

        const float BandHeight = 0.3f, BandProud = 0.18f, CorniceHeight = 0.6f, CorniceProud = 0.35f;
        const float WindowWidth = 1.4f, WindowHeight = 2.2f, WindowFrame = 0.08f, Bay = 3f;
        /// <summary>Vista towers top out below this (ArtVista: far ring ≤ 75 m + two 12 m setbacks).</summary>
        const float AboveVistaTowers = 112f;

        /// <summary>Where the building goes (world space). k = facade-normal axis, j = the other horizontal axis.</summary>
        public struct Plan
        {
            public Bounds Cube;
            public Bounds Notch;
            public int K, J;
            /// <summary>+1 / −1: direction of n (= −gravity of the exterior cell) along axis K.</summary>
            public float Sigma;
            /// <summary>Coordinate (along K) of the notch's back wall = back of the facade slab.</summary>
            public float NotchBack;
            public string RoomId;
        }

        public static bool HasExterior(LevelLayout level) => level.rooms.Any(r => r.IsExterior);

        /// <summary>The building's placement for <paramref name="level"/>, or false (no exterior cell / vertical gravity).</summary>
        public static bool TryPlan(LevelLayout level, out Plan plan)
        {
            plan = default;
            RoomLayout room = level.rooms.FirstOrDefault(r => r.IsExterior);
            if (room == null) return false;
            Vector3 n = -room.GravityAxisDirection;
            if (Mathf.Abs(n.y) > 0.5f) return false;
            int k = Mathf.Abs(n.x) > 0.5f ? 0 : 2, j = 2 - k;
            float sigma = Mathf.Sign(n[k]);
            float t = room.wallThickness;
            Vector3 volMin = room.position - new Vector3(room.size.x * 0.5f, 0f, room.size.z * 0.5f);
            Vector3 volMax = volMin + room.size;
            float facade = sigma > 0f ? volMin[k] : volMax[k];
            float back = facade - sigma * t;

            // Interior rooms (everything else) must end up inside the cube, so the notch is deep enough to swallow them.
            Bounds? interior = null;
            foreach (RoomLayout r in level.rooms.Where(r => !r.IsExterior))
            {
                var b = new Bounds(r.position + Vector3.up * (r.size.y * 0.5f), r.size + Vector3.one * (2f * r.wallThickness));
                if (interior == null) interior = b;
                else
                {
                    Bounds acc = interior.Value;
                    acc.Encapsulate(b);
                    interior = acc;
                }
            }
            float depth = room.size[k] + t + 1f;
            if (interior != null)
            {
                float reach = sigma > 0f ? interior.Value.max[k] - back : back - interior.Value.min[k];
                depth = Mathf.Max(depth, reach + 1.75f);
            }
            depth = Mathf.Ceil(depth * 4f) / 4f;

            // Notch along j: the cell plus a margin, plus room for each gatehouse standing out of that side.
            float lo = volMin[j] - 1.5f, hi = volMax[j] + 1.5f, bottom = volMin.y - 1f;
            float gate = t + GreyboxRoomSolver.GatehouseDepth + 2.75f;
            foreach (DoorLayout door in room.doors)
            {
                Vector3 o = GreyboxRoomSolver.OutwardNormal(door);
                if (o[j] > 0.5f) hi = Mathf.Max(hi, volMax[j] + gate);
                else if (o[j] < -0.5f) lo = Mathf.Min(lo, volMin[j] - gate);
                else if (o.y < -0.5f) bottom = Mathf.Min(bottom, volMin.y - gate);
            }
            float top = volMax.y + t;

            bool interiorLow = interior == null || interior.Value.center[j] <= (lo + hi) * 0.5f;
            float edge = Mathf.Max(Edge, hi - lo + 8f, top - bottom + 8f);
            float jLo = interiorLow ? hi + 4f - edge : lo - 4f;
            float outer = back + sigma * depth, inner = outer - sigma * edge;

            plan = new Plan
            {
                K = k,
                J = j,
                Sigma = sigma,
                NotchBack = back,
                RoomId = room.roomId,
                Cube = FromRanges(k, j, Mathf.Min(inner, outer), Mathf.Max(inner, outer), top - edge, top, jLo, jLo + edge),
                Notch = FromRanges(k, j, Mathf.Min(back, outer), Mathf.Max(back, outer), bottom, top, lo, hi),
            };
            if (interior != null && interior.Value.Intersects(plan.Notch))
                Debug.LogWarning($"[ArtExteriorBuilding] {level.levelId}: interior rooms reach into the notch {plan.Notch}");
            return true;
        }

        static Bounds FromRanges(int k, int j, float k0, float k1, float y0, float y1, float j0, float j1)
        {
            Vector3 min = Vector3.zero, max = Vector3.zero;
            min[k] = k0;
            max[k] = k1;
            min[j] = j0;
            max[j] = j1;
            min.y = y0;
            max.y = y1;
            var b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }

        // ------------------------------------------------------------------------------------------ build

        /// <summary>Builds <c>ExteriorVista</c> (top level). Returns null when the level has no usable exterior cell.</summary>
        /// <remarks><paramref name="cloudTop"/> / <paramref name="cloudShade"/>: the cloud materials (Art style owns material
        /// creation); null falls back to the exterior plaster.</remarks>
        public static GameObject Build(LevelLayout level, ArtMaterials mats, Material cloudTop = null, Material cloudShade = null)
        {
            if (!TryPlan(level, out Plan plan)) return null;
            var root = new GameObject(RootName);
            BuildBuilding(root.transform, plan, mats);
            var rng = new System.Random(StableHash(level.levelId + "/" + RootName));
            var occupied = new List<Bounds> { Grow(plan.Cube, 6f) };
            BuildFloatingCubes(root.transform, level, plan, mats, rng, occupied);
            BuildClouds(root.transform, level, plan, mats, cloudTop, cloudShade, rng, occupied);
            return root;
        }

        /// <summary>One vertical face (or face piece) of the solid, with what LOD0 puts on it.</summary>
        struct Face
        {
            public int Axis;      // K or J
            public float Coord;   // plane coordinate along Axis
            public float Sign;    // outward normal = Sign along Axis
            public float H0, H1;  // range along the other horizontal axis
            public float Y0, Y1;
            public bool Detail;   // bands / windows / cornice
            public bool Seams;    // notch wall: vertical seams instead of windows
        }

        static void BuildBuilding(Transform root, Plan p, ArtMaterials mats)
        {
            int k = p.K, j = p.J;
            Bounds c = p.Cube, nt = p.Notch;
            float outer = p.Sigma > 0f ? c.max[k] : c.min[k];
            float inner = p.Sigma > 0f ? c.min[k] : c.max[k];
            float back = p.NotchBack;
            float kLoN = nt.min[k], kHiN = nt.max[k];
            float y0 = c.min.y, top = c.max.y, floorY = nt.min.y;

            // Vertical faces of "cube minus notch".
            var faces = new List<Face>
            {
                // Outer n face, around the notch mouth.
                new Face { Axis = k, Coord = outer, Sign = p.Sigma, H0 = c.min[j], H1 = nt.min[j], Y0 = y0, Y1 = top, Detail = true },
                new Face { Axis = k, Coord = outer, Sign = p.Sigma, H0 = nt.max[j], H1 = c.max[j], Y0 = y0, Y1 = top, Detail = true },
                new Face { Axis = k, Coord = outer, Sign = p.Sigma, H0 = nt.min[j], H1 = nt.max[j], Y0 = y0, Y1 = floorY, Detail = true },
                // Back (−n) and the two j sides.
                new Face { Axis = k, Coord = inner, Sign = -p.Sigma, H0 = c.min[j], H1 = c.max[j], Y0 = y0, Y1 = top, Detail = true },
                new Face { Axis = j, Coord = c.min[j], Sign = -1f, H0 = c.min[k], H1 = c.max[k], Y0 = y0, Y1 = top, Detail = true },
                new Face { Axis = j, Coord = c.max[j], Sign = 1f, H0 = c.min[k], H1 = c.max[k], Y0 = y0, Y1 = top, Detail = true },
                // Notch side walls (face into the notch) and its back wall (the facade plane: bare, the slab is the facade).
                new Face { Axis = j, Coord = nt.min[j], Sign = 1f, H0 = kLoN, H1 = kHiN, Y0 = floorY, Y1 = top, Detail = true, Seams = true },
                new Face { Axis = j, Coord = nt.max[j], Sign = -1f, H0 = kLoN, H1 = kHiN, Y0 = floorY, Y1 = top, Detail = true, Seams = true },
                new Face { Axis = k, Coord = back, Sign = p.Sigma, H0 = nt.min[j], H1 = nt.max[j], Y0 = floorY, Y1 = top },
            };

            var lod0 = new PartMeshBuilder();
            var lod1 = new PartMeshBuilder();
            foreach (PartMeshBuilder b in new[] { lod0, lod1 })
            {
                foreach (Face f in faces) FaceQuad(b, f, 0);
                // Top: cube top minus the notch mouth; bottom; notch floor.
                float kInnerLo = Mathf.Min(inner, back), kInnerHi = Mathf.Max(inner, back);
                HQuad(b, k, j, top, 1f, kInnerLo, kInnerHi, c.min[j], c.max[j], 0);
                HQuad(b, k, j, top, 1f, kLoN, kHiN, c.min[j], nt.min[j], 0);
                HQuad(b, k, j, top, 1f, kLoN, kHiN, nt.max[j], c.max[j], 0);
                HQuad(b, k, j, y0, -1f, c.min[k], c.max[k], c.min[j], c.max[j], 0);
                HQuad(b, k, j, floorY, 1f, kLoN, kHiN, nt.min[j], nt.max[j], 0);
            }

            // Storey bands: LOD0 proud Navy boxes, LOD1 the same colour as flush strips.
            foreach (Face f in faces.Where(f => f.Detail))
            {
                for (float y = Mathf.Ceil((f.Y0 + 1f) / Storey) * Storey; y < f.Y1 - 1f; y += Storey)
                {
                    ProudStrip(lod0, f, f.H0, f.H1, y - BandHeight * 0.5f, y + BandHeight * 0.5f, BandProud, 1);
                    FlushStrip(lod1, f, f.H0, f.H1, y - BandHeight * 0.5f, y + BandHeight * 0.5f, 0.02f, 1);
                }
                if (Mathf.Approximately(f.Y1, top))
                    ProudStrip(lod0, f, f.H0, f.H1, top - CorniceHeight, top + 0.05f, CorniceProud, 1);
                else
                    FlushStrip(lod1, f, f.H0, f.H1, f.Y1 - BandHeight, f.Y1, 0.02f, 1);
            }

            // LOD0: punched windows (outer faces), seams (notch walls), notch floor margin line.
            foreach (Face f in faces.Where(f => f.Detail))
            {
                if (f.Seams)
                {
                    float lo = Mathf.Min(f.H0, f.H1), hi = Mathf.Max(f.H0, f.H1);
                    for (float h = Mathf.Ceil((lo + 1.5f) / Storey) * Storey; h < hi - 1.5f; h += Storey)
                        FlushStrip(lod0, f, h - 0.05f, h + 0.05f, f.Y0, f.Y1 - CorniceHeight, 0.015f, 1);
                    continue;
                }
                Windows(lod0, f);
            }

            var building = new GameObject(BuildingName);
            building.transform.SetParent(root, false);
            Renderer r0 = Emit(building.transform, Lod0Name, lod0, new[] { mats.Exterior, mats.FrameNavy, mats.FacadeWindow });
            Renderer r1 = Emit(building.transform, Lod1Name, lod1, new[] { mats.Exterior, mats.FrameNavy });
            var group = building.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.None;
            group.SetLODs(new[] { new LOD(Lod0Transition, new[] { r0 }), new LOD(Lod1Cull, new[] { r1 }) });
            group.RecalculateBounds();
            Debug.Log($"[ArtExteriorBuilding] {BuildingName}: cube {p.Cube.min}..{p.Cube.max}, notch {p.Notch.min}..{p.Notch.max}, " +
                      $"LOD0 {lod0.Triangles} triangles, LOD1 {lod1.Triangles} triangles, size {group.size:0.#} m");
            if (lod0.Triangles > Lod0TriangleBudget || lod1.Triangles > Lod1TriangleBudget)
                throw new System.InvalidOperationException(
                    $"[ArtExteriorBuilding] over budget: LOD0 {lod0.Triangles}/{Lod0TriangleBudget}, LOD1 {lod1.Triangles}/{Lod1TriangleBudget}");
        }

        /// <summary>Windows centred in every storey, one per <see cref="Bay"/> across the face (facade-slab module).</summary>
        static void Windows(PartMeshBuilder b, Face f)
        {
            float lo = Mathf.Min(f.H0, f.H1), hi = Mathf.Max(f.H0, f.H1);
            int bays = Mathf.FloorToInt((hi - lo - 2f) / Bay);
            if (bays <= 0) return;
            float first = (lo + hi) * 0.5f - (bays - 1) * Bay * 0.5f;
            for (float s = Mathf.Ceil(f.Y0 / Storey) * Storey; s + Storey <= f.Y1 - 0.5f; s += Storey)
            {
                float cy = s + Storey * 0.5f, wy0 = cy - WindowHeight * 0.5f, wy1 = cy + WindowHeight * 0.5f;
                for (int i = 0; i < bays; i++)
                {
                    float cx = first + i * Bay, x0 = cx - WindowWidth * 0.5f, x1 = cx + WindowWidth * 0.5f;
                    FlushStrip(b, f, x0 + WindowFrame, x1 - WindowFrame, wy0 + WindowFrame, wy1 - WindowFrame, 0.012f, 2);
                    FlushStrip(b, f, x0, x1, wy0, wy0 + WindowFrame, 0.02f, 1);
                    FlushStrip(b, f, x0, x1, wy1 - WindowFrame, wy1, 0.02f, 1);
                    FlushStrip(b, f, x0, x0 + WindowFrame, wy0 + WindowFrame, wy1 - WindowFrame, 0.02f, 1);
                    FlushStrip(b, f, x1 - WindowFrame, x1, wy0 + WindowFrame, wy1 - WindowFrame, 0.02f, 1);
                }
            }
        }

        static Vector3 Point(int axis, float coord, int hAxis, float h, float y)
        {
            Vector3 v = Vector3.zero;
            v[axis] = coord;
            v[hAxis] = h;
            v.y = y;
            return v;
        }

        static int HAxis(Face f) => f.Axis == 0 ? 2 : 0;

        static Vector3 Normal(Face f)
        {
            Vector3 n = Vector3.zero;
            n[f.Axis] = f.Sign;
            return n;
        }

        static void FaceQuad(PartMeshBuilder b, Face f, int sub)
        {
            if (Mathf.Abs(f.H1 - f.H0) < 1e-3f || f.Y1 - f.Y0 < 1e-3f) return;
            int h = HAxis(f);
            b.Quad(Point(f.Axis, f.Coord, h, f.H0, f.Y0), Point(f.Axis, f.Coord, h, f.H1, f.Y0),
                Point(f.Axis, f.Coord, h, f.H1, f.Y1), Point(f.Axis, f.Coord, h, f.H0, f.Y1), Normal(f), sub);
        }

        /// <summary>A single-sided quad <paramref name="proud"/> in front of the face (paint: windows, LOD1 bands, seams).</summary>
        static void FlushStrip(PartMeshBuilder b, Face f, float h0, float h1, float y0, float y1, float proud, int sub)
        {
            Face s = f;
            s.Coord = f.Coord + f.Sign * proud;
            s.H0 = h0;
            s.H1 = h1;
            s.Y0 = y0;
            s.Y1 = y1;
            FaceQuad(b, s, sub);
        }

        /// <summary>A box standing <paramref name="proud"/> out of the face (no back face); ends run past the corners.</summary>
        static void ProudStrip(PartMeshBuilder b, Face f, float h0, float h1, float y0, float y1, float proud, int sub)
        {
            int h = HAxis(f);
            float lo = Mathf.Min(h0, h1) - proud, hi = Mathf.Max(h0, h1) + proud;
            Vector3 centre = Point(f.Axis, f.Coord + f.Sign * proud * 0.5f, h, (lo + hi) * 0.5f, (y0 + y1) * 0.5f);
            Vector3 size = Point(f.Axis, proud, h, hi - lo, y1 - y0);
            b.Box(centre, size, sub, -Normal(f));
        }

        static void HQuad(PartMeshBuilder b, int k, int j, float y, float sign, float k0, float k1, float j0, float j1, int sub)
        {
            if (Mathf.Abs(k1 - k0) < 1e-3f || Mathf.Abs(j1 - j0) < 1e-3f) return;
            Vector3 P(float a, float c)
            {
                Vector3 v = Vector3.zero;
                v[k] = a;
                v[j] = c;
                v.y = y;
                return v;
            }
            b.Quad(P(k0, j0), P(k1, j0), P(k1, j1), P(k0, j1), Vector3.up * sign, sub);
        }

        static Renderer Emit(Transform parent, string name, PartMeshBuilder b, Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            NoShadows(r);
            return r;
        }

        static void NoShadows(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ------------------------------------------------------------------------------------------ floating cubes, clouds

        static Bounds Grow(Bounds b, float m)
        {
            b.Expand(2f * m);
            return b;
        }

        /// <summary>Clear of the vista towers: inside the vista's keep-out ring, or above the tallest tower.</summary>
        static bool ClearOfVista(Bounds b, Rect keep) =>
            b.min.y > AboveVistaTowers || (keep.Contains(new Vector2(b.min.x, b.min.z)) && keep.Contains(new Vector2(b.max.x, b.max.z)));

        static Rect VistaKeep(LevelLayout level)
        {
            Bounds lb = ArtVista.LevelBounds(level);
            float c = ArtVista.Clearance;
            return new Rect(lb.min.x - c, lb.min.z - c, lb.size.x + 2f * c, lb.size.z + 2f * c);
        }

        static void BuildFloatingCubes(Transform root, LevelLayout level, Plan p, ArtMaterials mats, System.Random rng,
            List<Bounds> occupied)
        {
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Rect keep = VistaKeep(level);
            var group = new GameObject(FloatingCubesName).transform;
            group.SetParent(root, false);
            var mb = new PartMeshBuilder();
            mb.Box(Vector3.zero, Vector3.one);
            Mesh mesh = mb.Bake("FloatingCube_Mesh");
            Vector3 centre = p.Cube.center;
            float half = Edge * 0.5f;
            int placed = 0;
            for (int attempt = 0; placed < FloatingCubeCount && attempt < 4000; attempt++)
            {
                float az = F(0f, Mathf.PI * 2f), el = F(12f, 70f) * Mathf.Deg2Rad;
                float dist = half + F(40f, 200f);
                Vector3 dir = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az));
                Vector3 pos = centre + dir * dist;
                float size = 1f + 5f * Mathf.Sqrt((float)rng.NextDouble()); // 1–6 m, biased large so they read at 300 m
                var b = new Bounds(pos, Vector3.one * size);
                if (pos.y < p.Cube.max.y + 10f || !ClearOfVista(b, keep)) continue;
                if (occupied.Any(o => o.Intersects(Grow(b, 4f)))) continue;
                occupied.Add(b);
                var go = new GameObject($"{FloatingCubePrefix}{placed:00}");
                go.transform.SetParent(group, false);
                go.transform.localPosition = pos;
                go.transform.localScale = Vector3.one * size;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                float d = dist - half;
                Material m = d < 90f ? mats.VistaNear : d < 150f ? mats.VistaMid : mats.VistaFar;
                r.sharedMaterial = m != null ? m : mats.Exterior;
                NoShadows(r);
                placed++;
            }
            if (placed < FloatingCubeCount)
                Debug.LogWarning($"[ArtExteriorBuilding] only {placed}/{FloatingCubeCount} floating cubes placed");
        }

        static void BuildClouds(Transform root, LevelLayout level, Plan p, ArtMaterials mats, Material top, Material shade, System.Random rng,
            List<Bounds> occupied)
        {
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Rect keep = VistaKeep(level);
            var group = new GameObject(CloudSlabsName).transform;
            group.SetParent(root, false);
            var mb = new PartMeshBuilder();
            mb.Quad(new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f),
                new Vector3(-0.5f, 0.5f, 0.5f), Vector3.up, 0);
            mb.Box(Vector3.zero, Vector3.one, 1, Vector3.up);
            Mesh mesh = mb.Bake("CloudSlab_Mesh");
            Vector3 centre = p.Cube.center;
            int placed = 0;
            for (int attempt = 0; placed < CloudSlabCount && attempt < 4000; attempt++)
            {
                // Half of them close over the building (inside the vista's keep-out), half high up and far out.
                bool near = placed % 2 == 0;
                Vector3 size = new Vector3(F(24f, 70f), F(0.5f, 0.9f), F(10f, 26f));
                if (rng.NextDouble() < 0.5) size = new Vector3(size.z, size.y, size.x);
                Vector3 pos;
                if (near)
                {
                    // Over the building's back (behind the facade plane): seen above the cube from the ending camera, never
                    // as a slab hanging in the sky in front of a player standing on the facade.
                    pos = new Vector3(F(keep.xMin + size.x * 0.5f, keep.xMax - size.x * 0.5f), p.Cube.max.y + F(22f, 48f),
                        F(keep.yMin + size.z * 0.5f, keep.yMax - size.z * 0.5f));
                    float far = p.Sigma > 0f ? p.NotchBack - size[p.K] * 0.5f - 2f : p.NotchBack + size[p.K] * 0.5f + 2f;
                    float edge = p.Sigma > 0f ? (p.K == 0 ? keep.xMin : keep.yMin) + size[p.K] * 0.5f
                        : (p.K == 0 ? keep.xMax : keep.yMax) - size[p.K] * 0.5f;
                    pos[p.K] = F(Mathf.Min(far, edge), Mathf.Max(far, edge));
                }
                else
                {
                    float az = F(0f, Mathf.PI * 2f), dist = F(90f, 260f);
                    pos = centre + new Vector3(Mathf.Cos(az) * dist, 0f, Mathf.Sin(az) * dist);
                    pos.y = F(AboveVistaTowers + 8f, AboveVistaTowers + 70f);
                }
                var b = new Bounds(pos, size);
                if (!ClearOfVista(b, keep) || occupied.Any(o => o.Intersects(Grow(b, 3f)))) continue;
                occupied.Add(b);
                var go = new GameObject($"{CloudSlabPrefix}{placed:00}");
                go.transform.SetParent(group, false);
                go.transform.localPosition = pos;
                go.transform.localScale = size;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { top != null ? top : mats.Exterior, shade != null ? shade : mats.Exterior };
                NoShadows(r);
                placed++;
            }
            if (placed < CloudSlabCount)
                Debug.LogWarning($"[ArtExteriorBuilding] only {placed}/{CloudSlabCount} cloud slabs placed");
        }

        // ------------------------------------------------------------------------------------------ gatehouse trim

        /// <summary>
        /// Contract §2: a Navy cap and a band under it round the far end of each gatehouse (the end away from the facade),
        /// as a child <see cref="GatehouseTrimName"/> of <c>Gatehouse_&lt;socketId&gt;</c>. The BoxSpec, its renderer and the
        /// membrane in front of the gatehouse are untouched (the cap overhangs the front by less than the membrane gap).
        /// </summary>
        public static void TrimGatehouses(Transform roomRoot, RoomLayout room, ArtMaterials mats)
        {
            if (!room.IsExterior) return;
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            if (geometry == null) return;
            Vector3 n = -room.GravityAxisDirection;
            List<BoxSpec> boxes = GreyboxRoomSolver.SolveBoxes(room);
            foreach (DoorLayout door in room.doors)
            {
                string name = $"Gatehouse_{door.socketId}";
                Transform gate = geometry.Find(name);
                BoxSpec box = boxes.FirstOrDefault(x => x.Name == name);
                if (gate == null || box.Name == null) continue;
                Vector3 size = Abs(roomRoot.rotation * box.Size);
                Vector3 o = (roomRoot.rotation * GreyboxRoomSolver.OutwardNormal(door)).normalized;
                Vector3 nw = (roomRoot.rotation * n).normalized;
                int an = MaxAxis(nw), ao = MaxAxis(o), aw = 3 - an - ao;
                float sn = Mathf.Sign(nw[an]), so = Mathf.Sign(o[ao]);

                var b = new PartMeshBuilder();
                const float cap = 0.15f, over = 0.1f, front = 0.06f, band = 0.22f, proud = 0.03f;
                // Cap: on the far end, overhanging the three back / side edges, only `front` over the membrane side.
                Vector3 cc = Vector3.zero, cs = Vector3.zero;
                cc[an] = sn * (size[an] * 0.5f + cap * 0.5f);
                cs[an] = cap;
                cs[aw] = size[aw] + 2f * over;
                cs[ao] = size[ao] + over + front;
                cc[ao] = so * (over - front) * 0.5f;
                b.Box(cc, cs, 0);
                // Band just under the cap, all four sides.
                Vector3 bc = Vector3.zero, bs = Vector3.zero;
                bc[an] = sn * (size[an] * 0.5f - 0.05f - band * 0.5f);
                bs[an] = band;
                bs[aw] = size[aw] + 2f * proud;
                bs[ao] = size[ao] + 2f * proud;
                b.Box(bc, bs, 0);

                var go = new GameObject(GatehouseTrimName);
                go.transform.SetParent(gate, false);
                go.transform.SetPositionAndRotation(gate.position, Quaternion.identity);
                go.AddComponent<MeshFilter>().sharedMesh = b.Bake($"{GatehouseTrimName}_{door.socketId}");
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mats.FrameNavy;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        static int MaxAxis(Vector3 v)
        {
            Vector3 a = Abs(v);
            return a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
        }

        // ------------------------------------------------------------------------------------------ stats

        public static int Triangles(Renderer r)
        {
            var f = r != null ? r.GetComponent<MeshFilter>() : null;
            if (f == null || f.sharedMesh == null) return 0;
            long n = 0;
            for (int i = 0; i < f.sharedMesh.subMeshCount; i++) n += f.sharedMesh.GetIndexCount(i);
            return (int)(n / 3);
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char ch in s ?? "") h = h * 31 + ch;
                return h;
            }
        }
    }
}
