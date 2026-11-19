using System;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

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
    }
}
