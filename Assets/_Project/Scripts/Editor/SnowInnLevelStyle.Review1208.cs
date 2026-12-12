using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>Chapter 6 review 2026-12-08 (user playtest notes): standing-door rule signs on their own lintel boards, and
    /// use marks in the inner bath. Presentation only: renderers, no collider.</summary>
    public sealed partial class SnowInnLevelStyle
    {
        /// <summary>Top of the C6-MECH gate's head rail in socket space (see <see cref="MechGatePlaqueY"/>).</summary>
        const float MechGateHeadRailTop = 2.44f;
        public const string GateSignBoardName = "GateSignBoard";

        /// <summary>
        /// A standing door's pass-rule text ("PLAYER ONLY", GreyboxRoomBuilder) floated in the open band between the gate's
        /// head rail and beam, so from the other face it read mirrored under the eaves. It now sits on a small dark board
        /// seated on its own face's head rail: a lintel plaque that hides the letters from behind. Returns the board.
        /// </summary>
        static Renderer MountGateSign(Transform socket)
        {
            Transform sign = socket.Find(GreyboxRoomBuilder.GateSignName);
            if (sign == null || !sign.TryGetComponent(out Renderer sr)) return null;
            Bounds local = LocalBounds(socket, sr);
            const float padX = 0.07f, padY = 0.045f;
            float bottom = MechGateHeadRailTop + 0.005f;
            float lift = bottom + padY - local.min.y;
            sign.localPosition += new Vector3(0f, lift, 0f);
            local.center += new Vector3(0f, lift, 0f);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(board.GetComponent<Collider>());
            board.name = GateSignBoardName;
            board.transform.SetParent(socket, false);
            // behind the letters (toward the door plane, +Z in socket space), 1.6 cm thick
            board.transform.localPosition = new Vector3(local.center.x, local.center.y, sign.localPosition.z + 0.012f);
            board.transform.localRotation = Quaternion.identity;
            board.transform.localScale = new Vector3(local.size.x + 2f * padX, local.size.y + 2f * padY, 0.016f);
            var br = board.GetComponent<Renderer>();
            br.sharedMaterial = Lit("GateSignBoard", Hex("#3A2A22"), 0.22f);
            br.shadowCastingMode = ShadowCastingMode.Off;
            sign.localPosition += new Vector3(0f, 0f, -0.002f);
            return br;
        }

        static Bounds LocalBounds(Transform space, Renderer r)
        {
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            foreach (Vector3 c in Corners(r.bounds))
            {
                Vector3 p = space.InverseTransformPoint(c);
                lo = Vector3.Min(lo, p);
                hi = Vector3.Max(hi, p);
            }
            var b = new Bounds();
            b.SetMinMax(lo, hi);
            return b;
        }

        // ------------------------------------------------------------------------------------------ inner bath use marks

        const string BathRoom = "Room_BATH";

        /// <summary>
        /// Review 2026-12-08: at dawn the inner bath's pool, bench and tub read as models set down on a dry floor. Use marks
        /// instead of more props: the pool's rim stones are darker and glossier (wet) all round, a wet margin of uneven
        /// width surrounds the pool and the soaking tub on the floor, and wet prints lead from the wash bench to the pool.
        /// The rest of the floor (by the door and the wall lamps) stays dry by contrast. Transparent dark-glossy overlays a
        /// few millimetres proud of the surfaces; positions come from the room's dressing blocks.
        /// </summary>
        static int BathWear(LevelBuildContext ctx)
        {
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == BathRoom);
            if (room == null || !ctx.Rooms.TryGetValue(BathRoom, out Transform root)) return 0;
            FixtureLayout pool = room.fixtures?.FirstOrDefault(f => f.id == "Dressing_SouthBath");
            FixtureLayout tub = room.fixtures?.FirstOrDefault(f => f.id == "Dressing_SoutheastSoakingTub");
            FixtureLayout bench = room.fixtures?.FirstOrDefault(f => f.id == "Dressing_WashBench");
            if (pool == null) return 0;
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName) ?? root;
            var g = new GameObject("SnowInnBathWear").transform;
            g.SetParent(geometry, false);
            Material wet = WetMaterial("BathWet", new Color(0.035f, 0.045f, 0.08f, 0.5f), 0.22f);
            Material wetRim = WetMaterial("BathWetRim", new Color(0.03f, 0.04f, 0.07f, 0.55f), 0.25f);
            var rng = new System.Random(1208);
            float R() => (float)rng.NextDouble();
            int n = 0;
            float hx = room.size.x * 0.5f - 0.02f, hz = room.size.z * 0.5f - 0.02f;

            // pool rim: a wet band all round its top (rim 0.26 wide)
            Vector3 pc = pool.center, ps = pool.size;
            float top = pc.y + ps.y * 0.5f + 0.03f;
            RimGlints(g, pc, ps, top + .007f);
            n += Patch(g, "Wet_PoolRim", wetRim, RectRing(pc.x, pc.z, ps.x * 0.5f, ps.z * 0.5f, 0.26f, 0f, null), top);
            // floor margins round the pool and the tub, uneven outer edge
            n += Patch(g, "Wet_PoolMargin", wet, RectRing(pc.x, pc.z, ps.x * 0.5f, ps.z * 0.5f, 0f, 0.62f, R, hx, hz), 0.003f);
            if (tub != null)
                n += Patch(g, "Wet_TubMargin", wet, RectRing(tub.center.x, tub.center.z, tub.size.x * 0.5f, tub.size.z * 0.5f, 0f, 0.38f, R, hx, hz), 0.0035f);
            // the wash bench: a puddle under each stool spot, then prints toward the pool
            if (bench != null)
            {
                Vector3 bc = bench.center, bs = bench.size;
                float front = bc.z - bs.z * 0.5f - 0.18f;
                for (int i = 0; i < 3; i++)
                {
                    float x = bc.x - bs.x * 0.5f + bs.x * (i + 0.5f) / 3f + (R() - 0.5f) * 0.2f;
                    n += Patch(g, $"Wet_Bench{i}", wet, Blob(x, front + (R() - 0.5f) * 0.12f, 0.26f + R() * 0.12f, R), 0.004f);
                }
                Vector3 from = new Vector3(bc.x - bs.x * 0.25f, 0f, front - 0.35f), to = new Vector3(pc.x + ps.x * 0.5f + 0.4f, 0f, pc.z + ps.z * 0.5f + 0.5f);
                int steps = Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(from, to) / 0.62f), 3, 12);
                Vector3 dir = (to - from).normalized, side = Vector3.Cross(Vector3.up, dir);
                for (int i = 0; i < steps; i++)
                {
                    Vector3 p = Vector3.Lerp(from, to, (i + 0.5f) / steps) + side * ((i % 2 == 0 ? 1f : -1f) * 0.11f);
                    float fade = 1f - 0.6f * i / steps;   // drier toward the pool's dry side
                    n += Patch(g, $"Wet_Print{i}", wet, Blob(p.x, p.z, (0.09f + R() * 0.03f) * (0.8f + 0.4f * fade), R, 0.55f, Mathf.Atan2(dir.x, dir.z)), 0.0045f);
                }
            }
            Debug.Log($"[SnowInnLevelStyle] {ctx.Level.levelId}: bath wear, {n} wet patches");
            return n;
        }

        // Broken reflections of the shoji. Keep the inner lip distinct from the water when viewed edge-on.
        static void RimGlints(Transform parent, Vector3 center, Vector3 size, float height)
        {
            var s = new PaintedSheet();
            var rng = new System.Random(812);
            float R() => (float)rng.NextDouble();
            var warm = new Color32(255, 201, 127, 153);
            var sky = new Color32(145, 179, 194, 103);
            for (int k = 0; k < 4; k++)
            {
                Vector3 inward = Quaternion.AngleAxis(k * 90, Vector3.up) * Vector3.forward;
                float half = .5f * (k % 2 == 0 ? size.x : size.z);
                float depth = .5f * (k % 2 == 0 ? size.z : size.x);
                s.Face(new Vector3(center.x, height, center.z) - inward*depth,
                    Vector3.Cross(Vector3.up, inward), inward);
                for (float x = -half + .24f; x < half - .36f;)
                {
                    float w = Mathf.Min(half - .22f - x, .11f + .42f * R());
                    float y = .072f + .066f * R();
                    Color tint = R() < .46f ? sky : warm;
                    s.Quad(s.P(x,y), s.P(x+w,y-.012f), s.P(x+w-.04f,.215f), s.P(x+.04f,.23f),
                        new Color(tint.r,tint.g,tint.b,0), tint);
                    s.Line(x, .241f, x+w, .235f, .016f, .002f, tint);
                    s.Panel(x+.43f*w, .054f, w*.33f, .014f, .001f, sky);
                    x += w + .04f + R()*.09f;
                }
            }
            s.Save(parent, "SouthBath", true, group: "Inlay");
        }

        static Material WetMaterial(string name, Color colour, float smoothness)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A flat patch at height <paramref name="y"/> (room space) from an outline (x, z) list: one ring per
        /// entry, triangulated as a fan when <c>inner</c> is empty, as a strip between the two otherwise.</summary>
        static int Patch(Transform parent, string name, Material mat, (List<Vector2> outer, List<Vector2> inner) shape, float y)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            List<Vector2> o = shape.outer, i = shape.inner;
            if (i == null || i.Count == 0)
            {
                Vector2 c = o.Aggregate(Vector2.zero, (a, b) => a + b) / o.Count;
                verts.Add(new Vector3(c.x, y, c.y));
                foreach (Vector2 p in o) verts.Add(new Vector3(p.x, y, p.y));
                for (int k = 0; k < o.Count; k++) tris.AddRange(new[] { 0, 1 + (k + 1) % o.Count, 1 + k });
            }
            else
            {
                foreach (Vector2 p in o) verts.Add(new Vector3(p.x, y, p.y));
                foreach (Vector2 p in i) verts.Add(new Vector3(p.x, y, p.y));
                int m = o.Count;
                for (int k = 0; k < m; k++)
                {
                    int a = k, b = (k + 1) % m, c = m + k, d = m + (k + 1) % m;
                    tris.AddRange(new[] { a, d, b, a, c, d });
                }
            }
            // face up whatever the winding
            var mesh = new Mesh { name = "Dress_" + name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            if (mesh.normals.Length > 0 && mesh.normals[0].y < 0f)
            {
                for (int k = 0; k < tris.Count; k += 3) (tris[k + 1], tris[k + 2]) = (tris[k + 2], tris[k + 1]);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return 1;
        }

        /// <summary>A rectangle's ring: inner edge <paramref name="inset"/> inside the rectangle, outer edge
        /// <paramref name="grow"/> outside it (jittered when <paramref name="rnd"/> is given), clamped to the room.</summary>
        static (List<Vector2>, List<Vector2>) RectRing(float cx, float cz, float ex, float ez, float inset, float grow,
            System.Func<float> rnd, float clampX = 1e6f, float clampZ = 1e6f)
        {
            var outer = new List<Vector2>();
            var inner = new List<Vector2>();
            const int perSide = 10;
            // per-point growth, smoothed twice with its neighbours so the wet edge wanders instead of spiking
            var jit = new float[4 * perSide];
            for (int j = 0; j < jit.Length; j++) jit[j] = rnd == null ? 1f : 0.7f + 0.6f * rnd();
            for (int pass = 0; pass < 2; pass++)
            {
                var sm = new float[jit.Length];
                for (int j = 0; j < jit.Length; j++)
                    sm[j] = (jit[(j + jit.Length - 1) % jit.Length] + 2f * jit[j] + jit[(j + 1) % jit.Length]) * 0.25f;
                jit = sm;
            }
            for (int s = 0; s < 4; s++)
                for (int k = 0; k < perSide; k++)
                {
                    float t = (float)k / perSide;
                    Vector2 a, b, n;
                    switch (s)
                    {
                        case 0: a = new Vector2(-ex, -ez); b = new Vector2(ex, -ez); n = Vector2.down; break;
                        case 1: a = new Vector2(ex, -ez); b = new Vector2(ex, ez); n = Vector2.right; break;
                        case 2: a = new Vector2(ex, ez); b = new Vector2(-ex, ez); n = Vector2.up; break;
                        default: a = new Vector2(-ex, ez); b = new Vector2(-ex, -ez); n = Vector2.left; break;
                    }
                    Vector2 p = Vector2.Lerp(a, b, t);
                    // at a corner the point goes out (or in) along the diagonal
                    Vector2 dir = t < 0.001f ? new Vector2(Mathf.Sign(p.x), Mathf.Sign(p.y)) * 0.7071f : n;
                    float g = grow * jit[s * perSide + k];
                    Vector2 edge = new Vector2(p.x + cx, p.y + cz);
                    Vector2 q = edge + dir * g, inn = edge - dir * inset;
                    q = new Vector2(Mathf.Clamp(q.x, -clampX, clampX), Mathf.Clamp(q.y, -clampZ, clampZ));
                    outer.Add(grow > 0f ? q : edge);
                    inner.Add(grow > 0f ? edge : inn);
                }
            return (outer, inner);
        }

        /// <summary>An irregular round patch (a puddle or a print), optionally squashed along <paramref name="angle"/>.</summary>
        static (List<Vector2>, List<Vector2>) Blob(float cx, float cz, float r, System.Func<float> rnd, float squash = 1f, float angle = 0f)
        {
            var pts = new List<Vector2>();
            const int n = 14;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            for (int k = 0; k < n; k++)
            {
                float a = 2f * Mathf.PI * k / n;
                float rr = r * (0.75f + 0.45f * rnd());
                float u = Mathf.Cos(a) * rr * squash, v = Mathf.Sin(a) * rr;
                pts.Add(new Vector2(cx + u * c + v * s, cz - u * s + v * c));
            }
            return (pts, null);
        }
    }
}
