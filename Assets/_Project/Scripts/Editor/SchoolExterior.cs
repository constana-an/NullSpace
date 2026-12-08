using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 4 outdoor / far-field polish (2026-11-19), laid over the compiled school at generation time so no compiled
    /// room or the exterior goes stale (as <see cref="SchoolBoards"/>): weathering on the facades, the open ground, the
    /// unlit tree crowns and the sky (SHD_School_Compiled _FacadeWeather / _GroundWeather / _SkyLayers); the trees' and
    /// the perimeter wall's shade on the unlit playground (a mask for SHD_School_Compiled); goal nets (SHD_School_Net,
    /// <see cref="SchoolGoalNet"/>); the old football (<see cref="SchoolFootball"/>); the flag pole's halyard and hooks
    /// (<see cref="SchoolFlagRope"/>); floor numbers in the side-gravity shaft; the lobby's high-window sun
    /// (<see cref="SchoolLobbySun"/>). Presentation only: nothing here has a collider (checked).
    /// Positions follow the exterior compiler (Tools/Blender/school/compile_school_exterior.py: playground(),
    /// courtyard()) and the level JSON (the yard's Yard_* blocks).
    /// </summary>
    public static class SchoolExterior
    {
        public const string RootName = "SchoolExteriorProps";
        public const float GroundY = -0.15f;                                   // = compile_school_exterior.GROUND_Y
        /// <summary>= playground(): pitch centre (x, Unity z) and the goal lines' half-length.</summary>
        public static readonly Vector2 PitchCentre = new Vector2(19f, -22.5f);
        public const float PitchHalfLength = 17.5f;
        /// <summary>= courtyard(): flag pole foot (x, z), the platform top and the pole height.</summary>
        public static readonly Vector2 FlagPole = new Vector2(19f, 13.75f);
        public const float FlagFoot = GroundY + 0.36f, FlagHeight = 8f;
        /// <summary>The football's spot: beside the walk from the porch doorway to the centre circle.</summary>
        public static readonly Vector3 BallSpot = new Vector3(30.2f, GroundY, -14.6f);
        public const float BallRadius = 0.11f;

        public const string MaterialPrefix = SchoolLevelStyle.MaterialPrefix + "Ext_";

        /// <summary>Set (any value) to generate without this layer (before / after captures).</summary>
        public const string DisableEnv = "NULLSPACE_SCHOOL_EXTERIOR_OFF";

        public static string Dress(LevelBuildContext ctx, bool exteriorShown)
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(DisableEnv))) return "exterior polish off (" + DisableEnv + ")";
            var notes = new List<string>();
            var root = new GameObject(RootName);
            Vector3 sun = ctx.Level.sun != null && ctx.Level.sun.direction.sqrMagnitude > 1e-6f ? ctx.Level.sun.direction.normalized
                : new Vector3(0.5f, -1f, 0.5f).normalized;
            notes.Add(Weather(exteriorShown));
            RoomLayout yard = ctx.Level.rooms.FirstOrDefault(r => r.IsExterior);
            if (exteriorShown && yard != null)
            {
                notes.Add(GroundShade(root.transform, yard, sun));
                notes.Add(Nets(root.transform, sun));
                notes.Add(Ball(root.transform, yard));
                notes.Add(GoalSun(root.transform, ctx, yard, sun));
            }
            if (exteriorShown) notes.Add(FlagRope(root.transform));
            if (exteriorShown) notes.Add(DoorBacks(root.transform, ctx));
            notes.Add(ShaftNumbers(root.transform, ctx));
            notes.Add(LobbySun(root.transform, ctx, sun));
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                throw new InvalidOperationException($"[SchoolExterior] {c.name} has a collider: exterior props are presentation only");
            return string.Join("; ", notes.Where(n => !string.IsNullOrEmpty(n)));
        }

        // ---------------------------------------------------------------- weathering (shader parameters)

        public const float FacadeWeather = 0.85f;

        static string Weather(bool exteriorShown)
        {
            int rooms = 0;
            var done = new HashSet<Material>();
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Material m = r.sharedMaterial;
                if (m == null || m.shader == null || m.shader.name != SchoolLevelStyle.ShellShader || !done.Add(m)) continue;
                m.SetFloat("_FacadeWeather", FacadeWeather);
                m.SetFloat("_GroundY", GroundY);
                if (r.name == SchoolLevelStyle.ExteriorRootName)
                {
                    m.SetFloat("_GroundWeather", 1f);
                    m.SetFloat("_SkyLayers", 1f);
                }
                else rooms++;
                EditorUtility.SetDirty(m);
            }
            return $"weathering on {rooms} room materials{(exteriorShown ? " + exterior" : "")}";
        }

        // ---------------------------------------------------------------- shade on the unlit playground

        /// <summary>Crown centre height and radius of a playground tree (tree_into: trunk 2.6-3.6 m, crown r 1.5-2.1).</summary>
        public const float CrownHeight = 4.3f, CrownRadius = 2.3f;
        /// <summary>World rect (x, z min; x, z size) of the shade mask: the playground and a margin.</summary>
        public static readonly Vector4 ShadeRect = new Vector4(-48f, -44f, 126f, 40f);
        public const int ShadePixelsPerMetre = 8;
        public const string ShadeMaskPath = "Assets/_Project/Art/Materials/" + MaterialPrefix + "ShadeMask.asset";

        /// <summary>
        /// The track, the pitch, the ball court and the ground outside the baked patch are drawn unlit by the exterior
        /// compiler: no shadow ever fell on them, while the baked paving next to them carries the trees' shadows (cut off
        /// in a straight line where the bake ends). This draws the trees' and the perimeter wall's shade (level sun) into
        /// a soft mask the exterior shader applies to unlit ground only (SHD_School_Compiled _ShadeMask), so the two
        /// meet. Returns the mask (1 = lit, 0 = full shade).
        /// </summary>
        public static Texture2D ShadeMask(RoomLayout yard, Vector3 sun)
        {
            int w = Mathf.RoundToInt(ShadeRect.z * ShadePixelsPerMetre), h = Mathf.RoundToInt(ShadeRect.w * ShadePixelsPerMetre);
            var shade = new float[w * h];
            Vector3 horiz = new Vector3(sun.x, 0f, sun.z);
            float run = horiz.magnitude / Mathf.Max(0.05f, -sun.y);
            Vector2 along = horiz.sqrMagnitude > 1e-6f ? new Vector2(horiz.x, horiz.z).normalized : Vector2.up;
            Vector2 across = new Vector2(-along.y, along.x);
            float stretch = Mathf.Sqrt(1f + run * run);
            var trees = new List<Vector2>();
            foreach (FixtureLayout f in yard.fixtures ?? new List<FixtureLayout>())
                if (f.id != null && f.id.StartsWith("Yard_Tree_", StringComparison.Ordinal))
                    trees.Add(new Vector2(yard.position.x + f.center.x, yard.position.z + f.center.z));
            Vector3 lo = yard.position - new Vector3(yard.size.x * 0.5f, 0f, yard.size.z * 0.5f);
            Vector3 hi = yard.position + new Vector3(yard.size.x * 0.5f, 0f, yard.size.z * 0.5f);
            float wallDepth = 2.2f * run;
            float Noise(float x, float y)
            {
                float s = Mathf.PerlinNoise(x * 2.4f + 11.3f, y * 2.4f + 3.7f) * 0.6f + Mathf.PerlinNoise(x * 5.3f + 1.1f, y * 5.3f + 8.9f) * 0.4f;
                return s;
            }
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                var p = new Vector2(ShadeRect.x + (i + 0.5f) / ShadePixelsPerMetre, ShadeRect.y + (j + 0.5f) / ShadePixelsPerMetre);
                float a = 0f;
                foreach (Vector2 t in trees)
                {
                    float jitter = 0.85f + 0.3f * Mathf.Abs(Mathf.Sin(t.x * 12.9898f + t.y * 78.233f));
                    Vector2 c = t + along * (CrownHeight * run);
                    Vector2 d = p - c;
                    float u = Vector2.Dot(d, along) / (CrownRadius * jitter * stretch), v = Vector2.Dot(d, across) / (CrownRadius * jitter);
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float edge = 0.86f + 0.1f * Mathf.Sin(ang * 5f + t.x) + 0.05f * Mathf.Sin(ang * 9f + t.y);
                    float crown = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - 0.3f, edge, r));
                    crown *= Mathf.Clamp01(0.62f + Noise(p.x, p.y) * 0.6f);
                    // trunk: a narrow streak from the foot toward the crown's shade
                    Vector2 e = p - t;
                    float s = Vector2.Dot(e, along), q = Mathf.Abs(Vector2.Dot(e, across));
                    float trunkLen = (CrownHeight - CrownRadius * 0.55f) * run;
                    float trunk = s > 0f && s < trunkLen ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.2f, q)) : 0f;
                    a = Mathf.Max(a, Mathf.Max(crown * 0.9f, trunk * 0.75f));
                }
                // perimeter wall (2.2 m): its shade on the playground side of the south and west runs
                float wz = p.y - (lo.z + 0.3f), wx = p.x - (lo.x + 0.3f);
                if (sun.z > 0f && wz >= 0f && p.x > lo.x && p.x < hi.x) a = Mathf.Max(a, 0.85f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(wallDepth * 0.6f, wallDepth, wz * horiz.magnitude / Mathf.Max(1e-3f, sun.z)))));
                if (sun.x > 0f && wx >= 0f && p.y > lo.z && p.y < hi.z) a = Mathf.Max(a, 0.85f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(wallDepth * 0.6f, wallDepth, wx * horiz.magnitude / Mathf.Max(1e-3f, sun.x)))));
                shade[j * w + i] = 1f - a;
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ShadeMaskPath);
            if (tex == null || tex.width != w || tex.height != h || tex.format != TextureFormat.R8)
            {
                if (tex != null) AssetDatabase.DeleteAsset(ShadeMaskPath);
                tex = new Texture2D(w, h, TextureFormat.R8, true, true) { name = "SchoolShadeMask" };
                AssetDatabase.CreateAsset(tex, ShadeMaskPath);
            }
            var px = new Color[w * h];
            for (int k = 0; k < px.Length; k++) px[k] = new Color(shade[k], shade[k], shade[k], 1f);
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.Apply(true, false);
            EditorUtility.SetDirty(tex);
            return tex;
        }

        static string GroundShade(Transform root, RoomLayout yard, Vector3 sun)
        {
            MeshRenderer ext = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(r => r.name == SchoolLevelStyle.ExteriorRootName);
            if (ext == null || ext.sharedMaterial == null) return null;
            Texture2D mask = ShadeMask(yard, sun);
            ext.sharedMaterial.SetTexture("_ShadeMask", mask);
            ext.sharedMaterial.SetVector("_ShadeRect", ShadeRect);
            EditorUtility.SetDirty(ext.sharedMaterial);
            return $"yard shade mask {mask.width}x{mask.height}";
        }

        // ---------------------------------------------------------------- goal nets

        public const float GoalWidth = 3f, GoalHeight = 2f, NetDepthBottom = 1.25f, NetDepthTop = 0.75f;

        static string Nets(Transform root, Vector3 sun)
        {
            int n = 0;
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 outward = new Vector3(s, 0f, 0f);
                Vector3 mouth = new Vector3(PitchCentre.x + s * (PitchHalfLength + 0.06f), GroundY, PitchCentre.y);
                var go = new GameObject($"SchoolGoalNet_{(s < 0 ? "W" : "E")}");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = NetMesh(mouth, outward);
                var r = go.AddComponent<MeshRenderer>();
                Material m = Mat("Net", "NullSpace/SHD_School_Net");
                m.SetVector("_SunDir", -sun);
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.AddComponent<SchoolGoalNet>().Configure(mouth, outward, GoalWidth, GoalHeight, NetDepthBottom, NetDepthTop, r);
                n++;
            }
            return $"{n} goal nets";
        }

        /// <summary>Back, two sides and top of a goal net, sagging a little; COLOR.a = how free each vertex is.</summary>
        public static Mesh NetMesh(Vector3 mouth, Vector3 outward)
        {
            Vector3 side = Vector3.Cross(Vector3.up, outward);           // along the goal line
            float hw = GoalWidth * 0.5f;
            Vector3 P(float d, float s, float h) => mouth + outward * d + side * s + Vector3.up * h;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();

            // corners: c(u, v) bilinear patch; sag = displacement along `sagDir` (m) at the patch middle
            void Patch(Vector3 c00, Vector3 c10, Vector3 c01, Vector3 c11, Vector3 normal, Vector3 sagDir, float sag, int nu, int nv)
            {
                int start = verts.Count;
                float lu = Vector3.Distance(c00, c10), lv = Vector3.Distance(c00, c01);
                for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv;
                    Vector3 p = Vector3.Lerp(Vector3.Lerp(c00, c10, u), Vector3.Lerp(c01, c11, u), v);
                    float free = Mathf.Max(0f, Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v));   // sin(pi) is a hair below 0: Pow would give NaN
                    verts.Add(p + sagDir * (sag * free));
                    norms.Add(normal);
                    uvs.Add(new Vector2(u * lu, v * lv));
                    cols.Add(new Color(1f, 1f, 1f, Mathf.Pow(free, 0.7f)));
                }
                for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = start + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            }

            float db = NetDepthBottom, dt = NetDepthTop, h = GoalHeight;
            Vector3 backN = (outward * h + Vector3.up * (db - dt)).normalized;
            // back panel: bulges outward and sags
            Patch(P(db, -hw, 0.02f), P(db, hw, 0.02f), P(dt, -hw, h), P(dt, hw, h), backN, (outward * 0.6f + Vector3.down * 0.4f).normalized, 0.16f, 16, 10);
            // top: from the crossbar to the back's top edge, sagging
            Patch(P(0.02f, -hw, h), P(0.02f, hw, h), P(dt, -hw, h), P(dt, hw, h), Vector3.up, Vector3.down, 0.12f, 16, 4);
            // sides: trapezoids, a little slack outward
            foreach (int s in new[] { -1, 1 })
                Patch(P(0.02f, s * hw, 0.02f), P(db, s * hw, 0.02f), P(0.02f, s * hw, h), P(dt, s * hw, h), side * s, side * s, 0.08f, 6, 10);

            var mesh = new Mesh { name = "SchoolGoalNet" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one * 0.8f);   // room for sway / bulge
            return mesh;
        }

        // ---------------------------------------------------------------- football

        static string Ball(Transform root, RoomLayout yard)
        {
            var go = new GameObject(SchoolFootball.ObjectName);
            go.transform.SetParent(root, false);
            go.transform.position = BallSpot + Vector3.up * (BallRadius + 0.003f);
            var visual = new GameObject("Ball");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localRotation = Quaternion.Euler(23f, 41f, 7f);
            visual.AddComponent<MeshFilter>().sharedMesh = BallMesh(BallRadius);
            var r = visual.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat("Prop", "NullSpace/SHD_School_Prop");
            r.shadowCastingMode = ShadowCastingMode.Off;
            // the yard's interior (inside the perimeter wall blocks and the front railing)
            Vector3 lo = yard.position - new Vector3(yard.size.x * 0.5f - 0.3f, 0f, yard.size.z * 0.5f - 0.3f);
            Vector3 hi = yard.position + new Vector3(yard.size.x * 0.5f - 0.3f, 6f, yard.size.z * 0.5f - 0.62f);
            lo.y = GroundY;
            go.AddComponent<SchoolFootball>().Configure(BallRadius, lo, hi, visual.transform);
            return "football";
        }

        /// <summary>An old leather ball: an icosphere, dark pentagons round the 12 icosahedron corners, scuffed white.</summary>
        public static Mesh BallMesh(float radius)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var ico = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            }.Select(v => v.normalized).ToList();
            var faces = new List<int[]>
            {
                new[] {0, 11, 5}, new[] {0, 5, 1}, new[] {0, 1, 7}, new[] {0, 7, 10}, new[] {0, 10, 11},
                new[] {1, 5, 9}, new[] {5, 11, 4}, new[] {11, 10, 2}, new[] {10, 7, 6}, new[] {7, 1, 8},
                new[] {3, 9, 4}, new[] {3, 4, 2}, new[] {3, 2, 6}, new[] {3, 6, 8}, new[] {3, 8, 9},
                new[] {4, 9, 5}, new[] {2, 4, 11}, new[] {6, 2, 10}, new[] {8, 6, 7}, new[] {9, 8, 1},
            };
            List<Vector3> pts = new List<Vector3>(ico);
            for (int level = 0; level < 3; level++)
            {
                var next = new List<int[]>();
                var cache = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int m)) return m;
                    pts.Add(((pts[a] + pts[b]) * 0.5f).normalized);
                    return cache[key] = pts.Count - 1;
                }
                foreach (int[] f in faces)
                {
                    int ab = Mid(f[0], f[1]), bc = Mid(f[1], f[2]), ca = Mid(f[2], f[0]);
                    next.Add(new[] { f[0], ab, ca }); next.Add(new[] { f[1], bc, ab }); next.Add(new[] { f[2], ca, bc }); next.Add(new[] { ab, bc, ca });
                }
                faces = next;
            }
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            var rng = new System.Random(11);
            foreach (int[] f in faces)
            {
                Vector3 c = (pts[f[0]] + pts[f[1]] + pts[f[2]]).normalized;
                bool dark = ico.Any(v => Vector3.Dot(v, c) > 0.942f);
                float scuff = 0.86f + 0.12f * (float)rng.NextDouble();
                Color col = dark ? new Color(0.13f, 0.13f, 0.14f) : new Color(0.84f * scuff, 0.81f * scuff, 0.74f * scuff);
                int i = verts.Count;
                foreach (int k in f)
                {
                    verts.Add(pts[k] * radius);
                    norms.Add(pts[k]);
                    cols.Add(col);
                }
                // outward: Cross(b - a, c - a) points to the front face
                Vector3 n = Vector3.Cross(pts[f[1]] - pts[f[0]], pts[f[2]] - pts[f[0]]);
                if (Vector3.Dot(n, c) > 0f) tris.AddRange(new[] { i, i + 1, i + 2 });
                else tris.AddRange(new[] { i, i + 2, i + 1 });
            }
            var mesh = new Mesh { name = "SchoolFootball" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- flag rope

        /// <summary>Halyard side of the pole: toward the ground-floor gallery (south), a little west.</summary>
        static readonly Vector3 RopeSide = new Vector3(-0.8f, 0f, -0.6f).normalized;
        public const float CleatHeight = 1.25f, PulleyBelowTop = 0.18f;

        static string FlagRope(Transform root)
        {
            var go = new GameObject(SchoolFlagRope.ObjectName);
            go.transform.SetParent(root, false);
            Vector3 axis = new Vector3(FlagPole.x, FlagFoot, FlagPole.y);
            float top = FlagFoot + FlagHeight - PulleyBelowTop;
            // the pole tapers from 0.075 m to 0.05 m: strands start off the pulley 0.1 m out and end at the cleat
            Vector3 side = Vector3.Cross(Vector3.up, RopeSide);
            Vector3[] tops = { axis + Vector3.up * (top - FlagFoot) + RopeSide * 0.13f + side * 0.02f, axis + Vector3.up * (top - FlagFoot) + RopeSide * 0.13f - side * 0.02f };
            Vector3[] bottoms = { axis + Vector3.up * CleatHeight + RopeSide * 0.15f + side * 0.014f, axis + Vector3.up * CleatHeight + RopeSide * 0.15f - side * 0.014f };
            Material rope = Mat("Rope", "NullSpace/SHD_School_Prop");
            rope.SetColor("_Color", new Color(0.52f, 0.50f, 0.45f));   // weathered: reads against the pale pole and facade
            var lines = new LineRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var s = new GameObject($"Strand_{i}");
                s.transform.SetParent(go.transform, false);
                LineRenderer lr = s.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.widthMultiplier = 0.014f;
                lr.numCapVertices = 0;
                lr.alignment = LineAlignment.View;
                lr.generateLightingData = true;
                lr.sharedMaterial = rope;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.startColor = lr.endColor = Color.white;
                lines[i] = lr;
            }
            Material steel = Mat("Steel", "NullSpace/SHD_School_Prop");
            steel.SetColor("_Color", new Color(0.66f, 0.68f, 0.70f));
            steel.SetFloat("_Metal", 0.8f);
            // pulley at the top, cleat low on the pole (steel, fixed)
            Fixed(go.transform, "Pulley", Box(new Vector3(0.022f, 0.07f, 0.07f)), axis + Vector3.up * (top - FlagFoot + 0.02f) + RopeSide * 0.07f, Quaternion.LookRotation(RopeSide), steel);
            Fixed(go.transform, "PulleyArm", Box(new Vector3(0.016f, 0.016f, 0.07f)), axis + Vector3.up * (top - FlagFoot + 0.02f) + RopeSide * 0.04f, Quaternion.LookRotation(RopeSide), steel);
            Fixed(go.transform, "Cleat", Box(new Vector3(0.04f, 0.2f, 0.06f)), axis + Vector3.up * CleatHeight + RopeSide * 0.1f, Quaternion.LookRotation(RopeSide), steel);
            Fixed(go.transform, "CleatHorn", Box(new Vector3(0.16f, 0.025f, 0.03f)), axis + Vector3.up * (CleatHeight + 0.02f) + RopeSide * 0.145f, Quaternion.LookRotation(RopeSide), steel);
            // snap hooks the flag was clipped to, on the front strand
            float[] at = { (1.62f - CleatHeight) / (top - FlagFoot - CleatHeight), (2.48f - CleatHeight) / (top - FlagFoot - CleatHeight) };
            var hooks = new Transform[at.Length];
            Mesh hookMesh = Box(new Vector3(0.022f, 0.07f, 0.012f));
            for (int i = 0; i < at.Length; i++)
                hooks[i] = Fixed(go.transform, $"Hook_{i}", hookMesh, Vector3.Lerp(bottoms[0], tops[0], at[i]), Quaternion.LookRotation(RopeSide), steel);
            go.AddComponent<SchoolFlagRope>().Configure(lines, tops, bottoms, hooks, at, axis);
            return "flag rope";
        }

        static Transform Fixed(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>A centred box mesh with flat normals.</summary>
        public static Mesh Box(Vector3 size)
        {
            Vector3 h = size * 0.5f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            foreach (Vector3 n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 v = Vector3.Cross(n, u);
                int i = verts.Count;
                foreach (var (a, b) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    verts.Add(Vector3.Scale(n + u * a + v * b, h));
                    norms.Add(n);
                }
                Vector3 cr = Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]);
                if (Vector3.Dot(cr, n) > 0f) tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            var mesh = new Mesh { name = "SchoolPropBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(Enumerable.Repeat(Color.white, verts.Count).ToList());
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- shaft

        public const string ShaftRoom = "Room_SHAFT";
        public const float ShaftCap = 0.42f;
        static readonly Color ShaftPaint = new Color(0.16f, 0.32f, 0.36f);
        static readonly Color ShaftSteel = new Color(0.36f, 0.38f, 0.40f);
        static readonly Color ShaftSteelWorn = new Color(0.58f, 0.60f, 0.60f);
        static readonly Color ShaftConcrete = new Color(0.74f, 0.73f, 0.70f);
        static readonly Color ShaftTread = new Color(0.40f, 0.42f, 0.44f);
        static readonly Color ShaftLamp = new Color(1.0f, 0.86f, 0.62f);
        static readonly Color ShaftSill = new Color(1.0f, 0.82f, 0.52f);

        /// <summary>Guide rails: distance of each rail from the side wall it runs along, and its clamp spacing.</summary>
        public const float ShaftRailInset = 0.16f, ShaftClampStep = 1.25f, ShaftPlateScale = 0.85f;

        /// <summary>World floor of a height (main block floors every 4 m from y = 0).</summary>
        public static int FloorOf(float y) => Mathf.Clamp(Mathf.FloorToInt(y / 4f + 0.001f) + 1, 1, 5);

        /// <summary>
        /// Room_SHAFT has side gravity (−X): its long axis (world y) is what the player walks along. Review 2026-12-08: with
        /// the floor numbers painted on the walking face and blade signs hung square to the player's up, the shaft read as
        /// an ordinary corridor turned on its side. Now two orientations are kept apart on purpose:
        /// <list type="bullet">
        /// <item>The building's up (world +Y): two steel guide rails run the shaft's whole height in the corners of the
        /// walking face (they pass right under the 3F / 4F / 5F landing sills), clamped every 1.25 m, with a heavier
        /// bracket at each storey line; the storey number ("3F") is old paint on the wall beside each landing door, upright
        /// in world space, so it lies on its side for the player; each landing reveal is lined in steel angle (the landing's
        /// terrazzo stops at the threshold) and its sill is a lit strip, so the way out reads as a lit threshold and not as
        /// one more rectangle.</item>
        /// <item>The player's up (−gravity): the walking face is bare concrete (over the compiled terrazzo), a narrow
        /// checker-plate inspection tread runs down its middle, and low caged lamps sit at its edges.</item>
        /// </list>
        /// Renderers only (no collider: the rails sit in the corners, the tread is 12 mm, below the 0.3 m step).
        /// </summary>
        static string ShaftNumbers(Transform root, LevelBuildContext ctx)
        {
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == ShaftRoom);
            if (room == null || !ctx.Rooms.TryGetValue(ShaftRoom, out Transform shaftRoot)) return null;
            var glyphAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(ShaftGlyphs);
            if (glyphAsset == null) { Debug.LogWarning($"[SchoolExterior] {ShaftGlyphs} missing: no shaft numbers"); return null; }
            ComicGlyphText.Set set = ComicGlyphText.Set.Of(glyphAsset);
            Transform sockets = shaftRoot.Find(GreyboxRoomBuilder.DoorSocketsName);
            var go = new GameObject("SchoolShaftNumbers");
            go.transform.SetParent(root, false);
            Material Prop(string name, Color c)
            {
                Material m = Mat(name, "NullSpace/SHD_School_Prop");
                m.SetColor("_Color", c);
                return m;
            }
            Material paint = Prop("ShaftPaint", ShaftPaint);
            Material steel = Prop("ShaftSteel", ShaftSteel);
            Material worn = Prop("ShaftSteelWorn", ShaftSteelWorn);
            Material concrete = Prop("ShaftConcrete", ShaftConcrete);
            Material tread = Prop("ShaftTread", ShaftTread);
            Material lamp = GreyboxLevelStyle.GetOrCreateUnlitMaterial($"{MaterialPrefix}ShaftLamp", ShaftLamp);
            Material sill = GreyboxLevelStyle.GetOrCreateUnlitMaterial($"{MaterialPrefix}ShaftSill", ShaftSill);

            Vector3 up = -room.gravity.normalized;                       // the player's up in the shaft (+X)
            if (up.sqrMagnitude < 0.5f) up = Vector3.up;
            Vector3 along = Vector3.up;                                  // the shaft's length = the building's up
            Vector3 across = Vector3.Cross(up, along).normalized;        // the walking face's width (±Z)
            float t = room.wallThickness;
            float floorUp = Vector3.Dot(room.position, up) - Vector3.Dot(Vector3.Scale(room.size, Abs(up)), Vector3.one) * 0.5f;
            float halfAcross = Vector3.Dot(Vector3.Scale(room.size, Abs(across)), Vector3.one) * 0.5f;
            float midAcross = Vector3.Dot(room.position, across);
            float y0 = room.position.y, y1 = room.position.y + room.size.y;
            Vector3 OnFloor(float y, float a, float lift) => up * (floorUp + lift) + across * (midAcross + a) + along * y;
            Quaternion flat = Quaternion.LookRotation(along, up);       // boxes: x across, y = player's up, z along the shaft

            // the walking face: bare concrete over the compiled terrazzo, a checker-plate tread down the middle
            Place(go.transform, "Floor_Concrete", Box(new Vector3(2f * halfAcross, 0.004f, room.size.y)), OnFloor((y0 + y1) * 0.5f, 0f, 0.002f), flat, concrete);
            Place(go.transform, "Tread", Box(new Vector3(0.62f, 0.012f, room.size.y - 0.3f)), OnFloor((y0 + y1) * 0.5f, 0f, 0.006f), flat, tread);
            foreach (int k in new[] { -1, 1 })
                Place(go.transform, $"Tread_Edge{k}", Box(new Vector3(0.03f, 0.016f, room.size.y - 0.3f)), OnFloor((y0 + y1) * 0.5f, 0.325f * k, 0.008f), flat, worn);
            int ribs = 0;
            for (float y = y0 + 0.4f; y < y1 - 0.3f; y += 0.3f, ribs++)
                Place(go.transform, $"Tread_Rib{ribs}", Box(new Vector3(0.56f, 0.016f, 0.025f)), OnFloor(y, 0f, 0.01f), flat, worn);

            // two guide rails in the corners of the walking face, full height, clamps + a heavier storey bracket
            int clamps = 0;
            foreach (int k in new[] { -1, 1 })
            {
                float a = k * (halfAcross - ShaftRailInset);
                Place(go.transform, $"Rail{k}_Web", Box(new Vector3(0.016f, 0.09f, room.size.y - 0.1f)), OnFloor((y0 + y1) * 0.5f, a, 0.045f), flat, worn);
                Place(go.transform, $"Rail{k}_Foot", Box(new Vector3(0.12f, 0.012f, room.size.y - 0.1f)), OnFloor((y0 + y1) * 0.5f, a, 0.006f), flat, steel);
                for (float y = y0 + 0.6f; y < y1 - 0.2f; y += ShaftClampStep)
                {
                    bool storey = Mathf.Abs(y - Mathf.Round(y / 4f) * 4f) < ShaftClampStep * 0.5f && Mathf.Round(y / 4f) >= 1f;
                    float yy = storey ? Mathf.Round(y / 4f) * 4f : y;
                    Vector3 size = storey ? new Vector3(0.30f, 0.05f, 0.22f) : new Vector3(0.18f, 0.03f, 0.07f);
                    Place(go.transform, $"Rail{k}_Clamp{clamps++}", Box(size), OnFloor(yy, a, size.y * 0.5f), flat, steel);
                    if (storey)
                        foreach (int b in new[] { -1, 1 })
                            Place(go.transform, $"Rail{k}_Bolt{clamps}_{b}", Box(new Vector3(0.03f, 0.03f, 0.03f)), OnFloor(yy + 0.07f * b, a + 0.11f, 0.065f), flat, worn);
                }
            }
            // low caged lamps at the walking face's edges (staggered), footing light only
            int lamps = 0;
            for (float y = y0 + 1.4f; y < y1 - 0.6f; y += 2.6f, lamps++)
            {
                float a = (lamps % 2 == 0 ? 1 : -1) * (halfAcross - 0.03f);
                Place(go.transform, $"Lamp{lamps}_Base", Box(new Vector3(0.05f, 0.16f, 0.22f)), OnFloor(y, a, 0.32f), flat, steel);
                Place(go.transform, $"Lamp{lamps}_Glow", Box(new Vector3(0.07f, 0.09f, 0.14f)), OnFloor(y, a - Mathf.Sign(a) * 0.03f, 0.32f), flat, lamp);
            }

            // landing doors (side-lying wall doors whose up is the player's up): steel reveal liners, a lit sill, and the
            // storey number upright in world space on the wall beside the door
            int numbered = 0, movedPlates = 0;
            foreach (DoorLayout d in room.doors)
            {
                Transform s = sockets != null ? sockets.Find(d.socketId) : null;
                if (s == null || Vector3.Dot(s.up, up) < 0.9f || Mathf.Abs(Vector3.Dot(s.forward, up)) > 0.1f) continue;
                float w = d.width, h = d.height;
                Vector3 r = s.right;
                Quaternion inReveal = Quaternion.LookRotation(s.forward, s.up);
                bool landing = d.kind == DoorKinds.Fixed;
                // sill (the side on the walking face) and head; jambs run along the door's height
                Place(go.transform, $"Reveal_{d.socketId}_Sill", Box(new Vector3(w + 0.1f, 0.018f, t + 0.02f)), s.position + s.up * 0.009f, inReveal, landing ? sill : steel);
                Place(go.transform, $"Reveal_{d.socketId}_Head", Box(new Vector3(w + 0.1f, 0.018f, t + 0.02f)), s.position + s.up * (h - 0.009f), inReveal, steel);
                foreach (int k in new[] { -1, 1 })
                    Place(go.transform, $"Reveal_{d.socketId}_Jamb{k}", Box(new Vector3(0.018f, h, t + 0.02f)), s.position + s.up * (h * 0.5f) + r * (k * (w * 0.5f + 0.041f)), inReveal, steel);
                if (!landing) continue;
                Vector3 centre = s.position + s.up * (h * 0.5f);
                string text = $"{FloorOf(centre.y)}F";
                Mesh glyph = Glyphs(set, text, ShaftCap, out _);
                // on the shaft side of the wall, below the opening in world terms (toward −Y), reading upright in world space
                Vector3 inner = s.position - s.forward * (t * 0.5f + 0.004f);
                float side = Vector3.Dot(r, Vector3.up) >= 0f ? 1f : -1f;   // r * side = world +Y
                Vector3 pos = inner + s.up * (h * 0.5f) - r * side * (w * 0.5f + 0.3f);
                Place(go.transform, $"Paint_{d.socketId}", glyph, pos, Quaternion.LookRotation(s.forward, Vector3.up), paint);
                numbered++;
                // its door plate: beside the opening toward world +Y instead of "above" along the door's up (which put
                // every plate in the corner with the shaft's ceiling, over the ceiling hatches' plates); 0.85x so plate,
                // gap and the next storey's number fit in the 1.8 m between landings
                Transform plate = s.Find(GreyboxRoomBuilder.NameplateName);
                if (plate != null)
                {
                    const float k = ShaftPlateScale;
                    bool wasAbove = plate.localPosition.y > h;   // "above" blocks hang from their bottom edge
                    float px = side * (w * 0.5f + d.frameThickness + GreyboxRoomBuilder.NameplateWidth * 0.5f * k + 0.05f);   // local x = r
                    float py = h * 0.5f - (wasAbove ? GreyboxRoomBuilder.NameplateHeight * 0.5f * k : 0f);
                    plate.localPosition = new Vector3(px, py, plate.localPosition.z);
                    plate.localScale = Vector3.one * k;
                    movedPlates++;
                }
            }
            return $"shaft: {numbered} storey numbers, {movedPlates} plates beside, {clamps} rail clamps, {lamps} low lamps, {ribs} tread ribs";
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>
        /// Seen from the playground, the shaft's south face (and a few other outer walls) showed the backs of portal
        /// doors as flat grey slabs: the compiled rooms leave a door opening that leads nowhere physically as a plain plug
        /// on the outside. Every wall door whose outside is open air (no room box there, or the yard) gets an
        /// outward-facing patch of the facade tile, drawn with the exterior's material (unlit, culled from inside, so the
        /// through-view and the room itself never see it). Rotatable rooms are skipped (the patch would not turn).
        /// </summary>
        static string DoorBacks(Transform root, LevelBuildContext ctx)
        {
            MeshRenderer ext = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(r => r.name == SchoolLevelStyle.ExteriorRootName);
            if (ext == null || ext.sharedMaterial == null) return null;
            var solids = ctx.Level.rooms.Where(r => !r.IsExterior).Select(r => new Bounds(
                r.position + Vector3.up * (r.size.y * 0.5f),
                r.size + Vector3.one * (r.wallThickness * 2f))).ToList();
            var go = new GameObject("SchoolDoorBacks");
            go.transform.SetParent(root, false);
            var names = new List<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior || (room.rotation?.allowedAxes?.Count ?? 0) > 0) continue;
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot)) continue;
                Transform sockets = roomRoot.Find(GreyboxRoomBuilder.DoorSocketsName);
                foreach (DoorLayout d in room.doors)
                {
                    if (d.wall == "Ceiling" || d.wall == "Floor") continue;
                    Transform s = sockets != null ? sockets.Find(d.socketId) : null;
                    if (s == null) continue;
                    Vector3 c = s.position + s.up * (d.height * 0.5f);
                    Vector3 probe = c + s.forward * (room.wallThickness * 0.5f + 0.6f);
                    if (solids.Any(bb => bb.Contains(probe))) continue;
                    float margin = WindowOverlap(room, s.forward, c.y - d.height * 0.5f - ShaftPatchMargin, c.y + d.height * 0.5f + ShaftPatchMargin)
                        ? 0.05f : ShaftPatchMargin;
                    Vector3 face = c + s.forward * (room.wallThickness * 0.5f);
                    Vector3 at = face + s.forward * ShaftPatchOut;
                    float pw = d.width + margin * 2f, ph = d.height + margin * 2f;
                    // best: the neighbouring wall's own material, light-map texel and tile mapping (reads as that wall);
                    // otherwise an unlit facade-tile patch on the exterior's material
                    if (MatchWall(roomRoot, face, s.forward, s.up, d.width * 0.5f + 0.05f, d.height * 0.5f + 0.05f, out WallMatch wm))
                    {
                        Fixed(go.transform, $"Patch_{d.socketId}", wm.Patch(at, s.forward, s.up, pw, ph), Vector3.zero, Quaternion.identity, wm.Material);
                        names.Add(d.socketId + "(wall)");
                    }
                    else
                    {
                        Fixed(go.transform, $"Patch_{d.socketId}", FacadePatch(at, s.forward, s.up, pw, ph), Vector3.zero, Quaternion.identity, ext.sharedMaterial);
                        names.Add(d.socketId);
                    }
                }
            }
            return $"door backs tiled over: {names.Count} [{string.Join(" ", names)}]";
        }

        /// <summary>A compiled room's outer wall next to a door: its material, a tile mapping fitted on one of its
        /// triangles (affine in the wall plane: tiles repeat, so extending it past the triangle is safe) and the light-map
        /// texel at that triangle's centre (the wall's local brightness).</summary>
        sealed class WallMatch
        {
            public Material Material;
            public Vector3 Origin, Right, Up;
            public Vector3 MapU, MapV;            // uv0 = (dot(MapU, (x, y, 1)), dot(MapV, (x, y, 1))), x / y in the plane
            public Vector2 Light, Id, Extra;
            public Color Tint;

            public Mesh Patch(Vector3 centre, Vector3 normal, Vector3 up, float width, float height)
            {
                Vector3 right = Vector3.Cross(up, normal).normalized;
                var v = new Vector3[4];
                var uv0 = new Vector2[4];
                int k = 0;
                foreach ((float x, float y) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    v[k] = centre + right * (x * width * 0.5f) + up * (y * height * 0.5f);
                    var q = new Vector3(Vector3.Dot(v[k] - Origin, Right), Vector3.Dot(v[k] - Origin, Up), 1f);
                    uv0[k] = new Vector2(Vector3.Dot(MapU, q), Vector3.Dot(MapV, q));
                    k++;
                }
                var mesh = new Mesh { name = "SchoolWallPatch" };
                mesh.vertices = v;
                mesh.triangles = Vector3.Dot(Vector3.Cross(v[1] - v[0], v[2] - v[0]), normal) > 0f ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
                mesh.normals = Enumerable.Repeat(normal.normalized, 4).ToArray();
                mesh.colors = Enumerable.Repeat(Tint, 4).ToArray();
                mesh.uv = uv0;
                mesh.uv2 = Enumerable.Repeat(Light, 4).ToArray();
                mesh.uv3 = Enumerable.Repeat(Id, 4).ToArray();
                mesh.uv4 = Enumerable.Repeat(Extra, 4).ToArray();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static bool MatchWall(Transform roomRoot, Vector3 face, Vector3 normal, Vector3 up, float halfW, float halfH, out WallMatch match)
        {
            match = null;
            Vector3 right = Vector3.Cross(up, normal).normalized;
            float bestD = 6f;
            foreach (MeshRenderer r in roomRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material m = r.sharedMaterial;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (m == null || m.shader == null || m.shader.name != SchoolLevelStyle.ShellShader || mf == null || mf.sharedMesh == null) continue;
                Mesh mesh = mf.sharedMesh;
                Vector3[] verts; int[] tris; var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>(); var uv2 = new List<Vector2>(); var uv3 = new List<Vector2>(); Color[] cols;
                try
                {
                    verts = mesh.vertices; tris = mesh.triangles; cols = mesh.colors;
                    mesh.GetUVs(0, uv0); mesh.GetUVs(1, uv1); mesh.GetUVs(2, uv2); mesh.GetUVs(3, uv3);
                }
                catch (Exception) { continue; }
                if (verts.Length == 0 || uv0.Count != verts.Length || uv1.Count != verts.Length || uv2.Count != verts.Length) continue;
                Matrix4x4 w = r.transform.localToWorldMatrix;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int ia = tris[i], ib = tris[i + 1], ic = tris[i + 2];
                    Vector3 a = w.MultiplyPoint3x4(verts[ia]), b = w.MultiplyPoint3x4(verts[ib]), c = w.MultiplyPoint3x4(verts[ic]);
                    Vector3 fn = Vector3.Cross(b - a, c - a);
                    if (fn.sqrMagnitude < 1e-6f || Vector3.Dot(fn.normalized, normal) < 0.95f) continue;
                    if (Mathf.Abs(Vector3.Dot(a - face, normal)) > 0.04f) continue;
                    if (Mathf.Abs(uv2[ia].x - 3f) > 0.5f) continue;                       // facade tile only
                    Vector3 g = (a + b + c) / 3f;
                    float gx = Vector3.Dot(g - face, right), gy = Vector3.Dot(g - face, up);
                    if (Mathf.Abs(gx) < halfW && Mathf.Abs(gy) < halfH) continue;          // the door's own plug
                    float dist = new Vector2(gx, gy).magnitude;
                    if (dist >= bestD) continue;
                    // affine tile mapping from the plane coordinates of the three corners
                    Vector3 P(Vector3 p) => new Vector3(Vector3.Dot(p - face, right), Vector3.Dot(p - face, up), 1f);
                    Matrix4x4 M = Matrix4x4.identity;
                    M.SetRow(0, P(a)); M.SetRow(1, P(b)); M.SetRow(2, P(c));
                    M.m33 = 1f;
                    if (Mathf.Abs(M.determinant) < 1e-5f) continue;
                    Matrix4x4 inv = M.inverse;
                    Vector3 mu = inv.MultiplyVector(new Vector3(uv0[ia].x, uv0[ib].x, uv0[ic].x));
                    Vector3 mv = inv.MultiplyVector(new Vector3(uv0[ia].y, uv0[ib].y, uv0[ic].y));
                    bestD = dist;
                    match = new WallMatch
                    {
                        Material = m, Origin = face, Right = right, Up = up, MapU = mu, MapV = mv,
                        Light = (uv1[ia] + uv1[ib] + uv1[ic]) / 3f, Id = uv2[ia],
                        Extra = uv3.Count == verts.Length ? (uv3[ia] + uv3[ib] + uv3[ic]) / 3f : Vector2.zero,
                        Tint = cols.Length == verts.Length ? (cols[ia] + cols[ib] + cols[ic]) / 3f : Color.white,
                    };
                }
            }
            return match != null;
        }

        public const float ShaftPatchOut = 0.02f, ShaftPatchMargin = 0.2f;   // (all door backs, not only the shaft's)
        /// <summary>Facade patch tint (sRGB, may exceed 1): matched by eye to the shaft's outside wall.</summary>
        public static readonly Color FacadeTint = new Color(1.06f, 1.05f, 1.02f, 1f);   // spalette "outer" lifted: the rooms' baked outside reads brighter than the unlit exterior

        /// <summary>A world-space quad facing <paramref name="normal"/> in the exterior's vertex layout: facade tile
        /// (texture 3, 1.2 m repeat) by world metres, unlit (mode 2).</summary>
        public static Mesh FacadePatch(Vector3 centre, Vector3 normal, Vector3 up, float width, float height)
        {
            Vector3 right = Vector3.Cross(up, normal).normalized;   // with up and normal: the quad's front faces normal
            var v = new Vector3[4];
            var uv0 = new Vector2[4];
            int k = 0;
            foreach ((float x, float y) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
            {
                v[k] = centre + right * (x * width * 0.5f) + up * (y * height * 0.5f);
                // world metres along the wall / up the wall, as the compiler (u along the wall's horizontal, v = height)
                Vector3 horiz = Mathf.Abs(Vector3.Dot(right, Vector3.up)) > 0.7f ? up : right;
                uv0[k] = new Vector2(Vector3.Dot(v[k], horiz) / 1.2f, v[k].y / 1.2f);
                k++;
            }
            var mesh = new Mesh { name = "SchoolFacadePatch" };
            mesh.vertices = v;
            mesh.triangles = Vector3.Dot(Vector3.Cross(v[1] - v[0], v[2] - v[0]), normal) > 0f ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
            mesh.normals = Enumerable.Repeat(normal.normalized, 4).ToArray();
            mesh.colors = Enumerable.Repeat(FacadeTint, 4).ToArray();
            mesh.uv = uv0;
            mesh.uv2 = new Vector2[4];
            mesh.uv3 = Enumerable.Repeat(new Vector2(3f, 2f), 4).ToArray();
            mesh.uv4 = new Vector2[4];
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Blade signs hang this far off the shaft's centre line (the lamp row); the board is 1.3 m wide.</summary>
        public const float BladeOffset = 1.05f;
        /// <summary>A shaft door's floor number is painted on the floor this far in from the door's wall (centre).</summary>
        public const float FloorNumberOut = 0.95f;

        public const string ShaftGlyphs = "Assets/_Project/Art/CompiledComic/_Glyphs/ComicGlyphs.json";

        static bool WindowOverlap(RoomLayout room, Vector3 wallNormal, float y0, float y1)
        {
            foreach (WindowLayout w in room.windows ?? new List<WindowLayout>())
            {
                Vector3 n = WallNormal(w.wall);
                if (Vector3.Dot(n, wallNormal) < 0.9f) continue;
                float a = room.position.y + w.elevation, b = a + w.height;
                if (b > y0 && a < y1) return true;
            }
            return false;
        }

        static Vector3 WallNormal(string wall)
        {
            switch (wall)
            {
                case "North": return Vector3.forward;
                case "South": return Vector3.back;
                case "East": return Vector3.right;
                case "West": return Vector3.left;
                case "Ceiling": return Vector3.up;
                default: return Vector3.down;
            }
        }

        static Mesh Glyphs(ComicGlyphText.Set set, string text, float cap, out float width)
        {
            var mesh = new Mesh { name = $"SchoolGlyphs_{text}" };
            ComicGlyphText.Build(set, text, cap, 0.06f, mesh, out width);
            mesh.SetColors(Enumerable.Repeat(Color.white, mesh.vertexCount).ToList());
            return mesh;
        }

        static void Place(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Material mat) =>
            Fixed(parent, name, mesh, pos, rot, mat);

        // ---------------------------------------------------------------- lobby high-window sun

        public const string LobbyRoom = "Room_LOBBY";
        /// <summary>Blinds cover the windows from this height up (the porch roof is 3.5 m: above it the south windows see the sky).</summary>
        public const float BlindFrom = 3.7f;

        /// <summary>
        /// The lobby: blinds over the high parts of its south windows and over the north clerestory, nearly shut while
        /// Sensor_LOBBY is dark. When it lights the slats open and the sun slants through the south-west window's high
        /// part (the level sun: toward +x +z, down): slanted shafts from the window to the floor and a warm pool where
        /// they land, cut off at the east wall. <see cref="SchoolLobbySun"/> drives it.
        /// </summary>
        static string LobbySun(Transform root, LevelBuildContext ctx, Vector3 sun)
        {
            RoomLayout room = ctx.Level.rooms.FirstOrDefault(r => r.roomId == LobbyRoom);
            if (room == null) return null;
            var go = new GameObject(SchoolLobbySun.ObjectName);
            go.transform.SetParent(root, false);
            Material slatMat = Mat("Blind", "NullSpace/SHD_School_Prop");
            slatMat.SetColor("_Color", new Color(0.80f, 0.79f, 0.74f));
            slatMat.SetFloat("_Lift", 0.8f);
            Mesh slat = null;
            var slats = new List<Transform>();
            var lights = new List<Renderer>();
            Vector3 lo = room.position - new Vector3(room.size.x * 0.5f, 0f, room.size.z * 0.5f);
            Vector3 hi = room.position + new Vector3(room.size.x * 0.5f, room.size.y, room.size.z * 0.5f);
            float t = room.wallThickness * 0.5f;
            Material shaftMat = Mat("SunShaft", "NullSpace/SHD_School_SunShaft");
            int windows = 0;
            foreach (WindowLayout w in room.windows ?? new List<WindowLayout>())
            {
                Vector3 n = WallNormal(w.wall);
                float y0 = room.position.y + w.elevation, y1 = y0 + w.height;
                bool south = w.wall == "South";
                bool high = w.wall == "North" && w.elevation > 3f;
                if (!south && !high) continue;
                float b0 = Mathf.Max(y0, BlindFrom);
                if (y1 - b0 < 0.5f) continue;
                // window centre along the wall (offset: North / South along +X)
                float cx = room.position.x + w.offset;
                float z = (n.z > 0f ? hi.z - t : lo.z + t) - n.z * 0.07f;          // just inside the glass
                slat ??= Box(new Vector3(1f, 0.006f, 0.1f));   // 0.1 deep at 0.085 pitch: closed, the slats overlap (no light between)
                var blind = new GameObject($"Blind_{w.wall}_{w.offset:0.#}");
                blind.transform.SetParent(go.transform, false);
                Place(blind.transform, "HeadRail", Box(new Vector3(w.width + 0.06f, 0.05f, 0.06f)), new Vector3(cx, y1 - 0.025f, z), Quaternion.identity, slatMat);
                int count = Mathf.FloorToInt((y1 - 0.06f - b0) / 0.085f);
                for (int i = 0; i < count; i++)
                {
                    float y = y1 - 0.1f - i * 0.085f;
                    Transform pivot = new GameObject($"Slat_{i:00}").transform;
                    pivot.SetParent(blind.transform, false);
                    pivot.position = new Vector3(cx, y, z);
                    Transform s = Fixed(pivot, "Slat", slat, pivot.position, Quaternion.identity, slatMat);
                    s.localScale = new Vector3(w.width, 1f, 1f);
                    slats.Add(pivot);
                }
                windows++;
                if (!south) continue;
                // sun through this window's high part: shafts + floor pool (only where the pool stays inside the room)
                Vector3 L = sun.normalized;
                Vector3 Floor(Vector3 p) => p + L * (p.y / -L.y);
                float xa = cx - w.width * 0.5f, xb = cx + w.width * 0.5f;
                float zIn = lo.z + t;
                float xMax = hi.x - t - 0.05f;
                // past the east wall the light lands on that wall instead of the floor
                Vector3 Land(Vector3 p)
                {
                    Vector3 f = Floor(p);
                    return f.x <= xMax || L.x <= 1e-4f ? f : p + L * ((xMax - p.x) / L.x);
                }
                if (Floor(new Vector3(xa, b0, zIn)).x > xMax) continue;
                var verts = new List<Vector3>();
                var uvs = new List<Vector2>();
                var cols = new List<Color>();
                var norms = new List<Vector3>();
                var tris = new List<int>();
                void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float aNear, float aFar)
                {
                    int i = verts.Count;
                    verts.AddRange(new[] { a, b, c, d });
                    uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                    cols.AddRange(new[] { new Color(1, 1, 1, aNear), new Color(1, 1, 1, aNear), new Color(1, 1, 1, aFar), new Color(1, 1, 1, aFar) });
                    Vector3 nn = Vector3.Cross(b - a, d - a).normalized;
                    norms.AddRange(new[] { nn, nn, nn, nn });
                    tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
                for (int k = 0; k < 7; k++)
                {
                    float y = Mathf.Lerp(b0 + 0.1f, y1 - 0.1f, k / 6f);
                    Vector3 a = new Vector3(xa, y, zIn), b = new Vector3(xb, y, zIn);
                    Quad(a, b, Land(b) + Vector3.up * 0.02f, Land(a) + Vector3.up * 0.02f, 0.42f, 0.14f);
                }
                // floor pool: the high part's footprint, cut at the east wall
                Vector3 Clip(Vector3 f) => new Vector3(Mathf.Min(f.x, xMax), f.y, f.z);
                Vector3 p0 = Clip(Floor(new Vector3(xa, b0, zIn))), p1 = Clip(Floor(new Vector3(xb, b0, zIn)));
                Vector3 p2 = Clip(Floor(new Vector3(xb, y1, zIn))), p3 = Clip(Floor(new Vector3(xa, y1, zIn)));
                Vector3 lift = Vector3.up * (room.position.y + 0.012f);
                Quad(p0 + lift, p1 + lift, p2 + lift, p3 + lift, 2.4f, 2.4f);
                var mesh = new Mesh { name = "SchoolLobbySun" };
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(cols);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                var lgo = new GameObject($"Sun_{w.offset:0.#}");
                lgo.transform.SetParent(go.transform, false);
                lgo.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = lgo.AddComponent<MeshRenderer>();
                r.sharedMaterial = shaftMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                lights.Add(r);
            }
            go.AddComponent<SchoolLobbySun>().Configure(slats.ToArray(), lights.ToArray(), new Renderer[0]);
            return $"lobby: {windows} blinds ({slats.Count} slats), {lights.Count} sun shafts";
        }

        public const string GoalSunName = "SchoolGoalSun";
        public const float GoalSunHeight = 22f, GoalSunRadius = 1.5f;

        /// <summary>
        /// Playtest 2026-12-07: "out of the building the pitch's centre circle did not read as the destination; I set off
        /// the wrong way". The level goal (the centre circle) gets the chapter's own sign, the sun brought all the way down:
        /// a column of afternoon light slanting in along the level sun onto the circle (crossed slabs, fading upward) and
        /// a warm pool on the turf. Static, additive (SHD_School_SunShaft), no collider.
        /// </summary>
        static string GoalSun(Transform root, LevelBuildContext ctx, RoomLayout yard, Vector3 sun)
        {
            GoalLayout goal = ctx.Level.goal;
            if (goal == null || goal.roomId != yard.roomId) return null;
            Vector3 foot = yard.position + new Vector3(goal.center.x, 0.015f, goal.center.z);
            Vector3 L = sun.normalized;
            if (L.y > -0.2f) L = new Vector3(L.x, -0.2f, L.z).normalized;
            Vector3 up = -L / -L.y;                                   // one metre of height back up the sun ray
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float aNear, float aFar)
            {
                int i = verts.Count;
                verts.AddRange(new[] { a, b, c, d });
                uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                cols.AddRange(new[] { new Color(1, 1, 1, aNear), new Color(1, 1, 1, aNear), new Color(1, 1, 1, aFar), new Color(1, 1, 1, aFar) });
                Vector3 nn = Vector3.Cross(b - a, d - a).normalized;
                norms.AddRange(new[] { nn, nn, nn, nn });
                tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            // six slabs through the column's axis (every 30°), ground (bright) to GoalSunHeight (gone)
            for (int k = 0; k < 6; k++)
            {
                float ang = k * Mathf.PI / 6f;
                Vector3 across = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * GoalSunRadius;
                Vector3 top = up * GoalSunHeight;
                Quad(-across, across, across + top, -across + top, 0.55f, 0f);
            }
            // the pool on the turf
            float r = GoalSunRadius * 1.35f;
            Quad(new Vector3(-r, 0f, -r), new Vector3(r, 0f, -r), new Vector3(r, 0f, r), new Vector3(-r, 0f, r), 1.6f, 1.6f);
            var mesh = new Mesh { name = GoalSunName };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(GoalSunName);
            go.transform.SetParent(root, false);
            go.transform.position = foot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Material mat = Mat("GoalSun", "NullSpace/SHD_School_SunShaft");
            mat.SetFloat("_Intensity", 1.25f);
            mat.SetFloat("_Edge", 0.45f);
            mat.SetFloat("_Dust", 0.45f);
            EditorUtility.SetDirty(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return "goal sun column";
        }

        static Material Mat(string name, string shader) => GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}{name}", shader);
    }
}
