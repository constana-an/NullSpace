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
                // -captureSet proto (default: the five S1 shots) | levels (01–03) | all | ending (S10A K1–K3, Level 06)
                string set = Arg("-captureSet", "proto");
                if (set == "ending")
                {
                    CaptureEnding(folder);
                    EditorApplication.Exit(0);
                    return;
                }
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

        // ------------------------------------------------------------------------------------------ S10A ending keyframes

        public const string EndingLevel = "Level_06_Outside";
        /// <summary>
        /// Where the ending starts in the -autoplay run (EndingDirector Begin log: feet on the facade at the trigger line,
        /// Up = +X, heading +Y up the facade). A player who walked the path would stand at z ≈ 28.5 instead; same frames.
        /// </summary>
        public static readonly Vector3 EndingFeet = new Vector3(2.01f, 19.95f, 18.02f);
        public static readonly Vector3 EndingUp = Vector3.right, EndingHeading = Vector3.up;
        const float EyeHeight = 1.65f;

        /// <summary>
        /// The crane pose of <see cref="NullSpace.Puzzles.EndingDirector"/> at normalised time <paramref name="x"/>: calls
        /// <see cref="NullSpace.Puzzles.EndingDirector.CranePose"/> with the start the director records at Begin (camera
        /// at the eye, rotation = the player's view along <paramref name="heading"/>, focus = the feet), so the art capture
        /// and the tests can never drift from the game.
        /// </summary>
        public static Pose EndingPose(Vector3 feet, Vector3 up, Vector3 heading, float x) =>
            NullSpace.Puzzles.EndingDirector.CranePose(feet + up * EyeHeight, Quaternion.LookRotation(heading, up), feet, up,
                heading, x, out _);

        /// <summary>The ending camera's vertical FOV at <paramref name="x"/>, starting from the player's FOV (default 75).</summary>
        public static float EndingFieldOfView(float x, float startFieldOfView = 75f) =>
            NullSpace.Puzzles.EndingDirector.CraneFieldOfView(startFieldOfView, x);

        /// <summary>Normalised ending time at which the camera is <paramref name="distance"/> from its start.</summary>
        public static float EndingTimeAt(float distance)
        {
            float target = Mathf.Clamp01(distance / NullSpace.Puzzles.EndingDirector.PullBackDistance), lo = 0f, hi = 1f;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (mid * mid * (3f - 2f * mid) < target) lo = mid;
                else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        /// <summary>S10A K1–K3 (contract §3) plus two overview frames, into <c>S10A_*.png</c>; logs the building's LOD per shot.</summary>
        static void CaptureEnding(string folder)
        {
            EditorSceneManager.OpenScene(ScenePathOf(EndingLevel), OpenSceneMode.Single);
            // K1: in front of the gatehouse at the foot of the path, looking up it with the sky ahead (t = 0).
            Vector3 k1Feet = new Vector3(2.01f, 0.6f, 28.5f);
            Vector3 k1Look = (EndingHeading * Mathf.Cos(22f * Mathf.Deg2Rad) + EndingUp * Mathf.Sin(22f * Mathf.Deg2Rad)).normalized;
            float k2 = EndingTimeAt(100f), k2b = EndingTimeAt(200f);
            var shots = new List<(string name, Pose pose, float fov)>
            {
                ("S10A_K1_gatehouse_path", new Pose(k1Feet + EndingUp * EyeHeight, Quaternion.LookRotation(k1Look, EndingUp)), 75f),
                ("S10A_K2_pullback_100m", EndingPose(EndingFeet, EndingUp, EndingHeading, k2), EndingFieldOfView(k2)),
                ("S10A_K2b_pullback_200m", EndingPose(EndingFeet, EndingUp, EndingHeading, k2b), EndingFieldOfView(k2b)),
                ("S10A_K3_end_300m", EndingPose(EndingFeet, EndingUp, EndingHeading, 1f), EndingFieldOfView(1f)),
                ("S10A_K0_pullback_aim", EndingPose(EndingFeet, EndingUp, EndingHeading, 1.5f / 8.5f), EndingFieldOfView(1.5f / 8.5f)),
                // Lead condition (1): window views from inside the cube (Levels_v0.2 §6.6 step 5): V's north window onto
                // the notch, facade and O_01; H's east window towards V.
                ("S10A_V_north_window", new Pose(new Vector3(9.6f, 1.65f, -1.6f), Quaternion.Euler(-6f, -14f, 0f)), 75f),
                ("S10A_H_east_window", new Pose(new Vector3(-2.5f, 1.65f, -0.5f), Quaternion.Euler(-4f, 80f, 0f)), 75f),
            };
            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
            float playerFov = player.fieldOfView;
            try
            {
                foreach (var (name, pose, fov) in shots)
                {
                    player.fieldOfView = fov; // Render / LogLod / LogFrameCost copy the player camera
                    LogLod(name, pose.position);
                    Render(pose, Path.Combine(folder, name + ".png"), Width, Height, 2000f);
                    LogFrameCost(name, pose);
                    LogBuildingOnScreen(name, pose, fov);
                }
            }
            finally
            {
                player.fieldOfView = playerFov;
            }
        }

        /// <summary>Screen-space size of the building cube (its 8 corners projected) at 1920 × 1080.</summary>
        static void LogBuildingOnScreen(string name, Pose pose, float fov)
        {
            LODGroup g = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).FirstOrDefault(l => l.name == ArtExteriorBuilding.BuildingName);
            if (g == null) return;
            Bounds b = g.GetLODs()[1].renderers[0].bounds;
            var go = new GameObject("ArtCaptureProject");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = fov;
                cam.aspect = Width / (float)Height;
                cam.farClipPlane = 2000f;
                go.transform.SetPositionAndRotation(pose.position, pose.rotation);
                float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 v = cam.WorldToViewportPoint(c);
                    x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y);
                }
                Debug.Log($"[ArtCapture] {name}: fov {fov:0.0}, building bbox on screen {(x1 - x0) * Width:0} × {(y1 - y0) * Height:0} px " +
                          $"({(y1 - y0) * 100f:0}% of height), viewport x {x0:0.00}..{x1:0.00} y {y0:0.00}..{y1:0.00}, " +
                          $"distance to focus {Vector3.Distance(pose.position, EndingFeet):0.0} m, camera up·Y {Vector3.Dot(pose.rotation * Vector3.up, Vector3.up):0.000}, right·Y {Vector3.Dot(pose.rotation * Vector3.right, Vector3.up):0.000}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// ArtBible §12: what the frame submits — renderers whose bounds meet the view frustum (LOD groups counted at the
        /// level the camera selects), their triangles and materials, plus the editor's render stats for the last render.
        /// </summary>
        static void LogFrameCost(string name, Pose pose)
        {
            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
            var go = new GameObject("ArtCaptureFrustum");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.CopyFrom(player);
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, 2000f);
                cam.aspect = Width / (float)Height;
                go.transform.SetPositionAndRotation(pose.position, pose.rotation);
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
                var hidden = new HashSet<Renderer>();
                foreach (LODGroup g in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
                {
                    LOD[] lods = g.GetLODs();
                    float d = Vector3.Distance(pose.position, g.transform.TransformPoint(g.localReferencePoint));
                    float rel = g.size / (d * 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * QualitySettings.lodBias;
                    int active = -1;
                    for (int i = 0; i < lods.Length; i++) if (rel >= lods[i].screenRelativeTransitionHeight) { active = i; break; }
                    for (int i = 0; i < lods.Length; i++)
                        if (i != active) foreach (Renderer r in lods[i].renderers) hidden.Add(r);
                }
                int renderers = 0, triangles = 0, subMeshes = 0;
                var materials = new HashSet<Material>();
                foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || hidden.Contains(r)) continue;
                    if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    var f = r.GetComponent<MeshFilter>();
                    if (f == null || f.sharedMesh == null) continue;
                    renderers++;
                    subMeshes += f.sharedMesh.subMeshCount;
                    for (int i = 0; i < f.sharedMesh.subMeshCount; i++) triangles += (int)(f.sharedMesh.GetIndexCount(i) / 3);
                    foreach (Material m in r.sharedMaterials) if (m != null) materials.Add(m);
                }
                Debug.Log($"[ArtCapture] {name}: in frustum {renderers} renderers, {subMeshes} sub-meshes (≈ draws before batching), " +
                          $"{materials.Count} materials (≈ SetPass upper bound for the opaque pass), {triangles} triangles; " +
                          $"editor stats: setPass {UnityStats.setPassCalls}, batches {UnityStats.batches}, triangles {UnityStats.triangles}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void LogLod(string name, Vector3 eye)
        {
            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
            foreach (LODGroup g in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                Vector3 reference = g.transform.TransformPoint(g.localReferencePoint);
                float d = Vector3.Distance(eye, reference);
                float rel = g.size / (d * 2f * Mathf.Tan(player.fieldOfView * 0.5f * Mathf.Deg2Rad));
                LOD[] lods = g.GetLODs();
                float biased = rel * QualitySettings.lodBias;
                int level = biased >= lods[0].screenRelativeTransitionHeight ? 0 : biased >= lods[lods.Length - 1].screenRelativeTransitionHeight ? 1 : -1;
                Debug.Log($"[ArtCapture] {name}: {g.name} distance {d:0.0} m, fov {player.fieldOfView:0}, relative height {rel:0.0000} " +
                          $"× lodBias {QualitySettings.lodBias} = {biased:0.0000} → LOD{level}");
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

        public static void Render(Shot shot, string path, int width = Width, int height = Height) =>
            Render(shot, new Pose(shot.Eye, Quaternion.Euler(-shot.Pitch, shot.Yaw, 0f)), path, width, height, 0f);

        public static void Render(Pose pose, string path, int width, int height, float farClip) =>
            Render(new Shot(), pose, path, width, height, farClip);

        static void Render(Shot shot, Pose pose, string path, int width, int height, float farClip)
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
                go.transform.SetPositionAndRotation(pose.position, pose.rotation);
                if (farClip > 0f) cam.farClipPlane = Mathf.Max(cam.farClipPlane, farClip);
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
