using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Comic_v1 trial evidence (chapter 3, ArtBible/Chapter3_Comic_Direction.md): regenerates ONE level with the
    /// comic style forced through <see cref="LevelPresentationBuilder.StyleOverrideVariable"/>, renders fixed shots at
    /// 1920 × 1080 (no HUD) and times them (render + GPU completion, median of 5 × 40 frames) at 1920 × 1080 and at
    /// 2880 × 1864 (M3 Air native).
    /// CLI: -executeMethod NullSpace.EditorTools.ComicCapture.CaptureBatch [-comicLevel &lt;levelId&gt;] [-captureOut &lt;dir&gt;]
    ///      [-comicNoPerf] [-comicNoGenerate]
    /// Editor: <c>ComicCapture.Run("Screenshots/c3_comic_unity", perf: false)</c>.
    /// </summary>
    public static class ComicCapture
    {
        public const string DefaultLevel = "Level_C3_T1_FirstCrease";

        public struct ComicShot
        {
            public string Name;
            public Vector3 Eye;
            public float Yaw, Pitch;
            /// <summary>Fold sockets shown in their folded (open) state for the shot: panel hidden, frame and film shown.</summary>
            public string[] Folded;
            /// <summary>Capture-only crate (not in the level, no collider), to show the hard cast shadow rule in a
            /// level without movable objects. Bottom centre, world.</summary>
            public Vector3? Crate;
            /// <summary>Capture-only room turn: rotate this room's root about its cell centre (renderers follow; the
            /// compiled room's baked tones are in room space, so they turn with it).</summary>
            public string TurnRoom;
            public Vector3 TurnAxis;
            public float TurnDegrees;
            /// <summary>Comic doors (ComicDoorLeaves) posed open / closed for the shot, whatever the level's start state.</summary>
            public string[] Opened, Closed;
            /// <summary>2026-11-19: cut sheets posed mid-hold ("Socket_X@0.5" = half cut) and fold beam rims posed
            /// ("Socket_X@1" = the flash at its peak, "@0.45" = the steady rim).</summary>
            public string[] CutProgress, FoldGlow;
        }

        /// <summary>Comic_v2 / v3 evidence shots per level (Screenshots/c3_comic_v3: wooden doors, quiet cube, furniture).</summary>
        public static ComicShot[] ShotsFor(string level, string style)
        {
            if (style != ComicCompiledStyle.StyleName) return Shots;
            if (level == "Level_C3_A1_Crosswise")
                return new[]
                {
                    new ComicShot { Name = "A1_T_before_turn", Eye = new Vector3(-2.6f, 1.65f, -3.0f), Yaw = 28f, Pitch = 14f },
                    new ComicShot { Name = "A1_T_after_turn_X90", Eye = new Vector3(-2.6f, 1.65f, -3.0f), Yaw = 28f, Pitch = 14f,
                        TurnRoom = "Room_T", TurnAxis = Vector3.right, TurnDegrees = 90f },
                    new ComicShot { Name = "A1_T_after_turn_Z90", Eye = new Vector3(-2.6f, 1.65f, -3.0f), Yaw = 28f, Pitch = 14f,
                        TurnRoom = "Room_T", TurnAxis = Vector3.forward, TurnDegrees = 90f },
                    new ComicShot { Name = "A1_T_wide_before", Eye = new Vector3(2.9f, 1.65f, -3.2f), Yaw = -38f, Pitch = 22f },
                    new ComicShot { Name = "A1_T_wide_after_Z90", Eye = new Vector3(2.9f, 1.65f, -3.2f), Yaw = -38f, Pitch = 22f,
                        TurnRoom = "Room_T", TurnAxis = Vector3.forward, TurnDegrees = -90f },
                    new ComicShot { Name = "A1_E_overview_G1", Eye = new Vector3(-2.6f, 1.65f, -17.3f), Yaw = 22f, Pitch = 6f },
                    new ComicShot { Name = "A1_E_door_open", Eye = new Vector3(-0.6f, 1.55f, -15.6f), Yaw = 8f, Pitch = 6f },
                    new ComicShot { Name = "A1_E_door_closed", Eye = new Vector3(-0.6f, 1.55f, -15.6f), Yaw = 8f, Pitch = 6f,
                        Closed = new[] { "Socket_E_01" } },
                    new ComicShot { Name = "A1_X_door_closed_G2", Eye = new Vector3(0.4f, 1.55f, 15.6f), Yaw = 180f, Pitch = 6f },
                    new ComicShot { Name = "A1_X_overview", Eye = new Vector3(-2.4f, 1.65f, 11.0f), Yaw = 32f, Pitch = 6f },
                };
            return new[]
            {
                new ComicShot { Name = "1_H_overview_G1", Eye = new Vector3(-3.3f, 1.65f, -3.4f), Yaw = 58f, Pitch = 6f },
                new ComicShot { Name = "2_P_door_wall_G2", Eye = new Vector3(12f, 1.55f, -2.2f), Yaw = 0f, Pitch = 8f },
                new ComicShot { Name = "3_P_overview", Eye = new Vector3(9.0f, 1.65f, 3.0f), Yaw = 128f, Pitch = 8f },
                new ComicShot { Name = "4_X_overview", Eye = new Vector3(9.0f, 1.65f, 15.0f), Yaw = 135f, Pitch = 9f },
                new ComicShot { Name = "5_P_after_fold", Eye = new Vector3(12f, 1.55f, -2.2f), Yaw = 0f, Pitch = 8f,
                    Folded = new[] { "Socket_X_f1", "Socket_P_f2" } },
                new ComicShot { Name = "6_H_bench_window", Eye = new Vector3(-0.4f, 1.65f, -2.2f), Yaw = 68f, Pitch = 10f },
                new ComicShot { Name = "7_H_fold_panel", Eye = new Vector3(-0.8f, 1.6f, 0.6f), Yaw = -100f, Pitch = 4f },
                new ComicShot { Name = "8_X_exit_furniture", Eye = new Vector3(11.0f, 1.65f, 8.9f), Yaw = 60f, Pitch = 10f },
            };
        }

        public static readonly ComicShot[] Shots =
        {
            // G_1 analogue: Room_H from the south wall, west fold door left, east window right, the shaft in front.
            new ComicShot { Name = "1_H_overview", Eye = new Vector3(0f, 1.65f, -3.6f), Yaw = 0f, Pitch = 6f },
            // G_2 analogue: Room_P's north wall face-on, the window (left) and the fold door P_f2 (right).
            new ComicShot { Name = "2_P_door_wall", Eye = new Vector3(12f, 1.5f, -3.0f), Yaw = 0f, Pitch = 6f },
            // Room_X overview: the EXIT pad, the shaft, the north fold door.
            new ComicShot { Name = "3_X_overview", Eye = new Vector3(15.3f, 1.65f, 8.7f), Yaw = -38f, Pitch = 6f },
            // After FOLD: X_f1 and P_f2 folded to each other (the state the RoomGraph shows when the fold commits).
            new ComicShot { Name = "4_X_after_fold", Eye = new Vector3(13.2f, 1.65f, 10.2f), Yaw = -15f, Pitch = 2f,
                Folded = new[] { "Socket_X_f1", "Socket_P_f2" } },
            // Out of Room_H's east window, past Room_P's north-west corner: the flat desert and sky.
            new ComicShot { Name = "6_H_window_out", Eye = new Vector3(2.6f, 1.65f, -3.0f), Yaw = 30f, Pitch = 4f },
            new ComicShot { Name = "7_H_shadow_check", Eye = new Vector3(1.6f, 1.65f, 2.4f), Yaw = -128f, Pitch = -16f,
                Crate = new Vector3(-2.7f, 0f, -1.4f) },
            new ComicShot { Name = "5_P_after_fold", Eye = new Vector3(12f, 1.5f, -3.0f), Yaw = 0f, Pitch = 6f,
                Folded = new[] { "Socket_X_f1", "Socket_P_f2" } },
        };

        public static void CaptureBatch()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string Arg(string key, string fallback)
                {
                    int i = Array.IndexOf(args, key);
                    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
                }
                string style = Arg("-comicStyle", ComicLevelStyle.StyleName);
                string shotsDir = Arg("-comicShotsDir", null);
                // -comicLevel a,b,c with -comicShotsDir <dir> (shots in <dir>/<levelId>.json, images in <out>/<levelId>/)
                foreach (string level in Arg("-comicLevel", DefaultLevel).Split(','))
                {
                    if (!args.Contains("-comicNoGenerate")) GenerateOne(level, true, style);
                    string shotFile = shotsDir != null ? Path.Combine(shotsDir, level + ".json") : Arg("-comicShots", null);
                    ComicShot[] shots = shotFile != null ? LoadShots(shotFile) : ShotsFor(level, style);
                    string outDir = Arg("-captureOut", "Screenshots/c3_comic_unity");
                    if (shotsDir != null) outDir = Path.Combine(outDir, level);
                    Run(outDir, !args.Contains("-comicNoPerf"), level, shots);
                }
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        [Serializable]
        sealed class ShotFile { public ShotData[] shots; }

        [Serializable]
        sealed class ShotData
        {
            public string name;
            public Vector3 eye;
            public float yaw, pitch;
            public string[] folded, opened, closed, cutProgress, foldGlow;
            public string turnRoom;
            public Vector3 turnAxis;
            public float turnDegrees;
        }

        /// <summary>Shots from a JSON file: {"shots": [{"name", "eye": {x,y,z}, "yaw", "pitch", "opened": ["Socket_X@0.5"], ...}]}.</summary>
        public static ComicShot[] LoadShots(string path)
        {
            var file = JsonUtility.FromJson<ShotFile>(File.ReadAllText(path));
            return file.shots.Select(d => new ComicShot
            {
                Name = d.name, Eye = d.eye, Yaw = d.yaw, Pitch = d.pitch,
                Folded = d.folded != null && d.folded.Length > 0 ? d.folded : null,
                Opened = d.opened, Closed = d.closed, CutProgress = d.cutProgress, FoldGlow = d.foldGlow,
                TurnRoom = string.IsNullOrEmpty(d.turnRoom) ? null : d.turnRoom, TurnAxis = d.turnAxis, TurnDegrees = d.turnDegrees,
            }).ToArray();
        }

        /// <summary>Generates one level's scene with the comic style (the env override is set for this process).</summary>
        /// <param name="comic">false: the level's normal style (fingerprint baseline), the override is cleared.</param>
        public static string GenerateOne(string levelId, bool comic = true, string style = ComicLevelStyle.StyleName)
        {
            string current = Environment.GetEnvironmentVariable(LevelPresentationBuilder.StyleOverrideVariable);
            if (!comic) Environment.SetEnvironmentVariable(LevelPresentationBuilder.StyleOverrideVariable, null);
            else if (LevelPresentationBuilder.StyleOverride(levelId) == null)
                Environment.SetEnvironmentVariable(LevelPresentationBuilder.StyleOverrideVariable,
                    (string.IsNullOrEmpty(current) ? "" : current + ",") + levelId + "=" + style);
            Type gen = typeof(LevelSceneGenerator);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var shared = new LevelGameplayBuilder.SharedAssets
            {
                PlayerPrefab = (GameObject)gen.GetMethod("GeneratePlayerPrefab", flags).Invoke(null, null),
                HudPanelSettings = (UnityEngine.UIElements.PanelSettings)gen.GetMethod("GetOrCreatePanelSettings", flags).Invoke(null, null),
                HudUxml = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(LevelSceneGenerator.HudUxmlPath),
            };
            Func<string, ILevelStyle> styleFor = LevelPresentationBuilder.LoadStyles();
            string json = $"{LevelSceneGenerator.LevelsFolder}/{levelId}.json";
            string scene = (string)gen.GetMethod("GenerateScene", flags).Invoke(null, new object[] { json, shared, styleFor });
            AssetDatabase.SaveAssets();
            Debug.Log($"[ComicCapture] generated {scene} with style {styleFor(levelId).Name}");
            return scene;
        }

        public static void Run(string folder, bool perf, string level = DefaultLevel, ComicShot[] shots = null)
        {
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(ArtCapture.ScenePathOf(level), OpenSceneMode.Single);
            // edit mode: no Start(), so pose every comic door once (membrane / vestibule drawing follows the pose)
            foreach (var d in UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.ComicDoorLeaves>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                d.SetOpen(d.Openness);
            StartBeams();
            foreach (ComicShot shot in shots ?? Shots)
            {
                using (new FoldScope(shot.Folded))
                using (new CrateScope(shot.Crate))
                using (new TurnScope(shot.TurnRoom, shot.TurnAxis, shot.TurnDegrees))
                using (new DoorScope(shot.Opened, shot.Closed))
                using (new PaperScope(shot.CutProgress, shot.FoldGlow))
                {
                    var s = new ArtCapture.Shot { Name = shot.Name, Level = level, Eye = shot.Eye, Yaw = shot.Yaw, Pitch = shot.Pitch };
                    ArtCapture.Render(s, Path.Combine(folder, shot.Name + ".png"));
                    if (perf && shot.Folded == null && shot.Crate == null && shot.TurnRoom == null) TimeShot(shot);
                }
            }
        }

        /// <summary>
        /// Light-beam levels in edit mode: runs the graph's Awake, the beam system's Start and the comic shaft's Start
        /// (reflection), so the level-start beam is traced and drawn for the shots. The scene is not saved afterwards.
        /// </summary>
        static void StartBeams()
        {
            var system = UnityEngine.Object.FindAnyObjectByType<NullSpace.Puzzles.LightBeamSystem>();
            if (system == null) return;
            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            try
            {
                var graph = UnityEngine.Object.FindAnyObjectByType<RoomGraphManager>();
                graph.GetType().GetMethod("Awake", f)?.Invoke(graph, null);
                Physics.SyncTransforms();
                system.GetType().GetMethod("Start", f)?.Invoke(system, null);
                var shaft = system.GetComponent<NullSpace.Rendering.ComicBeamShaft>();
                if (shaft != null) shaft.GetType().GetMethod("Start", f)?.Invoke(shaft, null);
                Debug.Log($"[ComicCapture] beams traced in edit mode: {system.Traces.Count} traces, {(shaft != null ? shaft.ShaftCount : -1)} comic shafts");
            }
            catch (Exception e) { Debug.LogWarning($"[ComicCapture] edit-mode beam start failed: {e}"); }
        }

        /// <summary>Shows sockets in the folded state the way RoomGraphManager.ApplyMembrane does (renderers only).</summary>
        sealed class FoldScope : IDisposable
        {
            readonly List<(Renderer r, bool enabled, Material mat)> m_Kept = new List<(Renderer, bool, Material)>();

            public FoldScope(string[] sockets)
            {
                if (sockets == null) return;
                Material open = AssetDatabase.LoadAssetAtPath<Material>($"{GreyboxLevelStyle.MaterialsFolder}/{ComicLevelStyle.MaterialPrefix}MembraneOpen.mat");
                foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    foreach (string id in sockets)
                    {
                        string n = r.gameObject.name;
                        bool panel = n == $"FoldPanel_{id}" || n.StartsWith($"FoldPanel_{id}_", StringComparison.Ordinal);
                        bool frame = n.StartsWith($"FoldFrame_{id}_", StringComparison.Ordinal);
                        bool film = n == $"Membrane_{id}" && r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.GeometryName;
                        if (!panel && !frame && !film) continue;
                        m_Kept.Add((r, r.enabled, r.sharedMaterial));
                        r.enabled = !panel;
                        if (film && open != null) r.sharedMaterial = open;
                    }
            }

            public void Dispose()
            {
                foreach (var (r, enabled, mat) in m_Kept)
                {
                    r.enabled = enabled;
                    r.sharedMaterial = mat;
                }
            }
        }

        /// <summary>Poses comic door leaves for a shot ("Socket_X" = open, "Socket_X@0.4" = that far open).</summary>
        sealed class DoorScope : IDisposable
        {
            readonly List<(NullSpace.Rendering.ComicDoorLeaves d, float k)> m_Kept = new List<(NullSpace.Rendering.ComicDoorLeaves, float)>();

            public DoorScope(string[] opened, string[] closed)
            {
                var doors = UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.ComicDoorLeaves>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                void Pose(string spec, float k)
                {
                    string id = spec;
                    int at = spec.IndexOf('@');
                    if (at >= 0) { id = spec.Substring(0, at); k = float.Parse(spec.Substring(at + 1), System.Globalization.CultureInfo.InvariantCulture); }
                    foreach (var d in doors)
                        if (d.socketId == id) { m_Kept.Add((d, d.Openness)); d.SetOpen(k); }
                }
                foreach (string spec in opened ?? Array.Empty<string>()) Pose(spec, 1f);
                foreach (string spec in closed ?? Array.Empty<string>()) Pose(spec, 0f);
            }

            public void Dispose()
            {
                foreach (var (d, k) in m_Kept) d.SetOpen(k);
            }
        }

        /// <summary>Poses comic cut sheets (ComicCutProgress) and fold beam rims (ComicFoldGlow) for a shot ("Socket_X@k").</summary>
        sealed class PaperScope : IDisposable
        {
            readonly List<NullSpace.Rendering.ComicCutProgress> m_Cuts = new List<NullSpace.Rendering.ComicCutProgress>();
            readonly List<NullSpace.Rendering.ComicFoldGlow> m_Glows = new List<NullSpace.Rendering.ComicFoldGlow>();

            static (string id, float k) Parse(string spec)
            {
                int at = spec.IndexOf('@');
                return at < 0 ? (spec, 1f) : (spec.Substring(0, at), float.Parse(spec.Substring(at + 1), System.Globalization.CultureInfo.InvariantCulture));
            }

            public PaperScope(string[] cuts, string[] glows)
            {
                foreach (string spec in cuts ?? Array.Empty<string>())
                {
                    var (id, k) = Parse(spec);
                    foreach (var c in UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.ComicCutProgress>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (c.socketId == id) { c.Apply(k, k > 0f && k < 1f ? 0.07f : 0f); m_Cuts.Add(c); }
                }
                foreach (string spec in glows ?? Array.Empty<string>())
                {
                    var (id, k) = Parse(spec);
                    foreach (var g in UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.ComicFoldGlow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (g.socketId == id) { g.Pose(Mathf.Max(k, NullSpace.Rendering.ComicFoldGlow.SteadyAlpha), k > 0.5f ? k : 0f); m_Glows.Add(g); }
                }
            }

            public void Dispose()
            {
                foreach (var c in m_Cuts) c.Apply(0f, 0f);
                foreach (var g in m_Glows) g.Pose(0f, 0f);
            }
        }

        sealed class TurnScope : IDisposable
        {
            readonly Transform m_Root;
            readonly Vector3 m_Position;
            readonly Quaternion m_Rotation;

            public TurnScope(string roomId, Vector3 axis, float degrees)
            {
                if (string.IsNullOrEmpty(roomId)) return;
                m_Root = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Select(r => r.transform).FirstOrDefault(t => t.name == roomId);
                if (m_Root == null) return;
                m_Position = m_Root.position;
                m_Rotation = m_Root.rotation;
                Transform pivot = m_Root.Find(GreyboxRoomBuilder.RotationPivotName);
                m_Root.RotateAround(pivot != null ? pivot.position : m_Root.position, axis, degrees);
            }

            public void Dispose()
            {
                if (m_Root != null) m_Root.SetPositionAndRotation(m_Position, m_Rotation);
            }
        }

        sealed class CrateScope : IDisposable
        {
            readonly GameObject m_Crate;

            public CrateScope(Vector3? bottom)
            {
                if (!bottom.HasValue) return;
                m_Crate = new GameObject("CaptureOnlyCrate");
                m_Crate.transform.position = bottom.Value + Vector3.up * 0.5f;
                m_Crate.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
                m_Crate.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                m_Crate.AddComponent<MeshRenderer>().sharedMaterial =
                    AssetDatabase.LoadAssetAtPath<Material>($"{GreyboxLevelStyle.MaterialsFolder}/{ComicLevelStyle.MaterialPrefix}Crate.mat");
            }

            public void Dispose()
            {
                if (m_Crate != null) UnityEngine.Object.DestroyImmediate(m_Crate);
            }
        }

        static void TimeShot(ComicShot shot)
        {
            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
            Vector3 p0 = player.transform.position;
            Quaternion r0 = player.transform.rotation;
            player.transform.SetPositionAndRotation(shot.Eye, Quaternion.Euler(-shot.Pitch, shot.Yaw, 0f));
            try
            {
                foreach (var (w, h) in new[] { (1920, 1080), (2880, 1864) })
                {
                    var rounds = new List<double>();
                    var all = new List<double>();
                    for (int round = 0; round < 5; round++) rounds.Add(MedianFrameMs(player, w, h, all));
                    rounds.Sort();
                    all.Sort();
                    double p95 = all[Mathf.Min(all.Count - 1, (int)Math.Ceiling(all.Count * 0.95) - 1)];
                    Debug.Log($"[ComicCapture] perf {shot.Name} {w}x{h} medianMs={rounds[rounds.Count / 2]:F2} p95Ms={p95:F2} maxMs={all[all.Count - 1]:F2} (rounds {string.Join(" ", rounds.Select(x => x.ToString("F2")))})");
                }
            }
            finally { player.transform.SetPositionAndRotation(p0, r0); }
        }

        static double MedianFrameMs(Camera source, int width, int height, List<double> allSamples = null)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            RenderTexture previous = source.targetTexture;
            bool enabled = source.enabled;
            source.targetTexture = rt;
            source.enabled = false;
            try
            {
                for (int i = 0; i < 8; i++) RenderAndSync(source, rt);
                const int frames = 40;
                var samples = new List<double>(frames);
                var watch = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < frames; i++)
                {
                    watch.Restart();
                    RenderAndSync(source, rt);
                    samples.Add(watch.Elapsed.TotalMilliseconds);
                }
                allSamples?.AddRange(samples);
                samples.Sort();
                return samples[frames / 2];
            }
            finally
            {
                source.targetTexture = previous;
                source.enabled = enabled;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        static void RenderAndSync(Camera cam, RenderTexture rt)
        {
            cam.Render();
            AsyncGPUReadback.Request(rt, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion();
        }
    }
}
