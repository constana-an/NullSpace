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
        const float GroundY = -14f;

        public static GameObject Build(LevelLayout level, ArtMaterials mats)
        {
            Bounds bounds = LevelBounds(level);
            Vector3 c = bounds.center;
            float r = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
            var rng = new System.Random(StableHash(level.levelId));
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var root = new GameObject(RootName);
            var near = new PartMeshBuilder();
            var mid = new PartMeshBuilder();
            var far = new PartMeshBuilder();
            var all = new List<Rect>(); // footprints placed so far (XZ), so blocks never interpenetrate

            bool Place(float angle, float dist, float w, float d, out Vector2 centre)
            {
                centre = new Vector2(c.x + Mathf.Cos(angle) * dist, c.z + Mathf.Sin(angle) * dist);
                var rect = new Rect(centre.x - w * 0.5f, centre.y - d * 0.5f, w, d);
                var grown = new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f);
                if (all.Any(o => o.Overlaps(grown))) return false;
                // Keep the level's own airspace clear.
                var keep = new Rect(bounds.min.x - Clearance, bounds.min.z - Clearance, bounds.size.x + 2f * Clearance, bounds.size.z + 2f * Clearance);
                if (keep.Overlaps(rect)) return false;
                all.Add(rect);
                return true;
            }

            // Near ring: sunlit planes with Navy slab bands (sub-mesh 1), setbacks, the odd skybridge.
            var nearBlocks = new List<(Vector2 c, float w, float d, float h)>();
            int nearCount = 16;
            for (int i = 0; i < nearCount; i++)
            {
                float angle = (i + F(-0.3f, 0.3f)) / nearCount * Mathf.PI * 2f;
                float w = F(10f, 22f), d = F(10f, 22f), h = F(14f, 40f);
                if (!Place(angle, r + Clearance + F(6f, 26f), w, d, out Vector2 p)) continue;
                nearBlocks.Add((p, w, d, h));
                Tower(near, p, w, d, h, rng, bands: true);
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
                near.Box(mid3, size, 0);
                near.Box(mid3 + Vector3.up * 1.4f, size + new Vector3(alongX ? 0f : 0.6f, -1.6f, alongX ? 0.6f : 0f), 1);
            }

            int midCount = 22;
            for (int i = 0; i < midCount; i++)
            {
                float angle = (i + 0.5f + F(-0.35f, 0.35f)) / midCount * Mathf.PI * 2f;
                float w = F(14f, 32f), d = F(14f, 32f), h = F(22f, 60f);
                if (!Place(angle, r + Clearance + F(45f, 80f), w, d, out Vector2 p)) continue;
                Tower(mid, p, w, d, h, rng, bands: true);
            }

            int farCount = 30;
            for (int i = 0; i < farCount; i++)
            {
                float angle = (i + F(-0.4f, 0.4f)) / farCount * Mathf.PI * 2f;
                float w = F(20f, 45f), d = F(20f, 45f), h = F(18f, 75f);
                if (!Place(angle, r + Clearance + F(120f, 190f), w, d, out Vector2 p)) continue;
                Tower(far, p, w, d, h, rng, bands: false);
            }

            Emit(root, "Vista_Near", near, new[] { mats.VistaNear, mats.FrameNavy });
            Emit(root, "Vista_Mid", mid, new[] { mats.VistaMid, mats.VistaMidBand });
            Emit(root, "Vista_Far", far, new[] { mats.VistaFar });

            var ground = new PartMeshBuilder();
            float g = r + 600f;
            ground.Quad(new Vector3(c.x - g, GroundY, c.z - g), new Vector3(c.x + g, GroundY, c.z - g),
                new Vector3(c.x + g, GroundY, c.z + g), new Vector3(c.x - g, GroundY, c.z + g), Vector3.up);
            Emit(root, "Vista_Ground", ground, new[] { mats.VistaGround });
            return root;
        }

        /// <summary>A block from the ground up: main mass, one or two setbacks, Navy slab bands every few storeys.</summary>
        static void Tower(PartMeshBuilder b, Vector2 p, float w, float d, float h, System.Random rng, bool bands)
        {
            float F(float a, float z) => a + (float)rng.NextDouble() * (z - a);
            float y0 = GroundY;
            b.Box(new Vector3(p.x, (y0 + h) * 0.5f, p.y), new Vector3(w, h - y0, d), 0);
            float top = h;
            int setbacks = rng.Next(0, 3);
            float sw = w, sd = d;
            for (int i = 0; i < setbacks; i++)
            {
                sw *= F(0.45f, 0.75f);
                sd *= F(0.45f, 0.75f);
                float sh = F(4f, 12f);
                float ox = F(-0.2f, 0.2f) * (w - sw), oz = F(-0.2f, 0.2f) * (d - sd);
                b.Box(new Vector3(p.x + ox, top + sh * 0.5f, p.y + oz), new Vector3(sw, sh, sd), 0);
                top += sh;
            }
            if (!bands) return;
            float step = F(5f, 8f);
            for (float y = 3f; y < h - 2f; y += step)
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
