using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 4 school evidence shots (ArtBible/Chapter4_School_Direction.md §4): regenerates Level_C4_School with its
    /// own style (School_v1 from LevelStyles.json, or NULLSPACE_STYLE_OVERRIDE), traces the level-start light beams in
    /// edit mode and renders fixed shots at 1920 × 1080 (no HUD) through <see cref="ComicCapture.Run"/>'s scene / shot
    /// machinery (fold, door and room-turn scopes work the same).
    /// CLI: -executeMethod NullSpace.EditorTools.SchoolCapture.CaptureBatch [-schoolLevel &lt;levelId&gt;]
    ///      [-captureOut &lt;dir&gt;] [-schoolShots &lt;shots.json&gt;] [-schoolNoGenerate] [-schoolPerf]
    /// Shots JSON = ComicCapture.LoadShots format: {"shots": [{"name", "eye": {x,y,z}, "yaw", "pitch", "folded": [...]}]}.
    /// Run with the Unity lock (Tools/Blender/school/capture.sh takes it).
    /// </summary>
    public static class SchoolCapture
    {
        public const string DefaultLevel = "Level_C4_School";
        public const string DefaultOut = "Screenshots/c4_school/p1";

        /// <summary>P1 pilot shots (Room_502, Room_503, Room_G5, Room_304), world space.</summary>
        public static readonly ComicCapture.ComicShot[] PilotShots =
        {
            new ComicCapture.ComicShot { Name = "1_502_blackboard", Eye = new Vector3(11.7f, 17.65f, 2.7f), Yaw = 252f, Pitch = 3f },
            new ComicCapture.ComicShot { Name = "2_502_south_windows_sun", Eye = new Vector3(11.2f, 17.65f, 1.4f), Yaw = 222f, Pitch = -16f },
            new ComicCapture.ComicShot { Name = "3_503_display_board", Eye = new Vector3(20.2f, 17.65f, 1.8f), Yaw = 248f, Pitch = 2f },
            new ComicCapture.ComicShot { Name = "4_G5_along_gallery", Eye = new Vector3(27.5f, 17.65f, 6.2f), Yaw = 268f, Pitch = 0f },
            new ComicCapture.ComicShot { Name = "5_G5_over_courtyard", Eye = new Vector3(17.0f, 17.65f, 7.1f), Yaw = 8f, Pitch = -30f },
            new ComicCapture.ComicShot { Name = "6_502_beam_on_fold_board", Eye = new Vector3(6.6f, 17.65f, -0.8f), Yaw = 100f, Pitch = 10f },
            new ComicCapture.ComicShot { Name = "7_304_red_door", Eye = new Vector3(23.5f, 9.65f, 2.6f), Yaw = 150f, Pitch = 6f },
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
                string outDir = Arg("-captureOut", DefaultOut);
                Directory.CreateDirectory(outDir);
                ComicCapture.Run(outDir, args.Contains("-schoolPerf"), level, shots);
                Debug.Log($"[SchoolCapture] {shots.Length} shots of {level} in {outDir}");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
