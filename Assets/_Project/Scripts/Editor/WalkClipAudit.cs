using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Render-versus-collision audit for the walkable space of a scene (read-only, the scene is never saved).
    ///
    /// Two geometries are compared: what the player sees (every visible MeshRenderer, copied as a non-convex
    /// MeshCollider on a private layer) and what stops the player (every enabled non-trigger collider).
    /// Standable positions are flood-filled from the player, every room's floor and every wall door, on a
    /// <see cref="Grid"/> m grid, with step / jump / drop limits close to the motor's. At every reached position:
    ///  - CLIP: the player's capsule (shrunk by <see cref="ClipInset"/>, lifted <see cref="ClipLift"/> off the floor)
    ///    overlaps visible geometry, i.e. the player can stand inside a railing, a column, a bench;
    ///  - WALL: a short horizontal or upward ray from the capsule axis hits a collider, but no visible surface lies
    ///    within <see cref="Slack"/> m behind that point, i.e. an invisible wall or ceiling;
    ///  - FLOOR: the player stands on a collider with no visible surface under the feet (walking on air).
    /// Findings are grouped per object and per 1 m cell. Membranes of connected doors and transparent effects
    /// (light shafts, fog) never count as solid geometry; glass does count as visible.
    /// Batch: -executeMethod NullSpace.EditorTools.WalkClipAudit.AuditBatch [-clipOut dir] [-clipScenes a,b]
    /// (scene paths or level ids). Exit 0 = every scene ran; findings are data, not failures.
    /// </summary>
    public static class WalkClipAudit
    {
        public const float Grid = 0.25f;
        public const float ClipInset = 0.07f;
        public const float ClipLift = 0.36f;
        public const float Slack = 0.18f;
        const float JumpUp = 1.05f, Drop = 6f;
        const int RenderLayer = 31;
        const int MaxNodes = 700000;

        public static readonly string[] DefaultScenes =
        {
            "Assets/_Project/Scenes/Level_C7_Opera.unity",
            OperaFinaleLook.StreetScene,
            "Assets/_Project/Scenes/Level_C8_BorrowedScenery.unity",
        };

        public sealed class Finding
        {
            public string Kind, Obj, Room, Shot = "";
            public int Samples;
            public Vector3 Min = Vector3.positiveInfinity, Max = Vector3.negativeInfinity, Example, ExampleFeet;
            public float Worst;
            public readonly HashSet<Vector3Int> Cells = new HashSet<Vector3Int>();
        }

        public sealed class SceneResult
        {
            public string Scene;
            public int Nodes, Renderers, Colliders;
            public readonly Dictionary<string, Finding> Findings = new Dictionary<string, Finding>();
            public readonly List<string> Notes = new List<string>();
        }

        [MenuItem("NULL SPACE/Audit/Walk clip audit (current scene)")]
        public static void AuditOpenMenu()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var r = AuditOpenScene(scene.path);
            Directory.CreateDirectory("TestResults/walk_clip");
            File.WriteAllText($"TestResults/walk_clip/{Path.GetFileNameWithoutExtension(scene.path)}.tsv", Tsv(r));
            Debug.Log(Summary(new List<SceneResult> { r }));
        }

        public static void AuditBatch()
        {
            string outDir = Arg("-clipOut") ?? "TestResults/walk_clip";
            string only = Arg("-clipScenes");
            var scenes = only != null
                ? only.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0)
                    .Select(s => s.EndsWith(".unity", StringComparison.Ordinal) ? s : $"Assets/_Project/Scenes/{s}.unity").ToList()
                : DefaultScenes.ToList();
            Directory.CreateDirectory(outDir);
            var results = new List<SceneResult>();
            int failures = 0;
            foreach (string path in scenes)
            {
                try
                {
                    if (!File.Exists(path)) throw new FileNotFoundException(path);
                    EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    if (Array.IndexOf(Environment.GetCommandLineArgs(), "-clipOperaProps") >= 0
                        && UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None) is RoomShell[] shells
                        && shells.Any(sh => sh.transform.Find(GreyboxRoomBuilder.CollisionName + "/" + OperaPropCollision.GroupName) == null)
                        && (OperaPropCollision.Verbose = true) && true)
                        Debug.Log("[WalkClip] preview " + OperaPropCollision.BuildRooms(shells.Select(sh => sh.transform)));
                    var r = AuditOpenScene(path);
                    results.Add(r);
                    if (int.TryParse(Arg("-clipShots") ?? "0", out int shots) && shots > 0)
                        Shots(r, Path.Combine(outDir, Path.GetFileNameWithoutExtension(path)), shots);
                    File.WriteAllText(Path.Combine(outDir, Path.GetFileNameWithoutExtension(path) + ".tsv"), Tsv(r));
                    Debug.Log($"[WalkClip] {r.Scene}: nodes={r.Nodes} findings={r.Findings.Count} " +
                              $"clip={r.Findings.Values.Count(f => f.Kind == "CLIP")} wall={r.Findings.Values.Count(f => f.Kind == "WALL")} " +
                              $"floor={r.Findings.Values.Count(f => f.Kind == "FLOOR")}");
                }
                catch (Exception e)
                {
                    failures++;
                    Debug.LogError($"[WalkClip] {path} FAILED: {e}");
                }
            }
            File.WriteAllText(Path.Combine(outDir, "summary.md"), Summary(results));
            Debug.Log($"[WalkClip] DONE scenes={results.Count} failures={failures} out={outDir}");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        static bool IsEffect(Renderer r)
        {
            if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || r.forceRenderingOff) return true;
            string n = r.gameObject.name;
            if (n.StartsWith("Membrane_", StringComparison.Ordinal)) return true;
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.renderQueue < (int)RenderQueue.Transparent) return false;
            return true;
        }

        static bool IsGlass(Renderer r)
        {
            string n = r.gameObject.name + " " + string.Join(" ", r.sharedMaterials.Where(m => m != null).Select(m => m.name + " " + m.shader.name));
            return n.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static SceneResult AuditOpenScene(string path)
        {
            var result = new SceneResult { Scene = path };
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.gameObject.layer == RenderLayer) throw new InvalidOperationException($"Layer {RenderLayer} is in use: {t.name}");

            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            float radius = 0.35f, height = 1.8f;
            Vector3 spawnFeet = Vector3.zero;
            bool haveSpawn = false;
            if (player != null)
            {
                var capsule = player.GetComponent<CapsuleCollider>();
                if (capsule != null) { radius = capsule.radius; height = capsule.height; }
                spawnFeet = player.transform.position - player.transform.up * (height * 0.5f);
                haveSpawn = true;
                foreach (Collider c in player.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            else result.Notes.Add("no PlayerMotor in scene");

            // Visible geometry → private layer.
            var renderHolder = new GameObject("__WalkClipRender");
            renderHolder.hideFlags = HideFlags.DontSave;
            var solidOf = new Dictionary<Collider, Renderer>();
            var effectColliders = new HashSet<Collider>();
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (player != null && r.transform.IsChildOf(player.transform)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) continue;
                bool effect = IsEffect(r);
                if (effect && !IsGlass(r)) continue;
                var go = new GameObject(r.name) { layer = RenderLayer, hideFlags = HideFlags.DontSave };
                go.transform.SetParent(renderHolder.transform, false);
                go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                go.transform.localScale = r.transform.lossyScale;
                var mc = go.AddComponent<MeshCollider>();
                try { mc.sharedMesh = mf.sharedMesh; }
                catch (Exception e) { result.Notes.Add($"mesh collider failed for {PathOf(r.transform)}: {e.Message}"); continue; }
                solidOf[mc] = r;
                if (effect) effectColliders.Add(mc);
                result.Renderers++;
            }
            Physics.SyncTransforms();
            s_Solid = solidOf;
            int renderMask = 1 << RenderLayer;
            int collMask = ~renderMask;
            result.Colliders = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Count(c => c.enabled && !c.isTrigger && c.gameObject.layer != RenderLayer);

            RoomShell[] rooms = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None);
            string RoomAt(Vector3 p)
            {
                foreach (RoomShell room in rooms)
                {
                    Vector3 l = room.transform.InverseTransformPoint(p);
                    Vector3 s = room.Size;
                    if (Mathf.Abs(l.x) <= s.x * 0.5f + 0.4f && Mathf.Abs(l.z) <= s.z * 0.5f + 0.4f && l.y >= -0.4f && l.y <= s.y + 0.4f)
                        return room.RoomId;
                }
                return "-";
            }

            // Seeds.
            var seeds = new List<Vector3>();
            if (haveSpawn) seeds.Add(spawnFeet);
            foreach (RoomShell room in rooms)
            {
                Vector3 s = room.Size;
                for (int i = -1; i <= 1; i++)
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 top = room.transform.TransformPoint(new Vector3(i * s.x * 0.3f, Mathf.Min(s.y - 0.2f, 2.4f), k * s.z * 0.3f));
                        if (Physics.Raycast(top, Vector3.down, out RaycastHit hit, s.y + 2f, collMask, QueryTriggerInteraction.Ignore))
                            seeds.Add(hit.point);
                    }
            }
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("Socket_", StringComparison.Ordinal)) continue;
                if (Mathf.Abs(t.forward.y) > 0.5f) continue;
                Vector3 p = t.position - t.forward * 0.8f + Vector3.up * 1.0f;
                if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, 3f, collMask, QueryTriggerInteraction.Ignore))
                    seeds.Add(hit.point);
            }

            var flood = new Flood(radius, height, collMask);
            foreach (Vector3 s in seeds) flood.Seed(s);
            flood.Run(MaxNodes);
            result.Nodes = flood.Nodes.Count;
            if (flood.Nodes.Count >= MaxNodes) result.Notes.Add($"node cap {MaxNodes} reached");

            void Add(string kind, Component obj, Vector3 point, Vector3 feet, float measure, string part = null)
            {
                string objPath = obj != null ? (obj is Collider c && solidOf.TryGetValue(c, out Renderer rr) ? PathOf(rr.transform) : PathOf(obj.transform)) : "(none)";
                if (part != null) objPath += " [" + part + "]";
                string room = RoomAt(feet);
                string key = kind + "|" + objPath + "|" + room;
                if (!result.Findings.TryGetValue(key, out Finding f))
                    result.Findings[key] = f = new Finding { Kind = kind, Obj = objPath, Room = room, Example = point, ExampleFeet = feet };
                f.Samples++;
                f.Min = Vector3.Min(f.Min, point);
                f.Max = Vector3.Max(f.Max, point);
                f.Cells.Add(Vector3Int.FloorToInt(point));
                if (measure > f.Worst) { f.Worst = measure; f.Example = point; f.ExampleFeet = feet; }
            }

            var overlap = new Collider[32];
            var dirs = new List<Vector3>();
            for (int i = 0; i < 8; i++) dirs.Add(Quaternion.AngleAxis(45f * i, Vector3.up) * Vector3.forward);
            float ci = radius - ClipInset;
            float reach = radius + 0.3f;
            // A probe capsule for true penetration depth (ClosestPoint is useless on concave mesh colliders).
            var probeGo = new GameObject("WalkClipProbe") { hideFlags = HideFlags.HideAndDontSave };
            var probe = probeGo.AddComponent<CapsuleCollider>();
            probe.radius = ci; probe.height = height - 0.08f - ClipLift; probe.direction = 1; probe.isTrigger = true;
            probe.center = Vector3.up * (ClipLift + probe.height * 0.5f);
            foreach (Vector3 feet in flood.Nodes)
            {
                // CLIP
                Vector3 a = feet + Vector3.up * (ClipLift + ci);
                Vector3 b = feet + Vector3.up * (height - 0.08f - ci);
                int n = Physics.OverlapCapsuleNonAlloc(a, b, ci, overlap, renderMask, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n; i++)
                {
                    if (effectColliders.Contains(overlap[i])) continue;
                    string part = PartAt(overlap[i], feet, ci, height, out Vector3 cp);
                    float depth = ci - HorizontalDistanceToAxis(cp, feet);
                    Transform ot = overlap[i].transform;
                    if (Physics.ComputePenetration(probe, feet, Quaternion.identity, overlap[i], ot.position, ot.rotation,
                            out _, out float pen))
                        depth = pen;
                    else depth = 0f;
                    if (depth < 0.02f) continue;
                    Add("CLIP", overlap[i], cp, feet, Mathf.Max(0f, depth), part);
                }

                // WALL: sweep the body (lifted over steps) sideways; the collider must not stop it before anything visible.
                {
                    float r0 = radius - 0.02f;
                    Vector3 p0 = feet + Vector3.up * (0.32f + r0), p1 = feet + Vector3.up * (height - 0.05f - r0);
                    foreach (Vector3 d in dirs)
                    {
                        if (!Physics.CapsuleCast(p0, p1, r0, d, out RaycastHit hc, 0.3f, collMask, QueryTriggerInteraction.Ignore)) continue;
                        if (hc.collider.name.StartsWith("Membrane_", StringComparison.Ordinal)) continue;
                        if (hc.distance <= 0f) continue;
                        // Look along the contact normal at the very spot the body touches.
                        const float Far = 0.6f, Back = 0.4f;
                        Vector3 cn = hc.normal;
                        Vector3 o = hc.point + cn * Back;
                        float gap = Far;
                        if (Physics.Raycast(o, -cn, out RaycastHit hr, Back + Far, renderMask, QueryTriggerInteraction.Collide))
                            gap = hr.distance - Back;
                        if (Physics.SphereCast(o, 0.04f, -cn, out RaycastHit hs, Back + Far, renderMask, QueryTriggerInteraction.Collide))
                            gap = Mathf.Min(gap, hs.distance + 0.04f - Back);
                        if (gap < Slack) continue;
                        Add("WALL", hc.collider, hc.point, feet, gap);
                    }
                    Probe(feet + Vector3.up * (height - radius), Vector3.up, radius + 0.25f);
                }

                // FLOOR
                Vector3 down0 = feet + Vector3.up * 0.25f;
                if (!Physics.Raycast(down0, Vector3.down, 0.25f + Slack + 0.05f, renderMask, QueryTriggerInteraction.Collide)
                    && !Physics.SphereCast(down0, 0.12f, Vector3.down, out _, 0.25f + Slack, renderMask, QueryTriggerInteraction.Collide)
                    && Physics.Raycast(down0, Vector3.down, out RaycastHit fh, 0.4f, collMask, QueryTriggerInteraction.Ignore))
                    Add("FLOOR", fh.collider, fh.point, feet, 1f);

                void Probe(Vector3 o, Vector3 d, float len)
                {
                    if (!Physics.Raycast(o, d, out RaycastHit hc, len, collMask, QueryTriggerInteraction.Ignore)) return;
                    if (hc.collider.name.StartsWith("Membrane_", StringComparison.Ordinal)) return;
                    if (Physics.Raycast(o, d, hc.distance + Slack, renderMask, QueryTriggerInteraction.Collide)) return;
                    // A thin visible edge (rail, mullion) a little to the side still reads as the thing you bump.
                    if (Physics.SphereCast(o, 0.06f, d, out _, hc.distance + Slack, renderMask, QueryTriggerInteraction.Collide)) return;
                    Add("WALL", hc.collider, hc.point, feet, 1f);
                }
            }

            UnityEngine.Object.DestroyImmediate(renderHolder);
            Physics.SyncTransforms();
            UnityEngine.Object.DestroyImmediate(probeGo);
            return result;
        }

        /// <summary>Material of the triangle the capsule touches (shell meshes hold many parts in one renderer).</summary>
        static string PartAt(Collider c, Vector3 feet, float radius, float height, out Vector3 point)
        {
            point = feet + Vector3.up * (height * 0.5f);
            var mc = c as MeshCollider;
            Renderer r = null;
            foreach (var kv in s_Solid) if (kv.Key == c) { r = kv.Value; break; }
            for (float h = ClipLift + 0.05f; h < height - 0.05f; h += 0.2f)
                for (int i = 0; i < 16; i++)
                {
                    Vector3 d = Quaternion.AngleAxis(22.5f * i, Vector3.up) * Vector3.forward;
                    Vector3 o = feet + Vector3.up * h;
                    foreach (var ray in new[] { new Ray(o, d), new Ray(o + d * radius, -d) })
                        if (c.Raycast(ray, out RaycastHit hit, radius))
                        {
                            point = hit.point;
                            return mc != null && mc.sharedMesh != null && mc.sharedMesh.subMeshCount > 1 ? MaterialOf(mc.sharedMesh, r, hit.triangleIndex) : null;
                        }
                }
            return mc != null && mc.sharedMesh != null && mc.sharedMesh.subMeshCount > 1 ? "?" : null;
        }

        static string MaterialOf(Mesh mesh, Renderer r, int tri)
        {
            if (tri < 0) return "?";
            int idx = tri * 3;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var d = mesh.GetSubMesh(s);
                if (idx >= d.indexStart && idx < d.indexStart + d.indexCount)
                {
                    var mats = r != null ? r.sharedMaterials : null;
                    return mats != null && s < mats.Length && mats[s] != null ? mats[s].name : "sub" + s;
                }
            }
            return "?";
        }

        static Dictionary<Collider, Renderer> s_Solid = new Dictionary<Collider, Renderer>();

        static float HorizontalDistanceToAxis(Vector3 p, Vector3 feet)
        {
            Vector2 d = new Vector2(p.x - feet.x, p.z - feet.z);
            return d.magnitude;
        }

        sealed class Flood
        {
            readonly float r, h;
            readonly int mask;
            public readonly List<Vector3> Nodes = new List<Vector3>();
            readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
            readonly Queue<Vector3> queue = new Queue<Vector3>();
            static readonly Vector2Int[] Steps =
            {
                new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
                new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
            };

            public Flood(float radius, float height, int collMask) { r = radius; h = height; mask = collMask; }

            Vector3Int Key(Vector3 feet) => new Vector3Int(Mathf.RoundToInt(feet.x / Grid), Mathf.RoundToInt(feet.y / 0.2f), Mathf.RoundToInt(feet.z / Grid));

            bool Fits(Vector3 feet)
            {
                float rr = r - 0.03f;
                return !Physics.CheckCapsule(feet + Vector3.up * (0.06f + rr), feet + Vector3.up * (h - 0.02f - rr), rr, mask, QueryTriggerInteraction.Ignore);
            }

            bool Ground(Vector3 xz, float fromY, out Vector3 feet)
            {
                feet = default;
                Vector3 o = new Vector3(xz.x, fromY, xz.z);
                if (!Physics.Raycast(o, Vector3.down, out RaycastHit hit, JumpUp + Drop + 0.1f, mask, QueryTriggerInteraction.Ignore)) return false;
                if (hit.normal.y < 0.7f) return false;
                feet = hit.point + Vector3.up * 0.01f;
                return true;
            }

            public void Seed(Vector3 p)
            {
                if (!Ground(p, p.y + 0.5f, out Vector3 feet)) return;
                feet.x = Mathf.Round(feet.x / Grid) * Grid;
                feet.z = Mathf.Round(feet.z / Grid) * Grid;
                if (!Ground(feet, feet.y + 0.3f, out feet) || !Fits(feet)) return;
                if (seen.Add(Key(feet))) { queue.Enqueue(feet); Nodes.Add(feet); }
            }

            public void Run(int cap)
            {
                while (queue.Count > 0 && Nodes.Count < cap)
                {
                    Vector3 cur = queue.Dequeue();
                    foreach (Vector2Int s in Steps)
                    {
                        Vector3 xz = cur + new Vector3(s.x * Grid, 0f, s.y * Grid);
                        // Start the ground probe below anything over the current head so ceilings are not "ground".
                        float from = cur.y + JumpUp + 0.05f;
                        if (Physics.Raycast(new Vector3(xz.x, cur.y + 0.35f, xz.z), Vector3.up, out RaycastHit up, JumpUp, mask, QueryTriggerInteraction.Ignore))
                            from = up.point.y - 0.02f;
                        if (!Ground(xz, from, out Vector3 next)) continue;
                        if (next.y > cur.y + JumpUp || next.y < cur.y - Drop) continue;
                        Vector3Int key = Key(next);
                        if (seen.Contains(key)) continue;
                        if (!Fits(next)) continue;
                        Vector3 mid = (cur + next) * 0.5f;
                        mid.y = Mathf.Max(cur.y, next.y) + 0.02f;
                        if (!Fits(mid)) continue;
                        seen.Add(key);
                        Nodes.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
        }

        /// <summary>Debug views: <c>-clipScenes X -clipLook "ex,ey,ez,tx,ty,tz;..." -clipOut dir</c>. One picture per eye/target
        /// pair (red dot on the target) and the prop colliders within 1.5 m of each target in the log.</summary>
        public static void LookBatch()
        {
            string outDir = Arg("-clipOut") ?? "TestResults/walk_clip_look";
            string scene = Arg("-clipScenes");
            EditorSceneManager.OpenScene(scene.EndsWith(".unity", StringComparison.Ordinal) ? scene : $"Assets/_Project/Scenes/{scene}.unity", OpenSceneMode.Single);
            var r = new SceneResult { Scene = scene };
            int n = 0;
            foreach (string view in (Arg("-clipLook") ?? "").Split(';').Where(v => v.Trim().Length > 0))
            {
                float[] v = view.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                Vector3 eye = new(v[0], v[1], v[2]), target = new(v[3], v[4], v[5]);
                var f = new Finding { Kind = "LOOK", Room = $"{n++}", Example = target, ExampleFeet = eye - Vector3.up * 1.6f };
                r.Findings["LOOK" + n] = f;
                foreach (var c in UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None)
                             .Where(c => c.enabled && (c.ClosestPoint(target) - target).magnitude < 1.5f))
                    Debug.Log($"[WalkClip] look {n - 1}: {PathOf(c.transform)} bounds {c.bounds.min:F2}..{c.bounds.max:F2}");
                foreach (var h in Physics.RaycastAll(eye, (target - eye).normalized, (target - eye).magnitude, ~0, QueryTriggerInteraction.Ignore)
                             .OrderBy(h => h.distance))
                    Debug.Log($"[WalkClip] ray {n - 1}: {h.distance:F2} {PathOf(h.collider.transform)}");
                Vector3 feet = eye - Vector3.up * 1.6f;
                foreach (var c in Physics.OverlapCapsule(feet + Vector3.up * 0.4f, feet + Vector3.up * 1.5f, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                    Debug.Log($"[WalkClip] near {n - 1}: {PathOf(c.transform)} bounds {c.bounds.min:F2}..{c.bounds.max:F2}");
            }
            Shots(r, outDir, 100);
        }

        /// <summary>One picture per finding: eye height, stepped back from the spot, a red dot on the reported point.</summary>
        public static void Shots(SceneResult r, string dir, int max)
        {
            Directory.CreateDirectory(dir);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var camGo = new GameObject("__WalkClipCam") { hideFlags = HideFlags.DontSave };
            var cam = camGo.AddComponent<Camera>();
            Camera src = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c != cam && c.GetComponentInParent<PlayerMotor>() != null);
            if (src != null) { cam.CopyFrom(src); }
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.03f; cam.targetTexture = rt; cam.enabled = false;
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.hideFlags = HideFlags.DontSave;
            UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.transform.localScale = Vector3.one * 0.07f;
            Shader onTop = Shader.Find("NullSpace/SHD_PreviewLine");
            var mat = new Material(onTop != null ? onTop : Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.red };
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.red);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.red);
            marker.GetComponent<MeshRenderer>().sharedMaterial = mat;
            int i = 0;
            foreach (Finding f in r.Findings.Values.OrderBy(f => f.Kind).ThenByDescending(f => f.Cells.Count))
            {
                if (i >= max) break;
                Vector3 to = f.Example - f.ExampleFeet; to.y = 0f;
                if (to.sqrMagnitude < 0.01f) to = Vector3.forward;
                to.Normalize();
                Vector3 eye0 = f.ExampleFeet + Vector3.up * 1.6f;
                float back = 1.4f;
                if (Physics.SphereCast(eye0, 0.1f, -to, out RaycastHit bh, back, ~0, QueryTriggerInteraction.Ignore)) back = Mathf.Max(0f, bh.distance - 0.15f);
                Vector3 eye = eye0 - to * back;
                cam.transform.position = eye;
                cam.transform.rotation = Quaternion.LookRotation(f.Example - eye, Vector3.up);
                marker.transform.position = f.Example;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                string name = $"{i:000}_{f.Kind}_{f.Room}.png";
                File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG());
                f.Shot = name;
                i++;
            }
            UnityEngine.Object.DestroyImmediate(marker);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (Transform c = t; c != null && parts.Count < 5; c = c.parent) parts.Add(c.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:0.00},{1:0.00},{2:0.00}", v.x, v.y, v.z);

        public static string Tsv(SceneResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine("shot\tkind\troom\tsamples\tcells\tworst\texample\tfeet\tmin\tmax\tobject");
            foreach (Finding f in r.Findings.Values.OrderBy(f => f.Kind).ThenByDescending(f => f.Cells.Count))
                sb.AppendLine(string.Join("\t", f.Shot, f.Kind, f.Room, f.Samples, f.Cells.Count,
                    f.Worst.ToString("0.00", CultureInfo.InvariantCulture), V(f.Example), V(f.ExampleFeet), V(f.Min), V(f.Max), f.Obj));
            return sb.ToString();
        }

        public static string Summary(List<SceneResult> results)
        {
            var sb = new StringBuilder("# Walk clip audit\n\n");
            foreach (SceneResult r in results)
            {
                sb.AppendLine($"## {r.Scene}\n\nnodes {r.Nodes}, renderers {r.Renderers}, colliders {r.Colliders}");
                foreach (string n in r.Notes) sb.AppendLine("- note: " + n);
                foreach (string kind in new[] { "CLIP", "WALL", "FLOOR" })
                {
                    var list = r.Findings.Values.Where(f => f.Kind == kind).OrderByDescending(f => f.Cells.Count).ToList();
                    sb.AppendLine($"\n### {kind} ({list.Count})\n");
                    foreach (Finding f in list.Take(120))
                        sb.AppendLine($"- {f.Shot} {f.Room} cells={f.Cells.Count} worst={f.Worst:0.00} at {V(f.Example)} — `{f.Obj}`");
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
