using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Issue #69 ledge scan: in every generated level scene, finds pairs of standable surfaces whose height difference
    /// lies in the band the player can climb although the design rule calls it a wall (measured: 1.40 m and below go up,
    /// 1.45 m and above do not; ≤ 1.0 m is the guaranteed climb). Read-only: the scene is never saved.
    ///
    /// Method (all on the real generated colliders, gravity −Y):
    ///  - surfaces = the top faces of every non-trigger collider (room shells, blocks, trays, frames, sills, boxes,
    ///    platforms), sampled every <see cref="Grid"/> m; a sample is standable when the player's capsule (radius and
    ///    height from the scene's player) fits on it, inside some room's volume (grown by 0.4 m so door sills count);
    ///  - a climb = a standable low sample and a standable high sample within <see cref="Reach"/> m horizontally,
    ///    with free air for the jump above the low one and a free line over the ledge at the high one's height;
    ///  - configurations: the level as generated, then every other pose of each rotatable room (one axis: 4 quarter
    ///    turns; two axes: all 24), every other stop of each moving platform, every other level of each scalable room —
    ///    one at a time, the rest as generated. Membranes are treated as open (any door may be linked).
    ///  - door thresholds: every wall door whose sill stands 1.05–1.50 m over its room's floor, in each pose.
    /// Not covered: boxes anywhere but their authored spot (reported separately by size: a box of size s turns a
    /// ledge of Δ into s + (Δ − s)), stacked boxes, several rooms turned at once, Ch5 figures / shadow bridges.
    /// Batch: -executeMethod NullSpace.EditorTools.LedgeScan.ScanBatch [-ledgeOut dir] [-ledgeLevels a,b,...]
    /// </summary>
    public static class LedgeScan
    {
        public const float BandLow = 1.05f, BandHigh = 1.50f;
        public const float Grid = 0.2f;
        public const float Reach = 0.9f;
        const float RoomMargin = 0.4f;
        const float JumpApex = 1.15f;

        public sealed class Site
        {
            public string Level, Config, Room, Low, High, Kind;
            public float Delta, DeltaMax;
            public Vector3 LowPoint, HighPoint;
            public int Samples;
        }

        public sealed class DoorSill
        {
            public string Level, Config, Room, Socket, Class;
            public float Threshold;
        }

        public sealed class LevelResult
        {
            public string Level;
            public readonly List<Site> Sites = new List<Site>();
            public readonly List<DoorSill> Sills = new List<DoorSill>();
            public readonly List<string> Configs = new List<string>();
            public readonly List<string> Notes = new List<string>();
            public readonly List<(string id, Vector3 size)> Boxes = new List<(string, Vector3)>();
        }

        /// <summary>Ch1–Ch5 sequence levels (Resources/Chapters.json) plus the ch6 platform sandbox.</summary>
        public static List<string> DefaultLevels()
        {
            var levels = new List<string>();
            foreach (string id in new[] { "ch1", "ch2", "ch3", "ch4", "ch5" })
            {
                ChapterInfo chapter = Chapters.ById(id);
                if (chapter != null) levels.AddRange(chapter.Levels);
            }
            levels.Add("Sandbox_Platform_01");
            return levels;
        }

        public static void ScanBatch()
        {
            string outDir = Arg("-ledgeOut") ?? "TestResults/ledge_scan";
            string only = Arg("-ledgeLevels");
            List<string> levels = only != null ? only.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList() : DefaultLevels();
            Directory.CreateDirectory(outDir);
            var results = new List<LevelResult>();
            int failures = 0;
            foreach (string level in levels)
            {
                try
                {
                    LevelResult r = ScanLevel(level);
                    results.Add(r);
                    File.WriteAllText(Path.Combine(outDir, level + ".tsv"), Tsv(r));
                    Debug.Log($"[LedgeScan] {level}: {r.Sites.Count} site(s), {r.Sills.Count} sill(s), {r.Configs.Count} config(s)");
                }
                catch (Exception e)
                {
                    failures++;
                    Debug.LogError($"[LedgeScan] {level} FAILED: {e}");
                }
            }
            File.WriteAllText(Path.Combine(outDir, "summary.md"), Summary(results));
            Debug.Log($"[LedgeScan] DONE levels={results.Count} failures={failures} out={outDir}");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static LevelResult ScanLevel(string levelId)
        {
            string path = $"Assets/_Project/Scenes/{levelId}.unity";
            if (!File.Exists(path)) throw new FileNotFoundException($"Generated scene missing (run the generator): {path}");
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var result = new LevelResult { Level = levelId };

            PlayerMotor player = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>();
            float radius = 0.35f, height = 1.8f;
            if (player != null)
            {
                CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
                if (capsule != null) { radius = capsule.radius; height = capsule.height; }
                foreach (Collider c in player.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.gameObject.name.StartsWith("Membrane_", StringComparison.Ordinal)) c.enabled = false;
            foreach (MovableBody body in UnityEngine.Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None))
            {
                BoxCollider box = body.GetComponent<BoxCollider>();
                Vector3 size = box != null ? Vector3.Scale(box.size, body.transform.lossyScale) : body.transform.lossyScale;
                result.Boxes.Add((body.name, size));
            }
            Physics.SyncTransforms();
            var scanner = new Scanner(levelId, radius, height, result);
            RoomShell[] rooms = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None)
                .OrderBy(r => r.RoomId, StringComparer.Ordinal).ToArray();
            scanner.Rooms = rooms;

            scanner.Run("generated", null);

            foreach (RoomShell room in rooms)
            {
                if (!room.IsRotatable) continue;
                Transform t = room.transform;
                Vector3 pos = t.position;
                Quaternion rot = t.rotation;
                Vector3 pivot = t.TransformPoint(room.LocalPivot);
                var turns = new List<(string label, Quaternion q)>();
                if (room.Axes.Count > 1)
                    for (int i = 1; i < RoomPose.All24.Count; i++) turns.Add(($"pose{i}", RoomPose.All24[i].Rotation));
                else
                {
                    Vector3 axis = AxisVector(room.Axes[0]);
                    for (int k = 1; k < 4; k++) turns.Add(($"{room.Axes[0]}{k * 90}", Quaternion.AngleAxis(90f * k, axis)));
                }
                foreach ((string label, Quaternion q) in turns)
                {
                    t.rotation = q * rot;
                    t.position = pivot + (q * (pos - pivot));
                    Physics.SyncTransforms();
                    scanner.Run($"{room.RoomId}@{label}", room);
                }
                t.position = pos;
                t.rotation = rot;
                Physics.SyncTransforms();
            }

            FieldInfo stopsField = typeof(MovingPlatform).GetField("stops", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo axisField = typeof(MovingPlatform).GetField("axisLocal", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo initialField = typeof(MovingPlatform).GetField("initialStop", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (MovingPlatform platform in UnityEngine.Object.FindObjectsByType<MovingPlatform>(FindObjectsSortMode.None))
            {
                var stops = (List<float>)stopsField.GetValue(platform);
                var axis = (Vector3)axisField.GetValue(platform);
                int initial = (int)initialField.GetValue(platform);
                Vector3 local = platform.transform.localPosition;
                for (int s = 0; s < stops.Count; s++)
                {
                    if (s == initial) continue;
                    platform.transform.localPosition = local + axis * (stops[s] - stops[initial]);
                    Physics.SyncTransforms();
                    RoomShell room = rooms.FirstOrDefault(r => r.RoomId == platform.RoomId);
                    scanner.Run($"{platform.Id}@stop{s}({stops[s]:0.##})", room);
                }
                platform.transform.localPosition = local;
                Physics.SyncTransforms();
            }

            foreach (RoomShell room in rooms)
            {
                if (!room.IsScalable) continue;
                foreach (ScaleLevel level in room.ScaleLevels)
                {
                    if (level == room.CurrentScale) continue;
                    ScaleLevel was = room.CurrentScale;
                    try
                    {
                        room.PlaceSavedScale(level);
                        Physics.SyncTransforms();
                        scanner.Run($"{room.RoomId}@scale{level}", room);
                    }
                    catch (Exception e)
                    {
                        result.Notes.Add($"{room.RoomId} scale {level}: not scanned ({e.GetType().Name}: {e.Message})");
                    }
                    finally
                    {
                        try { room.PlaceSavedScale(was); } catch { /* scene is discarded anyway */ }
                        Physics.SyncTransforms();
                    }
                }
            }
            return result;
        }

        static Vector3 AxisVector(RotationAxis axis) => axis switch
        {
            RotationAxis.X => Vector3.right,
            RotationAxis.Y => Vector3.up,
            _ => Vector3.forward
        };

        sealed class Scanner
        {
            readonly string m_Level;
            readonly float m_Radius, m_Height;
            readonly LevelResult m_Result;
            readonly HashSet<string> m_Seen = new HashSet<string>();
            public RoomShell[] Rooms;

            struct Sample { public Vector3 P; public Collider C; public RoomShell Room; }

            public Scanner(string level, float radius, float height, LevelResult result)
            {
                m_Level = level; m_Radius = radius; m_Height = height; m_Result = result;
            }

            RoomShell RoomAt(Vector3 p)
            {
                foreach (RoomShell r in Rooms)
                    if (r.Contains(p + Vector3.up * 0.05f, RoomMargin)) return r;
                return null;
            }

            bool Standable(Vector3 feet)
            {
                Vector3 bottom = feet + Vector3.up * (m_Radius + 0.03f);
                Vector3 top = feet + Vector3.up * (m_Height - m_Radius);
                return !Physics.CheckCapsule(bottom, top, m_Radius * 0.97f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }

            /// <param name="focus">Only samples in this room (a pose / stop / scale of one room); null = everything.</param>
            public void Run(string config, RoomShell focus)
            {
                m_Result.Configs.Add(config);
                var samples = new List<Sample>();
                foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!c.enabled || c.isTrigger) continue;
                    Bounds b = c.bounds;
                    if (b.size.x < 0.05f || b.size.z < 0.05f) continue;
                    if (focus != null && !BoundsNearRoom(b, focus)) continue;
                    float y = b.max.y;
                    for (float x = b.min.x + Grid * 0.5f; x < b.max.x; x += Grid)
                    for (float z = b.min.z + Grid * 0.5f; z < b.max.z; z += Grid)
                    {
                        var p = new Vector3(x, y, z);
                        // A rotated / sloped collider's bounds top is not its face: check the face is under the sample.
                        if (!Physics.Raycast(p + Vector3.up * 0.05f, Vector3.down, out RaycastHit hit, 0.1f,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider != c) continue;
                        RoomShell room = RoomAt(p);
                        if (room == null) continue;
                        if (focus != null && room != focus) continue;
                        if (!Standable(p + Vector3.up * 0.01f)) continue;
                        samples.Add(new Sample { P = p, C = c, Room = room });
                    }
                }
                Pair(config, samples);
                if (focus != null) Sills(config, focus);
                else foreach (RoomShell r in Rooms) Sills(config, r);
            }

            static bool BoundsNearRoom(Bounds b, RoomShell room)
            {
                Bounds rb = new Bounds(room.transform.TransformPoint(room.LocalPivot), Vector3.zero);
                Vector3 s = room.Size;
                float m = Mathf.Max(s.x, Mathf.Max(s.y, s.z)) + 2f;
                rb.Expand(m);
                return rb.Intersects(b);
            }

            void Pair(string config, List<Sample> samples)
            {
                var cells = new Dictionary<(int, int), List<int>>();
                for (int i = 0; i < samples.Count; i++)
                {
                    var key = (Mathf.FloorToInt(samples[i].P.x / Reach), Mathf.FloorToInt(samples[i].P.z / Reach));
                    if (!cells.TryGetValue(key, out List<int> list)) cells[key] = list = new List<int>();
                    list.Add(i);
                }
                var sites = new Dictionary<string, Site>();
                for (int i = 0; i < samples.Count; i++)
                {
                    Sample hi = samples[i];
                    int cx = Mathf.FloorToInt(hi.P.x / Reach), cz = Mathf.FloorToInt(hi.P.z / Reach);
                    for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (!cells.TryGetValue((cx + dx, cz + dz), out List<int> list)) continue;
                        foreach (int j in list)
                        {
                            Sample lo = samples[j];
                            float delta = hi.P.y - lo.P.y;
                            if (delta < BandLow - 1e-3f || delta > BandHigh + 1e-3f) continue;
                            Vector2 d = new Vector2(hi.P.x - lo.P.x, hi.P.z - lo.P.z);
                            if (d.magnitude > Reach) continue;
                            if (!Climbable(lo.P, hi.P)) continue;
                            string key = Name(lo.C) + "|" + Name(hi.C);
                            if (!sites.TryGetValue(key, out Site site))
                            {
                                sites[key] = site = new Site
                                {
                                    Level = m_Level, Config = config, Room = lo.Room.RoomId, Low = Name(lo.C), High = Name(hi.C),
                                    Kind = Kind(lo.C) + "→" + Kind(hi.C), Delta = delta, DeltaMax = delta, LowPoint = lo.P, HighPoint = hi.P
                                };
                            }
                            site.Samples++;
                            if (delta < site.Delta) { site.Delta = delta; site.LowPoint = lo.P; site.HighPoint = hi.P; }
                            site.DeltaMax = Mathf.Max(site.DeltaMax, delta);
                        }
                    }
                }
                foreach (Site site in sites.Values)
                {
                    // The same ledge in another configuration (a pose that leaves this part of the room alone) is reported once.
                    string dedupe = $"{site.Low}|{site.High}|{site.Delta:0.00}|{Round(site.LowPoint)}";
                    if (m_Seen.Add(dedupe)) m_Result.Sites.Add(site);
                }
            }

            static string Round(Vector3 p) => $"{p.x:0.0},{p.y:0.0},{p.z:0.0}";

            bool Climbable(Vector3 low, Vector3 high)
            {
                // Air for the jump over the low sample (head at the apex), and a free line over the ledge at its height.
                if (Physics.Raycast(low + Vector3.up * m_Height, Vector3.up, JumpApex, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return false;
                foreach (float h in new[] { 0.3f, 1.0f, m_Height - 0.2f })
                {
                    Vector3 a = new Vector3(low.x, high.y + h, low.z), b = new Vector3(high.x, high.y + h, high.z);
                    if (Physics.Linecast(a, b, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
                }
                return true;
            }

            void Sills(string config, RoomShell room)
            {
                foreach (DoorOpening door in room.Doors)
                {
                    DoorFrame frame;
                    try { frame = room.GetDoorFrame(door.socketId); }
                    catch (Exception) { continue; }
                    if (frame.Category != DoorCategory.Wall) continue;
                    float t = frame.Threshold;
                    if (t < BandLow - 1e-3f || t > BandHigh + 1e-3f) continue;
                    string key = $"sill|{room.RoomId}|{door.socketId}|{t:0.00}";
                    if (!m_Seen.Add(key)) continue;
                    m_Result.Sills.Add(new DoorSill
                    {
                        Level = m_Level, Config = config, Room = room.RoomId, Socket = door.socketId, Threshold = t,
                        Class = frame.Class.ToString()
                    });
                }
            }

            static string Name(Collider c)
            {
                Transform t = c.transform;
                RoomShell room = t.GetComponentInParent<RoomShell>();
                string name = t.name;
                if (t.GetComponent<MovableBody>() != null) return "box:" + name;
                if (t.GetComponent<MovingPlatform>() != null) return "platform:" + name;
                return room != null ? room.RoomId + "/" + name : name;
            }

            static string Kind(Collider c)
            {
                Transform t = c.transform;
                if (t.GetComponent<MovableBody>() != null) return "Box";
                if (t.GetComponent<MovingPlatform>() != null) return "Platform";
                string n = t.name;
                foreach (string k in new[] { "Floor", "Ceiling", "Wall", "Block", "Tray", "Frame", "Window", "Sill", "Step", "Stair" })
                    if (n.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return k;
                return n.Length > 18 ? n.Substring(0, 18) : n;
            }
        }

        static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => $"({F(v.x)}, {F(v.y)}, {F(v.z)})";

        public static string Tsv(LevelResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine("type\tlevel\tconfig\troom\tlow\thigh\tkind\tdelta\tdeltaMax\tlowPoint\thighPoint\tsamples");
            foreach (Site s in r.Sites)
                sb.AppendLine($"ledge\t{s.Level}\t{s.Config}\t{s.Room}\t{s.Low}\t{s.High}\t{s.Kind}\t{F(s.Delta)}\t{F(s.DeltaMax)}\t{V(s.LowPoint)}\t{V(s.HighPoint)}\t{s.Samples}");
            foreach (DoorSill d in r.Sills)
                sb.AppendLine($"sill\t{d.Level}\t{d.Config}\t{d.Room}\t{d.Socket}\t\t{d.Class}\t{F(d.Threshold)}\t\t\t\t");
            foreach ((string id, Vector3 size) in r.Boxes) sb.AppendLine($"box\t{r.Level}\t\t\t{id}\t\t\t{F(size.y)}\t\t{V(size)}\t\t");
            foreach (string n in r.Notes) sb.AppendLine($"note\t{r.Level}\t{n}");
            return sb.ToString();
        }

        public static string Summary(List<LevelResult> results)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# Ledge scan (Issue #69) — band {F(BandLow)}–{F(BandHigh)} m, grid {F(Grid)} m, reach {F(Reach)} m");
            sb.AppendLine();
            sb.AppendLine("| level | configs | ledge sites | door sills | boxes |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (LevelResult r in results)
                sb.AppendLine($"| {r.Level} | {r.Configs.Count} | {r.Sites.Count} | {r.Sills.Count} | {string.Join(", ", r.Boxes.Select(b => F(b.size.y)).Distinct())} |");
            sb.AppendLine();
            foreach (LevelResult r in results)
            {
                if (r.Sites.Count == 0 && r.Sills.Count == 0 && r.Notes.Count == 0) continue;
                sb.AppendLine($"## {r.Level}");
                sb.AppendLine();
                if (r.Sites.Count > 0)
                {
                    sb.AppendLine("| config | room | low → high | kind | Δ (m) | low point | high point | samples |");
                    sb.AppendLine("|---|---|---|---|---|---|---|---|");
                    foreach (Site s in r.Sites.OrderBy(s => s.Config == "generated" ? 0 : 1).ThenBy(s => s.Room).ThenBy(s => s.Delta))
                        sb.AppendLine($"| {s.Config} | {s.Room} | {s.Low} → {s.High} | {s.Kind} | {F(s.Delta)}–{F(s.DeltaMax)} | {V(s.LowPoint)} | {V(s.HighPoint)} | {s.Samples} |");
                    sb.AppendLine();
                }
                foreach (DoorSill d in r.Sills)
                    sb.AppendLine($"- door sill {d.Socket} ({d.Room}, {d.Config}): threshold {F(d.Threshold)} m, class {d.Class}");
                foreach (string n in r.Notes) sb.AppendLine($"- note: {n}");
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
