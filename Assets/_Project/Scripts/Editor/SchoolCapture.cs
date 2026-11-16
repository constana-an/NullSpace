using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 4 school evidence shots (ArtBible/Chapter4_School_Direction.md §4): regenerates Level_C4_School with its
    /// own style (School_v1 from LevelStyles.json, or NULLSPACE_STYLE_OVERRIDE), traces the level-start light beams in
    /// edit mode and renders fixed shots at 1920 × 1080 (no HUD) with <see cref="ArtCapture.Render"/>.
    /// Room culling is applied as the game would: the room containing the eye is found from the level layout and every
    /// room outside its RoomVisibility set is hidden for the shot (the set is logged; -schoolNoCull draws everything).
    /// CLI: -executeMethod NullSpace.EditorTools.SchoolCapture.CaptureBatch [-schoolLevel &lt;levelId&gt;]
    ///      [-captureOut &lt;dir&gt;] [-schoolShots &lt;shots.json&gt;] [-schoolNoGenerate] [-schoolNoCull]
    /// Shots JSON = ComicCapture.LoadShots format. Run with the Unity lock (Tools/Blender/school/capture.sh takes it).
    /// </summary>
    public static class SchoolCapture
    {
        public const string DefaultLevel = "Level_C4_School";
        public const string DefaultOut = "Screenshots/c4_school/p3";

        /// <summary>Pilot shots (P1d: Room_303, 502, 503, 304, G5, 501), world space.</summary>
        public static readonly ComicCapture.ComicShot[] PilotShots =
        {
            new ComicCapture.ComicShot { Name = "01_303_classroom", Eye = new Vector3(20.3f, 9.65f, 3.0f), Yaw = 245f, Pitch = -6f },
            new ComicCapture.ComicShot { Name = "02_303_desk_close", Eye = new Vector3(16.3f, 9.3f, 0.9f), Yaw = 215f, Pitch = -24f },
            new ComicCapture.ComicShot { Name = "03_303_window_close", Eye = new Vector3(16.0f, 9.65f, -1.8f), Yaw = 172f, Pitch = 2f },
            new ComicCapture.ComicShot { Name = "04_303_podium_board", Eye = new Vector3(16.8f, 9.65f, 0.8f), Yaw = 278f, Pitch = 0f },
            new ComicCapture.ComicShot { Name = "05_303_back_wall", Eye = new Vector3(14.2f, 9.85f, 0.6f), Yaw = 90f, Pitch = 6f },
            new ComicCapture.ComicShot { Name = "06_303_clock_motto", Eye = new Vector3(15.0f, 9.65f, 0.0f), Yaw = 270f, Pitch = 24f },
            new ComicCapture.ComicShot { Name = "07_502_blackboard", Eye = new Vector3(11.7f, 17.65f, 2.7f), Yaw = 252f, Pitch = 3f },
            new ComicCapture.ComicShot { Name = "08_502_south_windows_sun", Eye = new Vector3(11.2f, 17.65f, 1.4f), Yaw = 222f, Pitch = -16f },
            new ComicCapture.ComicShot { Name = "09_502_beam_fold_board", Eye = new Vector3(6.6f, 17.65f, -0.8f), Yaw = 100f, Pitch = 10f },
            new ComicCapture.ComicShot { Name = "10_503_display", Eye = new Vector3(20.2f, 17.65f, 1.8f), Yaw = 248f, Pitch = 2f },
            new ComicCapture.ComicShot { Name = "11_503_podium_stack", Eye = new Vector3(17.5f, 17.65f, -1.5f), Yaw = 70f, Pitch = -4f },
            new ComicCapture.ComicShot { Name = "12_304_red_door", Eye = new Vector3(23.5f, 9.65f, 2.6f), Yaw = 150f, Pitch = 6f },
            new ComicCapture.ComicShot { Name = "13_304_board", Eye = new Vector3(27.5f, 9.65f, 1.5f), Yaw = 265f, Pitch = 0f },
            new ComicCapture.ComicShot { Name = "14_G5_along_gallery", Eye = new Vector3(27.5f, 17.65f, 6.2f), Yaw = 268f, Pitch = 0f },
            new ComicCapture.ComicShot { Name = "15_G5_over_courtyard", Eye = new Vector3(17.0f, 17.65f, 7.1f), Yaw = 8f, Pitch = -30f },
            new ComicCapture.ComicShot { Name = "16_G5_courtyard_framed", Eye = new Vector3(17.0f, 17.65f, 4.8f), Yaw = 4f, Pitch = -6f },
            new ComicCapture.ComicShot { Name = "17_G5_trees_far", Eye = new Vector3(2.0f, 17.65f, 6.6f), Yaw = 300f, Pitch = -8f },
            new ComicCapture.ComicShot { Name = "18_501_slogan", Eye = new Vector3(-1.2f, 17.65f, 0.4f), Yaw = 90f, Pitch = 10f },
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
                string level = Arg("-schoolLevel", DefaultLevel);
                if (!args.Contains("-schoolNoGenerate")) ComicCapture.GenerateOne(level, comic: false);
                string shotFile = Arg("-schoolShots", null);
                ComicCapture.ComicShot[] shots = shotFile != null ? ComicCapture.LoadShots(shotFile) : PilotShots;
                Run(Arg("-captureOut", DefaultOut), level, shots, cull: !args.Contains("-schoolNoCull"));
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void Run(string folder, string level, ComicCapture.ComicShot[] shots, bool cull)
        {
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(ArtCapture.ScenePathOf(level), OpenSceneMode.Single);
            StartBeams();
            LevelLayout layout = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{level}.json"));
            SchoolObjects.ExportLabels(layout);
            var visibility = UnityEngine.Object.FindAnyObjectByType<NullSpace.Rendering.RoomVisibility>();
            RoomShell[] shells = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (ComicCapture.ComicShot shot in shots)
            {
                string room = RoomAt(layout, shot.Eye);
                var hidden = new List<Renderer>();
                if (cull && visibility != null && room != null)
                {
                    NullSpace.Rendering.RoomVisibility.Entry entry = visibility.Entries.FirstOrDefault(e => e.roomId == room);
                    var set = new HashSet<string>(entry?.visible ?? new List<string>()) { room };
                    foreach (RoomShell s in shells)
                        if (!set.Contains(s.RoomId))
                            foreach (Renderer r in s.GetComponentsInChildren<Renderer>(true))
                                if (r.enabled) { r.enabled = false; hidden.Add(r); }
                    Debug.Log($"[SchoolCapture] {shot.Name}: eye in {room}, culling on, visible set ({set.Count}) [{string.Join(", ", set.OrderBy(x => x))}]");
                }
                else Debug.Log($"[SchoolCapture] {shot.Name}: eye in {room ?? "no room"}, culling off");
                try
                {
                    var s = new ArtCapture.Shot { Name = shot.Name, Level = level, Eye = shot.Eye, Yaw = shot.Yaw, Pitch = shot.Pitch };
                    ArtCapture.Render(s, Path.Combine(folder, shot.Name + ".png"));
                }
                finally
                {
                    foreach (Renderer r in hidden) r.enabled = true;
                }
            }
            Debug.Log($"[SchoolCapture] {shots.Length} shots of {level} in {folder}");
        }

        static string RoomAt(LevelLayout layout, Vector3 p)
        {
            foreach (RoomLayout r in layout.rooms)
            {
                Vector3 lo = r.position - new Vector3(r.size.x * 0.5f, 0f, r.size.z * 0.5f);
                Vector3 hi = r.position + new Vector3(r.size.x * 0.5f, r.size.y, r.size.z * 0.5f);
                if (p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z) return r.roomId;
            }
            return null;
        }

        /// <summary>Light-beam levels in edit mode: runs the graph's Awake and the beam system's Start (reflection), so
        /// the level-start beam is traced and drawn for the shots (as ComicCapture). The scene is not saved.</summary>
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
                Debug.Log($"[SchoolCapture] beams traced in edit mode: {system.Traces.Count} traces");
            }
            catch (Exception e) { Debug.LogWarning($"[SchoolCapture] edit-mode beam start failed: {e}"); }
        }
    }
}
