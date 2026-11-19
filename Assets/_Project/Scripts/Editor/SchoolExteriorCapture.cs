using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Before / after shots of the chapter 4 exterior polish (<see cref="SchoolExterior"/>): generates Level_C4_School
    /// with the layer off (<see cref="SchoolExterior.DisableEnv"/>), shoots &lt;out&gt;/before, generates it again with
    /// the layer on and shoots &lt;out&gt;/after. Shots JSON: {"shots":[{name, eye, yaw, pitch, roll, lobbyLit, ball}]}
    /// (roll: degrees about the view, for the side-gravity shaft; lobbyLit: pose the lobby sun 0..1; ball: put the
    /// football at this world point first). Culling as SchoolCapture (the eye's room's visible set).
    /// CLI: -executeMethod NullSpace.EditorTools.SchoolExteriorCapture.CaptureBatch -schoolShots f.json -captureOut dir
    ///      [-onlyAfter]. Run under the Unity lock (Tools/Blender/school/capture_exterior.sh).
    /// </summary>
    public static class SchoolExteriorCapture
    {
        [Serializable] sealed class ShotFile { public Shot[] shots; }

        [Serializable]
        sealed class Shot
        {
            public string name;
            public Vector3 eye;
            public float yaw, pitch, roll;
            public float lobbyLit = -1f;
            public Vector3 ball;
            public bool moveBall;
            public bool noCull;
        }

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
                const string level = SchoolCapture.DefaultLevel;
                Shot[] shots = JsonUtility.FromJson<ShotFile>(File.ReadAllText(Arg("-schoolShots", null))).shots;
                string outDir = Arg("-captureOut", "Screenshots/c4_exterior");
                if (!args.Contains("-onlyAfter"))
                {
                    Environment.SetEnvironmentVariable(SchoolExterior.DisableEnv, "1");
                    ComicCapture.GenerateOne(level, comic: false);
                    Run(Path.Combine(outDir, "before"), level, shots);
                }
                Environment.SetEnvironmentVariable(SchoolExterior.DisableEnv, null);
                // the generator cannot save over the scene that is open: start from an empty one
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                ComicCapture.GenerateOne(level, comic: false);
                Run(Path.Combine(outDir, "after"), level, shots);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static void Run(string folder, string level, Shot[] shots)
        {
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(ArtCapture.ScenePathOf(level), OpenSceneMode.Single);
            LevelLayout layout = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{level}.json"));
            var visibility = UnityEngine.Object.FindAnyObjectByType<RoomVisibility>();
            RoomShell[] shells = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var sun = UnityEngine.Object.FindAnyObjectByType<SchoolLobbySun>();
            var ball = UnityEngine.Object.FindAnyObjectByType<SchoolFootball>();
            var rope = UnityEngine.Object.FindAnyObjectByType<SchoolFlagRope>();
            if (rope != null) rope.Pose(3.1f);
            foreach (Shot shot in shots)
            {
                if (sun != null) sun.Apply(Mathf.Max(0f, shot.lobbyLit));
                if (ball != null && shot.moveBall) ball.transform.position = shot.ball;
                string room = RoomAt(layout, shot.eye);
                var hidden = new List<Renderer>();
                if (!shot.noCull && visibility != null && room != null)
                {
                    RoomVisibility.Entry entry = visibility.Entries.FirstOrDefault(e => e.roomId == room);
                    var set = new HashSet<string>(entry?.visible ?? new List<string>()) { room };
                    foreach (RoomShell s in shells)
                        if (!set.Contains(s.RoomId))
                            foreach (Renderer r in s.GetComponentsInChildren<Renderer>(true))
                                if (r.enabled) { r.enabled = false; hidden.Add(r); }
                }
                try
                {
                    Quaternion rot = Quaternion.Euler(-shot.pitch, shot.yaw, 0f);
                    if (Mathf.Abs(shot.roll) > 0.01f) rot = rot * Quaternion.Euler(0f, 0f, shot.roll);
                    ArtCapture.Render(new Pose(shot.eye, rot), Path.Combine(folder, shot.name + ".png"), 1920, 1080, 0f);
                    Debug.Log($"[ExteriorCapture] {folder}/{shot.name} (room {room ?? "-"})");
                }
                finally
                {
                    foreach (Renderer r in hidden) r.enabled = true;
                }
            }
        }

        static string RoomAt(LevelLayout layout, Vector3 p)
        {
            foreach (RoomLayout r in layout.rooms)
            {
                if (r.IsExterior) continue;
                Vector3 lo = r.position - new Vector3(r.size.x * 0.5f, 0f, r.size.z * 0.5f);
                Vector3 hi = r.position + new Vector3(r.size.x * 0.5f, r.size.y, r.size.z * 0.5f);
                if (p.x >= lo.x && p.x <= hi.x && p.y >= lo.y && p.y <= hi.y && p.z >= lo.z && p.z <= hi.z) return r.roomId;
            }
            return null;
        }
    }
}
