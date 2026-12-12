using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Art_v2 exterior vista (S6D, ArtBible_v0.2 §10): distant brutalist blocks round the level under SHD_Sky, so every
    /// window and skylight shows warm sky and depth (C-13 / C-1). Presentation only: no colliders, no shadows cast (the
    /// rooms' sun pattern stays exactly as before), nothing inside <see cref="Clearance"/> of any room, no Signal Red and
    /// no door-like openings, so nothing out there can be mistaken for a room or a socket.
    /// Three rings for aerial perspective: near blocks lit by the sun (Peach / Ivory planes, Navy slab bands and
    /// skybridges), mid blocks in a softer Salmon ramp, far silhouettes flat mauve against the sky; a flat ground far
    /// below. Deterministic per level (seeded by the level id).
    /// </summary>
    public static class ArtVista
    {
        public const string RootName = "Vista";
        public const float Clearance = 28f;

        /// <summary>
        /// V12-05 roof-line candidates for the shed's street (Level_C1M_02_ShedHall only). Every scheme keeps the
        /// tower behind the transom sun flat and calm, and marks one tower due west of the yard (straight ahead when
        /// the player comes back through the garden gate) as the landmark.
        /// </summary>
        public enum ShedSkyline
        {
            /// <summary>Calm roofs with one off-centre plant room; a slender tower with a half-sun crown on the landmark.</summary>
            Spire,
            /// <summary>Staggered, corner-pushed cornices on every roof; the landmark climbs as a four-step ziggurat.</summary>
            Cornices,
            /// <summary>V11 terraced roofs; a high gallery with a lantern joins the landmark to its neighbour.</summary>
            Bridge,
        }

        /// <summary>
        /// Which <see cref="ShedSkyline"/> the generator paints: Spire, unless <c>NULLSPACE_SHED_SKYLINE</c> names another
        /// scheme (Cornices / Bridge), so the three can be generated and shot without editing code. GenerateCache
        /// fingerprints NULLSPACE_* variables, so switching it regenerates.
        /// </summary>
        public static readonly ShedSkyline ShedSkylineScheme =
            Enum.TryParse(Environment.GetEnvironmentVariable("NULLSPACE_SHED_SKYLINE"), true, out ShedSkyline scheme)
            && Enum.IsDefined(typeof(ShedSkyline), scheme) ? scheme : ShedSkyline.Spire;

        /// <summary>The shed level, the only one whose near ring is painted by <see cref="FirstLight"/>.</summary>
        public const string ShedLevelId = "Level_C1M_02_ShedHall";
        /// <summary>The transom half sun over the shed's south door (the spawn's focal point), room-local in Room_Y.</summary>
        public static readonly Vector3 ShedTransomSun = new Vector3(0f, 3.025f, -1.89f);
        /// <summary>
        /// World bearing (degrees from +X towards +Z) from Room_Y's centre to the landmark: due west, straight ahead
        /// when the player comes back through the garden gate (GATE faces West) and centred in the yard's west view.
        /// </summary>
        public const float ShedLandmarkBearing = 180f;
        const float GroundY = -14f;

        /// <summary>
        /// Ground plane height for <paramref name="level"/>: −14 m, or (S10A) the foot of the exterior building when the
        /// level has one, so the 48 m cube stands on it. Tower tops do not move (towers run from the ground up to h).
        /// </summary>
        public static float GroundHeight(LevelLayout level) =>
            ArtExteriorBuilding.TryPlan(level, out ArtExteriorBuilding.Plan plan) ? Mathf.Min(GroundY, plan.Cube.min.y) : GroundY;

        /// <param name="placed">Step 2C: receives every block's footprint (XZ) and top (world y), for <see cref="ArtEndingCity"/>.</param>
        /// <param name="density">S11 vistaDensity: multiplies the near / mid / far block counts (1 = unchanged, same blocks).</param>
        public static GameObject Build(LevelLayout level, ArtMaterials mats, float density = 1f, List<(Rect rect, float top)> placed = null)
        {
            int Count(int n) => Mathf.Max(1, Mathf.RoundToInt(n * density));
            Bounds bounds = LevelBounds(level);
            float groundY = GroundHeight(level);
            Vector3 c = bounds.center;
            float r = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
            var rng = new System.Random(StableHash(level.levelId));
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var root = new GameObject(RootName);
            // The shed's street uses a single vertex-painted mesh in the near
            // slot. Keep the same placement, bridge and setback random stream.
            bool courtyard = level.levelId == ShedLevelId;
            var street = courtyard ? new PaintedSheet() : null;
            var near = courtyard ? null : new PartMeshBuilder();
            var mid = new PartMeshBuilder();
            var far = new PartMeshBuilder();
            var all = new List<Rect>(); // footprints placed so far (XZ), so blocks never interpenetrate

            // S10A: the ending pulls the camera 300 m out along the exterior cell's Up and looks back at the building; keep
            // that avenue clear so no block stands between the camera and the building (contract S10A §1, K2 / K3).
            Avenue? avenue = EndingAvenue(level);
            bool Place(float angle, float dist, float w, float d, out Vector2 centre)
            {
                centre = new Vector2(c.x + Mathf.Cos(angle) * dist, c.z + Mathf.Sin(angle) * dist);
                var rect = new Rect(centre.x - w * 0.5f, centre.y - d * 0.5f, w, d);
                var grown = new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f);
                if (all.Any(o => o.Overlaps(grown))) return false;
                // Keep the level's own airspace clear.
                var keep = new Rect(bounds.min.x - Clearance, bounds.min.z - Clearance, bounds.size.x + 2f * Clearance, bounds.size.z + 2f * Clearance);
                if (keep.Overlaps(rect)) return false;
                if (avenue != null && avenue.Value.Overlaps(rect)) return false;
                all.Add(rect);
                return true;
            }

            // Near ring: sunlit planes with Navy slab bands (sub-mesh 1), setbacks, the odd skybridge.
            var nearBlocks = new List<(Vector2 c, float w, float d, float h)>();
            int nearCount = Count(16);
            for (int i = 0; i < nearCount; i++)
            {
                float angle = (i + F(-0.3f, 0.3f)) / nearCount * Mathf.PI * 2f;
                float w = F(10f, 22f), d = F(10f, 22f), h = F(14f, 40f);
                if (!Place(angle, r + Clearance + F(6f, 26f), w, d, out Vector2 p)) continue;
                nearBlocks.Add((p, w, d, h));
                Tower(near, p, w, d, h, rng, bands: true, groundY);
                placed?.Add((new Rect(p.x - w * 0.5f, p.y - d * 0.5f, w, d), h));
            }
            for (int i = 0; i + 1 < nearBlocks.Count; i += 3)
            {
                var a = nearBlocks[i];
                var b = nearBlocks[i + 1];
                float y = Mathf.Min(a.h, b.h) * F(0.45f, 0.75f);
                Vector3 pa = new Vector3(a.c.x, y, a.c.y), pb = new Vector3(b.c.x, y, b.c.y);
                Vector3 dir = pb - pa;
                if (dir.magnitude > 60f) continue;
                // A skybridge: an axis-aligned slab along the dominant axis between the two blocks (C-1).
                bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
                Vector3 mid3 = (pa + pb) * 0.5f;
                Vector3 size = alongX ? new Vector3(Mathf.Abs(dir.x), 2.2f, 4f) : new Vector3(4f, 2.2f, Mathf.Abs(dir.z));
                if (courtyard)
                {
                    FirstLight.StreetBridge(street, mid3, size);
                    continue;
                }
                near.Box(mid3, size, 0);
                near.Box(mid3 + Vector3.up * 1.4f, size + new Vector3(alongX ? 0f : 0.6f, -1.6f, alongX ? 0.6f : 0f), 1);
            }
            // V12-05: the shed's towers are painted once the whole ring is known (the landmark is chosen among them).
            // Painting draws no random numbers, so the mid and far rings below are placed exactly as before.
            if (courtyard)
            {
                var keepRect = new Rect(bounds.min.x - Clearance, bounds.min.z - Clearance,
                    bounds.size.x + 2f * Clearance, bounds.size.z + 2f * Clearance);
                FirstLight.StreetSkyline(street, level, nearBlocks, groundY, keepRect, ShedSkylineScheme);
            }

            int midCount = Count(22);
            for (int i = 0; i < midCount; i++)
            {
                float angle = (i + 0.5f + F(-0.35f, 0.35f)) / midCount * Mathf.PI * 2f;
                float w = F(14f, 32f), d = F(14f, 32f), h = F(22f, 60f);
                if (!Place(angle, r + Clearance + F(45f, 80f), w, d, out Vector2 p)) continue;
                Tower(mid, p, w, d, h, rng, bands: true, groundY, sparse: courtyard);
                placed?.Add((new Rect(p.x - w * 0.5f, p.y - d * 0.5f, w, d), h));
            }

            int farCount = Count(30);
            for (int i = 0; i < farCount; i++)
            {
                float angle = (i + F(-0.4f, 0.4f)) / farCount * Mathf.PI * 2f;
                float w = F(20f, 45f), d = F(20f, 45f), h = F(18f, 75f);
                if (!Place(angle, r + Clearance + F(120f, 190f), w, d, out Vector2 p)) continue;
                Tower(far, p, w, d, h, rng, bands: placed != null, groundY);   // step 2C: the ending city reads its far ring up close
                placed?.Add((new Rect(p.x - w * 0.5f, p.y - d * 0.5f, w, d), h));
            }

            if (courtyard && nearBlocks.Count > 0)
            {
                street.Save(root.transform, "ShedStreet");
                root.transform.Find("Opening Enamel").name = "Vista_Near";
            }
            else if (near != null) Emit(root, "Vista_Near", near, new[] { mats.VistaNear, mats.FrameNavy });
            Emit(root, "Vista_Mid", mid, new[] { mats.VistaMid, mats.VistaMidBand });
            Emit(root, "Vista_Far", far, placed != null ? new[] { mats.VistaFar, mats.VistaMidBand } : new[] { mats.VistaFar });

            var ground = new PartMeshBuilder();
            float g = r + 600f;
            ground.Quad(new Vector3(c.x - g, groundY, c.z - g), new Vector3(c.x + g, groundY, c.z - g),
                new Vector3(c.x + g, groundY, c.z + g), new Vector3(c.x - g, groundY, c.z + g), Vector3.up);
            Emit(root, "Vista_Ground", ground, new[] { mats.VistaGround });
            return root;
        }

        /// <summary>A block from the ground up: main mass, one or two setbacks, Navy slab bands every few storeys.</summary>
        static void Tower(PartMeshBuilder b, Vector2 p, float w, float d, float h, System.Random rng, bool bands, float y0, bool sparse = false)
        {
            float F(float a, float z) => a + (float)rng.NextDouble() * (z - a);
            b?.Box(new Vector3(p.x, (y0 + h) * 0.5f, p.y), new Vector3(w, h - y0, d), 0);
            float top = h;
            int setbacks = rng.Next(0, 3);
            float sw = w, sd = d;
            for (int i = 0; i < setbacks; i++)
            {
                sw *= F(0.45f, 0.75f);
                sd *= F(0.45f, 0.75f);
                float sh = F(4f, 12f);
                float ox = F(-0.2f, 0.2f) * (w - sw), oz = F(-0.2f, 0.2f) * (d - sd);
                b?.Box(new Vector3(p.x + ox, top + sh * 0.5f, p.y + oz), new Vector3(sw, sh, sd), 0);
                top += sh;
            }
            if (!bands) return;
            float step = F(5f, 8f);
            if (b == null) return;
            // Put the middle distance in broader, quieter groups behind the windows.
            if (sparse) step *= 2.35f;
            for (float y = sparse ? 8f : 3f; y < h - 2f; y += step)
                b.Box(new Vector3(p.x, y, p.y), new Vector3(w + 0.8f, 0.9f, d + 0.8f), 1);
            b.Box(new Vector3(p.x, h - 0.3f, p.y), new Vector3(w + 1.0f, 1.2f, d + 1.0f), 1); // parapet, proud of the roof
        }

        static void Emit(GameObject root, string name, PartMeshBuilder b, Material[] mats)
        {
            if (b.Triangles == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Bake(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Half-width of <see cref="EndingAvenue"/> across the sightline at the building (m) …</summary>
        public const float AvenueHalfWidth = 60f;
        /// <summary>… widening to this at the camera end, so no block fills the frame edge next to the lens (m).</summary>
        public const float AvenueHalfWidthAtCamera = 150f;
        /// <summary>How far the avenue runs past the ending camera's final position (m).</summary>
        public const float AvenueBeyondCamera = 40f;
        /// <summary>
        /// How far the avenue continues behind the building (from its far side): the K3 frame shows the cube against
        /// ground and sky, with only the far ring's skyline behind it, instead of lost among the near blocks.
        /// </summary>
        public const float AvenueBehind = 150f;

        /// <summary>A horizontal strip (XZ) of half-width <see cref="HalfWidth"/> around the segment <see cref="A"/>–<see cref="B"/>.</summary>
        public struct Avenue
        {
            public Vector2 A, B;
            /// <summary>Half-width at <see cref="A"/> (behind the building) and at <see cref="B"/> (past the camera), linear between.</summary>
            public float HalfWidth, HalfWidthAtB;

            /// <summary>True when the footprint comes within the strip (conservative: uses the rect's circumscribed circle).</summary>
            public bool Overlaps(Rect rect)
            {
                Vector2 p = rect.center, ab = B - A;
                float t = Mathf.Clamp01(Vector2.Dot(p - A, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                return Vector2.Distance(p, A + ab * t) < Mathf.Lerp(HalfWidth, HalfWidthAtB, t) + rect.size.magnitude * 0.5f;
            }
        }

        /// <summary>
        /// Footprint kept free of vista blocks round an exterior building (null without one): along the ending crane's
        /// sightline, from <see cref="AvenueBehind"/> behind the cube, through its centre, to
        /// <see cref="AvenueBeyondCamera"/> past the final camera (<see cref="ArtCapture.EndingPose"/> at x = 1, from the
        /// top of the facade), ±<see cref="AvenueHalfWidth"/> widening to ±<see cref="AvenueHalfWidthAtCamera"/>. The camera moves on a straight line, so this covers the path.
        /// </summary>
        public static Avenue? EndingAvenue(LevelLayout level)
        {
            if (!ArtExteriorBuilding.TryPlan(level, out ArtExteriorBuilding.Plan p)) return null;
            Vector3 up = Vector3.zero;
            up[p.K] = p.Sigma;
            Vector3 feet = p.Notch.center;
            feet[p.K] = p.NotchBack + p.Sigma * 0.26f;
            feet.y = p.Cube.max.y - 2.3f;
            Vector3 camera = ArtCapture.EndingPose(feet, up, Vector3.up, 1f).position;
            Vector2 c = new Vector2(p.Cube.center.x, p.Cube.center.z), cam = new Vector2(camera.x, camera.z);
            Vector2 dir = (cam - c).normalized;
            return new Avenue
            {
                A = c - dir * (ArtExteriorBuilding.Edge * 0.5f + AvenueBehind),
                B = cam + dir * AvenueBeyondCamera,
                HalfWidth = AvenueHalfWidth,
                HalfWidthAtB = AvenueHalfWidthAtCamera,
            };
        }

        /// <summary>
        /// Every room (walls included) and, S10A, the exterior building's cube: the vista keeps
        /// <see cref="Clearance"/> from all of it.
        /// </summary>
        public static Bounds LevelBounds(LevelLayout level)
        {
            Bounds? result = null;
            foreach (RoomLayout room in level.rooms)
            {
                float t = room.wallThickness;
                var b = new Bounds(room.position + Vector3.up * (room.size.y * 0.5f), room.size + Vector3.one * (2f * t));
                if (result == null) result = b;
                else
                {
                    Bounds acc = result.Value;
                    acc.Encapsulate(b);
                    result = acc;
                }
            }
            if (result != null && ArtExteriorBuilding.TryPlan(level, out ArtExteriorBuilding.Plan plan))
            {
                Bounds acc = result.Value;
                acc.Encapsulate(plan.Cube);
                result = acc;
            }
            return result ?? new Bounds(Vector3.zero, Vector3.one);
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
