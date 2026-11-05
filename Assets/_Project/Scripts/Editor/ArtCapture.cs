using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Fixed-camera screenshots for the art acceptance (VerticalSlice_v0.2_Plan §4.3 S1–S4, ArtBible_v0.2): the five
    /// shots of S1 rendered off-screen at 1920 × 1080 from the generated Prototype_01 (no HUD), the fixed cameras in
    /// levels 01–03 (<see cref="LevelShots"/>, S6D), plus the outline-width × shadow-colour variants and a short
    /// pan / rotation frame sequence for the flicker check.
    /// CLI: -executeMethod NullSpace.EditorTools.ArtCapture.CaptureBatch -captureOut &lt;dir&gt; [-captureSet proto|levels|all]
    ///      [-captureVariants] [-captureSequence] [-captureLineProbe] [-captureNoGenerate]
    /// Shots only move a camera and (for the mid-rotation shot) the shell transform in the opened scene; nothing is saved.
    /// </summary>
    public static class ArtCapture
    {
        public const string ScenePath = "Assets/_Project/Scenes/Prototype_01.unity";
        const int Width = 1920, Height = 1080;

        public struct Shot
        {
            public string Name;
            /// <summary>Level id of the scene the shot is taken in (default Prototype_01).</summary>
            public string Level;
            public Vector3 Eye;
            public float Yaw, Pitch; // pitch > 0 looks up
            /// <summary>Degrees to turn <see cref="Room"/> (default Room_B) about its axis for the shot (mid-rotation).</summary>
            public float RoomBAngle;
            public string Room;
        }

        /// <summary>The five S1 shots in Prototype_01 (plan §4.3).</summary>
        public static readonly Shot[] Shots =
        {
            new Shot { Name = "1_A_spawn", Eye = new Vector3(-0.4f, 1.65f, -4.5f), Yaw = 8f, Pitch = 4f },
            new Shot { Name = "2_A_window_to_C", Eye = new Vector3(-2.3f, 1.65f, -4.2f), Yaw = 48f, Pitch = 3f },
            new Shot { Name = "3_B_ceiling_door", Eye = new Vector3(0.8f, 1.65f, 17.2f), Yaw = 5f, Pitch = 48f },
            new Shot { Name = "4_B_mid_rotation", Eye = new Vector3(-1.2f, 1.65f, 17.6f), Yaw = 15f, Pitch = 12f, RoomBAngle = 45f },
            new Shot { Name = "5_C_exit", Eye = new Vector3(12.2f, 1.65f, 1.6f), Yaw = -100f, Pitch = -20f },
        };

        /// <summary>Fixed cameras in the demo levels 01–03 (S6D: the style passes must hold there too).</summary>
        public static readonly Shot[] LevelShots =
        {
            new Shot { Name = "L01_1_A_spawn", Level = "Level_01_Entry", Eye = new Vector3(-3.7f, 1.65f, -9.3f), Yaw = 14f, Pitch = 3f },
            new Shot { Name = "L01_2_A_window_to_B", Level = "Level_01_Entry", Eye = new Vector3(-3.9f, 1.65f, -5.0f), Yaw = 36f, Pitch = 5f },
            new Shot { Name = "L01_3_B_exit", Level = "Level_01_Entry", Eye = new Vector3(3.7f, 1.65f, -1.0f), Yaw = -8f, Pitch = -6f },
            new Shot { Name = "L02_1_A_spawn", Level = "Level_02_Rotation", Eye = new Vector3(-2.3f, 1.65f, -3.4f), Yaw = 22f, Pitch = 6f },
            new Shot { Name = "L02_2_R_ceiling_door", Level = "Level_02_Rotation", Eye = new Vector3(0.8f, 1.65f, 13.2f), Yaw = 5f, Pitch = 45f },
            new Shot { Name = "L02_3_R_mid_rotation", Level = "Level_02_Rotation", Eye = new Vector3(-1.2f, 1.65f, 13.6f), Yaw = 15f, Pitch = 12f, RoomBAngle = 45f, Room = "Room_R" },
            new Shot { Name = "L02_4_X_exit", Level = "Level_02_Rotation", Eye = new Vector3(11.0f, 1.65f, 12.9f), Yaw = 38f, Pitch = -14f },
            new Shot { Name = "L03_1_H_window_to_L", Level = "Level_03_Connection", Eye = new Vector3(-3.3f, 1.65f, -3.2f), Yaw = 62f, Pitch = 4f },
            new Shot { Name = "L03_2_L_window_to_X", Level = "Level_03_Connection", Eye = new Vector3(6.4f, 1.65f, -2.3f), Yaw = 14f, Pitch = 4f },
            new Shot { Name = "L03_3_X_exit", Level = "Level_03_Connection", Eye = new Vector3(9.8f, 1.65f, 15.0f), Yaw = 200f, Pitch = -16f },
            // Exterior vista (S6D ②): a diagonal view out of a window past the neighbouring room, and one up through a skylight.
            new Shot { Name = "L03_4_L_window_vista", Level = "Level_03_Connection", Eye = new Vector3(7.0f, 1.65f, 1.8f), Yaw = 50f, Pitch = 8f },
            new Shot { Name = "P6_A_skylight_vista", Eye = new Vector3(0.6f, 1.65f, -5.0f), Yaw = 15f, Pitch = 36f },
        };

        public static string ScenePathOf(string level) =>
            $"Assets/_Project/Scenes/{(string.IsNullOrEmpty(level) ? "Prototype_01" : level)}.unity";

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
                string folder = Arg("-captureOut", "Screenshots/art");
                if (!args.Contains("-captureNoGenerate")) LevelSceneGenerator.GenerateAll();
                Directory.CreateDirectory(folder);
                // -captureSet proto (default: the five S1 shots) | levels (01–03) | all
                string set = Arg("-captureSet", "proto");
                var shots = new List<Shot>();
                if (set != "levels") shots.AddRange(Shots);
                if (set == "levels" || set == "all") shots.AddRange(LevelShots);
                foreach (var group in shots.GroupBy(sh => ScenePathOf(sh.Level)))
                {
                    EditorSceneManager.OpenScene(group.Key, OpenSceneMode.Single);
                    foreach (Shot shot in group) Render(shot, Path.Combine(folder, shot.Name + ".png"));
                }
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                if (args.Contains("-captureVariants"))
                {
                    var settings = AssetDatabase.LoadAssetAtPath<LevelStyleSettings>(ArtLevelStyle.SettingsPath);
                    foreach (float width in new[] { 2.0f, 2.5f })
                    foreach (float violet in new[] { 0f, 1f })
                    {
                        string tag = $"w{width:0.0}_{(violet > 0f ? "violet" : "navy")}";
                        using (new VariantScope(width, violet, settings))
                            foreach (Shot shot in Shots.Where(s => s.Name.StartsWith("1_") || s.Name.StartsWith("2_") || s.Name.StartsWith("5_")))
                                Render(shot, Path.Combine(folder, $"variant_{tag}_{shot.Name}.png"));
                    }
                }

                if (args.Contains("-captureSequence")) Sequences(Path.Combine(folder, "seq"));

                if (args.Contains("-captureLineProbe"))
                {
                    // Outline drawn in pure magenta, so its width can be measured exactly (Tools/ArtAudit/line_width.py).
                    var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ArtLevelStyle.VolumeProfilePath);
                    profile.TryGet(out NullSpaceOutline outline);
                    Color old = outline.color.value;
                    float oldWidth = outline.width.value;
                    foreach (var group in shots.GroupBy(sh => ScenePathOf(sh.Level)))
                    {
                        EditorSceneManager.OpenScene(group.Key, OpenSceneMode.Single);
                        foreach (float w in new[] { 1.5f, 2.0f, 2.5f })
                        {
                            outline.color.Override(Color.magenta);
                            outline.width.Override(w);
                            foreach (Shot shot in group)
                                Render(shot, Path.Combine(folder, $"lineprobe_w{w:0.00}_{shot.Name}.png"));
                        }
                    }
                    outline.color.Override(old);
                    outline.width.Override(oldWidth);
                }
                Debug.Log($"[ArtCapture] wrote shots to {folder}");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Camera pan in A and a full 90° turn of B in 1/60 steps (2 s each) for the flicker review.</summary>
        static void Sequences(string folder)
        {
            Directory.CreateDirectory(folder);
            const int frames = 60;
            for (int i = 0; i < frames; i++)
            {
                float t = i / (frames - 1f);
                Render(new Shot { Name = "pan", Eye = new Vector3(-1.6f, 1.65f, -2.6f + t * 0.6f), Yaw = 20f + t * 50f, Pitch = -2f },
                    Path.Combine(folder, $"pan_{i:000}.png"), 960, 540);
            }
            for (int i = 0; i < frames; i++)
            {
                float t = i / (frames - 1f);
                Render(new Shot { Name = "rot", Eye = new Vector3(-1.2f, 1.65f, 17.6f), Yaw = 15f, Pitch = -12f, RoomBAngle = 90f * t },
                    Path.Combine(folder, $"rot_{i:000}.png"), 960, 540);
            }
        }

        public static void Render(Shot shot, string path, int width = Width, int height = Height)
        {
            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
            string roomId = string.IsNullOrEmpty(shot.Room) ? "Room_B" : shot.Room;
            RoomShell roomB = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).FirstOrDefault(r => r.RoomId == roomId);
            Pose bPose = roomB != null ? new Pose(roomB.transform.position, roomB.transform.rotation) : default;
            if (roomB != null && shot.RoomBAngle != 0f)
                roomB.transform.RotateAround(roomB.PivotWorld, roomB.AxisWorld, shot.RoomBAngle);

            var go = new GameObject("ArtCaptureCamera");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.CopyFrom(player);
                if (Environment.GetCommandLineArgs().Contains("-captureSolidBg"))
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = Color.green; // diagnostics: shows cracks to the background
                }
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;
                go.transform.SetPositionAndRotation(shot.Eye, Quaternion.Euler(-shot.Pitch, shot.Yaw, 0f));
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                cam.targetTexture = rt;
                cam.enabled = false;
                // Two renders: the first warms up volume blending / shadow atlases.
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                if (roomB != null) roomB.transform.SetPositionAndRotation(bPose.position, bPose.rotation);
            }
        }

        /// <summary>Temporarily applies an outline width and shadow target to the generated materials and profile.</summary>
        sealed class VariantScope : IDisposable
        {
            readonly List<(Material mat, Color target, Color shade)> m_Materials = new List<(Material, Color, Color)>();
            readonly NullSpaceOutline m_Outline;
            readonly float m_Width;

            public VariantScope(float width, float violet, LevelStyleSettings settings)
            {
                Color target = Color.Lerp(NullSpacePalette.Navy, NullSpacePalette.NavyViolet, violet);
                foreach (string guid in AssetDatabase.FindAssets("t:Material " + ArtLevelStyle.MaterialPrefix, new[] { GreyboxLevelStyle.MaterialsFolder }))
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (mat == null || !mat.HasProperty("_ShadeTarget")) continue;
                    m_Materials.Add((mat, mat.GetColor("_ShadeTarget"), mat.GetColor("_ShadeColor")));
                    mat.SetColor("_ShadeTarget", target);
                }
                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ArtLevelStyle.VolumeProfilePath);
                profile.TryGet(out m_Outline);
                m_Width = m_Outline.width.value;
                m_Outline.width.Override(width);
            }

            public void Dispose()
            {
                foreach (var (mat, target, shade) in m_Materials)
                {
                    mat.SetColor("_ShadeTarget", target);
                    mat.SetColor("_ShadeColor", shade);
                }
                m_Outline.width.Override(m_Width);
            }
        }
    }
}
