using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Playtests
{
    /// <summary>
    /// C7_Sanctuary_Sides_Plan G (user 2026-12-20): in the sideways nave the player's feet stick to the stone. Gravity points
    /// into the surface underfoot, so one walks from the floor up the curved wall, over the ceiling upside down, down the old
    /// floor and back to the floor. The cross-section (world x/y, the nave runs along z) is half an ellipse joined to a flat
    /// floor, a flat ceiling and the old floor; two coves round off the old floor's corners.
    /// Attached only while standing on those stones: the paving, stairs and gallery of the main route keep ordinary gravity.
    /// </summary>
    public sealed class SanctuaryVaultWalk : MonoBehaviour
    {
        const float Cx = -76f, Cy = 14.7f, A = 17.4f, B = 7.6f;   // vault ellipse (fits the stones within .15 m)
        const float FloorY = 7.12f, CeilingY = 22.27f, WallX = SanctuarySides.OldFloorX, CoveR = 2.2f;
        const float NorthZ = -39f, SouthZ = -18.8f;
        /// <summary>The guide line runs at this z; it ends where it meets the medallion's ring (radius 2.6 round its centre).</summary>
        public const float GuideZ = -26.7f;
        static readonly float GuideEndY = SanctuarySides.MedallionCentre.y
            + Mathf.Sqrt(2.6f * 2.6f - (GuideZ - SanctuarySides.MedallionCentre.z) * (GuideZ - SanctuarySides.MedallionCentre.z));
        /// <summary>Slopes up to this stay under ordinary gravity (the main route crosses the vault's foot at 8°).</summary>
        const float FlatAngle = 10f, FullAngle = 40f;
        const float SurfaceTurnSpeed = 170f, ReleaseTurnSpeed = 300f;

        static readonly HashSet<string> Stones = new HashSet<string>
            { "SM_PS_Sideways_Nave_Vault_Stone_Rings", "SM_PS_Nave_Original_Floor_And_Clerestory" };

        PlayerMotor m_Player;
        PlayerGravity m_Gravity;
        Vector3 m_LastFeet;
        Material m_Stone, m_Brass, m_Dark, m_Iron, m_VaultStone;
        Mesh m_LinkMesh, m_BarMesh;

        /// <summary>R2 models found (guide-line link, skylight grille bar); without them the greybox cubes stay.</summary>
        public int ArtPieces { get; private set; }

        /// <summary>The feet hold on to the vault (gravity follows the surface).</summary>
        public bool Attached { get; private set; }

        public static SanctuaryVaultWalk Install(Transform parent, PlayerMotor player, Material stone, Material brass, Material dark, Material iron = null)
        {
            var go = new GameObject("G vault walk");
            go.transform.SetParent(parent, false);
            var walk = go.AddComponent<SanctuaryVaultWalk>();
            walk.m_Player = player;
            walk.m_Gravity = player.GetComponent<PlayerGravity>();
            walk.m_LastFeet = player.FeetPosition;
            (walk.m_Stone, walk.m_Brass, walk.m_Dark, walk.m_Iron) = (stone, brass, dark, iron ? iron : dark);
            walk.m_LinkMesh = walk.ArtMesh("SM_PS_Side_GuideLink");
            walk.m_BarMesh = walk.ArtMesh("SM_PS_Side_GrilleBar");
            walk.Build();
            return walk;
        }

        // ------------------------------------------------------------------ the surface
        /// <summary>Point and inward normal on the vault ellipse; s 0 (foot) → .5 (west wall) → 1 (ceiling).</summary>
        public static void OnVault(float s, float z, out Vector3 point, out Vector3 normal)
        {
            float t = Mathf.Lerp(-90f, -270f, s) * Mathf.Deg2Rad, c = Mathf.Cos(t), n = Mathf.Sin(t);
            point = new Vector3(Cx + A * c, Cy + B * n, z);
            normal = -new Vector3(c / A, n / B, 0f).normalized;
        }

        /// <summary>Inward normal of the nearest surface and the distance to it (negative: outside).</summary>
        public static Vector3 Surface(Vector3 p, out float distance)
        {
            if (p.x < Cx)
            {
                // Nearest point on the ellipse by a few Newton steps on the parameter, from the scaled direction.
                float px = p.x - Cx, py = p.y - Cy, t = Mathf.Atan2(py / B, px / A);
                for (int i = 0; i < 6; i++)
                {
                    float c = Mathf.Cos(t), s = Mathf.Sin(t);
                    float f = (A * A - B * B) * c * s - px * A * s + py * B * c;
                    float d = (A * A - B * B) * (c * c - s * s) - px * A * c - py * B * s;
                    if (Mathf.Abs(d) < 1e-4f) break;
                    t -= Mathf.Clamp(f / d, -.3f, .3f);
                }
                var on = new Vector2(A * Mathf.Cos(t), B * Mathf.Sin(t));
                var n = -new Vector2(Mathf.Cos(t) / A, Mathf.Sin(t) / B).normalized;
                distance = Vector2.Dot(new Vector2(px, py) - on, n);
                return n;
            }
            float cx = WallX - CoveR;
            foreach (float cy in new[] { FloorY + CoveR, CeilingY - CoveR })
                if (p.x > cx && (cy < Cy ? p.y < cy : p.y > cy))
                {
                    var to = new Vector2(cx - p.x, cy - p.y);
                    distance = CoveR - to.magnitude;
                    return to.normalized;
                }
            float floor = p.y - FloorY, ceiling = CeilingY - p.y, wall = WallX - p.x;
            distance = Mathf.Min(floor, Mathf.Min(ceiling, wall));
            return distance == wall ? Vector3.left : distance == floor ? Vector3.up : Vector3.down;
        }

        /// <summary>The body's up on a surface with this normal: upright on gentle slopes, the normal itself beyond them.</summary>
        public static Vector3 BodyUp(Vector3 normal)
        {
            float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FlatAngle, FullAngle, Vector3.Angle(Vector3.up, normal)));
            return w <= 0f ? Vector3.up : w >= 1f ? normal : Vector3.Slerp(Vector3.up, normal, w);
        }

        static bool IsStone(Collider c, Transform own) => c && (Stones.Contains(c.name) || c.transform.IsChildOf(own));

        // ------------------------------------------------------------------ each frame
        void Update()
        {
            if (!m_Player || GamePause.IsPaused || m_Player.InStasis) return;
            Vector3 feet = m_Player.FeetPosition;
            bool moved = (feet - m_LastFeet).sqrMagnitude > 2.25f;   // respawn or teleport
            m_LastFeet = feet;
            Vector3 normal = Surface(feet, out float distance);
            bool inside = feet.z > NorthZ && feet.z < SouthZ && distance > -.6f;
            bool was = Attached;
            if (moved || !inside) Attached = false;
            if (inside && m_Player.IsGrounded)
            {
                if (IsStone(m_Player.GroundCollider, transform))
                {
                    if (distance < .8f && Vector3.Dot(m_Player.GroundNormal, normal) > .7f) Attached = true;
                }
                else if (m_Player.GroundNormal.y > .7f) Attached = false;   // paving, stairs, gallery
            }
            if (was != Attached) Debug.Log($"[SanctSides] vault {(Attached ? "on" : "off")} feet={feet:F2}");

            Vector3 up = m_Gravity.Up, target = Attached ? BodyUp(normal) : Vector3.up;
            float angle = Vector3.Angle(up, target);
            if (angle < 1e-3f) return;
            float step = (Attached ? SurfaceTurnSpeed : ReleaseTurnSpeed) * Time.deltaTime;
            if (step >= angle) { m_Gravity.SetSurfaceDown(-target); return; }
            Vector3 axis = Vector3.Cross(up, target);
            if (axis.sqrMagnitude < 1e-4f) axis = m_Player.transform.right;   // off the ceiling: pitch over, never an arbitrary roll
            m_Gravity.SetSurfaceDown(-(Quaternion.AngleAxis(step, axis.normalized) * up));
        }

        // ------------------------------------------------------------------ greybox
        void Build()
        {
            Physics.SyncTransforms();
            Cove("Foot cove", new Vector2(WallX - CoveR, FloorY + CoveR), -90f, 0f, -31.4f, -20.2f);
            Cove("Crown cove", new Vector2(WallX - CoveR, CeilingY - CoveR), 0f, 90f, -38.2f, -20.2f);
            // The two rows of skylights are open holes: bars across them, and a floor under the bars.
            Grille("Lower skylights", .212f, .288f);
            Grille("Upper skylights", .648f, .722f);
            // The rain spout crosses the second bay; its model has no collision.
            var pipe = new GameObject("Spout collision");
            pipe.transform.SetParent(transform, false);
            pipe.transform.position = new Vector3(-89.7f, 13.22f, -25.15f);
            var capsule = pipe.AddComponent<CapsuleCollider>();
            capsule.direction = 0;
            capsule.radius = .33f;
            capsule.height = 7.1f;
            // The pews on the old floor (SM_PS_V2Nave_OldFloor, loaded at run time) have none either; the aisle stays open.
            for (int row = 0; row < 3; row++)
                foreach (var (z0, z1) in new[] { (-37.6f, -30.4f), (-26.1f, -20.4f) })
                {
                    var pew = new GameObject("Pew collision");
                    pew.transform.SetParent(transform, false);
                    pew.transform.position = new Vector3((WallX - 70.5f) * .5f, 18.875f + 1.1f * row, (z0 + z1) * .5f);
                    pew.AddComponent<BoxCollider>().size = new Vector3(70.5f + WallX, .55f, z1 - z0);
                }
            RibRamps();
            // A brass line from the paving up the wall, over the ceiling, round the crown cove and down the old floor to the
            // medallion's ring (playtest 12-21: it used to stop at the vault's crown, short of the medallion).
            for (float s = .12f; s < .995f; s += .0125f)
            {
                OnVault(s, GuideZ, out Vector3 p, out Vector3 n);
                GuideMark(p, n);
            }
            for (float x = Cx + .2f; x < WallX - CoveR; x += .4f) GuideMark(new Vector3(x, CeilingY, GuideZ), Vector3.down);
            for (float a = 85f; a > 0f; a -= 10f)
            {
                var c = new Vector3(WallX - CoveR, CeilingY - CoveR, GuideZ);
                var o = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0f);
                GuideMark(c + o * CoveR, -o);
            }
            for (float y = CeilingY - CoveR - .2f; y > GuideEndY; y -= .4f) GuideMark(new Vector3(WallX, y, GuideZ), Vector3.left);
        }

        Mesh ArtMesh(string model)
        {
            var prefab = Resources.Load<GameObject>(SanctuarySides.ArtFolder + model);
            var mf = prefab ? prefab.GetComponentInChildren<MeshFilter>() : null;
            if (!mf || !mf.sharedMesh) { Debug.LogError("[SanctSides] missing art " + SanctuarySides.ArtFolder + model); return null; }
            ArtPieces++;
            return mf.sharedMesh;
        }

        /// <summary>Centres (z) of the five transverse ribs; they stand .35–.45 m proud of the vault and of the ceiling.</summary>
        public static readonly float[] RibZ = { -19.65f, -24.07f, -28.47f, -32.87f, -37.27f };

        /// <summary>Agent playtest 12-21 #6: walking along the nave upside down, each rib was a wall (more than the .3 m step).
        /// An unseen ramp each side of every rib, swept along the vault from the lower skylights to the crown and over the ceiling,
        /// as high as the rib measured at that point (ribs lower than a step are left alone).</summary>
        void RibRamps()
        {
            const float Half = .27f, Slope = .55f;   // half the rib's width; ramp rise per metre (about 29°)
            var path = new List<(Vector3 p, Vector3 n)>();
            for (float s = .3f; s <= 1.0001f; s += .01f) { OnVault(s, 0f, out Vector3 p, out Vector3 n); path.Add((p, n)); }
            for (float x = Cx + .25f; x < -74.8f; x += .25f) path.Add((new Vector3(x, CeilingY, 0f), Vector3.down));
            foreach (float z in RibZ)
            {
                var verts = new List<Vector3>();
                var tris = new List<int>();
                int prev = -1;
                foreach (var (p0, n) in path)
                {
                    var p = new Vector3(p0.x, p0.y, z);
                    float h = Physics.Raycast(p + n * 1.5f, -n, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore) ? 1.5f - hit.distance + .02f : 0f;
                    if (h < .3f) { prev = -1; continue; }
                    float run = h / Slope + Half;
                    int i = verts.Count;
                    var zf = Vector3.forward;
                    verts.Add(p - n * .05f - zf * run); verts.Add(p + n * h - zf * Half); verts.Add(p + n * h + zf * Half); verts.Add(p - n * .05f + zf * run);
                    if (prev >= 0)
                        for (int k = 0; k < 3; k++)
                        {
                            int a = prev + k, b = prev + k + 1, c = i + k + 1, d = i + k;
                            tris.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });   // both sides: the sweep sees either winding
                        }
                    prev = i;
                }
                if (tris.Count == 0) continue;
                var mesh = new Mesh { name = "Rib ramp" };
                mesh.SetVertices(verts);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                var go = new GameObject($"Rib ramp {z:F1}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        /// <summary>The vault's own stone (playtest 12-21: the coves in the flat greybox colour stood out), else greybox.</summary>
        Material VaultMaterial()
        {
            if (m_VaultStone) return m_VaultStone;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name == "SM_PS_Sideways_Nave_Vault_Stone_Rings" && r.sharedMaterial) return m_VaultStone = r.sharedMaterial;
            return m_Stone;
        }

        /// <summary>One link of the guide line, laid on whatever surface is under <paramref name="p"/> along <paramref name="n"/>.</summary>
        void GuideMark(Vector3 p, Vector3 n)
        {
            if (!Physics.Raycast(p + n, -n, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) return;
            if (m_LinkMesh) Slab("Guide line", hit.point, hit.normal, Vector3.one, m_Brass, false, m_LinkMesh);   // origin on the stone
            else Slab("Guide line", hit.point + hit.normal * .012f, hit.normal, new Vector3(.45f, .024f, .12f), m_Brass, false);
        }

        void Grille(string name, float from, float to)
        {
            const int Bars = 11, Floors = 4;
            float mid = (-20.1f + -38f) * .5f, length = 17.9f;
            for (int i = 0; i < Bars; i++)
            {
                OnVault(Mathf.Lerp(from, to, i / (Bars - 1f)), mid, out Vector3 p, out Vector3 n);
                if (m_BarMesh) Slab(name + " bar", p - n * .13f, n, Vector3.one, m_Iron, false, m_BarMesh);   // modelled 17.9 m long
                else Slab(name + " bar", p - n * .13f, n, new Vector3(.05f, .06f, length), m_Dark, false);
            }
            for (int i = 0; i < Floors; i++)
            {
                OnVault(Mathf.Lerp(from, to, i / (float)Floors), mid, out Vector3 a, out _);
                OnVault(Mathf.Lerp(from, to, (i + 1f) / Floors), mid, out Vector3 b, out _);
                OnVault(Mathf.Lerp(from, to, (i + .5f) / Floors), mid, out _, out Vector3 n);
                Slab(name + " floor", (a + b) * .5f - n * .2f, n, new Vector3((b - a).magnitude + .06f, .2f, length), null, true);
            }
        }

        /// <summary>A box lying on the surface: x along the arc, y along the normal, z along the nave.</summary>
        void Slab(string name, Vector3 centre, Vector3 normal, Vector3 size, Material m, bool solid, Mesh mesh = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(Vector3.forward, normal));
            go.transform.localScale = size;
            if (solid) go.AddComponent<BoxCollider>();
            if (!m) return;
            go.AddComponent<MeshFilter>().sharedMesh = mesh ? mesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        /// <summary>A quarter-round fillet between two flat faces, seen from its centre line.</summary>
        void Cove(string name, Vector2 centre, float from, float to, float z0, float z1)
        {
            const int N = 14;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            // UV in metres (u round the arc, v along the nave) so the vault's stone material tiles at its own scale.
            float arc = Mathf.Abs(to - from) * Mathf.Deg2Rad * CoveR;
            Vector2 Uv(Vector3 v) => new Vector2(Vector2.Angle(new Vector2(Mathf.Cos(from * Mathf.Deg2Rad), Mathf.Sin(from * Mathf.Deg2Rad)),
                new Vector2(v.x - centre.x, v.y - centre.y)) / Mathf.Abs(to - from) * arc, v.z);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = verts.Count;
                verts.AddRange(new[] { a, b, c, d });
                uvs.AddRange(new[] { Uv(a), Uv(b), Uv(c), Uv(d) });
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Vector3 At(float t, float z)
            {
                float a = Mathf.Lerp(from, to, t) * Mathf.Deg2Rad, r = CoveR - .004f;
                return new Vector3(centre.x + r * Mathf.Cos(a), centre.y + r * Mathf.Sin(a), z);
            }
            float m = (from + to) * .5f * Mathf.Deg2Rad, reach = CoveR * Mathf.Sqrt(2f);
            Vector3 Corner(float z) => new Vector3(centre.x + reach * Mathf.Cos(m), centre.y + reach * Mathf.Sin(m), z);
            for (int i = 0; i < N; i++)
            {
                Vector3 a0 = At(i / (float)N, z0), b0 = At((i + 1f) / N, z0), a1 = At(i / (float)N, z1), b1 = At((i + 1f) / N, z1);
                Quad(a0, a1, b1, b0);
                Quad(a1, Corner(z1), Corner(z1), b1);
                Quad(b0, Corner(z0), Corner(z0), a0);
            }
            // Wind the curved face toward the centre line whichever way the arc runs.
            Vector3 face = Vector3.Cross(verts[1] - verts[0], verts[2] - verts[0]);
            var inward = new Vector3(centre.x, centre.y, verts[0].z) - verts[0];
            if (Vector3.Dot(face, inward) < 0f) tris.Reverse();
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = VaultMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
