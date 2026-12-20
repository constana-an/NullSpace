using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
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

        /// <summary>Doors whose labels used to overlap (playtest 2026-11-12), see <c>-captureSet doorlabels</c>.</summary>
        public static readonly Shot[] DoorLabelShots =
        {
            new Shot { Name = "c2a1_H_north", Level = "Level_C2_A1_BoxOnly", Eye = new Vector3(0f, 1.65f, 0.5f), Yaw = 0f, Pitch = 14f },
            new Shot { Name = "c2a2_H_west", Level = "Level_C2_A2_TwoSizes", Eye = new Vector3(-1.5f, 1.65f, 0f), Yaw = 270f, Pitch = 14f },
            new Shot { Name = "c2a2_R_east", Level = "Level_C2_A2_TwoSizes", Eye = new Vector3(-17f, 1.65f, -0.5f), Yaw = 90f, Pitch = 12f },
            new Shot { Name = "l01_A_south", Level = "Level_01_Entry", Eye = new Vector3(-2.5f, 1.65f, -5f), Yaw = 180f, Pitch = 16f },
        };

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

        /// <summary>One camera of an art brief's shot file (Documentation/ArtBible/Art_Brief_Template.md). With
        /// <see cref="room"/> + <see cref="local"/>, <see cref="eye"/> is in that room's local frame (origin = floor-top
        /// centre) and <see cref="yaw"/> is relative to the room's facing; otherwise world.</summary>
        [Serializable] public sealed class ShotSpec
        {
            public string name, level, room, @ref;
            public string act;     // optional: a chapter 6 act look for this shot (SnowInnActLook: dusk / night / dawn)
            public bool waterRippling; // optional capture state; the default is calm
            public string water;   // optional: chapter 6 pools shown calm at a level for this shot, "Pool_A:0.8[,Pool_B:0.8]"
            public string poses;   // optional: rotatable rooms snapped to a pose for this shot, "Room_T:19[,Room_X:5]" (RoomPose index)
            public bool local;
            public Vector3 eye;
            public float yaw, pitch, roll;
            public bool endingCrane; // use the game's crane pose and lens instead of a free camera
            public float endingTime;
            /// <summary>Optional, with <see cref="room"/>: put that rotatable room at a pose before the shot, as quarter
            /// turns applied in order from upright ("I" = upright, e.g. "X-,Z+" = the ch4 lecture cube's start pose). The
            /// eye is then in the room's unrotated cell frame (origin = the upright floor centre, yaw 0 = +Z), so the
            /// camera stays put while the room turns around it, as in play.</summary>
            public string roomTurns;
            /// <summary>Optional: show chapter 4's zone-lit presentation (light washes, sun dust) as after every zone is lit.</summary>
            public bool zonesLit;
            /// <summary>Optional, with <see cref="room"/>: turn that rotatable room this many degrees about its axis for the
            /// shot (mid-rotation; e.g. 45 = the half-turn view the review 2026-12-08 asks for). Eye stays in world space.</summary>
            public float roomAngle;
            /// <summary>Optional: scene paths (from the scene root, '/' separated, ';' between paths) of inactive objects to
            /// show for this shot only, e.g. a borrowed piece that appears in play after a window is used.</summary>
            public string show;
            /// <summary>Optional: moving platforms put on a stop for this shot only, "Locker13_Door:1[,Id:stop]" (an
            /// opened compartment door). Restored after the shot.</summary>
            public string platforms;
        }

        [Serializable] public sealed class ShotFile { public string level; public int width = 1600, height = 900; public ShotSpec[] shots; }

        /// <summary>-captureShots &lt;file.json&gt;: generates only the levels the file names (one at a time, cache-free),
        /// then renders each shot to &lt;captureOut&gt;/&lt;name&gt;.png. Used by Tools/art_shots.sh for before / after.</summary>
        static void CaptureShotsFile(string file, string folder, bool generate)
        {
            ShotFile f = JsonUtility.FromJson<ShotFile>(File.ReadAllText(file));
            if (f?.shots == null || f.shots.Length == 0) throw new InvalidDataException($"[ArtCapture] {file}: no shots");
            Directory.CreateDirectory(folder);
            foreach (IGrouping<string, ShotSpec> group in f.shots.GroupBy(s => string.IsNullOrEmpty(s.level) ? f.level : s.level))
            {
                if (string.IsNullOrEmpty(group.Key)) throw new InvalidDataException($"[ArtCapture] {file}: shot without a level");
                if (generate) LevelSceneGenerator.GenerateOne(group.Key);
                EditorSceneManager.OpenScene(ScenePathOf(group.Key), OpenSceneMode.Single);
                // NULLSPACE_SHOTS_FILMS=1: connected door films show their partner rooms (as in Play), not a flat colour
                if (Environment.GetEnvironmentVariable("NULLSPACE_SHOTS_FILMS") == "1" &&
                    UnityEngine.Object.FindAnyObjectByType<NullSpace.Rendering.MembraneThroughView>() is NullSpace.Rendering.MembraneThroughView films)
                    films.RefreshInEditor(LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{group.Key}.json")));
                foreach (ShotSpec s in group)
                {
                    List<(RoomShell shell, RoomShell.Snapshot was)> posed = PlacePoses(file, group.Key, s.poses);
                    Vector3 eye = s.eye;
                    float yaw = s.yaw;
                    if (!string.IsNullOrEmpty(s.roomTurns))
                    {
                        RoomShell shell = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None)
                                              .FirstOrDefault(r => r.RoomId == s.room)
                                          ?? throw new InvalidDataException($"[ArtCapture] {file}: {group.Key} has no room '{s.room}'");
                        Quaternion rot = Quaternion.identity;
                        foreach (string t in s.roomTurns.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0 && x != "I"))
                        {
                            if (t.Length != 2 || !Enum.TryParse(t.Substring(0, 1), out RotationAxis axis) || (t[1] != '+' && t[1] != '-'))
                                throw new InvalidDataException($"[ArtCapture] {file}: {s.name}: bad turn '{t}' in roomTurns");
                            rot = RoomRotationMath.QuarterTurn(axis, t[1] == '+' ? 1 : -1) * rot;
                        }
                        shell.PlaceSavedPose(RoomPose.FromRotation(RoomRotationMath.SnapToAxisAligned(rot)).Index, 0);
                        foreach (var m in shell.GetComponentsInChildren<NullSpace.Rendering.SchoolAxisMarkings>(true)) m.Refresh();
                        eye = shell.PivotWorld - shell.LocalPivot + s.eye;
                    }
                    else if (s.local && !string.IsNullOrEmpty(s.room))
                    {
                        RoomShell shell = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None)
                                              .FirstOrDefault(r => r.RoomId == s.room)
                                          ?? throw new InvalidDataException($"[ArtCapture] {file}: {group.Key} has no room '{s.room}'");
                        eye = shell.transform.TransformPoint(s.eye);
                        yaw += shell.transform.eulerAngles.y;
                    }
                    string path = Path.Combine(folder, s.name + ".png");
                    var shown = new List<GameObject>();
                    foreach (string p in (s.show ?? "").Split(';').Select(x => x.Trim()).Where(x => x.Length > 0))
                    {
                        // A segment "name#k" picks the k-th sibling of that name (0 = first).
                        Transform t = null;
                        foreach (string seg in p.Split('/'))
                        {
                            int hash = seg.LastIndexOf('#');
                            string n = hash < 0 ? seg : seg.Substring(0, hash);
                            int k = hash < 0 ? 0 : int.Parse(seg.Substring(hash + 1));
                            IEnumerable<Transform> pool = t == null
                                ? UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Select(g => g.transform)
                                : t.Cast<Transform>();
                            t = pool.Where(c => c.name == n).Skip(k).FirstOrDefault();
                            if (t == null) break;
                        }
                        if (t == null) throw new InvalidDataException($"[ArtCapture] {file}: {s.name}: no object '{p}' to show");
                        for (Transform u = t; u != null; u = u.parent)
                            if (!u.gameObject.activeSelf) { u.gameObject.SetActive(true); shown.Add(u.gameObject); }
                    }
                    var moved = new List<(Transform t, Vector3 at)>();
                    foreach (string part in (s.platforms ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0))
                    {
                        string[] kv = part.Split(':');
                        var platform = UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.MovingPlatform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                                           .FirstOrDefault(m => m.Id == kv[0])
                                       ?? throw new InvalidDataException($"[ArtCapture] {file}: {s.name}: no platform '{kv[0]}'");
                        moved.Add((platform.transform, platform.transform.localPosition));
                        platform.Snap(int.Parse(kv[1]));
                    }
                    if (s.zonesLit)
                    {
                        foreach (var w in UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.SchoolLightWash>(FindObjectsInactive.Include, FindObjectsSortMode.None)) w.ApplyForCapture(1f);
                        foreach (var d in UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.SchoolSunDust>(FindObjectsInactive.Include, FindObjectsSortMode.None)) d.ApplyForCapture(1f);
                    }
                    var look = string.IsNullOrEmpty(s.act) ? null
                        : UnityEngine.Object.FindAnyObjectByType<NullSpace.Rendering.SnowInnActLook>()
                          ?? throw new InvalidDataException($"[ArtCapture] {file}: {group.Key} has no SnowInnActLook for act '{s.act}'");
                    look?.ApplyForCapture(s.act);
                    List<(string pool, float level)> water = ParseWater(file, s.water);
                    var presenter = water.Count == 0 ? null
                        : UnityEngine.Object.FindAnyObjectByType<NullSpace.Rendering.SnowInnWaterPresenter>()
                          ?? throw new InvalidDataException($"[ArtCapture] {file}: {group.Key} has no SnowInnWaterPresenter for '{s.water}'");
                    foreach ((string pool, float level) in water)
                    {
                        presenter.Advance(pool, level, s.waterRippling, !s.waterRippling, 1f);
                        if (s.waterRippling && presenter.Disturbance(pool) < .9f)
                            throw new InvalidDataException($"[ArtCapture] {file}: {pool} is not rippling");
                    }
                    try
                    {
                        var shot = new Shot { Name = s.name, Level = group.Key, Eye = eye, Yaw = yaw, Pitch = s.pitch, Room = s.room, RoomBAngle = s.roomAngle };
                        if (s.endingCrane)
                        {
                            if (group.Key != EndingLevel) throw new InvalidDataException($"[ArtCapture] {s.name}: endingCrane requires {EndingLevel}");
                            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(x => x.name == "PlayerCamera");
                            float fov = player.fieldOfView;
                            try
                            {
                                Pose pose = RoofYardCrane(s.endingTime, fov, out float craneFov);
                                player.fieldOfView = craneFov;
                                Render(shot, pose, path, f.width, f.height, 2000f);
                            }
                            finally { player.fieldOfView = fov; }
                        }
                        else if (s.roll != 0f)
                            Render(shot, new Pose(eye, Quaternion.Euler(-s.pitch, yaw, s.roll)), path, f.width, f.height, 0f);
                        else Render(shot, path, f.width, f.height);
                    }
                    finally
                    {
                        foreach ((string pool, float _) in water) presenter.Advance(pool, 0f, false, true, 1f);
                        foreach ((RoomShell shell, RoomShell.Snapshot was) in posed) shell.RestoreSnapshot(was);
                        if (posed.Count > 0) NullSpace.Rendering.FaceDownMarks.RefreshAll();
                        look?.RestoreAfterCapture();
                        for (int i = shown.Count - 1; i >= 0; i--) shown[i].SetActive(false);
                        foreach ((Transform t, Vector3 at) in moved) t.localPosition = at;
                        if (moved.Count > 0) Physics.SyncTransforms();
                    }
                    Debug.Log($"[ArtCapture] shot {s.name} {group.Key} eye={eye} yaw={yaw:0.#} pitch={s.pitch:0.#} -> {path}");
                }
            }
        }

        /// <summary>Snaps the named rotatable rooms to RoomPose indices for one shot (restored after it); the pose-gated
        /// presentation (<see cref="NullSpace.Rendering.FaceDownMarks"/>) follows at once, as it would in play.</summary>
        static List<(RoomShell, RoomShell.Snapshot)> PlacePoses(string file, string level, string spec)
        {
            var list = new List<(RoomShell, RoomShell.Snapshot)>();
            if (string.IsNullOrEmpty(spec)) return list;
            RoomShell[] shells = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None);
            foreach (string part in spec.Split(','))
            {
                string[] kv = part.Split(':');
                if (kv.Length != 2 || !int.TryParse(kv[1], out int pose))
                    throw new InvalidDataException($"[ArtCapture] {file}: poses '{spec}' is not 'Room:index[,Room:index]'");
                RoomShell shell = shells.FirstOrDefault(r => r.RoomId == kv[0].Trim())
                                  ?? throw new InvalidDataException($"[ArtCapture] {file}: {level} has no room '{kv[0].Trim()}'");
                list.Add((shell, shell.TakeSnapshot()));
                shell.PlaceSavedPose(pose, 0);
            }
            NullSpace.Rendering.FaceDownMarks.RefreshAll();
            return list;
        }

        static List<(string, float)> ParseWater(string file, string spec)
        {
            var list = new List<(string, float)>();
            if (string.IsNullOrEmpty(spec)) return list;
            foreach (string part in spec.Split(','))
            {
                string[] kv = part.Split(':');
                if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float level))
                    throw new InvalidDataException($"[ArtCapture] {file}: water '{spec}' is not 'Pool:level[,Pool:level]'");
                list.Add((kv[0].Trim(), level));
            }
            return list;
        }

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
                string shotsFile = Arg("-captureShots", null);
                if (shotsFile != null)
                {
                    CaptureShotsFile(shotsFile, folder, !args.Contains("-captureNoGenerate"));
                    EditorApplication.Exit(0);
                    return;
                }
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
                if (set == "paperseq")
                {
                    EditorSceneManager.OpenScene(ScenePathOf(PaperLevel), OpenSceneMode.Single);
                    string seq = Path.Combine(folder, "seq");
                    Directory.CreateDirectory(seq);
                    for (int i = 0; i < 30; i++)
                        Render(new Shot { Level = PaperLevel, Eye = new Vector3(-1.2f, 1.65f, 13.6f), Yaw = 15f, Pitch = 12f,
                            RoomBAngle = 90f * i / 29f, Room = "Room_R" }, Path.Combine(seq, $"rot_{i:000}.png"), 960, 540);
                    // Through the connected (open) vellum H_02 into R, straight and at a grazing angle.
                    Render(new Shot { Level = PaperLevel, Eye = new Vector3(2f, 1.65f, 1.0f), Yaw = 0f, Pitch = 2f }, Path.Combine(folder, "through_vellum_straight.png"));
                    Render(new Shot { Level = PaperLevel, Eye = new Vector3(-1.5f, 1.65f, 2.6f), Yaw = 55f, Pitch = 2f }, Path.Combine(folder, "through_vellum_grazing.png"));
                    EditorApplication.Exit(0);
                    return;
                }
                if (set == "doorlabels")
                {
                    // Playtest 2026-11-12: lettering around wall doors (DoorLabelLayout). NULLSPACE_DOORLABELS_OFF=1 = before.
                    foreach (Shot shot in DoorLabelShots)
                    {
                        EditorSceneManager.OpenScene(ScenePathOf(shot.Level), OpenSceneMode.Single);
                        Render(shot, Path.Combine(folder, shot.Name + ".png"), 1280, 720);
                    }
                    EditorApplication.Exit(0);
                    return;
                }
                if (set == "paper")
                {
                    CapturePaper(folder);
                    EditorApplication.Exit(0);
                    return;
                }
                if (set == "styles")
                {
                    CaptureStyleSamples(folder, Arg("-sampleStyle", "0ABC"));
                    EditorApplication.Exit(0);
                    return;
                }
                if (set == "step1")
                {
                    CaptureStep1(folder, args.Contains("-captureSequence"), args.Contains("-capturePerf"));
                    EditorApplication.Exit(0);
                    return;
                }
                if (set == "step2" || set == "step2h")
                {
                    CaptureStep2(folder, roomOnly: set == "step2h");
                    EditorApplication.Exit(0);
                    return;
                }
                if (set == "moods")
                {
                    CaptureMoods(folder);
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
        // Art comparison follows the roof-yard variant in EndingDirector.PlanRiseFirst.
        // The built autoplay capture separately records the exact run and lower-third title.
        static Pose RoofYardCrane(float normalised, float startFov, out float fov)
        {
            var roof = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None)
                .First(r => r.RoomId == "Room_FY");
            var facade = UnityEngine.Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None)
                .First(r => r.RoomId == "Room_O");
            Vector3 centre = roof.transform.position;
            // F-1 (2026-12-10): the pad is in front of the shed's south door; the rise looks from the pad at the yard's centre.
            Vector3 feet = roof.transform.TransformPoint(new Vector3(0f, 0f, -6.6f));
            Vector3 heading = Vector3.ProjectOnPlane(centre - feet, Vector3.up).normalized;
            Vector3 start = feet + Vector3.up * EyeHeight;
            Quaternion rotation = Quaternion.LookRotation(heading, Vector3.up);
            Vector3 rise = centre - heading * EndingDirector.RiseFirstBack + Vector3.up * EndingDirector.RiseFirstHeight;
            Quaternion riseRotation = Quaternion.LookRotation(centre - rise, Vector3.up);
            float duration = EndingDirector.DetachSeconds + EndingDirector.PullBackSeconds;
            float t = Mathf.Clamp01(normalised) * (EndingDirector.RiseFirstSeconds + duration);
            if (t < EndingDirector.RiseFirstSeconds)
            {
                float x = Mathf.Clamp01(t / EndingDirector.RiseFirstSeconds);
                float a = Mathf.Clamp01(x / .6f);
                fov = startFov;
                return new Pose(Vector3.Lerp(start, rise, x*x*(3f-2f*x)),
                    Quaternion.Slerp(rotation, riseRotation, a*a*(3f-2f*a)));
            }
            float c = (t - EndingDirector.RiseFirstSeconds) / duration;
            fov = EndingFieldOfView(c, startFov);
            return EndingDirector.CranePose(rise, riseRotation, feet, -facade.CellGravity.normalized, heading, c, out _);
        }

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

        // ------------------------------------------------------------------------------------------ S14 Paper_v1 slice

        public const string PaperLevel = "Sandbox_Paper_01";

        /// <summary>The four fixed S14 shots in Sandbox_Paper_01 and the gameplay objects whose legibility each one tests.</summary>
        public static readonly (string name, Shot shot, string[] targets)[] PaperShots =
        {
            ("1_H_spawn", new Shot { Level = PaperLevel, Eye = new Vector3(0f, 1.65f, -1.5f), Yaw = 0f, Pitch = 4f },
                new[] { "DoorFrame_Socket_H_01", "DoorFrame_Socket_H_02", "Membrane_Socket_H_01", "Membrane_Socket_H_02",
                        "RoomPlate_Socket_H_01", "Box_01", "ExitPad", "ExitLabel" }),
            ("2_R_mid_rotation", new Shot { Level = PaperLevel, Eye = new Vector3(-1.2f, 1.65f, 13.6f), Yaw = 15f, Pitch = 12f,
                RoomBAngle = 45f, Room = "Room_R" },
                new[] { "Band_", "BandLine_", "AxisDisc_", "DoorFrame_Socket_R_02", "Membrane_Socket_R_02" }),
            ("3_door_wall", new Shot { Level = PaperLevel, Eye = new Vector3(2.9f, 1.65f, -3.2f), Yaw = -38f, Pitch = 2f },
                new[] { "DoorFrame_Socket_H_01", "DoorFrame_Socket_H_02", "DoorFrame_Socket_H_03", "Membrane_Socket_H_01",
                        "Membrane_Socket_H_02", "Membrane_Socket_H_03", "PowerLamp_Socket_H_03", "PowerSign_Plate_H_01",
                        "PowerCable_", "Plate_H_01_Surface", "Fixture_Tray_H_01", "Box_01", "ExitPad" }),
            ("4_window_vista", new Shot { Level = PaperLevel, Eye = new Vector3(1.2f, 1.65f, -0.4f), Yaw = 84f, Pitch = 7f },
                new string[0]),
            ("5_vault_up", new Shot { Level = PaperLevel, Eye = new Vector3(0.3f, 1.65f, -0.9f), Yaw = 10f, Pitch = 84f },
                new string[0]),
        };

        /// <summary>
        /// S14: the four shots as <c>S14paper_&lt;shot&gt;.png</c>, plus for every legibility target a render with that
        /// target's renderers hidden (<c>mask_&lt;shot&gt;__&lt;target&gt;.png</c>): the changed pixels are exactly the object,
        /// and the hidden render gives what is behind it (Tools/ArtAudit/legibility.py turns the pairs into contrast).
        /// </summary>
        static void CapturePaper(string folder)
        {
            EditorSceneManager.OpenScene(ScenePathOf(PaperLevel), OpenSceneMode.Single);
            // RoomGraphManager applies the offline film at runtime; show the same state in the edit-mode capture.
            RoomGraphManager graph = UnityEngine.Object.FindAnyObjectByType<RoomGraphManager>();
            LevelLayout paperLayout = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{PaperLevel}.json"));
            foreach (RoomLayout room in paperLayout.rooms)
            foreach (DoorLayout door in room.doors.Where(d => !d.powered))
            {
                // Two objects carry the film's name (Geometry renderer, Collision collider): pick the renderer.
                foreach (MeshRenderer fr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (fr.name == $"Membrane_{door.socketId}" && graph != null && graph.MembraneOffline != null)
                        fr.sharedMaterial = graph.MembraneOffline;
            }
            Renderer[] all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var (name, shot, targets) in PaperShots)
            {
                Render(shot, Path.Combine(folder, $"S14paper_{name}.png"));
                foreach (string target in targets)
                {
                    Renderer[] hit = all.Where(r => r.enabled && IsUnder(r.transform, target)).ToArray();
                    if (hit.Length == 0)
                    {
                        Debug.LogWarning($"[ArtCapture] paper {name}: no renderer for '{target}'");
                        continue;
                    }
                    foreach (Renderer r in hit) r.enabled = false;
                    try
                    {
                        Render(shot, Path.Combine(folder, $"mask_{name}__{target.TrimEnd('_')}.png"));
                    }
                    finally
                    {
                        foreach (Renderer r in hit) r.enabled = true;
                    }
                }
            }
            int tris = all.Where(r => r.enabled).Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null)
                .Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3);
            Debug.Log($"[ArtCapture] paper: {all.Length} renderers, {tris} triangles in the scene");
            foreach (string room in new[] { "Room_H", "Room_R" })
            {
                GameObject r = GameObject.Find(room);
                if (r == null) continue;
                int t = r.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null)
                    .Sum(f => Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (int)f.sharedMesh.GetIndexCount(i)) / 3);
                Debug.Log($"[ArtCapture] paper: {room} {t} triangles");
            }
        }

        static bool IsUnder(Transform t, string prefix)
        {
            for (; t != null; t = t.parent)
                if (t.name.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        // ------------------------------------------------------------------------------------------ S12 style samples

        /// <summary>The four fixed S12 shots (ArtBible §14): name, level, shot (eye / angles / optional room turn).</summary>
        public static readonly (string name, string level, Shot shot)[] StyleShots =
        {
            ("1_L03_H_spawn", "Level_03_Connection", new Shot { Eye = new Vector3(0f, 1.65f, -1.5f), Yaw = 0f, Pitch = 6f }),
            ("2_L02_R_mid_rotation", "Level_02_Rotation",
                new Shot { Eye = new Vector3(-1.2f, 1.65f, 13.6f), Yaw = 15f, Pitch = 12f, RoomBAngle = 45f, Room = "Room_R" }),
            // Level 06 Room_Z south wall: Z_01 Fixed (Navy frame, connected to H_01: open membrane) under Z_04 (Signal Red,
            // sealed), the rotation safety band round the room.
            ("3_L06_Z_fixed_vs_red", "Level_06_Outside", new Shot { Eye = new Vector3(-38.5f, 1.65f, 2.8f), Yaw = -167.6f, Pitch = 12f }),
            ("4_L06_V_north_window", "Level_06_Outside", new Shot { Eye = new Vector3(9.6f, 1.65f, -1.6f), Yaw = -14f, Pitch = 6f }),
        };

        /// <summary>
        /// S12 chapter-3 direction samples: every <see cref="StyleShots"/> shot for each requested direction
        /// (<c>-sampleStyle</c>: any of 0 = current Art_v2, A, B, C), as <c>S12style_&lt;X&gt;_&lt;shot&gt;.png</c> plus a
        /// <c>lineprobe_</c> copy (outline in pure magenta). Each variant reopens the scene, so a restyle never leaks.
        /// </summary>
        static void CaptureStyleSamples(string folder, string which)
        {
            foreach (char id in which)
            {
                StyleSamples.Direction d = id == '0' ? null : StyleSamples.Get(id);
                if (id != '0' && d == null) throw new ArgumentException($"-sampleStyle: unknown direction '{id}'");
                foreach (var group in StyleShots.GroupBy(sh => sh.level))
                {
                    EditorSceneManager.OpenScene(ScenePathOf(group.Key), OpenSceneMode.Single);
                    if (d != null) StyleSamples.Apply(d);
                    Volume volume = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault();
                    NullSpaceOutline outline = null;
                    volume?.sharedProfile.TryGet(out outline);
                    foreach (var (name, _, shot) in group)
                    {
                        string tag = id == '0' ? "0" : id.ToString();
                        Render(shot, Path.Combine(folder, $"S12style_{tag}_{name}.png"));
                        if (outline == null) continue;
                        Color old = outline.color.value;
                        outline.color.Override(Color.magenta);
                        try
                        {
                            Render(shot, Path.Combine(folder, $"lineprobe_S12style_{tag}_{name}.png"));
                        }
                        finally
                        {
                            outline.color.Override(old);
                        }
                    }
                }
                Debug.Log($"[ArtCapture] style sample {(d != null ? d.Id + " " + d.Name : "0 current Art_v2")} done");
            }
        }

        // ------------------------------------------------------------------------------------------ S11 level moods

        public static readonly string[] MoodLevels =
            { "Level_01_Entry", "Level_02_Rotation", "Level_03_Connection", "Level_04_Gravity", "Level_05_Recursion", "Level_06_Outside" };

        /// <summary>
        /// S11 W1 (§6.5): per level the main room's first look = the spawn point (eye 1.65 m, the JSON yaw, pitch 6° up),
        /// as <c>S11_&lt;level&gt;_spawn.png</c>; Issue #26 window views; the Level 06 ending final frame; and for every shot
        /// a <c>lineprobe_*</c> copy with the outline drawn pure magenta (S4 width, Tools/ArtAudit/line_width.py).
        /// </summary>
        static void CaptureMoods(string folder)
        {
            var shots = new List<(string level, string name, Pose pose, float fov)>();
            foreach (string id in MoodLevels)
            {
                LevelLayout layout = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{id}.json"));
                Vector3 eye = layout.playerSpawn.position + Vector3.up * EyeHeight;
                shots.Add((id, $"S11_{id}_spawn", new Pose(eye, Quaternion.Euler(-6f, layout.playerSpawn.yawDegrees, 0f)), 75f));
            }
            // Issue #26: window views (01: A east window; 03: L north window over X; 02 has no wall windows: A's glass roof).
            shots.Add(("Level_01_Entry", "S11_W26_L01_A_window", new Pose(new Vector3(-2.2f, 1.65f, -3.0f), Quaternion.Euler(-12f, 70f, 0f)), 75f));
            shots.Add(("Level_02_Rotation", "S11_W26_L02_A_skylight", new Pose(new Vector3(0f, 1.65f, -2f), Quaternion.Euler(-55f, 0f, 0f)), 75f));
            shots.Add(("Level_03_Connection", "S11_W26_L03_L_north_window", new Pose(new Vector3(8f, 1.65f, 0.6f), Quaternion.Euler(-16f, 0f, 0f)), 75f));
            shots.Add(("Level_03_Connection", "S11_W26_L03_X_south_window", new Pose(new Vector3(8f, 1.65f, 10.4f), Quaternion.Euler(-16f, 180f, 0f)), 75f));
            shots.Add(("Level_06_Outside", "S11_Level_06_Outside_ending_final",
                EndingPose(EndingFeet, EndingUp, EndingHeading, 1f), EndingFieldOfView(1f)));

            foreach (var group in shots.GroupBy(sh => sh.level))
            {
                EditorSceneManager.OpenScene(ScenePathOf(group.Key), OpenSceneMode.Single);
                Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
                float playerFov = player.fieldOfView;
                Volume volume = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None).FirstOrDefault();
                NullSpaceOutline outline = null;
                volume?.sharedProfile.TryGet(out outline);
                Debug.Log($"[ArtCapture] {group.Key}: volume profile {(volume != null ? volume.sharedProfile.name : "none")}, " +
                          $"outline width {(outline != null ? outline.width.value : 0f):0.00}");
                try
                {
                    foreach (var (level, name, pose, fov) in group)
                    {
                        player.fieldOfView = fov;
                        Render(pose, Path.Combine(folder, name + ".png"), Width, Height, 2000f);
                        if (outline == null) continue;
                        Color old = outline.color.value;
                        outline.color.Override(Color.magenta);
                        try
                        {
                            Render(pose, Path.Combine(folder, $"lineprobe_{name}.png"), Width, Height, 2000f);
                        }
                        finally
                        {
                            outline.color.Override(old);
                        }
                    }
                }
                finally
                {
                    player.fieldOfView = playerFov;
                }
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

        /// <summary>Step-1 quick wins (AA, sun-patch edge, menu backdrop): fixed before / after poses in Art_v2 levels.</summary>
        public static readonly Shot[] Step1Shots =
        {
            new Shot { Name = "L02_spawn", Level = "Level_02_Rotation", Eye = new Vector3(0f, 1.65f, -2.0f), Yaw = 0f, Pitch = 4f },
            new Shot { Name = "L02_spawn_floor", Level = "Level_02_Rotation", Eye = new Vector3(-2.3f, 1.65f, -3.4f), Yaw = 22f, Pitch = -18f },
            new Shot { Name = "L02_mid_rotation", Level = "Level_02_Rotation", Eye = new Vector3(-1.2f, 1.65f, 13.6f), Yaw = 15f, Pitch = 12f, RoomBAngle = 45f, Room = "Room_R" },
            new Shot { Name = "L03_spawn", Level = "Level_03_Connection", Eye = new Vector3(0f, 1.65f, -1.5f), Yaw = 0f, Pitch = 2f },
            new Shot { Name = "L01_corridor", Level = "Level_01_Entry", Eye = new Vector3(-2.5f, 1.65f, -8.0f), Yaw = 0f, Pitch = 2f },
        };

        /// <summary>
        /// -captureSet step1: <see cref="Step1Shots"/> at 1920 × 1080; with -captureSequence a 24-frame slow strafe over the
        /// Level_02 sun patches (shadow-edge crawl check); with -capturePerf an edit-mode render + GPU sync timing per shot
        /// (see <see cref="TimeCamera"/>), logged as <c>[ArtCapture] perf</c>.
        /// </summary>
        public static void CaptureStep1(string folder, bool sequence, bool perf)
        {
            foreach (var group in Step1Shots.GroupBy(sh => ScenePathOf(sh.Level)))
            {
                EditorSceneManager.OpenScene(group.Key, OpenSceneMode.Single);
                foreach (Shot shot in group)
                {
                    Render(shot, Path.Combine(folder, shot.Name + ".png"));
                    if (perf) TimeShot(shot);
                }
            }
            if (sequence)
            {
                EditorSceneManager.OpenScene(ScenePathOf("Level_02_Rotation"), OpenSceneMode.Single);
                string seq = Path.Combine(folder, "seq");
                Directory.CreateDirectory(seq);
                for (int i = 0; i < 24; i++)
                {
                    float t = i / 23f;
                    Render(new Shot { Level = "Level_02_Rotation", Eye = new Vector3(-2.3f + t * 0.35f, 1.65f, -3.4f + t * 0.12f),
                        Yaw = 22f + t * 3f, Pitch = -18f }, Path.Combine(seq, $"shadow_{i:000}.png"), 1280, 720);
                }
            }
            CaptureMenu(folder, perf);
        }

        // ------------------------------------------------------------------------------------------ step 2 baked light

        /// <summary>Step 2A single-room test: fixed poses in Level_03_Connection Room_H (baseline / route a / route b).</summary>
        public static readonly Shot[] Step2RoomShots =
        {
            new Shot { Name = "H1_spawn", Level = "Level_03_Connection", Eye = new Vector3(0f, 1.65f, -1.5f), Yaw = 0f, Pitch = 2f },
            new Shot { Name = "H2_corner_window", Level = "Level_03_Connection", Eye = new Vector3(-2.6f, 1.65f, -2.6f), Yaw = 48f, Pitch = 1f },
            new Shot { Name = "H3_door_foot", Level = "Level_03_Connection", Eye = new Vector3(1.7f, 1.05f, 1.5f), Yaw = -22f, Pitch = -10f },
            new Shot { Name = "H4_ceiling_corner", Level = "Level_03_Connection", Eye = new Vector3(-0.5f, 1.65f, 0.5f), Yaw = 130f, Pitch = 32f },
        };

        /// <summary>
        /// -captureSet step2: the spawn view (eye 1.65 m, JSON yaw, 4° up) of every level on an Art style in
        /// LevelStyles.json as <c>spawn_&lt;level&gt;.png</c>, plus <see cref="Step2RoomShots"/>; -captureSet step2h: only
        /// the room shots (per bake variant). 1920 × 1080, no HUD.
        /// </summary>
        static void CaptureStep2(string folder, bool roomOnly)
        {
            if (!roomOnly) CaptureStep2Rooms(folder);
            if (!roomOnly)
            {
                foreach (string id in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json").Select(Path.GetFileNameWithoutExtension)
                             .Where(l => LevelStyleResolver.StyleNameFor(l) == ArtLevelStyle.StyleNameV2).OrderBy(l => l, StringComparer.Ordinal))
                {
                    LevelLayout layout = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{id}.json"));
                    EditorSceneManager.OpenScene(ScenePathOf(id), OpenSceneMode.Single);
                    Render(new Pose(layout.playerSpawn.position + Vector3.up * EyeHeight,
                        Quaternion.Euler(-4f, layout.playerSpawn.yawDegrees, 0f)), Path.Combine(folder, $"spawn_{id}.png"), Width, Height, 0f);
                }
            }
            foreach (var group in Step2RoomShots.GroupBy(sh => ScenePathOf(sh.Level)))
            {
                EditorSceneManager.OpenScene(group.Key, OpenSceneMode.Single);
                foreach (Shot shot in group) Render(shot, Path.Combine(folder, shot.Name + ".png"));
            }
        }

        /// <summary>The MainMenu backdrop as the menu camera sees it at a few times (no UI: UI Toolkit draws on top).</summary>
        /// <summary>
        /// Two views of every baked room (all Art_v2 levels, exterior cells skipped): from two opposite corners at eye
        /// height towards the middle of the room, <c>room_&lt;level&gt;_&lt;room&gt;_a/b.png</c>. Between them every wall,
        /// corner and door of the room is on screen (door readability in the darkest corner, rotatable rooms).
        /// </summary>
        static void CaptureStep2Rooms(string folder)
        {
            foreach (string id in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json").Select(Path.GetFileNameWithoutExtension)
                         .Where(l => LevelStyleResolver.StyleNameFor(l) == ArtLevelStyle.StyleNameV2).OrderBy(l => l, StringComparer.Ordinal))
            {
                LevelLayout layout = LevelLayout.FromJson(File.ReadAllText($"Assets/_Project/Data/Levels/{id}.json"));
                EditorSceneManager.OpenScene(ScenePathOf(id), OpenSceneMode.Single);
                foreach (RoomLayout room in layout.rooms.Where(r => !r.IsExterior))
                {
                    float hx = Mathf.Max(room.size.x * 0.5f - 0.8f, 0.3f), hz = Mathf.Max(room.size.z * 0.5f - 0.8f, 0.3f);
                    Vector3 target = room.position + new Vector3(0f, Mathf.Min(1.5f, room.size.y * 0.4f), 0f);
                    for (int k = 0; k < 2; k++)
                    {
                        float sign = k == 0 ? -1f : 1f;
                        Vector3 eye = room.position + new Vector3(sign * hx, EyeHeight, sign * hz);
                        Render(new Pose(eye, Quaternion.LookRotation((target - eye).normalized, Vector3.up)),
                            Path.Combine(folder, $"room_{id}_{room.roomId}_{(k == 0 ? "a" : "b")}.png"), Width, Height, 0f);
                    }
                }
            }
        }

        static void CaptureMenu(string folder, bool perf)
        {
            string path = LevelSceneGenerator.MainMenuScenePath;
            if (!File.Exists(path)) return;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Camera menu = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault();
            if (menu == null) return;
            var drift = menu.GetComponent<MenuCameraDrift>();
            foreach (float t in new[] { 0f, 4f, 30f })
            {
                if (drift != null) drift.ApplyPose(t);
                RenderCamera(menu, Path.Combine(folder, $"menu_backdrop_t{t:00}.png"), Width, Height);
                if (drift == null) break;
            }
            if (perf) TimeCamera(menu, "menu");
        }

        static void TimeShot(Shot shot)
        {
            Camera player = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "PlayerCamera");
            Vector3 p0 = player.transform.position;
            Quaternion r0 = player.transform.rotation;
            player.transform.SetPositionAndRotation(shot.Eye, Quaternion.Euler(-shot.Pitch, shot.Yaw, 0f));
            try { TimeCamera(player, shot.Name); }
            finally { player.transform.SetPositionAndRotation(p0, r0); }
        }

        /// <summary>
        /// Render + GPU completion wall time, interleaved A/B with the camera's post AA on and off (other Editors may
        /// share the GPU, so only same-session interleaved numbers are compared): 5 rounds × 40 frames per mode at
        /// 1920 × 1080, and at 2880 × 1864 (M3 Air native) for the menu; logs the median of the per-round medians.
        /// </summary>
        static void TimeCamera(Camera source, string name)
        {
            var data = source.GetUniversalAdditionalCameraData();
            AntialiasingMode aa = data.antialiasing;
            var sizes = name == "menu" ? new[] { (Width, Height), (2880, 1864) } : new[] { (Width, Height) };
            try
            {
                foreach (var (w, h) in sizes)
                {
                    var on = new List<double>();
                    var off = new List<double>();
                    for (int round = 0; round < 5; round++)
                    {
                        data.antialiasing = aa;
                        on.Add(MedianFrameMs(source, w, h));
                        data.antialiasing = AntialiasingMode.None;
                        off.Add(MedianFrameMs(source, w, h));
                    }
                    double Median(List<double> l) { l.Sort(); return l[l.Count / 2]; }
                    Debug.Log($"[ArtCapture] perf {name} {w}x{h} aa={aa} medianMs={Median(on):F2} | aa=None medianMs={Median(off):F2}");
                }
            }
            finally { data.antialiasing = aa; }
        }

        static double MedianFrameMs(Camera source, int width, int height)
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

        static void RenderCamera(Camera source, string path, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            RenderTexture previous = source.targetTexture;
            bool enabled = source.enabled;
            source.targetTexture = rt;
            source.enabled = false;
            try
            {
                source.Render();
                source.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                source.targetTexture = previous;
                source.enabled = enabled;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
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
                // Same post AA as the player camera (step 1: Art styles use SMAA), so captures show what the game shows.
                var playerData = player.GetUniversalAdditionalCameraData();
                data.antialiasing = playerData.antialiasing;
                data.antialiasingQuality = playerData.antialiasingQuality;
                go.transform.SetPositionAndRotation(pose.position, pose.rotation);
                if (farClip > 0f) cam.farClipPlane = Mathf.Max(cam.farClipPlane, farClip);
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                cam.targetTexture = rt;
                cam.enabled = false;
                // planar mirrors (ch4 washroom, ch6 water) render for the capture camera, as they do for the player's
                foreach (var mirror in UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.PlanarMirror>(FindObjectsSortMode.None))
                    if (mirror.ShouldRender(cam)) mirror.RenderFor(cam, Mathf.Max(16, width / 2), Mathf.Max(16, height / 2));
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
