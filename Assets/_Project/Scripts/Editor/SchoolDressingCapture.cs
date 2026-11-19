using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Evidence shots for the chapter 4 interior dressing (<see cref="SchoolDressing"/>): the fixed shots of
    /// <see cref="SchoolCapture"/>, then the states a fixed shot cannot show, all in edit mode on the generated scene
    /// (not saved): the 403 light-only glass hatch after it is linked, and the lecture theatre in other poses (its axis
    /// marks re-chosen by <see cref="SchoolAxisMarkings.Refresh"/>).
    /// CLI: -executeMethod NullSpace.EditorTools.SchoolDressingCapture.CaptureBatch -schoolShots &lt;shots.json&gt;
    ///      [-captureOut &lt;dir&gt;] [-schoolNoGenerate]. Run under the Unity lock (Logs/.verify.lock), Editor closed.
    /// </summary>
    public static class SchoolDressingCapture
    {
        const string Level = SchoolCapture.DefaultLevel;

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
                string folder = Arg("-captureOut", "Screenshots/c4_interiors");
                if (!args.Contains("-schoolNoGenerate")) ComicCapture.GenerateOne(Level, comic: false);
                string shotFile = Arg("-schoolShots", null);
                if (shotFile != null) SchoolCapture.Run(folder, Level, ComicCapture.LoadShots(shotFile), cull: true);
                States(folder);
                EditorApplicationExit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplicationExit(1);
            }
        }

        static void EditorApplicationExit(int code) => UnityEditor.EditorApplication.Exit(code);

        static void Shot(string folder, string name, Vector3 eye, Vector3 target)
        {
            Vector3 d = target - eye;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            var s = new ArtCapture.Shot { Name = name, Level = Level, Eye = eye, Yaw = yaw, Pitch = pitch };
            ArtCapture.Render(s, Path.Combine(folder, name + ".png"));
            Debug.Log($"[SchoolDressingCapture] {name}");
        }

        static void States(string folder)
        {
            // the scene SchoolCapture.Run left open (or open it now)
            if (UnityEngine.Object.FindAnyObjectByType<RoomGraphManager>() == null)
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ArtCapture.ScenePathOf(Level), UnityEditor.SceneManagement.OpenSceneMode.Single);
            Directory.CreateDirectory(folder);

            Mirror(folder);
            Wear(folder);

            // 403: the light-only hatch, sealed (as generated) and linked to 402's ceiling hatch
            var graph = UnityEngine.Object.FindAnyObjectByType<RoomGraphManager>();
            Vector3 hatchEye = new Vector3(16.6f, 12.9f, 0.9f), hatch = new Vector3(16.125f, 12f, 1.6f);
            Shot(folder, "S1_403_hatch_sealed", hatchEye, hatch);
            if (graph.Graph == null)
                graph.GetType().GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(graph, null);
            graph.Graph.Discover("Socket_403_rF");
            graph.Graph.Discover("Socket_402_rC");
            ConnectResult r = graph.TryConnect("Socket_403_rF", "Socket_402_rC");
            Debug.Log($"[SchoolDressingCapture] 403_rF link: {(r.Succeeded ? "ok" : r.Rejection.ToString())}");
            Shot(folder, "S2_403_hatch_linked", hatchEye, hatch);
            Shot(folder, "S3_403_hatch_linked_wide", new Vector3(17.8f, 13.55f, 0f), hatch);

            // lecture theatre: identity pose (rows upright), one turn about X, the level's start pose
            RoomShell lt = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .First(s => s.RoomId == "Room_LT");
            var marks = lt.GetComponent<SchoolAxisMarkings>();
            Vector3 eye = new Vector3(27.6f, 1.6f, 1.2f);
            (string name, RoomPose pose)[] poses =
            {
                ("S4_LT_pose_identity", RoomPose.FromRotation(Quaternion.identity)),
                ("S5_LT_pose_Xminus", RoomPose.FromTurns(new[] { (RotationAxis.X, -1) })),
                ("S6_LT_pose_Zplus", RoomPose.FromTurns(new[] { (RotationAxis.Z, 1) })),
            };
            foreach (var (name, pose) in poses)
            {
                lt.PlaceSavedPose(pose.Index, 0);
                Physics.SyncTransforms();
                marks.Refresh();
                Shot(folder, name + "_a", eye, new Vector3(24.2f, 2.6f, -2.6f));
                Shot(folder, name + "_b", new Vector3(24.2f, 1.6f, -1.6f), new Vector3(26.6f, 3.0f, 3.0f));
            }
            lt.ResetPose();
            marks.Refresh();
        }

        /// <summary>A viewer camera like ArtCapture's (copy of the player camera, 16:9) at a shot pose.</summary>
        static Camera Viewer(Vector3 eye, Vector3 target)
        {
            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
            var cam = new GameObject("MirrorViewer").AddComponent<Camera>();
            cam.CopyFrom(player);
            cam.enabled = false;
            cam.aspect = 16f / 9f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
            return cam;
        }

        /// <summary>T5 mirror: shots with the planar reflection rendered for the shot's eye, and its cost
        /// (median of 40 renders, GPU-synced): the reflection at 960 × 540 against a full 1920 × 1080 view.</summary>
        static void Mirror(string folder)
        {
            var mirror = UnityEngine.Object.FindAnyObjectByType<PlanarMirror>(FindObjectsInactive.Include);
            if (mirror == null) { Debug.LogWarning("[SchoolDressingCapture] no PlanarMirror"); return; }
            (string name, Vector3 eye, Vector3 target)[] shots =
            {
                ("12_T5_washroom", new Vector3(30.5f, 17.6f, 7.1f), new Vector3(32.8f, 16.9f, 4.7f)),
                ("13_T5_trough", new Vector3(31.6f, 17.5f, 6.9f), new Vector3(32.3f, 16.8f, 4.6f)),
                ("M1_T5_mirror_front", new Vector3(32.2f, 17.62f, 6.6f), new Vector3(32.2f, 17.4f, 4.5f)),
                ("M2_T5_mirror_from_door", new Vector3(30.4f, 17.62f, 6.0f), new Vector3(32.6f, 17.5f, 4.5f)),
            };
            foreach (var (name, eye, target) in shots)
            {
                Camera viewer = Viewer(eye, target);
                try
                {
                    mirror.RenderFor(viewer, 960, 540);
                    Shot(folder, name, eye, target);
                    if (name == "M1_T5_mirror_front") Cost(mirror, viewer);
                }
                finally { UnityEngine.Object.DestroyImmediate(viewer.gameObject); }
            }
        }

        static void Cost(PlanarMirror mirror, Camera viewer)
        {
            double Median(Action render, RenderTexture rt)
            {
                for (int i = 0; i < 8; i++) { render(); AsyncGPUReadback.Request(rt, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion(); }
                var samples = new List<double>();
                var watch = new System.Diagnostics.Stopwatch();
                for (int i = 0; i < 40; i++)
                {
                    watch.Restart();
                    render();
                    AsyncGPUReadback.Request(rt, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion();
                    samples.Add(watch.Elapsed.TotalMilliseconds);
                }
                samples.Sort();
                return samples[samples.Count / 2];
            }
            double reflection = Median(() => mirror.RenderFor(viewer, 960, 540), mirror.Texture);
            var full = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            viewer.targetTexture = full;
            double view = Median(() => viewer.Render(), full);
            viewer.targetTexture = null;
            full.Release();
            UnityEngine.Object.DestroyImmediate(full);
            Debug.Log($"[SchoolDressingCapture] mirror cost (Editor, batch, GPU-synced medians): reflection 960x540 {reflection:F2} ms, " +
                      $"player view 1920x1080 {view:F2} ms, ratio {reflection / view:P0}");
        }

        /// <summary>Wear marks from about 3 m (desk 501 W03, the 501 podium step).</summary>
        static void Wear(string folder)
        {
            Shot(folder, "W1_501_desk_3m", new Vector3(2.55f, 17.65f, 3.2f), new Vector3(-0.25f, 16.75f, 2.0f));
            Shot(folder, "W2_501_podium_3m", new Vector3(0.05f, 17.65f, 1.3f), new Vector3(-2.85f, 16.2f, 0.0f));
            Shot(folder, "02_501_desk_close", new Vector3(0.6f, 17.35f, 1.4f), new Vector3(-0.25f, 16.72f, 2.0f));
            Shot(folder, "03_501_podium_wear", new Vector3(-1.7f, 17.1f, 0.9f), new Vector3(-2.85f, 16.2f, 0.1f));
        }
    }
}
